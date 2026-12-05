// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasWorldFx - die Welt-Effekte der sichtbaren Tasks (Visual Tasks) auf den Atlas-Karten.
//
// Die eigenen Minispiele rufen wie die Vanilla-Minispiele PlayerControl.RpcPlayAnimation(TaskType).
// Das laeuft bei ALLEN Spielern ueber PlayerControl.PlayAnimation; die Skeld-Objekte, die dort
// sonst animiert wuerden (Waffen, Schildlichter, Muellschacht), gibt es auf den Atlas-Karten nicht
// mehr. Deshalb haengt hier ein Postfix, der am passenden Ort der Karte einen eigenen Effekt zeigt
// (Ort = die Konsole des Raums, zu dem der Skeld-Effekt gehoert: Weapons, Shields, Storage).
// Damit bleibt die Beweiskraft der Visual Tasks erhalten.
//
// Effekte je Karte (B6, 04.12.): AtlasMapDef.TaskFx (Kartendatei "taskFx") beschreibt einen Effekt als Daten
// (flash, puff, burst, lamps mit eigener Grafik). Ein Eintrag gilt auch auf Karten ohne BuiltInEffects und ersetzt
// den eingebauten Effekt von Museum, Wald und Park.

using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Unity.IL2CPP.Utils;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasWorldFx
{
    private const string LogPrefix = "[Atlas/Fx]";
    private static readonly List<GameObject> Persistent = new();
    private static int _lanterns;

    /// <summary>Clear Asteroids sendet pro Treffer: derselbe Task-Typ zeigt hoechstens so oft einen neuen Effekt.</summary>
    private const float MinGap = 0.25f;
    private static readonly Dictionary<TaskTypes, float> LastPlay = new();
    private static readonly Dictionary<TaskTypes, LampRun> LampRuns = new();
    private static readonly HashSet<string> Warned = new();

    private const float LampStagger = 0.15f, LampFadeIn = 0.25f, LampFadeOut = 0.4f;

    private sealed class LampRun
    {
        public readonly List<SpriteRenderer> Srs = new();
        public float Start, End;
        public bool Alive { get { foreach (var s in Srs) if (s != null) return true; return false; } }
    }

    /// <summary>Ergebnis eines Effekts (fuer den Selbsttest).</summary>
    internal struct FxResult
    {
        public bool Ok;
        public string Kind, Fail;
        public Vector2 At;
        public int Sprites;
        public float Duration;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.PlayAnimation))]
    internal static void PlayerControl_PlayAnimation_Postfix(PlayerControl __instance, byte __0)
    {
        if (!AtlasMuseumBuilder.Active || ShipStatus.Instance == null) return;
        try
        {
            if (!VisualTasksOn()) return;
            // Der Spieler steht an der Konsole, die er gerade bedient: dort gehoert der Effekt hin.
            try { if (__instance != null) _actor = __instance.GetTruePosition(); } catch { _actor = null; }
            Play((TaskTypes)__0);
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} {__0}: {e.Message}"); }
        finally { _actor = null; }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.OnDestroy))]
    internal static void ShipStatus_OnDestroy_Postfix()
    {
        // Die Sprites haengen unter dem ShipStatus und die Coroutinen laufen auf ihm: beides endet mit ihm.
        Persistent.Clear();
        _lanterns = 0;
        LastPlay.Clear();
        LampRuns.Clear();
        _dPhase = 0;
    }

    /// <summary>Hat die aktive Karte fuer diesen Task-Typ einen Effekt (eigener Eintrag oder eingebaut)?</summary>
    internal static bool HasEffect(TaskTypes type)
    {
        var d = AtlasMuseumBuilder.D;
        if (d == null) return false;
        if (d.TaskFx != null && d.TaskFx.TryGetValue(type, out var fx) && fx != null) return true;
        return d.BuiltInEffects && MatchKit.HasVisual(type);
    }

    /// <summary>Den Effekt dieses Task-Typs lokal zeigen (Postfix und Selbsttest). Die Einstellung Visual Tasks prueft der Aufrufer.</summary>
    internal static FxResult Play(TaskTypes type)
    {
        if (!AtlasMuseumBuilder.Active || ShipStatus.Instance == null) return new FxResult { Fail = "no Atlas map built" };
        var d = AtlasMuseumBuilder.D;
        if (d.TaskFx != null && d.TaskFx.TryGetValue(type, out var fx) && fx != null) return PlayData(type, fx, d.Key);
        if (!d.BuiltInEffects) return new FxResult { Fail = "no effect on this map" };     // Karten anderer Plugins ohne "taskFx"
        return PlayBuiltIn(type, d.Key);
    }

    private static bool VisualTasksOn()
    {
        try { return GameOptionsManager.Instance.CurrentGameOptions.GetBool(AmongUs.GameOptions.BoolOptionNames.VisualTasks); }
        catch { return true; }
    }

    private static void WarnOnce(string key, string msg)
    {
        if (Warned.Add(key)) AtlasPlugin.Logger.LogWarning($"{LogPrefix} {msg}");
    }

    /// <summary>Raum des Skeld-Effekts zu diesem Task.</summary>
    private static SystemTypes RoomOf(TaskTypes type) => type switch
    {
        TaskTypes.ClearAsteroids => SystemTypes.Weapons,
        TaskTypes.PrimeShields => SystemTypes.Shields,
        TaskTypes.EmptyGarbage => SystemTypes.Storage,
        _ => SystemTypes.Hallway,
    };

    /// <summary>Position der Konsole fuer diesen Task in diesem Raum (die umgezogene Skeld-Konsole).</summary>
    private static bool Find(SystemTypes room, TaskTypes type, out Vector2 pos) => Find(room, type, out pos, out _);

    /// <summary>Standort des Spielers, dessen Animation gerade laeuft (nur waehrend des Postfix gesetzt). Seit die
    /// Konsolen umgezogen sind, sagt der Skeld-Raum nicht mehr sicher, welche von mehreren Konsolen gemeint ist.</summary>
    private static Vector2? _actor;

    private static bool Find(SystemTypes room, TaskTypes type, out Vector2 pos, out Console console)
    {
        pos = default;
        console = null;
        Console best = null;
        float bestDist = float.MaxValue;
        int bestStep = -1;
        foreach (var c in ShipStatus.Instance.AllConsoles)
        {
            if (c == null) continue;
            if (c.transform.position.y < -200f) continue;          // geparkte Konsole (Karte nutzt sie nicht)
            // Mehrschrittige Tasks (Empty Garbage) stehen nicht in TaskTypes, sondern mit ihrem Schritt in ValidTasks
            int step = -1;
            if (c.TaskTypes != null) foreach (var t in c.TaskTypes) if (t == type) step = 0;
            if (c.ValidTasks != null)
                foreach (var set in c.ValidTasks)
                    if (set != null && set.taskType == type) step = Math.Max(step, set.taskStep != null ? set.taskStep.max : 0);
            if (step < 0) continue;
            if (_actor.HasValue)
            {
                float dist = Vector2.Distance(_actor.Value, c.transform.position);
                if (dist < bestDist) { bestDist = dist; best = c; }
                continue;
            }
            // ohne Spieler (Selbsttest): die Konsole des letzten Schritts, dort spielt das Spiel die Animation
            if (best == null || step > bestStep || (step == bestStep && c.Room == room && best.Room != room)) { best = c; bestStep = step; }
        }
        if (best == null) return false;
        pos = best.transform.position;
        console = best;
        return true;
    }

    private static SpriteRenderer WorldSprite(string file, Vector2 p, float scale, Color c) =>
        WorldSprite(AtlasAssets.TaskSprite(file, 100f, new Vector2(0.5f, 0.5f)), p, scale, c);

    private static SpriteRenderer WorldSprite(Sprite sprite, Vector2 p, float scale, Color c)
    {
        var go = new GameObject("Atlas_Fx") { layer = 11 };
        go.transform.SetParent(ShipStatus.Instance.transform, true);
        go.transform.position = new Vector3(p.x, p.y, (p.y + 0.36f) / 1000f - 0.002f);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = c;
        return sr;
    }

    // ------------------------------------------------------------------ Effekte als Daten (AtlasMapDef.TaskFx)

    private static FxResult PlayData(TaskTypes type, AtlasTaskFx fx, string map)
    {
        string kind = (fx.Kind ?? "").Trim().ToLowerInvariant();
        var r = new FxResult { Kind = kind };
        if (Array.IndexOf(AtlasTaskFx.Kinds, kind) < 0)
        {
            WarnOnce($"kind|{map}|{type}", $"{map}: unknown effect kind '{fx.Kind}' for {type}, nothing shown");
            r.Fail = $"unknown kind '{fx.Kind}'";
            return r;
        }
        if (!Find(RoomOf(type), type, out var con))
        {
            WarnOnce($"console|{map}|{type}", $"{map}: no console for {type}, effect not shown");
            r.Fail = "no console for the task on this map";
            return r;
        }
        Sprite sprite = null;
        if (!string.IsNullOrEmpty(fx.Art))
        {
            try { sprite = AtlasAssets.TaskSprite(fx.Art, 100f, new Vector2(0.5f, 0.5f)); }
            catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} {map}: art '{fx.Art}': {e.Message}"); }
        }
        if (sprite == null)
        {
            WarnOnce($"art|{map}|{fx.Art}", $"{map}: effect art '{fx.Art}' for {type} not found, effect not shown");
            r.Fail = $"art '{fx.Art}' not found";
            return r;
        }
        float now = Time.time;
        if (LastPlay.TryGetValue(type, out var last) && now - last < MinGap && now >= last) { r.Fail = "throttled"; return r; }
        LastPlay[type] = now;

        int n = Mathf.Clamp(fx.Count, 1, 32);
        float time = Mathf.Max(0.05f, fx.Time), scale = fx.Scale > 0f ? fx.Scale : 1f;
        Vector2 at = con + new Vector2(fx.Dx, fx.Dy);
        r.At = at;
        switch (kind)
        {
            case "flash":
            {
                var sr = WorldSprite(sprite, at, scale, fx.Color);
                ShipStatus.Instance.StartCoroutine(CoFade(sr, fx.Color, time, false));
                r.Sprites = 1; r.Duration = time;
                break;
            }
            case "puff":
            {
                var srs = new List<SpriteRenderer>();
                var delays = new float[n];
                for (int i = 0; i < n; i++)
                {
                    var off = i == 0 ? Vector2.zero
                        : new Vector2(UnityEngine.Random.Range(-0.3f, 0.3f) * fx.Spread, UnityEngine.Random.Range(-0.1f, 0.15f));
                    var sr = WorldSprite(sprite, at + off, scale, new Color(fx.Color.r, fx.Color.g, fx.Color.b, 0f));
                    srs.Add(sr);
                    delays[i] = i * 0.15f;
                }
                ShipStatus.Instance.StartCoroutine(CoPuffs(srs, delays, fx.Color, time));
                r.Sprites = n; r.Duration = time + delays[n - 1];
                break;
            }
            case "burst":
            {
                var srs = new List<SpriteRenderer>();
                var dirs = new Vector2[n];
                var phase = new float[n];
                for (int i = 0; i < n; i++)
                {
                    // Faecher von 30 bis 150 Grad (nach oben aussen), leicht gestreut
                    float deg = n == 1 ? 90f : Mathf.Lerp(30f, 150f, i / (float)(n - 1));
                    deg += UnityEngine.Random.Range(-8f, 8f);
                    float rad = deg * Mathf.Deg2Rad;
                    dirs[i] = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * UnityEngine.Random.Range(0.8f, 1.1f);
                    phase[i] = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    var sr = WorldSprite(sprite, at, scale, fx.Color);
                    sr.flipX = dirs[i].x < 0f;                         // die Grafik schaut nach rechts
                    srs.Add(sr);
                }
                ShipStatus.Instance.StartCoroutine(CoBurst(srs, dirs, phase, fx.Color, time, Mathf.Max(0.1f, fx.Spread)));
                r.Sprites = n; r.Duration = time;
                break;
            }
            case "lamps":
            {
                // laeuft schon: nicht doppelt, nur verlaengern
                if (LampRuns.TryGetValue(type, out var run) && run.Alive)
                {
                    run.End = Mathf.Max(run.End, now + time);
                    r.Sprites = run.Srs.Count; r.Duration = run.End + LampFadeOut - now;
                    r.Kind = "lamps (extended)";
                    break;
                }
                run = new LampRun { Start = now };
                for (int i = 0; i < n; i++)
                {
                    var p = at + new Vector2((i - (n - 1) * 0.5f) * fx.Spread, 0f);
                    run.Srs.Add(WorldSprite(sprite, p, scale, new Color(fx.Color.r, fx.Color.g, fx.Color.b, 0f)));
                }
                run.End = now + (n - 1) * LampStagger + LampFadeIn + time;
                LampRuns[type] = run;
                ShipStatus.Instance.StartCoroutine(CoLamps(type, run, fx.Color));
                r.Sprites = n; r.Duration = run.End + LampFadeOut - now;
                break;
            }
        }
        r.Ok = true;
        return r;
    }

    /// <summary>puff: jedes Sprite steigt nach seiner Verzoegerung wackelnd auf und blendet aus.</summary>
    private static IEnumerator CoPuffs(List<SpriteRenderer> srs, float[] delays, Color c, float time)
    {
        float t0 = Time.time;
        var p0 = new Vector3[srs.Count];
        for (int i = 0; i < srs.Count; i++) if (srs[i] != null) p0[i] = srs[i].transform.position;
        while (true)
        {
            float t = Time.time - t0;
            bool any = false;
            for (int i = 0; i < srs.Count; i++)
            {
                var sr = srs[i];
                if (sr == null) continue;
                float lt = t - delays[i], k = lt / time;
                if (k >= 1f) { Object.Destroy(sr.gameObject); srs[i] = null; continue; }
                any = true;
                if (k < 0f) continue;
                sr.color = new Color(c.r, c.g, c.b, c.a * (1f - k));
                sr.transform.position = p0[i] + new Vector3(Mathf.Sin(lt * 30f + i) * 0.05f, k * 0.6f, 0f);
            }
            if (!any) yield break;
            yield return null;
        }
    }

    /// <summary>burst: im Faecher nach oben aussen fliegen, quer zur Flugrichtung flattern, im letzten Drittel ausblenden.</summary>
    private static IEnumerator CoBurst(List<SpriteRenderer> srs, Vector2[] dirs, float[] phase, Color c, float time, float reach)
    {
        float t0 = Time.time;
        var p0 = new Vector3[srs.Count];
        for (int i = 0; i < srs.Count; i++) if (srs[i] != null) p0[i] = srs[i].transform.position;
        while (true)
        {
            float t = Time.time - t0, k = t / time;
            if (k >= 1f) break;
            float ease = 1f - (1f - k) * (1f - k);
            float a = c.a * (k < 2f / 3f ? 1f : Mathf.Clamp01((1f - k) * 3f));
            bool any = false;
            for (int i = 0; i < srs.Count; i++)
            {
                var sr = srs[i];
                if (sr == null) continue;
                any = true;
                var d = dirs[i];
                var perp = new Vector2(-d.y, d.x).normalized;
                Vector2 off = d * (reach * ease) + perp * (Mathf.Sin(t * 16f + phase[i]) * 0.08f);
                sr.transform.position = p0[i] + new Vector3(off.x, off.y, 0f);
                sr.color = new Color(c.r, c.g, c.b, a);
            }
            if (!any) yield break;
            yield return null;
        }
        foreach (var sr in srs) if (sr != null) Object.Destroy(sr.gameObject);
    }

    /// <summary>lamps: nacheinander einblenden, leicht flackern, bis run.End leuchten (verlaengerbar), dann ausblenden.</summary>
    private static IEnumerator CoLamps(TaskTypes type, LampRun run, Color c)
    {
        while (run.Alive)
        {
            float now = Time.time;
            if (now >= run.End + LampFadeOut) break;
            float fadeOut = 1f - Mathf.Clamp01((now - run.End) / LampFadeOut);
            for (int i = 0; i < run.Srs.Count; i++)
            {
                var sr = run.Srs[i];
                if (sr == null) continue;
                float fadeIn = Mathf.Clamp01((now - run.Start - i * LampStagger) / LampFadeIn);
                float flicker = 0.82f + 0.18f * Mathf.PerlinNoise(now * 7f, i * 3.1f);
                sr.color = new Color(c.r, c.g, c.b, c.a * fadeIn * fadeOut * flicker);
            }
            yield return null;
        }
        foreach (var sr in run.Srs) if (sr != null) Object.Destroy(sr.gameObject);
        if (LampRuns.TryGetValue(type, out var cur) && ReferenceEquals(cur, run)) LampRuns.Remove(type);
    }

    // ------------------------------------------------------------------ Eingebaute Effekte (Museum, Wald, Park)

    private static FxResult PlayBuiltIn(TaskTypes type, string key)
    {
        bool wald = key == "wald";
        bool park = key == "park";
        var r = new FxResult { Kind = "builtin" };
        switch (type)
        {
            case TaskTypes.ClearAsteroids when park:
                // Schiessbude: ein Treffer-Stern ueber dem Stand
                if (Find(SystemTypes.Weapons, type, out var wp))
                {
                    r.At = wp + new Vector2(UnityEngine.Random.Range(-0.4f, 0.4f), 0.9f);
                    Flash(r.At, "task_park_pop.png", Color.white, 0.8f, 0.45f);
                    r.Ok = true; r.Sprites = 1; r.Duration = 0.45f;
                }
                break;
            case TaskTypes.PrimeShields when park:
                if (Find(SystemTypes.Shields, type, out var sp))
                {
                    ShipStatus.Instance.StartCoroutine(CoSpotlights(sp));
                    r.Ok = true; r.At = sp; r.Sprites = 2; r.Duration = 2.8f;
                }
                break;
            case TaskTypes.EmptyGarbage when park:
                if (Find(SystemTypes.Storage, type, out var gp))
                {
                    r.At = gp + new Vector2(0f, 0.7f);
                    Flash(r.At, "task_park_puff.png", Color.white, 1.1f, 1.4f, rise: true);
                    r.Ok = true; r.Sprites = 1; r.Duration = 1.4f;
                }
                break;
            case TaskTypes.ClearAsteroids:
                if (Find(SystemTypes.Weapons, type, out var w))
                {
                    r.At = w + new Vector2(0f, 0.9f);
                    Flash(r.At, wald ? "task_lamp_on.png" : "task_torch.png",
                          wald ? new Color(1f, 0.3f, 0.3f) : new Color(1f, 0.95f, 0.8f), wald ? 0.6f : 1.4f, 0.35f);
                    r.Ok = true; r.Sprites = 1; r.Duration = 0.35f;
                }
                break;
            case TaskTypes.PrimeShields:
                if (!Find(SystemTypes.Shields, type, out var s)) break;
                r.Ok = true; r.At = s;
                if (wald) { r.Sprites = Lanterns(s); r.Duration = 0f; }
                else { ShipStatus.Instance.StartCoroutine(CoLaser(s)); r.Sprites = 8; r.Duration = 2.5f; }
                break;
            case TaskTypes.EmptyGarbage:
                if (Find(SystemTypes.Storage, type, out var g))
                {
                    r.At = g + new Vector2(0f, 0.7f);
                    Flash(r.At, "task_steam.png", wald ? new Color(0.55f, 0.42f, 0.28f) : new Color(0.75f, 0.72f, 0.66f), 1.2f, 1.4f, rise: true);
                    r.Ok = true; r.Sprites = 1; r.Duration = 1.4f;
                }
                break;
            default:
                r.Fail = "no effect for this task type";
                return r;
        }
        if (!r.Ok) r.Fail = "no console for the task on this map";
        return r;
    }

    private static void Flash(Vector2 p, string file, Color c, float scale, float time, bool rise = false)
    {
        var sr = WorldSprite(file, p, scale, c);
        ShipStatus.Instance.StartCoroutine(CoFade(sr, c, time, rise));
    }

    private static IEnumerator CoFade(SpriteRenderer sr, Color c, float time, bool rise)
    {
        float t = 0f;
        var p0 = sr.transform.position;
        while (t < time && sr != null)
        {
            t += Time.deltaTime;
            float k = t / time;
            sr.color = new Color(c.r, c.g, c.b, c.a * (1f - k));
            if (rise) sr.transform.position = p0 + new Vector3(Mathf.Sin(t * 30f) * 0.05f, k * 0.6f, 0f);
            yield return null;
        }
        if (sr != null) Object.Destroy(sr.gameObject);
    }

    /// <summary>Museum: das Laserraster der Tresorvitrine leuchtet rot auf.</summary>
    private static IEnumerator CoLaser(Vector2 p)
    {
        var bars = new List<SpriteRenderer>();
        for (int i = 0; i < 4; i++)
        {
            var b = WorldSprite("task_white.png", p + new Vector2(-0.6f + i * 0.4f, 0.7f), 1f, new Color(1f, 0.15f, 0.15f, 0.8f));
            b.transform.localScale = new Vector3(0.04f / 0.16f, 1.2f / 0.16f, 1f);
            bars.Add(b);
            var h = WorldSprite("task_white.png", p + new Vector2(0f, 0.2f + i * 0.3f), 1f, new Color(1f, 0.15f, 0.15f, 0.8f));
            h.transform.localScale = new Vector3(1.4f / 0.16f, 0.04f / 0.16f, 1f);
            bars.Add(h);
        }
        float t = 0f;
        while (t < 2.5f)
        {
            t += Time.deltaTime;
            float a = 0.5f + 0.4f * Mathf.Sin(t * 14f);
            foreach (var b in bars) if (b != null) b.color = new Color(1f, 0.15f, 0.15f, a * (1f - t / 2.5f));
            yield return null;
        }
        foreach (var b in bars) if (b != null) Object.Destroy(b.gameObject);
    }

    /// <summary>Park: zwei Scheinwerferkegel am Lichtturm schwenken kurz ueber den Himmel.</summary>
    private static IEnumerator CoSpotlights(Vector2 p)
    {
        var beams = new List<SpriteRenderer>();
        for (int i = 0; i < 2; i++)
        {
            var b = WorldSprite("task_park_beam.png", p + new Vector2(i == 0 ? -0.35f : 0.35f, 0.4f), 1f, new Color(1f, 0.95f, 0.75f, 0f));
            // Sprite-Pivot ist die Mitte: den Kegel um seinen Fuss drehen, deshalb ein Halter
            var holder = new GameObject("Atlas_FxBeam") { layer = 11 };
            holder.transform.SetParent(ShipStatus.Instance.transform, true);
            holder.transform.position = b.transform.position;
            b.transform.SetParent(holder.transform, true);
            b.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            beams.Add(b);
        }
        float t = 0f;
        while (t < 2.8f)
        {
            t += Time.deltaTime;
            float a = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((2.8f - t) * 1.5f) * 0.75f;
            for (int i = 0; i < beams.Count; i++)
            {
                if (beams[i] == null) continue;
                beams[i].color = new Color(1f, 0.95f, 0.75f, a);
                beams[i].transform.parent.localEulerAngles = new Vector3(0, 0, (i == 0 ? 1f : -1f) * (18f + 22f * Mathf.Sin(t * 2.2f + i)));
            }
            yield return null;
        }
        foreach (var b in beams) if (b != null) Object.Destroy(b.transform.parent.gameObject);
    }

    /// <summary>Wald: die Steglaternen glimmen auf und bleiben an (bis Rundenende). Liefert die Zahl der Laternen.</summary>
    private static int Lanterns(Vector2 p)
    {
        if (_lanterns > 0) return _lanterns;
        for (int i = 0; i < 3; i++)
        {
            var sr = WorldSprite("task_lantern_on.png", p + new Vector2(-0.9f + i * 0.9f, 0.9f), 0.45f, Color.white);
            Persistent.Add(sr.gameObject);
        }
        _lanterns = 3;
        return _lanterns;
    }

    // ------------------------------------------------------------------ Autotest (Diagnostics.TaskTest "fx")
    //
    // Je Visual-Task-Typ mit Effekt auf dieser Karte: neben die Konsole stellen, den Effekt lokal ausloesen (Play, kein
    // RPC), nach 0,4 s Foto "task_fx_<TaskTyp>_*.png", warten bis er vorbei ist.

    private static readonly TaskTypes[] DiagTypes = { TaskTypes.PrimeShields, TaskTypes.ClearAsteroids, TaskTypes.EmptyGarbage };
    private static int _dPhase, _dIndex, _dOk, _dFail;
    private static float _dAt;
    private static FxResult _dRes;

    internal static void DiagBegin()
    {
        _dPhase = 1; _dIndex = 0; _dOk = 0; _dFail = 0;
        _dAt = Time.time + 1.0f;
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: start on {AtlasMuseumBuilder.D?.Key ?? "none"} " +
                                   $"(builtInEffects {AtlasMuseumBuilder.D?.BuiltInEffects}, taskFx {AtlasMuseumBuilder.D?.TaskFx?.Count ?? 0}, visual tasks {VisualTasksOn()})");
    }

    /// <summary>true, wenn fertig.</summary>
    internal static bool DiagTick()
    {
        if (_dPhase == 0) return true;                       // Karte abgebaut (OnDestroy)
        if (Time.time < _dAt) return false;
        var lp = PlayerControl.LocalPlayer;
        try
        {
            if (!AtlasMuseumBuilder.Active || ShipStatus.Instance == null)
            {
                AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL no Atlas map built");
                _dFail++;
                return DiagEnd();
            }
            var type = DiagTypes[_dIndex];
            switch (_dPhase)
            {
                case 1:
                {
                    if (!HasEffect(type))
                    {
                        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: skip {type} (no effect on this map)");
                        return DiagNext();
                    }
                    if (!Find(RoomOf(type), type, out _, out var con))
                    {
                        // Hat die Karte den Task gar nicht (Konsole geparkt), ist das kein Fehler; gibt es ihn, fehlt etwas
                        if (MapHasTask(type))
                        {
                            AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL {type}: the map has the task, but no console was found");
                            _dFail++;
                        }
                        else AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: SKIP {type}: the map does not use this task");
                        return DiagNext();
                    }
                    Stand(con);
                    _dPhase = 2; _dAt = Time.time + 1.2f;                  // Kamera folgt
                    return false;
                }
                case 2:
                {
                    try { if (lp != null) lp.Visible = false; } catch { }   // fuers Foto: die Figur steht sonst davor
                    LastPlay.Remove(type);                                  // Sperre aus einem echten Treffer kurz davor
                    _dRes = Play(type);
                    if (!_dRes.Ok)
                    {
                        try { if (lp != null) lp.Visible = true; } catch { }
                        AtlasPlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL {type}: {_dRes.Fail}");
                        _dFail++;
                        return DiagNext();
                    }
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: OK {type} {_dRes.Kind} at ({_dRes.At.x:F2}, {_dRes.At.y:F2}), {_dRes.Sprites} sprite(s)");
                    _dOk++;
                    _dPhase = 3; _dAt = Time.time + 0.4f;
                    return false;
                }
                case 3:
                    AtlasTasks.Shot("fx", type.ToString());
                    _dPhase = 4; _dAt = Time.time + Mathf.Max(0.2f, _dRes.Duration - 0.4f) + 0.3f;
                    return false;
                case 4:
                    try { if (lp != null) lp.Visible = true; } catch { }
                    return DiagNext();
            }
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"{LogPrefix} diag: FAIL {e}");
            try { if (lp != null) lp.Visible = true; } catch { }
            _dFail++;
            return DiagEnd();
        }
        return false;
    }

    private static bool DiagNext()
    {
        _dIndex++;
        if (_dIndex >= DiagTypes.Length) return DiagEnd();
        _dPhase = 1; _dAt = Time.time + 0.5f;
        return false;
    }

    /// <summary>Steht der Task in einer der Aufgabenlisten der Karte UND gibt es eine nicht geparkte Konsole fuer ihn?</summary>
    private static bool MapHasTask(TaskTypes type)
    {
        var s = ShipStatus.Instance;
        bool listed = false;
        foreach (var list in new[] { s.CommonTasks, s.LongTasks, s.ShortTasks })
            if (list != null) foreach (var t in list) if (t != null && t.TaskType == type) listed = true;
        if (!listed) return false;
        foreach (var c in s.AllConsoles)
        {
            if (c == null || c.transform.position.y < -200f) continue;
            if (c.TaskTypes != null) foreach (var t in c.TaskTypes) if (t == type) return true;
            if (c.ValidTasks != null) foreach (var set in c.ValidTasks) if (set != null && set.taskType == type) return true;
        }
        return false;
    }

    private static bool DiagEnd()
    {
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag: done, {_dOk} effect(s), {_dFail} failed");
        _dPhase = 0;
        return true;
    }

    /// <summary>Neben die Konsole stellen, an eine freie Stelle mit Sicht auf sie (wie AtlasConsoleState).</summary>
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
