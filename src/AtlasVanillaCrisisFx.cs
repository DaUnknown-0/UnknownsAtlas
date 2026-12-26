// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasVanillaCrisisFx - sichtbare Welt-Effekte der Vanilla-Krisen (User 03.12.: "die visuellen Effekte fehlen noch").
// Bis dahin gab es nur Bildschirm-Schleier (Meteor-Blitz, Hitzeschimmer, Schnee, Taschenlampe, Kartenrauschen);
// Engine Failure hatte gar nichts, Turbulence nur Kamerawackeln. Jetzt passiert etwas IN der Welt:
//   Engine Failure  Rauch, Funken und flackerndes Duesenfeuer an beiden Triebwerken, Licht stottert schiffsweit
//   Meteor Shower   echte Meteore mit Feuerschweif schlagen um den Spieler ein, Brandkrater bleiben liegen
//   Blizzard        Frostrand am Bildschirm, Windboeen mit Schneeschlieren (draussen stark, drinnen schwach)
//   Lava Flood      Lavalachen an beiden Stationen wachsen mit dem Stoerwert, gluehende Risse und Funkenflug um den Spieler
//   Turbulence      Bild kippt hin und her, Stoesse mit Staub von der Decke
//   Blackout        Taschenlampe flackert, Funken am Sicherungskasten
//   Comms Chaos     Bildstoerungen mit Rauschen und wandernder Zeilenstoerung, Funken an der Funkkonsole
// Alles rein lokal und kosmetisch (kein RPC): jeder Client wuerfelt seine eigenen Funken. Grafik wird zur Laufzeit
// erzeugt (keine neuen Dateien im Asset-Repo noetig). Welt-Objekte auf Layer 11 (Layer 0 wird nicht gezeichnet).

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

internal static partial class AtlasVanillaCrisis
{
    // ------------------------------------------------------------------ Partikel

    private sealed class Part
    {
        public SpriteRenderer Sr;
        public Vector2 Pos, Vel;
        public float Born, Life, Size0, Size1, Rot, Spin, Grav, Drag, Flicker, Aspect = 1f;
        public Color C0, C1;
        public bool Ground, AlignToVel, Hold;            // Hold: bleibt bis zum Ende der Krise (Krater, Lachen)
        public float FadeIn;
        public Action<Part> OnDeath;
    }

    private const float ZAbove = -1.5f;                  // vor Spielern UND hohen Kartenteilen (Skeld-Triebwerke verdeckten -0,9)
    private const float ZScreen = -0.95f;               // bildschirmfeste Flaechen: hinter dem HUD (-1,55 lag ueber der Aufgabenliste)
    private const int MaxParts = 420;
    private static readonly List<Part> Parts = new();
    private static readonly Stack<SpriteRenderer> PartPool = new();
    private static GameObject _fxRoot;
    private static float _fxDiagAt, _fxNext0, _fxNext1, _fxNext2, _fxNext3, _kickUntil, _kickAmount, _flickerUntil;
    private static SpriteRenderer _scrA, _scrB;          // bildschirmfeste Flaechen in der Welt (folgen der Kamera)
    private static readonly List<Part> Pools = new();    // Lavalachen an den Stationen
    private static readonly List<Part> Craters = new();
    private static readonly System.Random FxRnd = new();

    private static float R(float a, float b) => a + (float)FxRnd.NextDouble() * (b - a);
    private static Vector2 RDir() { float a = R(0f, Mathf.PI * 2f); return Fast.V2(Mathf.Cos(a), Mathf.Sin(a)); }

    private static GameObject FxRoot()
    {
        if (_fxRoot != null) return _fxRoot;
        Parts.Clear(); PartPool.Clear(); Pools.Clear(); Craters.Clear();
        _scrA = _scrB = null;
        _fxRoot = new GameObject("Atlas_VCrisisFx") { layer = 11 };
        return _fxRoot;
    }

    private static Part Spawn(Sprite s, Vector2 pos, Vector2 vel, float life, float size0, float size1, Color c0, Color c1,
                              bool ground = false, float spin = 0f, float grav = 0f, float drag = 0f)
    {
        if (s == null) return null;
        if (Parts.Count >= MaxParts)
        {
            // die aeltesten fluechtigen Teilchen opfern, nie Krater/Lachen
            for (int i = 0; i < Parts.Count; i++) if (!Parts[i].Hold) { Recycle(Parts[i]); Parts.RemoveAt(i); break; }
            if (Parts.Count >= MaxParts) return null;
        }
        var root = FxRoot();
        SpriteRenderer sr = null;
        while (PartPool.Count > 0 && sr == null) sr = PartPool.Pop();
        if (sr == null)
        {
            var go = new GameObject("p") { layer = 11 };
            go.transform.SetParent(root.transform, false);
            sr = go.AddComponent<SpriteRenderer>();
        }
        sr.sprite = s;
        sr.gameObject.SetActive(true);
        var p = new Part
        {
            Sr = sr, Pos = pos, Vel = vel, Born = Time.time, Life = life, Size0 = size0, Size1 = size1, C0 = c0, C1 = c1,
            Ground = ground, Spin = spin, Grav = grav, Drag = drag, Rot = R(0f, 360f),
        };
        Parts.Add(p);
        Place(p, 0f);
        return p;
    }

    private static void Recycle(Part p)
    {
        if (p.Sr != null) { p.Sr.gameObject.SetActive(false); PartPool.Push(p.Sr); }
        p.Sr = null;
    }

