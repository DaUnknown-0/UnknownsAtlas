// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasMapIcons - Kartensymbole je Task-Art (Baustein B5, 04.12.).
//
// Auf Atlas-Karten zeigt die Uebersichtskarte jede eigene Task-Markierung als runde Plakette mit einem Zeichen fuer die
// Task-Art (task_map_<schluessel>.png aus dem Asset-Repo) statt des einheitlichen gelben Spielsymbols. Mehrteilige
// Tasks (MaxStep > 1) tragen unten rechts die Nummer des naechsten Schritts (1-basiert) auf einem hellen Punkt.
//
// Spielcode (Interop + GameAssembly gelesen, 04.12.):
//   - MapTaskOverlay.icons ist ein ObjectPoolBehavior mit PooledMapIcon; MapTaskOverlay.data (string -> PooledMapIcon)
//     haelt die gerade ausgegebenen Markierungen.
//   - Show und Update rufen SetIconLocation(task) direkt auf (kein Inlining). SetIconLocation holt je Ort eine Markierung
//     aus dem Pool, setzt Groesse, Farbe (Notfall rot, sonst gelb), Name, lastMapTaskStep und Lage, schaltet bei
//     Notfall oder TaskStep > 0 die AlphaPulse an und traegt sie unter task.name + Index in data ein.
//   - AlphaPulse.Update schreibt JEDES Bild rend.color = (baseColor.rgb, pulsierendes Alpha); SetColor setzt baseColor.
//     SetIconLocation ruft SetColor nicht. Deshalb wird neben rend.color auch baseColor auf Weiss gestellt (und beim
//     Zurueckgeben in den Pool wiederhergestellt), sonst faerbt das Spiel die Plakette gelb.
//   - Hide gibt alle Markierungen aus data an den Pool zurueck und leert data.
//
// Zuordnung Markierung -> Task: Prefix von SetIconLocation merkt sich den Inhalt von data, der Postfix nimmt alles, was
// neu dazukam oder unter seinem Schluessel ein anderes Objekt traegt. Das haengt nicht am Schluesselformat.
// Pool: beim Ausgeben setzt der Postfix das Bild immer neu (auch zurueck auf das Spielsymbol), Hide und Show raeumen
// alle bekannten Markierungen auf; eine Ziffer haengt als Kind "Atlas_MapStep" und wird bei jedem Ausgeben neu
// gesetzt oder ausgeschaltet. Notfall- und Sabotage-Tasks bleiben unberuehrt.
//
// Nur lokal, kein Netzcode. Fehlt eine Datei (oder ist sie noch nicht geladen), bleibt die Markierung wie im Spiel;
// beim naechsten Oeffnen der Karte wird erneut nachgesehen. Plaketten aus AtlasAssets.OwnSprite (HideAndDontSave,
// schliesst DontUnloadUnusedAsset ein), Ziffern gezeichnet mit denselben Flags.

