// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Die uebrigen Minispiele der Krisen auf Vanilla-Karten (Baukasten und Regeln: AtlasMechanicsCrisis.cs).
//
//   vcspark   Engine Failure, Schub: ein Zuendfunke laeuft um die Turbine, im gruenen Fenster zuenden.
//   vcleaks   Engine Failure, Treibstoff: Lecks in den Leitungen zuhalten, bis sie dicht sind.
//   vcvane    Blizzard, Wetterfahne: Boeen druecken die Fahne weg, mit der Maus gegenhalten.
//   vcheater  Blizzard, Heizung: das Eis waechst zu, mit der Maus freireiben.
//   vcvalves  Lava Flood, Kuehlventile: drei Rohre steigen verschieden schnell, reihum Druck ablassen.
//   vchose    Lava Flood, Pumpe: Glutherde mit dem Wasserstrahl loeschen, bevor sie aufflammen.
//   vclevel   Turbulence, Ballast: Kiste gegen die Schlagseite schieben, Blase in der Mitte halten.
//   vcrope    Turbulence, Winde: Seilspannung im wandernden gruenen Band halten (halten zieht, loslassen gibt nach).
//   vcwave    Comms Chaos: zwei Regler, die eigene Welle ueber die driftende Zielwelle legen.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal static class VcArt2
{
    private static readonly Color Clear = new(1f, 1f, 1f, 0f);

    /// <summary>Turbinenschaufeln, von hinten gesehen.</summary>
    public static Sprite Blades() => AtlasVanillaCrisis.MakeSprite("vcblades", 160, 160, 1f, (u, v) =>
    {
        float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
        if (r > 0.99f || r < 0.15f) return Clear;
        float f = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI * 2f) * 11f + r * 0.9f, 1f);
        float blade = AtlasVanillaCrisis.Smooth(0f, 0.07f, f) * AtlasVanillaCrisis.Smooth(0.66f, 0.56f, f);
        float sh = 0.4f + 0.6f * f;
        return new Color(sh, sh, sh * 1.05f, blade * Mathf.Clamp01((0.99f - r) * 30f) * Mathf.Clamp01((r - 0.15f) * 30f));
    });

    /// <summary>Handrad eines Ventils: Kranz, vier Speichen, Nabe.</summary>
    public static Sprite Wheel() => AtlasVanillaCrisis.MakeSprite("vcwheel", 128, 128, 1f, (u, v) =>
    {
        float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
        float ring = Mathf.Clamp01((1f - r) * 30f) * Mathf.Clamp01((r - 0.74f) * 30f);
        float spoke = r < 0.8f ? Mathf.Max(Mathf.Clamp01((0.09f - Mathf.Abs(x)) * 30f), Mathf.Clamp01((0.09f - Mathf.Abs(y)) * 30f)) : 0f;
        float hub = Mathf.Clamp01((0.27f - r) * 30f);
        float sh = 0.72f + 0.28f * (-x * 0.5f + y * 0.7f) + 0.12f * hub;
        return new Color(sh, sh, sh, Mathf.Max(ring, Mathf.Max(spoke, hub)));
    });

    /// <summary>Wetterfahne als Pfeil (Spitze oben), 0,5 x 2,2.</summary>
    public static Sprite Vane() => AtlasVanillaCrisis.MakeSprite("vcvane", 56, 246, 0.5f, (u, v) =>
    {
        float x = Mathf.Abs(u - 0.5f) * 2f;
        float w = v > 0.78f ? (1f - v) / 0.22f : v < 0.2f ? 0.22f + (0.2f - v) / 0.2f * 0.7f : 0.17f;
        float sh = u < 0.5f ? 1f : 0.72f;
        return new Color(sh, sh, sh, Mathf.Clamp01((w - x) * 14f));
    });

    /// <summary>Frachtkiste aus Holz.</summary>
    public static Sprite Crate() => AtlasVanillaCrisis.MakeSprite("vccrate", 64, 64, 1f, (u, v) =>
    {
        float e = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
        bool beam = e < 0.14f || Mathf.Abs(u - v) < 0.07f || Mathf.Abs(u + v - 1f) < 0.07f;
        float n = 0.9f + 0.1f * Mathf.Sin(v * 40f) + (v - 0.5f) * 0.15f;
        var c = beam ? new Color(0.66f, 0.45f, 0.24f, 1f) : new Color(0.5f, 0.33f, 0.17f, 1f);
        if (e < 0.035f) n *= 0.45f;
        return new Color(c.r * n, c.g * n, c.b * n, 1f);
    });
}

// ================================================================== Zuendfunke (Engine Failure)