    private static void Place(Part p, float k)
    {
        if (p.Sr == null) return;
        float size = Mathf.Lerp(p.Size0, p.Size1, k);
        var c = Color.Lerp(p.C0, p.C1, k);
        if (p.FadeIn > 0f) c.a *= Mathf.Clamp01((AtlasFrame.Now - p.Born) / p.FadeIn);
        if (p.Flicker > 0f) c.a *= 1f - p.Flicker * Fast.Noise(AtlasFrame.Now * 11f, p.Born * 3.7f);
        p.Sr.color = c;
        // Boden: z wie TORs Fallen (y/1000), von der Oberkante aus, damit Spieler darueber stehen
        float z = p.Ground ? (p.Pos.y + size * 0.4f) / 1000f + 0.002f : ZAbove;
        var t = p.Sr.transform;
        t.position = Fast.V3(p.Pos.x, p.Pos.y, z);
        t.localScale = Fast.V3(size * p.Aspect, size, 1f);
        float rot = p.AlignToVel && p.Vel.x * p.Vel.x + p.Vel.y * p.Vel.y > 1e-4f ? Mathf.Atan2(p.Vel.y, p.Vel.x) * Mathf.Rad2Deg : p.Rot;
        t.rotation = Fast.RotZ(rot);
    }

    private static void PartsTick(float dt)
    {
        float now = AtlasFrame.Now;
        for (int i = Parts.Count - 1; i >= 0; i--)
        {
            var p = Parts[i];
            if (!Fast.Alive(p.Sr)) { Parts.RemoveAt(i); continue; }
            float k = p.Hold ? Mathf.Min(1f, (now - p.Born) / Mathf.Max(0.01f, p.Life)) : (now - p.Born) / Mathf.Max(0.01f, p.Life);
            if (!p.Hold && k >= 1f)
            {
                var cb = p.OnDeath; var at = p.Pos;
                Recycle(p); Parts.RemoveAt(i);
                if (cb != null) { p.Pos = at; try { cb(p); } catch { } }
                continue;
            }
            p.Vel.y -= p.Grav * dt;
            if (p.Drag > 0f) { float keep = Mathf.Max(0f, 1f - p.Drag * dt); p.Vel.x *= keep; p.Vel.y *= keep; }
            p.Pos.x += p.Vel.x * dt; p.Pos.y += p.Vel.y * dt;
            p.Rot += p.Spin * dt;
            Place(p, k);
        }
    }

    /// <summary>Alles weg (Krisenende, Rundenende). Kamera wieder gerade.</summary>
    private static void WorldFxClear()
    {
        if (_fxRoot != null) Object.Destroy(_fxRoot);
        _fxRoot = null;
        Parts.Clear(); PartPool.Clear(); Pools.Clear(); Craters.Clear();
        _scrA = _scrB = null;
        _fxNext0 = _fxNext1 = _fxNext2 = _fxNext3 = _kickUntil = _kickAmount = _flickerUntil = 0f;
        SetRoll(0f);
        if (_darkFlick != null) Object.Destroy(_darkFlick.gameObject);
        _darkFlick = null;
    }

    // ------------------------------------------------------------------ Bildschirmfeste Flaechen in der Welt
    // Liegen knapp vor den Spielern (z -0,95), also HINTER Knoepfen und Aufgabenliste, und folgen der Kamera.

    private static SpriteRenderer ScreenQuad(ref SpriteRenderer slot, string name, Sprite s)
    {
        if (slot != null) return slot;
        var go = new GameObject(name) { layer = 11 };
        go.transform.SetParent(FxRoot().transform, false);
        slot = go.AddComponent<SpriteRenderer>();
        slot.sprite = s;
        return slot;
    }

    private static void FitToScreen(SpriteRenderer sr, float margin, Vector2 offset = default)
    {
        var cam = Camera.main;
        if (sr == null || cam == null || sr.sprite == null) return;
        float h = cam.orthographicSize * 2f * margin, w = h * cam.aspect;
        var b = sr.sprite.bounds.size;
        var cp = cam.transform.position;
        sr.transform.position = Fast.V3(cp.x + offset.x, cp.y + offset.y, ZScreen);
        sr.transform.rotation = Quaternion.identity;
        sr.transform.localScale = Fast.V3(w / Mathf.Max(0.01f, b.x), h / Mathf.Max(0.01f, b.y), 1f);
    }

    private static Vector2 CamPos()
    {
        var cam = Camera.main;
        return cam != null ? (Vector2)cam.transform.position : Fast.Zero2;
    }

    private static Vector2 LocalPos()
    {
        var lp = PlayerControl.LocalPlayer;
        return lp != null ? (Vector2)lp.transform.position : CamPos();
    }

    private static void SetRoll(float deg)
    {
        try
        {
            var cam = Camera.main;
            if (cam != null) cam.transform.localRotation = Fast.RotZ(CalmEffects.On ? 0f : deg);
        }
        catch { }
    }

    /// <summary>Kurzer harter Stoss (Einschlag, Luftloch): verstaerkt das Kamerarattern fuer einen Moment.</summary>
    private static void Kick(float amount, float seconds)
    {
        _kickAmount = Mathf.Max(amount, Time.time < _kickUntil ? _kickAmount : 0f);
        _kickUntil = Time.time + seconds;
    }

    // ------------------------------------------------------------------ Takt je Krise

    private static void WorldFxTick(Def d, bool meeting)
    {
        float dt = Time.deltaTime, t = Time.time;
        var root = FxRoot();
        if (root.activeSelf == meeting) root.SetActive(!meeting);
        if (meeting) { SetRoll(0f); return; }
        float lv = Mathf.Clamp01(Level / 100f);
        switch (d.Fx)
        {
            case "engine": EngineFx(d, t, lv); break;
            case "meteor": MeteorFx(t, lv); break;
            case "blizzard": BlizzardFx(t); break;
            case "lava": LavaFx(d, t, lv); break;
            case "turbulence": TurbulenceFx(t, lv); break;
            case "flashlight": BlackoutFx(d, t); break;
            case "comms": CommsFx(d, t); break;
        }
        PartsTick(dt);
        if (DiagOn && t >= _fxDiagAt) { _fxDiagAt = t + 4f; AtlasPlugin.Logger.LogInfo($"{LogPrefix} fx: {Parts.Count} parts, roll {(Camera.main != null ? Camera.main.transform.localEulerAngles.z : 0f):F1}"); }
        if (t < _kickUntil) SetShake(Mathf.Max(_kickAmount * ((_kickUntil - t) / 0.4f + 0.3f), d.Shake));
    }

