// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasHandshake - wer in der Lobby welches Atlas hat, und ob die Karte in der Runde wirklich steht.
//
// Atlas-Karten sind Relocate-in-Place auf der Skeld: wer Atlas nicht (oder in einer anderen Version)
// hat, spielt auf der echten Skeld, waehrend alle anderen durchs Museum laufen; fuer ihn gehen die
// anderen durch Waende. Deshalb:
//   1. Versions-Abgleich ueber RPC 237 Op 8 (jeder an alle): Version mit allen vier Stellen und ob der
//      Kartenbau eingeschaltet ist. Der Absender kommt aus dem Transport (OwnerId), nie aus dem Payload.
//   2. Ist eine Atlas-Karte gewaehlt und passt nicht jeder, steht ueber dem Startknopf des Hosts, wer
//      fehlt, und BeginGame wird gesperrt (Prefix false ueberspringt das Original). Vanilla-Karten
//      bleiben frei, dort braucht niemand Atlas.
//   3. Selbsttest in der Runde: soll eine Atlas-Karte stehen und tut es nicht (Bau gescheitert, wie am
//      23.09. durch den Phantom-GameStartManager), bekommt der Spieler eine Meldung, und ein Gast meldet
//      es dem Host (Op 9), damit der sieht, wer auf der falschen Karte spielt.
//   4. Der Abgleich erscheint als Spalte "Atlas" in der Mod-Check-Uebersicht von Forgotten Fixes
//      (AppDomain-Vertrag TORMods.Handshake.*), aber nur solange eine Atlas-Karte gewaehlt ist: sonst
//      waere in jeder Vanilla-Lobby jeder ohne Atlas rot markiert.
// Clients bis 0.3.0.5 kennen Op 8/9 nicht, ignorieren sie und senden selbst nichts. Sie gelten als
// "fehlt oder veraltet", was fuer eine Atlas-Karte auch stimmt.

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Hazel;
using UnityEngine;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasHandshake
{
    private const string LogPrefix = "[Atlas/Handshake]";
    internal const byte OpHello = 8, OpBuildFailed = 9;
    private const string Guid = AtlasPlugin.Id;
    private const string BoardRegistry = "TORMods.Handshake.Registry";
    private const string BoardPrefix = "TORMods.Handshake.";
    private const char StatusSep = '\u001f';
    private const string Marker = "Unknown's Atlas";

    private readonly struct Peer
    {
        public readonly Version Version;
        public readonly bool Enabled;
        /// <summary>Karten anderer Plugins: Schluessel -> Inhaltsversion. null = Client vor dieser Erweiterung.</summary>
        public readonly Dictionary<string, string> Maps;
        /// <summary>Kartenkorrekturen (AtlasLive) fuer LiveKey: Pruefsumme oder "none"; null = Client ohne diese Erweiterung.</summary>
        public readonly string LiveKey, LiveHash;
        public Peer(Version version, bool enabled, Dictionary<string, string> maps, string liveKey = null, string liveHash = null)
        { Version = version; Enabled = enabled; Maps = maps; LiveKey = liveKey; LiveHash = liveHash; }
    }

    private static Dictionary<string, string> LocalExternalMaps()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in AtlasSelection.ExternalMaps) d[m.Key] = m.ContentVersion ?? "";
        return d;
    }

    private static readonly Dictionary<int, Peer> Peers = new();
    private static readonly Dictionary<int, float> BuildFailedAt = new();
    private static bool _sent, _boardDirty = true, _boardListed;
    private static float _resendAt, _nextCheck, _joinedAt, _sentAt, _answerAt = -1f;
    private static string _sentWhat;
    private static List<string> _warn = new();
    private static string _warnText;

    private static bool AmHost
    {
        get { var c = AmongUsClient.Instance; return Fast.Alive(c) && c.AmHost; }
    }
    private static bool Online => AmongUsClient.Instance != null && AmongUsClient.Instance.NetworkMode != NetworkModes.FreePlay;
    private static bool LocalEnabled => AtlasPlugin.CfgEnabled is { Value: true } && AtlasPlugin.CfgBuildPocMap is { Value: true };
    // Only a Skeld lobby builds an Atlas map; on any other map the choice does nothing (Opus audit 2026-10-02).
    private static bool AtlasMapChosen => AtlasSelection.CurrentKey != null && AtlasSelection.LobbyOnSkeld();

    private static Version Norm(Version v) =>
        new(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));
    private static Version Local => Norm(AtlasPlugin.Version);
    private static string Fmt(Version v) => v.Revision > 0 ? v.ToString(4) : v.ToString(3);

    // ------------------------------------------------------------------ Netz

    private static void SendHello()
    {
        var ac = AmongUsClient.Instance;
        if (ac == null || PlayerControl.LocalPlayer == null) return;
        var v = Local;
        var maps = LocalExternalMaps();
        string liveKey = AtlasSelection.CurrentKey ?? "";
        string liveHash = AtlasLive.HashOf(AtlasSelection.CurrentKey) ?? (ac.AmHost && !AtlasLive.HostPending(AtlasSelection.CurrentKey) ? AtlasLive.None : "");
        string liveSha = AtlasLive.ShaOf(AtlasSelection.CurrentKey);
        _sentWhat = HelloContent();
        _sentAt = Time.unscaledTime;
        _answerAt = -1f;
        Peers[ac.ClientId] = new Peer(v, LocalEnabled, maps, liveKey, liveHash);
        _boardDirty = true;
        AtlasWorld.Send(OpHello, w =>
        {
            w.Write((byte)v.Major); w.Write((byte)v.Minor); w.Write((byte)v.Build); w.Write((byte)v.Revision);
            w.Write(LocalEnabled);
            // Erweiterung (aeltere Clients lesen nur bis hier): Karten anderer Plugins mit Inhaltsversion
            w.Write((byte)Math.Min(maps.Count, 255));
            int n = 0;
            foreach (var kv in maps) { if (n++ >= 255) break; w.Write(kv.Key); w.Write(kv.Value); }
            // Erweiterung 1.2.1 (aeltere Clients lesen nur bis hier): Kartenkorrekturen der gewaehlten Karte.
            // Beim Host ist das die Vorgabe fuer alle (Commit + Pruefsumme), bei Gaesten ihr geladener Stand.
            w.Write(liveKey); w.Write(liveSha); w.Write(liveHash);
        });
    }

    /// <summary>Alles, was im Hallo steht, dazu der Host: aendert sich etwas davon, wird neu gesendet.</summary>
    private static string HelloContent()
    {
        var ac = AmongUsClient.Instance;
        string key = AtlasSelection.CurrentKey;
        return string.Join("|", ac.HostId, LocalEnabled, key, AtlasLive.HashOf(key), AtlasLive.ShaOf(key), AtlasLive.HostPending(key),
                           string.Join(",", AtlasSelection.ExternalMaps.Select(m => m.Key + "=" + m.ContentVersion)));
    }

    /// <summary>
    /// Wann das Hallo in der Lobby neu geht (bis 1.2.1 alle 5 s, bei 15 Personen dauernder Verkehr): sofort, wenn sich
    /// sein Inhalt geaendert hat, in den ersten 20 s nach dem Beitritt alle 5 s, danach nur als Sicherheitsnetz alle 45 s.
    /// Der Empfaenger behaelt den Stand bis zum Verlassen der Lobby (Peers), auch aeltere Versionen.
    /// </summary>
    private static bool HelloDue(float now)
    {
        if (now < _resendAt) return false;
        _resendAt = now + 1f;
        return now - _sentAt >= (now - _joinedAt < 20f ? 5f : 45f) || HelloContent() != _sentWhat;
    }

    /// <summary>The local map list changed (a map of another plugin joined late): the next lobby tick sends the hello again.</summary>
    internal static void Resend() { _sent = false; _nextCheck = 0f; }

    /// <summary>Aus AtlasWorld.PlayerControl_HandleRpc_Postfix (Kanal 237), vor dessen Active-Pruefung.</summary>
    internal static void Receive(byte op, PlayerControl sender, MessageReader reader)
    {
        var ac = AmongUsClient.Instance;
        if (ac == null || sender == null) return;
        switch (op)
        {
            case OpHello:
            {
                byte a = reader.ReadByte(), b = reader.ReadByte(), c = reader.ReadByte(), d = reader.ReadByte();
                bool enabled = reader.ReadBoolean();
                Dictionary<string, string> maps = null;
                if (reader.BytesRemaining > 0)
                {
                    maps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    int count = reader.ReadByte();
                    for (int i = 0; i < count && reader.BytesRemaining > 0; i++) maps[reader.ReadString()] = reader.ReadString();
                }
                string liveKey = null, liveSha = null, liveHash = null;
                if (reader.BytesRemaining > 0)
                {
                    liveKey = reader.ReadString(); liveSha = reader.ReadString(); liveHash = reader.ReadString();
                    if (UnknownsNet.SenderIsHost(sender) && !ac.AmHost) AtlasLive.FromHost(liveKey, liveSha, liveHash);
                }
                bool known = Peers.ContainsKey(sender.OwnerId);
                Peers[sender.OwnerId] = new Peer(new Version(a, b, c, d), enabled, maps, liveKey, liveHash);
                _boardDirty = true;
                // Wer zum ersten Mal gruesst, steht jetzt sicher in der Lobby: ihm den eigenen Stand sagen
                // (2 s sammeln: nach einer Runde gruessen alle auf einmal)
                if (!known && _answerAt < 0f) _answerAt = Time.unscaledTime + 2f;
                break;
            }
            case OpBuildFailed when ac.AmHost:
            {
                // Drossel: ein ehrlicher Client meldet einmal je Runde; mehr als eine Meldung je Absender
                // und 30 s waere nur Spam im Host-Chat.
                if (BuildFailedAt.TryGetValue(sender.OwnerId, out float last) && Time.time - last < 30f) break;
                BuildFailedAt[sender.OwnerId] = Time.time;
                var def = AtlasPlugin.SelectedMap();
                string who = sender.Data != null ? sender.Data.PlayerName : $"#{sender.OwnerId}";
                AtlasPlugin.Logger.LogError($"{LogPrefix} {who} reports: Atlas map was NOT built on their client");
                Notify($"{who} is not on {(def != null ? def.DisplayName : "the Atlas map")}: the map failed to build for them");
                break;
            }
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
    internal static void AmongUsClient_OnGameJoined_Postfix()
    {
        RoundLog.Flush();                                       // Runde vorzeitig verlassen: hier ist sie sicher vorbei
        Peers.Clear();
        BuildFailedAt.Clear();
        _sent = false;
        _joinedAt = Time.unscaledTime;
        _extraSince = -1f;
        _extraText = null;
        _boardDirty = true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerJoined))]
    internal static void AmongUsClient_OnPlayerJoined_Postfix()
    {
        if (PlayerControl.LocalPlayer != null) SendHello();
        // A newcomer does not know where the vehicles stand or who is up on the lookout (audit
        // 04.10.): the host sends the vehicles, everyone on the lookout says so again.
        try
        {
            if (AtlasMuseumBuilder.Active)
            {
                AtlasFerry.HostSyncAll();
                AtlasLookout.Reannounce();
            }
        }
        catch { }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
    internal static void GameStartManager_Start_Postfix() => _sent = false;

    // ------------------------------------------------------------------ Abgleich

    /// <summary>Alle Spieler, deren Atlas nicht zu meinem passt, mit Grund. Leer = alle passen.</summary>
    internal static List<string> Mismatches()
    {
        var list = new List<string>();
        var ac = AmongUsClient.Instance;
        if (ac == null || ac.allClients == null) return list;
        var local = Local;
        // A map of another plugin needs that plugin's map (same content version) on every client as well.
        string extKey = AtlasSelection.CurrentIsExternal ? AtlasSelection.CurrentKey : null;
        string extVer = null, extName = null;
        if (extKey != null)
        {
            LocalExternalMaps().TryGetValue(extKey, out extVer);
            extName = AtlasPlugin.SelectedMap()?.DisplayName ?? extKey;
        }
        // The host checks itself too (Opus audit 2026-10-02): with BuildPocMap off the host stays on the
        // plain Skeld while every guest builds the Atlas map - walls, vents and consoles in different
        // places, noticed only by the self-check 3 s into the round.
        // Kartenkorrekturen (AtlasLive): alle muessen den Stand des Hosts geladen haben.
        string liveKey = AtlasSelection.CurrentKey;
        if (AtlasLive.HostPending(liveKey)) list.Add("checking the map for corrections");
        string liveHash = AtlasLive.HashOf(liveKey) ?? AtlasLive.None;
        if (!LocalEnabled)
        {
            string me = PlayerControl.LocalPlayer != null && PlayerControl.LocalPlayer.Data != null ? PlayerControl.LocalPlayer.Data.PlayerName : "host";
            list.Add($"{me} (you): Atlas map building switched off in your config");
        }
        for (int i = 0; i < ac.allClients.Count; i++)
        {
            var c = ac.allClients[i];
            if (c == null || c.Id == ac.ClientId) continue;
            // Still connecting (no character yet): blocks the start like a missing mod (audit 04.10.:
            // skipped, a newcomer who joined a second before the start played on the Skeld).
            if (c.Character == null)
            {
                if (!Peers.ContainsKey(c.Id)) list.Add($"#{c.Id}: still connecting");
                continue;
            }
            if (c.Character == PlayerControl.LocalPlayer) continue;
            string name = c.Character.Data != null ? c.Character.Data.PlayerName : $"#{c.Id}";
            if (!Peers.TryGetValue(c.Id, out var p)) list.Add($"{name}: Unknown's Atlas missing or outdated");
            else if (p.Version != local) list.Add($"{name}: Atlas v{Fmt(p.Version)} (host v{Fmt(local)})");
            else if (!p.Enabled) list.Add($"{name}: Atlas map building switched off");
            else if (liveKey != null && !AtlasLive.HostPending(liveKey) && (p.LiveHash == null
                         ? liveHash != AtlasLive.None
                         : !string.Equals(p.LiveKey, liveKey, StringComparison.OrdinalIgnoreCase) || p.LiveHash != liveHash))
                list.Add($"{name}: still loading the map corrections");
            else if (extKey != null)
            {
                if (p.Maps == null || !p.Maps.TryGetValue(extKey, out var pv)) list.Add($"{name}: {extName} not installed");
                else if (!string.Equals(pv, extVer, StringComparison.Ordinal)) list.Add($"{name}: {extName} v{pv} (host v{extVer})");
            }
        }
        return list;
    }

    /// <summary>Vanilla-Krisen (AtlasVanillaCrisis): jeder Mitspieler braucht dieselbe Atlas-Version, sonst sieht er die
    /// Krise nicht und kann sie nicht beheben. Der Kartenbau-Schalter spielt hier keine Rolle. Leer = alle passen.</summary>
    internal static List<string> VersionMismatches()
    {
        var list = new List<string>();
        var ac = AmongUsClient.Instance;
        if (ac == null || ac.allClients == null) return list;
        var local = Local;
        for (int i = 0; i < ac.allClients.Count; i++)
        {
            var c = ac.allClients[i];
            if (c == null || c.Id == ac.ClientId || c.Character == null || c.Character == PlayerControl.LocalPlayer) continue;
            string name = c.Character.Data != null ? c.Character.Data.PlayerName : $"#{c.Id}";
            if (!Peers.TryGetValue(c.Id, out var p)) list.Add($"{name}: Unknown's Atlas missing or outdated");
            else if (p.Version != local) list.Add($"{name}: Atlas v{Fmt(p.Version)} (host v{Fmt(local)})");
        }
        return list;
    }

    // Lobby: Hallo senden, Mod-Check-Spalte pflegen, beim Host die Warnung ueber dem Startknopf.
    // Priority.Low: nach TORs Postfix, der GameStartText jeden Frame neu setzt oder leert.
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
    [HarmonyPriority(Priority.Low)]
    internal static void GameStartManager_Update_Postfix(GameStartManager __instance)
    {
        try
        {
            float now = Time.unscaledTime;
            bool chosen = AtlasMapChosen;
            if (PlayerControl.LocalPlayer != null && (!_sent || (_answerAt >= 0f && now >= _answerAt) || (chosen && HelloDue(now)))) { _sent = true; SendHello(); }
            PublishBoard(chosen);
            if (!chosen && AmHost && Online && __instance != null && __instance.startState != GameStartManager.StartingStates.Countdown)
            {
                BlockStartButton(__instance, false);
                string extra = ExtraSabotageText(now);
                if (extra == null) RestoreText(__instance); else ShowText(__instance, extra);
                return;
            }
            if (!chosen || !AmHost || !Online || __instance == null) { BlockStartButton(__instance, false); RestoreText(__instance); return; }
            if (__instance.startState == GameStartManager.StartingStates.Countdown) { RestoreText(__instance); return; }
            if (now >= _nextCheck) { _nextCheck = now + 0.25f; _warn = Mismatches(); _warnText = null; }
            BlockStartButton(__instance, _warn.Count > 0);
            if (_warn.Count == 0) { RestoreText(__instance); return; }
            // TOR setzt den Text jeden Frame zurueck: zusammengebaut wird nur nach einer neuen Pruefung
            if (_warnText == null)
            {
                var def = AtlasPlugin.SelectedMap();
                _warnText = $"<color=#FFA500FF>{Marker}: {(def != null ? def.DisplayName : "Atlas map")} selected, start blocked until everyone has Atlas v{Fmt(Local)}</color>\n" +
                         $"<color=#FF0000FF>{string.Join("\n", _warn)}</color>";
            }
            ShowText(__instance, _warnText);
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} lobby tick: {e.Message}"); _nextCheck = Time.unscaledTime + 5f; }
    }

    private static void ShowText(GameStartManager g, string warning)
    {
        var text = g.GameStartText;
        if (!Fast.Alive(text)) return;
        string had = text.text;
        if (had != null && had.Contains(Marker)) return;
        text.text = string.IsNullOrEmpty(had) ? warning : had + "\n" + warning;
        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 tl = cam.ViewportToWorldPoint(new Vector3(0f, 1f, 10f));
            tl.z = text.transform.position.z;
            text.transform.position = tl + new Vector3(0.7f, -0.5f, 0f);
        }
        if (!_textStyled) { _textStyled = true; _origAlign = text.alignment; _origPivot = text.rectTransform.pivot; }
        text.alignment = TMPro.TextAlignmentOptions.TopLeft;
        text.rectTransform.pivot = new Vector2(0f, 1f);
        g.GameStartTextParent.SetActive(true);
    }

    private static float _extraSince = -1f, _extraCheckAt;
    private static string _extraText;

    /// <summary>Vanilla-Karte mit eingeschalteten Zusatz-Sabotagen: wegen wem sie in der naechsten Runde ausfallen
    /// (AtlasVanillaCrisis.HostPrepare). null = alles in Ordnung. Erst nach 6 s, wer eben beitritt, hat noch nicht gegruesst.</summary>
    private static string ExtraSabotageText(float now)
    {
        if (now < _extraCheckAt) return _extraText;
        _extraCheckAt = now + 1f;
        _extraText = null;
        var who = AtlasVanillaCrisis.Wanted() ? VersionMismatches() : null;
        if (who == null || who.Count == 0) { _extraSince = -1f; return null; }
        if (_extraSince < 0f) _extraSince = now;
        if (now - _extraSince < 6f) return null;
        return _extraText = $"<color=#FFA500FF>{Marker}: extra sabotages stay off until everyone has Atlas v{Fmt(Local)}</color>\n" +
                            $"<color=#FFD27FFF>{Shortened(who, "\n")}</color>";
    }

    /// <summary>Hoechstens drei Eintraege, der Rest als Zahl.</summary>
    internal static string Shortened(List<string> who, string between) =>
        who.Count <= 4 ? string.Join(between, who) : string.Join(between, who.Take(3)) + $"{between}and {who.Count - 3} more";

    // Der Start-Knopf selbst wird gesperrt (Opus-Audit 2026-10-02): der BeginGame-Prefix unten
    // ueberspringt nur das Original, TORs eigener BeginGame-Prefix lief trotzdem und wuerfelte bei
    // jedem verweigerten Klick eine neue dynamische Karte (und ggf. ein anderes Preset). Ein Klick,
    // der gar nicht erst ankommt, loest nichts davon aus. Zurueck nur, was Atlas selbst gesperrt hat.
    private static bool _startBlockedByUs;

    // The warning re-styles GameStartText (top-left); TOR only resets position and scale, so the later
    // "Starting in N" countdown stayed off-centre (Opus audit 2026-10-02). Put back what we changed.
    private static bool _textStyled;
    private static TMPro.TextAlignmentOptions _origAlign;
    private static Vector2 _origPivot;

    private static void RestoreText(GameStartManager g)
    {
        if (!_textStyled) return;
        try
        {
            var text = g != null ? g.GameStartText : null;
            if (text == null) return;
            text.alignment = _origAlign;
            text.rectTransform.pivot = _origPivot;
            _textStyled = false;
        }
        catch { }
    }

    private static void BlockStartButton(GameStartManager g, bool block)
    {
        try
        {
            if (!block && !_startBlockedByUs) return;
            if (g == null || g.StartButton == null) return;
            var col = g.StartButton.GetComponent<Collider2D>();
            if (col == null) return;
            if (col.enabled == block) col.enabled = !block;
            _startBlockedByUs = block;
        }
        catch { }
    }

    // Start sperren, solange eine Atlas-Karte gewaehlt ist und nicht jeder dasselbe Atlas hat.
    // HarmonyX fuehrt alle Prefixe aus (auch AtlasSelections Broadcast); false ueberspringt das Original.
    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
    internal static bool GameStartManager_BeginGame_Prefix()
    {
        try
        {
            if (!AmHost || !Online || !AtlasMapChosen) return true;
            var bad = Mismatches();
            if (bad.Count == 0) return true;
            Notify($"Start blocked: not everyone has Unknown's Atlas v{Fmt(Local)} ({string.Join(", ", bad.Select(b => b.Split(':')[0]))})");
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} start blocked: {string.Join(" | ", bad)}");
            return false;
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} start gate: {e.Message}"); return true; }
    }

    // ------------------------------------------------------------ Mod-Check-Spalte (Forgotten Fixes)

    private static void PublishBoard(bool chosen)
    {
        try
        {
            if (!chosen) { if (_boardListed) Unlist(); return; }
            if (_boardListed && !_boardDirty) return;
            var status = new Dictionary<int, string>();
            var local = Local;
            foreach (var kv in Peers)
            {
                if (!kv.Value.Enabled) continue;                     // Kartenbau aus = wie fehlend
                int d = local.CompareTo(kv.Value.Version);
                status[kv.Key] = (d > 0 ? "old" : d < 0 ? "new" : "ok") + StatusSep + Fmt(kv.Value.Version);
            }
            AppDomain.CurrentDomain.SetData(BoardPrefix + Guid + ".name", "Atlas");
            AppDomain.CurrentDomain.SetData(BoardPrefix + Guid + ".status", status);
            var reg = AppDomain.CurrentDomain.GetData(BoardRegistry) as string ?? "";
            if (!reg.Split(',').Contains(Guid))
                AppDomain.CurrentDomain.SetData(BoardRegistry, reg == "" ? Guid : reg + "," + Guid);
            _boardListed = true;
            _boardDirty = false;
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} board publish: {e.Message}"); }
    }

    private static void Unlist()
    {
        // Der Registry-String wird ersetzt, nie veraendert (Leser vergleichen per Referenz)
        var reg = AppDomain.CurrentDomain.GetData(BoardRegistry) as string ?? "";
        AppDomain.CurrentDomain.SetData(BoardRegistry, string.Join(",", reg.Split(',').Where(g => g.Length > 0 && g != Guid)));
        AppDomain.CurrentDomain.SetData(BoardPrefix + Guid + ".status", null);
        _boardListed = false;
        _boardDirty = true;
    }

    // ------------------------------------------------------------------ Selbsttest in der Runde

    private static ShipStatus _seenShip, _checkedShip;
    private static float _seenAt, _diagDoneAt = -1f;

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void HudManager_Update_Postfix()
    {
        try
        {
            if (_diagDoneAt >= 0f) DiagFinish();
            var ship = ShipStatus.Instance;
            if (!Fast.Alive(ship)) { _seenShip = _checkedShip = null; return; }
            if (_checkedShip is not null && _checkedShip.Pointer == ship.Pointer) return;   // in dieser Runde schon geprueft
            float now = AtlasFrame.Now;
            if (_seenShip is null || _seenShip.Pointer != ship.Pointer) { _seenShip = ship; _seenAt = now; }
            if (now - _seenAt < 3f) return;
            _checkedShip = ship;
            var def = AtlasPlugin.SelectedMap();
            if (def != null && AtlasMuseumBuilder.Active) { TaskConsoleCheck(ship, def.DisplayName); return; }
            if (def == null || !AtlasMuseumBuilder.IsSkeld(ship) || AtlasMuseumBuilder.Active) return;

            AtlasPlugin.Logger.LogError($"{LogPrefix} self check: {def.DisplayName} was selected but NOT built - this client plays the plain Skeld");
            Notify($"Unknown's Atlas: {def.DisplayName} could not be built, you are on the plain Skeld. Please leave and send your BepInEx log to the host.");
            if (!AmHost) AtlasWorld.Send(OpBuildFailed, null);
            if (DiagBuildFail) _diagDoneAt = Time.time + 2f;
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} self check: {e.Message}"); }
    }

    /// <summary>Map check 3 s into the round: every task the map can hand out needs a console that takes it,
    /// otherwise the crew can never win by tasks. Log only, the lists stay as the map built them.</summary>
    private static void TaskConsoleCheck(ShipStatus ship, string mapName)
    {
        try
        {
            var have = new HashSet<TaskTypes>();
            var consoles = ship.AllConsoles;
            if (consoles == null) return;
            foreach (var c in consoles)
            {
                if (c == null) continue;
                if (c.TaskTypes != null) foreach (var t in c.TaskTypes) have.Add(t);
                if (c.ValidTasks != null) foreach (var set in c.ValidTasks) if (set != null) have.Add(set.taskType);
            }
            var missing = new List<string>();
            void Scan(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<NormalPlayerTask> list)
            {
                if (list == null) return;
                foreach (var t in list)
                    if (t != null && !have.Contains(t.TaskType) && !missing.Contains(t.TaskType.ToString())) missing.Add(t.TaskType.ToString());
            }
            Scan(ship.CommonTasks); Scan(ship.ShortTasks); Scan(ship.LongTasks);
            if (missing.Count > 0)
                AtlasPlugin.Logger.LogError($"{LogPrefix} map check: {mapName} hands out tasks without any console: {string.Join(", ", missing)} - a task win is impossible until the map removes them");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} map check: {e.Message}"); }
    }

    internal static void Notify(string msg)
    {
        try
        {
            // kommt auch aus Nachrichten: HudManager.Instance baut ohne HUD (Menue, Szenenwechsel) ein leeres Phantom
            var hud = HudManager.InstanceExists ? HudManager.Instance : null;
            if (hud != null && hud.Notifier != null) hud.Notifier.AddDisconnectMessage(msg);
        }
        catch { }
    }

    // ------------------------------------------------------------------ Diagnose

    /// <summary>TaskTest "buildfail": der Bau wird uebersprungen, der Selbsttest muss anschlagen.</summary>
    internal static bool DiagBuildFail =>
        AtlasMapShot.AutotestRun &&
        string.Equals(AtlasPlugin.CfgTaskTest?.Value?.Trim(), "buildfail", StringComparison.OrdinalIgnoreCase);

    private static void DiagFinish()
    {
        if (_diagDoneAt < 0f || Time.time < _diagDoneAt) return;
        _diagDoneAt = -1f;
        try
        {
            string dir = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "AtlasShots");
            System.IO.Directory.CreateDirectory(dir);
            string file = System.IO.Path.Combine(dir, $"task_buildfail_{DateTime.Now:HHmmss}.png");
            ScreenCapture.CaptureScreenshot(file);
            AtlasPlugin.Logger.LogInfo($"[Atlas/Task] diag shot -> {file}");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag shot: {e.Message}"); }
        AtlasPlugin.Logger.LogInfo("[Atlas/Task] diag: all done");
    }
}