internal sealed class VcSparkMechanic : IAtlasMechanic
{
    public string Name => "vcspark";
    const float Ro = 1.2f, Win = 24f;
    static readonly Vector2 E = VcKit.C + new Vector2(-0.6f, 0f);
    private Transform _f, _blades, _winT, _sparkT;
    private SpriteRenderer _core, _hot;
    private LineRenderer _winArc, _winGlow;
    private readonly SpriteRenderer[] _cyl = new SpriteRenderer[4];
    private TextMeshPro _rpm;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _th = 200f, _phi = 90f, _missT = -9f, _hitT = -9f, _shake;
    private int _streak;

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "THRUST", 0.25f, CrisisLink.LeverTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.17f, 0.18f, 0.22f), new Color(0.07f, 0.08f, 0.1f)), false);
        var soft = AtlasVanillaCrisis.SoftSprite();
        VcKit.Spr(_f, VcArt.Disc(), E, 3, 3.05f, new Color(0.36f, 0.39f, 0.45f));
        for (int i = 0; i < 12; i++)
            VcKit.Spr(_f, VcArt.Disc(), E + VcKit.Dir(i * 30f + 15f) * 1.42f, 4, 0.09f, new Color(0.7f, 0.72f, 0.76f));
        VcKit.Spr(_f, VcArt.Ring(0.14f), E, 4, 2.64f, new Color(0.06f, 0.07f, 0.09f));
        VcKit.Spr(_f, VcArt.Disc(), E, 4, 2.12f, new Color(0.09f, 0.1f, 0.12f));
        _hot = VcKit.Spr(_f, soft, E, 5, 2.3f, new Color(1f, 0.5f, 0.1f, 0f));
        _blades = VcKit.Spr(_f, VcArt2.Blades(), E, 6, 2.02f, new Color(0.78f, 0.82f, 0.88f)).transform;
        VcKit.Spr(_f, VcArt.Disc(), E, 7, 0.52f, new Color(0.5f, 0.54f, 0.6f));
        _core = VcKit.Spr(_f, soft, E, 8, 0.6f, new Color(1f, 0.7f, 0.25f, 0.5f));
        _winT = VcKit.Node(_f, E);
        _winGlow = RexKit.Arc(_winT, Vector2.zero, Ro, -Win, Win, new Color(0.4f, 1f, 0.5f, 0.25f), 0.32f, 8);
        _winArc = RexKit.Arc(_winT, Vector2.zero, Ro, -Win, Win, new Color(0.4f, 1f, 0.5f), 0.13f, 9);
        _sparkT = VcKit.Node(_f, E);
        VcKit.Spr(_sparkT, soft, new Vector2(Ro, 0f), 11, 0.6f, new Color(1f, 0.9f, 0.4f, 0.8f));
        VcKit.Spr(_sparkT, VcArt.Disc(), new Vector2(Ro, 0f), 12, 0.17f, Color.white);
        // Seitentafel: vier Zylinderlampen und die Drehzahl
        var side = VcKit.C + new Vector2(1.95f, 0f);
        VcKit.Spr(_f, VcArt.Plate(1.05f, 2.7f, 0.1f, new Color(0.26f, 0.28f, 0.33f), new Color(0.15f, 0.16f, 0.2f)), side, 4, 1f, Color.white);
        for (int i = 0; i < 4; i++)
        {
            var p = side + new Vector2(0f, 1.0f - i * 0.48f);
            VcKit.Spr(_f, VcArt.Disc(), p, 5, 0.36f, new Color(0.08f, 0.09f, 0.11f));
            _cyl[i] = VcKit.Spr(_f, VcArt.Disc(), p, 6, 0.27f, Color.white);
        }
        _rpm = MatchKit.Text(_f, side + new Vector2(0f, -0.98f), "0", 1.25f, new Color(1f, 0.8f, 0.4f), 6);
        MatchKit.Text(_f, side + new Vector2(0f, -1.2f), "RPM", 0.8f, new Color(0.7f, 0.72f, 0.78f), 6);
        _bits = new VcBits(_f);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        var soft = AtlasVanillaCrisis.SoftSprite();
        _th = Mathf.Repeat(_th - (185f + 95f * _meter.Value) * dt, 360f);
        _sparkT.localEulerAngles = new Vector3(0f, 0f, _th);
        _winT.localEulerAngles = new Vector3(0f, 0f, _phi);
        var sp = E + VcKit.Dir(_th) * Ro;
        bool inWin = Mathf.Abs(Mathf.DeltaAngle(_th, _phi)) <= Win + 4f;
        if (Random.value < dt * 45f)
            _bits.Add(soft, sp, Random.insideUnitCircle * 0.25f, 0.28f, 0.13f, 0.02f, new Color(1f, 0.9f, 0.5f, 0.9f), new Color(1f, 0.5f, 0.1f, 0f), 10);

        if (pressed)
        {
            if (inWin)
            {
                _hitT = _t;
                _streak = Mathf.Min(4, _streak + 1);
                _meter.Value = Mathf.Min(1f, _meter.Value + 0.3f);
                _bits.Add(soft, E, Vector2.zero, 0.3f, 1.2f, 2.6f, new Color(1f, 0.75f, 0.3f, 0.85f), new Color(1f, 0.4f, 0.1f, 0f), 9);
                _bits.Add(VcArt.Ring(0.1f), sp, Vector2.zero, 0.3f, 0.2f, 1.2f, new Color(1f, 1f, 0.7f, 0.9f), new Color(1f, 0.6f, 0.2f, 0f), 12);
                for (int i = 0; i < 9; i++)
                {
                    var d = VcKit.Dir(Random.Range(0f, 360f));
                    _bits.Add(VcArt.Flame(), E + d * 0.3f, d * Random.Range(1.2f, 2.4f), 0.4f, 0.45f, 0.1f, Color.white, new Color(1f, 0.4f, 0.1f, 0f), 9,
                        0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                }
                AtlasMaps.Sfx("pop", 0.3f);
                _phi = Mathf.Repeat(_phi - Random.Range(110f, 250f), 360f);
            }
            else
            {
                _missT = _t; _streak = 0; _shake = 0.2f;
                _meter.Value = Mathf.Max(0f, _meter.Value - 0.35f);
                for (int i = 0; i < 4; i++)
                    _bits.Add(AtlasVanillaCrisis.SmokeSprite(i % 2), sp + Random.insideUnitCircle * 0.15f, Random.insideUnitCircle * 0.3f + new Vector2(0f, 0.3f), 0.9f, 0.3f, 0.9f,
                        new Color(0.25f, 0.25f, 0.27f, 0.75f), new Color(0.2f, 0.2f, 0.22f, 0f), 12);
                AtlasMaps.Sfx("clack", 0.3f);
            }
        }

        float flash = Mathf.Clamp01(1f - (_t - _hitT) / 0.35f), v = _meter.Value;
        _blades.Rotate(0f, 0f, -(40f + 1100f * v) * dt);
        _hot.color = new Color(1f, 0.5f, 0.1f, Mathf.Clamp01(0.08f + 0.5f * v + 0.4f * flash));
        float cs = 0.5f + 0.6f * v + 0.4f * flash + 0.06f * Mathf.Sin(_t * 22f);
        _core.transform.localScale = new Vector3(cs, cs, 1f);
        _core.color = new Color(1f, 0.7f + 0.3f * flash, 0.25f + 0.5f * flash, 0.35f + 0.5f * v);
        var wc = inWin ? new Color(0.85f, 1f, 0.85f) : new Color(0.4f, 1f, 0.5f);
        VcKit.Tint(_winArc, wc);
        VcKit.Tint(_winGlow, new Color(wc.r, wc.g, wc.b, inWin ? 0.5f : 0.22f));
        for (int i = 0; i < 4; i++)
            _cyl[i].color = i < _streak ? new Color(0.35f, 1f, 0.5f) : _t - _missT < 0.6f ? new Color(0.9f, 0.2f, 0.15f) : new Color(0.2f, 0.22f, 0.25f);
        _rpm.text = (Mathf.RoundToInt(v * 84f) * 50).ToString();
        VcKit.Shake(_f, ref _shake, dt);
        _bits.Tick(dt);

        _meter.Value = Mathf.Max(0f, _meter.Value - 0.1f * dt);
        string msg = _t - _missT < 1f ? "MISFIRE" : _meter.Above ? "ENGINE FIRING" : "CLICK WHEN THE SPARK CROSSES THE GREEN";
        _meter.Tick(dt, _meter.Above, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = E;
        down = Mathf.Abs(Mathf.DeltaAngle(_th, _phi)) < 10f;
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Lecks (Engine Failure)

internal sealed class VcLeaksMechanic : IAtlasMechanic
{
    public string Name => "vcleaks";
    private sealed class Leak
    {
        public Vector2 P; public float Seal, Ang; public SpriteRenderer Crack, Glow; public LineRenderer Ring;
    }
    private readonly List<Leak> _leaks = new();
    private Transform _f;
    private SpriteRenderer _hand;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _next = 1.2f;

    static float PipeY(int i) => VcKit.C.y + (1 - i) * 0.98f;

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "PRESSURE", 0.5f, CrisisLink.CrankTitle);
        _meter.Value = 0.3f;
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.15f, 0.16f, 0.2f), new Color(0.07f, 0.07f, 0.1f)), false);
        var c = VcKit.C;
        var pipe = VcArt.Plate(VcKit.HW * 2f + 0.18f, 0.46f, 0.02f, new Color(0.92f, 0.6f, 0.32f), new Color(0.4f, 0.2f, 0.09f));
        var flange = VcArt.Plate(0.22f, 0.66f, 0.05f, new Color(0.7f, 0.73f, 0.78f), new Color(0.32f, 0.34f, 0.4f));
        for (int i = 0; i < 3; i++)
        {
            float y = PipeY(i);
            VcKit.Spr(_f, AtlasVanillaCrisis.SoftSprite(), new Vector2(c.x, y - 0.3f), 3, 1f, new Color(0f, 0f, 0f, 0.5f)).transform.localScale = new Vector3(VcKit.HW * 2f, 0.5f, 1f);
            VcKit.Spr(_f, pipe, new Vector2(c.x, y), 4, 1f, Color.white);
            MatchKit.Box(_f, new Vector2(c.x, y + 0.11f), new Vector2(VcKit.HW * 2f, 0.045f), new Color(1f, 1f, 1f, 0.22f), 5);
            for (int k = 0; k < 4; k++)
            {
                var fp = new Vector2(c.x - 2f + k * 1.33f + (i % 2) * 0.3f, y);
                VcKit.Spr(_f, flange, fp, 5, 1f, Color.white);
                VcKit.Spr(_f, VcArt.Disc(), fp + new Vector2(0f, 0.24f), 6, 0.08f, new Color(0.85f, 0.87f, 0.9f));
                VcKit.Spr(_f, VcArt.Disc(), fp + new Vector2(0f, -0.24f), 6, 0.08f, new Color(0.85f, 0.87f, 0.9f));
            }
        }
        _bits = new VcBits(_f);
        _hand = VcKit.Spr(_f, VcArt.Ring(0.08f), c, 14, 0.84f, new Color(1f, 1f, 1f, 0.35f));
        Spawn(); Spawn();
    }

    private void Spawn()
    {
        var c = VcKit.C;
        for (int tries = 0; tries < 10; tries++)
        {
            var p = new Vector2(c.x + Random.Range(-VcKit.HW + 0.5f, VcKit.HW - 0.5f), PipeY(Random.Range(0, 3)));
            bool ok = true;
            foreach (var o in _leaks) if (Vector2.Distance(o.P, p) < 0.9f) ok = false;
            if (!ok) continue;
            var l = new Leak { P = p, Ang = (Random.value < 0.5f ? 90f : 270f) + Random.Range(-28f, 28f) };
            l.Glow = VcKit.Spr(_f, AtlasVanillaCrisis.SoftSprite(), p, 6, 0.55f, new Color(1f, 0.7f, 0.15f, 0.55f));
            l.Crack = MatchKit.Symbol(_f, p, 4, 0.26f, new Color(0.05f, 0.03f, 0.02f), 7);
            l.Crack.transform.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 90f));
            l.Ring = MatchKit.Line(_f, Color.white, 0.055f, 13, 25);
            l.Ring.enabled = false;
            _leaks.Add(l);
            _bits.Burst(AtlasVanillaCrisis.SoftSprite(), p, 8, 0.8f, 2.4f, 0.4f, 0.13f, 0.03f, new Color(1f, 0.8f, 0.3f), new Color(1f, 0.4f, 0.1f, 0f), 8, 3f);
            AtlasMaps.Sfx("pop", 0.22f);
            return;
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        var soft = AtlasVanillaCrisis.SoftSprite();
        _next -= dt;
        if (_next <= 0f)
        {
            if (_leaks.Count < 3) Spawn();
            _next = Random.Range(1.5f, 2.4f) * Mathf.Lerp(1f, 0.8f, Mathf.Clamp01(_t / 30f));
        }

        bool any = false;
        for (int i = _leaks.Count - 1; i >= 0; i--)
        {
            var l = _leaks[i];
            bool held = down && Vector2.Distance(mouse, l.P) < 0.42f;
            any |= held;
            l.Seal = Mathf.Clamp01(l.Seal + (held ? dt / 0.85f : -dt * 0.4f));
            if (Random.value < dt * (held ? 12f : 48f))
                _bits.Add(soft, l.P, VcKit.Dir(l.Ang + Random.Range(-22f, 22f)) * Random.Range(1.6f, 3.2f), 0.6f, 0.12f, 0.03f,
                    new Color(1f, 0.74f, 0.16f, 0.95f), new Color(0.9f, 0.4f, 0.05f, 0f), 8, 3.5f);
            if (held && Random.value < dt * 35f)
                _bits.Add(soft, l.P + Random.insideUnitCircle * 0.1f, Random.insideUnitCircle * 1.8f, 0.25f, 0.08f, 0.01f, Color.white, new Color(0.6f, 0.8f, 1f, 0f), 12, 2f);
            l.Ring.enabled = l.Seal > 0.02f;
            if (l.Ring.enabled) VcKit.SetArc(l.Ring, l.P, 0.3f, 90f, 90f - 360f * l.Seal, 13);
            l.Glow.color = new Color(1f, 0.7f, 0.15f, 0.55f * (1f - l.Seal) * (0.7f + 0.3f * Mathf.Sin(_t * 25f)));
            if (l.Seal >= 1f)
            {
                Object.Destroy(l.Crack.gameObject); Object.Destroy(l.Glow.gameObject); Object.Destroy(l.Ring.gameObject);
                _leaks.RemoveAt(i);
                _bits.Add(VcArt.Plate(0.38f, 0.32f, 0.05f, new Color(0.8f, 0.82f, 0.86f), new Color(0.45f, 0.47f, 0.52f)), l.P, Vector2.zero, 9f, 1f, 1f,
                    Color.white, new Color(1f, 1f, 1f, 0.3f), 7, 0f, Random.Range(-14f, 14f));
                _bits.Add(VcArt.Ring(0.1f), l.P, Vector2.zero, 0.3f, 0.3f, 1.2f, new Color(0.6f, 1f, 0.7f, 0.9f), new Color(0.6f, 1f, 0.7f, 0f), 12);
                AtlasMaps.Sfx("click", 0.35f);
            }
        }
        _hand.transform.localPosition = new Vector3(mouse.x, mouse.y, _hand.transform.localPosition.z);
        _hand.color = !VcKit.Inside(mouse) ? new Color(1f, 1f, 1f, 0f) : any ? new Color(0.6f, 1f, 0.7f, 0.8f) : new Color(1f, 1f, 1f, down ? 0.5f : 0.3f);
        _bits.Tick(dt);

        int open = _leaks.Count;
        _meter.Value = Mathf.Clamp01(_meter.Value + dt * (0.22f - 0.2f * open));
        string msg = _meter.Above ? "FUEL PRESSURE STABLE" : open == 0 ? "PRESSURE BUILDING" : "HOLD THE LEAKS SHUT";
        _meter.Tick(dt, _meter.Above, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = VcKit.C; down = false;
        if (_leaks.Count > 0) { mouse = _leaks[0].P; down = true; }
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Wetterfahne (Blizzard)

internal sealed class VcVaneMechanic : IAtlasMechanic
{
    public string Name => "vcvane";
    const float Zone = 16f, Pull = 9f;
    static readonly Vector2 V = VcKit.C;
    private Transform _f, _vane;
    private LineRenderer _zoneArc, _zoneGlow;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _ang = 40f, _vel, _gust, _gustGoal, _gustT = 1.2f, _wind;
    private bool _grabbed;

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "COURSE", 0.4f, CrisisLink.LeverTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.5f, 0.62f, 0.76f), new Color(0.24f, 0.33f, 0.48f)), false);
        var soft = AtlasVanillaCrisis.SoftSprite();
        VcKit.Spr(_f, soft, V, 3, 3.6f, new Color(1f, 1f, 1f, 0.22f));
        VcKit.Spr(_f, VcArt.Disc(), V, 4, 2.96f, new Color(0.24f, 0.3f, 0.42f));
        VcKit.Spr(_f, VcArt.Disc(), V, 4, 2.72f, new Color(0.14f, 0.18f, 0.27f));
        VcKit.Spr(_f, VcArt.Ring(0.03f), V, 5, 2.5f, new Color(0.8f, 0.9f, 1f, 0.6f));
        for (int i = 0; i < 24; i++)
        {
            bool big = i % 6 == 0;
            var n = VcKit.Node(_f, V);
            n.localEulerAngles = new Vector3(0f, 0f, i * 15f);
            MatchKit.Box(n, new Vector2(0f, 1.14f), new Vector2(big ? 0.045f : 0.025f, big ? 0.2f : 0.1f), new Color(0.85f, 0.92f, 1f, big ? 0.9f : 0.55f), 5);
        }
        string[] dirs = { "E", "N", "W", "S" };
        for (int i = 0; i < 4; i++)
            MatchKit.Text(_f, V + VcKit.Dir(i * 90f) * 0.86f, dirs[i], 1.3f, i == 1 ? new Color(0.5f, 1f, 0.6f) : new Color(0.75f, 0.83f, 0.95f), 6);
        _zoneGlow = RexKit.Arc(_f, V, 1.3f, 90f - Zone, 90f + Zone, new Color(0.4f, 1f, 0.5f, 0.25f), 0.3f, 6);
        _zoneArc = RexKit.Arc(_f, V, 1.3f, 90f - Zone, 90f + Zone, new Color(0.4f, 1f, 0.5f), 0.12f, 7);
        _vane = VcKit.Node(_f, V);
        VcKit.Spr(_vane, VcArt2.Vane(), new Vector2(0.05f, -0.05f), 7, 1f, new Color(0f, 0f, 0f, 0.4f));
        VcKit.Spr(_vane, VcArt2.Vane(), Vector2.zero, 8, 1f, new Color(1f, 0.36f, 0.28f));
        VcKit.Spr(_f, VcArt.Disc(), V, 9, 0.34f, new Color(0.8f, 0.83f, 0.88f));
        _bits = new VcBits(_f);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        var c = VcKit.C;
        _gustT -= dt;
        if (_gustT <= 0f)
        {
            if (_gustGoal != 0f) { _gustGoal = 0f; _gustT = Random.Range(0.5f, 1.1f); }
            else
            {
                _gustGoal = (Random.value < 0.5f ? -1f : 1f) * Random.Range(150f, 270f) * Mathf.Lerp(1f, 1.3f, Mathf.Clamp01(_t / 30f));
                _gustT = Random.Range(1.3f, 2.2f);
                AtlasMaps.Sfx("whoosh", 0.25f);
            }
        }
        _gust = Mathf.MoveTowards(_gust, _gustGoal, 600f * dt);
        _wind = _gust + 30f * Mathf.Sin(_t * 3.1f);
        float pull = 0f;
        var d = mouse - V;
        if (down && d.sqrMagnitude > 0.02f)
        {
            _grabbed = true;
            pull = Pull * Mathf.DeltaAngle(_ang, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
        }
        _vel += (_wind + pull - 3.2f * _vel) * dt;
        _ang += _vel * dt;
        if (Mathf.Abs(_ang) > 175f) { _ang = Mathf.Sign(_ang) * 175f; _vel = 0f; }
        _vane.localEulerAngles = new Vector3(0f, 0f, _ang);

        // Schnee: die Boee ist als Schwall von der Seite zu sehen
        float aw = Mathf.Abs(_wind);
        if (aw > 45f)
        {
            float vx = -Mathf.Sign(_wind) * (2.5f + aw / 55f);
            if (Random.value < dt * (15f + aw * 0.5f))
            {
                var p = new Vector2(c.x - Mathf.Sign(vx) * (VcKit.HW - 0.3f), c.y + Random.Range(-VcKit.HH + 0.2f, VcKit.HH - 0.2f));
                _bits.Add(AtlasVanillaCrisis.StreakSprite(), p, new Vector2(vx, Random.Range(-0.4f, 0.1f)), (VcKit.HW * 2f - 0.8f) / Mathf.Abs(vx), Random.Range(0.4f, 0.75f), 0.3f,
                    new Color(1f, 1f, 1f, 0.75f), new Color(1f, 1f, 1f, 0f), 10, 0f, vx < 0f ? 180f : 0f);
            }
        }
        if (Random.value < dt * 9f)
            _bits.Add(AtlasVanillaCrisis.SoftSprite(), new Vector2(c.x + Random.Range(-VcKit.HW + 0.2f, VcKit.HW - 0.2f), c.y + VcKit.HH - 0.25f), new Vector2(-_wind / 200f, -0.9f),
                3f, 0.09f, 0.06f, new Color(1f, 1f, 1f, 0.8f), new Color(1f, 1f, 1f, 0f), 10);

        bool inZone = Mathf.Abs(_ang) <= Zone;
        VcKit.Tint(_zoneArc, inZone ? new Color(0.8f, 1f, 0.85f) : new Color(0.4f, 1f, 0.5f));
        VcKit.Tint(_zoneGlow, new Color(0.4f, 1f, 0.5f, inZone ? 0.5f : 0.2f));
        _bits.Tick(dt);

        _meter.Value = Mathf.Clamp01(_meter.Value + (inZone ? 0.28f : -0.3f) * dt);
        string msg = !_grabbed ? "HOLD AND PULL THE VANE BACK TO N" : _meter.Above ? "HOLDING COURSE" : Mathf.Abs(_gust) > 60f ? "GUST! PULL AGAINST IT" : "POINT IT NORTH";
        _meter.Tick(dt, _meter.Above, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        float m = Mathf.Clamp(-_wind / Pull - 0.3f * _vel, -150f, 150f);
        mouse = V + VcKit.Dir(90f + m);
        down = true;
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Heizung freireiben (Blizzard)

internal sealed class VcHeaterMechanic : IAtlasMechanic
{
    public string Name => "vcheater";
    const int TW = 53, TH = 32;
    const float Brush = 0.44f;
    private readonly float[] _ice = new float[TW * TH], _n = new float[TW * TH], _edge = new float[TW * TH];
    private readonly List<SpriteRenderer> _coils = new(), _glows = new();
    private Texture2D _tex;
    private Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> _pix;
    private Transform _f;
    private SpriteRenderer _hand;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _cover = 1f, _simT;
    private bool _rubbed;

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "HEAT", 0.55f, CrisisLink.CrankTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.2f, 0.13f, 0.11f), new Color(0.09f, 0.06f, 0.06f)), false);
        var c = VcKit.C;
        var soft = AtlasVanillaCrisis.SoftSprite();
        var coil = VcArt.Plate(VcKit.HW * 2f - 0.7f, 0.17f, 0.08f, new Color(1f, 0.8f, 0.45f), new Color(0.95f, 0.35f, 0.1f));
        var post = VcArt.Plate(0.2f, VcKit.HH * 2f - 0.3f, 0.05f, new Color(0.5f, 0.52f, 0.57f), new Color(0.25f, 0.26f, 0.3f));
        for (int i = 0; i < 6; i++)
        {
            var p = new Vector2(c.x, c.y - 1.12f + i * 0.45f);
            var g = VcKit.Spr(_f, soft, p, 3, 1f, new Color(1f, 0.45f, 0.1f, 0.4f));
            g.transform.localScale = new Vector3(VcKit.HW * 2f, 0.75f, 1f);
            _glows.Add(g);
            _coils.Add(VcKit.Spr(_f, coil, p, 4, 1f, Color.white));
        }
        for (int s = -1; s <= 1; s++)
            VcKit.Spr(_f, post, new Vector2(c.x + s * (VcKit.HW - 0.32f), c.y), 5, 1f, Color.white);
        _bits = new VcBits(_f);

        for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
            {
                int i = y * TW + x;
                _n[i] = 0.6f * Mathf.PerlinNoise(x * 0.16f + 3f, y * 0.16f + 7f) + 0.4f * Mathf.PerlinNoise(x * 0.7f, y * 0.7f + 2f);
                float e = Mathf.Min(Mathf.Min(x, TW - 1 - x) / (float)TW, Mathf.Min(y, TH - 1 - y) / (float)TW);
                _edge[i] = AtlasVanillaCrisis.Smooth(0.2f, 0f, e);
                _ice[i] = 0.8f + 0.2f * _n[i];
            }
        _tex = new Texture2D(TW, TH, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        _pix = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32>(TW * TH);
        var go = new GameObject("ice") { layer = 5 };
        go.transform.SetParent(_f, false);
        go.transform.localPosition = new Vector3(c.x, c.y, -0.11f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(_tex, new Rect(0, 0, TW, TH), new Vector2(0.5f, 0.5f), TW / (VcKit.HW * 2f));
        sr.sortingOrder = 11;
        _hand = VcKit.Spr(_f, VcArt.Ring(0.07f), c, 14, Brush * 2f, new Color(1f, 1f, 1f, 0.4f));
        Freeze(0f, default, false);
    }

    /// <summary>Eis waechst nach (am Rand schneller), der Pinsel reibt es weg; gibt den bedeckten Anteil zurueck.</summary>
    private float Freeze(float dt, Vector2 mouse, bool rub)
    {
        float x0 = VcKit.C.x - VcKit.HW, y0 = VcKit.C.y - VcKit.HH, step = VcKit.HW * 2f / TW;
        float grow = 0.05f + 0.02f * Mathf.Clamp01(_t / 30f);
        int covered = 0;
        for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
            {
                int i = y * TW + x;
                float v = _ice[i] + grow * (0.6f + 1.4f * _edge[i] + 0.8f * _n[i]) * dt;
                if (rub)
                {
                    float dx = x0 + (x + 0.5f) * step - mouse.x, dy = y0 + (y + 0.5f) * step - mouse.y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < Brush) v -= dt * 7f * (1f - d / Brush);
                }
                v = Mathf.Clamp(v, 0f, 1.15f);
                _ice[i] = v;
                if (v > 0.35f) covered++;
                float a = AtlasVanillaCrisis.Smooth(0.08f, 0.7f, v);
                float sh = 0.78f + 0.22f * _n[i];
                _pix[i] = new Color32((byte)(215f * sh + 30f), (byte)(235f * sh + 15f), 255, (byte)(245f * a));
            }
        _tex.SetPixels32(_pix);
        _tex.Apply(false);
        return covered / (float)(TW * TH);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        bool inside = VcKit.Inside(mouse), rub = down && inside;
        if (rub) _rubbed = true;
        _cover = Freeze(dt, mouse, rub);
        if (rub && Random.value < dt * 40f)
        {
            int px = Mathf.Clamp((int)((mouse.x - (VcKit.C.x - VcKit.HW)) / (VcKit.HW * 2f) * TW), 0, TW - 1);
            int py = Mathf.Clamp((int)((mouse.y - (VcKit.C.y - VcKit.HH)) / (VcKit.HH * 2f) * TH), 0, TH - 1);
            if (_ice[py * TW + px] > 0.2f)
                _bits.Add(AtlasVanillaCrisis.SoftSprite(), mouse + Random.insideUnitCircle * 0.3f, Random.insideUnitCircle * 1.4f, 0.5f, 0.1f, 0.03f,
                    new Color(1f, 1f, 1f, 0.95f), new Color(0.8f, 0.9f, 1f, 0f), 13, 3f);
        }
        float heat = 1f - _cover;
        if (Random.value < dt * 6f * heat)
            _bits.Add(AtlasVanillaCrisis.SmokeSprite(0), new Vector2(VcKit.C.x + Random.Range(-2f, 2f), VcKit.C.y - 0.6f), new Vector2(0f, 0.5f), 1.6f, 0.4f, 1.1f,
                new Color(1f, 0.8f, 0.6f, 0.16f), new Color(1f, 0.8f, 0.6f, 0f), 6);
        for (int i = 0; i < _coils.Count; i++)
        {
            float k = Mathf.Clamp01(heat * 1.2f) * (0.9f + 0.1f * Mathf.Sin(_t * 6f + i));
            _coils[i].color = Color.Lerp(new Color(0.3f, 0.2f, 0.2f), Color.white, k);
            _glows[i].color = new Color(1f, 0.45f, 0.1f, 0.55f * k);
        }
        _hand.transform.localPosition = new Vector3(mouse.x, mouse.y, _hand.transform.localPosition.z);
        _hand.color = new Color(1f, 1f, 1f, !inside ? 0f : rub ? 0.75f : 0.35f);
        _bits.Tick(dt);

        bool on = _cover < 0.45f;
        _meter.Value = Mathf.MoveTowards(_meter.Value, heat, dt * 2f);
        string msg = on ? "HEAT FLOWING" : !_rubbed ? "HOLD AND RUB THE ICE AWAY" : "KEEP RUBBING";
        _meter.Tick(dt, on, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _simT += dt;
        mouse = VcKit.C + new Vector2((VcKit.HW - 0.4f) * Mathf.Sin(_simT * 2.3f), (VcKit.HH - 0.35f) * Mathf.Sin(_simT * 7.1f));
        down = true;
    }

    public void Dispose()
    {
        CrisisLink.SetInput(0, false);
        if (_tex != null) Object.Destroy(_tex);
    }
}