    private static void Sparks(Vector2 at, int n, float speed, Color hot, float grav = 7f, float size = 0.32f)
    {
        var s = StreakSprite();
        for (int i = 0; i < n; i++)
        {
            var p = Spawn(s, at, RDir() * R(speed * 0.5f, speed) + Vector2.up * R(0.5f, 2f), R(0.3f, 0.6f), size, size * 0.4f,
                          hot, Fast.Rgba(1f, 0.25f, 0.05f, 0f), grav: grav, drag: 1.5f);
            if (p != null) { p.AlignToVel = true; p.Aspect = 2.6f; }
        }
    }

    private static void Smoke(Vector2 at, Vector2 vel, float life, float s0, float s1, float dark, float alpha)
    {
        var p = Spawn(SmokeSprite(FxRnd.Next(3)), at, vel, life, s0, s1,
                      Fast.Rgba(dark, dark, dark * 1.05f, alpha), Fast.Rgba(dark + 0.15f, dark + 0.15f, dark + 0.17f, 0f),
                      spin: R(-30f, 30f), drag: 0.4f);
        if (p != null) p.FadeIn = 0.15f;
    }

    // ---- Engine Failure: beide Triebwerke qualmen, spucken Funken, die Duese flackert; dazu stottert das Licht
    private static void EngineFx(Def d, float t, float lv)
    {
        var st = St(d);
        foreach (var s in st)
        {
            var nozzle = s + Fast.V2(-0.7f, 0.6f);
            if (FxRnd.NextDouble() < Time.deltaTime * (8f + 12f * lv))
                // Rauch quillt an der sichtbaren Unterkante des Triebwerks heraus (Station + 0,5) und zieht nach oben
                // links ab; grau statt schwarz, sonst geht er vor dem dunkelroten Triebwerk unter (Test 03.12.)
                Smoke(s + Fast.V2(R(-0.9f, 0.9f), R(0.3f, 0.7f)), Fast.V2(R(-0.8f, -0.2f), R(0.3f, 0.8f)),
                      R(2.4f, 3.6f), R(0.7f, 1.0f), R(2.6f, 3.6f), R(0.32f, 0.48f), 0.85f);
            if (FxRnd.NextDouble() < Time.deltaTime * (0.8f + 1.6f * lv))
            {
                Sparks(nozzle + Fast.V2(R(-0.3f, 0.3f), R(-0.3f, 0.3f)), FxRnd.Next(6, 12), 5f, Fast.Rgba(1f, 0.9f, 0.45f, 1f));
                if (Fast.Dist(LocalPos(), nozzle) < 6f) AtlasWeatherFx.Sfx("pop", 0.25f);
            }
            if (FxRnd.NextDouble() < Time.deltaTime * 6f)
            {
                // Feuerzungen aus der Duese, nach links (Triebwerke der Skeld zeigen nach links)
                var p = Spawn(SoftSprite(), nozzle + Fast.V2(R(-0.2f, 0.1f), R(-0.25f, 0.25f)), Fast.V2(R(-2.6f, -1.4f), R(-0.2f, 0.3f)),
                              R(0.25f, 0.45f), R(0.6f, 0.9f), 0.15f, Fast.Rgba(1f, 0.6f, 0.15f, 0.85f), Fast.Rgba(0.9f, 0.15f, 0.02f, 0f));
                if (p != null) p.Flicker = 0.5f;
            }
        }
        // Licht stottert: kurze dunkle Aussetzer, haeufiger mit steigendem Stoerwert
        var dim = ScreenQuad(ref _scrA, "Atlas_VCrisisDim", SolidSprite());
        if (t >= _fxNext0)
        {
            _fxNext0 = t + R(1.6f, 4.5f) * (1.3f - lv * 0.6f);
            _flickerUntil = t + R(0.12f, 0.35f);
        }
        float a = t < _flickerUntil && !CalmEffects.On ? (Mathf.Repeat(t * 23f, 1f) < 0.55f ? 0.55f : 0.2f) * (0.6f + 0.4f * lv) : 0f;
        dim.color = Fast.Rgba(0.02f, 0.01f, 0f, a);
        dim.gameObject.SetActive(a > 0.001f);
        FitToScreen(dim, 1.3f);
    }

    // ---- Meteor Shower: Meteore fliegen von oben rechts ein und schlagen um den Spieler ein
    private static void MeteorFx(float t, float lv)
    {
        if (t >= _fxNext0)
        {
            _fxNext0 = t + R(0.9f, 2.4f) * (1.25f - lv * 0.5f);
            var target = LocalPos() + Fast.V2(R(-4.8f, 4.8f), R(-2.6f, 2.6f));
            float flight = R(0.5f, 0.75f);
            var from = target + Fast.V2(R(5f, 8f), R(6f, 8f));
            float size = R(0.35f, 0.6f);
            var m = Spawn(RockSprite(), from, (target - from) / flight, flight, size, size * 0.85f, Fast.White, Fast.White, spin: R(-400f, 400f));
            if (m != null) m.OnDeath = p => Impact(p.Pos, size);
            _meteors.Add(m);
        }
        // Feuerschweif: an jedem fliegenden Meteor Flammen und Rauch zuruecklassen
        for (int i = _meteors.Count - 1; i >= 0; i--)
        {
            var m = _meteors[i];
            if (m == null || m.Sr == null) { _meteors.RemoveAt(i); continue; }
            var fl = Spawn(SoftSprite(), m.Pos + RDir() * 0.08f, -m.Vel * 0.05f, R(0.2f, 0.35f), m.Size0 * 1.5f, 0.1f,
                           Fast.Rgba(1f, 0.75f, 0.3f, 0.9f), Fast.Rgba(1f, 0.2f, 0.02f, 0f));
            if (fl != null) fl.Flicker = 0.3f;
            if (FxRnd.NextDouble() < 0.5) Smoke(m.Pos, -m.Vel * 0.03f + RDir() * 0.2f, R(0.8f, 1.3f), 0.3f, 1.0f, 0.22f, 0.55f);
        }
    }

