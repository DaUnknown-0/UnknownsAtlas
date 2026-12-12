// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasForeignTasks - Aufgaben aus anderen Karten (AtlasMapDef.ForeignTasks), z. B. "Make Burger" aus Airship.
//
// Die Minispiele stecken im Paket ihrer Karte. Deshalb laedt der Kartenbau das Schiff der Quellkarte per
// Addressables (synchron, einmal je Runde) und haelt es, bis die Runde endet (ShipStatus.OnDestroy): solange
// zeigen die Minispiel-Prefabs auf gueltige Grafik. Kosten: Ladezeit beim Rundenstart und der Speicher der
// Quellkarte, beides nur in Runden auf einer Karte mit solchen Aufgaben.
//
// Je Aufgabe:
//   - Task: KOPIE des NormalPlayerTask-Prefabs der Quellkarte unter einem inaktiven Halter am ShipStatus (nie
//     das Prefab selbst aendern: das Asset gilt in der naechsten Airship-Runde weiter). StartAt = Raum der
//     Karte, Index = groesster vorhandener + 1, angehaengt an dieselbe Liste (Common/Short/Long) wie in der
//     Quellkarte. Verteilung, RpcSetTasks und GetTaskById laufen damit vanilla. Achtung (06.11.): der Index hier
//     ist nur vorlaeufig. Der Host nummeriert in ShipStatus.Begin alle Listen neu (Common, Long, Short); jeder
//     Client tut nach dem Bau dasselbe (AtlasTaskDefer.RenumberLikeHost), erst dann stimmen die Nummern ueberein.
//   - Konsole: Kopie einer gewoehnlichen Skeld-Konsole der Karte (Kollider, Kontur-Material, Benutzbarkeit),
//     umgestellt auf die fremde Aufgabe, an die Lage aus Consoles[Key] gesetzt, Bild aus ConsoleSprites[Key].

using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

internal static class AtlasForeignTasks
{
    private const string LogPrefix = "[Atlas/ForeignTask]";
    private static readonly Dictionary<int, AsyncOperationHandle<GameObject>> Handles = new();
    private static GameObject _holder;

    internal static void Build(ShipStatus ship, Material outlineMat)
    {
        ReleaseCopies();            // die vorgeladenen Quellkarten bleiben (Preload), nur alte Kopien weg
        var defs = AtlasMuseumBuilder.D.ForeignTasks;
        if (defs == null || defs.Length == 0) return;
        var t0 = System.Diagnostics.Stopwatch.StartNew();

        // Vorlage fuer die Konsolen: eine schlichte Aufgaben-Konsole dieser Karte
        Console template = null;
        foreach (var c in ship.AllConsoles)
            if (c != null && c.GetIl2CppType().Name == "Console" && c.TaskTypes != null && c.TaskTypes.Length == 1) { template = c; break; }
        if (template == null) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} no console to copy, none added"); return; }

        _holder = new GameObject("AtlasForeignTasks");
        _holder.SetActive(false);
        _holder.transform.SetParent(ship.transform, false);

        int nextIndex = 0;
        foreach (var list in new[] { ship.CommonTasks, ship.ShortTasks, ship.LongTasks })
            if (list != null) foreach (var t in list) if (t != null) nextIndex = Math.Max(nextIndex, t.Index + 1);

        var consoles = ship.AllConsoles.ToList();
        int added = 0;
        foreach (var (type, shipId, key, room) in defs)
        {
            // Every entry reserves its index, loaded or not: a client whose source map failed to load
            // skipped the entry and gave every later task another index than the host (audit 21.10.).
            int myIndex = nextIndex++;
            try
            {
                var source = SourceShip(shipId);
                if (source == null) continue;
                NormalPlayerTask found = null;
                int kind = -1;
                var lists = new[] { source.CommonTasks, source.ShortTasks, source.LongTasks };
                for (int k = 0; k < 3 && found == null; k++)
                    if (lists[k] != null) foreach (var t in lists[k]) if (t != null && t.TaskType == type) { found = t; kind = k; break; }
                if (found == null) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} {type}: not in map {shipId}"); continue; }
                if (!AtlasMuseumBuilder.D.Consoles.TryGetValue(key, out var pos)) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} {type}: no slot {key}"); continue; }