// ================================================================== Kuehlventile (Lava Flood)

internal sealed class VcValvesMechanic : IAtlasMechanic
{
    public string Name => "vcvalves";
    const float TubeH = 1.9f, Danger = 0.8f;
    private readonly float[] _p = { 0.9f, 0.75f, 0.6f }, _rate = { 0.12f, 0.17f, 0.23f };
    private readonly SpriteRenderer[] _fluid = new SpriteRenderer[3], _top = new SpriteRenderer[3], _warn = new SpriteRenderer[3];
    private readonly Transform[] _wheel = new Transform[3];
    private Transform _f;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _shuffleT = 5f, _burstT = -9f, _shake;
    private int _lastHold = -1;

    static float X(int i) => VcKit.C.x + (i - 1) * 1.7f;
    static float Base => VcKit.C.y - 0.55f;
    static Vector2 W(int i) => new(X(i), VcKit.C.y - 1.15f);

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "SAFE", 0.3f, CrisisLink.LeverTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.22f, 0.17f, 0.16f), new Color(0.1f, 0.07f, 0.08f)), false);
        var c = VcKit.C;
        var soft = AtlasVanillaCrisis.SoftSprite();
        var steelT = new Color(0.72f, 0.75f, 0.8f); var steelB = new Color(0.33f, 0.35f, 0.41f);
        VcKit.Spr(_f, VcArt.Plate(VcKit.HW * 2f + 0.18f, 0.24f, 0.02f, steelT, steelB), new Vector2(c.x, c.y - 1.15f), 3, 1f, Color.white);
        var tube = VcArt.Plate(0.6f, TubeH + 0.1f, 0.14f, new Color(0.1f, 0.11f, 0.14f), new Color(0.04f, 0.04f, 0.06f));
        var cap = VcArt.Plate(0.82f, 0.2f, 0.07f, steelT, steelB);
        var stem = VcArt.Plate(0.22f, 0.5f, 0.02f, steelT, steelB);
        for (int i = 0; i < 3; i++)
        {
            float x = X(i);
            VcKit.Spr(_f, stem, new Vector2(x, Base - 0.3f), 3, 1f, Color.white);
            _warn[i] = VcKit.Spr(_f, soft, new Vector2(x, Base + TubeH / 2f), 3, 1f, new Color(1f, 0.2f, 0.1f, 0f));
            _warn[i].transform.localScale = new Vector3(1.6f, TubeH + 0.9f, 1f);
            VcKit.Spr(_f, tube, new Vector2(x, Base + TubeH / 2f), 4, 1f, Color.white);
            _fluid[i] = MatchKit.Box(_f, new Vector2(x, Base), new Vector2(0.44f, 0.01f), Color.white, 5);
            _top[i] = VcKit.Spr(_f, soft, new Vector2(x, Base), 6, 0.7f, Color.white);
            MatchKit.Box(_f, new Vector2(x - 0.14f, Base + TubeH / 2f), new Vector2(0.07f, TubeH - 0.15f), new Color(1f, 1f, 1f, 0.14f), 7);
            MatchKit.Box(_f, new Vector2(x, Base + TubeH * Danger), new Vector2(0.72f, 0.035f), new Color(1f, 0.25f, 0.2f), 8);
            VcKit.Spr(_f, cap, new Vector2(x, Base + TubeH + 0.05f), 8, 1f, Color.white);
            VcKit.Spr(_f, cap, new Vector2(x, Base - 0.05f), 8, 1f, Color.white);
            VcKit.Spr(_f, VcArt.Disc(), W(i), 8, 0.3f, new Color(0.2f, 0.21f, 0.25f));
            _wheel[i] = VcKit.Spr(_f, VcArt2.Wheel(), W(i), 9, 0.78f, new Color(0.95f, 0.3f, 0.24f)).transform;
        }
        _bits = new VcBits(_f);
        Apply();
    }

    private void Apply()
    {
        for (int i = 0; i < 3; i++)
        {
            float h = Mathf.Max(0.01f, TubeH * Mathf.Clamp01(_p[i]));
            var col = Color.Lerp(new Color(1f, 0.85f, 0.25f), new Color(1f, 0.25f, 0.08f), Mathf.Clamp01(_p[i]));
            bool hot = _p[i] >= Danger;
            if (hot) col = Color.Lerp(col, Color.white, 0.3f * Mathf.Abs(Mathf.Sin(_t * 12f)));
            _fluid[i].transform.localScale = new Vector3(0.44f / 0.16f, h / 0.16f, 1f);
            _fluid[i].transform.localPosition = new Vector3(X(i), Base + h / 2f, _fluid[i].transform.localPosition.z);
            _fluid[i].color = col;
            _top[i].transform.localPosition = new Vector3(X(i), Base + h, _top[i].transform.localPosition.z);
            _top[i].color = new Color(1f, 0.9f, 0.5f, 0.55f);
            _warn[i].color = new Color(1f, 0.2f, 0.1f, hot ? 0.2f + 0.2f * Mathf.Abs(Mathf.Sin(_t * 8f)) : 0f);
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        _shuffleT -= dt;
        if (_shuffleT <= 0f)
        {
            _shuffleT = 6f;
            for (int i = 2; i > 0; i--) { int k = Random.Range(0, i + 1); (_rate[i], _rate[k]) = (_rate[k], _rate[i]); }
        }
        float mul = Mathf.Lerp(1f, 1.25f, Mathf.Clamp01(_t / 30f));
        int hold = -1;
        if (down && VcKit.Inside(mouse))
            for (int i = 0; i < 3; i++) if (Mathf.Abs(mouse.x - X(i)) < 0.6f) hold = i;
        if (hold >= 0 && hold != _lastHold) AtlasMaps.Sfx("whoosh", 0.14f);
        _lastHold = hold;

        float max = 0f;
        for (int i = 0; i < 3; i++)
        {
            var topP = new Vector2(X(i), Base + TubeH + 0.2f);
            if (i == hold)
            {
                _p[i] = Mathf.Max(0.04f, _p[i] - 0.75f * dt);
                _wheel[i].Rotate(0f, 0f, -320f * dt);
                if (Random.value < dt * 28f)
                    _bits.Add(AtlasVanillaCrisis.SmokeSprite(Random.Range(0, 2)), topP + new Vector2(Random.Range(-0.1f, 0.1f), 0f), new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.9f, 1.6f)),
                        0.55f, 0.25f, 0.7f, new Color(1f, 1f, 1f, 0.6f), new Color(1f, 1f, 1f, 0f), 10);
            }
            else _p[i] += _rate[i] * mul * dt;
            if (_p[i] >= 1f)
            {
                _p[i] = 0.45f; _burstT = _t; _shake = 0.35f; _meter.Value = 0f;
                for (int k = 0; k < 10; k++)
                    _bits.Add(AtlasVanillaCrisis.SmokeSprite(k % 2), topP, Random.insideUnitCircle * 1.6f + new Vector2(0f, 0.6f), 0.9f, 0.4f, 1.3f,
                        new Color(1f, 1f, 1f, 0.7f), new Color(1f, 1f, 1f, 0f), 12);
                _bits.Burst(AtlasVanillaCrisis.SoftSprite(), topP, 12, 0.8f, 2.6f, 0.5f, 0.15f, 0.03f, new Color(1f, 0.8f, 0.3f), new Color(1f, 0.3f, 0.1f, 0f), 12, 3f);
                AtlasMaps.Sfx("boom", 0.35f);
            }
            max = Mathf.Max(max, _p[i]);
        }
        Apply();
        VcKit.Shake(_f, ref _shake, dt);
        _bits.Tick(dt);

        bool safe = max < Danger;
        _meter.Value = Mathf.Clamp01(_meter.Value + (safe ? 0.22f : -0.3f) * dt);
        string msg = _t - _burstT < 1.2f ? "PIPE BURST" : _meter.Above ? "PRESSURE STABLE" : !safe ? "VENT THE RED ONE" : "HOLD A VALVE TO VENT";
        _meter.Tick(dt, _meter.Above, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        int m = 0;
        for (int i = 1; i < 3; i++) if (_p[i] > _p[m]) m = i;
        mouse = W(m); down = true;
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Wasserstrahl (Lava Flood)

internal sealed class VcHoseMechanic : IAtlasMechanic
{
    public string Name => "vchose";
    private sealed class Ember
    {
        public Vector2 P; public float Heat; public SpriteRenderer Sr, Glow, Core;
    }
    private readonly List<Ember> _embers = new();
    private Transform _f, _gun;
    private LineRenderer _jet, _jetCore;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _next = 1.5f, _flareT = -9f, _shake;
    private bool _sprayed;

    static Vector2 N => new(VcKit.C.x, VcKit.C.y - VcKit.HH + 0.2f);

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "COOLING", 0.25f, CrisisLink.CrankTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.24f, 0.19f, 0.17f), new Color(0.11f, 0.09f, 0.09f)), false);
        var c = VcKit.C;
        for (int i = 0; i < 7; i++)
            VcKit.Spr(_f, AtlasVanillaCrisis.ScorchSprite(i % 3), c + new Vector2(Random.Range(-2.2f, 2.2f), Random.Range(-1.1f, 1.2f)), 3, Random.Range(0.8f, 1.5f), new Color(0.3f, 0.3f, 0.32f, 0.4f))
                .transform.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 360f));
        _bits = new VcBits(_f);
        _jet = MatchKit.Line(_f, new Color(0.5f, 0.78f, 1f, 0.85f), 0.11f, 9, 14);
        _jetCore = MatchKit.Line(_f, new Color(0.92f, 0.98f, 1f), 0.035f, 10, 14);
        _jet.enabled = _jetCore.enabled = false;
        _gun = VcKit.Node(_f, N);
        VcKit.Spr(_gun, VcArt.Plate(0.56f, 0.18f, 0.06f, new Color(0.85f, 0.7f, 0.3f), new Color(0.5f, 0.36f, 0.12f)), new Vector2(0.24f, 0f), 11, 1f, Color.white);
        VcKit.Spr(_f, VcArt.Disc(), N, 12, 0.5f, new Color(0.45f, 0.48f, 0.55f));
        Spawn(0.45f); Spawn(0.45f);
    }

    private void Spawn(float heat)
    {
        var c = VcKit.C;
        for (int tries = 0; tries < 10; tries++)
        {
            var p = new Vector2(c.x + Random.Range(-VcKit.HW + 0.55f, VcKit.HW - 0.55f), Random.Range(N.y + 0.85f, c.y + VcKit.HH - 0.5f));
            bool ok = true;
            foreach (var o in _embers) if (Vector2.Distance(o.P, p) < 0.95f) ok = false;
            if (!ok) continue;
            var e = new Ember { P = p, Heat = heat };
            e.Glow = VcKit.Spr(_f, AtlasVanillaCrisis.SoftSprite(), p, 4, 1f, new Color(1f, 0.4f, 0.1f, 0.4f));
            e.Sr = VcKit.Spr(_f, AtlasVanillaCrisis.LavaSprite(Random.Range(0, 3)), p, 5, 0.4f, Color.white);
            e.Sr.transform.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 360f));
            e.Core = VcKit.Spr(_f, AtlasVanillaCrisis.SoftSprite(), p, 6, 0.4f, new Color(1f, 0.6f, 0.2f, 0.3f));
            _embers.Add(e);
            return;
        }
    }

    private void Kill(int i)
    {
        Object.Destroy(_embers[i].Sr.gameObject); Object.Destroy(_embers[i].Glow.gameObject); Object.Destroy(_embers[i].Core.gameObject);
        _embers.RemoveAt(i);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        var soft = AtlasVanillaCrisis.SoftSprite();
        float mul = Mathf.Lerp(1f, 1.3f, Mathf.Clamp01(_t / 30f));
        var n = N;
        var target = VcKit.Clamp(mouse, 0.15f);
        if (target.y < n.y + 0.3f) target.y = n.y + 0.3f;
        bool spray = down;
        if (spray) _sprayed = true;
        var aim = (target - n).normalized;
        _gun.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
        _jet.enabled = _jetCore.enabled = spray;
        if (spray)
        {
            var from = n + aim * 0.5f;
            float len = Vector2.Distance(from, target);
            var perp = new Vector2(-aim.y, aim.x);
            for (int i = 0; i < 14; i++)
            {
                float k = i / 13f;
                var p = Vector2.Lerp(from, target, k) + perp * (Mathf.Sin(k * 9f - _t * 22f) * 0.025f * k) + Vector2.up * (Mathf.Sin(k * Mathf.PI) * len * 0.06f);
                MatchKit.Set(_jet, i, p, 9); MatchKit.Set(_jetCore, i, p, 10);
            }
            if (Random.value < dt * 55f)
                _bits.Add(soft, target, Random.insideUnitCircle * 1.5f + aim * 0.6f, 0.35f, 0.13f, 0.03f, new Color(0.75f, 0.9f, 1f, 0.9f), new Color(0.6f, 0.8f, 1f, 0f), 11, 2.5f);
        }

        _next -= dt;
        if (_next <= 0f)
        {
            if (_embers.Count < 5) Spawn(0.3f);
            _next = Random.Range(1.4f, 2.1f) / mul;
        }

        for (int i = _embers.Count - 1; i >= 0; i--)
        {
            var e = _embers[i];
            float size = 0.38f + 0.8f * e.Heat;
            bool wet = spray && Vector2.Distance(target, e.P) < 0.28f + 0.36f * size;
            e.Heat += (wet ? -1f : 0.15f * mul) * dt;
            if (wet && Random.value < dt * 26f)
                _bits.Add(AtlasVanillaCrisis.SmokeSprite(Random.Range(0, 2)), e.P + Random.insideUnitCircle * size * 0.3f, new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.2f)),
                    0.7f, 0.25f, 0.8f, new Color(1f, 1f, 1f, 0.6f), new Color(1f, 1f, 1f, 0f), 12);
            if (e.Heat <= 0f)
            {
                _bits.Add(AtlasVanillaCrisis.RockSprite(), e.P, Vector2.zero, 6f, 0.42f, 0.42f, new Color(0.34f, 0.32f, 0.33f, 1f), new Color(0.34f, 0.32f, 0.33f, 0f), 4);
                for (int k = 0; k < 5; k++)
                    _bits.Add(AtlasVanillaCrisis.SmokeSprite(k % 2), e.P, Random.insideUnitCircle * 0.5f + new Vector2(0f, 0.7f), 1f, 0.3f, 1f, new Color(1f, 1f, 1f, 0.65f), new Color(1f, 1f, 1f, 0f), 12);
                AtlasMaps.Sfx("splash", 0.25f);
                Kill(i);
                _meter.Value = Mathf.Min(1f, _meter.Value + 0.3f);
                continue;
            }
            if (e.Heat >= 1f)
            {
                e.Heat = 0.5f; _flareT = _t; _shake = 0.3f; _meter.Value = 0f;
                _bits.Add(soft, e.P, Vector2.zero, 0.25f, 1f, 2.6f, new Color(1f, 0.9f, 0.6f, 0.9f), new Color(1f, 0.4f, 0.1f, 0f), 12);
                _bits.Add(VcArt.Ring(0.12f), e.P, Vector2.zero, 0.4f, 0.4f, 2.8f, new Color(1f, 0.7f, 0.3f, 0.9f), new Color(1f, 0.3f, 0.1f, 0f), 12);
                for (int k = 0; k < 10; k++)
                {
                    var d = VcKit.Dir(Random.Range(0f, 360f));
                    _bits.Add(VcArt.Flame(), e.P + d * 0.2f, d * Random.Range(1f, 2.2f), 0.5f, 0.5f, 0.1f, Color.white, new Color(1f, 0.4f, 0.1f, 0f), 12, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                }
                AtlasMaps.Sfx("boom", 0.35f);
            }
            float pulse = 1f + 0.05f * Mathf.Sin(_t * 6f + i * 2f);
            e.Sr.transform.localScale = new Vector3(size * pulse, size * pulse, 1f);
            e.Sr.color = wet ? new Color(0.75f, 0.7f, 0.75f) : Color.white;
            e.Glow.transform.localScale = new Vector3(size * 2.1f, size * 2.1f, 1f);
            e.Glow.color = new Color(1f, 0.4f, 0.1f, (0.25f + 0.45f * e.Heat) * (wet ? 0.4f : 1f));
            e.Core.transform.localScale = new Vector3(size * 1.15f * pulse, size * 1.15f * pulse, 1f);
            e.Core.color = new Color(1f, 0.55f + 0.3f * e.Heat, 0.15f + 0.3f * e.Heat, (0.3f + 0.5f * e.Heat) * (wet ? 0.35f : 1f));
            if (e.Heat > 0.75f && Random.value < dt * 20f)
                _bits.Add(soft, e.P + Random.insideUnitCircle * size * 0.4f, new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.6f, 1.4f)), 0.6f, 0.09f, 0.02f,
                    new Color(1f, 0.85f, 0.4f), new Color(1f, 0.3f, 0.1f, 0f), 8);
        }
        VcKit.Shake(_f, ref _shake, dt);
        _bits.Tick(dt);

        _meter.Value = Mathf.Max(0f, _meter.Value - 0.09f * dt);
        string msg = _t - _flareT < 1.2f ? "FLARE-UP" : _meter.Above ? "COOLING" : !_sprayed ? "HOLD TO SPRAY THE EMBERS" : "PUT OUT THE NEXT ONE";
        _meter.Tick(dt, _meter.Above, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = VcKit.C; down = false;
        Ember hot = null;
        foreach (var e in _embers) if (hot == null || e.Heat > hot.Heat) hot = e;
        if (hot != null) { mouse = hot.P; down = true; }
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Wasserwaage (Turbulence)

internal sealed class VcLevelMechanic : IAtlasMechanic
{
    public string Name => "vclevel";
    const float Rail = 1.9f, ZoneT = 0.2f;
    static Vector2 L => new(VcKit.C.x, VcKit.C.y + 1.05f);
    static Vector2 Pivot => new(VcKit.C.x, VcKit.C.y - 0.5f);
    private Transform _f, _deck, _crate;
    private SpriteRenderer _bubble, _liquid;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _tau = 0.5f, _w, _c, _dist, _bumpT = 3f, _shake;
    private bool _grabbed;

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "BALANCE", 0.4f, CrisisLink.LeverTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.36f, 0.52f, 0.76f), new Color(0.8f, 0.84f, 0.88f)), false);
        var c = VcKit.C;
        _bits = new VcBits(_f);
        // Wasserwaage
        VcKit.Spr(_f, VcArt.Plate(3.8f, 0.56f, 0.24f, new Color(0.85f, 0.7f, 0.3f), new Color(0.5f, 0.36f, 0.12f)), L, 5, 1f, Color.white);
        _liquid = VcKit.Spr(_f, VcArt.Plate(3.5f, 0.34f, 0.17f, new Color(0.8f, 1f, 0.45f), new Color(0.45f, 0.7f, 0.2f)), L, 6, 1f, Color.white);
        for (int s = -1; s <= 1; s += 2)
            MatchKit.Box(_f, L + new Vector2(s * 0.34f, 0f), new Vector2(0.035f, 0.34f), new Color(0.1f, 0.2f, 0.05f, 0.9f), 7);
        _bubble = VcKit.Spr(_f, VcArt.Disc(), L, 8, 0.3f, Color.white);
        MatchKit.Box(_f, L + new Vector2(0f, 0.1f), new Vector2(3.3f, 0.04f), new Color(1f, 1f, 1f, 0.3f), 9);
        // Deck auf dem Drehpunkt, darauf die Kiste
        MatchKit.Symbol(_f, Pivot + new Vector2(0f, -0.42f), 0, 0.75f, new Color(0.3f, 0.33f, 0.4f), 5);
        VcKit.Spr(_f, VcArt.Plate(VcKit.HW * 2f + 0.18f, 0.4f, 0.02f, new Color(0.35f, 0.38f, 0.45f), new Color(0.18f, 0.2f, 0.25f)), new Vector2(c.x, c.y - VcKit.HH + 0.12f), 4, 1f, Color.white);
        _deck = VcKit.Node(_f, Pivot);
        VcKit.Spr(_deck, VcArt.Plate(4.7f, 0.22f, 0.06f, new Color(0.72f, 0.52f, 0.3f), new Color(0.4f, 0.26f, 0.13f)), Vector2.zero, 6, 1f, Color.white);
        for (int s = -1; s <= 1; s += 2)
            VcKit.Spr(_deck, VcArt.Plate(0.12f, 0.5f, 0.04f, new Color(0.7f, 0.73f, 0.78f), new Color(0.33f, 0.35f, 0.41f)), new Vector2(s * 2.25f, 0.3f), 7, 1f, Color.white);
        MatchKit.Box(_deck, new Vector2(0f, 0.15f), new Vector2(4.4f, 0.04f), new Color(0.15f, 0.16f, 0.2f), 7);
        _crate = VcKit.Spr(_deck, VcArt2.Crate(), new Vector2(0f, 0.46f), 8, 0.66f, Color.white).transform;
        VcKit.Spr(_f, VcArt.Disc(), Pivot, 9, 0.2f, new Color(0.8f, 0.83f, 0.88f));
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        var c = VcKit.C;
        _dist = Mathf.Clamp((Mathf.PerlinNoise(_t * 0.45f, 3.1f) - 0.5f) * 3.4f, -1f, 1f);
        _bumpT -= dt;
        if (_bumpT <= 0f)
        {
            _w += (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.9f, 1.5f);
            _bumpT = Random.Range(3f, 5f); _shake = 0.25f;
            AtlasMaps.Sfx("creak", 0.3f);
        }
        if (down) { _grabbed = true; _c = Mathf.MoveTowards(_c, Mathf.Clamp((mouse.x - c.x) / Rail, -1f, 1f), 2.8f * dt); }
        else _c = Mathf.Clamp(_c + _tau * 0.6f * dt, -1f, 1f);                 // losgelassen rutscht die Kiste zur tiefen Seite
        _w += (2.2f * _dist + 3f * _c - 1.2f * _w - 0.6f * _tau) * dt;
        _tau += _w * dt;
        if (Mathf.Abs(_tau) > 1.3f) { _tau = Mathf.Sign(_tau) * 1.3f; _w = 0f; }

        bool level = Mathf.Abs(_tau) < ZoneT;
        _deck.localEulerAngles = new Vector3(0f, 0f, -_tau * 13f);
        _crate.localPosition = new Vector3(_c * Rail, 0.46f, _crate.localPosition.z);
        _bubble.transform.localPosition = new Vector3(L.x - Mathf.Clamp(_tau, -1f, 1f) * 1.55f, L.y, _bubble.transform.localPosition.z);
        _bubble.color = level ? new Color(0.95f, 1f, 0.9f) : new Color(1f, 0.75f, 0.4f);
        _liquid.color = level ? Color.white : new Color(1f, 0.85f, 0.7f);
        if (Random.value < dt * 3.5f)
            _bits.Add(AtlasVanillaCrisis.SmokeSprite(Random.Range(0, 2)), new Vector2(c.x + VcKit.HW - 0.5f, c.y + Random.Range(-0.9f, 0.6f)), new Vector2(-Random.Range(1.3f, 1.9f), 0f),
                2.6f, Random.Range(0.5f, 0.9f), 1f, new Color(1f, 1f, 1f, 0.4f), new Color(1f, 1f, 1f, 0f), 3);
        VcKit.Shake(_f, ref _shake, dt);
        _bits.Tick(dt);

        _meter.Value = Mathf.Clamp01(_meter.Value + (level ? 0.25f : -0.3f) * dt);
        string msg = !_grabbed ? "HOLD AND DRAG THE CRATE AGAINST THE TILT" : _meter.Above ? "LEVEL" : level ? "HOLD IT THERE" : _tau > 0f ? "LISTING RIGHT" : "LISTING LEFT";
        _meter.Tick(dt, _meter.Above, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        float want = Mathf.Clamp(-(2.2f * _dist + 1.5f * _tau + 0.8f * _w) / 3f, -1f, 1f);
        mouse = new Vector2(VcKit.C.x + want * Rail, Pivot.y + 0.4f);
        down = true;
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Seilspannung (Turbulence)

internal sealed class VcRopeMechanic : IAtlasMechanic
{
    public string Name => "vcrope";
    const float Band = 0.125f, GaugeH = 2.6f;
    static float Gx => VcKit.C.x - 2.15f;
    static float G0 => VcKit.C.y - GaugeH / 2f;
    static Vector2 Drum => new(VcKit.C.x - 0.75f, VcKit.C.y - 0.9f);
    static Vector2 Pulley => new(VcKit.C.x + 1.25f, VcKit.C.y + 1.22f);
    private Transform _f, _drum, _load, _marker;
    private SpriteRenderer _band;
    private LineRenderer _rope1, _rope2;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _ten = 0.2f, _bc = 0.5f, _bcGoal = 0.5f, _bcT = 2f, _joltT = 3f, _amp = 20f, _snapT = -9f, _shake;
    private bool _held;

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "GRIP", 0.4f, CrisisLink.CrankTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.24f, 0.22f, 0.24f), new Color(0.1f, 0.09f, 0.11f)), false);
        var c = VcKit.C;
        var steelT = new Color(0.72f, 0.75f, 0.8f); var steelB = new Color(0.33f, 0.35f, 0.41f);
        // Spannungsanzeige links: gruenes Band wandert, die Marke ist die Spannung
        VcKit.Spr(_f, VcArt.Plate(0.56f, GaugeH + 0.2f, 0.1f, new Color(0.3f, 0.32f, 0.37f), new Color(0.15f, 0.16f, 0.2f)), new Vector2(Gx, c.y), 4, 1f, Color.white);
        MatchKit.Box(_f, new Vector2(Gx, c.y), new Vector2(0.36f, GaugeH), new Color(0.03f, 0.04f, 0.06f), 5);
        MatchKit.Box(_f, new Vector2(Gx, G0 + GaugeH - 0.06f), new Vector2(0.36f, 0.12f), new Color(0.95f, 0.25f, 0.2f), 6);
        _band = MatchKit.Box(_f, new Vector2(Gx, c.y), new Vector2(0.36f, GaugeH * Band * 2f), new Color(0.36f, 0.85f, 0.46f), 6);
        _marker = VcKit.Node(_f, new Vector2(Gx, c.y));
        MatchKit.Box(_marker, Vector2.zero, new Vector2(0.52f, 0.06f), Color.white, 8);
        MatchKit.Symbol(_marker, new Vector2(0.36f, 0f), 2, 0.14f, Color.white, 8);
        MatchKit.Text(_f, new Vector2(Gx, G0 - 0.02f - 0.2f), "TENSION", 0.8f, new Color(0.8f, 0.8f, 0.85f), 8);
        // Winde, Umlenkrolle, Ladung
        VcKit.Spr(_f, VcArt.Plate(VcKit.HW * 2f + 0.18f, 0.4f, 0.02f, new Color(0.35f, 0.33f, 0.36f), new Color(0.17f, 0.16f, 0.19f)), new Vector2(c.x, c.y - VcKit.HH + 0.12f), 4, 1f, Color.white);
        VcKit.Spr(_f, VcArt.Plate(1.2f, 0.5f, 0.06f, steelT, steelB), Drum + new Vector2(0f, -0.42f), 5, 1f, Color.white);
        VcKit.Spr(_f, VcArt.Disc(), Drum, 6, 0.86f, new Color(0.5f, 0.36f, 0.2f));
        _drum = VcKit.Spr(_f, VcArt2.Wheel(), Drum, 7, 0.98f, new Color(0.8f, 0.83f, 0.88f)).transform;
        VcKit.Spr(_f, VcArt.Plate(0.14f, 0.4f, 0.03f, steelT, steelB), Pulley + new Vector2(0f, 0.2f), 5, 1f, Color.white);
        _rope1 = MatchKit.Line(_f, Color.white, 0.055f, 8, 14);
        _rope2 = MatchKit.Line(_f, Color.white, 0.055f, 8, 2);
        VcKit.Spr(_f, VcArt.Disc(), Pulley, 9, 0.34f, new Color(0.75f, 0.78f, 0.84f));
        _load = VcKit.Node(_f, Pulley);
        VcKit.Spr(_load, VcArt2.Crate(), new Vector2(0f, -0.4f), 9, 0.8f, Color.white);
        MatchKit.Box(_load, new Vector2(0f, 0.02f), new Vector2(0.5f, 0.05f), new Color(0.2f, 0.2f, 0.22f), 10);
        _bits = new VcBits(_f);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        if (down) _held = true;
        float mul = Mathf.Lerp(1f, 1.3f, Mathf.Clamp01(_t / 30f));
        _bcT -= dt;
        if (_bcT <= 0f) { _bcGoal = Random.Range(0.25f, 0.72f); _bcT = Random.Range(1.6f, 3f); }
        _bc = Mathf.MoveTowards(_bc, _bcGoal, 0.22f * mul * dt);
        _ten += (down ? 0.7f : -0.5f) * dt;
        _joltT -= dt;
        if (_joltT <= 0f)
        {
            _ten += (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.12f, 0.2f);
            _joltT = Random.Range(2.5f, 4f); _shake = 0.25f;
            AtlasMaps.Sfx("creak", 0.3f);
        }
        if (_ten >= 1f)
        {
            _ten = 0.3f; _snapT = _t; _shake = 0.35f; _meter.Value = 0f;
            _bits.Burst(AtlasVanillaCrisis.SoftSprite(), Drum + new Vector2(0f, 0.45f), 12, 0.8f, 2.6f, 0.45f, 0.14f, 0.02f, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.4f, 0.1f, 0f), 12, 3f);
            AtlasMaps.Sfx("clack", 0.35f);
        }
        _ten = Mathf.Max(0f, _ten);
        bool inBand = Mathf.Abs(_ten - _bc) <= Band, tight = _ten > _bc + Band;
        _amp = Mathf.MoveTowards(_amp, inBand ? 3f : 28f, (inBand ? 18f : 12f) * dt);
        float swing = _amp * Mathf.Sin(_t * 2.6f);
        if (_ten > 0.01f) _drum.Rotate(0f, 0f, (down ? -220f : 150f) * dt);

        _band.transform.localPosition = new Vector3(Gx, G0 + _bc * GaugeH, _band.transform.localPosition.z);
        _band.color = inBand ? new Color(0.5f, 1f, 0.6f) : new Color(0.3f, 0.7f, 0.4f);
        _marker.localPosition = new Vector3(Gx, G0 + _ten * GaugeH, 0f);

        // Seil: schlaff haengt es durch, zu straff zittert es rot
        var a = Drum + new Vector2(0f, 0.43f);
        var b = Pulley + new Vector2(-0.12f, 0.1f);
        float sag = Mathf.Max(0f, _bc - Band - _ten) * 1.6f, buzz = tight ? 0.025f * Mathf.Sin(_t * 70f) : 0f;
        var dirAb = (b - a).normalized; var perp = new Vector2(-dirAb.y, dirAb.x);
        for (int i = 0; i < 14; i++)
        {
            float k = i / 13f, bow = 4f * k * (1f - k);
            MatchKit.Set(_rope1, i, Vector2.Lerp(a, b, k) + Vector2.down * sag * bow + perp * buzz * Mathf.Sin(k * Mathf.PI * 3f), 8);
        }
        var ropeCol = tight ? Color.Lerp(new Color(0.85f, 0.72f, 0.5f), new Color(1f, 0.3f, 0.2f), Mathf.Clamp01((_ten - _bc - Band) / 0.2f + 0.4f)) : new Color(0.85f, 0.72f, 0.5f);
        VcKit.Tint(_rope1, ropeCol); VcKit.Tint(_rope2, ropeCol);
        float len = 0.75f - 0.3f * _ten;
        _load.localPosition = new Vector3(Pulley.x + 0.12f, Pulley.y, 0f) + Quaternion.Euler(0f, 0f, swing) * new Vector3(0f, -len, 0f);
        _load.localEulerAngles = new Vector3(0f, 0f, swing);
        MatchKit.Set(_rope2, 0, Pulley + new Vector2(0.12f, 0f), 8);
        MatchKit.Set(_rope2, 1, (Vector2)_load.localPosition, 8);
        VcKit.Shake(_f, ref _shake, dt);
        _bits.Tick(dt);

        _meter.Value = Mathf.Clamp01(_meter.Value + (inBand ? 0.3f : -0.35f) * dt);
        string msg = _t - _snapT < 1.2f ? "CABLE SLIPPED" : !_held ? "HOLD TO WINCH, RELEASE TO SLACKEN" : inBand ? (_meter.Above ? "TENSION GOOD" : "HOLD IT THERE") : tight ? "TOO TIGHT: RELEASE" : "TOO SLACK: HOLD";
        _meter.Tick(dt, _meter.Above, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = VcKit.C;
        down = _ten < _bc;
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Wellenform (Comms Chaos)

internal sealed class VcWaveMechanic : IAtlasMechanic
{
    public string Name => "vcwave";
    const int Pts = 72, Dots = 28;
    const float SW = 4.3f, SH = 2.15f, Lock = 0.09f;
    static Vector2 S => new(VcKit.C.x + 0.32f, VcKit.C.y + 0.3f);
    static float Ax => VcKit.C.x - 2.3f;
    static float Ay0 => S.y - 0.95f;
    static float Ay1 => S.y + 0.8f;
    static float Fy => VcKit.C.y - 1.28f;
    static float Fx0 => S.x - 2f;
    static float Fx1 => S.x + 2f;
    private Transform _f, _knobA, _knobF;
    private LineRenderer _target, _mine, _glow;
    private readonly SpriteRenderer[] _dots = new SpriteRenderer[Dots];
    private SpriteRenderer _lamp;
    private VcMeter _meter;
    private float _t, _a = 0.5f, _fq = 0.5f, _ta, _tf, _ga, _gf, _goalT = 3f, _dingT = -9f;
    private int _grab = -1, _simGrab = -1;
    private bool _ever, _wasLocked;

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "SIGNAL", 0.6f, CrisisLink.LeverTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.2f, 0.22f, 0.25f), new Color(0.1f, 0.11f, 0.13f)), false);
        var c = VcKit.C; var s = S;
        var dark = VcArt.Plate(0.18f, Ay1 - Ay0 + 0.3f, 0.08f, new Color(0.04f, 0.05f, 0.06f), new Color(0.09f, 0.1f, 0.12f));
        // Oszilloskop
        VcKit.Spr(_f, VcArt.Plate(SW + 0.2f, SH + 0.2f, 0.12f, new Color(0.42f, 0.45f, 0.5f), new Color(0.22f, 0.24f, 0.28f)), s, 3, 1f, Color.white);
        VcKit.Spr(_f, VcArt.Plate(SW, SH, 0.08f, new Color(0.02f, 0.11f, 0.08f), new Color(0.01f, 0.05f, 0.04f)), s, 4, 1f, Color.white);
        for (int i = 1; i < 10; i++)
            MatchKit.Box(_f, new Vector2(s.x - SW / 2f + SW * i / 10f, s.y), new Vector2(0.012f, SH - 0.1f), new Color(0.4f, 1f, 0.6f, i == 5 ? 0.3f : 0.13f), 5);
        for (int i = 1; i < 6; i++)
            MatchKit.Box(_f, new Vector2(s.x, s.y - SH / 2f + SH * i / 6f), new Vector2(SW - 0.1f, 0.012f), new Color(0.4f, 1f, 0.6f, i == 3 ? 0.3f : 0.13f), 5);
        _target = MatchKit.Line(_f, new Color(1f, 0.85f, 0.35f, 0.55f), 0.05f, 6, Pts);
        _glow = MatchKit.Line(_f, new Color(0.4f, 1f, 0.6f, 0.18f), 0.18f, 7, Pts);
        _mine = MatchKit.Line(_f, new Color(0.7f, 1f, 0.8f), 0.055f, 8, Pts);
        var soft = AtlasVanillaCrisis.SoftSprite();
        for (int i = 0; i < Dots; i++) _dots[i] = VcKit.Spr(_f, soft, s, 9, 0.08f, new Color(1f, 1f, 1f, 0f));
        _lamp = VcKit.Spr(_f, VcArt.Disc(), new Vector2(s.x + SW / 2f - 0.2f, s.y + SH / 2f - 0.2f), 9, 0.16f, Color.red);
        // Regler
        VcKit.Spr(_f, dark, new Vector2(Ax, (Ay0 + Ay1) / 2f), 4, 1f, Color.white);
        var darkH = VcArt.Plate(Fx1 - Fx0 + 0.3f, 0.18f, 0.08f, new Color(0.04f, 0.05f, 0.06f), new Color(0.09f, 0.1f, 0.12f));
        VcKit.Spr(_f, darkH, new Vector2((Fx0 + Fx1) / 2f, Fy), 4, 1f, Color.white);
        for (int i = 0; i <= 8; i++)
        {
            MatchKit.Box(_f, new Vector2(Ax + 0.2f, Mathf.Lerp(Ay0, Ay1, i / 8f)), new Vector2(0.1f, 0.015f), new Color(1f, 1f, 1f, 0.4f), 5);
            MatchKit.Box(_f, new Vector2(Mathf.Lerp(Fx0, Fx1, i / 8f), Fy + 0.2f), new Vector2(0.015f, 0.1f), new Color(1f, 1f, 1f, 0.4f), 5);
        }
        MatchKit.Text(_f, new Vector2(Ax, Ay1 + 0.32f), "AMP", 0.85f, new Color(0.8f, 0.82f, 0.86f), 6);
        MatchKit.Text(_f, new Vector2(Fx0 - 0.5f, Fy), "FREQ", 0.85f, new Color(0.8f, 0.82f, 0.86f), 6);
        _knobA = Knob(new Color(1f, 0.78f, 0.3f));
        _knobF = Knob(new Color(1f, 0.78f, 0.3f));
        _ta = Random.value < 0.5f ? Random.Range(0.08f, 0.25f) : Random.Range(0.75f, 0.92f);
        _tf = Random.value < 0.5f ? Random.Range(0.08f, 0.25f) : Random.Range(0.75f, 0.92f);
        _ga = _ta; _gf = _tf;
    }

    private Transform Knob(Color col)
    {
        var n = VcKit.Node(_f, Vector2.zero);
        VcKit.Spr(n, AtlasVanillaCrisis.SoftSprite(), new Vector2(0.03f, -0.04f), 9, 0.6f, new Color(0f, 0f, 0f, 0.5f));
        VcKit.Spr(n, VcArt.Disc(), Vector2.zero, 10, 0.42f, col);
        VcKit.Spr(n, VcArt.Disc(), Vector2.zero, 11, 0.16f, new Color(0.25f, 0.2f, 0.12f));
        return n;
    }

    private Vector2 PosA(float a) => new(Ax, Mathf.Lerp(Ay0, Ay1, a));
    private Vector2 PosF(float f) => new(Mathf.Lerp(Fx0, Fx1, f), Fy);

    private void Wave(LineRenderer lr, float a, float f, float noise, int order)
    {
        var s = S;
        float amp = (0.16f + 0.74f * a) * (SH / 2f - 0.12f), cyc = 1.5f + 4f * f;
        for (int i = 0; i < Pts; i++)
        {
            float k = i / (float)(Pts - 1);
            float y = amp * Mathf.Sin(Mathf.PI * 2f * cyc * (k - 0.5f) + _t * 2.5f);
            if (noise > 0f) y = Mathf.Clamp(y + Random.Range(-1f, 1f) * noise, -SH / 2f + 0.08f, SH / 2f - 0.08f);
            MatchKit.Set(lr, i, new Vector2(s.x - SW / 2f + 0.1f + k * (SW - 0.2f), s.y + y), order);
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        float mul = Mathf.Lerp(1f, 1.3f, Mathf.Clamp01(_t / 30f));
        _goalT -= dt;
        if (_goalT <= 0f) { _ga = Random.Range(0.08f, 0.92f); _gf = Random.Range(0.08f, 0.92f); _goalT = Random.Range(2.5f, 4.5f); }
        _ta = Mathf.MoveTowards(_ta, _ga, 0.07f * mul * dt);
        _tf = Mathf.MoveTowards(_tf, _gf, 0.07f * mul * dt);

        if (pressed)
        {
            if (Mathf.Abs(mouse.x - Ax) < 0.4f && mouse.y > Ay0 - 0.3f && mouse.y < Ay1 + 0.3f) _grab = 0;
            else if (Mathf.Abs(mouse.y - Fy) < 0.35f && mouse.x > Fx0 - 0.3f && mouse.x < Fx1 + 0.3f) _grab = 1;
            if (_grab >= 0) { _ever = true; AtlasMaps.Sfx("click", 0.2f); }
        }
        if (!down) _grab = -1;
        if (_grab == 0) _a = Mathf.InverseLerp(Ay0, Ay1, mouse.y);
        if (_grab == 1) _fq = Mathf.InverseLerp(Fx0, Fx1, mouse.x);

        float da = Mathf.Abs(_a - _ta), df = Mathf.Abs(_fq - _tf);
        bool locked = da < Lock && df < Lock;
        float match = 1f - Mathf.Clamp01((da + df) / 0.44f), nz = 1f - match;
        if (locked && !_wasLocked && _t - _dingT > 2f) { AtlasMaps.Sfx("ding", 0.25f); _dingT = _t; }
        _wasLocked = locked;

        Wave(_target, _ta, _tf, 0f, 6);
        Wave(_mine, _a, _fq, nz * 0.22f, 8);
        for (int i = 0; i < Pts; i++) _glow.SetPosition(i, _mine.GetPosition(i));
        var col = locked ? new Color(0.6f, 1f, 0.75f) : Color.Lerp(new Color(0.6f, 1f, 0.75f), new Color(1f, 0.55f, 0.35f), nz);
        VcKit.Tint(_mine, col);
        VcKit.Tint(_glow, new Color(col.r, col.g, col.b, locked ? 0.3f : 0.14f));
        var s = S;
        for (int i = 0; i < Dots; i++)
        {
            _dots[i].transform.localPosition = new Vector3(s.x + Random.Range(-SW / 2f + 0.1f, SW / 2f - 0.1f), s.y + Random.Range(-SH / 2f + 0.1f, SH / 2f - 0.1f), _dots[i].transform.localPosition.z);
            _dots[i].color = new Color(0.8f, 1f, 0.85f, nz * Random.Range(0.2f, 0.7f));
        }
        _lamp.color = locked ? new Color(0.3f, 1f, 0.5f) : new Color(1f, 0.25f, 0.2f, 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(_t * 6f)));
        var pa = PosA(_a); var pf = PosF(_fq);
        _knobA.localPosition = new Vector3(pa.x, pa.y, 0f);
        _knobF.localPosition = new Vector3(pf.x, pf.y, 0f);
        _knobA.localScale = Vector3.one * (_grab == 0 ? 1.15f : 1f);
        _knobF.localScale = Vector3.one * (_grab == 1 ? 1.15f : 1f);

        _meter.Value = Mathf.MoveTowards(_meter.Value, match, dt * 2f);
        string msg = locked ? "SIGNAL LOCKED" : !_ever ? "DRAG THE SLIDERS UNTIL THE WAVES MATCH" : da > df ? "ADJUST AMP" : "ADJUST FREQ";
        _meter.Tick(dt, locked, msg);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        float da = Mathf.Abs(_a - _ta), df = Mathf.Abs(_fq - _tf);
        if (_simGrab < 0)
        {
            mouse = VcKit.C; down = false;
            if (Mathf.Max(da, df) < 0.03f) return;
            _simGrab = da > df ? 0 : 1;
            mouse = _simGrab == 0 ? PosA(_a) : PosF(_fq);
            down = true;
            return;
        }
        mouse = _simGrab == 0 ? PosA(_ta) : PosF(_tf);
        down = (_simGrab == 0 ? da : df) > 0.01f;
        if (!down) _simGrab = -1;
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}