    private static readonly List<Part> _meteors = new();

    private static void Impact(Vector2 at, float size)
    {
        if (_fxRoot == null) return;
        var cr = Spawn(ScorchSprite(FxRnd.Next(2)), at, Fast.Zero2, 0.25f, size * 2.6f, size * 3.4f, Fast.White, Fast.White, ground: true);
        if (cr != null)
        {
            cr.Hold = true; cr.FadeIn = 0.1f;
            Craters.Add(cr);
            if (Craters.Count > 24)
            {
                // aeltesten Krater ausblenden statt hart entfernen
                var old = Craters[0]; Craters.RemoveAt(0);
                old.Hold = false; old.Life = 1.5f; old.Born = Time.time; old.FadeIn = 0f;
                old.Size0 = old.Size1; old.C0 = Fast.White; old.C1 = Fast.Rgba(1f, 1f, 1f, 0f);
            }
        }
        Sparks(at, 16, 7f, Fast.Rgba(1f, 0.92f, 0.55f, 1f), size: 0.38f);
        for (int i = 0; i < 6; i++) Smoke(at + RDir() * 0.3f, RDir() * R(0.4f, 1.2f) + Vector2.up * 0.4f, R(1.2f, 2.2f), 0.5f, 1.8f, 0.2f, 0.75f);
        Spawn(SoftSprite(), at, Fast.Zero2, 0.4f, size * 5f, size * 7f, Fast.Rgba(1f, 0.85f, 0.5f, CalmEffects.On ? 0.3f : 0.95f), Fast.Rgba(1f, 0.4f, 0.05f, 0f));
        // Lichtblitz und Donner wie bisher, jetzt an der Einschlagstelle
        _impactUntil = Time.time + 0.35f;
        _burstAt = at - CamPos();
        float dist = Fast.Dist(LocalPos(), at);
        AtlasWeatherFx.Sfx("boom", Mathf.Lerp(0.6f, 0.25f, dist / 6f));
        Kick(Mathf.Lerp(0.16f, 0.05f, dist / 6f), 0.4f);
    }

    // ---- Blizzard: Frostrand am Bildschirm, Windboeen mit Schneeschlieren
    private static void BlizzardFx(float t)
    {
        bool outside = BlizzardOutside();
        float k = outside ? 1f : 0.3f;
        var frost = ScreenQuad(ref _scrA, "Atlas_VCrisisFrost", VignetteSprite());
        // Rand atmet langsam, bei Boeen dichter
        if (t >= _fxNext0) { _fxNext0 = t + R(3f, 7f); _flickerUntil = t + 2.4f; }
        float gust = t < _flickerUntil ? Mathf.Sin(Mathf.PI * (1f - (_flickerUntil - t) / 2.4f)) : 0f;
        frost.color = Fast.Rgba(0.86f, 0.94f, 1f, (0.55f + 0.25f * gust) * k);
        FitToScreen(frost, 1.12f);
        float rate = (outside ? 40f : 6f) * (1f + 1.5f * gust);
        var me = CamPos();
        var cam = Camera.main;
        float hw = cam != null ? cam.orthographicSize * cam.aspect + 1f : 7f, hh = cam != null ? cam.orthographicSize + 0.5f : 4f;
        int n = Mathf.FloorToInt(rate * Time.deltaTime + (float)FxRnd.NextDouble());
        for (int i = 0; i < n; i++)
        {
            var p = Spawn(StreakSprite(), me + Fast.V2(R(-hw, hw + 3f), R(-hh, hh)), Fast.V2(R(-14f, -9f), R(-3.5f, -1.5f)),
                          R(0.3f, 0.6f), R(0.35f, 0.7f), R(0.35f, 0.7f), Fast.Rgba(1f, 1f, 1f, R(0.25f, 0.5f) * k), Fast.Rgba(1f, 1f, 1f, 0f));
            if (p != null) { p.AlignToVel = true; p.Aspect = 3.2f; }
        }
    }

    // ---- Lava Flood: Lachen an den Stationen (wachsen mit dem Stoerwert), Risse und Funkenflug um den Spieler
    private static void LavaFx(Def d, float t, float lv)
    {
        if (Pools.Count == 0)
        {
            var st = St(d);
            foreach (var s in st)
                for (int i = 0; i < 2; i++)
                {
                    // seitlich unter der Station, nie auf der Konsole selbst
                    var p = Spawn(LavaSprite(i), s + Fast.V2((i == 0 ? -1f : 1f) * R(1.4f, 2.2f), R(-1.6f, -0.9f)), Fast.Zero2, 0.6f, 1f, 1f, Fast.White, Fast.White, ground: true);
                    if (p == null) continue;
                    p.Hold = true; p.FadeIn = 1f;
                    Pools.Add(p);
                }
        }
        for (int i = 0; i < Pools.Count; i++)
        {
            var p = Pools[i];
            if (p.Sr == null) continue;
            float s = (0.6f + 1.2f * lv) * (0.85f + 0.2f * (i % 2)) * (1f + 0.04f * Mathf.Sin(t * 1.3f + i));
            p.Size0 = p.Size1 = s;
            float glow = 0.85f + 0.15f * Mathf.Sin(t * 2.2f + i * 1.7f);
            p.C0 = p.C1 = Fast.Rgba(glow, glow, glow, 1f);
            if (FxRnd.NextDouble() < Time.deltaTime * 2f) Ember(p.Pos + RDir() * s * 0.3f);
        }
        // neue gluehende Risse in Spielernaehe
        if (t >= _fxNext0)
        {
            _fxNext0 = t + R(1.8f, 4f) * (1.3f - lv * 0.6f);
            var at = LocalPos() + Fast.V2(R(-4.5f, 4.5f), R(-2.6f, 2.6f));
            var c = Spawn(CrackSprite(FxRnd.Next(3)), at, Fast.Zero2, R(7f, 11f), R(1.2f, 1.8f), R(2.0f, 2.8f),
                          Fast.White, Fast.Rgba(1f, 0.6f, 0.4f, 0f), ground: true);
            if (c != null) c.FadeIn = 0.8f;
            Smoke(at, Vector2.up * 0.6f, 1.6f, 0.4f, 1.4f, 0.3f, 0.45f);
        }
        // Funkenflug ueberall im Bild
        var me = CamPos();
        if (FxRnd.NextDouble() < Time.deltaTime * (10f + 14f * lv)) Ember(me + Fast.V2(R(-6.5f, 6.5f), R(-4f, 3f)));
    }

