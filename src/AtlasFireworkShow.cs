// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasFireworkShow - Raketen an festen Stellen der Welt, oeffentlich fuer andere Mods (Silvester in Unknown's Cold Case).
//
//   AtlasFireworkShow.Rocket(burst)                               eine Rakete, zerplatzt bei burst (Welt-Einheiten)
//   AtlasFireworkShow.Rocket(burst, size, color, volume, rise, overDarkness)
//   AtlasFireworkShow.Clear()                                     sofort alles weg (Szenenwechsel raeumt von selbst auf)
//
// Rein lokal und nur Optik: kein Netz, keine Kollision, die Sicht waechst nicht (anders als beim Feuerwerk des
// Moonlight Carnival, AtlasFireworks). Laeuft ueberall, wo es ein HUD gibt, auch in der Lobby und auf Vanilla-Karten.
// Wer dieselben Raketen bei allen zeigen will, leitet Orte und Zeiten selbst aus gemeinsamen Werten ab.
// "Reduce Flashes and Shaking" (CalmEffects): ohne Lichthof und ohne Funkeln. Im Meeting laeuft es weiter, aber stumm.

using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

[HarmonyPatch]
public static class AtlasFireworkShow
{
    private const int Layer = 11, Sparks = 26, MaxRockets = 14;
    private const float Life = 2.2f, HearFull = 6f, HearEnd = 26f;

    private sealed class Shot
    {
        public bool Busy, Popped;
        public float T, Rise, Size, Vol, X, Y, Z, Drift;
        public Color Col;
        public GameObject Go;
        public Transform RocketT, HaloT;
        public SpriteRenderer Rocket, Halo;
        public readonly Transform[] ST = new Transform[Sparks];
        public readonly SpriteRenderer[] S = new SpriteRenderer[Sparks];
        public readonly float[] VX = new float[Sparks], VY = new float[Sparks];
    }

    private static readonly List<Shot> Shots = new();
    private static readonly System.Random Rnd = new();
    private static readonly Color[] Palette =
    {
        new() { r = 1f, g = 0.35f, b = 0.4f, a = 1f }, new() { r = 0.45f, g = 0.8f, b = 1f, a = 1f },
        new() { r = 1f, g = 0.85f, b = 0.35f, a = 1f }, new() { r = 0.6f, g = 1f, b = 0.5f, a = 1f },
        new() { r = 0.9f, g = 0.5f, b = 1f, a = 1f }, new() { r = 1f, g = 0.6f, b = 0.25f, a = 1f },
    };

    /// <summary>Wie viele Raketen gerade fliegen oder verglimmen.</summary>
    public static int Flying { get; private set; }

    /// <summary>Schiesst eine Rakete ab, die bei <paramref name="burst"/> (Welt) zerplatzt.</summary>
    /// <param name="burst">Mitte des Funkenkreises in Welt-Einheiten.</param>
    /// <param name="size">Radius des Funkenkreises in Welt-Einheiten, 0,3 bis 5 (1,2 = klein ueber der Lobby, 2,5 = gross).</param>
    /// <param name="color">Farbe, null = zufaellig aus sechs Farben.</param>
    /// <param name="volume">Lautstaerke 0 bis 1 in der Naehe, wird mit der Entfernung leiser; 0 = stumm.</param>
    /// <param name="rise">Steighoehe unter dem Zerplatzen in Welt-Einheiten; 0 = nur der Funkenkreis, sofort.</param>
    /// <param name="overDarkness">true: am Himmel, auch ausserhalb der eigenen Sicht zu sehen (macht dort nichts sichtbar);
    /// false: hinter dem Sichtschatten wie die Karte.</param>
    /// <returns>false, wenn gerade kein HUD da ist oder schon 14 Raketen fliegen.</returns>
    public static bool Rocket(Vector2 burst, float size = 1.6f, Color? color = null, float volume = 0.12f, float rise = 4f, bool overDarkness = true)
    {
        try
        {
            if (!HudManager.InstanceExists) return false;
            Shot shot = null;
            for (int i = Shots.Count - 1; i >= 0; i--)
            {
                if (!Fast.Alive(Shots[i].Go)) { Shots.RemoveAt(i); continue; }      // die alte Szene ist weg
                if (!Shots[i].Busy) shot = Shots[i];
            }
            if (shot == null)
            {
                if (Shots.Count >= MaxRockets) return false;
                Shots.Add(shot = Build());
            }
            AtlasSfx.Warm("whoosh");
            AtlasSfx.Warm("pop");
            shot.X = burst.x; shot.Y = burst.y; shot.Z = overDarkness ? -5f : -1f;
            shot.Size = Mathf.Clamp(size, 0.3f, 5f);
            shot.Vol = Mathf.Clamp01(volume);
            shot.Rise = Mathf.Clamp(rise, 0f, 20f);
            shot.Col = color ?? Palette[Rnd.Next(Palette.Length)];
            shot.Drift = F(-0.5f, 0.5f);
            shot.T = shot.Rise > 0f ? -Mathf.Clamp(0.5f + shot.Rise * 0.12f, 0.6f, 1.6f) : 0f;
            shot.Popped = false;
            for (int k = 0; k < Sparks; k++)
            {
                float ang = (k + F(-0.3f, 0.3f)) / Sparks * Mathf.PI * 2f, far = F(0.72f, 1.05f);
                shot.VX[k] = Mathf.Cos(ang) * far; shot.VY[k] = Mathf.Sin(ang) * far;
                shot.S[k].color = Fast.Clear;
            }
            int order = overDarkness ? 30 : 0;
            shot.Rocket.sortingOrder = shot.Halo.sortingOrder = order;
            foreach (var s in shot.S) s.sortingOrder = order;
            shot.Halo.color = Fast.Clear;
            shot.Rocket.color = shot.Rise > 0f ? Fast.Rgba(1f, 0.9f, 0.7f, 0.9f) : Fast.Clear;
            shot.RocketT.position = Fast.V3(shot.X, shot.Y - shot.Rise, shot.Z);
            shot.Busy = true;
            shot.Go.SetActive(true);
            Flying++;
            if (shot.Rise > 0f) Sound("whoosh", shot, 0.7f);
            return true;
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/FireworkShow] {e.Message}"); return false; }
    }

