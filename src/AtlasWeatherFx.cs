// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasWeatherFx - Stimmung der Atlas-Karten: Wetterbild, Blitze, Waldbrand, Umgebungsklang.
//
// Rein lokal (der Zustand kommt aus AtlasWorld). Bildschirm-Effekte haengen an Camera.main
// (lokal z -30: ueber der Welt, unter Minigames bei -50). Alle Klaenge werden prozedural erzeugt
// (AudioClip.Create), damit die DLL klein bleibt: Wind, Grillen, Kauz, Regen, Donner, Feuerknistern
// im Wald; Raumton, Lueftung und Uhrticken im Museum.

using System;
using System.Collections.Generic;
using BepInEx.Unity.IL2CPP.Utils;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal static class AtlasWeatherFx
{
    private const int Rate = 22050;
    private static Transform _screen;
    private static SpriteRenderer _tint, _flash;
    private static readonly List<SpriteRenderer> Drops = new();
    private static readonly List<SpriteRenderer> Flames = new();
    private static AtlasWorld.Weather _weather;
    private static Color _tintNow = Color.clear;
    private static float _flashT;
    private static LineRenderer _bolt;
    private static float _boltT;
    private static readonly Dictionary<string, AudioClip> Clips = new();
    // Lautstaerke zusaetzlich verwaltet gespiegelt: volume lesen und schreiben kostete drei Schleifen je Frame
    private struct Loop { public AudioSource Src; public float Vol; }
    private static Loop _ambience, _rain, _fire;
    private static Camera _cam;
    private static int _camIn;                    // Frames bis zum naechsten Nachsehen (Kamera, Seitenverhaeltnis, Massstab)
    private static float _aspect = 1.78f, _scale = 1f;
    private static Color _tintShown;
    private static bool _flashShown;
    private static float _nextOneShot;
    private static bool _dropsPlaced;
    private static readonly List<(float At, float Vol)> ThunderQueue = new();
    // Managed mirror of the drops. Every Unity getter that returns a struct (color, localPosition,
    // localScale, activeSelf ...) allocates a box on the il2cpp heap through Il2CppInterop; reading the
    // colour of all 70 drops every frame, even on maps where it never rains, was the largest single
    // source of il2cpp garbage in an Atlas round (12.8 MB per round, multi-client test 2026-11-12).
    private const int DropCount = 70;
    private static readonly float[] DropA = new float[DropCount];
    private static readonly Vector3[] DropP = new Vector3[DropCount];
    private static int _dropsLit;
    private static float _dropRot = float.NaN;
    private static bool _screenShown = true;
    private static Vector3 _fullScale;

    public static void Reset()
    {
        // Der Wetter-Screen haengt an Camera.main, die den Kartenwechsel ueberlebt: ohne Destroy
        // bliebe pro Runde eine Kopie mit der letzten Tint-Alpha stehen. Das Blitz-Material ebenso.
        if (_screen != null) Object.Destroy(_screen.gameObject);
        if (_bolt != null && _bolt.sharedMaterial != null) Object.Destroy(_bolt.sharedMaterial);
        _screen = null; _tint = _flash = null; _bolt = null; _dropsPlaced = false;
        Array.Clear(DropA, 0, DropA.Length); _dropsLit = 0; _dropRot = float.NaN; _screenShown = true; _fullScale = default;
        Drops.Clear(); Flames.Clear(); ThunderQueue.Clear();
        _cam = null; _camIn = 0; _tintShown = default; _flashShown = false;
        _weather = AtlasWorld.Weather.Clear; _tintNow = Color.clear; _flashT = 0f; _boltT = 0f;
        StopLoop(ref _ambience); StopLoop(ref _rain); StopLoop(ref _fire);
    }

    public static void SetWeather(AtlasWorld.Weather w) => _weather = w;

    // ------------------------------------------------------------------ Bildschirm

    private static bool EnsureScreen()
    {
        if (Fast.Alive(_screen)) return true;
        _camIn = 0; _tintShown = default; _flashShown = false; _fullScale = default;
        var cam = Camera.main;
        if (cam == null) return false;
        var go = new GameObject("Atlas_WeatherScreen") { layer = 5 };
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = Fast.V3(0f, 0f, -30f);
        _screen = go.transform;
        _tint = Quad("tint", 0);
        _flash = Quad("flash", 2);
        for (int i = 0; i < DropCount; i++)
        {
            var d = new GameObject("drop") { layer = 5 };
            d.transform.SetParent(_screen, false);
            var sr = d.AddComponent<SpriteRenderer>();
            sr.sprite = AtlasAssets.TaskSprite("task_raindrop.png", 100f, Fast.V2(0.5f, 0.5f));
            sr.color = Fast.Rgba(0.75f, 0.85f, 1f, 0f);
            DropP[i] = Fast.V3(Random.Range(-7f, 7f), Random.Range(-4f, 4f), -0.01f);
            DropA[i] = 0f;
            d.transform.localPosition = DropP[i];
            d.transform.localScale = Fast.One3 * Random.Range(0.5f, 0.9f);
            d.transform.localEulerAngles = Fast.V3(0f, 0f, 12f);
            Drops.Add(sr);
        }
        return true;
    }

    private static SpriteRenderer Quad(string name, int order)
    {
        var go = new GameObject(name) { layer = 5 };
        go.transform.SetParent(_screen, false);
        go.transform.localPosition = Fast.V3(0f, 0f, -order * 0.01f);
        go.transform.localScale = Fast.V3(30f / 0.16f, 20f / 0.16f, 1f);    // task_white = 16 px bei 100 ppu
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AtlasAssets.TaskSprite("task_white.png", 100f, Fast.V2(0.5f, 0.5f));
        sr.color = Fast.Clear;
        return sr;
    }

    public static void Strike(Vector2 p)
    {
        _flashT = 1f;
        var cam = Camera.main;
        var lp = PlayerControl.LocalPlayer;
        float dist = lp != null ? Fast.Dist(lp.GetTruePosition(), p) : 10f;
        // Donner kommt mit der Entfernung spaeter und leiser (Schall: hier 1 m = 1 "Schritt" Verzoegerung)
        ThunderQueue.Add((Time.time + Mathf.Clamp(dist * 0.06f, 0.1f, 2.5f), Mathf.Lerp(0.9f, 0.35f, Mathf.Clamp01(dist / 30f))));
        if (cam == null || AtlasMuseumBuilder.D.Key != "wald") return;
        if (_bolt == null)
        {
            var go = new GameObject("Atlas_Bolt") { layer = 11 };
            go.transform.SetParent(ShipStatus.Instance.transform, false);
            _bolt = go.AddComponent<LineRenderer>();
            _bolt.useWorldSpace = true;
            _bolt.positionCount = 9;
            _bolt.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            _bolt.startWidth = 0.12f; _bolt.endWidth = 0.05f;
        }
        var top = p + Fast.V2(Random.Range(-1.5f, 1.5f), 9f);
        for (int i = 0; i < 9; i++)
        {
            float k = i / 8f;
            var q = Vector2.Lerp(top, p, k) + (i > 0 && i < 8 ? Fast.V2(Random.Range(-0.6f, 0.6f), 0f) : Fast.Zero2);
            _bolt.SetPosition(i, Fast.V3(q.x, q.y, -3f));
        }
        _boltT = 0.35f;
        _bolt.gameObject.SetActive(true);
        // Einschlagsstelle: kurzer Funkenregen
        for (int i = 0; i < 5; i++) SpawnSpark(p);
    }

    private static void SpawnSpark(Vector2 p)
    {
        var go = new GameObject("spark") { layer = 11 };
        go.transform.SetParent(ShipStatus.Instance.transform, false);
        go.transform.position = new Vector3(p.x + Random.Range(-0.4f, 0.4f), p.y + Random.Range(-0.2f, 0.4f), -2f);
        go.transform.localScale = Vector3.one * Random.Range(0.25f, 0.45f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AtlasAssets.TaskSprite("task_flame.png", 100f, new Vector2(0.5f, 0.1f));
        Object.Destroy(go, Random.Range(0.4f, 0.9f));
    }

    // ------------------------------------------------------------------ Takt

    public static void Tick(float dt, bool wald)
    {
        if (!EnsureScreen()) return;
        // Rauswurf-Szenen (Atlas wie UC-Void) bringen ihr eigenes Wetter mit; der Schleier lag sonst darueber
        bool cutscene = AtlasFrame.Meeting && Fast.Alive(ExileController.Instance);
        if (_screenShown == cutscene) { _screenShown = !cutscene; _screen.gameObject.SetActive(!cutscene); }
        if (--_camIn < 0 || !Fast.Alive(_cam))
        {
            _camIn = 20;
            _cam = Camera.main;
            _aspect = Fast.Alive(_cam) ? _cam.aspect : 1.78f;
            _scale = Mathf.Max(0.01f, _screen.lossyScale.y);
        }
        var cam = Fast.Alive(_cam) ? _cam : null;
        // Kamera-Kind: lokale Einheiten koennen skaliert sein, also die Sichtflaeche in den lokalen Raum umrechnen
        float sc = _scale;
        float halfH = (cam is not null ? cam.orthographicSize : 3f) / sc, halfW = halfH * _aspect;
        // Tint and flash cover the real view, like the drops do. A fixed 30 x 20 left bare strips at
        // the sides on an ultrawide screen with the lookout's zoom (32:9 at zoom 6 is 42 wide).
        var full = Fast.V3(Mathf.Max(30f, halfW * 2.3f) / 0.16f, Mathf.Max(20f, halfH * 2.3f) / 0.16f, 1f);
        if (full.x != _fullScale.x || full.y != _fullScale.y)
        {
            _fullScale = full;
            if (_tint != null) _tint.transform.localScale = full;
            if (_flash != null) _flash.transform.localScale = full;
        }
        if (!_dropsPlaced)
        {
            _dropsPlaced = true;
            AtlasPlugin.Logger.LogInfo($"[Atlas/Fx] weather screen: ortho {(cam is not null ? cam.orthographicSize : -1f):F2}, scale {sc:F3}");
            for (int i = 0; i < Drops.Count && i < DropCount; i++)
            {
                DropP[i] = Fast.V3(Random.Range(-halfW, halfW), Random.Range(-halfH, halfH), -0.01f);
                if (Drops[i] != null) Drops[i].transform.localPosition = DropP[i];
            }
        }

        // Grundfarbe: Wald nachts leicht blau, Wetter legt nach
        // Daemmerung (AtlasDusk): der Grundschleier wird ueber die Runde tiefer
        float dusk = AtlasDusk.Level;
        Color want = wald ? Fast.Rgba(0.02f, 0.04f - 0.015f * dusk, 0.12f + 0.04f * dusk, 0.12f + 0.26f * dusk) : Fast.Clear;
        if (wald && _weather != AtlasWorld.Weather.Clear)
        {
            // Das Wetter liegt UEBER der Daemmerung, statt sie zu ersetzen: nachts wurde es sonst bei Regen
            // oder Nebel heller als bei klarem Himmel (Review 09.10.). Farbe zur Nacht hin abdunkeln, Deckkraft
            // nie unter die der Daemmerung.
            var w = _weather switch
            {
                AtlasWorld.Weather.Rain => Fast.Rgba(0.03f, 0.06f, 0.14f, 0.28f),
                AtlasWorld.Weather.Fog => Fast.Rgba(0.72f, 0.76f, 0.82f, 0.30f),
                _ => Fast.Rgba(0.0f, 0.02f, 0.08f, 0.40f),
            };
            float nk = Mathf.Clamp01(dusk * 0.6f);
            want = Fast.Rgba(w.r + (want.r - w.r) * nk, w.g + (want.g - w.g) * nk, w.b + (want.b - w.b) * nk, Mathf.Max(w.a, want.a + 0.08f));
        }
        float tk = Mathf.Clamp01(dt * 0.6f);
        _tintNow = Fast.Rgba(_tintNow.r + (want.r - _tintNow.r) * tk, _tintNow.g + (want.g - _tintNow.g) * tk,
            _tintNow.b + (want.b - _tintNow.b) * tk, _tintNow.a + (want.a - _tintNow.a) * tk);
        // erst schreiben, wenn sich ein Kanal um mehr als ein Viertel einer 8-Bit-Stufe bewegt hat
        if (Apart(_tintNow, _tintShown)) { _tintShown = _tintNow; _tint.color = _tintNow; }

        // Blitz: zweimaliges Flackern
        if (_flashT > 0f)
        {
            _flashT = Mathf.Max(0f, _flashT - dt * 2.2f);
            float f = CalmEffects.On ? _flashT * 0.25f : _flashT > 0.75f ? 0.85f : _flashT > 0.6f ? 0.1f : _flashT * 0.9f;
            _flash.color = Fast.Rgba(0.9f, 0.95f, 1f, f);
            _flashShown = true;
        }
        else if (_flashShown) { _flashShown = false; _flash.color = Fast.Clear; }
        if (_boltT > 0f && Fast.Alive(_bolt))
        {
            _boltT -= dt;
            float a = Mathf.Clamp01(_boltT / 0.35f);
            _bolt.startColor = _bolt.endColor = Fast.Rgba(0.85f, 0.9f, 1f, a);
            if (_boltT <= 0f) _bolt.gameObject.SetActive(false);
        }

        // Regen (Regen und Sturm; Sturm schraeger und dichter)
        bool raining = wald && (_weather == AtlasWorld.Weather.Rain || _weather == AtlasWorld.Weather.Storm);
        float slant = _weather == AtlasWorld.Weather.Storm ? 4f : 1.8f;
        int visible = raining ? (_weather == AtlasWorld.Weather.Storm ? Drops.Count : Drops.Count * 2 / 3) : 0;
        // Nothing to move while no drop is lit and none should be (every map but the wood when it does not rain).
        if (visible > 0 || _dropsLit > 0)
        {
            float rot = Mathf.Atan2(slant, 14f) * Mathf.Rad2Deg;
            bool turn = rot != _dropRot;
            _dropRot = rot;
            int lit = 0;
            for (int i = 0; i < Drops.Count && i < DropCount; i++)
            {
                var d = Drops[i];
                if (!Fast.Alive(d)) continue;
                float target = i < visible ? 0.55f : 0f;
                bool was = DropA[i] > 0.001f;
                float a = Mathf.MoveTowards(DropA[i], target, dt * 0.8f);
                if (a != DropA[i]) { DropA[i] = a; d.color = Fast.Rgba(0.75f, 0.85f, 1f, a); }
                if (a <= 0.001f) continue;
                lit++;
                var p = DropP[i];
                p.x -= slant * dt; p.y -= 14f * dt;
                if (p.y < -halfH - 0.5f) { p.y += halfH * 2f + 1f + Random.Range(0f, 0.8f); p.x = Random.Range(-halfW - 1f, halfW + 3f); }
                if (p.x < -halfW - 1f) p.x += halfW * 2f + 2f;
                DropP[i] = p;
                var t = d.transform;
                t.localPosition = p;
                if (turn || !was) t.localEulerAngles = Fast.V3(0f, 0f, rot);
            }
            _dropsLit = lit;
            if (lit == 0) _dropRot = float.NaN;       // next shower sets the angle again
        }

        if (wald || Flames.Count > 0) FireTick(dt, wald);
        AudioTick(dt, wald, raining);
    }

    private static bool Apart(Color a, Color b)
    {
        const float tol = 0.001f;
        return Mathf.Abs(a.r - b.r) > tol || Mathf.Abs(a.g - b.g) > tol || Mathf.Abs(a.b - b.b) > tol || Mathf.Abs(a.a - b.a) > tol;
    }

    // ------------------------------------------------------------------ Waldbrand

    private static void FireTick(float dt, bool wald)
    {
        var reactor = SabKit.Sys<ReactorSystemType>(SystemTypes.Reactor);
        bool burning = wald && reactor != null && reactor.IsActive;
        if (burning && Flames.Count == 0)
        {
            foreach (var r in AtlasMuseumBuilder.D.Rooms)
            {
                if (r.Room != SystemTypes.Reactor) continue;
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var q in r.Area) { x0 = Mathf.Min(x0, q.x); y0 = Mathf.Min(y0, q.y); x1 = Mathf.Max(x1, q.x); y1 = Mathf.Max(y1, q.y); }
                for (int i = 0; i < 16; i++)
                {
                    var p = Fast.V2(Random.Range(x0 + 0.5f, x1 - 0.5f), Random.Range(y0 + 0.5f, y1 - 0.5f));
                    var go = new GameObject("Atlas_Fire") { layer = 11 };
                    go.transform.SetParent(ShipStatus.Instance.transform, false);
                    go.transform.position = Fast.V3(p.x, p.y, (p.y + 0.36f) / 1000f - 0.003f);
                    go.transform.localScale = Fast.One3 * Random.Range(0.4f, 0.8f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = AtlasAssets.TaskSprite("task_flame.png", 100f, Fast.V2(0.5f, 0.1f));
                    Flames.Add(sr);
                }
            }
        }
        else if (!burning && Flames.Count > 0)
        {
            foreach (var f in Flames) if (f != null) Object.Destroy(f.gameObject);
            Flames.Clear();
        }
        float now = AtlasFrame.Now;
        for (int i = 0; i < Flames.Count; i++)
        {
            var f = Flames[i];
            if (!Fast.Alive(f)) continue;
            float k = Fast.Noise(now * 4f, i * 1.7f);
            // Regen daempft das Feuer sichtbar (und laesst dem Team mehr Zeit, siehe AtlasWorld)
            bool wet = _weather == AtlasWorld.Weather.Rain || _weather == AtlasWorld.Weather.Storm;
            f.color = Fast.Rgba(1f, 0.75f + k * 0.25f, 0.5f, wet ? 0.55f + k * 0.2f : 0.85f + k * 0.15f);
            float damp = wet ? 0.8f : 1f;
            var ft = f.transform;
            ft.localScale = Fast.V3((1.1f + k * 0.4f) * damp, (1.0f + k * 0.8f) * damp, damp);
            if (Random.value < dt * 0.6f) Smoke(ft.position);
        }
    }

    private static void Smoke(Vector3 at)
    {
        var go = new GameObject("smoke") { layer = 11 };
        go.transform.SetParent(ShipStatus.Instance.transform, false);
        go.transform.position = at + Fast.V3(0f, 0.5f, -0.5f);
        go.transform.localScale = Fast.One3 * 0.6f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AtlasAssets.TaskSprite("task_steam.png", 100f, Fast.V2(0.5f, 0.5f));
        sr.color = Fast.Rgba(0.25f, 0.22f, 0.2f, 0.45f);
        ShipStatus.Instance.StartCoroutine(AtlasWorldFxRise(sr));
    }

    private static System.Collections.IEnumerator AtlasWorldFxRise(SpriteRenderer sr)
    {
        float t = 0f;
        var p0 = sr.transform.position;
        while (t < 2.5f && sr != null)
        {
            t += Time.deltaTime;
            float k = t / 2.5f;
            sr.transform.position = p0 + Fast.V3(Mathf.Sin(t * 2f) * 0.15f, k * 1.8f, 0f);
            sr.transform.localScale = Fast.One3 * (0.6f + k * 0.9f);
            sr.color = Fast.Rgba(0.25f, 0.22f, 0.2f, 0.45f * (1f - k));
            yield return null;
        }
        if (sr != null) Object.Destroy(sr.gameObject);
    }

    // ------------------------------------------------------------------ Klang

    private static string _warmed;                                               // Karte, deren Einzelgeraeusche vorbereitet sind

    private static void AudioTick(float dt, bool wald, bool raining)
    {
        bool inGame = !AtlasFrame.Meeting;
        // Karten anderer Plugins: kein Museums-Raumton als Rueckfall, laufende Schleifen ausblenden
        if (!AtlasMuseumBuilder.D.BuiltInEffects) inGame = false;
        bool museum = AtlasMuseumBuilder.D.Key == "museum";
        bool park = AtlasMuseumBuilder.D.Key == "park";
        // Park seit 09.10. mit eigenem Raumton (Review: auf der Karte war es nach dem Abschalten der Skeld-Klaenge still)
        string bed = wald ? "wald_bed" : park ? "park_bed" : "museum_bed";
        EnsureLoop(ref _ambience, bed, inGame ? (wald ? 0.35f : park ? 0.3f : 0.28f) : 0f, dt);
        EnsureLoop(ref _rain, "rain", inGame && raining ? (_weather == AtlasWorld.Weather.Storm ? 0.55f : 0.4f) : 0f, dt);
        bool fire = Flames.Count > 0;
        float fireVol = 0f;
        if (fire && AtlasFrame.Me != null && Fast.Alive(Flames[0]))
            fireVol = Mathf.Lerp(0.45f, 0.05f, Mathf.Clamp01(Fast.Dist(AtlasFrame.MePos, Fast.To2(Flames[0].transform.position)) / 18f));
        EnsureLoop(ref _fire, "fire", inGame ? fireVol : 0f, dt);

        if (inGame && _warmed != bed)
        {
            _warmed = bed;
            foreach (var n in wald ? new[] { "owl", "twig", "thunder" } : museum ? new[] { "creak", "clock", "roar" } : park ? new[] { "creak", "chime", "boom" } : Array.Empty<string>())
                AtlasSfx.Warm(n);
        }

        float now = AtlasFrame.Now;
        for (int i = ThunderQueue.Count - 1; i >= 0; i--)
            if (now >= ThunderQueue[i].At) { Play("thunder", ThunderQueue[i].Vol); ThunderQueue.RemoveAt(i); }

        // gelegentliche Einzelgeraeusche
        if (inGame && now >= _nextOneShot)
        {
            _nextOneShot = now + Random.Range(14f, 30f);
            if (wald && _weather != AtlasWorld.Weather.Storm) Play(Random.value < 0.6f ? "owl" : "twig", 0.3f);
            if (museum) Play(Random.value < 0.5f ? "creak" : "clock", 0.22f);
            if (park) Play(Random.value < 0.5f ? "creak" : "chime", 0.12f);           // Schild im Wind, ferne Glocke
        }
    }

    private static void EnsureLoop(ref Loop l, string clip, float vol, float dt)
    {
        try
        {
            if (!Fast.Alive(l.Src))
            {
                l.Src = null;
                if (vol <= 0.001f || SoundManager.Instance == null || !AtlasSfx.Warm(clip)) return;
                l.Src = SoundManager.Instance.PlaySound(Clip(clip), true, 0f);
                l.Vol = 0f;
                if (l.Src == null) return;
            }
            if (l.Vol == vol) return;
            l.Vol = Mathf.MoveTowards(l.Vol, vol, dt * 0.35f);
            l.Src.volume = l.Vol;
        }
        catch { l.Src = null; }
    }

    private static void StopLoop(ref Loop l)
    {
        var src = l.Src;
        try { if (src != null && SoundManager.Instance != null && src.clip != null) SoundManager.Instance.StopSound(src.clip); } catch { }
        l = default;
    }

    /// <summary>Einzelgeraeusch (auch fuer die Rauswurf-Szenen, AtlasEject).</summary>
    internal static void Sfx(string clip, float vol) => Play(clip, vol);

    private static void Play(string clip, float vol)
    {
        try { SoundManager.Instance.PlaySound(Clip(clip), false, vol); } catch { }
    }

    private static AudioClip Clip(string name)
    {
        if (Clips.TryGetValue(name, out var c) && c != null) return c;
        c = AtlasSfx.Clip(name);                                               // Aufnahme; sonst der errechnete Klang
        if (c != null) return Clips[name] = c;
        float[] s = name switch
        {
            "wald_bed" => WaldBed(),
            "museum_bed" => MuseumBed(),
            "park_bed" => ParkBed(),
            "rain" => Rain(),
            "fire" => Fire(),
            "thunder" => Thunder(),
            "owl" => Owl(),
            "twig" => Twig(),
            "creak" => Creak(),
            "whoosh" => Whoosh(),
            "thud" => Thud(),
            "splash" => Splash(),
            "slam" => Slam(),
            "roar" => EjectSynth.Samples("roar"),
            "grind" => Grind(),
            "growl" => Growl(),
            "rush" => Rush(),
            "ding" => Ding(),
            "chime" or "clack" or "pop" or "boom" or "organ" or "click" or "zap" => EjectSynth.Samples(name),
            _ => Clock(),
        };
        c = AudioClip.Create("atlas_" + name, s.Length, 1, Rate, false);
        c.hideFlags |= HideFlags.HideAndDontSave;
        ClipFill.SetData(c, s, 1);
        Clips[name] = c;
        return c;
    }

    // --- Synthese (deterministisch, damit Schleifen nahtlos sind: Laenge = ganze Perioden)

    private static System.Random _rng = new(1234);
    private static float N() => (float)(_rng.NextDouble() * 2.0 - 1.0);

    /// <summary>Tiefpass-Rauschen; a = Glaettung (klein = dumpfer).</summary>
    private static float[] Brown(int n, float a, float gain)
    {
        var s = new float[n]; float y = 0f;
        for (int i = 0; i < n; i++) { y += a * (N() - y); s[i] = y * gain; }
        return s;
    }

    private static float[] Finish(float[] s, int fade)
    {
        for (int i = 0; i < fade; i++)
        {
            float k = (float)i / fade;
            s[i] = s[i] * k + s[s.Length - fade + i] * (1f - k);
        }
        var o = new float[s.Length - fade];
        Array.Copy(s, o, o.Length);
        return o;
    }

    /// <summary>Glocke von Hau den Lukas: unharmonische Teiltoene mit langem Ausklang, kurzer Anschlag.</summary>
    private static float[] Ding()
    {
        int n = (int)(Rate * 1.8f);
        var s = new float[n];
        float[] f = { 1240f, 2210f, 3360f, 4720f };
        float[] a = { 0.5f, 0.28f, 0.16f, 0.08f };
        float[] d = { 2.2f, 3.4f, 5.0f, 7.0f };
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate, v = 0f;
            for (int k = 0; k < f.Length; k++) v += Mathf.Sin(2f * Mathf.PI * f[k] * t) * a[k] * Mathf.Exp(-t * d[k]);
            v *= Mathf.Min(1f, t * 400f);                                       // weicher Einsatz gegen Knacken
            if (t < 0.03f) v += N() * 0.3f * (1f - t / 0.03f);                  // Anschlag des Pucks
            s[i] = v * 0.8f;
        }
        return s;
    }

    private static float[] WaldBed()
    {
        int n = Rate * 12;
        var s = Brown(n, 0.02f, 3.0f);                                          // Wind
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            s[i] *= 0.55f + 0.45f * Mathf.Sin(t * 0.52f) * Mathf.Sin(t * 0.21f + 1f);   // Boeen
            // Grillen: 4,4 kHz-Zirpen, 3 Pulse, alle 0,8 s, zwei Tiere versetzt
            for (int k = 0; k < 2; k++)
            {
                float ph = (t + k * 0.37f) % 0.8f;
                if (ph < 0.18f && (ph % 0.06f) < 0.035f)
                    s[i] += Mathf.Sin(2f * Mathf.PI * (4400f + k * 350f) * t) * 0.05f * (k == 0 ? 1f : 0.6f);
            }
        }
        return Finish(s, Rate / 2);
    }

    private static float[] MuseumBed()
    {
        int n = Rate * 10;
        var s = Brown(n, 0.01f, 1.6f);                                          // Lueftung
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            s[i] += Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.025f + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.012f;  // Netzbrummen
            float ph = t % 1f;                                                  // Wanduhr, 1 Hz
            if (ph < 0.012f) s[i] += Mathf.Sin(2f * Mathf.PI * 2600f * t) * 0.12f * (1f - ph / 0.012f);
        }
        return Finish(s, Rate / 2);
    }

    /// <summary>Park nach Ladenschluss: Nachtwind, Brummen der Leuchtreklamen und ganz fern eine Drehorgel im
    /// Walzertakt (gedaempft, als kaeme sie von jenseits der Zaeune). 12 s = 8 Takte, die Schleife bleibt im Takt.</summary>
    private static float[] ParkBed()
    {
        int n = Rate * 12;
        var s = Brown(n, 0.015f, 2.4f);                                         // Wind
        // Walzer in C: Bass auf 1, Akkord auf 2 und 3; Takt = 1,5 s
        float[][] bars =
        {
            new[] { 130.81f, 261.63f, 329.63f, 392.00f }, new[] { 98.00f, 246.94f, 293.66f, 392.00f },
            new[] { 110.00f, 261.63f, 329.63f, 440.00f }, new[] { 87.31f, 261.63f, 349.23f, 440.00f },
            new[] { 130.81f, 261.63f, 329.63f, 392.00f }, new[] { 98.00f, 246.94f, 293.66f, 392.00f },
            new[] { 87.31f, 220.00f, 261.63f, 349.23f }, new[] { 98.00f, 246.94f, 293.66f, 392.00f },
        };
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            s[i] *= 0.6f + 0.4f * Mathf.Sin(t * 0.47f) * Mathf.Sin(t * 0.19f + 2f);
            // Leuchtreklame: 120 Hz mit Obertoenen, flackert leicht
            float flick = 0.8f + 0.2f * Mathf.Sin(t * 7.3f) * Mathf.Sin(t * 2.1f);
            s[i] += (Mathf.Sin(2f * Mathf.PI * 120f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 240f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 360f * t)) * 0.006f * flick;
            int bar = (int)(t / 1.5f) % bars.Length;
            float beatT = t % 0.5f;
            int beat = (int)((t % 1.5f) / 0.5f);
            float env = Mathf.Exp(-beatT * 6f) * Mathf.Min(1f, beatT * 200f);
            float v = 0f;
            var chord = bars[bar];
            if (beat == 0) v = Organ(chord[0], t) * 1.2f;
            else for (int k = 1; k < 4; k++) v += Organ(chord[k], t) * 0.45f;
            lp += 0.08f * (v * env - lp);                                       // fern: kraeftig gedaempft
            s[i] += lp * 0.065f;
        }
        return Finish(s, Rate / 2);
    }

    /// <summary>Drehorgel-Pfeife: Grundton plus ungerade Obertoene, leichtes Tremolo.</summary>
    private static float Organ(float f, float t)
    {
        float trem = 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
        return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 3f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * f * 5f * t)) * trem;
    }

    private static float[] Rain()
    {
        int n = Rate * 6;
        var s = Brown(n, 0.5f, 0.35f);
        for (int i = 0; i < n; i++) if (_rng.NextDouble() < 0.004) s[i] += N() * 0.5f;   // einzelne Tropfen
        return Finish(s, Rate / 3);
    }

    private static float[] Fire()
    {
        int n = Rate * 5;
        var s = Brown(n, 0.06f, 1.2f);
        for (int i = 0; i < n; i++)
            if (_rng.NextDouble() < 0.0015)
            {
                int len = 60 + _rng.Next(200);
                for (int j = 0; j < len && i + j < n; j++) s[i + j] += N() * 0.6f * (1f - (float)j / len);
            }
        return Finish(s, Rate / 3);
    }

    private static float[] Thunder()
    {
        int n = Rate * 4;
        var s = Brown(n, 0.015f, 6f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float env = t < 0.05f ? t / 0.05f : Mathf.Exp(-(t - 0.05f) * 1.1f) * (0.7f + 0.3f * Mathf.Sin(t * 9f));
            s[i] = Mathf.Clamp(s[i] * env, -1f, 1f);
        }
        return s;
    }

    private static float[] Owl()
    {
        int n = (int)(Rate * 1.6f);
        var s = new float[n];
        void Hoot(float at, float len, float f)
        {
            for (int i = (int)(at * Rate); i < Mathf.Min(n, (int)((at + len) * Rate)); i++)
            {
                float t = i / (float)Rate - at, k = t / len;
                s[i] += Mathf.Sin(2f * Mathf.PI * f * (1f - 0.08f * k) * t) * Mathf.Sin(Mathf.PI * k) * 0.5f;
            }
        }
        Hoot(0f, 0.35f, 420f); Hoot(0.55f, 0.12f, 440f); Hoot(0.75f, 0.6f, 410f);
        return s;
    }

    private static float[] Twig()
    {
        int n = Rate / 3;
        var s = new float[n];
        for (int c = 0; c < 3; c++)
        {
            int at = c * Rate / 14;
            for (int j = 0; j < 400 && at + j < n; j++) s[at + j] += N() * (1f - j / 400f) * 0.6f;
        }
        return s;
    }

    private static float[] Creak()
    {
        int n = Rate;
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = 90f + 40f * Mathf.Sin(t * 3f);
            float saw = (t * f) % 1f * 2f - 1f;
            s[i] = saw * 0.25f * Mathf.Sin(Mathf.PI * t);
        }
        return s;
    }

    private static float[] Whoosh()
    {
        int n = (int)(Rate * 0.7f);
        var s = new float[n]; float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float a = 0.02f + 0.25f * Mathf.Sin(Mathf.PI * t);        // Luftzug: Filter oeffnet und schliesst
            y += a * (N() - y);
            s[i] = y * 2.2f * Mathf.Sin(Mathf.PI * t);
        }
        return s;
    }

    private static float[] Thud()
    {
        int n = (int)(Rate * 0.6f);
        var s = Brown(n, 0.05f, 0.8f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            s[i] = (s[i] * 0.4f + Mathf.Sin(2f * Mathf.PI * (70f - 40f * t) * t)) * Mathf.Exp(-t * 9f) * 0.9f;
        }
        return s;
    }

    private static float[] Splash()
    {
        int n = Rate;
        var s = Brown(n, 0.35f, 0.9f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            s[i] *= Mathf.Exp(-t * 5f);
            if (_rng.NextDouble() < 0.0012) { float f = 600f + (float)_rng.NextDouble() * 900f;          // Blasen
                for (int j = 0; j < 500 && i + j < n; j++) s[i + j] += Mathf.Sin(2f * Mathf.PI * f * (1f + j / 900f) * j / Rate) * 0.12f * (1f - j / 500f); }
        }
        return s;
    }

    private static float[] Slam()
    {
        var s = Thud();
        for (int j = 0; j < 260; j++) s[j] += N() * 0.7f * (1f - j / 260f);
        return s;
    }

    private static float[] Grind()
    {
        int n = (int)(Rate * 0.9f);
        var s = Brown(n, 0.12f, 1.2f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            s[i] *= (0.6f + 0.4f * Mathf.Sin(t * 60f)) * Mathf.Sin(Mathf.PI * t / 0.9f);
        }
        return s;
    }

    private static float[] Growl()
    {
        int n = (int)(Rate * 1.2f);
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = 60f + 10f * Mathf.Sin(t * 5f);
            s[i] = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * f * 2.02f * t)) * 0.35f
                   * (0.6f + 0.4f * Mathf.Sin(t * 23f)) * Mathf.Sin(Mathf.PI * t / 1.2f);
        }
        return s;
    }

    private static float[] Rush()
    {
        var s = Brown(Rate * 4, 0.25f, 0.9f);
        for (int i = 0; i < s.Length; i++) s[i] *= Mathf.Clamp01(i / (float)Rate) * Mathf.Clamp01((s.Length - i) / (float)Rate);
        return s;
    }

    private static float[] Clock()
    {
        int n = Rate * 2;
        var s = new float[n];
        for (int c = 0; c < 2; c++)
            for (int j = 0; j < 300; j++) s[c * Rate + j] = Mathf.Sin(2f * Mathf.PI * (c == 0 ? 2600f : 2100f) * j / Rate) * (1f - j / 300f) * 0.5f;
        return s;
    }
}
