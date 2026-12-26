// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasConsoleState - Welt-Konsolen mit Zustand (Baustein B4, 04.12.).
//
// Jede Task-Konsole einer Atlas-Karte zeigt dem LOKALEN Spieler, wie es um sie steht, wie der gelbe Umriss nur bei ihm:
//   - offen:    die Konsole ist jetzt der gueltige naechste Schritt eines unerledigten eigenen Tasks (leises Glitzern,
//               zwei bis drei Sterne neben dem Konsolenbild, task_state_spark.png)
//   - in Arbeit: hier wurde ein Schritt gemacht, und derselbe Task braucht die Konsole noch einmal oder wartet
//               (Inspect Sample im Zeitlauf, Fuel zwischen Kanister und Motor; gelbe Plakette, task_state_busy.png)
//   - erledigt: hier wurde ein Schritt gemacht, und kein eigener offener Task braucht die Konsole mehr (gruene
//               Haken-Plakette, task_state_done.png, ploppt kurz auf und bleibt bis Rundenende)
// Kein Netzcode, nichts davon sehen andere Spieler. Impostor (Fake-Tasks) sehen nichts, Geister weiter.
// Sabotage-Konsolen bleiben unberuehrt; Admin, Kameras, Vitals, Tueren und Vents sind keine Console und
// stehen gar nicht erst in ShipStatus.AllConsoles.
//
// Wer "hier einen Schritt gemacht" hat: viermal pro Sekunde ein Abdruck der eigenen Tasks (Schritt, fertig, Summe
// ueber Data; Fuel zaehlt seine Kanister in Data[1], ohne NextStep). Aendert sich ein Task, geht der Schritt an die
// Konsole des offenen Minispiels (Minigame.Console, jeden Takt gemerkt) oder, wenn es schon zu ist, an die zuletzt
// benutzte Konsole der letzten Sekunden. Erst dann rechnet die Klasse alle Konsolen gegen alle Tasks neu (und
// ausserdem alle zwei Sekunden), vorgefiltert nach Task-Art. Die Animation laeuft pro Bild, aber nur fuer Marken in
// Kameranaehe, und ruht im Meeting und bei offener Karte.
//
// Alle Marken haengen am ShipStatus (Layer 11 wie AtlasWorldFx, Wurzel und Kinder) und sterben mit der Runde;
// Reset raeumt die Verwaltung beim Kartenabbau und am Rundenende. Die Grafiken kommen aus dem Asset-Repo
// (AtlasAssets.OwnSprite); fehlt eine Datei, zeichnet die Klasse einen einfachen Ersatz (Stern, gelber Kreis,
// gruener Kreis mit Haken). Beide Wege tragen HideAndDontSave (schliesst DontUnloadUnusedAsset ein).

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasConsoleState
{
    private const string LogPrefix = "[Atlas/State]";
    private const float PollEvery = 0.25f;          // Abdruck der eigenen Tasks
    private const float FullEvery = 2.0f;           // Sicherheitsnetz: alles neu, auch ohne erkannte Aenderung
    private const float LastUseWindow = 4.0f;       // so lange nach dem Schliessen zaehlt die zuletzt benutzte Konsole
    private const float PlaqueSize = 0.30f, SparkSize = 0.22f;
    private const float PopTime = 0.35f;
    private const float NearX = 8.5f, NearY = 6f;   // Kameranaehe fuer die Animation

    internal enum State { None, Open, Busy, Done }

    private sealed class Mark
    {
        public Console C;
        public IntPtr Ptr;
        public string Key;
        public HashSet<TaskTypes> Types;            // TaskTypes + ValidTasks der Konsole (Vorfilter)
        public GameObject Root;
        public SpriteRenderer Plaque;
        public SpriteRenderer[] Sparks;
        public readonly Transform[] SparkT = new Transform[3];
        public readonly bool[] SparkOff = new bool[3];
        public float Z;
        public Vector2 Min, Max;                    // Rahmen des Konsolenbilds
        public State S;
        public float PopAt = -1f;
        public float Phase;
        public readonly HashSet<IntPtr> Touched = new();   // Tasks, die hier einen Schritt gemacht haben
    }

    private static readonly List<Mark> Marks = new();
    private static readonly Dictionary<IntPtr, Mark> ByPtr = new();
    private static readonly List<Mark> Animated = new();
    private static readonly Dictionary<IntPtr, (int Step, bool Done, int Data)> Prints = new();
    private static Transform _cam;
    private static ShipStatus _ship;
    private static int _consoleCount = -1;
    private static float _nextPoll, _nextFull;
    private static IntPtr _mgPtr;
    private static Console _lastUsed;
    private static float _lastUsedAt = -99f;
    private static bool _hidden, _dirty;
    private static int _errors;

    private static bool Enabled => AtlasPlugin.CfgConsoleStates is { Value: true };

    // ------------------------------------------------------------------ Lebenszyklus

    /// <summary>Nach dem Kartenbau (AtlasMuseumBuilder.Build, nach AtlasForeignTasks und AtlasWorld).</summary>
    internal static void OnBuilt(ShipStatus ship)
    {
        Reset();
        _ship = ship;
        LoadSprites();
        _dirty = true;
    }

    /// <summary>Kartenabbau und Rundenende: Marken weg, Verwaltung leer.</summary>
    internal static void Reset()
    {
        foreach (var m in Marks)
            try { if (m.Root != null) Object.Destroy(m.Root); } catch { }
        Marks.Clear();
        ByPtr.Clear();
        Animated.Clear();
        Prints.Clear();
        _ship = null;
        _consoleCount = -1;
        _mgPtr = IntPtr.Zero;
        _lastUsed = null;
        _lastUsedAt = -99f;
        _hidden = false;
        _dirty = false;
        _errors = 0;
        _dDiag = false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
    private static void AmongUsClient_OnGameEnd_Postfix()
    {
        try { Reset(); } catch { }
        RoundLog.Flush();
    }

    // ------------------------------------------------------------------ Takt (aus AtlasTasks, HudManager.Update)

    /// <summary>Jedes Bild, nur bei gebauter Atlas-Karte.</summary>
    internal static void Tick()
    {
        if (ReferenceEquals(_ship, null)) return;
        try
        {
            WatchMinigame();
            if (AtlasFrame.Now >= _nextPoll)
            {
                _nextPoll = AtlasFrame.Now + PollEvery;
                Poll();
            }
            Animate();
        }
        catch (Exception e)
        {
            if (_errors++ < 3) AtlasPlugin.Logger.LogWarning($"{LogPrefix} update failed: {e.Message}");
            _nextPoll = Time.time + 2f;
        }
    }

    /// <summary>Welche Konsole hat das offene Minispiel geoeffnet? Nur wenn sich das Minispiel aendert, liest die
    /// Klasse dessen Console-Feld.</summary>
    private static void WatchMinigame()
    {
        var mg = Minigame.Instance;
        IntPtr p = ReferenceEquals(mg, null) ? IntPtr.Zero : mg.Pointer;
        if (p == _mgPtr) { if (p != IntPtr.Zero) _lastUsedAt = AtlasFrame.Now; return; }
        _mgPtr = p;
        if (p == IntPtr.Zero) return;
        Console c = null;
        try { c = mg.Console; } catch { }
        // ein Minispiel ohne eigene Task-Konsole (Sabotage, Admin ...) loescht die Erinnerung: sonst bekaeme die
        // davor benutzte Konsole dessen Schritte gutgeschrieben
        _lastUsed = !ReferenceEquals(c, null) && ByPtr.ContainsKey(c.Pointer) ? c : null;
        _lastUsedAt = Time.time;
    }

    private static void Poll()
    {
        var lp = PlayerControl.LocalPlayer;
        bool show = Enabled && lp != null && lp.Data != null && !IsImpostor(lp);
        if (!show)
        {
            if (!_hidden) { foreach (var m in Marks) SetState(m, State.None, false); _hidden = true; }
            return;
        }
        if (_hidden) { _hidden = false; _dirty = true; }

        EnsureConsoles();
        bool changed = Fingerprint(lp);
        if (changed || _dirty || Time.time >= _nextFull) Recompute(lp);
    }

    private static bool IsImpostor(PlayerControl lp)
    {
        try { return lp.Data.Role != null && lp.Data.Role.IsImpostor; }
        catch { return false; }
    }

    // ------------------------------------------------------------------ Konsolen

    private static void EnsureConsoles()
    {
        var all = _ship.AllConsoles;
        int n = all != null ? all.Length : 0;
        if (n == _consoleCount) return;
        _consoleCount = n;
        _dirty = true;
        var seen = new HashSet<IntPtr>();
        for (int i = 0; i < n; i++)
        {
            var c = all[i];
            if (c == null) continue;
            seen.Add(c.Pointer);
            if (ByPtr.ContainsKey(c.Pointer)) continue;
            if (((Vector2)c.transform.position).y < -250f) continue;         // ohne Platz geparkt
            if (AtlasConsoleRooms.IsSabotage(c)) continue;
            var types = new HashSet<TaskTypes>();
            if (c.TaskTypes != null) foreach (var t in c.TaskTypes) types.Add(t);
            if (c.ValidTasks != null) foreach (var set in c.ValidTasks) if (set != null) types.Add(set.taskType);
            if (types.Count == 0) continue;
            var m = new Mark { C = c, Ptr = c.Pointer, Types = types, Key = $"{c.Room}/{c.name}/{c.ConsoleId}",
                               Phase = (i * 0.37f) % 1f };
            Marks.Add(m);
            ByPtr[m.Ptr] = m;
        }
        // Konsolen, die es nicht mehr gibt (fremde Mods raeumen nach), fallen heraus
        for (int i = Marks.Count - 1; i >= 0; i--)
        {
            if (seen.Contains(Marks[i].Ptr)) continue;
            try { if (Marks[i].Root != null) Object.Destroy(Marks[i].Root); } catch { }
            ByPtr.Remove(Marks[i].Ptr);
            Marks.RemoveAt(i);
        }
    }

    // ------------------------------------------------------------------ Abdruck und Zuordnung

    /// <summary>true, wenn sich an den eigenen Tasks etwas geaendert hat. Geaenderte Tasks werden der gerade oder
    /// zuletzt benutzten Konsole gutgeschrieben.</summary>
    private static readonly HashSet<IntPtr> Now = new();

    private static bool Fingerprint(PlayerControl lp)
    {
        bool changed = false;
        var now = Now;
        now.Clear();
        if (lp.myTasks != null)
            foreach (var pt in lp.myTasks)
            {
                var t = pt != null ? pt.TryCast<NormalPlayerTask>() : null;
                if (t == null) continue;
                now.Add(t.Pointer);
                var print = (t.taskStep, t.IsComplete, DataSum(t));
                if (Prints.TryGetValue(t.Pointer, out var was))
                {
                    if (was == print) continue;
                    Credit(t);
                }
                Prints[t.Pointer] = print;
                changed = true;
            }
        if (now.Count != Prints.Count)
        {
            foreach (var k in Prints.Keys.Where(k => !now.Contains(k)).ToList()) Prints.Remove(k);
            changed = true;
        }
        return changed;
    }

    private static int DataSum(NormalPlayerTask t)
    {
        var d = t.Data;
        if (d == null) return 0;
        int s = 0;
        for (int i = 0; i < d.Length; i++) s = s * 31 + d[i];
        return s;
    }

    private static void Credit(NormalPlayerTask t)
    {
        Console c = null;
        if (_mgPtr != IntPtr.Zero || Time.time - _lastUsedAt <= LastUseWindow) c = _lastUsed;
        if (ReferenceEquals(c, null) || !ByPtr.TryGetValue(c.Pointer, out var m)) return;
        if (!m.Types.Contains(t.TaskType)) return;                    // fremder Task: nicht an dieser Konsole
        m.Touched.Add(t.Pointer);
        if (_dDiag) AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: step of {t.TaskType} credited to {m.Key} (step {t.taskStep} of {t.MaxStep}, complete {t.IsComplete})");
    }

    // ------------------------------------------------------------------ Zustand

    private static void Recompute(PlayerControl lp)
    {
        _dirty = false;
        _nextFull = Time.time + FullEvery;
        var tasks = new List<NormalPlayerTask>();
        if (lp.myTasks != null)
            foreach (var pt in lp.myTasks)
            {
                var t = pt != null ? pt.TryCast<NormalPlayerTask>() : null;
                if (t != null) tasks.Add(t);
            }
        var incomplete = tasks.Where(t => !t.IsComplete).ToList();
        foreach (var m in Marks) SetState(m, StateOf(m, incomplete), true);
        Animated.Clear();
        foreach (var m in Marks) if (m.S == State.Open || m.PopAt >= 0f) Animated.Add(m);
    }

    private static State StateOf(Mark m, List<NormalPlayerTask> incomplete)
    {
        // jetzt gueltig: offen, oder in Arbeit, wenn genau dieser Task hier schon einen Schritt gemacht hat
        bool open = false;
        foreach (var t in incomplete)
        {
            if (!m.Types.Contains(t.TaskType)) continue;
            bool valid;
            try { valid = t.ValidConsole(m.C); } catch { valid = false; }
            if (!valid) continue;
            if (m.Touched.Contains(t.Pointer)) return State.Busy;
            open = true;
        }
        if (open) return State.Open;
        if (m.Touched.Count == 0) return State.None;
        // hier gearbeitet: braucht ein eigener offener Task die Konsole spaeter noch?
        foreach (var t in incomplete)
            if (m.Types.Contains(t.TaskType) && NeedsLater(m.C, t)) return State.Busy;
        return State.Done;
    }

    /// <summary>Braucht t die Konsole in einem seiner restlichen Schritte? ValidTasks nennt die Schritte je Konsole
    /// (Upload, Divert, Garbage); Fix Wiring steht in Data (ConsoleId je Schritt). Alle uebrigen Aufgaben dieser Art
    /// (Fuel, Align, Sample ...) zaehlen vorsichtig als "wartet", bis der Task fertig ist.</summary>
    private static bool NeedsLater(Console c, NormalPlayerTask t)
    {
        try
        {
            int from = Math.Max(0, t.taskStep), to = t.MaxStep - 1;
            bool listed = false;
            if (c.ValidTasks != null)
                foreach (var set in c.ValidTasks)
                {
                    if (set == null || set.taskType != t.TaskType) continue;
                    listed = true;
                    for (int s = from; s <= to; s++) if (set.taskStep.Contains(s)) return true;
                }
            if (listed) return false;
            if (t.TaskType == TaskTypes.FixWiring)
            {
                var d = t.Data;
                if (d == null) return false;
                for (int s = from; s <= to && s < d.Length; s++) if (d[s] == c.ConsoleId) return true;
                return false;
            }
            return true;
        }
        catch { return false; }
    }

    // ------------------------------------------------------------------ Marken

    private static void SetState(Mark m, State s, bool animate)
    {
        if (m.S == s) return;
        var before = m.S;
        m.S = s;
        if (s == State.None)
        {
            if (m.Root != null) m.Root.SetActive(false);
            m.PopAt = -1f;
            return;
        }
        if (!EnsureRoot(m)) return;
        m.Root.SetActive(true);
        bool plaque = s is State.Busy or State.Done;
        m.Plaque.gameObject.SetActive(plaque);
        if (plaque) m.Plaque.sprite = s == State.Busy ? _busy : _done;
        foreach (var sp in m.Sparks) sp.gameObject.SetActive(s == State.Open);
        m.Plaque.transform.localScale = Fast.One3;
        m.Plaque.color = Fast.White;
        m.PopAt = s == State.Done && animate ? Time.time : -1f;
        if (m.PopAt >= 0f) { m.Plaque.transform.localScale = Fast.One3 * 0.3f; m.Plaque.color = Fast.Rgba(1f, 1f, 1f, 0f); }
        if (_dDiag) AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {m.Key} {before} -> {s}");
    }

    private static bool EnsureRoot(Mark m)
    {
        if (m.Root != null) { Frame(m); Place(m); return true; }
        var img = m.C.Image;
        var root = new GameObject("Atlas_ConsoleState") { layer = 11 };
        root.transform.SetParent(_ship.transform, true);
        m.Root = root;
        m.Plaque = Child(root, "Plaque", _busy, img);
        m.Sparks = new SpriteRenderer[3];
        for (int i = 0; i < 3; i++) m.Sparks[i] = Child(root, $"Spark{i}", _spark, img);
        Frame(m);
        Place(m);
        return true;
    }

    private static SpriteRenderer Child(GameObject root, string name, Sprite sprite, SpriteRenderer img)
    {
        var go = new GameObject(name) { layer = 11 };
        go.transform.SetParent(root.transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        // gleiche Sortierebene wie das Konsolenbild, Tiefe knapp davor (Place): ueber der Konsole, unter jeder UI
        if (img != null) { sr.sortingLayerID = img.sortingLayerID; sr.sortingOrder = img.sortingOrder; }
        return sr;                                                    // beide Sprite-Wege sind schon size breit
    }

    /// <summary>Rahmen des Konsolenbilds (die Grafik kann nach dem Bau nachkommen, AtlasAssetStore).</summary>
    private static void Frame(Mark m)
    {
        Vector2 p = m.C.transform.position;
        m.Min = p + Fast.V2(-0.3f, 0f);
        m.Max = p + Fast.V2(0.3f, 0.6f);
        try
        {
            var img = m.C.Image;
            if (img != null && img.enabled && img.sprite != null)
            {
                var b = img.bounds;
                if (b.size.x * b.size.y >= 0.02f) { m.Min = b.min; m.Max = b.max; }
            }
        }
        catch { }
    }

    private static void Place(Mark m)
    {
        float z = m.C.transform.position.z;
        try { var img = m.C.Image; if (img != null) z = img.transform.position.z; } catch { }
        z -= 0.0006f;
        m.Z = z;
        m.Root.transform.position = Fast.V3(m.Min.x, m.Min.y, z);
        // Plakette oben rechts, leicht nach innen
        float inset = PlaqueSize * 0.3f;
        m.Plaque.transform.position = Fast.V3(m.Max.x - inset, m.Max.y - inset, z);
        for (int i = 0; i < 3; i++)
        {
            var b = SparkBase(m, i);
            m.Sparks[i].transform.position = Fast.V3(b.x, b.y, z);
            m.Sparks[i].color = Fast.Rgba(1f, 1f, 1f, 0f);
        }
    }

    // ------------------------------------------------------------------ Animation

    private static void Animate()
    {
        if (Animated.Count == 0 || _hidden) return;
        if (AtlasFrame.Meeting) return;
        var map = MapBehaviour.Instance;
        if (Fast.Alive(map) && map.IsOpen) return;
        if (!Fast.Alive(_cam))
        {
            var cam = Camera.main;
            if (cam == null) return;
            _cam = cam.transform;
        }
        Vector2 cp = Fast.To2(_cam.position);
        float now = AtlasFrame.Now;
        for (int i = Animated.Count - 1; i >= 0; i--)
        {
            var m = Animated[i];
            bool near = Mathf.Abs((m.Min.x + m.Max.x) * 0.5f - cp.x) < NearX && Mathf.Abs((m.Min.y + m.Max.y) * 0.5f - cp.y) < NearY;
            if (m.PopAt >= 0f)
            {
                float k = Mathf.Clamp01((now - m.PopAt) / PopTime);
                if (!near) k = 1f;
                float s = Mathf.Lerp(0.3f, 1f, k) + 0.28f * Mathf.Sin(Mathf.PI * k);
                m.Plaque.transform.localScale = Fast.V3(s, s, s);
                m.Plaque.color = Fast.Rgba(1f, 1f, 1f, Mathf.Clamp01(k * 2.5f));
                if (k >= 1f) { m.PopAt = -1f; if (m.S != State.Open) Animated.RemoveAt(i); }
                continue;
            }
            if (m.S != State.Open || !near) continue;
            for (int j = 0; j < 3; j++)
            {
                var sp = m.Sparks[j];
                // je Stern ein Zyklus von 1,8 s, versetzt; in der ersten Haelfte blinkt er auf und steigt
                float t = ((now / 1.8f) + m.Phase + j * 0.36f) % 1f;
                float a = t < 0.5f ? Mathf.Sin(Mathf.PI * t / 0.5f) : 0f;
                // zweite Haelfte des Zyklus: der Stern ist unsichtbar, einmal schreiben genuegt
                if (a <= 0f && m.SparkOff[j]) continue;
                m.SparkOff[j] = a <= 0f;
                float rise = t * 0.22f;
                var tr = m.SparkT[j] ??= sp.transform;
                Vector2 basePos = SparkBase(m, j);
                float size = 0.55f + 0.45f * a;
                tr.position = Fast.V3(basePos.x, basePos.y + rise, m.Z);
                tr.localScale = Fast.V3(size, size, size);      // Sprite ist schon SparkSize breit
                sp.color = Fast.Rgba(1f, 0.96f, 0.78f, 0.85f * a);
            }
        }
    }

    private static Vector2 SparkBase(Mark m, int j)
    {
        float w = m.Max.x - m.Min.x, h = m.Max.y - m.Min.y;
        return j switch
        {
            0 => Fast.V2(m.Min.x - 0.05f, m.Min.y + h * 0.62f),
            1 => Fast.V2(m.Max.x + 0.04f, m.Min.y + h * 0.42f),
            _ => Fast.V2(m.Min.x + w * 0.35f, m.Max.y + 0.04f),
        };
    }

    // ------------------------------------------------------------------ Grafik

    private const string SparkFile = "task_state_spark.png", BusyFile = "task_state_busy.png", DoneFile = "task_state_done.png";
    private static Sprite _spark, _busy, _done;
    private static Sprite _fbSpark, _fbBusy, _fbDone;

    /// <summary>Je Runde: die Datei aus dem Asset-Repo, sobald sie da ist, sonst der gezeichnete Ersatz.</summary>
    private static void LoadSprites()
    {
        _spark = FromFile(SparkFile, SparkSize) ?? (_fbSpark != null ? _fbSpark : _fbSpark = Fallback(DrawSpark, SparkSize));
        _busy = FromFile(BusyFile, PlaqueSize) ?? (_fbBusy != null ? _fbBusy : _fbBusy = Fallback(DrawBusy, PlaqueSize));
        _done = FromFile(DoneFile, PlaqueSize) ?? (_fbDone != null ? _fbDone : _fbDone = Fallback(DrawDone, PlaqueSize));
    }

    private static Sprite FromFile(string file, float width)
    {
        try
        {
            // Exists zuerst: eine (noch) fehlende Datei ist hier kein Fehler, der Ersatz springt ein
            if (!AtlasAssetStore.Exists(null, $"UnknownsAtlas.Resources.{file}")) return null;
            return AtlasAssets.OwnSprite(file, width, true, TextureWrapMode.Clamp);
        }
        catch { return null; }
    }

    private const int N = 64;

    private static Sprite Fallback(Func<float, float, Color> draw, float width)
    {
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                // Pixelmitte in [-1, 1]
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                px[y * N + x] = draw(u, v);
            }
        Fast.Pixels(tex, px);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        var sprite = Sprite.Create(tex, new Rect(0, 0, N, N), Fast.V2(0.5f, 0.5f), N / width);
        sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        return sprite;
    }

    /// <summary>Deckung aus einem Abstand (negativ = innen, in Einheiten von [-1, 1]), weich ueber einen Pixel.</summary>
    private static float Cov(float sd) => Mathf.Clamp01(0.5f - sd * N * 0.5f);

    private static Color Over(Color under, Color c, float a)
    {
        float oa = a + under.a * (1f - a);
        if (oa <= 0f) return Fast.Rgba(0f, 0f, 0f, 0f);
        Color rgb = (c * a + under * under.a * (1f - a)) / oa;
        return Fast.Rgba(rgb.r, rgb.g, rgb.b, oa);
    }

    private static Color DrawSpark(float u, float v)
    {
        // vierzackiger Stern mit weichem Schein
        float d = Mathf.Pow(Mathf.Abs(u) / 0.9f, 0.55f) + Mathf.Pow(Mathf.Abs(v) / 0.9f, 0.55f);
        float core = Mathf.Clamp01((1f - d) * 4f);
        float glow = Mathf.Exp(-(u * u + v * v) * 9f) * 0.55f;
        float a = Mathf.Clamp01(core + glow);
        var rgb = Color.Lerp(new Color(1f, 0.82f, 0.38f), Color.white, core);
        return new Color(rgb.r, rgb.g, rgb.b, a);
    }

    private static Color DrawBusy(float u, float v)
    {
        float r = Mathf.Sqrt(u * u + v * v);
        var c = Fast.Rgba(0f, 0f, 0f, 0f);
        c = Over(c, Fast.Rgba(0.16f, 0.12f, 0.04f), Cov(r - 0.86f));                 // Umriss
        c = Over(c, Fast.Rgba(1f, 0.80f, 0.16f), Cov(r - 0.70f));                     // gelbe Flaeche
        c = Over(c, Fast.Rgba(1f, 0.92f, 0.55f), Cov(Mathf.Sqrt((u + 0.18f) * (u + 0.18f) + (v - 0.28f) * (v - 0.28f)) - 0.22f) * 0.6f);
        for (int i = -1; i <= 1; i++)                                                   // drei Punkte: "laeuft"
        {
            float dx = u - i * 0.32f;
            c = Over(c, Fast.Rgba(0.36f, 0.24f, 0.04f), Cov(Mathf.Sqrt(dx * dx + v * v) - 0.11f));
        }
        return c;
    }

    private static Color DrawDone(float u, float v)
    {
        float r = Mathf.Sqrt(u * u + v * v);
        var c = Fast.Rgba(0f, 0f, 0f, 0f);
        c = Over(c, Fast.Rgba(0.05f, 0.18f, 0.07f), Cov(r - 0.86f));
        c = Over(c, Fast.Rgba(0.24f, 0.76f, 0.30f), Cov(r - 0.70f));
        c = Over(c, Fast.Rgba(0.55f, 0.92f, 0.55f), Cov(Mathf.Sqrt((u + 0.18f) * (u + 0.18f) + (v - 0.28f) * (v - 0.28f)) - 0.22f) * 0.45f);
        // Haken aus zwei Strichen
        float d = Mathf.Min(Seg(u, v, -0.40f, 0.02f, -0.12f, -0.30f), Seg(u, v, -0.12f, -0.30f, 0.42f, 0.32f));
        c = Over(c, Fast.White, Cov(d - 0.11f));
        return c;
    }

    private static float Seg(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay, wx = px - ax, wy = py - ay;
        float t = Mathf.Clamp01((wx * vx + wy * vy) / (vx * vx + vy * vy));
        float dx = wx - vx * t, dy = wy - vy * t;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    // ------------------------------------------------------------------ Autotest (Diagnostics.TaskTest "states")
    //
    // (a) Zustand aller Konsolen ins Log, wie viele offen sind; (b) eine offene Konsole mit einem einstufigen Task
    // waehlen, davor stellen, Foto "open", die Konsole wie ein Spieler benutzen (Console.Use, das Minispiel spielt sich
    // selbst; Vanilla-Minispiele schliesst der Test und schaltet den Schritt weiter wie AtlasConsoleRooms) und pruefen,
    // dass sie auf erledigt wechselt; (c) Foto "done" an derselben Stelle.

    private static bool _dDiag;
    private static int _dPhase;
    private static float _dAt, _dDeadline;
    private static Mark _dMark;
    private static NormalPlayerTask _dTask;
    private static int _dStepBefore;
    private static bool _dVanilla;

    internal static void DiagBegin()
    {
        _dDiag = true;
        _dPhase = 1;
        _dAt = Time.time + 1.5f;
        _dMark = null; _dTask = null;
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: start (enabled {Enabled})");
    }

    /// <summary>true, wenn fertig.</summary>
    internal static bool DiagTick()
    {
        if (Time.time < _dAt) return false;
        try
        {
            var lp = PlayerControl.LocalPlayer;
            switch (_dPhase)
            {
                case 1:
                {
                    if (ReferenceEquals(_ship, null)) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL no Atlas map built"); return End(); }
                    if (IsImpostor(lp)) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL local player is an impostor, no states shown"); return End(); }
                    EnsureConsoles();
                    Fingerprint(lp);
                    Recompute(lp);
                    int open = Marks.Count(m => m.S == State.Open), busy = Marks.Count(m => m.S == State.Busy), done = Marks.Count(m => m.S == State.Done);
                    int tasks = 0, left = 0;
                    foreach (var pt in lp.myTasks) { var t = pt != null ? pt.TryCast<NormalPlayerTask>() : null; if (t == null) continue; tasks++; if (!t.IsComplete) left++; }
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {Marks.Count} task console(s), {open} open, {busy} busy, {done} done; {tasks} own task(s), {left} incomplete");
                    foreach (var m in Marks.Where(m => m.S == State.Open)) AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: open {m.Key}");
                    if (open == 0) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL no open console"); return End(); }

                    // Ziel: offene Konsole, an der genau ein einstufiger Task gilt (sie sollte danach erledigt sein)
                    foreach (var m in Marks.Where(m => m.S == State.Open))
                    {
                        var valid = new List<NormalPlayerTask>();
                        foreach (var pt in lp.myTasks)
                        {
                            var t = pt != null ? pt.TryCast<NormalPlayerTask>() : null;
                            if (t == null || t.IsComplete || !m.Types.Contains(t.TaskType)) continue;
                            bool ok; try { ok = t.ValidConsole(m.C); } catch { ok = false; }
                            if (ok) valid.Add(t);
                        }
                        if (valid.Count == 1 && valid[0].MaxStep == 1) { _dMark = m; _dTask = valid[0]; break; }
                        if (_dMark == null && valid.Count > 0) { _dMark = m; _dTask = valid[0]; }
                    }
                    if (_dMark == null) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL no open console takes a task of the local player"); return End(); }
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: target {_dMark.Key} for {_dTask.TaskType} (step {_dTask.taskStep} of {_dTask.MaxStep})");
                    Stand(_dMark.C);
                    try { lp.Visible = false; } catch { }                        // fuers Foto: die Figur steht sonst vor der Konsole
                    _dPhase = 2; _dAt = Time.time + 1.6f;
                    return false;
                }
                case 2:
                    AtlasTasks.Shot("states", "open");
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {_dMark.Key} is {_dMark.S} before use");
                    _dPhase = 3; _dAt = Time.time + 0.4f;
                    return false;
                case 3:
                {
                    try { lp.Visible = true; } catch { }
                    float d = _dMark.C.CanUse(lp.Data, out bool can, out bool could);
                    _dStepBefore = _dTask.taskStep;
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: using {_dMark.Key}: CanUse {can}, could {could}, dist {d:F2}");
                    AtlasMinigame.DiagAuto = true;
                    AtlasMinigame.DiagNoComplete = false;      // Rest eines frueheren Minispiel-Tests
                    _dMark.C.Use();
                    _dVanilla = Minigame.Instance != null && Minigame.Instance.TryCast<AtlasMinigame>() == null;
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: minigame {(Minigame.Instance != null ? Minigame.Instance.name : "none")}{(_dVanilla ? " (vanilla)" : "")}");
                    _dPhase = 4; _dAt = Time.time + (_dVanilla ? 1.5f : 0.5f); _dDeadline = Time.time + 60f;
                    return false;
                }
                case 4:
                {
                    if (!_dVanilla && Minigame.Instance != null && Time.time < _dDeadline) return false;
                    bool opened = Minigame.Instance != null;
                    if (opened) { try { Minigame.Instance.ForceClose(); } catch { } }
                    AtlasMinigame.DiagAuto = false;
                    var t = _dTask;
                    // Vanilla-Minispiele spielen sich nicht selbst: Schritt weiterschalten wie AtlasMinigame.CompleteStep
                    if (_dVanilla && opened && t.taskStep == _dStepBefore && !t.IsComplete)
                    {
                        t.NextStep();
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: vanilla minigame, step advanced by the test");
                    }
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: {t.TaskType} step {_dStepBefore} -> {t.taskStep} of {t.MaxStep}, complete {t.IsComplete}");
                    _dPhase = 5; _dAt = Time.time + 1.0f;
                    return false;
                }
                case 5:
                {
                    Fingerprint(lp);
                    Recompute(lp);
                    var s = _dMark.S;
                    if (s == State.Done)
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: OK {_dMark.Key} open -> done");
                    else if (s == State.Busy && !_dTask.IsComplete)
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: OK {_dMark.Key} open -> busy ({_dTask.TaskType} needs it again, no single step task was open)");
                    else
                        AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL {_dMark.Key} is {s} after the step (task complete {_dTask.IsComplete}, credited {_dMark.Touched.Count})");
                    try { lp.Visible = false; } catch { }
                    Stand(_dMark.C);
                    _dPhase = 6; _dAt = Time.time + 1.0f;                       // Aufploppen ist nach 0,35 s durch
                    return false;
                }
                case 6:
                    AtlasTasks.Shot("states", "done");
                    try { lp.Visible = true; } catch { }
                    int o = Marks.Count(m => m.S == State.Open), b = Marks.Count(m => m.S == State.Busy), dn = Marks.Count(m => m.S == State.Done);
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: done, now {o} open, {b} busy, {dn} done");
                    return End();
            }
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"{LogPrefix} diag: FAIL {e}");
            AtlasMinigame.DiagAuto = false;
            return End();
        }
        return false;
    }

    private static bool End()
    {
        _dDiag = false;
        _dPhase = 0;
        return true;
    }

    /// <summary>Neben die Konsole stellen, an eine freie Stelle mit Sicht auf sie (wie AtlasConsoleRooms).</summary>
    private static void Stand(Console c)
    {
        Vector2 at = c.transform.position;
        Vector2 stand = at + new Vector2(0f, -0.55f);
        foreach (var o in new[] { new Vector2(0f, -0.55f), new Vector2(0.55f, 0f), new Vector2(-0.55f, 0f), new Vector2(0f, 0.55f),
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
    }
}