using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasMapIcons
{
    private const string LogPrefix = "[Atlas/MapIcons]";
    internal const string StepName = "Atlas_MapStep";
    private const float StepWidth = 0.52f;          // Durchmesser des Ziffernpunkts, Anteil der Plakettenbreite
    private const float StepOffset = 0.33f;         // Mitte des Punkts von der Plakettenmitte, Anteil der Breite
    private const float StepCheckEvery = 0.25f;

    private sealed class Entry
    {
        public PooledMapIcon Icon;
        public PlayerTask Task;
        public TaskTypes Type;
        public string IconKey;                      // null = Spielsymbol
        public Sprite Orig;                         // Spielsymbol vor dem Tausch
        public bool BaseSaved;
        public Color OrigBase;                      // AlphaPulse.baseColor vor dem Tausch
        public SpriteRenderer Step;
        public int Shown;                           // angezeigte Schrittnummer, 0 = keine
    }

    private static readonly Dictionary<IntPtr, Entry> Entries = new();
    private static readonly Dictionary<string, IntPtr> Before = new();
    private static readonly Dictionary<string, Sprite> Plaques = new();
    private static readonly HashSet<string> MissingFiles = new();
    private static readonly HashSet<IntPtr> OwnPtrs = new();
    private static readonly Dictionary<int, Sprite> StepSprites = new();
    private static Sprite _gameSprite;
    private static float _nextStepCheck;
    private static int _errors;

    private static bool Enabled => AtlasPlugin.CfgMapIcons is { Value: true } && AtlasMuseumBuilder.Active;

    /// <summary>Schluessel der Plakette (task_map_&lt;schluessel&gt;.png) nach Task-Art; Atlas-Karten behalten die Skeld-Arten.</summary>
    internal static string KeyFor(TaskTypes t) => t switch
    {
        TaskTypes.FixWiring => "wires",
        TaskTypes.SwipeCard => "card",
        TaskTypes.CalibrateDistributor => "dial",
        TaskTypes.ChartCourse => "route",
        TaskTypes.CleanO2Filter => "clean",
        TaskTypes.DivertPower => "power",
        TaskTypes.PrimeShields => "lamp",
        TaskTypes.StabilizeSteering => "steer",
        TaskTypes.UnlockManifolds => "valve",
        TaskTypes.UploadData => "data",
        TaskTypes.AlignEngineOutput => "gear",
        TaskTypes.ClearAsteroids => "target",
        TaskTypes.EmptyGarbage or TaskTypes.EmptyChute => "bin",
        TaskTypes.FuelEngines => "fuel",
        TaskTypes.InspectSample => "sample",
        TaskTypes.StartReactor => "start",
        TaskTypes.SubmitScan => "scan",
        _ => "other",
    };

    /// <summary>Kartenabbau (ShipStatus.OnDestroy): die Karte stirbt mit, nur die Verwaltung leeren.</summary>
    internal static void Reset()
    {
        Entries.Clear();
        Before.Clear();
        MissingFiles.Clear();
        _errors = 0;
    }

    // ------------------------------------------------------------------ Patches

    [HarmonyPrefix]
    [HarmonyPatch(typeof(MapTaskOverlay), nameof(MapTaskOverlay.Show))]
    private static void MapTaskOverlay_Show_Prefix()
    {
        // Frisch oeffnen: fehlende Dateien neu pruefen (Download kann inzwischen fertig sein), Reste aufraeumen
        MissingFiles.Clear();
        if (Entries.Count > 0) RestoreAll();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MapTaskOverlay), nameof(MapTaskOverlay.Hide))]
    private static void MapTaskOverlay_Hide_Postfix()
    {
        if (Entries.Count > 0) RestoreAll();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(MapTaskOverlay), nameof(MapTaskOverlay.SetIconLocation))]
    private static void MapTaskOverlay_SetIconLocation_Prefix(MapTaskOverlay __instance)
    {
        Before.Clear();
        if (!Enabled || __instance == null) return;
        try
        {
            var data = __instance.data;
            if (data == null) return;
            foreach (var kv in data)
                Before[kv.Key] = kv.Value != null ? kv.Value.Pointer : IntPtr.Zero;
        }
        catch (Exception e) { Warn("snapshot", e); }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MapTaskOverlay), nameof(MapTaskOverlay.SetIconLocation))]
    private static void MapTaskOverlay_SetIconLocation_Postfix(MapTaskOverlay __instance, PlayerTask task)
    {
        if (!Enabled || __instance == null || task == null) return;
        try
        {
            var data = __instance.data;
            if (data == null) return;
            foreach (var kv in data)
            {
                var icon = kv.Value;
                if (icon == null) continue;
                if (Before.TryGetValue(kv.Key, out var had) && had == icon.Pointer) continue;
                Apply(icon, task);
            }
        }
        catch (Exception e) { Warn("apply", e); }
        finally { Before.Clear(); }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MapTaskOverlay), nameof(MapTaskOverlay.Update))]
    private static void MapTaskOverlay_Update_Postfix()
    {
        if (Entries.Count == 0) return;
        try
        {
            bool check = Time.time >= _nextStepCheck;
            if (check) _nextStepCheck = Time.time + StepCheckEvery;
            foreach (var e in Entries.Values)
            {
                if (e.IconKey == null || e.Icon == null) continue;
                if (check)
                {
                    int n = NextStep(e.Task);
                    if (n != e.Shown) SetStep(e, n);
                }
                // Die Ziffer folgt dem Pulsieren der Plakette, bleibt aber lesbar
                if (e.Step != null && e.Shown > 0 && e.Icon.rend != null)
                {
                    var c = e.Step.color;
                    c.a = Mathf.Max(0.6f, e.Icon.rend.color.a);
                    e.Step.color = c;
                }
            }
        }
        catch (Exception e) { Warn("update", e); }
    }

    // ------------------------------------------------------------------ Markierung

    private static void Apply(PooledMapIcon icon, PlayerTask task)
    {
        var r = icon.rend;
        if (r == null) return;
        if (!Entries.TryGetValue(icon.Pointer, out var e))
        {
            e = new Entry { Icon = icon };
            Entries[icon.Pointer] = e;
        }
        else Restore(e);                                       // Pool-Objekt mit altem Zustand: erst zurueck auf das Spiel
        e.Icon = icon;
        e.Task = task;
        e.Type = task.TaskType;
        e.IconKey = null;

        var cur = r.sprite;
        if (cur != null && !OwnPtrs.Contains(cur.Pointer)) _gameSprite = cur;
        e.Orig = cur != null && !OwnPtrs.Contains(cur.Pointer) ? cur : _gameSprite;

        if (IsEmergency(task) || e.Orig == null) { SetStep(e, 0); return; }

        string key = KeyFor(task.TaskType);
        var plaque = Plaque(key, e.Orig.bounds.size.x);
        if (plaque == null) { SetStep(e, 0); return; }         // Datei fehlt: Spielsymbol bleibt unveraendert

        e.IconKey = key;
        r.sprite = plaque;
        var c = r.color;
        r.color = new Color(1f, 1f, 1f, c.a);
        var pulse = icon.alphaPulse;
        if (pulse != null)
        {
            var b = pulse.baseColor;
            e.OrigBase = b;
            e.BaseSaved = true;
            pulse.baseColor = new Color(1f, 1f, 1f, b.a);
        }
        SetStep(e, NextStep(task));
    }

    /// <summary>Markierung zurueck auf das Spielsymbol, Ziffer aus.</summary>
    private static void Restore(Entry e)
    {
        try
        {
            var icon = e.Icon;
            if (icon == null) return;
            var r = icon.rend;
            if (r != null && r.sprite != null && OwnPtrs.Contains(r.sprite.Pointer) && e.Orig != null) r.sprite = e.Orig;
            if (e.BaseSaved)
            {
                var pulse = icon.alphaPulse;
                // nur zuruecksetzen, solange noch unser Weiss drinsteht (ein SetColor von anderer Seite gewinnt)
                if (pulse != null)
                {
                    var b = pulse.baseColor;
                    if (b.r == 1f && b.g == 1f && b.b == 1f) pulse.baseColor = e.OrigBase;
                }
                e.BaseSaved = false;
            }
            if (e.Step == null) e.Step = FindStep(icon);
            if (e.Step != null) e.Step.gameObject.SetActive(false);
            e.Shown = 0;
            e.IconKey = null;
        }
        catch { }
    }

    private static void RestoreAll()
    {
        foreach (var e in Entries.Values) Restore(e);
        Entries.Clear();
    }

    private static bool IsEmergency(PlayerTask task)
    {
        try
        {
            if (PlayerTask.TaskIsEmergency(task)) return true;
            return task.TryCast<SabotageTask>() != null;
        }
        catch { return true; }                                   // im Zweifel nicht anfassen
    }

    /// <summary>Nummer des naechsten Schritts (1-basiert) bei mehrteiligen, offenen Tasks, sonst 0.</summary>
    private static int NextStep(PlayerTask task)
    {
        try
        {
            if (task == null) return 0;
            var n = task.TryCast<NormalPlayerTask>();
            if (n == null || n.MaxStep <= 1 || n.IsComplete) return 0;
            return Mathf.Clamp(n.taskStep + 1, 1, n.MaxStep);
        }
        catch { return 0; }
    }

    private static void SetStep(Entry e, int n)
    {
        e.Shown = n;
        var icon = e.Icon;
        if (icon == null) return;
        if (e.Step == null) e.Step = FindStep(icon);
        if (n <= 0 || e.IconKey == null)
        {
            if (e.Step != null) e.Step.gameObject.SetActive(false);
            e.Shown = 0;
            return;
        }
        var r = icon.rend;
        float w = e.Orig != null ? e.Orig.bounds.size.x : 0.3f;
        if (e.Step == null)
        {
            var go = new GameObject(StepName) { layer = icon.gameObject.layer };
            go.transform.SetParent(icon.transform, false);
            e.Step = go.AddComponent<SpriteRenderer>();
        }
        var sr = e.Step;
        sr.gameObject.layer = icon.gameObject.layer;
        sr.transform.localPosition = new Vector3(w * StepOffset, -w * StepOffset, -0.01f);
        sr.transform.localRotation = Quaternion.identity;
        sr.transform.localScale = Vector3.one * (w * StepWidth);   // Ziffern-Sprite ist eine Einheit breit
        sr.sprite = StepSprite(n);
        if (r != null)
        {
            sr.sortingLayerID = r.sortingLayerID;
            sr.sortingOrder = r.sortingOrder + 1;
        }
        sr.color = Color.white;
        sr.gameObject.SetActive(true);
    }

    private static SpriteRenderer FindStep(PooledMapIcon icon)
    {
        var t = icon.transform.Find(StepName);
        return t != null ? t.GetComponent<SpriteRenderer>() : null;
    }

    // ------------------------------------------------------------------ Grafik

    private static Sprite Plaque(string key, float width)
    {
        string id = $"{key}@{width:F3}";
        if (Plaques.TryGetValue(id, out var have) && have != null) return have;
        if (MissingFiles.Contains(key)) return null;
        Sprite s = null;
        try
        {
            string file = $"task_map_{key}.png";
            // Exists zuerst: eine (noch) fehlende Datei ist kein Fehler und schreibt nichts ins Log
            if (AtlasAssetStore.Exists(null, $"UnknownsAtlas.Resources.{file}"))
                s = AtlasAssets.OwnSprite(file, width, true, TextureWrapMode.Clamp);
        }
        catch { s = null; }
        if (s == null) { MissingFiles.Add(key); return null; }
        Plaques[id] = s;
        OwnPtrs.Add(s.Pointer);
        return s;
    }

    private const int N = 48;

    // 3 x 5 Ziffern, Zeilen von oben, je drei Bits (links = 4)
    private static readonly int[][] Glyphs =
    {
        new[] { 7, 5, 5, 5, 7 }, new[] { 2, 6, 2, 2, 7 }, new[] { 7, 1, 7, 4, 7 }, new[] { 7, 1, 7, 1, 7 }, new[] { 5, 5, 7, 1, 1 },
        new[] { 7, 4, 7, 1, 7 }, new[] { 7, 4, 7, 5, 7 }, new[] { 7, 1, 1, 2, 2 }, new[] { 7, 5, 7, 5, 7 }, new[] { 7, 5, 7, 1, 7 },
    };

    /// <summary>Heller Punkt mit dunklem Rand und dunkler Ziffer, eine Einheit breit.</summary>
    private static Sprite StepSprite(int n)
    {
        if (StepSprites.TryGetValue(n, out var have) && have != null) return have;
        string digits = n.ToString();
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        var px = new Color32[N * N];
        var fill = new Color(1f, 0.97f, 0.88f);
        var dark = new Color(0.11f, 0.09f, 0.07f);
        // Ziffernfeld: 5 Zellen hoch, 3 Zellen je Ziffer plus 1 Zelle Abstand
        int cols = digits.Length * 4 - 1;
        float cell = Mathf.Min(1.0f / 5f, 1.25f / cols);       // in [-1, 1]
        float gw = cols * cell, gh = 5 * cell;
        const int SS = 4;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);
                float disc = Cov(d - 0.96f);
                float ring = Mathf.Clamp01(Cov(d - 0.96f) - Cov(d - 0.80f));
                // Ziffer: Ueberabtastung je Pixel
                int hit = 0;
                for (int sy = 0; sy < SS; sy++)
                    for (int sx = 0; sx < SS; sx++)
                    {
                        float su = (x + (sx + 0.5f) / SS) / N * 2f - 1f, sv = (y + (sy + 0.5f) / SS) / N * 2f - 1f;
                        float gx = (su + gw * 0.5f) / cell, gy = (gh * 0.5f - sv) / cell;
                        if (gx < 0f || gy < 0f || gx >= cols || gy >= 5f) continue;
                        int cx = (int)gx, cy = (int)gy;
                        int di = cx / 4, col = cx % 4;
                        if (col == 3) continue;
                        int g = digits[di] - '0';
                        if ((Glyphs[g][cy] & (4 >> col)) != 0) hit++;
                    }
                float glyph = hit / (float)(SS * SS);
                float ink = Mathf.Clamp01(ring + glyph);
                var c = Color.Lerp(fill, dark, ink);
                c.a = disc;
                px[y * N + x] = c;
            }
        tex.SetPixels32(px);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        var sprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        StepSprites[n] = sprite;
        return sprite;
    }

    /// <summary>Deckung aus einem Abstand (negativ = innen, in Einheiten von [-1, 1]), weich ueber einen Pixel.</summary>
    private static float Cov(float sd) => Mathf.Clamp01(0.5f - sd * N * 0.5f);

    private static void Warn(string what, Exception e)
    {
        if (_errors++ < 3) AtlasPlugin.Logger.LogWarning($"{LogPrefix} {what} failed: {e.Message}");
    }

    // ------------------------------------------------------------------ Autotest "mapicons"

    private static int _dPhase;
    private static float _dAt;

    internal static void DiagBegin()
    {
        _dPhase = 1;
        _dAt = Time.time + 1.0f;
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: start (enabled {AtlasPlugin.CfgMapIcons is { Value: true }}, atlas map {AtlasMuseumBuilder.Active})");
    }

    /// <summary>true, wenn fertig.</summary>
    internal static bool DiagTick()
    {
        if (Time.time < _dAt) return false;
        try
        {
            switch (_dPhase)
            {
                case 1:
                    if (!AtlasMuseumBuilder.Active) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL no Atlas map built"); return End(); }
                    if (Minigame.Instance != null) { try { Minigame.Instance.ForceClose(); } catch { } }
                    if (MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen) MapBehaviour.Instance.Close();
                    HudManager.Instance.ToggleMapVisible(new MapOptions { Mode = MapOptions.Modes.Normal });
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: map opened");
                    _dPhase = 2; _dAt = Time.time + 1.5f;
                    return false;
                case 2:
                {
                    var map = MapBehaviour.Instance;
                    if (map == null || !map.IsOpen || map.taskOverlay == null) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL map did not open"); return End(); }
                    var data = map.taskOverlay.data;
                    int markers = 0, withIcon = 0, withStep = 0;
                    if (data != null)
                        foreach (var kv in data)
                        {
                            var icon = kv.Value;
                            if (icon == null) continue;
                            markers++;
                            string type = "?", shown = "game", step = "-";
                            if (Entries.TryGetValue(icon.Pointer, out var e))
                            {
                                type = e.Type.ToString();
                                if (e.IconKey != null && icon.rend != null && icon.rend.sprite != null && OwnPtrs.Contains(icon.rend.sprite.Pointer))
                                { shown = e.IconKey; withIcon++; }
                                if (e.Shown > 0 && e.Step != null && e.Step.gameObject.activeSelf) { step = e.Shown.ToString(); withStep++; }
                            }
                            var col = icon.rend != null ? icon.rend.color : Color.clear;
                            AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: marker '{kv.Key}' task {type} icon {shown} step {step} " +
                                                       $"color ({col.r:F2},{col.g:F2},{col.b:F2},{col.a:F2}) active {icon.gameObject.activeInHierarchy}");
                        }
                    if (markers == 0) AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL no task markers on the open map");
                    else AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: OK {markers} markers, {withIcon} with icon, {withStep} with step");
                    AtlasTasks.Shot("mapicons", "open");
                    _dPhase = 3; _dAt = Time.time + 0.8f;
                    return false;
                }
                case 3:
                    if (MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen) MapBehaviour.Instance.Close();
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: map closed, {Entries.Count} marker(s) still tracked");
                    return End();
            }
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"{LogPrefix} diag: FAIL {e}");
            return End();
        }
        return false;
    }

    private static bool End()
    {
        _dPhase = 0;
        return true;
    }
}
