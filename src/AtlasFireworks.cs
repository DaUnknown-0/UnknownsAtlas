// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasFireworks - Feuerwerk ueber dem Moonlight Carnival.
//
// Der Host startet alle 70 bis 110 s ein Feuerwerk (RPC 237 Op 25 [seed]); jeder Client spielt ab Empfang denselben
// Ablauf: 1,5 s Pfeifen der ersten Rakete, dann 9 s Raketen und Bursts am Himmel ueber dem eigenen Bildausschnitt
// (das Feuerwerk steht "am Himmel", jeder sieht es dort, wo er gerade ist). Der Seed legt Zeitpunkte, Orte und Farben
// fest, alle sehen dasselbe Muster. Spielwirkung: jeder Burst erhellt die Nacht kurz, die Sicht aller Spieler waechst
// fuer gut eine Sekunde um bis zu 35 % (CalculateLightRadius). Nie waehrend Meeting, Rauswurf oder kritischer Sabotage.
// Schalter: Config [MapExtras] ParkFireworks (nur der Host entscheidet; aus = kein Ereignis, nichts gepatcht wirkt).
// Selbsttest: Umgebungsvariable ATLAS_PROTO_DIAG=fireworks im Freeplay-Autotest (Fotos unter BepInEx/P3Shots).

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx.Unity.IL2CPP.Utils;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasFireworks
{
    private const string LogPrefix = "[Atlas/Fireworks]";
    internal const byte OpFireworks = 25;
    private const float Announce = 1.5f, ShowTime = 9f, Boost = 0.35f, AfterMeeting = 8f;
    private const int Bursts = 9, Sparks = 30;

    private static bool Park => AtlasMuseumBuilder.Active && AtlasMuseumBuilder.D.Key == "park";
    private static bool Enabled => AtlasPlugin.CfgProtoFireworks?.Value == true;

    private sealed class Burst
    {
        public float At, X, Y, Rise, Size;
        public Color Col;
        public SpriteRenderer Rocket, Halo;
        public readonly SpriteRenderer[] S = new SpriteRenderer[Sparks];
        public readonly Vector2[] V = new Vector2[Sparks];
        public bool Popped, RocketLit, SparksLit;       // was gerade sichtbar ist
    }

    private static float _t0 = -100f, _next = -1f, _flash;
    private static Transform _root;
    private static SpriteRenderer _veil;
    private static readonly List<Burst> Plan = new();
    private static Color _flashCol = Color.white;

    public static bool Running => _t0 > -100f && Time.time - _t0 < Announce + ShowTime + 2f;
    internal static float Flash => _flash;

    public static void Reset()
    {
        _t0 = -100f; _next = -1f; _flash = 0f;
        if (_root != null) { try { Object.Destroy(_root.gameObject); } catch { } }
        _root = null; _veil = null; Plan.Clear();
    }

    // ------------------------------------------------------------------ Host und Netz

    public static void HostTick(bool critical)
    {
        if (!Park || !Enabled) return;
        float now = Time.time;
        if (_next < 0f) _next = now + Random.Range(45f, 70f);
        if (Running || now < _next) return;
        if (critical) { _next = now + 5f; return; }
        HostStart((byte)Random.Range(0, 256));
    }

    internal static void HostStart(byte seed)
    {
        Start(seed);
        AtlasWorld.Send(OpFireworks, w => w.Write(seed));
    }

    internal static void Receive(Hazel.MessageReader r)
    {
        byte seed = r.ReadByte();
        if (Park) Start(seed);
    }

    private static void Start(byte seed)
    {
        if (!EnsureRoot()) return;
        _t0 = Time.time;
        _next = Time.time + Announce + ShowTime + Random.Range(70f, 110f);
        var rnd = new System.Random(seed * 7919 + 17);
        float F(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var cols = new[] { new Color(1f, 0.35f, 0.4f), new Color(0.45f, 0.8f, 1f), new Color(1f, 0.85f, 0.35f),
                           new Color(0.6f, 1f, 0.5f), new Color(0.9f, 0.5f, 1f), new Color(1f, 0.6f, 0.25f) };
        for (int i = 0; i < Plan.Count; i++)
        {
            var b = Plan[i];
            b.At = Announce + i * (ShowTime - 2.2f) / Plan.Count + F(-0.2f, 0.35f);
            b.X = F(-0.42f, 0.42f); b.Y = F(0.12f, 0.42f); b.Rise = F(0.8f, 1.1f); b.Size = F(0.85f, 1.3f);
            b.Col = cols[rnd.Next(cols.Length)];
            b.Popped = false;
            for (int k = 0; k < Sparks; k++)
            {
                float ang = (k + F(-0.3f, 0.3f)) / Sparks * Mathf.PI * 2f, sp = F(0.75f, 1.05f);
                b.V[k] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * sp;
            }
        }
        AtlasWeatherFx.Sfx("whoosh", 0.35f);
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} show starts (seed {seed})");
    }

    // ------------------------------------------------------------------ Aufbau (am HUD, also am Bildausschnitt)

    private static bool EnsureRoot()
    {
        if (_root != null) return true;
        var hud = HudManager.InstanceExists ? HudManager.Instance : null;
        if (hud == null) return false;
        var go = new GameObject("Atlas_Fireworks") { layer = 5 };
        go.transform.SetParent(hud.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, 2f);
        _root = go.transform;
        _veil = Spr("Veil", Px, -20);
        _veil.transform.localScale = new Vector3(40f / Px.bounds.size.x, 24f / Px.bounds.size.y, 1f);
        _veil.color = new Color(1f, 1f, 1f, 0f);
        Plan.Clear();
        for (int i = 0; i < Bursts; i++)
        {
            var b = new Burst { Rocket = Spr($"Rocket_{i}", Glow, -10), Halo = Spr($"Halo_{i}", Glow, -12) };
            b.Rocket.transform.localScale = Vector3.one * 0.9f;
            b.Halo.color = Color.clear;
            b.Rocket.color = Color.clear;
            for (int k = 0; k < Sparks; k++) { b.S[k] = Spr($"Spark_{i}_{k}", Glow, -10); b.S[k].color = Color.clear; }
            Plan.Add(b);
        }
        return true;
    }

    private static SpriteRenderer Spr(string name, Sprite s, int order)
    {
        var go = new GameObject($"Atlas_Fireworks_{name}") { layer = 5 };
        go.transform.SetParent(_root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return sr;
    }

    // ------------------------------------------------------------------ Ablauf

    private static bool _idle = true;
    internal static int LitSparks { get; private set; }

    public static void Tick(float dt)
    {
        if (_next < 0f && _root is null) return;                              // andere Karte
        bool meeting = AtlasFrame.Meeting;
        // Ein im Meeting faelliger Start wartet noch ein paar Sekunden: bei den Gaesten steht der Rauswurf-Bildschirm
        // etwas laenger als beim Host, sie braechen ein sofort gestartetes Feuerwerk gleich wieder ab.
        // Vor der _root-Abfrage, sonst gilt das beim ersten Feuerwerk der Runde nicht.
        if (meeting && _next >= 0f) _next = Mathf.Max(_next, AtlasFrame.Now + AfterMeeting);
        if (!Fast.Alive(_root)) return;
        float el = AtlasFrame.Now - _t0;
        if (meeting && Running) _t0 = -100f;                                  // Meeting bricht das Feuerwerk ab
        if (!Running)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 2f);
            if (_idle && _flash <= 0f) return;
            foreach (var b in Plan) { b.RocketLit = b.SparksLit = true; Dark(b); }
            _veil.color = Fast.Rgba(1f, 1f, 1f, 0f);
            LitSparks = 0;
            _idle = _flash <= 0f;
            return;
        }
        _idle = false;
        var cam = Camera.main;
        float hh = cam != null ? cam.orthographicSize : 3f, hw = hh * (cam != null ? cam.aspect : 1.78f);
        float flash = 0f;
        int lit = 0;
        bool calm = CalmEffects.On;
        foreach (var b in Plan)
        {
            float t = el - b.At;                                              // < 0 Rakete steigt, >= 0 Burst
            var top = Fast.V3(b.X * 2f * hw, b.Y * 2f * hh, 0f);
            if (t >= 2.2f || t <= -b.Rise) { Dark(b); continue; }            // vorbei oder noch nicht dran: alles unsichtbar
            if (t < 0f && t > -b.Rise)
            {
                float u = 1f + t / b.Rise;                                    // 0 unten .. 1 oben
                b.Rocket.transform.localPosition = Fast.V3(top.x + Mathf.Sin(u * 9f) * 0.05f, Mathf.Lerp(-hh * 1.1f, top.y, 1f - (1f - u) * (1f - u)), 0f);
                if (!b.RocketLit) { b.RocketLit = true; b.Rocket.color = Fast.Rgba(1f, 0.9f, 0.7f, 0.9f); }
            }
            else if (b.RocketLit) { b.RocketLit = false; b.Rocket.color = Fast.Clear; }
            if (t >= 0f && !b.Popped)
            {
                b.Popped = true;
                AtlasWeatherFx.Sfx("pop", 0.3f);
                _flashCol = b.Col;
            }
            if (t >= 0f && t < 2.2f)
            {
                b.SparksLit = true;
                float now = AtlasFrame.Now, drop = 0.35f * t * t;
                float life = t / 2.2f, a = Mathf.Clamp01(1.2f - life * 1.2f);
                float r = b.Size * (1f - Mathf.Pow(1f - Mathf.Min(1f, t / 0.9f), 2f)) * hh * 0.42f;
                for (int k = 0; k < Sparks; k++)
                {
                    var s = b.S[k];
                    var st = s.transform;
                    st.localPosition = Fast.V3(top.x + b.V[k].x * r, top.y + b.V[k].y * r - drop, 0f);
                    float tw = calm ? 0.85f : 0.75f + 0.25f * Mathf.Sin(now * 30f + k);         // funkeln
                    float sz = 1.25f * (1.2f - life * 0.6f);
                    st.localScale = Fast.V3(sz, sz, sz);
                    s.color = Fast.Rgba(b.Col.r, b.Col.g, b.Col.b, a * tw);
                }
                lit += Sparks;
                b.Halo.transform.localPosition = top;
                b.Halo.transform.localScale = Fast.One3 * b.Size * hh * 2.6f;   // weicher Lichthof um den Burst
                float ha = Mathf.Clamp01(1f - t / 1.4f);
                b.Halo.color = Fast.Rgba(b.Col.r, b.Col.g, b.Col.b, calm ? 0f : 0.32f * ha * ha);
                flash = Mathf.Max(flash, Mathf.Clamp01(1f - t / 1.1f));
            }
        }
        LitSparks = lit;
        _flash = Mathf.Max(flash, Mathf.MoveTowards(_flash, 0f, dt * 2f));
        _veil.color = Fast.Rgba(_flashCol.r, _flashCol.g, _flashCol.b, calm ? 0f : 0.10f * _flash);
    }

    private static void Dark(Burst b)
    {
        if (b.RocketLit) { b.RocketLit = false; b.Rocket.color = Fast.Clear; }
        if (!b.SparksLit) return;
        b.SparksLit = false;
        b.Halo.color = Fast.Clear;
        foreach (var s in b.S) s.color = Fast.Clear;
    }

    /// <summary>Jeder Burst erhellt die Nacht: Sicht aller Spieler waechst kurz.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.CalculateLightRadius))]
    internal static void ShipStatus_CalculateLightRadius_Postfix(ref float __result)
    {
        if (_flash <= 0f || !Park) return;
        __result *= 1f + Boost * _flash;
    }

    public static string DiagState() => $"fireworks {(Running ? "show" : "idle")} flash {_flash:F2} sparks {LitSparks}";

    // ------------------------------------------------------------------ Selbsttest (ATLAS_PROTO_DIAG=fireworks)

    private static bool _diagStarted;

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void HudManager_Update_Postfix(HudManager __instance)
    {
        if (_diagStarted || !Park || !AtlasMapShot.AutotestRun) return;
        string d;
        try { d = Environment.GetEnvironmentVariable("ATLAS_PROTO_DIAG"); } catch { d = null; }
        if (d != "fireworks") return;
        _diagStarted = true;
        __instance.StartCoroutine(Diag());
    }

    private static IEnumerator Diag()
    {
        var log = AtlasPlugin.Logger;
        string dir = Path.Combine(BepInEx.Paths.BepInExRootPath, "P3Shots");
        try { Directory.CreateDirectory(dir); } catch { }
        yield return new WaitForSeconds(12f);                                 // Karte steht, Ansichtsfotos vorbei
        var lp = PlayerControl.LocalPlayer;
        if (AtlasMuseumBuilder.RoomCenters.TryGetValue(SystemTypes.Cafeteria, out var c) && lp != null) lp.NetTransform.RpcSnapTo(c);
        yield return new WaitForSeconds(1.5f);
        float before = 0f;
        try { before = ShipStatus.Instance.CalculateLightRadius(lp.Data); } catch { }
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "fireworks_0_before.png"));
        log.LogInfo($"{LogPrefix} diag: before show, light radius {before:F2}, enabled {Enabled}, hud scale {HudManager.Instance.transform.lossyScale.x:F3}, cam size {(Camera.main != null ? Camera.main.orthographicSize : -1f):F2}");
        // der Host-Takt startet nach dem Vorlauf selbst; fuer den Test sofort mit festem Seed
        HostStart(42);
        float peak = 0f; int peakSparks = 0;
        float t0 = Time.time;
        int shot = 1;
        float[] shots = { 2.6f, 4.4f, 7.2f };
        while (Time.time - t0 < Announce + ShowTime + 1f)
        {
            try { peak = Mathf.Max(peak, ShipStatus.Instance.CalculateLightRadius(lp.Data)); } catch { }
            peakSparks = Math.Max(peakSparks, LitSparks);
            if (shot <= shots.Length && Time.time - t0 >= shots[shot - 1])
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"fireworks_{shot}_show.png"));
                log.LogInfo($"{LogPrefix} diag: photo {shot}: {DiagState()}");
                shot++;
            }
            yield return null;
        }
        yield return new WaitForSeconds(2.5f);
        float after = 0f;
        try { after = ShipStatus.Instance.CalculateLightRadius(lp.Data); } catch { }
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "fireworks_9_after.png"));
        yield return new WaitForSeconds(0.5f);
        bool okLight = peak > before * 1.15f && Mathf.Abs(after - before) < 0.01f;
        bool okSparks = peakSparks >= Sparks;
        log.LogInfo($"{LogPrefix} diag: {(okLight ? "OK" : "FAIL")} light radius before {before:F2} peak {peak:F2} after {after:F2}");
        log.LogInfo($"{LogPrefix} diag: {(okSparks ? "OK" : "FAIL")} sparks at once (peak) {peakSparks}, state now: {DiagState()}");
        // Meeting-Abbruch: neu starten, Meeting simulieren geht im Freeplay nicht sauber; Abbruchpfad ueber Reset pruefen
        HostStart(43);
        yield return new WaitForSeconds(Announce + 1.2f);
        bool running = Running;
        _t0 = -100f;
        yield return new WaitForSeconds(1.2f);
        log.LogInfo($"{LogPrefix} diag: {(running && LitSparks == 0 && _flash <= 0.01f ? "OK" : "FAIL")} abort clears the sky ({DiagState()})");
        yield return new WaitForSeconds(1f);
        log.LogInfo($"{LogPrefix} protodiag: all done");
    }

    // ------------------------------------------------------------------ prozedurale Sprites

    private static Sprite _px, _glow;
    private static Sprite Px => _px ??= Make(4, 4, (x, y) => Fast.C32(255, 255, 255, 255));
    internal static Sprite Glow => _glow ??= Make(32, 32, (x, y) =>
    {
        float dx = (x - 15.5f) / 16f, dy = (y - 15.5f) / 16f, r = Mathf.Sqrt(dx * dx + dy * dy);
        float a = Mathf.Clamp01(1f - r);
        a = Mathf.Pow(a, 1.6f);
        byte w = (byte)(200 + 55 * Mathf.Clamp01(1f - r * 2f));                  // weisser Kern
        return new Color32(255, w, w, (byte)(255 * a));
    });

    private static Sprite Make(int w, int h, Func<int, int, Color32> f)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f(x, y);
        Fast.Pixels(tex, px);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), Fast.V2(0.5f, 0.5f), 100f);
        s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        return s;
    }
}
