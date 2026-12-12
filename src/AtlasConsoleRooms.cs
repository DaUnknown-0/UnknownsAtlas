// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasConsoleRooms - eine Skeld-Konsole darf in einem anderen Kartenraum stehen als in ihrem Skeld-Raum (04.12.).
//
// Bis dahin behielt jede Konsole ihr Console.Room, und jedes Layout musste sie in den Raum stellen, dessen SystemTypes
// ihr Skeld-Raum ist. Jetzt gilt die Lage: liegt eine Konsole in einer Raumflaeche (AtlasMapDef.Rooms) mit anderem
// SystemTypes, bekommt sie beim Bau dessen Raum. Das gilt fuer C#-Karten, Kartendateien und Karten anderer Mods
// gleichermassen, weil alle dieselbe AtlasMapDef bauen. Jeder Client baut aus denselben Daten, die Zuordnung ist ueberall
// gleich; kein Netzcode. Sabotage-Konsolen (ihr Raum wird nirgends angezeigt) und Vents bleiben, wie sie sind.
//
// Was im Spiel am Raum haengt (gelesen in GameAssembly.dll, docs/il2cpp-disasm, AU 2024.11.26):
//   - FixWiring: Initialize und UpdateArrowAndLocation setzen StartAt = Room der Konsole mit ConsoleId Data[Schritt].
//     Folgt der Konsole von selbst.
//   - DivertPower Schritt 2: DivertPowerTask.ValidConsole verlangt console.Room == TargetSystem. TargetSystem steht im
//     Task-Prefab (je Zielraum ein Prefab). -> Kopie des Prefabs mit neuem TargetSystem.
//   - UploadData Schritt 1 (Download): UploadDataTask.ValidConsole verlangt console.Room == StartAt aus dem Prefab
//     (je Download-Raum ein Prefab). -> Kopie mit neuem StartAt.
//   - EmptyGarbage Schritt 1: NormalPlayerTask.ValidConsole verlangt console.Room == StartAt (je Startraum ein Prefab).
//     -> Kopie mit neuem StartAt.
//   - AlignEngineOutput: UpdateArrowAndLocation schreibt StartAt fest als LowerEngine (Konsole 1) bzw. UpperEngine
//     (Konsole 0). -> AlignRoomPatch ersetzt das durch den Raum der jeweiligen Konsole.
//   - Alle anderen (Fuel, Swipe, Sample, ...): UpdateArrowAndLocation setzt StartAt = Room der gefundenen Konsole.
//
// Die Kopien liegen wie bei AtlasForeignTasks unter einem inaktiven Halter am ShipStatus und ersetzen das Prefab an
// SEINEM Platz in Common/Short/LongTasks (gleicher Index, gleiche Reihenfolge; RenumberLikeHost zaehlt danach gleich).
// Die Skeld-Prefabs selbst bleiben unberuehrt (Assets, die naechste Skeld-Runde soll vanilla sein).

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasConsoleRooms
{
    private const string LogPrefix = "[Atlas/Rooms]";
    private const float MinTaskDistance = 2.0f;

    private static GameObject _holder;
    /// <summary>Raum der Align-Konsolen je ConsoleId, nur wenn eine davon umgezogen ist (sonst leer: AlignRoomPatch tut nichts).</summary>
    private static readonly Dictionary<int, SystemTypes> AlignRooms = new();
    /// <summary>Kopierte Task-Prefabs dieser Runde (fuer die Diagnose).</summary>
    internal static readonly List<(NormalPlayerTask Task, string What)> Copies = new();
    /// <summary>Umgezogene Konsolen dieser Runde: Schluessel -> (Skeld-Raum, neuer Raum).</summary>
    internal static readonly Dictionary<string, (SystemTypes From, SystemTypes To)> Moved = new();
    /// <summary>Verlegte DivertPower-Ziele dieser Runde: Skeld-Raum -> neuer Raum (die Stecktafel zeigt den neuen).</summary>
    internal static readonly Dictionary<SystemTypes, SystemTypes> DivertMoves = new();
    /// <summary>Skeld-Schluessel je Konsole dieser Runde.</summary>
    private static readonly Dictionary<IntPtr, string> Keys = new();

    private static readonly HashSet<TaskTypes> SabotageTypes = new()
    {
        TaskTypes.ResetReactor, TaskTypes.FixLights, TaskTypes.FixComms, TaskTypes.RestoreOxy,
        TaskTypes.ResetSeismic, TaskTypes.StopCharles, TaskTypes.MushroomMixupSabotage,
    };

    /// <summary>Diagnose-Ausgaben nur mit gesetztem Diagnostics.ForceMap oder Diagnostics.TaskTest.</summary>
    internal static bool DiagOn =>
        !string.IsNullOrWhiteSpace(AtlasPlugin.CfgForceMap?.Value) || !string.IsNullOrWhiteSpace(AtlasPlugin.CfgTaskTest?.Value);

    internal static void Reset()
    {
        try { if (_holder != null) Object.Destroy(_holder); } catch { }
        _holder = null;
        AlignRooms.Clear();
        Copies.Clear();
        Moved.Clear();
        DivertMoves.Clear();
        Keys.Clear();
    }

    // ------------------------------------------------------------------ Bau

    /// <summary>Nach dem Umsetzen der Konsolen (AtlasMuseumBuilder.Build): Raum aus der Lage, Task-Prefabs nachziehen,
    /// Pruefungen ins Log. keys: Skeld-Schluessel je Konsole ("Raum/Name/Id"), vor dem Umhaengen gebildet.</summary>
    internal static void Apply(ShipStatus ship, IList<Console> consoles, Dictionary<IntPtr, string> keys)
    {
        Reset();
        var rooms = AtlasMuseumBuilder.D.Rooms;
        if (ship == null || consoles == null || rooms == null || rooms.Length == 0) return;

        // 1. Raum je Konsole aus der Lage
        var placed = new List<(Console C, string Key)>();
        foreach (var c in consoles)
        {
            if (c == null) continue;
            string key = keys.TryGetValue(c.Pointer, out var k) ? k : c.name;
            Vector2 p = c.transform.position;
            if (p.y < -250f) continue;                                   // ohne Platz geparkt
            placed.Add((c, key));
            Keys[c.Pointer] = key;
            if (IsSabotage(c)) continue;
            var room = RoomAt(p, c.Room, out bool inside);
            if (!inside)
            {
                if (DiagOn) AtlasPlugin.Logger.LogInfo($"{LogPrefix} {key} ({p.x:F1},{p.y:F1}) lies in no room area, keeps {c.Room}");
                continue;
            }
            if (room == c.Room) continue;
            Moved[key] = (c.Room, room);
            c.Room = room;
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} {key}: {Moved[key].From} -> {room} ({Name(room)})");
        }

        // 2. Task-Prefabs, deren Auswahl am Raum haengt
        if (Moved.Count > 0) RemapTasks(ship, placed);

        // 3. Align: Raum je Konsole fuer AlignRoomPatch (nur wenn eine Align-Konsole umgezogen ist)
        foreach (var (c, key) in placed)
            if (Has(c.TaskTypes, TaskTypes.AlignEngineOutput) && Moved.ContainsKey(key)) { FillAlignRooms(placed); break; }

        // 4. Pruefungen
        CheckSelection(placed);
        if (DiagOn) CheckDistances(placed);
        if (DiagOn) DumpTaskLists(ship);
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} {Moved.Count} console(s) take their room from their place, {Copies.Count} task prefab(s) copied");
    }

    private static void FillAlignRooms(List<(Console C, string Key)> placed)
    {
        AlignRooms.Clear();
        foreach (var (c, _) in placed)
            if (Has(c.TaskTypes, TaskTypes.AlignEngineOutput)) AlignRooms[c.ConsoleId] = c.Room;
    }

    /// <summary>Raum an einer Stelle. Liegt die Stelle (auch) in einer Flaeche des bisherigen Raums, bleibt er
    /// (ueberlappende Flaechen, z. B. Stockwerke, aendern nichts). Sonst die erste Flaeche, die sie enthaelt.</summary>
    internal static SystemTypes RoomAt(Vector2 p, SystemTypes current, out bool inside)
    {
        inside = false;
        SystemTypes first = current;
        foreach (var r in AtlasMuseumBuilder.D.Rooms)
        {
            if (r.Area == null || r.Area.Length < 3 || !Inside(p, r.Area)) continue;
            if (r.Room == current) { inside = true; return current; }
            if (!inside) { first = r.Room; inside = true; }
        }
        return first;
    }

    private static bool Inside(Vector2 p, Vector2[] poly)
    {
        bool r = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            var a = poly[i]; var b = poly[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) r = !r;
        }
        return r;
    }

    private static void RemapTasks(ShipStatus ship, List<(Console C, string Key)> placed)
    {
        // je Auswahl-Art: alter Raum -> neuer Raum, aus den umgezogenen Konsolen dieser Art
        var divert = new Dictionary<SystemTypes, SystemTypes>();
        var download = new Dictionary<SystemTypes, SystemTypes>();
        var garbage = new Dictionary<SystemTypes, SystemTypes>();
        foreach (var (c, key) in placed)
        {
            if (!Moved.TryGetValue(key, out var mv)) continue;
            void Add(Dictionary<SystemTypes, SystemTypes> map, string what)
            {
                if (map.TryGetValue(mv.From, out var other) && other != mv.To)
                    AtlasPlugin.Logger.LogWarning($"{LogPrefix} two {what} consoles left {mv.From} for different rooms ({other}, {mv.To}); the tasks follow {other}");
                else map[mv.From] = mv.To;
            }
            if (Serves(c, TaskTypes.DivertPower, 1)) Add(divert, "divert target");
            if (Serves(c, TaskTypes.UploadData, 0)) Add(download, "download");
            if (Serves(c, TaskTypes.EmptyGarbage, 0)) Add(garbage, "garbage start");
        }

        _holder = new GameObject("AtlasRoomTasks");
        _holder.SetActive(false);
        _holder.transform.SetParent(ship.transform, false);

        Il2CppReferenceArray<NormalPlayerTask> Remap(Il2CppReferenceArray<NormalPlayerTask> list)
        {
            if (list == null) return null;
            var arr = list.ToArray();
            bool changed = false;
            for (int i = 0; i < arr.Length; i++)
            {
                var t = arr[i];
                if (t == null) continue;
                try
                {
                    SystemTypes to;
                    if (t.TaskType == TaskTypes.DivertPower)
                    {
                        var d = t.TryCast<DivertPowerTask>();
                        if (d == null || !divert.TryGetValue(d.TargetSystem, out to)) continue;
                        var from = d.TargetSystem;
                        var copy = Copy(t);
                        copy.TryCast<DivertPowerTask>().TargetSystem = to;
                        arr[i] = copy; changed = true;
                        Note(copy, $"DivertPower target {from} -> {to}");
                    }
                    else if ((t.TaskType == TaskTypes.UploadData && download.TryGetValue(t.StartAt, out to)) ||
                             (t.TaskType == TaskTypes.EmptyGarbage && garbage.TryGetValue(t.StartAt, out to)))
                    {
                        var from = t.StartAt;
                        var copy = Copy(t);
                        copy.StartAt = to;
                        arr[i] = copy; changed = true;
                        Note(copy, $"{t.TaskType} start {from} -> {to}");
                    }
                    else if (StartMoved(t, placed, out to))
                    {
                        // Alle uebrigen Tasks (Fuel, Align, Empty Chute ...): das Spiel schreibt den Raum erst nach dem
                        // ersten Schritt aus der Konsole (UpdateArrowAndLocation). Bis dahin nennt die Taskliste den
                        // StartAt aus dem Prefab, also den Raum, den die Start-Konsole verlassen hat.
                        var from = t.StartAt;
                        var copy = Copy(t);
                        copy.StartAt = to;
                        arr[i] = copy; changed = true;
                        Note(copy, $"{t.TaskType} first room {from} -> {to}");
                    }
                }
                catch (Exception e) { AtlasPlugin.Logger.LogError($"{LogPrefix} task {t.TaskType}: {e.Message}"); }
            }
            return changed ? new Il2CppReferenceArray<NormalPlayerTask>(arr) : list;
        }

        DivertMoves.Clear();
        foreach (var kv in divert) DivertMoves[kv.Key] = kv.Value;
        ship.CommonTasks = Remap(ship.CommonTasks);
        ship.ShortTasks = Remap(ship.ShortTasks);
        ship.LongTasks = Remap(ship.LongTasks);

        // Eine umgezogene Auswahl-Konsole ohne passendes Prefab waere unbenutzbar (keine Aufgabe zeigt auf ihren Raum)
        foreach (var (map, what) in new[] { (divert, "DivertPower target"), (download, "UploadData start"), (garbage, "EmptyGarbage start") })
            foreach (var kv in map)
                if (!Copies.Any(x => x.What.StartsWith(what, StringComparison.Ordinal) && x.What.EndsWith($"{kv.Key} -> {kv.Value}", StringComparison.Ordinal)))
                    AtlasPlugin.Logger.LogWarning($"{LogPrefix} no {what} task for {kv.Key}: the console in {kv.Value} gets no task");
    }

    /// <summary>Hat die Start-Konsole dieser Aufgabe ihren Raum verlassen, und steht dort keine andere Konsole der
    /// Aufgabe mehr? Dann liefert to den neuen Raum. Fix Wiring waehlt seinen Start selbst (Initialize).</summary>
    private static bool StartMoved(NormalPlayerTask t, List<(Console C, string Key)> placed, out SystemTypes to)
    {
        to = t.StartAt;
        if (t.TaskType is TaskTypes.FixWiring or TaskTypes.DivertPower) return false;
        bool found = false;
        foreach (var (c, key) in placed)
        {
            if (!Serves(c, t.TaskType, 0) && !Has(c.TaskTypes, t.TaskType)) continue;
            if (c.Room == t.StartAt) return false;
            if (!found && Moved.TryGetValue(key, out var mv) && mv.From == t.StartAt) { to = mv.To; found = true; }
        }
        return found;
    }

    private static NormalPlayerTask Copy(NormalPlayerTask t)
    {
        var copy = Object.Instantiate(t.gameObject, _holder.transform).GetComponent<NormalPlayerTask>();
        copy.name = t.name;
        copy.Index = t.Index;          // Auto-Eigenschaft, nicht serialisiert
        return copy;
    }

    private static void Note(NormalPlayerTask copy, string what)
    {
        Copies.Add((copy, what));
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} task #{copy.Index} {what}");
    }

    /// <summary>Zwei Konsolen derselben Auswahl-Art im selben Raum: ein Task-Prefab deckt dann beide ab, das andere keine.</summary>
    private static void CheckSelection(List<(Console C, string Key)> placed)
    {
        foreach (var (type, step, what) in new[] { (TaskTypes.DivertPower, 1, "divert targets"), (TaskTypes.UploadData, 0, "download consoles"), (TaskTypes.EmptyGarbage, 0, "garbage starts") })
        {
            var seen = new Dictionary<SystemTypes, string>();
            foreach (var (c, key) in placed)
            {
                if (!Serves(c, type, step)) continue;
                if (seen.TryGetValue(c.Room, out var other))
                    AtlasPlugin.Logger.LogWarning($"{LogPrefix} two {what} in {c.Room} ({Name(c.Room)}): {other} and {key}");
                else seen[c.Room] = key;
            }
        }
    }

    /// <summary>Diagnose: Task-Konsolen naeher als 2 m (Luftlinie), eine Zeile je Paar.</summary>
    private static void CheckDistances(List<(Console C, string Key)> placed)
    {
        var list = placed.Where(x => !IsSabotage(x.C)).ToList();
        int n = 0;
        for (int i = 0; i < list.Count; i++)
            for (int j = i + 1; j < list.Count; j++)
            {
                float d = Vector2.Distance(list[i].C.transform.position, list[j].C.transform.position);
                if (d >= MinTaskDistance) continue;
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} close consoles {d:F2} m: {list[i].Key} and {list[j].Key}");
                n++;
            }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} distance check: {n} task console pair(s) under {MinTaskDistance:F1} m");
    }

    private static void DumpTaskLists(ShipStatus ship)
    {
        foreach (var (list, name) in new[] { (ship.CommonTasks, "common"), (ship.ShortTasks, "short"), (ship.LongTasks, "long") })
        {
            if (list == null) continue;
            foreach (var t in list)
            {
                if (t == null) continue;
                string extra = "";
                var d = t.TryCast<DivertPowerTask>();
                if (d != null) extra = $", target {d.TargetSystem}";
                var u = t.TryCast<UploadDataTask>();
                if (u != null) extra = $", end {u.EndAt}";
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} {name} #{t.Index} {t.TaskType} start {t.StartAt}{extra}");
            }
        }
    }

    // ------------------------------------------------------------------ Helfer

    internal static bool IsSabotage(Console c)
    {
        if (c.TaskTypes != null) foreach (var t in c.TaskTypes) if (SabotageTypes.Contains(t)) return true;
        return false;
    }

    /// <summary>Nimmt die Konsole Schritt step (0-basiert) dieser Aufgabe an (ValidTasks, wie das Spiel)?</summary>
    private static bool Serves(Console c, TaskTypes type, int step)
    {
        if (c.ValidTasks == null) return false;
        foreach (var set in c.ValidTasks)
            if (set != null && set.taskType == type && set.taskStep != null && set.taskStep.Contains(step)) return true;
        return false;
    }

    private static bool Has(Il2CppStructArray<TaskTypes> arr, TaskTypes t)
    {
        if (arr == null) return false;
        foreach (var x in arr) if (x == t) return true;
        return false;
    }

    private static string Name(SystemTypes s) =>
        AtlasMuseumBuilder.RoomNames.TryGetValue(s, out var n) ? n : s.ToString();

    // ------------------------------------------------------------------ Autotest (Diagnostics.TaskTest "rooms")
    //
    // Weist die Aufgaben zu, die umgezogene Konsolen nutzen (FixWiring, die kopierten Prefabs, Align und Fuel, wenn eine
    // ihrer Konsolen umgezogen ist; diese beiden mit allen Schritten), legt die Wiring-Kette
    // auf die umgezogenen Kaesten, schreibt die Taskliste ins Log (Foto), geht dann zu jeder umgezogenen Konsole, oeffnet
    // sie wie ein Spieler (Console.Use, das Minispiel spielt sich selbst) und prueft, ob der Schritt weiterzaehlt.
    // DivertPower Schritt 1 (Haustechnik, nicht umgezogen) wird direkt weitergeschaltet.
    // Stationen (11.12.): dazu je Aufgabenart eine mehrstufige Aufgabe der Karte mit allen Schritten (Fuel mit Kanister und
    // Motor). Am Ende je Aufgabe eine Zeile "stations": besuchte Konsolen und die Konsolen, die die Karte fuer sie hat.
    // So faellt auf, wenn eine Aufgabe mit mehreren Stationen immer an derselben Station endet.

    private sealed class Job
    {
        public NormalPlayerTask Task;
        public bool SkipStep;          // NextStep ohne Konsole
        public string Label;
    }

    private static readonly Queue<Job> _jobs = new();
    private static int _dPhase, _ok, _fail;
    private static bool _dVanilla;
    private static float _dAt;
    private static Console _dCon;
    private static int _dStepBefore, _dStationBefore = -1;
    private static readonly HashSet<int> _extraIdx = new();
    private static readonly List<(NormalPlayerTask Task, List<string> Visits)> _visits = new();

    /// <summary>Besuche je Schritt: eine Aufgabe ohne sichtbaren Zaehler (oder mit Treffer-Zaehler) schliesst ein Besuch ab.</summary>
    private static int Visits(NormalPlayerTask t) =>
        AtlasMinigame.StepsVisible(t) ? Math.Max(1, t.MaxStep - t.taskStep) : 1;

    private static void Visit(NormalPlayerTask t, Console c)
    {
        var e = _visits.FirstOrDefault(v => v.Task.Pointer == t.Pointer);
        if (e.Task == null) { e = (t, new List<string>()); _visits.Add(e); }
        e.Visits.Add(ConsoleKey(c).Replace(" (moved)", ""));
    }

    /// <summary>Konsolen der Karte, die diese Aufgabenart ueberhaupt annehmen (TaskTypes oder ValidTasks).</summary>
    private static List<string> MapConsoles(TaskTypes type)
    {
        var r = new List<string>();
        foreach (var c in ShipStatus.Instance.AllConsoles)
        {
            if (c == null || IsSabotage(c)) continue;
            bool any = Has(c.TaskTypes, type);
            if (!any && c.ValidTasks != null) foreach (var set in c.ValidTasks) if (set != null && set.taskType == type) { any = true; break; }
            if (any) r.Add(ConsoleKey(c).Replace(" (moved)", ""));
        }
        return r;
    }

    internal static void DiagBegin()
    {
        _jobs.Clear(); _ok = _fail = 0; _dPhase = 0; _extraIdx.Clear(); _visits.Clear();
        try
        {
            var ship = ShipStatus.Instance;
            var ids = new List<byte>();
            foreach (var list in new[] { ship.CommonTasks, ship.ShortTasks, ship.LongTasks })
                if (list != null) foreach (var t in list)
                    if (t != null && (t.TaskType == TaskTypes.FixWiring || FollowsMoved(t.TaskType) || Copies.Any(c => c.Task != null && c.Task.Pointer == t.Pointer)))
                        ids.Add((byte)t.Index);
            // je Aufgabenart eine mehrstufige Aufgabe dazu (Stationen auf allen Karten)
            var types = new HashSet<TaskTypes>();
            foreach (var list in new[] { ship.CommonTasks, ship.ShortTasks, ship.LongTasks })
                if (list != null) foreach (var t in list)
                    if (t != null && ids.Contains((byte)t.Index)) types.Add(t.TaskType);
            foreach (var list in new[] { ship.CommonTasks, ship.ShortTasks, ship.LongTasks })
                if (list != null) foreach (var t in list)
                    if (t != null && t.MaxStep > 1 && !types.Contains(t.TaskType) && t.TaskType != TaskTypes.ClearAsteroids)
                    { types.Add(t.TaskType); ids.Add((byte)t.Index); _extraIdx.Add(t.Index); }
            PlayerControl.LocalPlayer.Data.RpcSetTasks(new Il2CppStructArray<byte>(ids.ToArray()));
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: assigned {ids.Count} task(s): {string.Join(",", ids)}; moved consoles: {string.Join(", ", Moved.Select(kv => $"{kv.Key} {kv.Value.From}->{kv.Value.To}"))}");
            _dAt = Time.time + 2.5f; _dPhase = 1;
        }
        catch (Exception e) { AtlasPlugin.Logger.LogError($"{LogPrefix} diag: assign failed: {e}"); _dPhase = 9; }
    }

    /// <summary>true, wenn fertig.</summary>
    internal static bool DiagTick()
    {
        DiagShotTick();
        if (_dPhase == 9) return true;
        if (Time.time < _dAt) return false;
        try
        {
            switch (_dPhase)
            {
                case 1: DiagPlan(); _dPhase = 2; return false;
                case 2: DiagNext(); return false;
                case 3:
                {
                    try { PlayerControl.LocalPlayer.Visible = true; } catch { }
                    float d = _dCon.CanUse(PlayerControl.LocalPlayer.Data, out bool can, out bool could);
                    var job = _jobs.Peek();
                    _dStepBefore = job.Task.taskStep;
                    Visit(job.Task, _dCon);
                    _dStationBefore = job.Task.TaskType == TaskTypes.FuelEngines && job.Task.Data != null && job.Task.Data.Length > 1 ? job.Task.Data[1] : -1;
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {job.Label} at {ConsoleKey(_dCon)}: CanUse {can}, could {could}, dist {d:F2}");
                    AtlasMinigame.DiagAuto = true;
                    AtlasMinigame.DiagNoComplete = false;      // Rest eines frueheren Minispiel-Tests
                    _dCon.Use();
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: minigame {(Minigame.Instance != null ? Minigame.Instance.name : "none")}");
                    // Vanilla-Minispiele (Karten ohne eigene Mechanik fuer diesen Task) spielen sich nicht selbst: offen
                    // lassen fuers Foto, dann schliessen und den Schritt weiterschalten wie AtlasMinigame.CompleteStep
                    _dVanilla = Minigame.Instance != null && Minigame.Instance.TryCast<AtlasMinigame>() == null;
                    ArmShot(job.Label, "open", 1.2f);
                    _dPhase = 4; _dAt = Time.time + (_dVanilla ? 1.8f : 0.5f); _dDeadline = Time.time + 60f;
                    return false;
                }
                case 4:
                {
                    if (!_dVanilla && Minigame.Instance != null && Time.time < _dDeadline) return false;
                    bool opened = Minigame.Instance != null;
                    if (Minigame.Instance != null) { try { Minigame.Instance.ForceClose(); } catch { } }
                    AtlasMinigame.DiagAuto = false;
                    var job = _jobs.Peek();
                    var t = job.Task;
                    string how = "";
                    bool half = false;
                    // Vanilla-Fuel zaehlt die Teilstationen in Data[1] (Kanister ungerade, Motor gerade -> NextStep); ohne
                    // das bliebe ValidConsole beim Kanister und die Motoren kaemen nie dran. Der Job bleibt bis zum Motor stehen.
                    if (_dVanilla && opened && t.TaskType == TaskTypes.FuelEngines && t.Data != null && t.Data.Length > 1 && t.taskStep == _dStepBefore && !t.IsComplete)
                    {
                        int was = t.Data[1];
                        t.Data[1] = (byte)(was + 1);
                        if (t.Data[1] % 2 == 0) t.NextStep();
                        else { t.UpdateArrowAndLocation(); half = true; }
                        how = $" (vanilla refuel emulated, Data[1] {was} -> {t.Data[1]})";
                    }
                    // Eigene Fuel-Minispiele (AtlasMinigame.IsFuelStation) zaehlen Data[1] selbst: der Kanister ist ein halber
                    // Schritt wie bei Vanilla, der Job bleibt bis zum Motor stehen
                    else if (!_dVanilla && t.TaskType == TaskTypes.FuelEngines && _dStationBefore >= 0 && t.taskStep == _dStepBefore
                             && !t.IsComplete && t.Data[1] == _dStationBefore + 1 && t.Data[1] % 2 == 1)
                    {
                        half = true;
                        how = $" (own minigame, Data[1] {_dStationBefore} -> {t.Data[1]})";
                    }
                    else if (!_dVanilla && t.TaskType == TaskTypes.FuelEngines && _dStationBefore >= 0 && t.Data[1] != _dStationBefore)
                        how = $" (own minigame, Data[1] {_dStationBefore} -> {t.Data[1]})";
                    else if (_dVanilla && opened && t.taskStep == _dStepBefore && !t.IsComplete)
                    {
                        if (t.ShowTaskStep) t.NextStep();
                        else for (int guard = 0; guard < 64 && !t.IsComplete; guard++) t.NextStep();
                        how = " (vanilla minigame opened, step advanced by the test)";
                    }
                    bool ok = half || t.taskStep > _dStepBefore || t.IsComplete;
                    if (ok) _ok++; else _fail++;
                    if (!half) _jobs.Dequeue();
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {(ok ? "OK" : "FAIL")} {job.Label}{(half ? " (can)" : "")}{how}: step {_dStepBefore} -> {t.taskStep} of {t.MaxStep}, now {t.StartAt} ({Name(t.StartAt)}), text '{Text(t)}'");
                    _dPhase = 2; _dAt = Time.time + 0.8f;
                    return false;
                }
                case 5:
                    foreach (var (vt, vs) in _visits)
                    {
                        var on = MapConsoles(vt.TaskType);
                        int distinct = vs.Distinct().Count();
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: stations {vt.TaskType}: {vs.Count} visit(s) at {distinct} console(s): {string.Join(" -> ", vs)}; map has {on.Count}: {string.Join(", ", on)}{(distinct == 1 && vs.Count > 1 && on.Count > 1 ? " SAME STATION" : "")}, done {vt.IsComplete}");
                    }
                    LogTaskList("after");
                    AtlasTasks.Shot("rooms", "tasklist_after");
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: done, {_ok} step(s) OK, {_fail} failed");
                    _dPhase = 9;
                    return true;
            }
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"{LogPrefix} diag: {e}");
            AtlasMinigame.DiagAuto = false;
            if (_jobs.Count > 0) { _jobs.Dequeue(); _fail++; _dPhase = 2; _dAt = Time.time + 0.8f; return false; }
            _dPhase = 9; return true;
        }
        return false;
    }

    private static float _dDeadline, _shotAt = -1f;
    private static string _shotKind, _shotTag;

    /// <summary>Foto kurz nach dem Oeffnen (das Minispiel faehrt erst herein).</summary>
    private static void ArmShot(string kind, string tag, float delay)
    {
        _shotKind = kind; _shotTag = tag; _shotAt = Time.time + delay;
    }

    /// <summary>Jeden Takt aus DiagTick: das vorgemerkte Foto aufnehmen.</summary>
    private static void DiagShotTick()
    {
        if (_shotAt < 0f || Time.time < _shotAt) return;
        _shotAt = -1f;
        try { AtlasTasks.Shot($"rooms_{_shotKind.Replace(' ', '_')}", _shotTag); } catch { }
    }

    private static void DiagPlan()
    {
        var lp = PlayerControl.LocalPlayer;
        var mine = new List<NormalPlayerTask>();
        foreach (var t in lp.myTasks) { var n = t != null ? t.TryCast<NormalPlayerTask>() : null; if (n != null) mine.Add(n); }

        // Wiring-Kette auf die umgezogenen Kaesten legen (aufsteigend wie Initialize), Rest mit den uebrigen fuellen
        var wiring = mine.FirstOrDefault(t => t.TaskType == TaskTypes.FixWiring);
        if (wiring != null && wiring.Data != null)
        {
            var ids = new List<int>();
            foreach (var kv in Moved)
            {
                var parts = kv.Key.Split('/');
                if (parts.Length == 3 && parts[1] == "FixWiringConsole" && int.TryParse(parts[2], out int id)) ids.Add(id);
            }
            foreach (var c in ShipStatus.Instance.AllConsoles)
                if (ids.Count < wiring.Data.Length && c != null && Has(c.TaskTypes, TaskTypes.FixWiring) && !ids.Contains(c.ConsoleId)) ids.Add(c.ConsoleId);
            ids = ids.Take(wiring.Data.Length).OrderBy(i => i).ToList();
            for (int i = 0; i < ids.Count; i++) wiring.Data[i] = (byte)ids[i];
            wiring.UpdateArrowAndLocation();
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: wiring chain {string.Join(",", ids)}");
            for (int s = 0; s < wiring.MaxStep; s++) _jobs.Enqueue(new Job { Task = wiring, Label = $"FixWiring step {s + 1}" });
        }
        foreach (var t in mine)
        {
            if (_extraIdx.Contains(t.Index))
            {
                int n = Visits(t);
                for (int s = 0; s < n; s++) _jobs.Enqueue(new Job { Task = t, Label = $"{t.TaskType} step {t.taskStep + s + 1} (stations)" });
                continue;
            }
            var d = t.TryCast<DivertPowerTask>();
            if (d != null)
            {
                if (!Copies.Any(c => c.What.StartsWith("DivertPower", StringComparison.Ordinal) && c.What.EndsWith($"-> {d.TargetSystem}", StringComparison.Ordinal))) continue;
                _jobs.Enqueue(new Job { Task = t, SkipStep = true, Label = $"DivertPower {d.TargetSystem} step 1 (skipped)" });
                _jobs.Enqueue(new Job { Task = t, Label = $"DivertPower {d.TargetSystem} step 2" });
            }
            else if (t.TaskType is TaskTypes.UploadData or TaskTypes.EmptyGarbage &&
                     Copies.Any(c => c.What.StartsWith(t.TaskType.ToString(), StringComparison.Ordinal) && c.What.EndsWith($"-> {t.StartAt}", StringComparison.Ordinal)))
                _jobs.Enqueue(new Job { Task = t, Label = $"{t.TaskType} {t.StartAt} step 1" });
            else if (FollowsMoved(t.TaskType))
                for (int s = t.taskStep; s < t.MaxStep; s++) _jobs.Enqueue(new Job { Task = t, Label = $"{t.TaskType} step {s + 1}" });
        }
        LogTaskList("before");
        AtlasTasks.Shot("rooms", "tasklist_before");
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {_jobs.Count} job(s)");
    }

    private static void DiagNext()
    {
        if (_jobs.Count == 0) { _dPhase = 5; _dAt = Time.time + 1f; return; }
        var job = _jobs.Peek();
        if (job.SkipStep)
        {
            int before = job.Task.taskStep;
            job.Task.NextStep();
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {job.Label}: step {before} -> {job.Task.taskStep}, now {job.Task.StartAt} ({Name(job.Task.StartAt)}), text '{Text(job.Task)}'");
            _jobs.Dequeue();
            _dAt = Time.time + 0.5f;
            return;
        }
        _dCon = null;
        foreach (var c in ShipStatus.Instance.AllConsoles)
        {
            if (c == null) continue;
            PlayerTask found = null;
            try { found = c.FindTask(PlayerControl.LocalPlayer); } catch { }
            if (found != null && found.Pointer == job.Task.Pointer) { _dCon = c; break; }
        }
        if (_dCon == null)
        {
            AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL {job.Label}: no console takes the task (step {job.Task.taskStep}, room {job.Task.StartAt})");
            _fail++; _jobs.Dequeue(); _dAt = Time.time + 0.5f;
            return;
        }
        Vector2 at = _dCon.transform.position;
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
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {job.Label}: walking to {ConsoleKey(_dCon)} ({at.x:F2},{at.y:F2}) in {_dCon.Room} ({Name(_dCon.Room)}), standing at ({stand.x:F2},{stand.y:F2})");
        ArmShot(job.Label, "world", 0.8f);            // Konsole am neuen Platz, bevor das Minispiel sie verdeckt
        try { PlayerControl.LocalPlayer.Visible = false; } catch { }   // fuers Foto: die Figur steht sonst vor der Konsole
        _dPhase = 3; _dAt = Time.time + 1.3f;
    }

    /// <summary>Align, Fuel und die beiden Muell-Tasks: Aufgaben, deren Schritte einer umgezogenen Konsole folgen (Align
    /// ueber AlignRoomPatch, die anderen ueber UpdateArrowAndLocation; EmptyGarbage mit umgezogenem Start laeuft schon
    /// ueber die Prefab-Kopie). Der Test spielt dann alle Schritte durch.</summary>
    private static bool FollowsMoved(TaskTypes type)
    {
        string[] names = type switch
        {
            TaskTypes.AlignEngineOutput => new[] { "AlignEngineConsole" },
            TaskTypes.FuelEngines => new[] { "FuelEngineConsole", "gasCanConsole" },
            TaskTypes.EmptyChute or TaskTypes.EmptyGarbage => new[] { "GarbageConsole", "AirlockConsole" },
            _ => null,
        };
        if (names == null) return false;
        foreach (var key in Moved.Keys)
        {
            var parts = key.Split('/');
            if (parts.Length == 3 && names.Contains(parts[1])) return true;
        }
        return false;
    }

    private static void LogTaskList(string when)
    {
        foreach (var t in PlayerControl.LocalPlayer.myTasks)
            if (t != null) AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: tasklist {when}: {t.TaskType} start {t.StartAt}: '{Text(t)}'");
    }

    private static string Text(PlayerTask t)
    {
        try
        {
            var sb = new Il2CppSystem.Text.StringBuilder();
            t.AppendTaskText(sb);
            return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "<[^>]*>", "").Trim();
        }
        catch (Exception e) { return "?" + e.Message; }
    }

    private static string ConsoleKey(Console c) =>
        Keys.TryGetValue(c.Pointer, out var k) ? k + (Moved.ContainsKey(k) ? " (moved)" : "") : $"{c.Room}/{c.name}/{c.ConsoleId}";

    // ------------------------------------------------------------------ Align

    // UpdateArrowAndLocation schreibt bei Align den Skeld-Raum fest hinein (LowerEngine fuer Konsole 1, UpperEngine fuer
    // Konsole 0). Der Prefix setzt einen Platzhalter: steht er danach noch, hat das Spiel nichts geschrieben (fruehes Ende
    // oder Ausnahme), und der alte Wert kommt zurueck. Sonst wird der feste Wert durch den Raum der Konsole ersetzt.
    // Finalizer statt Postfix, damit der Platzhalter auch nach einer Ausnahme im Original nicht stehen bleibt.
    private const SystemTypes Unset = (SystemTypes)250;

    [HarmonyPatch(typeof(NormalPlayerTask), nameof(NormalPlayerTask.UpdateArrowAndLocation))]
    private static class AlignRoomPatch
    {
        private static void Prefix(NormalPlayerTask __instance, out SystemTypes __state)
        {
            __state = Unset;
            if (AlignRooms.Count == 0 || __instance == null || __instance.TaskType != TaskTypes.AlignEngineOutput) return;
            __state = __instance.StartAt;
            __instance.StartAt = Unset;
        }

        private static void Finalizer(NormalPlayerTask __instance, SystemTypes __state)
        {
            if (__state == Unset || __instance == null) return;
            try
            {
                var now = __instance.StartAt;
                if (now == Unset) { __instance.StartAt = __state; return; }
                int id = now == SystemTypes.LowerEngine ? 1 : now == SystemTypes.UpperEngine ? 0 : -1;
                if (id >= 0 && AlignRooms.TryGetValue(id, out var room)) __instance.StartAt = room;
            }
            catch { }
        }
    }
}
