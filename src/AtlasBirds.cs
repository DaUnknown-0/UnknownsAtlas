// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasBirds - aufgescheuchte Voegel auf der Forest Station.
//
// An zwoelf Waldwegen sitzen kleine Schwaerme am Wegrand (dieselben Stellen wie das Sturmholz). Kommt ein lebender
// Spieler naeher als 2 m, fliegt der Schwarm mit Fluegelschlag auf und steigt ueber die Baumkronen. Die sitzenden
// Voegel sieht nur, wer in Sichtweite ist (Sichtmaske wie alles am Boden); die aufsteigenden Voegel sind ueber dem
// Wald fuer alle auf dem Bildschirm zu sehen, auch im Dunkeln. Wer aufmerksam ist, sieht so, dass dort gerade jemand
// gelaufen ist. Nach 35 s kehrt der Schwarm zurueck. Spieler in Vents und Geister scheuchen nichts auf.
// Kein Netzcode: jeder Client wertet die (ohnehin synchronen) Spielerpositionen selbst aus, wie die Laserschranken.
// Schalter: Config [MapExtras] ForestBirds (Standard an; aus = nichts wird gebaut). Gilt je Client.
// Selbsttest: Umgebungsvariable ATLAS_PROTO_DIAG=birds im Freeplay-Autotest (Fotos unter BepInEx/P3Shots).

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx.Unity.IL2CPP.Utils;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasBirds
{
    private const string LogPrefix = "[Atlas/Birds]";
    private const int LayerObjects = 12, PerFlock = 5;
    private const float Trigger = 2f, FlyTime = 2.6f;
    private static float AwayTime = 35f;
    private const float FlyZ = -5f;                                  // vor allen Baumkronen

    private static bool Wald => AtlasMuseumBuilder.Active && AtlasMuseumBuilder.D.Key == "wald";
    private static bool Enabled => AtlasPlugin.CfgProtoBirds?.Value == true;

    internal enum St { Sitting, Flying, Away }

    private sealed class Flock
    {
        public Vector2 Spot, Perch, Away;
        public St State;
        public float Since;
        public readonly SpriteRenderer[] Sit = new SpriteRenderer[PerFlock], Fly = new SpriteRenderer[PerFlock];
        public readonly Vector2[] Off = new Vector2[PerFlock];
        public readonly float[] Phase = new float[PerFlock], Hop = new float[PerFlock];   // Hop = zuletzt geschriebener Nicker
    }

    private static readonly List<Flock> Flocks = new();
    private static Transform _root;
    internal static int Startled { get; private set; }

    public static void Reset()
    {
        Flocks.Clear(); _root = null; Startled = 0;
    }

    public static void Build(Transform worldRoot)
    {
        Reset();
        if (!Enabled) return;
        var spots = AtlasMuseumBuilder.D.TreeSpots;
        if (spots == null) return;
        var go = new GameObject("Atlas_Birds") { layer = LayerObjects };
        go.transform.SetParent(worldRoot, false);
        var ls = worldRoot.lossyScale;
        go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);   // Meter sind Meter
        go.transform.position = Vector3.zero;
        _root = go.transform;
        var rnd = new System.Random(5150);
        float F(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        for (int i = 0; i < spots.Length; i += 2)
        {
            var s = spots[i];
            var c = new Vector2(s.X, s.Y);
            // Wegrand: quer zum Weg ein Stueck neben die Mitte (Horizontal = Weg laeuft waagrecht)
            var side = s.Horizontal ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
            if (rnd.NextDouble() < 0.5) side = -side;
            var f = new Flock { Spot = c, Perch = c + side * Mathf.Max(0.6f, s.Len * 0.5f - 0.75f) };   // am Wegrand, nicht unter den Kronen
            float a = F(0f, Mathf.PI * 2f);
            f.Away = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.5f + 0.9f).normalized;   // eher nach oben (Bild)
            for (int k = 0; k < PerFlock; k++)
            {
                f.Off[k] = new Vector2(F(-0.55f, 0.55f), F(-0.22f, 0.22f));
                f.Phase[k] = F(0f, 6f);
                var p = f.Perch + f.Off[k];
                f.Sit[k] = Spr($"Sit_{i}_{k}", SitSprite, new Vector3(p.x, p.y, p.y / 1000f - 0.02f), true);
                f.Fly[k] = Spr($"Fly_{i}_{k}", FlySprite, new Vector3(p.x, p.y, FlyZ), false);
                f.Fly[k].color = Color.clear;
                if (F(0f, 1f) < 0.5f) f.Sit[k].flipX = true;
            }
            Flocks.Add(f);
        }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} ready: {Flocks.Count} flock(s)");
    }

    private static SpriteRenderer Spr(string name, Sprite s, Vector3 at, bool masked)
    {
        var go = new GameObject($"Atlas_Bird_{name}") { layer = LayerObjects };
        go.transform.SetParent(_root, false);
        go.transform.position = at;
        go.transform.localScale = Vector3.one * 0.9f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        if (masked) AtlasMuseumBuilder.Mask(sr);                          // am Boden: nur in Sichtweite
        else sr.sortingOrder = 30;                                       // ueber den Baumkronen: fuer alle
        return sr;
    }

    // ------------------------------------------------------------------ Takt

    public static void Tick(float dt)
    {
        if (!Wald || Flocks.Count == 0 || !Fast.Alive(_root)) return;
        float now = AtlasFrame.Now;
        bool meeting = AtlasFrame.Meeting;
        foreach (var f in Flocks)
        {
            switch (f.State)
            {
                case St.Sitting:
                    if (!meeting && SomeoneNear(f.Spot, f.Perch)) { Scare(f, now); break; }
                    for (int k = 0; k < PerFlock; k++)                      // picken: kleines Nicken
                    {
                        float hop = Mathf.Max(0f, Mathf.Sin(now * 2.3f + f.Phase[k] * 3f) - 0.85f) * 0.35f;
                        if (hop == f.Hop[k]) continue;                      // vier Fuenftel der Zeit steht der Vogel still
                        f.Hop[k] = hop;
                        float px = f.Perch.x + f.Off[k].x, py = f.Perch.y + f.Off[k].y;
                        f.Sit[k].transform.position = Fast.V3(px, py + hop, py / 1000f - 0.02f);
                    }
                    break;
                case St.Flying:
                {
                    float t = now - f.Since;
                    if (t >= FlyTime)
                    {
                        f.State = St.Away; f.Since = now;
                        foreach (var r in f.Fly) r.color = Fast.Clear;
                        break;
                    }
                    float u = t / FlyTime;
                    for (int k = 0; k < PerFlock; k++)
                    {
                        float delay = k * 0.07f, tk = Mathf.Max(0f, t - delay);
                        var dir = (f.Away + Fast.V2(f.Off[k].x * 0.6f, f.Off[k].y)).normalized;
                        var p = f.Perch + f.Off[k] + dir * (tk * 2.6f + tk * tk * 1.4f);
                        var r = f.Fly[k];
                        r.transform.position = Fast.V3(p.x, p.y, FlyZ);
                        float flap = Mathf.Abs(Mathf.Sin((now + f.Phase[k]) * 22f));
                        float grow = 0.55f + 0.45f * u;                       // steigt: wirkt groesser
                        r.transform.localScale = Fast.V3(0.9f * grow * (dir.x < 0 ? -1f : 1f), 0.9f * grow * (0.35f + 0.65f * flap), 1f);
                        r.color = Fast.Rgba(0.86f, 0.87f, 0.93f, Mathf.Clamp01((1f - u) * 2.2f));   // mondhell, Umriss bleibt dunkel
                    }
                    break;
                }
                case St.Away:
                    if (now - f.Since >= AwayTime)
                    {
                        f.State = St.Sitting;
                        foreach (var r in f.Sit) r.enabled = true;
                    }
                    break;
            }
        }
    }

    private static bool SomeoneNear(Vector2 spot, Vector2 perch)
    {
        var players = AtlasFrame.Players;
        int n = AtlasFrame.PlayerCount;
        for (int i = 0; i < n; i++)
        {
            ref var p = ref players[i];
            if (p.Dead || p.InVent) continue;
            if (Fast.Within(p.Pos, spot, Trigger) || Fast.Within(p.Pos, perch, Trigger)) return true;
        }
        return false;
    }

    private static void Scare(Flock f, float now)
    {
        f.State = St.Flying; f.Since = now; Startled++;
        foreach (var r in f.Sit) r.enabled = false;
        var lp = PlayerControl.LocalPlayer;
        float d = lp != null ? Fast.Dist(lp.GetTruePosition(), f.Perch) : 99f;
        if (d < 14f) AtlasWeatherFx.Sfx("whoosh", Mathf.Lerp(0.3f, 0.05f, d / 14f));
    }

    internal static string DiagState()
    {
        int s = 0, fl = 0, a = 0;
        foreach (var f in Flocks) { if (f.State == St.Sitting) s++; else if (f.State == St.Flying) fl++; else a++; }
        return $"birds {Flocks.Count} flocks: {s} sitting, {fl} flying, {a} away, startled {Startled}";
    }

    // ------------------------------------------------------------------ Selbsttest (ATLAS_PROTO_DIAG=birds)

    private static bool _diagStarted;

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void HudManager_Update_Postfix(HudManager __instance)
    {
        if (_diagStarted || !Wald || !AtlasMapShot.AutotestRun) return;
        string d;
        try { d = Environment.GetEnvironmentVariable("ATLAS_PROTO_DIAG"); } catch { d = null; }
        if (d != "birds") return;
        _diagStarted = true;
        __instance.StartCoroutine(Diag());
    }

    private static IEnumerator Diag()
    {
        var log = AtlasPlugin.Logger;
        string dir = Path.Combine(BepInEx.Paths.BepInExRootPath, "P3Shots");
        try { Directory.CreateDirectory(dir); } catch { }
        yield return new WaitForSeconds(12f);
        try { if (Minigame.Instance != null) Minigame.Instance.ForceClose(); } catch { }
        AwayTime = 5f;                                                    // Rueckkehr fuer den Test verkuerzt
        log.LogInfo($"{LogPrefix} diag: start, {DiagState()}");
        if (Flocks.Count < 2) { log.LogInfo($"{LogPrefix} diag: FAIL no flocks"); log.LogInfo($"{LogPrefix} protodiag: all done"); yield break; }
        var lp = PlayerControl.LocalPlayer;
        // Dummies aus dem Weg (Freeplay stellt sie irgendwo auf die Karte)
        foreach (var pc in PlayerControl.AllPlayerControls)
            if (pc != null && pc != lp) { try { pc.NetTransform.SnapTo(Fast.V2(-200f, -200f)); } catch { } }
        yield return new WaitForSeconds(0.5f);
        int sitting0 = 0; foreach (var f0 in Flocks) if (f0.State == St.Sitting) sitting0++;
        var A = Flocks[0];
        // 1: in 3,5 m Abstand sitzen sie
        // waagrecht neben den Sitzplatz, vom Weg weg: Schwarm im Bild, Spieler ueber 2 m von Weg und Sitzplatz
        float sx = A.Perch.x - A.Spot.x >= 0f ? 1f : -1f;
        var standA = A.Perch + Fast.V2(sx * 3f, 0f);
        lp.NetTransform.RpcSnapTo(standA);
        yield return new WaitForSeconds(1.2f);
        log.LogInfo($"{LogPrefix} diag: {(A.State == St.Sitting && sitting0 == Flocks.Count ? "OK" : "FAIL")} 1: at 3 m flock A sits ({DiagState()})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "birds_1_sitting.png"));
        yield return new WaitForSeconds(0.5f);
        // 2: daneben gehen, sie fliegen auf
        lp.NetTransform.RpcSnapTo(A.Spot);
        yield return new WaitForSeconds(0.45f);
        log.LogInfo($"{LogPrefix} diag: {(A.State == St.Flying ? "OK" : "FAIL")} 2: walking past startles flock A ({DiagState()})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "birds_2_takeoff.png"));
        yield return new WaitForSeconds(0.7f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "birds_3_rising.png"));
        // 3: ein Dummy laeuft an Schwarm B vorbei, der lokale Spieler steht 7 m weg im Dunkeln
        var B = Flocks[Flocks.Count / 2];
        PlayerControl dummy = null;
        foreach (var pc in PlayerControl.AllPlayerControls) if (pc != null && pc != lp && pc.Data != null && !pc.Data.IsDead) { dummy = pc; break; }
        float bx = B.Perch.x - B.Spot.x >= 0f ? 1f : -1f;
        var standB = B.Perch + Fast.V2(bx * 4.2f, 0f);                // 4,2 m waagrecht: Schwarm noch im Bild
        lp.NetTransform.RpcSnapTo(standB);
        yield return new WaitForSeconds(1.5f);
        bool bSat = B.State == St.Sitting;
        if (dummy != null) { try { dummy.NetTransform.SnapTo(B.Spot); } catch { } }
        yield return new WaitForSeconds(0.5f);
        float vision = 0f;
        try { vision = ShipStatus.Instance.CalculateLightRadius(lp.Data); } catch { }
        log.LogInfo($"{LogPrefix} diag: {(dummy != null && bSat && B.State == St.Flying ? "OK" : "FAIL")} 3: another player startles flock B, seen from {Fast.Dist(lp.GetTruePosition(), B.Perch):F1} m (vision {vision:F1}) ({DiagState()})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "birds_4_far.png"));
        yield return new WaitForSeconds(0.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "birds_5_far_later.png"));
        // 4: Rueckkehr nach der (verkuerzten) Abwesenheit; Dummy wieder weg
        if (dummy != null) { try { dummy.NetTransform.SnapTo(Fast.V2(-200f, -200f)); } catch { } }
        lp.NetTransform.RpcSnapTo(standA);
        yield return new WaitForSeconds(FlyTime + AwayTime + 0.8f);
        log.LogInfo($"{LogPrefix} diag: {(A.State == St.Sitting && A.Sit[0].enabled ? "OK" : "FAIL")} 4: flock A is back after {AwayTime:F0} s ({DiagState()})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "birds_6_back.png"));
        // 5: Geister scheuchen nichts auf
        lp.Data.IsDead = true;
        lp.NetTransform.RpcSnapTo(A.Spot);
        yield return new WaitForSeconds(0.6f);
        log.LogInfo($"{LogPrefix} diag: {(A.State == St.Sitting ? "OK" : "FAIL")} 5: a ghost passes without startling ({DiagState()})");
        lp.Data.IsDead = false;
        AwayTime = 35f;
        yield return new WaitForSeconds(0.5f);
        log.LogInfo($"{LogPrefix} protodiag: all done");
    }

    // ------------------------------------------------------------------ prozedurale Voegel

    private static Sprite _sit, _fly;
    private static Sprite SitSprite => _sit ??= Make(32, 32, SitPixel);
    private static Sprite FlySprite => _fly ??= Make(48, 32, FlyPixel);

    // sitzender Vogel, Kopf rechts: Rumpf-Ellipse, Kopf, Schnabel, Schwanz; dunkel mit hellem Bauch
    private static Color32 SitPixel(int x, int y)
    {
        float bx = (x - 14f) / 9f, by = (y - 11f) / 6.5f;
        bool body = bx * bx + by * by <= 1f;
        float hx = (x - 22f) / 4.2f, hy = (y - 17f) / 4.2f;
        bool head = hx * hx + hy * hy <= 1f;
        bool beak = x >= 25 && x <= 29 && Mathf.Abs(y - 17f) <= (29 - x) * 0.45f;
        bool tail = x >= 2 && x <= 7 && y >= 10 && y <= 13 + (7 - x) * 0.5f;
        bool legs = (x == 12 || x == 16) && y >= 2 && y < 5;
        if (beak) return Fast.C32(230, 170, 60, 255);
        if (head && Mathf.Abs(x - 23.5f) < 1f && Mathf.Abs(y - 18f) < 1f) return Fast.C32(250, 250, 250, 255);
        if (body && by < -0.2f && bx > -0.3f) return Fast.C32(150, 120, 95, 255);
        if (body || head || tail) return Fast.C32(70, 55, 48, 255);
        if (legs) return Fast.C32(60, 50, 40, 255);
        return Fast.C32(0, 0, 0, 0);
    }

    // fliegender Vogel von vorn/unten: zwei geschwungene Fluegel, kleiner Rumpf (Silhouette, wird dunkel getoent)
    private static Color32 FlyPixel(int x, int y)
    {
        float cx = x - 23.5f, ax = Mathf.Abs(cx);
        float wing = 15f + Mathf.Sin(ax / 23f * Mathf.PI) * 9f - ax * 0.15f;     // Mittellinie des Fluegels
        float thick = Mathf.Lerp(3.4f, 0.8f, ax / 23f);
        bool w = ax <= 23f && Mathf.Abs(y - wing) <= thick;
        bool wo = ax <= 23.5f && Mathf.Abs(y - wing) <= thick + 1.3f;
        float bx = cx / 2.6f, by = (y - 14f) / 4.2f;
        bool body = bx * bx + by * by <= 1f;
        bool bo = (cx / 3.9f) * (cx / 3.9f) + ((y - 14f) / 5.5f) * ((y - 14f) / 5.5f) <= 1f;
        if (w || body) return Fast.C32(255, 255, 255, 255);
        return wo || bo ? Fast.C32(25, 22, 30, 255) : Fast.C32(0, 0, 0, 0);
    }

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
