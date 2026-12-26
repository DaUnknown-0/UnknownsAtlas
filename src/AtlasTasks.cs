// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasTasks - tauscht die Minispiele der eigenen Karten-Tasks (docs/TASK_KONZEPT.md).
//
// Nie an den Prefabs in ShipStatus.CommonTasks/ShortTasks/LongTasks: das sind Assets, eine
// Aenderung dort sickert in die naechste Vanilla-Skeld-Runde. Getauscht wird nur
// PlayerTask.MinigamePrefab an den Task-INSTANZEN des lokalen Spielers, jede Runde neu, viermal
// pro Sekunde abgeglichen (andere Mods ersetzen Tasks nachtraeglich: UC Auditor, Role Control).
// Die Prefabs haengen unter einem inaktiven Halter am ShipStatus und sterben mit der Runde.
// Verteilung, RpcSetTasks, RpcCompleteTask und der server-autoritative Taskwin bleiben vanilla.

using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasTasks
{
    private const string LogPrefix = "[Atlas/Task]";
    private static GameObject _holder;
    private static readonly Dictionary<TaskTypes, Minigame> Prefabs = new();
    private static float _nextSwap;

    private static bool EnsurePrefabs()
    {
        if (_holder != null) return true;
        var ship = ShipStatus.Instance;
        if (ship == null) return false;
        Prefabs.Clear();
        _holder = new GameObject("AtlasTaskPrefabs");
        _holder.SetActive(false);
        _holder.transform.SetParent(ship.transform, false);
        foreach (var kv in AtlasMuseumBuilder.D.CustomTasks)
        {
            var go = new GameObject($"AtlasTask_{kv.Value}") { layer = 5 };
            go.transform.SetParent(_holder.transform, false);
            var mg = go.AddComponent<AtlasMinigame>();
            mg.TransType = TransitionType.SlideBottom;
            Prefabs[kv.Key] = mg;
        }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} {Prefabs.Count} custom minigame prefab(s) for {AtlasMuseumBuilder.D.Key}");
        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void HudManager_Update_Postfix()
    {
        if (!AtlasMuseumBuilder.Active) { _holder = null; return; }
        try
        {
            if (AtlasFrame.Now >= _nextSwap)
            {
                _nextSwap = AtlasFrame.Now + 0.25f;                     // Sabotage-Tasks erscheinen mitten in der Runde
                if (EnsurePrefabs()) Swap();
            }
            AtlasConsoleState.Tick();                              // eigener Takt und eigene Fehlerbehandlung
            DiagTick();
        }
        catch (Exception e) { AtlasPlugin.Logger.LogError($"{LogPrefix} update failed: {e.Message}"); _nextSwap = Time.time + 5f; }
    }

    private static void Swap()
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null || lp.myTasks == null || Prefabs.Count == 0) return;
        foreach (var t in lp.myTasks)
        {
            if (t == null || !Prefabs.TryGetValue(t.TaskType, out var mg)) continue;
            if (t.MinigamePrefab == mg) continue;
            t.MinigamePrefab = mg;
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} {t.TaskType} -> {mg.name}");
        }
    }

    // ------------------------------------------------------------ Zwei-Client-Test (DuoTest, Plan "sabduo")
    // Nur fuer den Testlaeufer: er ruft diese beiden Methoden per Reflection auf jeder Instanz auf, im Spiel fuehrt kein Weg
    // hierher. Geprueft wird damit, was im Freeplay nicht geht: zwei Spieler zugleich am Minispiel derselben Sabotage
    // (einer behebt, der andere muss still schliessen; beide beheben gleichzeitig und duerfen sich nicht gegenseitig
    // die Schalter wieder falsch stellen).

    /// <summary>Oeffnet das (getauschte) Minispiel der laufenden Sabotage; auto: der Selbstspieler bedient es.</summary>
    internal static string DiagOpenSabotage(string what, bool auto)
    {
        try
        {
            TaskTypes type = what switch { "lights" => TaskTypes.FixLights, "comms" => TaskTypes.FixComms,
                                           "reactor" => TaskTypes.ResetReactor, _ => TaskTypes.RestoreOxy };
            var lp = PlayerControl.LocalPlayer;
            if (lp == null || !EnsurePrefabs()) return "no-ship";
            if (_diagGame != null) return "already-open";
            Swap();
            if (!Prefabs.TryGetValue(type, out var prefab)) return "no-prefab";
            PlayerTask task = null;
            foreach (var t in lp.myTasks) { if (t != null && t.TaskType == type) task = t; }
            if (task == null) return "no-task";
            var cam = Camera.main;
            var go = Object.Instantiate(prefab.gameObject, cam.transform);
            go.transform.localPosition = new Vector3(0f, 0f, -50f);
            AtlasMinigame.DiagNoComplete = false;
            AtlasMinigame.DiagAuto = auto;
            AtlasMinigame.DiagLastEnd = "open";
            _diagGame = go.GetComponent<AtlasMinigame>();
            _diagGame.Begin(task);
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: opened {what} for the two-client test ({(auto ? "self-player" : "hands off")})");
            return "opened";
        }
        catch (Exception e) { return "ERR " + e.Message; }
    }

    /// <summary>"open" solange das Minispiel offen ist, sonst wie es endete ("done ..." oder "left ..."); schaltet den Selbstspieler ab, sobald es zu ist.</summary>
    internal static string DiagSabotageState()
    {
        if (_diagGame != null) return "open progress=" + AtlasMinigame.DiagProgress.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        AtlasMinigame.DiagAuto = false;
        return AtlasMinigame.DiagLastEnd ?? "never-opened";
    }

    // ------------------------------------------------------------ Autotest (Diagnostics.TaskTest)

    private static float _diagAt = -1f, _shotAt, _sabAt = -1f, _doneShotAt = -1f, _worldOpenShotAt = -1f;
    private static int _ejectShots, _ejectN;
    private static bool _ejectClip;          // "eject:0:clip": Bildserie (10 pro Sekunde) statt drei Fotos
    private static int _diagPhase;
    private static AtlasMinigame _diagGame;

    private static int _diagIndex;
    private static float _extraShotAt = -1f;
    private static string _extraShotKind, _extraShotTag;

    /// <summary>Autotest: ein Minispiel bestellt ein Foto in secs Sekunden (z. B. solange Splitter fliegen). Sonst wirkungslos.</summary>
    internal static void DiagShotIn(float secs, string kind, string tag)
    {
        if (!AtlasMapShot.AutotestRun || _extraShotAt > 0f) return;
        _extraShotAt = Time.time + secs; _extraShotKind = kind; _extraShotTag = tag;
    }

    private static void DiagTick()
    {
        var all = AtlasPlugin.CfgTaskTest?.Value;
        if (string.IsNullOrEmpty(all) || all.StartsWith("vcrisis:", StringComparison.Ordinal)) return;   // Krisen haben ihren eigenen Ablauf
        // Nur im Freeplay-Autotest (Opus-Audit 2026-10-02): ein in der Config stehengebliebener Wert
        // wirkte sonst in Online-Runden (Tasks setzen, Teleports, echte Sabotagen, Rollenwechsel).
        if (!AtlasMapShot.AutotestRun) return;
        // mehrere Minispiele nacheinander in derselben Runde: "tomb,projector,steam@1"
        var list = all.Split(',');
        // Nach einem Amberhive-Welttest erst weiter, wenn dessen Physikproben abgeschlossen sind.
        if (_diagIndex > 0 && AmberhiveWorld.Current?.DiagnosticsRunning == true) return;
        if (_diagPhase == 4 || _diagPhase == 5)
        {
            if (_diagPhase == 4 && _diagIndex + 1 < list.Length) { _diagIndex++; _diagPhase = 0; _diagAt = Time.time + 1.5f; }
            else if (_diagPhase == 4) { _diagPhase = 5; AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: all done"); }
            return;
        }
        var kind = list[Math.Min(_diagIndex, list.Length - 1)].Trim();
        // Foto auf Bestellung eines Minispiels (kurze Effekte, die die festen Fotos start/half/done verpassen)
        if (_extraShotAt > 0f && Time.time >= _extraShotAt) { _extraShotAt = -1f; Shot(_extraShotKind, _extraShotTag); }
        // "patchboard>Laboratory": das Ziel der Aufgabe fuer diesen Lauf vorgeben (die Stecktafel wuerfelt es sonst)
        int gt = kind.IndexOf('>');
        AtlasMinigame.DiagTarget = gt > 0 && Enum.TryParse<SystemTypes>(kind.Substring(gt + 1), out var room) ? room : default;
        if (gt > 0) kind = kind.Substring(0, gt);
        int at = kind.IndexOf('@');
        AtlasMinigame.DiagStep = at > 0 && int.TryParse(kind.Substring(at + 1), out var st) ? st : -1;
        if (at > 0) kind = kind.Substring(0, at);
        // "wrong:dust": dasselbe Minispiel, aber die Anzeige bekommt einmal eine falsche Eingabe gemeldet (Brummen, Wackeln)
        AtlasMinigame.DiagWrong = kind.StartsWith("wrong:", StringComparison.Ordinal);
        if (AtlasMinigame.DiagWrong) kind = kind.Substring(6);
        // "fumble:dust": der Selbstspieler stochert zuerst 5 s daneben (echte Fehlwege der Mechanik), dann spielt er richtig
        // "mirror:dust": dasselbe mit der an der Mitte gespiegelten Eingabe des Selbstspielers (greift nach dem falschen Ding)
        AtlasMinigame.DiagMirror = kind.StartsWith("mirror:", StringComparison.Ordinal);
        AtlasMinigame.DiagFumble = AtlasMinigame.DiagMirror || kind.StartsWith("fumble:", StringComparison.Ordinal);
        if (AtlasMinigame.DiagFumble) kind = kind.Substring(7);
        if (_diagAt < 0f) { _diagAt = Time.time + 22f; return; }       // nach den Ansichtsfotos
        if (Time.time < _diagAt) return;
        switch (_diagPhase)
        {
            case 0:
                // Amberhive fuehrt diese Welt-Tests selbst aus. Keine fremde Diagnose-UI schliessen.
                if (kind is "hive" or "hiveclip" or "hivesab") { _diagPhase = 4; return; }
                // die letzte Ansichts-Station oeffnet die Kameras und laesst sie offen: selbst schliessen
                if (Minigame.Instance != null)
                {
                    try { Minigame.Instance.ForceClose(); } catch { }
                    _diagAt = Time.time + 1.5f;
                    return;
                }
                // "world:storm" usw.: Welt-System ausloesen, nach 6 s Bildschirmfoto
                // "eject:2": Rauswurf-Szene Nr. 2 der Karte, drei Fotos im Verlauf
                // "step:EmptyGarbage": alle Tasks zuweisen, den Task wie AtlasMinigame.CompleteStep
                // einen Schritt weiterschalten und 20 s ueberleben (Absturz 24.09. nach "step 0 -> 1
                // of 2" bei EmptyGarbage und AlignEngineOutput)
                if (kind.StartsWith("step:", StringComparison.Ordinal) || kind.StartsWith("stepmg:", StringComparison.Ordinal)
                    || kind.StartsWith("stepmgnopin:", StringComparison.Ordinal))
                {
                    // stepmgnopin: Kontrolllauf ohne den Logger-Pin von AtlasMinigame
                    AtlasMinigame.DiagNoPin = kind.StartsWith("stepmgnopin:", StringComparison.Ordinal);
                    bool viaMg = !kind.StartsWith("step:", StringComparison.Ordinal);
                    StepRepro.Begin(kind.Substring(kind.IndexOf(':') + 1), viaMg);
                    _diagPhase = 11;
                    return;
                }
                // "doors:Cafeteria": neben die erste Tuer der Gruppe stellen, Gruppe schliessen, Fotos des Zuschwingens
                if (kind.StartsWith("doors:", StringComparison.Ordinal) && Enum.TryParse(kind.Substring(6), out SystemTypes grp))
                {
                    BepInEx.Unity.IL2CPP.Utils.MonoBehaviourExtensions.StartCoroutine(HudManager.Instance, DoorDiag(grp));
                    _diagPhase = 12;
                    return;
                }
                // "fadetest": ein Dummy stellt sich hinter das hoechste ausblendbare Moebel, der Spieler davor; Foto
                if (kind == "fadetest")
                {
                    BepInEx.Unity.IL2CPP.Utils.MonoBehaviourExtensions.StartCoroutine(HudManager.Instance, FadeDiag());
                    _diagPhase = 12;
                    return;
                }
                // "colliders": jeden Kollider der Karte (Lage, Groesse, Besitzer, Trigger) als Zeile ins Log
                if (kind == "spawnring")
                {
                    CheckSpawnRing();
                    _diagPhase = 4;
                    return;
                }
                if (kind == "colliders")
                {
                    DumpColliders();
                    _diagPhase = 4;
                    return;
                }
                // "rooms": umgezogene Konsolen (Raum aus der Lage, AtlasConsoleRooms) wie ein Spieler benutzen
                if (kind == "rooms")
                {
                    AtlasConsoleRooms.DiagBegin();
                    _diagPhase = 13;
                    return;
                }
                // "states": Welt-Konsolen mit Zustand (AtlasConsoleState): offene zaehlen, eine erledigen, Fotos
                if (kind == "states")
                {
                    AtlasConsoleState.DiagBegin();
                    _diagPhase = 14;
                    return;
                }
                // "mapicons": Karte oeffnen, je Task-Markierung Art, Symbol und Schrittziffer loggen (AtlasMapIcons), Foto
                if (kind == "mapicons")
                {
                    AtlasMapIcons.DiagBegin();
                    _diagPhase = 15;
                    return;
                }
                // "sig": Signatur-Tasks (fremde Konsolen, AtlasForeignTasks) je Schritt benutzen, Fotos, OK/FAIL im Log
                if (kind == "sig")
                {
                    AtlasForeignTasks.DiagBegin();
                    _diagPhase = 17;
                    return;
                }
                // "fx": Beweis-Effekte der Visual Tasks (AtlasWorldFx) je Typ lokal ausloesen und fotografieren
                if (kind == "fx")
                {
                    AtlasWorldFx.DiagBegin();
                    _diagPhase = 16;
                    return;
                }
                // "vent:6": neben Vent 6 stellen, hinein und wieder heraus, Fotos der Klappen-Animation
                if (kind.StartsWith("vent:", StringComparison.Ordinal) && int.TryParse(kind.Substring(5), out int ventId))
                {
                    BepInEx.Unity.IL2CPP.Utils.MonoBehaviourExtensions.StartCoroutine(HudManager.Instance, VentDiag(ventId));
                    _diagPhase = 12;
                    return;
                }
                if (kind == "extraroom")
                {
                    AtlasRoomDiag.Begin();
                    _diagPhase = 10;
                    return;
                }
                if (kind == "voidscene")
                {
                    AtlasEject.DiagVoid();
                    _ejectShots = 3; _shotAt = Time.time + 2.2f; _diagPhase = 7;
                    return;
                }
                if (kind.StartsWith("eject:", StringComparison.Ordinal) || kind.StartsWith("ejectskip:", StringComparison.Ordinal))
                {
                    bool sk = kind.StartsWith("ejectskip:", StringComparison.Ordinal);
                    string arg = kind.Substring(sk ? 10 : 6);
                    _ejectClip = arg.EndsWith(":clip", StringComparison.Ordinal);
                    if (_ejectClip) arg = arg.Substring(0, arg.Length - 5);
                    AtlasEject.Diag(int.TryParse(arg, out var ei) ? ei : 0, sk);
                    _ejectShots = _ejectClip ? 150 : 3; _ejectN = 0; _shotAt = Time.time + (_ejectClip ? 0.05f : 2.0f); _diagPhase = 7;
                    // Bildserie: feste Aufnahme-Bildrate, die Spielzeit laeuft pro Bild genau 1/20 s (Speichern bremst nicht)
                    if (_ejectClip) Time.captureFramerate = 20;
                    return;
                }
                if (kind.StartsWith("world:", StringComparison.Ordinal))
                {
                    AtlasWorld.Diag(kind.Substring(6));
                    _shotAt = Time.time + 6f; _diagPhase = 6;
                    _worldOpenShotAt = Time.time + 1.5f; _doneShotAt = -1f;
                    return;
                }
                TaskTypes? type = null;
                // "sab:lights" usw.: echte Sabotage ausloesen, dann deren (getauschtes) Minispiel oeffnen
                if (kind.StartsWith("sab:", StringComparison.Ordinal))
                {
                    if (_sabAt < 0f)
                    {
                        var sys = kind switch { "sab:lights" => SystemTypes.Electrical, "sab:comms" => SystemTypes.Comms,
                                                "sab:reactor" => SystemTypes.Reactor, _ => SystemTypes.LifeSupp };
                        // Abklingzeit der vorigen Sabotage zuruecksetzen, sonst verwirft das Spiel den Start still
                        // (04.12.: Sauerstoff und Comms liefen im Test deshalb gar nicht an)
                        DiagCloseDialogue();
                        try { var sab = SabKit.Sys<SabotageSystemType>(SystemTypes.Sabotage); if (sab != null) { sab.Timer = 0f; sab.IsDirty = true; } } catch { }
                        ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Sabotage, (byte)sys);
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: sabotage {sys} started");
                        _sabAt = Time.time + 2.5f;
                        return;
                    }
                    if (Time.time < _sabAt) return;
                    _sabAt = -1f;
                    Shot(kind.Replace(':', '_'), "tasklist");
                    type = kind switch { "sab:lights" => TaskTypes.FixLights, "sab:comms" => TaskTypes.FixComms,
                                         "sab:reactor" => TaskTypes.ResetReactor, _ => TaskTypes.RestoreOxy };
                    Swap();
                }
                else
                    foreach (var kv in AtlasMuseumBuilder.D.CustomTasks) if (kv.Value == kind) type = kv.Key;
                if (type == null || !Prefabs.TryGetValue(type.Value, out var prefab)) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: no prefab for {kind}"); _diagPhase = 4; return; }
                PlayerTask task = null;
                foreach (var t in PlayerControl.LocalPlayer.myTasks) { if (t != null && t.TaskType == type.Value) task = t; }
                // Kein passender Task: nur als Traeger fuer Begin, abgehakt wird dann NICHTS
                AtlasMinigame.DiagNoComplete = task == null;
                if (task == null) foreach (var t in PlayerControl.LocalPlayer.myTasks) { if (t != null && t.TryCast<NormalPlayerTask>() != null) { task = t; break; } }
                var cam = Camera.main;
                var go = Object.Instantiate(prefab.gameObject, cam.transform);
                go.transform.localPosition = new Vector3(0f, 0f, -50f);
                _diagGame = go.GetComponent<AtlasMinigame>();
                _diagGame.Begin(task);
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: opened {kind} on task {(task != null ? task.TaskType.ToString() : "none")}");
                _diagPhase = 1; _shotAt = Time.time + 1.5f;
                break;
            case 1:
                if (Time.time < _shotAt) return;
                Shot(kind, "start");
                AtlasMinigame.DiagFumbleEnded = false;
                AtlasMinigame.DiagAuto = true;
                _diagPhase = 2;
                break;
            case 7:
                if (Time.time < _shotAt) return;
                Shot(kind, _ejectClip ? $"f{_ejectN++:D3}" : $"t{4 - _ejectShots}");
                _ejectShots--;
                _shotAt = Time.time + (_ejectClip ? 0.01f : 1.6f);
                if (_ejectShots <= 0) { _shotAt = Time.time + 6f; _diagPhase = 8; if (_ejectClip) Time.captureFramerate = 0; }
                break;
            case 8:
                // warten, bis WrapUp gelaufen ist (Controller weg), dann weiter
                if (ExileController.Instance != null && Time.time < _shotAt) return;
                AtlasEject.ForceScene = -1;
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {kind} finished");
                _diagPhase = 4;
                break;
            case 10:
                if (AtlasRoomDiag.Tick()) _diagPhase = 4;
                break;
            case 11:
                if (StepRepro.Tick()) _diagPhase = 4;
                break;
            case 13:
                if (AtlasConsoleRooms.DiagTick()) _diagPhase = 4;
                break;
            case 14:
                if (AtlasConsoleState.DiagTick()) _diagPhase = 4;
                break;
            case 15:
                if (AtlasMapIcons.DiagTick()) _diagPhase = 4;
                break;
            case 16:
                if (AtlasWorldFx.DiagTick()) _diagPhase = 4;
                break;
            case 17:
                if (AtlasForeignTasks.DiagTick()) _diagPhase = 4;
                break;
            case 6:
                {
                    // Stationen (Lochzange, Bremse, Luke): ein Minispiel geoeffnet? Foto offen und beim Abschluss (AtlasTaskUi)
                    var open = Minigame.Instance != null ? Minigame.Instance.TryCast<AtlasMinigame>() : null;
                    if (_worldOpenShotAt > 0f && Time.time >= _worldOpenShotAt)
                    {
                        _worldOpenShotAt = -1f;
                        if (open != null) Shot(kind, "open");
                    }
                    if (open != null && _doneShotAt < 0f && open.amClosing != Minigame.CloseState.None) _doneShotAt = Time.time + 0.35f;
                    if (_doneShotAt > 0f && Time.time >= _doneShotAt) { _doneShotAt = 0f; Shot(kind, "done"); }
                }
                if (Time.time < _shotAt) return;
                _doneShotAt = -1f;
                Shot(kind, "view");
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {kind} -> {AtlasWorld.DiagState()}");
                AtlasMinigame.DiagAuto = false; _diagPhase = 4;
                break;
            case 2:
                if (AtlasMinigame.DiagFumbleEnded) { AtlasMinigame.DiagFumbleEnded = false; Shot(kind, "fumbled"); }
                if (AtlasMinigame.DiagProgress >= 0.5f || _diagGame == null || _diagGame.amClosing != Minigame.CloseState.None)
                { Shot(kind, "half"); _diagPhase = 3; _shotAt = Time.time + 60f; }
                else if (Time.time > _shotAt + 60f)
                {
                    // kein Fortschritt in 60 s (15.10.: das Geisterbrett hing, die Diagnose wartete endlos)
                    AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: {kind} made no progress in 60 s (progress {AtlasMinigame.DiagProgress:F2})");
                    Shot(kind, "stuck");
                    try { _diagGame.ForceClose(); } catch { }
                    AtlasMinigame.DiagAuto = false; _diagPhase = 4;
                }
                break;
            case 3:
                if (_diagGame == null || _diagGame.amClosing != Minigame.CloseState.None)
                {
                    // Foto des Abschlusses (Erfolgsstempel, AtlasTaskUi), solange das Minispiel noch steht
                    if (_doneShotAt < 0f) { _doneShotAt = Time.time + 0.35f; return; }
                    if (Time.time < _doneShotAt) return;
                    _doneShotAt = -1f;
                    Shot(kind, "done");
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {kind} finished and closing");
                    AtlasMinigame.DiagAuto = false; _diagPhase = 4;
                }
                else if (Time.time > _shotAt) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: {kind} did not finish in 60 s"); Shot(kind, "stuck"); _diagPhase = 4; }
                break;
        }
    }

    // Freeplay meldet eine abgelaufene kritische Sabotage mit einem Dialog ("Normally The Impostor would have just
    // won ..."). Solange er offen ist, kann der Spieler sich nicht bewegen und keine Konsole benutzen; der Reaktor-Test
    // laeuft allein immer ab (zwei Haende noetig), deshalb raeumt die Diagnose den Dialog selbst weg.
    internal static void DiagCloseDialogue()
    {
        try
        {
            var box = HudManager.Instance != null ? HudManager.Instance.Dialogue : null;
            if (box != null && box.gameObject.activeSelf) { box.Hide(); AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: closed the freeplay dialogue"); }
        }
        catch { }
    }

    private static System.Collections.IEnumerator DoorDiag(SystemTypes grp)
    {
        OpenableDoor door = null;
        foreach (var d in ShipStatus.Instance.AllDoors) if (d != null && d.Room == grp) { door = d; break; }
        if (door == null) { AtlasPlugin.Logger.LogError($"{LogPrefix} diag: no door of {grp}"); _diagPhase = 4; yield break; }
        var lp = PlayerControl.LocalPlayer;
        lp.NetTransform.RpcSnapTo((Vector2)door.transform.position + new Vector2(1.2f, -1.2f));
        yield return new WaitForSeconds(1f);
        Shot($"doors{grp}", "open");
        ShipStatus.Instance.RpcCloseDoorsOfType(grp);
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: closing doors of {grp}");
        foreach (float t in new[] { 0.06f, 0.1f, 0.1f, 1.5f })
        {
            yield return new WaitForSeconds(t);
            Shot($"doors{grp}", "closing");
        }
        _diagPhase = 4;
    }

    private static System.Collections.IEnumerator FadeDiag()
    {
        var (x0, x1, baseY, top) = AtlasMuseumBuilder.TallestFadeProp();
        if (top <= baseY) { AtlasPlugin.Logger.LogError($"{LogPrefix} diag: no fade prop"); _diagPhase = 4; yield break; }
        PlayerControl dummy = null;
        foreach (var pc in PlayerControl.AllPlayerControls) if (pc != null && pc != PlayerControl.LocalPlayer) { dummy = pc; break; }
        if (dummy == null) { AtlasPlugin.Logger.LogError($"{LogPrefix} diag: no dummy"); _diagPhase = 4; yield break; }
        float cx = (x0 + x1) / 2f;
        PlayerControl.LocalPlayer.NetTransform.RpcSnapTo(new Vector2(cx, baseY - 1.6f));
        dummy.NetTransform.SnapTo(new Vector2(cx + 0.3f, baseY + 0.7f));      // transform.position allein setzt der NetTransform zurueck
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: fade prop x {x0:F1}..{x1:F1}, base {baseY:F1}, top {top:F1}; dummy behind it");
        yield return new WaitForSeconds(1.5f);
        Shot("fade", "behind");
        dummy.NetTransform.SnapTo(new Vector2(cx + 2.5f, baseY - 1.0f));
        yield return new WaitForSeconds(1.5f);
        Shot("fade", "away");
        _diagPhase = 4;
    }

    private static void CheckSpawnRing()
    {
        var ship = ShipStatus.Instance;
        float feetOffset = AtlasMuseumBuilder.FeetOffset();
        foreach (float offset in new[] { 0f, feetOffset })
        {
            int blocked = 0;
            string firstHit = "";
            for (int degree = 0; degree < 360; degree++)
            {
                float angle = degree * Mathf.Deg2Rad;
                Vector2 foot = (Vector2)ship.InitialSpawnCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ship.SpawnRadius;
                foot.y -= offset;
                foreach (var hit in Physics2D.OverlapCircleAll(foot, 0.25f, Constants.ShipAndObjectsMask))
                {
                    if (hit == null || hit.isTrigger) continue;
                    if (blocked == 0) firstHit = hit.name;
                    blocked++;
                    break;
                }
            }
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} spawnring {ship.InitialSpawnCenter}, radius {ship.SpawnRadius:F2}, foot offset {offset:F3}: {blocked}/360 blocked {firstHit}");
        }
    }

    private static void DumpColliders()
    {
        int n = 0;
        foreach (var c in Object.FindObjectsOfType<Collider2D>())
        {
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            var b = c.bounds;
            string path = c.name;
            for (var t = c.transform.parent; t != null && path.Length < 120; t = t.parent) path = t.name + "/" + path;
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} collider {c.GetIl2CppType().Name} trigger={c.isTrigger} layer={c.gameObject.layer} " +
                $"min=({b.min.x:F2},{b.min.y:F2}) max=({b.max.x:F2},{b.max.y:F2}) {path}");
            n++;
        }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} {n} collider(s) dumped");
    }

    private static System.Collections.IEnumerator VentDiag(int id)
    {
        Vent vent = null;
        foreach (var v in ShipStatus.Instance.AllVents) if (v != null && v.Id == id) vent = v;
        if (vent == null) { AtlasPlugin.Logger.LogError($"{LogPrefix} diag: no vent {id}"); _diagPhase = 4; yield break; }
        var lp = PlayerControl.LocalPlayer;
        lp.NetTransform.RpcSnapTo((Vector2)vent.transform.position + new Vector2(0.9f, 0f));
        yield return new WaitForSeconds(1f);
        Shot($"vent{id}", "rest");
        lp.MyPhysics.RpcEnterVent(id);
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: entering vent {id}");
        foreach (float t in new[] { 0.08f, 0.1f, 0.15f, 0.3f })
        {
            yield return new WaitForSeconds(t);
            Shot($"vent{id}", "enter");
        }
        yield return new WaitForSeconds(1.5f);
        lp.MyPhysics.RpcExitVent(id);
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: leaving vent {id}");
        foreach (float t in new[] { 0.1f, 0.2f })
        {
            yield return new WaitForSeconds(t);
            Shot($"vent{id}", "exit");
        }
        yield return new WaitForSeconds(1.5f);
        Shot($"vent{id}", "after");
        _diagPhase = 4;
    }

    internal static void Shot(string kind, string tag)
    {
        string dir = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "AtlasShots");
        System.IO.Directory.CreateDirectory(dir);
        string file = System.IO.Path.Combine(dir, $"task_{kind.Replace(':', '_')}_{tag}_{DateTime.Now:HHmmss}.png");
        ScreenCapture.CaptureScreenshot(file);
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag shot -> {file}");
    }
}