    /// <summary>Alle Raketen sofort weg.</summary>
    public static void Clear()
    {
        foreach (var s in Shots)
            if (Fast.Alive(s.Go)) try { Object.Destroy(s.Go); } catch { }
        Shots.Clear();
        Flying = 0;
    }

    private static float F(float a, float b) => a + (float)Rnd.NextDouble() * (b - a);

    private static Shot Build()
    {
        var shot = new Shot { Go = new GameObject("Atlas_FireworkShow") { layer = Layer } };
        shot.Halo = Spr(shot.Go, "Halo", out shot.HaloT);
        shot.Rocket = Spr(shot.Go, "Rocket", out shot.RocketT);
        shot.RocketT.localScale = Fast.V3(0.7f, 0.7f, 1f);
        for (int k = 0; k < Sparks; k++) shot.S[k] = Spr(shot.Go, "Spark", out shot.ST[k]);
        return shot;
    }

    private static SpriteRenderer Spr(GameObject parent, string name, out Transform t)
    {
        var go = new GameObject(name) { layer = Layer };
        t = go.transform;
        t.SetParent(parent.transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AtlasFireworks.Glow;
        return sr;
    }

    private static void Sound(string clip, Shot shot, float share)
    {
        if (shot.Vol <= 0f || AtlasFrame.Meeting) return;
        float near = 1f;
        if (AtlasFrame.Me != null)
        {
            float d = Fast.Dist(AtlasFrame.MePos, Fast.V2(shot.X, shot.Y));
            near = Mathf.Clamp01(1f - (d - HearFull) / (HearEnd - HearFull));
        }
        if (near > 0.02f) AtlasWeatherFx.Sfx(clip, shot.Vol * share * near);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void HudManager_Update_Postfix()
    {
        if (Flying == 0) return;
        try { Tick(AtlasFrame.Dt); }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/FireworkShow] {e.Message}"); Clear(); }
    }

    private static void Tick(float dt)
    {
        bool calm = CalmEffects.On;
        int flying = 0;
        foreach (var s in Shots)
        {
            if (!s.Busy) continue;
            if (!Fast.Alive(s.Go)) { s.Busy = false; continue; }                    // Szenenwechsel
            s.T += dt;
            if (s.T >= Life) { s.Busy = false; s.Go.SetActive(false); continue; }
            flying++;
            if (s.T < 0f)
            {
                float all = Mathf.Clamp(0.5f + s.Rise * 0.12f, 0.6f, 1.6f), u = 1f + s.T / all;   // 0 unten .. 1 oben
                s.RocketT.position = Fast.V3(s.X + s.Drift * (1f - u) + Mathf.Sin(u * 9f) * 0.05f, s.Y - s.Rise * (1f - u) * (1f - u), s.Z);
                continue;
            }
            if (!s.Popped)
            {
                s.Popped = true;
                s.Rocket.color = Fast.Clear;
                s.HaloT.position = Fast.V3(s.X, s.Y, s.Z);
                s.HaloT.localScale = Fast.V3(s.Size * 7f, s.Size * 7f, 1f);
                Sound("pop", s, 1f);
            }
            float t = s.T, life = t / Life, a = Mathf.Clamp01(1.2f - life * 1.2f), drop = 0.35f * t * t;
            float q = 1f - Mathf.Min(1f, t / 0.9f), r = s.Size * (1f - q * q);
            float sz = (0.55f + 0.35f * Mathf.Min(s.Size, 2.5f)) * (1.2f - life * 0.6f);
            for (int k = 0; k < Sparks; k++)
            {
                s.ST[k].position = Fast.V3(s.X + s.VX[k] * r, s.Y + s.VY[k] * r - drop, s.Z);
                s.ST[k].localScale = Fast.V3(sz, sz, 1f);
                float tw = calm ? 0.8f : 0.75f + 0.25f * Mathf.Sin(t * 30f + k);     // funkeln
                s.S[k].color = Fast.Rgba(s.Col.r, s.Col.g, s.Col.b, a * tw);
            }
            if (!calm)
            {
                float ha = Mathf.Clamp01(1f - t / 1.4f);
                s.Halo.color = Fast.Rgba(s.Col.r, s.Col.g, s.Col.b, 0.28f * ha * ha);
            }
        }
        Flying = flying;
    }
}