    private static void Ember(Vector2 at)
    {
        var p = Spawn(SoftSprite(), at, Fast.V2(R(-0.4f, 0.4f), R(0.6f, 1.4f)), R(1.4f, 2.6f), R(0.12f, 0.2f), 0.04f,
                      Fast.Rgba(1f, R(0.55f, 0.85f), 0.2f, 1f), Fast.Rgba(1f, 0.2f, 0f, 0f));
        if (p != null) p.Flicker = 0.6f;
    }

    // ---- Turbulence: Bild kippt, Luftloecher mit Staub von der Decke
    private static void TurbulenceFx(float t, float lv)
    {
        float amp = 1.4f + 1.8f * lv;
        float roll = amp * (0.7f * Mathf.Sin(t * 0.85f) + 0.6f * (Mathf.PerlinNoise(t * 0.5f, 7.3f) - 0.5f));
        if (t < _flickerUntil) roll += 1.6f * Mathf.Sin((t - (_flickerUntil - 0.6f)) * 18f) * ((_flickerUntil - t) / 0.6f);
        SetRoll(roll);
        if (t >= _fxNext0)
        {
            // Luftloch: harter Ruck, Staub und kleine Brocken fallen von oben ins Bild, Knarzen
            _fxNext0 = t + R(3.5f, 7.5f) * (1.3f - lv * 0.5f);
            _flickerUntil = t + 0.6f;
            Kick(0.14f + 0.1f * lv, 0.5f);
            AtlasWeatherFx.Sfx("creak", 0.5f);
            var me = CamPos();
            var cam = Camera.main;
            float hw = cam != null ? cam.orthographicSize * cam.aspect : 6f, top = cam != null ? cam.orthographicSize : 3f;
            for (int i = 0; i < 26; i++)
            {
                var at = me + Fast.V2(R(-hw, hw), top + R(-0.5f, 0.8f));
                var p = Spawn(SoftSprite(), at, Fast.V2(R(-0.5f, 0.5f), R(-1f, 0f)), R(1.2f, 2f), R(0.06f, 0.14f), R(0.06f, 0.14f),
                              Fast.Rgba(0.75f, 0.68f, 0.55f, 0.95f), Fast.Rgba(0.6f, 0.55f, 0.45f, 0f), grav: R(3f, 6f));
                if (p != null && i % 4 == 0) { p.Sr.sprite = RockSprite(); p.C0 = p.C1 = Fast.Rgba(0.55f, 0.5f, 0.45f, 1f); p.Spin = R(-300f, 300f); }
            }
            for (int i = 0; i < 4; i++) Smoke(me + Fast.V2(R(-hw, hw), top - R(0f, 0.6f)), Fast.V2(R(-0.3f, 0.3f), -0.6f), 2.2f, 0.8f, 2.4f, 0.65f, 0.35f);
        }
        // Schwebstaub treibt mit der Schraeglage
        if (FxRnd.NextDouble() < Time.deltaTime * 14f)
        {
            var p = Spawn(SoftSprite(), CamPos() + Fast.V2(R(-7f, 7f), R(-4f, 4f)), Fast.V2(-roll * 0.35f, R(-0.15f, 0.1f)), R(2f, 3.5f),
                          0.07f, 0.07f, Fast.Rgba(0.9f, 0.85f, 0.75f, 0.5f), Fast.Rgba(0.9f, 0.85f, 0.75f, 0f));
            if (p != null) p.FadeIn = 0.6f;
        }
    }

    // ---- Blackout: Taschenlampe flackert, Funken am Sicherungskasten
    private static SpriteRenderer _darkFlick;