/// <summary>Autotest "step:TaskType": einen mehrstufigen Task einen Schritt weiterschalten und
/// beobachten (Absturzsuche 24.09.).</summary>
internal static class StepRepro
{
    private static TaskTypes _type;
    private static float _t0, _next;
    private static int _phase;
    private static bool _viaMinigame;
    private static NormalPlayerTask _task;
    private static bool _gcDone;
    // Standpunkte vor der Konsole (relativ zur Konsole). Der erste liegt 0,45 m darunter; haengt die Konsole dicht ueber
    // einer Wand, stehen die Fuesse dann in der Wand und die Wandpruefung sperrt (Glacier, SubmitScan, 11.12.).
    private static readonly Vector2[] StandSpots = { new(0f, -0.45f), new(0f, 0.1f), new(-0.5f, 0.1f), new(0.5f, 0.1f), new(0f, 0.6f) };
    private static int _standTry;

    internal static void Begin(string typeName, bool viaMinigame = false)
    {
        _phase = 0;
        _viaMinigame = viaMinigame;
        _gcDone = false;
        if (!Enum.TryParse(typeName, out _type)) { AtlasPlugin.Logger.LogError($"[Atlas/Step] unknown task type {typeName}"); _phase = 9; return; }
        try
        {
            var ship = ShipStatus.Instance;
            var ids = new List<byte>();
            foreach (var arr in new[] { ship.CommonTasks, ship.LongTasks, ship.ShortTasks })
                if (arr != null) foreach (var t in arr) if (t != null) ids.Add((byte)t.Index);
            PlayerControl.LocalPlayer.Data.RpcSetTasks(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>(ids.ToArray()));
            AtlasPlugin.Logger.LogInfo($"[Atlas/Step] assigned {ids.Count} task(s), target {_type}");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogError($"[Atlas/Step] assign failed: {e}"); _phase = 9; return; }
        _t0 = Time.time + 2f; _phase = 1;
    }