                var task = Object.Instantiate(found.gameObject, _holder.transform).GetComponent<NormalPlayerTask>();
                task.name = $"Atlas_{type}";
                task.StartAt = room;
                task.Index = myIndex;
                // Reset Breakers wandert auf der Airship durch 7 Kaesten; hier steht EINE Konsole, siebenmal dasselbe ist zaeh
                // (User 29.10.): 3 Durchgaenge. Alle Clients bauen dieselbe Kopie, die Schrittzahl stimmt also ueberall.
                // Hat die Karte dafuer ein eigenes Minispiel (Kesseldruck auf der Winter-Manor), reicht EIN Durchgang
                // (User 11.12.: "Just once, not three times"); dreimal dasselbe Minispiel an derselben Stelle ist zaeh.
                if (type == TaskTypes.ResetBreakers)
                {
                    var own = AtlasMuseumBuilder.D?.CustomTasks;
                    int keep = own != null && own.ContainsKey(type) ? 1 : 3;
                    if (task.MaxStep > keep) task.MaxStep = keep;
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} {type}: {task.MaxStep} pass(es)");
                }
                switch (kind)
                {
                    case 0: ship.CommonTasks = Append(ship.CommonTasks, task); break;
                    case 1: ship.ShortTasks = Append(ship.ShortTasks, task); break;
                    default: ship.LongTasks = Append(ship.LongTasks, task); break;
                }

                var go = Object.Instantiate(template.gameObject, template.transform.parent);
                go.name = $"Atlas_{type}Console";
                // Bild und Grundflaeche der Vorlage gehoeren nicht zur neuen Konsole
                for (int i = go.transform.childCount - 1; i >= 0; i--)
                {
                    var ch = go.transform.GetChild(i);
                    if (ch.name == "Atlas_Block" || ch.name == "Atlas_ConsoleMarker") Object.DestroyImmediate(ch.gameObject);
                }
                var con = go.GetComponent<Console>();
                con.TaskTypes = new Il2CppStructArray<TaskTypes>(new[] { type });
                con.ValidTasks = new Il2CppReferenceArray<TaskSet>(0);
                con.ConsoleId = 0;
                con.Room = room;
                con.checkWalls = false;
                con.onlySameRoom = false;
                con.onlyFromBelow = false;
                AtlasMuseumBuilder.MoveTo(go.transform, pos);
                AtlasMuseumBuilder.SortLikePlayer(go.transform);
                con.Image = AtlasMuseumBuilder.ApplyBlock(go, key, con.Image, outlineMat);
                consoles.Add(con);
                Built.Add((type, task, con, key));
                added++;
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} {type} from map {shipId} ({(kind == 0 ? "common" : kind == 1 ? "short" : "long")}, index {task.Index}) at {key} ({pos.x:F1},{pos.y:F1})");
            }
            catch (Exception e) { AtlasPlugin.Logger.LogError($"{LogPrefix} {type}: {e}"); }
        }
        ship.AllConsoles = new Il2CppReferenceArray<Console>(consoles.ToArray());
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} {added} of {defs.Length} added in {t0.ElapsedMilliseconds} ms");
    }

    private static ShipStatus SourceShip(int shipId)
    {
        var t0 = System.Diagnostics.Stopwatch.StartNew();
        bool preloaded = Handles.TryGetValue(shipId, out var h);
        if (!preloaded)
        {
            if (!StartLoad(shipId, out h)) return null;
        }
        // Rundenstart vor dem Ende des Vorladens (oder ohne Lobby, Freeplay): den Rest abwarten
        if (!h.IsDone) h.WaitForCompletion();
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} map {shipId} {(preloaded ? "from the lobby preload" : "loaded")}, waited {t0.ElapsedMilliseconds} ms ({h.Status})");
        if (h.Status != AsyncOperationStatus.Succeeded || h.Result == null) return null;
        return h.Result.GetComponent<ShipStatus>();
    }

    private static bool StartLoad(int shipId, out AsyncOperationHandle<GameObject> h)
    {
        h = default;
        var prefabs = AmongUsClient.Instance?.ShipPrefabs;
        if (prefabs == null || shipId < 0 || shipId >= prefabs.Count || prefabs[shipId] == null) return false;
        h = Addressables.LoadAssetAsync<GameObject>(prefabs[shipId].RuntimeKey);
        Handles[shipId] = h;
        return true;
    }

    // ------------------------------------------------------------------ Vorladen in der Lobby
    //
    // 17.10.: Eine Plugin-Karte borgt sich eine Aufgabe der Airship. Deren Prefab wurde beim Rundenstart synchron geladen
    // (WaitForCompletion): 804 ms Stillstand im Hauptthread, der groesste Rest des Erstlade-Freezes nach den
    // vorkomprimierten Texturen. Jetzt laedt der Lobby-Takt (AtlasPreload) die Quellkarten asynchron vor;
    // ShipStatus.OnDestroy gibt sie nach der Runde frei, die Lobby laedt sie dann erneut.

    private static readonly HashSet<int> _loggedReady = new();
    private static readonly Dictionary<int, float> _preloadStart = new();

    /// <summary>Aus dem Lobby-Takt: Quellkarten der gewaehlten Karte asynchron laden, andere freigeben.</summary>
    internal static void Preload(AtlasMapDef def)
    {
        var need = new HashSet<int>();
        if (def?.ForeignTasks != null) foreach (var d in def.ForeignTasks) need.Add(d.ShipId);
        foreach (var id in new List<int>(Handles.Keys))
        {
            if (need.Contains(id) || _holder != null) continue;             // waehrend einer Runde nichts freigeben
            try { Addressables.Release(Handles[id]); } catch { }
            Handles.Remove(id);
            _loggedReady.Remove(id);
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} map {id} released (not needed by {def?.Key ?? "the vanilla map"})");
        }
        foreach (int id in need)
        {
            if (!Handles.ContainsKey(id))
            {
                if (StartLoad(id, out _)) { _preloadStart[id] = Time.time; _loggedReady.Remove(id); }
                continue;
            }
            var h = Handles[id];
            if (h.IsDone && _loggedReady.Add(id))
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} map {id} preloaded in the lobby after {Time.time - (_preloadStart.TryGetValue(id, out var s) ? s : Time.time):F1} s ({h.Status})");
        }
    }

    private static void ReleaseCopies()
    {
        try { if (_holder != null) Object.Destroy(_holder); } catch { }
        _holder = null;
        Built.Clear();
    }

    // Mehrstufige Leihaufgaben (Airship "Reset Breakers": 7 Kaesten, je Schritt nur ConsoleId == Data[Schritt]) haben auf
    // der Karte EINE Konsole mit ConsoleId 0: vanilla verweigerte sie, sobald die ausgeloste Reihenfolge einen anderen Kasten
    // verlangte (User 29.10.: "die task funktioniert nicht" nach Schritt 2 von 7). An ihrer eigenen Konsole gilt jeder Schritt.
    [HarmonyLib.HarmonyPatch]
    private static class OwnConsoleValid
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return HarmonyLib.AccessTools.DeclaredMethod(typeof(NormalPlayerTask), nameof(NormalPlayerTask.ValidConsole));
            // TowelTask checks Airship towel IDs in its own override, including during map marker lookup.
            yield return HarmonyLib.AccessTools.DeclaredMethod(typeof(TowelTask), nameof(TowelTask.ValidConsole));
        }

        private static void Postfix(NormalPlayerTask __instance, [HarmonyLib.HarmonyArgument(0)] Console console, ref bool __result)
        {
            if (__result || _holder == null || console == null || __instance == null || __instance.IsComplete) return;
            try
            {
                if (!console.name.StartsWith("Atlas_", StringComparison.Ordinal) || !__instance.name.StartsWith("Atlas_", StringComparison.Ordinal)) return;
                if (console.TaskTypes != null && console.TaskTypes.Contains(__instance.TaskType)) __result = true;
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ Autotest "sig" (Diagnostics.TaskTest = sig)
    //
    // Signatur-Tasks (Task-Rework A5): jede fremde Konsole der Karte wie ein Spieler benutzen. Alle Reiter zuteilen, je
    // Schritt hinstellen, Foto der Konsole ("world"), Minispiel oeffnen, Foto ("open"), Atlas-Minispiele spielen sich per
    // DiagAuto selbst, Vanilla-Minispiele der Quellkarte werden nach 1,8 s geschlossen und der Schritt weitergezaehlt
    // (wie "rooms"), Foto nach dem Abschluss ("done"). Log je Schritt: "[Atlas/ForeignTask] diag: OK <Typ> ..." oder FAIL.

    private static readonly List<(TaskTypes Type, NormalPlayerTask Task, Console Con, string Key)> Built = new();
    private sealed class SigJob { public NormalPlayerTask Task; public string Label; }
    private static readonly Queue<SigJob> _sigJobs = new();
    private static int _sPhase, _sOk, _sFail, _sStepBefore;
    private static float _sAt, _sDeadline, _sShotAt = -1f;
    private static string _sShotKind, _sShotTag;
    private static bool _sVanilla;
    private static Console _sCon;

    internal static void DiagBegin()
    {
        _sigJobs.Clear(); _sOk = _sFail = 0; _sPhase = 0; _sShotAt = -1f;
        try
        {
            if (Built.Count == 0)
            {
                AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL no foreign task on {AtlasMuseumBuilder.D?.Key}");
                _sPhase = 9; return;
            }
            var ids = Built.Where(b => b.Task != null).Select(b => (byte)b.Task.Index).ToArray();
            PlayerControl.LocalPlayer.Data.RpcSetTasks(new Il2CppStructArray<byte>(ids));
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: assigned {ids.Length} task(s): {string.Join(", ", Built.Select(b => $"{b.Type} #{(b.Task != null ? b.Task.Index : -1)} at {b.Key}"))}");
            _sAt = Time.time + 2.5f; _sPhase = 1;
        }
        catch (Exception e) { AtlasPlugin.Logger.LogError($"{LogPrefix} diag: assign failed: {e}"); _sPhase = 9; }
    }

    internal static bool DiagTick()
    {
        if (_sShotAt >= 0f && Time.time >= _sShotAt)
        {
            _sShotAt = -1f;
            try { AtlasTasks.Shot($"sig_{_sShotKind}", _sShotTag); } catch { }
        }
        if (_sPhase == 9) return true;
        if (Time.time < _sAt) return false;
        try
        {
            switch (_sPhase)
            {
                case 1:
                {
                    foreach (var t in PlayerControl.LocalPlayer.myTasks)
                    {
                        var n = t != null ? t.TryCast<NormalPlayerTask>() : null;
                        if (n == null || !Built.Any(b => b.Type == n.TaskType)) continue;
                        for (int s = n.taskStep; s < n.MaxStep; s++) _sigJobs.Enqueue(new SigJob { Task = n, Label = $"{n.TaskType} step {s + 1}" });
                    }
                    foreach (var b in Built)
                    {
                        bool image = false;
                        try { image = b.Con != null && b.Con.Image != null && b.Con.Image.sprite != null; } catch { }
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {b.Type} console {b.Key} image {(image ? "ok" : "MISSING")}, name '{Name(b.Type)}'");
                    }
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {_sigJobs.Count} job(s)");
                    _sPhase = 2;
                    return false;
                }
                case 2:
                {
                    if (_sigJobs.Count == 0) { _sPhase = 5; _sAt = Time.time + 1f; return false; }
                    var job = _sigJobs.Peek();
                    // Ein Minispiel, das den ganzen Task auf einmal erledigt (ticketpunch), laesst keinen weiteren Schritt uebrig
                    if (job.Task.IsComplete) { _sigJobs.Dequeue(); return false; }
                    // Ein noch offenes Minispiel (die Kamerarunde vor dem Test liess die Monitore offen, Lauf 11.12.) sperrt
                    // Bewegung und Konsolen: der erste Schritt galt dann faelschlich als "vanilla minigame opened".
                    if (Minigame.Instance != null)
                    {
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: closing a stray {Minigame.Instance.name} before {job.Label}");
                        try { Minigame.Instance.ForceClose(); } catch { }
                        _sAt = Time.time + 0.8f;
                        return false;
                    }
                    AtlasTasks.DiagCloseDialogue();     // ein offener Freeplay-Dialog sperrt Bewegung und Konsolen
                    _sCon = null;
                    foreach (var c in ShipStatus.Instance.AllConsoles)
                    {
                        if (c == null) continue;
                        PlayerTask found = null;
                        try { found = c.FindTask(PlayerControl.LocalPlayer); } catch { }
                        if (found != null && found.Pointer == job.Task.Pointer) { _sCon = c; break; }
                    }
                    if (_sCon == null)
                    {
                        AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL {job.Label}: no console takes the task (step {job.Task.taskStep}, room {job.Task.StartAt})");
                        _sFail++; _sigJobs.Dequeue(); _sAt = Time.time + 0.5f;
                        return false;
                    }
                    Vector2 at = _sCon.transform.position;
                    Vector2 stand = at + new Vector2(0f, -0.55f);
                    foreach (var o in new[] { new Vector2(0f, -0.55f), new Vector2(0f, 0.55f), new Vector2(0.55f, 0f), new Vector2(-0.55f, 0f),
                                               new Vector2(0.4f, -0.4f), new Vector2(-0.4f, -0.4f), new Vector2(0.4f, 0.4f), new Vector2(-0.4f, 0.4f) })
                    {
                        var p = at + o;
                        bool blocked = false;
                        foreach (var hit in Physics2D.OverlapCircleAll(p, 0.25f, Constants.ShipAndObjectsMask))
                            if (hit != null && !hit.isTrigger) { blocked = true; break; }
                        if (blocked || PhysicsHelpers.AnythingBetween(p, at, Constants.ShipOnlyMask, false)) continue;
                        stand = p; break;
                    }
                    PlayerControl.LocalPlayer.NetTransform.RpcSnapTo(stand + new Vector2(0f, AtlasMuseumBuilder.FeetOffset()));
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {job.Label}: walking to {_sCon.name} ({at.x:F2},{at.y:F2}) in {_sCon.Room}, standing at ({stand.x:F2},{stand.y:F2})");
                    ArmShot(job.Task.TaskType, "world", 0.8f);
                    try { PlayerControl.LocalPlayer.Visible = false; } catch { }    // fuers Foto: die Figur stuende vor der Konsole
                    _sPhase = 3; _sAt = Time.time + 1.3f;
                    return false;
                }
                case 3:
                {
                    try { PlayerControl.LocalPlayer.Visible = true; } catch { }
                    var job = _sigJobs.Peek();
                    float d = _sCon.CanUse(PlayerControl.LocalPlayer.Data, out bool can, out bool could);
                    _sStepBefore = job.Task.taskStep;
                    AtlasMinigame.DiagAuto = true;
                    // Rest eines frueheren Minispiel-Tests ohne passenden Task: hier gehoert der Task dem Spieler, also gutschreiben
                    AtlasMinigame.DiagNoComplete = false;
                    _sCon.Use();
                    string mg = Minigame.Instance != null ? Minigame.Instance.name : "none";
                    _sVanilla = Minigame.Instance != null && Minigame.Instance.TryCast<AtlasMinigame>() == null;
                    Vector2 feet = PlayerControl.LocalPlayer.GetTruePosition();
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {job.Label}: CanUse {can}, could {could}, dist {d:F2}, player at ({feet.x:F2},{feet.y:F2}), minigame {mg}{(_sVanilla ? " (vanilla)" : "")}");
                    {
                        string line = ListLine(job.Task);
                        bool named = line.Contains(Name(job.Task.TaskType), StringComparison.Ordinal);
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {(named ? "OK" : "FAIL")} list line of {job.Task.TaskType} before the step: '{line}'");
                        if (!named) _sFail++;
                    }
                    ArmShot(job.Task.TaskType, "open", 1.2f);
                    _sPhase = 4; _sAt = Time.time + (_sVanilla ? 1.8f : 0.5f); _sDeadline = Time.time + 60f;
                    return false;
                }
                case 4:
                {
                    if (!_sVanilla && Minigame.Instance != null && Time.time < _sDeadline) return false;
                    bool opened = Minigame.Instance != null || !_sVanilla;
                    if (Minigame.Instance != null) { try { Minigame.Instance.ForceClose(); } catch { } }
                    AtlasMinigame.DiagAuto = false;
                    var job = _sigJobs.Dequeue();
                    var t = job.Task;
                    string how = "";
                    if (_sVanilla && opened && t.taskStep == _sStepBefore && !t.IsComplete)
                    {
                        if (t.ShowTaskStep) t.NextStep();
                        else for (int guard = 0; guard < 64 && !t.IsComplete; guard++) t.NextStep();
                        how = " (vanilla minigame opened, step advanced by the test)";
                    }
                    bool ok = t.taskStep > _sStepBefore || t.IsComplete;
                    if (ok) _sOk++; else _sFail++;
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {(ok ? "OK" : "FAIL")} {t.TaskType} '{Name(t.TaskType)}' {job.Label}{how}: step {_sStepBefore} -> {t.taskStep} of {t.MaxStep}, complete {t.IsComplete}");
                    // Die Zeile der Aufgabenliste, wie der Spieler sie liest (mit Farbmarken): manche Leihaufgaben schreiben sie
                    // selbst (Pick Up Towels) und zeigten Namen und Zaehler der Quellkarte.
                    // Nach der letzten Aufgabe teilt Freeplay sofort neu zu: das alte Aufgabenobjekt ist dann schon zerstoert und
                    // schreibt keine gueltige Zeile mehr (Laeufe 12.12.). Der Name wurde vorher beim Oeffnen geprueft.
                    if (t == null)
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: list line of {job.Label} after the step not checked, the task object was already replaced");
                    else
                    {
                        string line = ListLine(t);
                        bool named = line.Contains(Name(t.TaskType), StringComparison.Ordinal);
                        bool green = !t.IsComplete || line.Contains("00DD00", StringComparison.OrdinalIgnoreCase);
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {(named && green ? "OK" : "FAIL")} list line of {t.TaskType} after the step: '{line}'");
                        if (!(named && green)) _sFail++;
                    }
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: towel text patch: {AtlasMuseumBuilder.TowelTextState()}");
                    ArmShot(t.TaskType, "done", 0.6f);
                    _sPhase = 2; _sAt = Time.time + 1.2f;
                    return false;
                }
                case 5:
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: done, {_sOk} step(s) OK, {_sFail} failed");
                    _sPhase = 9;
                    return true;
            }
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"{LogPrefix} diag: {e}");
            AtlasMinigame.DiagAuto = false;
            if (_sigJobs.Count > 0) { var j = _sigJobs.Dequeue(); _sFail++; AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: FAIL {j.Label}: exception"); _sPhase = 2; _sAt = Time.time + 0.8f; return false; }
            _sPhase = 9; return true;
        }
        return false;
    }

    private static void ArmShot(TaskTypes type, string tag, float delay)
    {
        _sShotKind = type.ToString(); _sShotTag = tag; _sShotAt = Time.time + delay;
    }

    private static string ListLine(PlayerTask t)
    {
        try
        {
            var sb = new Il2CppSystem.Text.StringBuilder();
            t.AppendTaskText(sb);
            return sb.ToString().Trim();
        }
        catch (Exception e) { return "?" + e.Message; }
    }

    private static string Name(TaskTypes type)
    {
        var names = AtlasMuseumBuilder.D?.TaskNames;
        return names != null && names.TryGetValue(type, out var n) ? n : type.ToString();
    }

    private static Il2CppReferenceArray<NormalPlayerTask> Append(Il2CppReferenceArray<NormalPlayerTask> list, NormalPlayerTask t)
    {
        var l = list != null ? list.ToList() : new List<NormalPlayerTask>();
        l.Add(t);
        return new Il2CppReferenceArray<NormalPlayerTask>(l.ToArray());
    }

    /// <summary>Runde vorbei (oder neuer Bau): Kopien weg, Quellkarten freigeben.</summary>
    internal static void Release()
    {
        try { if (_holder != null) Object.Destroy(_holder); } catch { }
        _holder = null;
        Built.Clear();
        foreach (var h in Handles.Values) try { Addressables.Release(h); } catch { }
        Handles.Clear();
        _loggedReady.Clear();
    }
}
