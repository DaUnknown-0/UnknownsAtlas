// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasLive - Kartenkorrekturen ohne neue DLL (19.12.2026).
//
// Jede Karte kann im Asset-Repo ihres Plugins eine Korrekturdatei haben: live/<key>.json auf dem Zweig main, dazu
// optional Bilder unter live/files/<key>/. Der Host fragt beim Lobby-Eintritt, bei jeder Kartenwahl und danach alle
// 90 s den neuesten Commit dieses Zweigs ab und laedt die Datei fest an diesen Commit gebunden. Den Commit und die
// Pruefsumme schickt er im Atlas-Hallo (AtlasHandshake) mit; Gaeste laden genau diesen Commit nach und melden ihre
// Pruefsumme zurueck. Vor dem Start vergleicht der Handshake: wer nicht denselben Stand hat, sperrt den Start
// (einmal am Anfang des Spiels, waehrend der Runde aendert sich nichts mehr).
//
// Format (format 1), alle Abschnitte optional:
//   "set":    { "<map.json-Schluessel>": <Wert> }        ersetzt das Feld komplett
//   "add":    { "<Schluessel>": [ ... ] oder { ... } }   haengt an Listen an bzw. ergaenzt Eintraege
//   "remove": { "<Schluessel>": [ ... ] }                entfernt gleiche Listeneintraege (Zahlen auf 0.01 genau)
//                                                        bzw. bei Objekten die genannten Namen
//   "files":  { "<datei.png>": "<sha256>" }              Bild aus live/files/<key>/ ersetzt oder ergaenzt eine
//                                                        Datei des Kartenpakets (z. B. <praefix>_props_9.png)
// Die Schluessel sind die von AtlasMapFile (docs/MAP_FORMAT.md). Grundlage ist die fertig gebaute Karte (auch Karten
// aus Code), sie wird mit [LiveMaps] ExportFolder als <key>.base.json ausgegeben. Code (Welt-Mechaniken) laesst sich
// so nicht aendern, nur Daten.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasLive
{
    private const string LogPrefix = "[Atlas/Live]";
    internal const string None = "none";
    private const string OwnRepo = "DaUnknown-0/UnknownsAtlas-Assets";
    private const float ResolveEvery = 90f;
    private const int StallMs = 15000;
    private const int MaxJsonBytes = 4 << 20, MaxFileBytes = 8 << 20, MaxFiles = 32;

    private static readonly Regex RepoRx = new(@"^DaUnknown-0/[A-Za-z0-9_.-]+$");
    private static readonly Regex KeyRx = new(@"^[A-Za-z0-9_-]+$");
    private static readonly Regex FileRx = new(@"^[A-Za-z0-9_.-]+\.(png|jpg)$", RegexOptions.IgnoreCase);
    private static readonly Regex ShaRx = new(@"^[0-9a-f]{40}$");

    private static ConfigEntry<bool> _enabled;
    private static ConfigEntry<string> _exportFolder, _localFolder, _branch;

    /// <summary>Kartenschluessel -> Asset-Repo (owner/name) mit dem Ordner live/.</summary>
    private static readonly Dictionary<string, string> Repos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["museum"] = OwnRepo, ["wald"] = OwnRepo, ["park"] = OwnRepo, ["amberhive"] = OwnRepo, ["train"] = OwnRepo,
    };

    internal sealed class Patch
    {
        public string Key, Sha, Hash;        // Hash = SHA-256 der Datei, None = keine Korrektur
        public string Json;                  // null bei None
        public Dictionary<string, byte[]> Files = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Geladener Stand je Karte (Hauptthread).</summary>
    private static readonly Dictionary<string, Patch> Loaded = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Bild-Ersatz: voller Ressourcenname -> Bytes (von Apply gesetzt).</summary>
    private static readonly Dictionary<string, byte[]> Images = new(StringComparer.Ordinal);

    /// <summary>Laufende Abfragen je Karte; Want = Ziel-Hash bei Gaesten, null beim Host. Frueher gab es nur EINE fuer
    /// alles: eine haengende oder aus der letzten Lobby stammende Abfrage hielt jede andere Karte auf.</summary>
    private static readonly Dictionary<string, (Task<Patch> Task, string Want)> Jobs = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> JobsDone = new();
    private static float _nextTick;
    private static readonly Dictionary<string, float> ResolvedAt = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Tried = new(StringComparer.OrdinalIgnoreCase);
    private static string _hostKey, _hostSha, _hostHash;   // Vorgabe des Hosts (Gast)

    private static readonly HttpClient Http = MakeClient();

    private static HttpClient MakeClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"UnknownsAtlas/{AtlasPlugin.Version}");
        return c;
    }

    internal static void Init(ConfigFile cfg)
    {
        _enabled = cfg.Bind("LiveMaps", "Enabled", true,
            "Load map corrections from the asset repository (live/<map>.json). The host decides; everybody plays the host's state.");
        _branch = cfg.Bind("LiveMaps", "Branch", "main", "Branch the host reads the corrections from.");
        _exportFolder = cfg.Bind("LiveMaps", "ExportFolder", "",
            "Developer: folder that receives <map>.base.json (the built map before corrections) at every map build. Empty = off.");
        _localFolder = cfg.Bind("LiveMaps", "LocalFolder", "",
            "Developer, Freeplay only: read live/<map>.json and live/files/<map>/ from this folder instead of the repository.");
    }

    private static bool Enabled => _enabled == null || _enabled.Value;
    private static bool Freeplay => AmongUsClient.Instance != null && AmongUsClient.Instance.NetworkMode == NetworkModes.FreePlay;
    private static bool Decides => AmongUsClient.Instance != null && (AmongUsClient.Instance.AmHost || Freeplay);

    /// <summary>AtlasMaps.SetLiveSource: Asset-Repo einer Karte eines anderen Plugins.</summary>
    internal static bool SetSource(string key, string repo)
    {
        if (string.IsNullOrEmpty(key) || !KeyRx.IsMatch(key) || repo == null || !RepoRx.IsMatch(repo))
        {
            AtlasPlugin.Logger.LogWarning($"{LogPrefix} live source for '{key}' refused ({repo})");
            return false;
        }
        Repos[key] = repo;
        return true;
    }

    /// <summary>Pruefsumme des geladenen Stands der Karte; null = noch nicht bekannt.</summary>
    internal static string HashOf(string key) =>
        key != null && Loaded.TryGetValue(key, out var p) ? p.Hash : (key != null && !Repos.ContainsKey(key) ? None : null);

    internal static string ShaOf(string key) => key != null && Loaded.TryGetValue(key, out var p) ? p.Sha ?? "" : "";

    /// <summary>Host: wartet die erste Abfrage noch? Dann ist der Start kurz gesperrt.</summary>
    internal static bool HostPending(string key) =>
        key != null && Enabled && Repos.ContainsKey(key) && !Loaded.ContainsKey(key) && !Tried.Contains(key);

    // ------------------------------------------------------------------ Ablauf (Lobby-Takt)

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
    internal static void GameStartManager_Start_Postfix() => ResolvedAt.Clear();

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
    internal static void AmongUsClient_OnGameJoined_Postfix()
    {
        _hostKey = _hostSha = _hostHash = null;
        // Ergebnisse der letzten Lobby gehoeren zu einem anderen Host: die Aufgaben enden von selbst, ihr Ergebnis verfaellt
        Jobs.Clear();
        ResolvedAt.Clear();
        if (AmongUsClient.Instance != null && !AmongUsClient.Instance.AmHost) Tried.Clear();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
    internal static void GameStartManager_Update_Postfix(GameStartManager __instance) => Tick(__instance);

    /// <summary>Freeplay hat keinen GameStartManager: der Kartenbau fragt dort selbst (Selected).</summary>
    internal static void Tick(GameStartManager g = null)
    {
        try
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextTick) return;
            _nextTick = now + 0.2f;
            // Ab dem Countdown und in der Runde bleibt der Stand stehen: ein spaet fertiger Download wartet bis zur Lobby.
            if (g != null && g.startState == GameStartManager.StartingStates.Countdown) return;
            if (ShipStatus.Instance != null && !Freeplay) return;
            Collect();
            string key = AtlasSelection.CurrentKey;
            if (key == null || Jobs.ContainsKey(key) || !Repos.TryGetValue(key, out var repo)) return;
            if (Decides)
            {
                // Schalter aus: dieser Host gibt die eingebaute Karte vor (Gaeste folgen immer dem Host)
                if (!Enabled) { if (HashOf(key) != None) Store(new Patch { Key = key, Hash = None }); return; }
                if (ResolvedAt.TryGetValue(key, out float at) && now - at < ResolveEvery) return;
                ResolvedAt[key] = now;
                string local = Freeplay ? _localFolder?.Value : null;
                string branch = string.IsNullOrWhiteSpace(_branch?.Value) ? "main" : _branch.Value.Trim();
                string have = Loaded.TryGetValue(key, out var cur) ? cur.Sha : null;
                Start(key, null, () => HostResolve(key, repo, branch, local, have));
            }
            else if (_hostKey != null && string.Equals(_hostKey, key, StringComparison.OrdinalIgnoreCase) && HashOf(key) != _hostHash)
            {
                string sha = _hostSha, hash = _hostHash;
                if (hash == None) { Store(new Patch { Key = key, Hash = None }); return; }
                // fehlgeschlagene Downloads hoechstens alle 5 s wiederholen
                string slot = key + "@" + hash;
                if (ResolvedAt.TryGetValue(slot, out float at) && now - at < 5f) return;
                ResolvedAt[slot] = now;
                Start(key, hash, () => Fetch(key, repo, sha, hash));
            }
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} tick: {e.Message}"); }
    }

    private static void Start(string key, string forHash, Func<Patch> work)
    {
        Jobs[key] = (Task.Run(work), forHash);
    }

    private static void Collect()
    {
        if (Jobs.Count == 0) return;
        JobsDone.Clear();
        foreach (var kv in Jobs) if (kv.Value.Task.IsCompleted) JobsDone.Add(kv.Key);
        foreach (string key in JobsDone)
        {
            var (task, want) = Jobs[key];
            Jobs.Remove(key);
            Finish(key, task, want);
        }
    }

    private static void Finish(string key, Task<Patch> job, string want)
    {
        Tried.Add(key);
        if (job.IsFaulted)
        {
            AtlasPlugin.Logger.LogWarning($"{LogPrefix} {key}: {job.Exception?.GetBaseException().Message}");
            // Ein Host ohne Verbindung spielt den Stand, den er hat; hatte er noch keinen, die eingebaute Karte.
            if (want == null && !Loaded.ContainsKey(key)) Store(new Patch { Key = key, Hash = None });
            return;
        }
        var p = job.Result;
        if (p == null) return;   // unveraendert
        if (want != null && p.Hash != want) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} {key}: download does not match the host's state"); return; }
        Store(p);
    }

    private static void Store(Patch p)
    {
        string old = HashOf(p.Key);
        Loaded[p.Key] = p;
        if (old == p.Hash) return;
        AtlasPlugin.Logger.LogInfo(p.Hash == None
            ? $"{LogPrefix} {p.Key}: no corrections (built-in map)"
            : $"{LogPrefix} {p.Key}: corrections {Short(p.Hash)} loaded (commit {Short(p.Sha)}, {p.Files.Count} file(s))");
        foreach (var res in Images.Keys.ToList()) AtlasAssets.ForgetTexture(res);
        Images.Clear();
        AtlasSelection.Invalidate();
        AtlasHandshake.Resend();
    }

    private static string Short(string s) => string.IsNullOrEmpty(s) ? "-" : s.Substring(0, Math.Min(8, s.Length));

    // ------------------------------------------------------------------ Netz (Hintergrund)

    private static Patch HostResolve(string key, string repo, string branch, string localFolder, string haveSha)
    {
        if (!string.IsNullOrWhiteSpace(localFolder))
        {
            string path = Path.Combine(localFolder, "live", key + ".json");
            if (!File.Exists(path)) return new Patch { Key = key, Sha = "local", Hash = None };
            byte[] json = File.ReadAllBytes(path);
            return Build(key, "local", json, name => File.ReadAllBytes(Path.Combine(localFolder, "live", "files", key, name)));
        }
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/commits/{Uri.EscapeDataString(branch)}");
        req.Headers.Accept.ParseAdd("application/vnd.github.sha");
        using var res = Http.Send(req);
        if (!res.IsSuccessStatusCode) throw new IOException($"commit lookup HTTP {(int)res.StatusCode}");
        string sha = new StreamReader(res.Content.ReadAsStream()).ReadToEnd().Trim();
        if (!ShaRx.IsMatch(sha)) throw new IOException("commit lookup returned no commit");
        if (sha == haveSha) return null;
        return Fetch(key, repo, sha, null);
    }

    private static Patch Fetch(string key, string repo, string sha, string wantHash)
    {
        if (!ShaRx.IsMatch(sha ?? "")) throw new IOException("invalid commit from the host");
        string root = $"https://raw.githubusercontent.com/{repo}/{sha}/live/";
        byte[] json = Get(root + key + ".json", MaxJsonBytes, allowMissing: true);
        if (json == null) return new Patch { Key = key, Sha = sha, Hash = None };
        if (wantHash != null && Sha256(json) != wantHash) throw new IOException("corrections differ from the host's");
        return Build(key, sha, json, name => Get(root + "files/" + key + "/" + name, MaxFileBytes, false));
    }

    private static Patch Build(string key, string sha, byte[] json, Func<string, byte[]> file)
    {
        if (json.Length > MaxJsonBytes) throw new IOException("corrections file too large");
        var p = new Patch { Key = key, Sha = sha, Hash = Sha256(json), Json = Encoding.UTF8.GetString(json) };
        using var doc = JsonDocument.Parse(p.Json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var r = doc.RootElement;
        if (r.TryGetProperty("format", out var f) && f.GetInt32() > 1) throw new IOException($"corrections format {f.GetInt32()} is newer than this Atlas");
        if (r.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Object)
        {
            foreach (var e in files.EnumerateObject())
            {
                if (p.Files.Count >= MaxFiles) throw new IOException("too many files");
                if (!FileRx.IsMatch(e.Name)) throw new IOException($"file name not allowed: {e.Name}");
                byte[] data = file(e.Name);
                if (data == null || Sha256(data) != (e.Value.GetString() ?? "").ToLowerInvariant()) throw new IOException($"file {e.Name} does not match its checksum");
                p.Files[e.Name] = data;
            }
        }
        return p;
    }

    private static byte[] Get(string url, int max, bool allowMissing)
    {
        using var res = Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
        if (allowMissing && res.StatusCode == HttpStatusCode.NotFound) return null;
        if (!res.IsSuccessStatusCode) throw new IOException($"HTTP {(int)res.StatusCode} for {url}");
        // HttpClient.Timeout gilt mit ResponseHeadersRead nur bis zu den Kopfzeilen. Bricht die Leitung danach ein, wartete
        // Read ohne Ende, und der Host kam nie ueber "checking the map for corrections" hinaus (Start gesperrt). Jetzt
        // bricht jede Lesepause ueber 15 s ab; eine langsame, aber laufende Leitung bleibt erlaubt.
        using var stall = new CancellationTokenSource();
        using var s = res.Content.ReadAsStream();
        using var ms = new MemoryStream();
        var buf = new byte[81920];
        while (true)
        {
            stall.CancelAfter(StallMs);
            int n = s.ReadAsync(buf, 0, buf.Length, stall.Token).GetAwaiter().GetResult();
            if (n <= 0) break;
            ms.Write(buf, 0, n);
            if (ms.Length > max) throw new IOException("download too large");
        }
        return ms.ToArray();
    }

    private static string Sha256(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    // ------------------------------------------------------------------ Host-Vorgabe (aus dem Hallo)

    internal static void FromHost(string key, string sha, string hash)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(hash)) return;
        if (hash != None && (!ShaRx.IsMatch(sha ?? "") || !Regex.IsMatch(hash, "^[0-9a-f]{64}$"))) return;
        _hostKey = key; _hostSha = sha; _hostHash = hash;
    }

    // ------------------------------------------------------------------ Anwenden (Kartenbau)

    /// <summary>Aus AtlasSelection.Selected nach der Factory: Export und Korrekturen.</summary>
    internal static void Apply(string key, AtlasMapDef def)
    {
        if (def == null || key == null) return;
        Export(key, def);
        // Freeplay hat keinen Lobby-Takt: ein lokaler Ordner wird hier direkt gelesen (Entwickler-Test).
        if (Enabled && Freeplay && !string.IsNullOrWhiteSpace(_localFolder?.Value))
        {
            try
            {
                var local = HostResolve(key, null, null, _localFolder.Value, null);
                if (local != null) { Loaded[key] = local; Images.Clear(); }
            }
            catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} {key}: local corrections unreadable: {e.Message}"); }
        }
        if (!Loaded.TryGetValue(key, out var p) || p.Json == null) return;
        try
        {
            var touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var opts = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var patch = JsonNode.Parse(p.Json, documentOptions: opts)?.AsObject();
            if (patch == null) return;
            bool data = patch["set"] is JsonObject || patch["add"] is JsonObject || patch["remove"] is JsonObject;
            if (data)
            {
                var map = JsonNode.Parse(AtlasMapFile.Write(def))!.AsObject();
                if (patch["set"] is JsonObject set)
                    foreach (var kv in set) { map[kv.Key] = Clone(kv.Value); touched.Add(kv.Key); }
                if (patch["add"] is JsonObject add)
                    foreach (var kv in add)
                    {
                        touched.Add(kv.Key);
                        if (kv.Value is JsonArray items)
                        {
                            if (map[kv.Key] is not JsonArray arr) { arr = new JsonArray(); map[kv.Key] = arr; }
                            foreach (var it in items) arr.Add(Clone(it));
                        }
                        else if (kv.Value is JsonObject props)
                        {
                            if (map[kv.Key] is not JsonObject obj) { obj = new JsonObject(); map[kv.Key] = obj; }
                            foreach (var pr in props) obj[pr.Key] = Clone(pr.Value);
                        }
                    }
                if (patch["remove"] is JsonObject rem)
                    foreach (var kv in rem)
                    {
                        touched.Add(kv.Key);
                        if (kv.Value is not JsonArray what) continue;
                        if (map[kv.Key] is JsonArray arr)
                        {
                            foreach (var w in what)
                                for (int i = arr.Count - 1; i >= 0; i--)
                                    if (Same(arr[i], w)) { arr.RemoveAt(i); break; }
                        }
                        else if (map[kv.Key] is JsonObject obj)
                            foreach (var w in what) if (w is JsonValue v && v.TryGetValue(out string name)) obj.Remove(name);
                    }
                var tmp = AtlasMapFile.Read(map.ToJsonString(), def.ResourceAssembly, def.ResourceNamespace);
                Copy(tmp, def, touched);
            }
            foreach (var f in p.Files) Images[AtlasAssets.ResName(def, f.Key)] = f.Value;
            foreach (var res in Images.Keys) AtlasAssets.ForgetTexture(res);
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} {key}: corrections {Short(p.Hash)} applied ({touched.Count} field(s), {p.Files.Count} file(s))");
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"{LogPrefix} {key}: corrections {Short(p.Hash)} could not be applied, the map stays as built: {e.Message}");
        }
    }

    private static JsonNode Clone(JsonNode n) => n == null ? null : JsonNode.Parse(n.ToJsonString());

    private static bool Same(JsonNode a, JsonNode b)
    {
        using var da = JsonDocument.Parse(a?.ToJsonString() ?? "null");
        using var db = JsonDocument.Parse(b?.ToJsonString() ?? "null");
        return Same(da.RootElement, db.RootElement);
    }

    private static bool Same(JsonElement a, JsonElement b)
    {
        if (a.ValueKind == JsonValueKind.Number && b.ValueKind == JsonValueKind.Number)
            return Math.Abs(a.GetDouble() - b.GetDouble()) <= 0.01;
        if (a.ValueKind != b.ValueKind) return false;
        switch (a.ValueKind)
        {
            case JsonValueKind.Array:
                if (a.GetArrayLength() != b.GetArrayLength()) return false;
                using (var ea = a.EnumerateArray()) using (var eb = b.EnumerateArray())
                    while (ea.MoveNext() && eb.MoveNext()) if (!Same(ea.Current, eb.Current)) return false;
                return true;
            case JsonValueKind.Object:
                var pa = a.EnumerateObject().ToList();
                if (pa.Count != b.EnumerateObject().Count()) return false;
                foreach (var p in pa) if (!b.TryGetProperty(p.Name, out var q) || !Same(p.Value, q)) return false;
                return true;
            case JsonValueKind.String: return a.GetString() == b.GetString();
            default: return a.GetRawText() == b.GetRawText();
        }
    }

    /// <summary>Uebernimmt nur die beruehrten Felder aus der neu gelesenen Karte.</summary>
    private static void Copy(AtlasMapDef from, AtlasMapDef to, HashSet<string> keys)
    {
        const BindingFlags F = BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase;
        var all = typeof(AtlasMapDef).GetFields(BindingFlags.Public | BindingFlags.Instance);
        foreach (string k in keys)
        {
            IEnumerable<FieldInfo> fields = k.ToLowerInvariant() switch
            {
                "ticket" => all.Where(f => f.Name.StartsWith("Ticket", StringComparison.Ordinal)),
                "runaway" => all.Where(f => f.Name.StartsWith("Runaway", StringComparison.Ordinal)),
                "smoke" => all.Where(f => f.Name.StartsWith("Smoke", StringComparison.Ordinal)),
                "opaque" => all.Where(f => f.Name is "Opaque" or "OpaqueCastsShadow"),
                "key" or "format" or "world" or "resourceprefix" => Array.Empty<FieldInfo>(),
                _ => typeof(AtlasMapDef).GetField(k, F) is { } fi ? new[] { fi } : null,
            };
            if (fields == null) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} unknown field '{k}' ignored"); continue; }
            foreach (var fi in fields) fi.SetValue(to, fi.GetValue(from));
        }
    }

    internal static bool TryImage(string res, out byte[] data) => Images.TryGetValue(res, out data);

    private static readonly HashSet<string> Exported = new(StringComparer.OrdinalIgnoreCase);

    private static void Export(string key, AtlasMapDef def)
    {
        string folder = _exportFolder?.Value;
        if (string.IsNullOrWhiteSpace(folder)) return;
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, key + ".base.json"), AtlasMapFile.Write(def));
            if (Exported.Add(key)) AtlasPlugin.Logger.LogInfo($"{LogPrefix} {key}: base data exported to {folder}");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} export failed: {e.Message}"); }
    }
}