    // wie das Spiel selbst: die Konsole, deren FindTask genau diesen Task liefert
    private static Console ConsoleFor(NormalPlayerTask task)
    {
        foreach (var c in Object.FindObjectsOfType<Console>())
        {
            if (c == null) continue;
            PlayerTask t = null;
            try { t = c.FindTask(PlayerControl.LocalPlayer); } catch { }
            if (t != null && t.Pointer == task.Pointer) return c;
        }
        return null;
    }

    internal static bool Tick()
    {
        if (_phase == 9) return true;
        if (Time.time < _t0) return false;
        try
        {
            switch (_phase)
            {
                case 1:
                    NormalPlayerTask task = null;
                    foreach (var t in PlayerControl.LocalPlayer.myTasks)
                    {
                        var n = t != null ? t.TryCast<NormalPlayerTask>() : null;
                        if (n != null && n.TaskType == _type) { task = n; break; }
                    }
                    if (task == null) { AtlasPlugin.Logger.LogError($"[Atlas/Step] no {_type} task"); return true; }
                    if (_viaMinigame)
                    {
                        // wie ein Spieler: zur Konsole, Console.Use, das Minispiel spielt sich selbst
                        // Der Sichttest laesst das Kamerabild offen. Steht dieser Test als erster Teil, ist CanMove
                        // deshalb aus und die Konsole meldet could False (Glacier, SubmitScan, 11.12.).
                        if (Minigame.Instance != null)
                        {
                            AtlasPlugin.Logger.LogInfo($"[Atlas/Step] closing leftover {Minigame.Instance.name}");
                            Minigame.Instance.Close();
                        }
                        var con = ConsoleFor(task);
                        if (con == null) { AtlasPlugin.Logger.LogError($"[Atlas/Step] no console for {_type}"); return true; }
                        _standTry = 0;
                        PlayerControl.LocalPlayer.NetTransform.RpcSnapTo((Vector2)con.transform.position + StandSpots[0]);
                        _task = task; _t0 = Time.time + 1f; _phase = 3;
                        AtlasPlugin.Logger.LogInfo($"[Atlas/Step] walking to {con.name}");
                        return false;
                    }
                    int before = task.taskStep;
                    AtlasPlugin.Logger.LogInfo($"[Atlas/Step] {_type}: NextStep from {before} of {task.MaxStep}, showStep {task.ShowTaskStep}");
                    task.NextStep();
                    AtlasPlugin.Logger.LogInfo($"[Atlas/Step] {_type}: now {task.taskStep} of {task.MaxStep}, complete {task.IsComplete}, room {task.StartAt}");
                    _next = Time.time + 1f; _t0 = Time.time; _phase = 2;
                    return false;
                case 3:
                {
                    var con = ConsoleFor(_task);
                    float d = con.CanUse(PlayerControl.LocalPlayer.Data, out bool can, out bool could);
                    AtlasPlugin.Logger.LogInfo($"[Atlas/Step] {con.name}: CanUse {can}, could {could}, dist {d:F2}, canMove {PlayerControl.LocalPlayer.CanMove}, open {(Minigame.Instance != null ? Minigame.Instance.name : "none")}");
                    if (!can && ++_standTry < StandSpots.Length)
                    {
                        AtlasPlugin.Logger.LogInfo($"[Atlas/Step] not usable from here, trying stand spot {_standTry}");
                        PlayerControl.LocalPlayer.NetTransform.RpcSnapTo((Vector2)con.transform.position + StandSpots[_standTry]);
                        _t0 = Time.time + 0.6f;
                        return false;
                    }
                    AtlasMinigame.DiagAuto = true;
                    con.Use();
                    AtlasPlugin.Logger.LogInfo($"[Atlas/Step] minigame {(Minigame.Instance != null ? Minigame.Instance.name : "none")}");
                    _t0 = Time.time + 0.5f; _phase = 4;
                    return false;
                }
                case 4:
                    // Hypothese 24.09.: der Logger des Minispiels (Minigame.logger, +0x40) wird vom
                    // il2cpp-GC eingesammelt, solange das Minispiel offen ist. Einmal waehrend des
                    // Spiels hart aufraeumen lassen; stuerzt Close danach reproduzierbar ab, stimmt sie.
                    if (!_gcDone && Minigame.Instance != null && Time.time > _t0 + 1.5f)
                    {
                        _gcDone = true;
                        Il2CppSystem.GC.Collect();
                        System.GC.Collect();
                        Il2CppSystem.GC.Collect();
                        AtlasPlugin.Logger.LogInfo("[Atlas/Step] forced il2cpp + managed GC while the minigame is open");
                    }
                    // Minispiele des Spiels (Aufgaben aus anderen Karten) spielen sich nicht selbst: Foto, schliessen
                    if (Minigame.Instance != null && Minigame.Instance.TryCast<AtlasMinigame>() == null && Time.time > _t0 + 2.5f)
                    {
                        AtlasTasks.Shot($"mg_{_type}", "open");
                        try { Minigame.Instance.Close(); } catch { }
                        return false;
                    }
                    // warten, bis das Minispiel den Schritt gemacht und sich geschlossen hat
                    if (Minigame.Instance != null && Time.time < _t0 + 60f) return false;
                    AtlasMinigame.DiagAuto = false;
                    AtlasPlugin.Logger.LogInfo($"[Atlas/Step] {_type}: minigame closed, now {_task.taskStep} of {_task.MaxStep}, room {_task.StartAt}");
                    _next = Time.time + 1f; _t0 = Time.time; _phase = 2;
                    return false;
                case 2:
                    if (Time.time < _next) return false;
                    float el = Time.time - _t0;
                    AtlasPlugin.Logger.LogInfo($"[Atlas/Step] alive {el:F0}s");
                    if (el >= 3f && el < 4f) { HudManager.Instance.ToggleMapVisible(new MapOptions { Mode = MapOptions.Modes.Normal }); AtlasPlugin.Logger.LogInfo("[Atlas/Step] map opened"); }
                    if (el >= 7f && el < 8f && MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen) { MapBehaviour.Instance.Close(); AtlasPlugin.Logger.LogInfo("[Atlas/Step] map closed"); }
                    _next = Time.time + 1f;
                    if (el >= 20f) { AtlasPlugin.Logger.LogInfo($"[Atlas/Step] {_type}: survived 20 s"); return true; }
                    return false;
            }
        }
        catch (Exception e) { AtlasPlugin.Logger.LogError($"[Atlas/Step] failed: {e}"); return true; }
        return true;
    }
}