    private static void BlackoutFx(Def d, float t)
    {
        var st = St(d);
        if (st.Length > 0 && t >= _fxNext1)
        {
            _fxNext1 = t + R(0.7f, 2f);
            Sparks(st[0] + Fast.V2(R(-0.3f, 0.3f), R(0.2f, 0.8f)), FxRnd.Next(5, 11), 4f, Fast.Rgba(0.75f, 0.9f, 1f, 1f));
            Spawn(SoftSprite(), st[0] + Fast.V2(0f, 0.5f), Fast.Zero2, 0.15f, 1.6f, 2f, Fast.Rgba(0.8f, 0.9f, 1f, 0.8f), Fast.Rgba(0.6f, 0.8f, 1f, 0f));
        }
        if (_dark == null || !_dark.gameObject.activeSelf) { if (_darkFlick != null) _darkFlick.gameObject.SetActive(false); return; }
        if (_darkFlick == null)
        {
            var go = new GameObject("Atlas_VCrisisDarkFlicker") { layer = _dark.gameObject.layer };
            go.transform.SetParent(_dark.transform, false);
            go.transform.localPosition = Fast.V3(0f, 0f, -0.01f);
            _darkFlick = go.AddComponent<SpriteRenderer>();
            _darkFlick.sprite = SolidSprite();
            go.transform.localScale = Fast.V3(ConeWorld / SolidSprite().bounds.size.x, ConeWorld / SolidSprite().bounds.size.y, 1f);
        }
        if (t >= _fxNext0) { _fxNext0 = t + R(2.5f, 6.5f); _flickerUntil = t + R(0.2f, 0.6f); }
        // Wackelkontakt: zwei, drei kurze Aussetzer, Rest dunkler Schimmer
        float a = t < _flickerUntil && !CalmEffects.On ? (Mathf.PerlinNoise(t * 30f, 1.7f) > 0.45f ? 0.92f : 0.35f) : 0f;
        _darkFlick.color = Fast.Rgba(0f, 0f, 0f, a);
        _darkFlick.gameObject.SetActive(a > 0.001f);
    }

    // ---- Comms Chaos: Bildstoerungen, wandernde Stoerzeile, Funken an der Funkkonsole
    private static void CommsFx(Def d, float t)
    {
        var st = St(d);
        if (st.Length > 0 && t >= _fxNext1)
        {
            _fxNext1 = t + R(1f, 2.5f);
            Sparks(st[0] + Fast.V2(R(-0.3f, 0.3f), R(0.2f, 0.8f)), FxRnd.Next(4, 9), 3.5f, Fast.Rgba(0.55f, 1f, 0.75f, 1f));
        }
        var band = ScreenQuad(ref _scrB, "Atlas_VCrisisScanBand", BandSprite());
        var cam = Camera.main;
        float hh = cam != null ? cam.orthographicSize : 3f;
        float y = hh * 1.2f - Mathf.Repeat(t * 1.7f, hh * 2.4f);
        FitToScreen(band, 1.15f, Fast.V2(0f, y));
        band.transform.localScale = Fast.V3(band.transform.localScale.x, 0.12f, 1f);   // Band 8 Einheiten hoch -> ~1
        band.color = Fast.Rgba(0.8f, 1f, 0.9f, 0.10f + 0.06f * Mathf.PerlinNoise(t * 6f, 0.2f));

        var noise = ScreenQuad(ref _scrA, "Atlas_VCrisisStatic", FxSprite("fx_vc_noise.png", NoiseTile) ?? SnowSprite(0));
        if (noise.drawMode != SpriteDrawMode.Tiled) { noise.drawMode = SpriteDrawMode.Tiled; noise.size = Fast.V2(18f, 11f); }
        if (t >= _fxNext0) { _fxNext0 = t + R(2.2f, 5.5f); _flickerUntil = t + R(0.15f, 0.45f); AtlasWeatherFx.Sfx("whoosh", 0.18f); }
        bool on = t < _flickerUntil && !CalmEffects.On;
        noise.gameObject.SetActive(on);
        if (on)
        {
            var cp = CamPos();
            noise.transform.position = Fast.V3(cp.x + R(-1f, 1f), cp.y + R(-1f, 1f), ZScreen);
            noise.transform.localScale = Fast.One3;
            noise.color = Fast.Rgba(1f, 1f, 1f, R(0.25f, 0.45f));
        }
    }

    // ------------------------------------------------------------------ Laufzeit-Grafik

    private static readonly Dictionary<string, Sprite> FxSprites = new();

    internal static Sprite MakeSprite(string key, int w, int h, float unitsWide, Func<float, float, Color> shade)
    {
        if (FxSprites.TryGetValue(key, out var have) && have != null) return have;
        if (_paintAhead)
        {
            if (!Painted.ContainsKey(key)) Painted[key] = Task.Run(() => Paint(w, h, shade));
            return null;
        }
        Color32[] px = null;
        if (Painted.TryGetValue(key, out var ahead))
        {
            Painted.Remove(key);
            try { px = ahead.Result; } catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} fx {key}: {e.GetBaseException().Message}"); }
        }
        px ??= Paint(w, h, shade);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Fast.Pixels(tex, px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), Fast.V2(0.5f, 0.5f), w / unitsWide, 0, SpriteMeshType.FullRect);
        s.hideFlags |= HideFlags.HideAndDontSave;
        FxSprites[key] = s;
        return s;
    }

    private static Color32[] Paint(int w, int h, Func<float, float, Color> shade)
    {
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = shade((x + 0.5f) / w, (y + 0.5f) / h);
                // durchsichtige Pixel tragen die Farbe weiter (sonst dunkle Raender beim Filtern)
                px[y * w + x] = Fast.C32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(c.a) * 255f));
            }
        return px;
    }

    // ---- Vorarbeit: die Bilder der erlaubten Krisen rechnet ein Hintergrund-Thread schon beim Rundenstart. Sonst stand
    // das Spiel beim ersten Ausbruch, waehrend Lava, Rauch und Raender Punkt fuer Punkt entstanden. Die Malfunktionen
    // unten rufen deshalb nichts aus der Engine (Fast.Rgba, Fast.Noise und Mix statt new Color, PerlinNoise, Color.Lerp).
    private static readonly Dictionary<string, Task<Color32[]>> Painted = new();
    private static readonly Queue<Action> PrepareSteps = new();
    private static bool _paintAhead;
    private static int _preparedFor;
    private static float _prepareAt;

    /// <summary>Sobald feststeht, welche Krisen in dieser Runde vorkommen koennen (Bitmaske wie SubAllow).</summary>
    private static void PrepareFx(ushort allowed)
    {
        int want = allowed | MapId() << 16;
        if (want == _preparedFor) return;
        _preparedFor = want;
        PrepareSteps.Clear();
        _prepareAt = Time.time + 1f;
        try
        {
            _paintAhead = true;
            foreach (var d in Defs)
            {
                if ((allowed & (1 << d.Id)) == 0 || !OnMap(d)) continue;
                AtlasSfx.Warm(d.StartSfx);
                if (d.Fx is "engine" or "meteor" or "lava" or "turbulence") for (int i = 0; i < 3; i++) SmokeSprite(i);
                if (d.Fx is not "blizzard" and not "comms") SoftSprite();
                if (d.Fx is not "lava" and not "turbulence") StreakSprite();
                switch (d.Fx)
                {
                    case "engine": AtlasSfx.Warm("pop"); break;
                    case "meteor":
                        RockSprite(); ScorchSprite(0); ScorchSprite(1);
                        PrepareSteps.Enqueue(() => FxSprite("fx_vc_meteor_flash.png", BurstSize));
                        break;
                    case "blizzard":
                        VignetteSprite();
                        PrepareSteps.Enqueue(() => FxSprite("fx_vc_snow_far.png", SnowFarTile, true));
                        PrepareSteps.Enqueue(() => FxSprite("fx_vc_snow_near.png", SnowNearTile, true));
                        break;
                    case "lava":
                        LavaSprite(0); LavaSprite(1);
                        for (int i = 0; i < 3; i++) CrackSprite(i);
                        PrepareSteps.Enqueue(() => FxSprite("fx_vc_heat.png", HeatTile));
                        break;
                    case "turbulence": RockSprite(); AtlasSfx.Warm("creak"); break;
                    case "comms":
                        BandSprite(); AtlasSfx.Warm("whoosh");
                        PrepareSteps.Enqueue(() => FxSprite("fx_vc_noise.png", NoiseTile));
                        break;
                }
            }
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} fx prepare: {e.Message}"); }
        finally { _paintAhead = false; }
        if (Painted.Count + PrepareSteps.Count > 0)
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} fx: {Painted.Count} picture(s) in the background, {PrepareSteps.Count} file(s) one by one");
    }

    /// <summary>Die Bilddateien gehen nur im Hauptthread: eine je halbe Sekunde ab dem Rundenstart.</summary>
    private static void PrepareTick()
    {
        if (PrepareSteps.Count == 0 || Time.time < _prepareAt) return;
        _prepareAt = Time.time + 0.5f;
        try { PrepareSteps.Dequeue()(); } catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} fx prepare: {e.Message}"); }
    }

    /// <summary>Wie Color.Lerp, ohne Weg in die Engine.</summary>
    private static Color Mix(Color a, Color b, float k)
    {
        k = Mathf.Clamp01(k);
        return Fast.Rgba(a.r + (b.r - a.r) * k, a.g + (b.g - a.g) * k, a.b + (b.b - a.b) * k, a.a + (b.a - a.a) * k);
    }

    internal static float Smooth(float e0, float e1, float x) { float k = Mathf.Clamp01((x - e0) / (e1 - e0)); return k * k * (3f - 2f * k); }

    internal static float Fbm(float x, float y, int oct = 4)
    {
        float v = 0f, amp = 0.5f, f = 1f;
        for (int i = 0; i < oct; i++) { v += amp * Fast.Noise(x * f, y * f); f *= 2.03f; amp *= 0.5f; }
        return v / (1f - Mathf.Pow(0.5f, oct));
    }

    /// <summary>Weicher runder Fleck, weiss (Glut, Funkeln, Staub, Flammen).</summary>
    internal static Sprite SoftSprite() => MakeSprite("soft", 64, 64, 1f, (u, v) =>
    {
        float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
        float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f);
        return Fast.Rgba(1f, 1f, 1f, a);
    });

    /// <summary>Rauchwolke mit Ballen, weiss (Farbe ueber die Toenung).</summary>
    internal static Sprite SmokeSprite(int variant) => MakeSprite("smoke" + variant, 96, 96, 1f, (u, v) =>
    {
        float dx = u - 0.5f, dy = v - 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
        float n = Fbm(u * 3.2f + variant * 7.1f, v * 3.2f + variant * 3.3f);
        float a = Smooth(1f, 0.35f, r + (n - 0.5f) * 0.6f) * (0.65f + 0.35f * n);
        float shade = 0.8f + 0.2f * n;
        return Fast.Rgba(shade, shade, shade, a);
    });

    /// <summary>Strich mit hellem Kopf rechts und auslaufendem Schweif (Funken, Schneeschlieren).</summary>
    internal static Sprite StreakSprite() => MakeSprite("streak", 128, 24, 1f, (u, v) =>
    {
        float half = 0.08f + 0.42f * Mathf.Pow(u, 2f);
        float across = Mathf.Abs(v - 0.5f) / Mathf.Max(0.01f, half);
        float a = Mathf.Pow(u, 1.6f) * Smooth(1f, 0.2f, across) * Smooth(1f, 0.9f, u);
        return Fast.Rgba(1f, 1f, 1f, a);
    });

    /// <summary>Gesteinsbrocken mit gluehendem Rand (Meteor, Deckenbrocken).</summary>
    internal static Sprite RockSprite() => MakeSprite("rock", 64, 64, 1f, (u, v) =>
    {
        float dx = u - 0.5f, dy = v - 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
        float ang = Mathf.Atan2(dy, dx);
        float edge = 0.72f + 0.12f * Fast.Noise(Mathf.Cos(ang) * 1.6f + 3f, Mathf.Sin(ang) * 1.6f + 3f) * 2f - 0.12f;
        float n = Fbm(u * 6f, v * 6f, 3);
        if (r < edge)
        {
            float lit = Mathf.Clamp01(0.45f + (dx + dy) * 0.9f) * (0.6f + 0.5f * n);
            float rim = Smooth(edge - 0.18f, edge, r);
            var rock = Fast.Rgba(0.28f + 0.25f * lit, 0.22f + 0.18f * lit, 0.2f + 0.14f * lit, 1f);
            return Mix(rock, Fast.Rgba(1f, 0.55f, 0.15f, 1f), rim * 0.7f);
        }
        float g = Smooth(1f, edge, r);
        return Fast.Rgba(1f, 0.5f, 0.1f, g * 0.8f);
    });

    /// <summary>Brandkrater: verkohlter Fleck mit gluehenden Rissen.</summary>
    internal static Sprite ScorchSprite(int variant) => MakeSprite("scorch" + variant, 128, 128, 1f, (u, v) =>
    {
        float dx = u - 0.5f, dy = (v - 0.5f) * 1.25f, r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
        float n = Fbm(u * 4f + variant * 9f, v * 4f + variant * 4f);
        float body = Smooth(1f, 0.55f, r + (n - 0.5f) * 0.5f);
        float ridge = Mathf.Abs(Fbm(u * 7f + variant * 2f, v * 7f, 3) - 0.5f);
        float crack = Smooth(0.035f, 0.0f, ridge) * Smooth(0.75f, 0.2f, r);
        var c = Fast.Rgba(0.07f, 0.05f, 0.045f, body * 0.88f);
        c = Mix(c, Fast.Rgba(1f, 0.5f + 0.3f * Smooth(0.5f, 0f, r), 0.1f, Mathf.Max(c.a, crack)), crack);
        return c;
    });

    /// <summary>Lavalache: gluehender Kern mit Zellmuster, dunkle Kruste am Rand.</summary>
    internal static Sprite LavaSprite(int variant) => MakeSprite("lava" + variant, 128, 128, 1f, (u, v) =>
    {
        float dx = u - 0.5f, dy = (v - 0.5f) * 1.35f, r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
        float n = Fbm(u * 3f + variant * 11f, v * 3f + variant * 5f);
        float rr = r + (n - 0.5f) * 0.55f;
        float body = Smooth(1f, 0.88f, rr);
        float crust = Smooth(0.6f, 0.9f, rr);
        float cells = Mathf.Abs(Fbm(u * 9f + variant, v * 9f, 3) - 0.5f);
        float hot = Smooth(0.12f, 0.02f, cells);
        var core = Mix(Fast.Rgba(1f, 0.42f, 0.05f, 1f), Fast.Rgba(1f, 0.92f, 0.45f, 1f), hot);
        var c = Mix(core, Fast.Rgba(0.25f, 0.06f, 0.03f, 1f), crust * 0.85f);
        c.a = body;
        return c;
    });

    /// <summary>Gluehender Riss im Boden: verzweigte Linien mit verkohltem Hof.</summary>
    private static Sprite CrackSprite(int variant)
    {
        string key = "crack" + variant;
        if (FxSprites.TryGetValue(key, out var have) && have != null) return have;
        const int N = 128;
        var dist = new float[N * N];
        for (int i = 0; i < dist.Length; i++) dist[i] = 99f;
        var rnd = new System.Random(77 + variant);
        void Walk(float x, float y, float ang, int steps, int depth)
        {
            for (int s = 0; s < steps; s++)
            {
                ang += ((float)rnd.NextDouble() - 0.5f) * 0.9f;
                x += Mathf.Cos(ang) * 2.2f; y += Mathf.Sin(ang) * 2.2f;
                for (int oy = -6; oy <= 6; oy++)
                    for (int ox = -6; ox <= 6; ox++)
                    {
                        int px = (int)x + ox, py = (int)y + oy;
                        if (px < 0 || py < 0 || px >= N || py >= N) continue;
                        float d = Mathf.Sqrt(ox * ox + oy * oy);
                        if (d < dist[py * N + px]) dist[py * N + px] = d;
                    }
                if (depth < 2 && rnd.NextDouble() < 0.08) Walk(x, y, ang + (rnd.NextDouble() < 0.5 ? 0.9f : -0.9f), steps / 2, depth + 1);
            }
        }
        for (int b = 0; b < 4; b++) Walk(N / 2f, N / 2f, b * Mathf.PI / 2f + (float)rnd.NextDouble(), 22, 0);
        return MakeSprite(key, N, N, 1f, (u, v) =>
        {
            int x = Mathf.Clamp((int)(u * N), 0, N - 1), y = Mathf.Clamp((int)(v * N), 0, N - 1);
            float d = dist[y * N + x];
            float line = Smooth(1.8f, 0.4f, d), halo = Smooth(6f, 1.5f, d);
            var c = Fast.Rgba(0.08f, 0.04f, 0.03f, halo * 0.75f);
            return Mix(c, Fast.Rgba(1f, 0.75f, 0.25f, 1f), line);
        });
    }

    /// <summary>Bildschirmrand (Frost): innen frei, aussen dicht, mit Eisblumen-Struktur.</summary>
    private static Sprite VignetteSprite() => MakeSprite("vignette", 256, 144, 16f, (u, v) =>
    {
        float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
        float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
        float n = Fbm(u * 14f, v * 8f, 4);
        float a = Smooth(0.72f, 1.25f, r + (n - 0.5f) * 0.35f);
        return Fast.Rgba(1f, 1f, 1f, a * (0.75f + 0.25f * n));
    });

    /// <summary>Waagerechtes Stoerband fuer das Funkchaos.</summary>
    private static Sprite BandSprite() => MakeSprite("band", 8, 64, 1f, (u, v) =>
    {
        float d = Mathf.Abs(v - 0.5f) * 2f;
        float lines = 0.6f + 0.4f * Mathf.Sin(v * 64f * Mathf.PI * 0.5f);
        return Fast.Rgba(1f, 1f, 1f, Smooth(1f, 0f, d) * lines);
    });

    internal static Sprite SolidSprite() => MakeSprite("solid", 4, 4, 1f, (u, v) => Fast.White);
}
