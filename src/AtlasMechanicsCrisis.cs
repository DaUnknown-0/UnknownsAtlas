// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele der Krisen auf Vanilla-Karten (AtlasVanillaCrisis). Sie melden wie Hebel und Kurbel nur
// "Station wird gerade richtig bedient an/aus" (CrisisLink.SetInput), am Netzcode aendert sich nichts.
//
// Diese Datei: der Baukasten (VcArt, VcKit, VcBits, VcMeter) und die ersten drei Minispiele.
//
//   vcturret  Meteor Shower, Geschuetz: Meteore fallen auf die Huelle, Fadenkreuz fuehren und schiessen. Treffer
//             fuellen die Anzeige LOCK, ein Einschlag leert sie.
//   vcshield  Meteor Shower, Schild: ein Schildbogen dreht um den Generator, die Maus zieht ihn in die Einschlaege.
//   vcfuses   Blackout: dunkler Sicherungskasten, die Maus ist die Taschenlampe. Ausgeloeste Sicherungen suchen und
//             zuruecksetzen; es springen laufend neue heraus, ein Griff an eine heile Sicherung loest sie aus.
//
// Die uebrigen neun stehen in AtlasMechanicsCrisis2.cs. Grafik entsteht zur Laufzeit (kein Asset-Release noetig).

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

/// <summary>Gezeichnete Bauteile: Platten mit Fase, Rahmen, Kugeln, Ringe. Einmal je Form erzeugt, dann getoent.</summary>
internal static class VcArt
{
    public const float Ppu = 64f;
    private static string K(Color c) => $"{(int)(c.r * 255f):X2}{(int)(c.g * 255f):X2}{(int)(c.b * 255f):X2}{(int)(c.a * 255f):X2}";

    /// <summary>Abstand zur Kante eines abgerundeten Rechtecks (negativ = innen).</summary>
    public static float Sd(float x, float y, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(x) - hw + r, qy = Mathf.Abs(y) - hh + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Min(Mathf.Max(qx, qy), 0f) + Mathf.Sqrt(ox * ox + oy * oy) - r;
    }

    /// <summary>Platte in Weltgroesse: Verlauf von unten nach oben, helle Fase oben, dunkle unten, dunkler Rand.</summary>
    public static Sprite Plate(float w, float h, float r, Color top, Color bottom)
    {
        int pw = Mathf.Max(8, Mathf.RoundToInt(w * Ppu)), ph = Mathf.Max(8, Mathf.RoundToInt(h * Ppu));
        return AtlasVanillaCrisis.MakeSprite($"vcplate{pw}x{ph}r{r:F2}{K(top)}{K(bottom)}", pw, ph, w, (u, v) =>
        {
            float d = Sd((u - 0.5f) * w, (v - 0.5f) * h, w / 2f, h / 2f, r), px = 1f / Ppu;
            var c = Color.Lerp(bottom, top, v);
            float edge = Mathf.Clamp01(1f + d / 0.06f);
            float bev = edge * edge * (v - 0.5f) * 2f * 0.22f;
            c.r += bev; c.g += bev; c.b += bev;
            if (d > -px * 1.6f) { c.r *= 0.4f; c.g *= 0.4f; c.b *= 0.4f; }
            c.a *= Mathf.Clamp01(0.5f - d / px);
            return c;
        });
    }

    /// <summary>Rahmen um eine Oeffnung w x h (Randbreite t) mit Schlagschatten nach innen.</summary>
    public static Sprite Frame(float w, float h, float t)
    {
        float fw = w + 2f * t, fh = h + 2f * t;
        int pw = Mathf.RoundToInt(fw * Ppu), ph = Mathf.RoundToInt(fh * Ppu);
        return AtlasVanillaCrisis.MakeSprite($"vcframe{pw}x{ph}", pw, ph, fw, (u, v) =>
        {
            float x = (u - 0.5f) * fw, y = (v - 0.5f) * fh, px = 1f / Ppu;
            float dOut = Sd(x, y, fw / 2f, fh / 2f, 0.12f), dIn = Sd(x, y, w / 2f, h / 2f, 0.05f);
            if (dIn < 0f)
            {
                float sh = Mathf.Clamp01(1f + dIn / 0.32f);
                return new Color(0f, 0f, 0f, sh * sh * 0.6f);
            }
            float k = Mathf.Clamp01(dIn / t);
            float shade = 0.27f + 0.2f * Mathf.Sin(k * Mathf.PI) + (v - 0.5f) * 0.1f;
            if (dIn < px * 1.6f || dOut > -px * 1.6f) shade *= 0.35f;
            return new Color(shade * 0.86f, shade * 0.95f, shade * 1.1f, Mathf.Clamp01(0.5f - dOut / px));
        });
    }

    /// <summary>Bildschirmzeilen fuer Schirme (Geschuetz, Schild, Oszilloskop).</summary>
    public static Sprite Scan(float w, float h)
    {
        int pw = 8, ph = Mathf.RoundToInt(h * Ppu);
        var s = AtlasVanillaCrisis.MakeSprite($"vcscan{ph}", pw, ph, pw / Ppu, (u, v) =>
            new Color(0f, 0f, 0f, (int)(v * ph) % 4 == 0 ? 0.16f : 0f));
        return s;
    }

    /// <summary>Kugel mit Licht von links oben und dunklem Rand, weiss (Knoepfe, Lampen, Naben).</summary>
    public static Sprite Disc() => AtlasVanillaCrisis.MakeSprite("vcdisc", 64, 64, 1f, (u, v) =>
    {
        float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
        float l = Mathf.Clamp01(0.66f + 0.34f * (-x * 0.5f + y * 0.75f));
        float sx = x + 0.35f, sy = y - 0.4f;
        float spec = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(sx * sx + sy * sy) / 0.5f), 2f) * 0.4f;
        float s = l * (r > 0.86f ? 0.5f : 1f) + spec;
        return new Color(s, s, s, Mathf.Clamp01((1f - r) * 32f));
    });

    /// <summary>Ring, weiss; t = Dicke als Anteil des Radius.</summary>
    public static Sprite Ring(float t) => AtlasVanillaCrisis.MakeSprite($"vcring{t:F2}", 128, 128, 1f, (u, v) =>
    {
        float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
        return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * 40f) * Mathf.Clamp01((r - (1f - t)) * 40f));
    });

    /// <summary>Weltraum mit Nebelschwaden, so gross wie das Spielfeld.</summary>
    public static Sprite Space() => AtlasVanillaCrisis.MakeSprite("vcspace", 224, 140, VcKit.HW * 2f + 0.18f, (u, v) =>
    {
        float n = AtlasVanillaCrisis.Fbm(u * 3f + 1.7f, v * 2f + 5.2f, 3), m = AtlasVanillaCrisis.Fbm(u * 2f + 9f, v * 3f + 2f, 3);
        float a = AtlasVanillaCrisis.Smooth(0.42f, 0.8f, n), b = AtlasVanillaCrisis.Smooth(0.5f, 0.85f, m);
        return new Color(0.015f + 0.11f * a + 0.01f * b, 0.02f + 0.03f * a + 0.09f * b, 0.06f + 0.16f * a + 0.12f * b, 1f);
    });

    /// <summary>Flamme (Tropfenform, Spitze oben), 0,6 x 1,0, heller Kern.</summary>
    public static Sprite Flame() => AtlasVanillaCrisis.MakeSprite("vcflame", 48, 80, 0.6f, (u, v) =>
    {
        float x = Mathf.Abs(u - 0.5f) * 2f;
        float k = (0.32f - v) / 0.32f;
        float w = v < 0.32f ? Mathf.Sqrt(Mathf.Max(0f, 1f - k * k)) : Mathf.Pow(Mathf.Max(0f, 1f - (v - 0.32f) / 0.68f), 0.8f);
        float e = x / Mathf.Max(0.02f, w * 0.85f);
        float core = AtlasVanillaCrisis.Smooth(0.75f, 0f, e) * (1f - v * 0.55f);
        return new Color(1f, 0.5f + 0.5f * core, 0.12f + 0.8f * core, AtlasVanillaCrisis.Smooth(1f, 0.5f, e));
    });
}

internal static class VcKit
{
    /// <summary>Spielfeld auf der Tafel: Mitte und halbe Groesse (rechts daneben steht die Anzeige).</summary>
    public static readonly Vector2 C = new(-0.35f, -0.15f);
    public const float HW = 2.65f, HH = 1.6f;

    public static Sprite Bg(Color top, Color bottom) => VcArt.Plate(HW * 2f + 0.18f, HH * 2f + 0.18f, 0.02f, top, bottom);

    /// <summary>Spielfeld mit Hintergrund, Rahmen und Innenschatten; alles Bewegliche haengt am Rueckgabewert.</summary>
    public static Transform Field(Transform root, Sprite bg, bool screen)
    {
        var go = new GameObject("field") { layer = 5 };
        go.transform.SetParent(root, false);
        Spr(go.transform, bg, C, 2, 1f, Color.white);
        if (screen) Spr(root, VcArt.Scan(HW * 2f, HH * 2f), C, 16, 1f, Color.white).transform.localScale = new Vector3(HW * 2f / (8f / VcArt.Ppu), 1f, 1f);
        Spr(root, VcArt.Frame(HW * 2f, HH * 2f, 0.17f), C, 17, 1f, Color.white);
        return go.transform;
    }

    public static SpriteRenderer Spr(Transform parent, Sprite s, Vector2 pos, int order, float size, Color c)
    {
        var go = new GameObject("vc") { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, -order * 0.01f);
        go.transform.localScale = new Vector3(size, size, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s; sr.color = c; sr.sortingOrder = order;
        return sr;
    }

    public static Transform Node(Transform parent, Vector2 pos)
    {
        var go = new GameObject("node") { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        return go.transform;
    }

    public static void Stars(Transform f, int n)
    {
        var soft = AtlasVanillaCrisis.SoftSprite();
        for (int i = 0; i < n; i++)
        {
            var p = C + new Vector2(Random.Range(-HW + 0.1f, HW - 0.1f), Random.Range(-HH + 0.1f, HH - 0.1f));
            float b = Random.Range(0.35f, 1f);
            Spr(f, soft, p, 3, Random.Range(0.04f, 0.1f), new Color(0.8f + 0.2f * b, 0.85f, 1f, b));
        }
    }

    public static void Tint(LineRenderer lr, Color c) { if (lr != null) lr.startColor = lr.endColor = c; }

    public static void SetArc(LineRenderer lr, Vector2 c, float r, float a0, float a1, int order)
    {
        int n = lr.positionCount - 1;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
            MatchKit.Set(lr, i, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, order);
        }
    }

    public static Vector2 Dir(float deg) => new(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

    public static bool Inside(Vector2 p, float pad = 0f) => Mathf.Abs(p.x - C.x) < HW - pad && Mathf.Abs(p.y - C.y) < HH - pad;

    public static Vector2 Clamp(Vector2 p, float pad) =>
        new(Mathf.Clamp(p.x, C.x - HW + pad, C.x + HW - pad), Mathf.Clamp(p.y, C.y - HH + pad, C.y + HH - pad));

    /// <summary>Ruck: das Spielfeld zittert kurz im Rahmen.</summary>
    public static void Shake(Transform f, ref float left, float dt)
    {
        left -= dt;
        f.localPosition = left > 0f ? (Vector3)(Random.insideUnitCircle * 0.07f * Mathf.Clamp01(left / 0.3f)) : Vector3.zero;
    }

    public static bool Gone() => !CrisisLink.Active() && AtlasMinigame.DiagStep < 0;
}

/// <summary>Kurzlebige Teilchen im Minispiel (Funken, Splitter, Rauch).</summary>
internal sealed class VcBits
{
    private sealed class Bit
    {
        public SpriteRenderer Sr; public Vector2 Pos, Vel; public float Age, Life, S0, S1, Grav, Aspect; public Color C0, C1;
    }
    private readonly List<Bit> _bits = new();
    private readonly Transform _root;
    public VcBits(Transform root) => _root = root;
    public int Count => _bits.Count;

    /// <param name="rot">Drehung in Grad; NaN = zufaellig.</param>
    /// <param name="aspect">Breite zu Hoehe (Striche: laenger als hoch).</param>
    public void Add(Sprite s, Vector2 pos, Vector2 vel, float life, float s0, float s1, Color c0, Color c1, int order, float grav = 0f, float rot = float.NaN, float aspect = 1f)
    {
        if (_bits.Count >= 140) return;
        var sr = VcKit.Spr(_root, s, pos, order, s0, c0);
        sr.transform.localEulerAngles = new Vector3(0f, 0f, float.IsNaN(rot) ? Random.Range(0f, 360f) : rot);
        sr.transform.localScale = new Vector3(s0 * aspect, s0, 1f);
        _bits.Add(new Bit { Sr = sr, Pos = pos, Vel = vel, Life = life, S0 = s0, S1 = s1, C0 = c0, C1 = c1, Grav = grav, Aspect = aspect });
    }

    public void Burst(Sprite s, Vector2 pos, int n, float vMin, float vMax, float life, float s0, float s1, Color c0, Color c1, int order, float grav = 0f)
    {
        for (int i = 0; i < n; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Add(s, pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(vMin, vMax), life * Random.Range(0.7f, 1.2f), s0, s1, c0, c1, order, grav);
        }
    }

    public void Tick(float dt)
    {
        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            var b = _bits[i];
            b.Age += dt;
            if (b.Age >= b.Life || b.Sr == null)
            {
                if (b.Sr != null) Object.Destroy(b.Sr.gameObject);
                _bits.RemoveAt(i);
                continue;
            }
            float k = b.Age / b.Life;
            b.Vel.y -= b.Grav * dt;
            b.Pos += b.Vel * dt;
            var t = b.Sr.transform;
            t.localPosition = new Vector3(b.Pos.x, b.Pos.y, t.localPosition.z);
            float s = Mathf.Lerp(b.S0, b.S1, k);
            t.localScale = new Vector3(s * b.Aspect, s, 1f);
            // Am Feldrand ausblenden, damit nichts ueber den Rahmen hinaus sichtbar bleibt.
            var col = Color.Lerp(b.C0, b.C1, k);
            float edge = Mathf.Min(VcKit.HW - Mathf.Abs(b.Pos.x - VcKit.C.x), VcKit.HH - Mathf.Abs(b.Pos.y - VcKit.C.y));
            col.a *= Mathf.Clamp01((edge - 0.35f * s + 0.2f) / 0.15f);
            b.Sr.color = col;
        }
    }
}

/// <summary>Tafel, Titel, Stoerungsbalken und die senkrechte Anzeige rechts; meldet die Station an oder ab.</summary>
internal sealed class VcMeter
{
    const float X = 2.78f, Y0 = -1.45f, H = 2.8f, W = 0.24f;
    private readonly SpriteRenderer _fill, _cap;
    private readonly TextMeshPro _msg;
    private readonly (SpriteRenderer, TextMeshPro) _bar;
    private readonly float _thr;
    private float _grace;
    public float Value;
    public bool Above => Value >= _thr;

    public VcMeter(Transform root, string label, float thr, string title)
    {
        _thr = thr;
        TrainKit.Panel(root);
        MatchKit.Text(root, new Vector2(0f, 2.0f), title, 2.1f, Color.white, 6);
        VcKit.Spr(root, VcArt.Plate(W + 0.2f, H + 0.2f, 0.08f, new Color(0.2f, 0.23f, 0.28f), new Color(0.11f, 0.12f, 0.16f)), new Vector2(X, Y0 + H / 2f), 3, 1f, Color.white);
        MatchKit.Box(root, new Vector2(X, Y0 + H / 2f), new Vector2(W, H), new Color(0.03f, 0.04f, 0.06f), 4);
        _fill = MatchKit.Box(root, new Vector2(X, Y0), new Vector2(W, 0.01f), Color.white, 5);
        _cap = MatchKit.Box(root, new Vector2(X, Y0), new Vector2(W, 0.04f), Color.white, 6);
        MatchKit.Box(root, new Vector2(X - W * 0.28f, Y0 + H / 2f), new Vector2(W * 0.16f, H), new Color(1f, 1f, 1f, 0.1f), 6);
        for (int i = 1; i < 10; i++)
            MatchKit.Box(root, new Vector2(X + W / 2f - 0.04f, Y0 + H * i / 10f), new Vector2(0.08f, 0.015f), new Color(1f, 1f, 1f, 0.35f), 7);
        MatchKit.Box(root, new Vector2(X, Y0 + H * thr), new Vector2(W + 0.26f, 0.035f), Color.white, 8);
        MatchKit.Text(root, new Vector2(X, Y0 - 0.22f), label, 0.95f, new Color(0.8f, 0.8f, 0.85f), 8);
        _msg = MatchKit.Text(root, new Vector2(VcKit.C.x, 1.76f), "", 1.3f, Color.white, 6);
        _bar = TrainKit.Bar(root, new Color(0.45f, 0.75f, 0.95f));
    }

    public void Tick(float dt, bool onNow, string msg)
    {
        _grace = onNow ? 0.3f : _grace - dt;
        CrisisLink.SetInput(0, _grace > 0f);
        float v = Mathf.Clamp01(Value), h = Mathf.Max(0.01f, H * v);
        _fill.transform.localScale = new Vector3(W / 0.16f, h / 0.16f, 1f);
        var p = _fill.transform.localPosition;
        _fill.transform.localPosition = new Vector3(X, Y0 + h / 2f, p.z);
        var col = onNow ? new Color(0.36f, 0.82f, 0.46f) : new Color(1f, 0.58f, 0.22f);
        _fill.color = col;
        _cap.transform.localPosition = new Vector3(X, Y0 + h - 0.02f, _cap.transform.localPosition.z);
        _cap.color = Color.Lerp(col, Color.white, 0.6f);
        _msg.text = msg;
        _msg.color = onNow ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.75f, 0.35f);
        float left = CrisisLink.TimeLeft();                     // Blackout und Comms laufen ohne Countdown
        TrainKit.SetBar(_bar, 1f - CrisisLink.Over() / 100f, $"{CrisisLink.BarWord} {Mathf.RoundToInt(CrisisLink.Over())}%" + (left > 0f ? $"     {Mathf.CeilToInt(left)}s" : ""));
    }
}

// ================================================================== Geschuetz (Meteor Shower)

internal sealed class VcTurretMechanic : IAtlasMechanic
{
    public string Name => "vcturret";
    private sealed class Rock
    {
        public Transform T, Body; public SpriteRenderer Sr, Tail, Glow; public Vector2 Pos, Vel; public float Size, Spin, Age, Way; public int Hp;
    }
    private readonly List<Rock> _rocks = new();
    private readonly List<LineRenderer> _crossLines = new();
    private readonly Transform[] _gun = new Transform[2], _barrel = new Transform[2];
    private readonly LineRenderer[] _beam = new LineRenderer[2], _beamGlow = new LineRenderer[2];
    private readonly SpriteRenderer[] _muzzle = new SpriteRenderer[2];
    private readonly List<SpriteRenderer> _lamps = new();
    private Transform _f, _cross;
    private VcBits _bits;
    private VcMeter _meter;
    private SpriteRenderer _hull;
    private float _t, _next = 0.3f, _cool, _beamT, _hitT = -9f, _shake, _simT;
    private int _kills;

    static float Top => VcKit.C.y + VcKit.HH;
    static float HullY => VcKit.C.y - VcKit.HH + 0.32f;
    static Vector2 Gun(int i) => new(VcKit.C.x + (i == 0 ? -1f : 1f) * (VcKit.HW - 0.5f), HullY + 0.05f);

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "LOCK", 0.25f, CrisisLink.LeverTitle);
        _f = VcKit.Field(root, VcArt.Space(), true);
        VcKit.Stars(_f, 46);
        _bits = new VcBits(_f);
        var c = VcKit.C;
        var soft = AtlasVanillaCrisis.SoftSprite();
        _hull = VcKit.Spr(_f, VcArt.Plate(VcKit.HW * 2f + 0.18f, 0.4f, 0.02f, new Color(0.5f, 0.55f, 0.63f), new Color(0.22f, 0.25f, 0.31f)), new Vector2(c.x, HullY - 0.2f), 5, 1f, Color.white);
        for (int i = 0; i < 10; i++)
        {
            float x = c.x - VcKit.HW + 0.28f + i * 0.53f;
            MatchKit.Box(_f, new Vector2(x, HullY - 0.19f), new Vector2(0.025f, 0.3f), new Color(0.12f, 0.14f, 0.18f, 0.8f), 6);
            if (i % 2 == 1) _lamps.Add(VcKit.Spr(_f, soft, new Vector2(x + 0.26f, HullY - 0.1f), 6, 0.16f, Color.green));
        }
        for (int i = 0; i < 2; i++)
        {
            _gun[i] = VcKit.Node(_f, Gun(i));
            _barrel[i] = VcKit.Spr(_gun[i], VcArt.Plate(0.66f, 0.18f, 0.06f, new Color(0.78f, 0.82f, 0.88f), new Color(0.36f, 0.4f, 0.47f)), new Vector2(0.3f, 0f), 9, 1f, Color.white).transform;
            _muzzle[i] = VcKit.Spr(_gun[i], soft, new Vector2(0.72f, 0f), 12, 0.5f, new Color(0.6f, 1f, 1f, 0f));
            _beamGlow[i] = MatchKit.Line(_f, new Color(0.45f, 0.95f, 1f, 0.3f), 0.16f, 11);
            _beam[i] = MatchKit.Line(_f, new Color(0.85f, 1f, 1f), 0.045f, 12);
            _beam[i].enabled = _beamGlow[i].enabled = false;
            VcKit.Spr(_f, VcArt.Disc(), Gun(i), 10, 0.56f, new Color(0.42f, 0.47f, 0.56f));
            VcKit.Spr(_f, soft, Gun(i), 11, 0.5f, new Color(0.45f, 0.95f, 1f, 0.45f));
            VcKit.Spr(_f, VcArt.Disc(), Gun(i), 11, 0.2f, new Color(0.5f, 1f, 1f));
        }
        _cross = VcKit.Node(_f, c);
        _crossLines.Add(RexKit.Arc(_cross, Vector2.zero, 0.2f, 0f, 360f, Color.white, 0.035f, 14));
        for (int i = 0; i < 4; i++)
        {
            var dir = new Vector2(i == 0 ? 1 : i == 1 ? -1 : 0, i == 2 ? 1 : i == 3 ? -1 : 0);
            var l = MatchKit.Line(_cross, Color.white, 0.035f, 14);
            MatchKit.Set(l, 0, dir * 0.12f, 14); MatchKit.Set(l, 1, dir * 0.32f, 14);
            _crossLines.Add(l);
        }
        VcKit.Spr(_cross, VcArt.Disc(), Vector2.zero, 14, 0.05f, Color.white);
    }

    private void SpawnRock()
    {
        var c = VcKit.C;
        bool big = Random.value < 0.22f;
        var r = new Rock { Size = big ? 0.62f : Random.Range(0.3f, 0.42f), Hp = big ? 2 : 1, Spin = Random.Range(-200f, 200f) };
        r.Pos = new Vector2(c.x + Random.Range(-VcKit.HW + 0.5f, VcKit.HW - 0.5f), Top - r.Size * 0.5f - 0.05f);
        var to = new Vector2(c.x + Random.Range(-VcKit.HW + 0.5f, VcKit.HW - 0.5f), HullY);
        float speed = (big ? 0.7f : Random.Range(0.85f, 1.25f)) * Mathf.Lerp(1f, 1.35f, Mathf.Clamp01(_t / 30f));
        r.Vel = (to - r.Pos).normalized * speed;
        r.T = VcKit.Node(_f, r.Pos);
        r.T.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(r.Vel.y, r.Vel.x) * Mathf.Rad2Deg);
        var soft = AtlasVanillaCrisis.SoftSprite();
        r.Glow = VcKit.Spr(r.T, soft, Vector2.zero, 7, r.Size * 2.2f, new Color(1f, 0.45f, 0.1f, 0f));
        r.Tail = VcKit.Spr(r.T, soft, Vector2.zero, 8, 1f, new Color(1f, 0.55f, 0.15f, 0f));
        r.Sr = VcKit.Spr(r.T, AtlasVanillaCrisis.RockSprite(), Vector2.zero, 9, r.Size, new Color(1f, 1f, 1f, 0f));
        r.Body = r.Sr.transform;
        _rocks.Add(r);
    }

    private void Remove(int i)
    {
        if (_rocks[i].T != null) Object.Destroy(_rocks[i].T.gameObject);
        _rocks.RemoveAt(i);
    }

    private void Explode(Vector2 p, float size, bool breach)
    {
        var soft = AtlasVanillaCrisis.SoftSprite();
        _bits.Add(soft, p, Vector2.zero, 0.16f, size * 1.6f, size * 3f, new Color(1f, 0.95f, 0.8f, 0.9f), new Color(1f, 0.6f, 0.2f, 0f), 12);
        _bits.Add(VcArt.Ring(0.12f), p, Vector2.zero, 0.3f, size * 0.6f, size * 3.2f, new Color(1f, 0.8f, 0.5f, 0.8f), new Color(1f, 0.5f, 0.2f, 0f), 12);
        _bits.Burst(soft, p, breach ? 14 : 9, 0.9f, 2.6f, 0.4f, 0.16f, 0.02f, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.35f, 0.1f, 0f), 12);
        _bits.Burst(AtlasVanillaCrisis.RockSprite(), p, 4, 0.5f, 1.3f, 0.65f, size * 0.38f, size * 0.2f, Color.white, new Color(1f, 1f, 1f, 0f), 11, 1.6f);
        _bits.Add(AtlasVanillaCrisis.SmokeSprite(0), p, new Vector2(0f, 0.15f), 0.8f, size * 0.8f, size * 2.2f, new Color(0.5f, 0.5f, 0.55f, 0.55f), new Color(0.4f, 0.4f, 0.45f, 0f), 10);
        if (breach) _bits.Add(soft, new Vector2(p.x, HullY - 0.08f), Vector2.zero, 7f, 0.7f, 0.75f, new Color(0f, 0f, 0f, 0.75f), new Color(0f, 0f, 0f, 0f), 6);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt; _cool -= dt; _beamT -= dt;
        var c = VcKit.C;
        var aim = new Vector2(Mathf.Clamp(mouse.x, c.x - VcKit.HW + 0.1f, c.x + VcKit.HW - 0.1f), Mathf.Clamp(mouse.y, HullY + 0.25f, Top - 0.1f));
        _cross.localPosition = new Vector3(aim.x, aim.y, 0f);

        _next -= dt;
        if (_next <= 0f && _rocks.Count < 7)
        {
            SpawnRock();
            _next = Mathf.Lerp(1.15f, 0.7f, Mathf.Clamp01(_t / 25f)) * Random.Range(0.8f, 1.2f);
        }

        // Ziel unter dem Fadenkreuz
        int over = -1; float best = 99f;
        for (int i = 0; i < _rocks.Count; i++)
        {
            float d = Vector2.Distance(_rocks[i].Pos, aim) - _rocks[i].Size * 0.5f;
            if (d < 0.2f && d < best) { best = d; over = i; }
        }

        if (pressed && _cool <= 0f)
        {
            _cool = 0.16f; _beamT = 0.09f;
            AtlasMaps.Sfx("zap", 0.16f);
            if (over >= 0)
            {
                var r = _rocks[over];
                if (--r.Hp <= 0)
                {
                    Explode(r.Pos, r.Size, false);
                    AtlasMaps.Sfx("pop", 0.3f);
                    Remove(over); over = -1;
                    _kills++;
                    _meter.Value = Mathf.Min(1f, _meter.Value + 0.3f);
                }
                else
                {
                    r.Size *= 0.72f;
                    r.Vel *= 1.15f;
                    _bits.Burst(AtlasVanillaCrisis.SoftSprite(), r.Pos, 6, 0.8f, 2f, 0.3f, 0.14f, 0.02f, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.4f, 0.1f, 0f), 12);
                    _bits.Burst(AtlasVanillaCrisis.RockSprite(), r.Pos, 2, 0.5f, 1.2f, 0.5f, r.Size * 0.3f, r.Size * 0.15f, Color.white, new Color(1f, 1f, 1f, 0f), 11, 1.6f);
                }
            }
            else _bits.Add(AtlasVanillaCrisis.SoftSprite(), aim, Vector2.zero, 0.12f, 0.2f, 0.4f, new Color(0.6f, 1f, 1f, 0.8f), new Color(0.6f, 1f, 1f, 0f), 12);
        }

        for (int i = _rocks.Count - 1; i >= 0; i--)
        {
            var r = _rocks[i];
            r.Age += dt;
            r.Pos += r.Vel * dt;
            r.Way += r.Vel.magnitude * dt;
            if (r.Pos.y <= HullY + r.Size * 0.25f)
            {
                Explode(r.Pos, r.Size, true);
                AtlasMaps.Sfx("boom", 0.35f);
                Remove(i);
                _hitT = _t; _shake = 0.3f;
                _meter.Value = 0f;
                continue;
            }
            float a = Mathf.Clamp01(r.Age / 0.3f);
            r.T.localPosition = new Vector3(r.Pos.x, r.Pos.y, 0f);
            r.Body.localScale = new Vector3(r.Size, r.Size, 1f);
            r.Body.Rotate(0f, 0f, r.Spin * dt);
            r.Sr.color = new Color(1f, 1f, 1f, a);
            float len = Mathf.Min(0.95f, r.Way);
            r.Tail.transform.localScale = new Vector3(len * 1.6f + r.Size, r.Size * 1.15f, 1f);
            r.Tail.transform.localPosition = new Vector3(-len * 0.6f, 0f, -0.08f);
            r.Tail.color = new Color(1f, 0.5f + 0.15f * Mathf.Sin(_t * 30f + i), 0.15f, 0.85f * a);
            r.Glow.color = new Color(1f, 0.45f, 0.1f, 0.3f * a);
            if (Random.value < dt * 14f)
                _bits.Add(AtlasVanillaCrisis.SoftSprite(), r.Pos - r.Vel.normalized * r.Size * 0.4f + Random.insideUnitCircle * r.Size * 0.2f, -r.Vel * 0.2f, 0.4f, 0.12f, 0.02f,
                    new Color(1f, 0.8f, 0.3f, 0.9f), new Color(1f, 0.3f, 0.1f, 0f), 8);
        }

        // Rohre, Muendungsfeuer und Strahlen
        float bk = Mathf.Clamp01(_beamT / 0.09f);
        for (int i = 0; i < 2; i++)
        {
            var g = Gun(i);
            var dir = (aim - g).normalized;
            _gun[i].localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            _barrel[i].localPosition = new Vector3(0.3f - 0.1f * bk, 0f, _barrel[i].localPosition.z);
            _muzzle[i].color = new Color(0.6f, 1f, 1f, 0.9f * bk);
            var tip = g + dir * 0.64f;
            _beam[i].enabled = _beamGlow[i].enabled = _beamT > 0f;
            if (_beamT > 0f)
            {
                MatchKit.Set(_beam[i], 0, tip, 12); MatchKit.Set(_beam[i], 1, aim, 12);
                MatchKit.Set(_beamGlow[i], 0, tip, 11); MatchKit.Set(_beamGlow[i], 1, aim, 11);
            }
        }
        var cc = _beamT > 0f ? new Color(1f, 0.5f, 0.4f) : over >= 0 ? new Color(0.5f, 1f, 0.6f) : Color.white;
        foreach (var l in _crossLines) VcKit.Tint(l, cc);
        _cross.localScale = Vector3.one * (over >= 0 ? 1.15f : 1f);

        float flash = Mathf.Clamp01(1f - (_t - _hitT) / 0.6f);
        _hull.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.3f), flash);
        bool alarm = _t - _hitT < 2f;
        for (int i = 0; i < _lamps.Count; i++)
            _lamps[i].color = alarm ? new Color(1f, 0.2f, 0.15f, 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(_t * 9f)))
                                    : new Color(0.3f, 1f, 0.5f, 0.45f + 0.35f * Mathf.Sin(_t * 2f + i));
        VcKit.Shake(_f, ref _shake, dt);
        _bits.Tick(dt);

        _meter.Value = Mathf.Max(0f, _meter.Value - 0.09f * dt);
        string msg = _t - _hitT < 1.2f ? "HULL HIT" : _meter.Above ? "ON TARGET" : _kills == 0 ? "SHOOT THE METEORS" : "KEEP FIRING";
        _meter.Tick(dt, _meter.Above, msg);
    }

    // Autotest: der tiefste Meteor, Dauerfeuer
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _simT += dt;
        mouse = VcKit.C; down = false;
        Rock low = null;
        foreach (var r in _rocks) if (r.Age > 0.35f && (low == null || r.Pos.y < low.Pos.y)) low = r;
        if (low == null) return;
        mouse = low.Pos + low.Vel * 0.03f;
        down = _simT % 0.24f < 0.1f;
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Schildring (Meteor Shower)

internal sealed class VcShieldMechanic : IAtlasMechanic
{
    public string Name => "vcshield";
    const float Rr = 0.82f, Half = 52f, Dur = 1.6f;
    private sealed class Inc
    {
        public Transform T; public SpriteRenderer Sr, Tail, Warn; public float Ang, K, Start, Size, Spin;
    }
    private readonly List<Inc> _incs = new();
    private Transform _f, _ring, _spin;
    private LineRenderer _arc, _glow, _inner;
    private SpriteRenderer _core, _coreGlow;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _ang = 90f, _next = 0.5f, _lastAng = 90f, _blockT = -9f, _hitT = -9f, _shake;
    private bool _grabbed;

    static readonly Color Cyan = new(0.45f, 0.9f, 1f);
    static readonly Color CoreCol = new(0.42f, 0.52f, 0.7f);

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "CHARGE", 0.25f, CrisisLink.CrankTitle);
        _f = VcKit.Field(root, VcArt.Space(), true);
        VcKit.Stars(_f, 46);
        _bits = new VcBits(_f);
        var c = VcKit.C;
        var soft = AtlasVanillaCrisis.SoftSprite();
        VcKit.Spr(_f, soft, c, 4, 3.2f, new Color(0.2f, 0.5f, 0.8f, 0.14f));
        VcKit.Spr(_f, VcArt.Ring(0.03f), c, 4, Rr * 2f, new Color(0.45f, 0.75f, 1f, 0.3f));
        // Generator: Kugel, darum ein langsam drehender Kranz
        _spin = VcKit.Node(_f, c);
        for (int i = 0; i < 6; i++)
            RexKit.Arc(_spin, Vector2.zero, 0.44f, i * 60f + 8f, i * 60f + 52f, new Color(0.6f, 0.8f, 1f, 0.7f), 0.05f, 6);
        VcKit.Spr(_f, VcArt.Disc(), c, 5, 0.72f, new Color(0.16f, 0.19f, 0.26f));
        _core = VcKit.Spr(_f, VcArt.Disc(), c, 6, 0.56f, CoreCol);
        _coreGlow = VcKit.Spr(_f, soft, c, 7, 0.7f, Cyan);
        _ring = VcKit.Node(_f, c);
        _glow = RexKit.Arc(_ring, Vector2.zero, Rr, -Half, Half, new Color(Cyan.r, Cyan.g, Cyan.b, 0.22f), 0.3f, 8);
        _arc = RexKit.Arc(_ring, Vector2.zero, Rr, -Half, Half, Cyan, 0.09f, 9);
        _inner = RexKit.Arc(_ring, Vector2.zero, Rr, -Half + 3f, Half - 3f, new Color(1f, 1f, 1f, 0.8f), 0.025f, 10);
        VcKit.Spr(_ring, VcArt.Disc(), new Vector2(Rr, 0f), 10, 0.2f, Color.white);
        for (int s = -1; s <= 1; s += 2)
            VcKit.Spr(_ring, VcArt.Disc(), VcKit.Dir(s * Half) * Rr, 10, 0.14f, new Color(0.8f, 0.95f, 1f));
    }

    private void SpawnInc()
    {
        var n = new Inc { Size = Random.Range(0.28f, 0.4f), Spin = Random.Range(-200f, 200f) };
        n.Ang = Mathf.Repeat(_lastAng + Random.Range(55f, 160f) * (Random.value < 0.5f ? -1f : 1f), 360f);
        _lastAng = n.Ang;
        var d = VcKit.Dir(n.Ang);
        float cs = Mathf.Abs(d.x), sn = Mathf.Abs(d.y);
        n.Start = Mathf.Min(cs > 0.001f ? (VcKit.HW - 0.25f) / cs : 99f, sn > 0.001f ? (VcKit.HH - 0.25f) / sn : 99f);
        n.T = VcKit.Node(_f, VcKit.C + d * n.Start);
        n.T.localEulerAngles = new Vector3(0f, 0f, n.Ang + 180f);
        var soft = AtlasVanillaCrisis.SoftSprite();
        VcKit.Spr(n.T, soft, Vector2.zero, 7, n.Size * 2.2f, new Color(1f, 0.45f, 0.1f, 0.3f));
        n.Tail = VcKit.Spr(n.T, soft, Vector2.zero, 8, 1f, new Color(1f, 0.55f, 0.15f, 0f));
        n.Sr = VcKit.Spr(n.T, AtlasVanillaCrisis.RockSprite(), Vector2.zero, 9, n.Size, new Color(1f, 1f, 1f, 0f));
        n.Warn = MatchKit.Symbol(_f, VcKit.C + d * (Rr - 0.2f), 0, 0.16f, new Color(1f, 0.3f, 0.25f), 10);
        n.Warn.transform.localEulerAngles = new Vector3(0f, 0f, n.Ang + 90f);
        _incs.Add(n);
    }

    private void Remove(int i)
    {
        var n = _incs[i];
        if (n.T != null) Object.Destroy(n.T.gameObject);
        if (n.Warn != null) Object.Destroy(n.Warn.gameObject);
        _incs.RemoveAt(i);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        var c = VcKit.C;
        var m = mouse - c;
        if (down && m.sqrMagnitude > 0.01f)
        {
            _grabbed = true;
            _ang = Mathf.MoveTowardsAngle(_ang, Mathf.Atan2(m.y, m.x) * Mathf.Rad2Deg, 480f * dt);
        }
        _ring.localRotation = Quaternion.Euler(0f, 0f, _ang);
        _spin.Rotate(0f, 0f, (20f + 90f * _meter.Value) * dt);

        _next -= dt;
        if (_next <= 0f && _incs.Count < 4)
        {
            SpawnInc();
            _next = Mathf.Lerp(1.3f, 0.85f, Mathf.Clamp01(_t / 25f)) * Random.Range(0.85f, 1.15f);
        }

        var soft = AtlasVanillaCrisis.SoftSprite();
        for (int i = _incs.Count - 1; i >= 0; i--)
        {
            var n = _incs[i];
            n.K += dt / Dur;
            var d = VcKit.Dir(n.Ang);
            if (n.K >= 1f)
            {
                var at = c + d * Rr;
                if (Mathf.Abs(Mathf.DeltaAngle(_ang, n.Ang)) <= Half + 6f)
                {
                    _blockT = _t;
                    _bits.Burst(soft, at, 10, 0.6f, 2.2f, 0.35f, 0.15f, 0.02f, Color.white, new Color(Cyan.r, Cyan.g, Cyan.b, 0f), 12);
                    _bits.Add(soft, at, Vector2.zero, 0.2f, 0.5f, 1.3f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f), new Color(Cyan.r, Cyan.g, Cyan.b, 0f), 12);
                    _bits.Add(VcArt.Ring(0.1f), at, Vector2.zero, 0.35f, 0.2f, 1.5f, new Color(0.8f, 1f, 1f, 0.9f), new Color(Cyan.r, Cyan.g, Cyan.b, 0f), 12);
                    _bits.Burst(AtlasVanillaCrisis.RockSprite(), at, 3, 0.5f, 1.2f, 0.5f, n.Size * 0.35f, n.Size * 0.15f, Color.white, new Color(1f, 1f, 1f, 0f), 11);
                    AtlasMaps.Sfx("zap", 0.22f);
                    _meter.Value = Mathf.Min(1f, _meter.Value + 0.34f);
                }
                else
                {
                    _hitT = _t; _shake = 0.3f;
                    _bits.Add(soft, c, Vector2.zero, 0.2f, 0.8f, 2f, new Color(1f, 0.9f, 0.7f, 0.9f), new Color(1f, 0.4f, 0.1f, 0f), 12);
                    _bits.Add(VcArt.Ring(0.12f), c, Vector2.zero, 0.4f, 0.4f, 2.6f, new Color(1f, 0.7f, 0.4f, 0.9f), new Color(1f, 0.3f, 0.1f, 0f), 12);
                    _bits.Burst(soft, c, 14, 0.8f, 2.4f, 0.45f, 0.17f, 0.02f, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.3f, 0.1f, 0f), 12);
                    _bits.Add(AtlasVanillaCrisis.SmokeSprite(1), c, new Vector2(0f, 0.2f), 0.9f, 0.5f, 1.3f, new Color(0.5f, 0.5f, 0.55f, 0.6f), new Color(0.4f, 0.4f, 0.45f, 0f), 10);
                    AtlasMaps.Sfx("boom", 0.35f);
                    _meter.Value = 0f;
                }
                Remove(i);
                continue;
            }
            float dist = Mathf.Lerp(n.Start, Rr, n.K), way = n.Start - dist;
            var p = c + d * dist;
            float a = Mathf.Clamp01(n.K / 0.15f);
            n.T.localPosition = new Vector3(p.x, p.y, 0f);
            n.Sr.transform.Rotate(0f, 0f, n.Spin * dt);
            n.Sr.color = new Color(1f, 1f, 1f, a);
            float len = Mathf.Min(0.7f, way);
            n.Tail.transform.localScale = new Vector3(len * 1.6f + n.Size, n.Size * 1.15f, 1f);
            n.Tail.transform.localPosition = new Vector3(-len * 0.6f, 0f, -0.08f);
            n.Tail.color = new Color(1f, 0.55f, 0.15f, 0.85f * a);
            bool covered = Mathf.Abs(Mathf.DeltaAngle(_ang, n.Ang)) <= Half;
            float blink = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(_t * (6f + 10f * n.K)));
            n.Warn.color = covered ? new Color(0.5f, 1f, 0.6f, 0.9f) : new Color(1f, 0.3f, 0.25f, blink);
        }

        float block = Mathf.Clamp01(1f - (_t - _blockT) / 0.25f), hit = Mathf.Clamp01(1f - (_t - _hitT) / 0.6f);
        float shimmer = 0.85f + 0.15f * Mathf.Sin(_t * 7f);
        VcKit.Tint(_arc, Color.Lerp(new Color(Cyan.r * shimmer, Cyan.g * shimmer, Cyan.b, 1f), Color.white, block));
        VcKit.Tint(_glow, new Color(Cyan.r, Cyan.g, Cyan.b, 0.22f + 0.45f * block));
        _core.color = Color.Lerp(CoreCol, new Color(1f, 0.3f, 0.2f), hit);
        float pulse = 0.45f + 0.15f * Mathf.Sin(_t * 4f);
        _coreGlow.color = Color.Lerp(new Color(Cyan.r, Cyan.g, Cyan.b, pulse * (0.35f + 0.65f * _meter.Value)), new Color(1f, 0.4f, 0.2f, 0.9f), hit);
        VcKit.Shake(_f, ref _shake, dt);
        _bits.Tick(dt);

        _meter.Value = Mathf.Max(0f, _meter.Value - 0.1f * dt);
        string msg = _t - _hitT < 1.2f ? "GENERATOR HIT" : _meter.Above ? "SHIELD HOLDING" : !_grabbed ? "DRAG THE SHIELD INTO THE IMPACTS" : "BLOCK THE NEXT ONE";
        _meter.Tick(dt, _meter.Above, msg);
    }

    // Autotest: Schild auf den naechsten Einschlag ziehen
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = VcKit.C + VcKit.Dir(_ang); down = true;
        Inc first = null;
        foreach (var n in _incs) if (first == null || n.K > first.K) first = n;
        if (first != null) mouse = VcKit.C + VcKit.Dir(first.Ang);
    }

    public void Dispose() => CrisisLink.SetInput(0, false);
}

// ================================================================== Sicherungskasten im Dunkeln (Blackout)

internal sealed class VcFusesMechanic : IAtlasMechanic
{
    public string Name => "vcfuses";
    const int Cols = 4, Rows = 3, TW = 53, TH = 32;             // Dunkelheit: 10 Pixel je Einheit ueber dem Spielfeld
    const float LampR = 1.1f, Dark = 0.975f;
    private sealed class Brk
    {
        public Vector2 P; public bool Trip; public Transform Lever; public SpriteRenderer LeverSr, Led, Glow; public float Pos = 1f;
    }
    private readonly Brk[] _brk = new Brk[Cols * Rows];
    private readonly List<(Vector2 P, float Until)> _sparks = new();
    private Texture2D _tex;
    private Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> _pix;
    private Transform _f;
    private SpriteRenderer _lamp;
    private VcBits _bits;
    private VcMeter _meter;
    private float _t, _nextTrip = 2.2f, _wrongT = -9f, _simT;

    static readonly Color LeverOn = new(0.9f, 0.92f, 0.95f), LeverOff = new(1f, 0.5f, 0.22f);
    static readonly Color LedOn = new(0.3f, 1f, 0.5f), LedOff = new(0.55f, 0.1f, 0.1f);

    public float Progress => 1f - CrisisLink.Over() / 100f;
    public bool Done => false;
    public bool Leave { get; private set; }

    private int Tripped { get { int n = 0; foreach (var b in _brk) if (b.Trip) n++; return n; } }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _meter = new VcMeter(root, "POWER", 0.8f, CrisisLink.LeverTitle);
        _f = VcKit.Field(root, VcKit.Bg(new Color(0.3f, 0.32f, 0.36f), new Color(0.2f, 0.21f, 0.25f)), false);
        var c = VcKit.C;
        var housing = VcArt.Plate(0.9f, 0.8f, 0.08f, new Color(0.5f, 0.53f, 0.58f), new Color(0.3f, 0.32f, 0.37f));
        var slot = VcArt.Plate(0.24f, 0.54f, 0.05f, new Color(0.03f, 0.03f, 0.04f), new Color(0.09f, 0.09f, 0.11f));
        var lever = VcArt.Plate(0.34f, 0.22f, 0.05f, Color.white, new Color(0.62f, 0.62f, 0.66f));
        var rail = VcArt.Plate(VcKit.HW * 2f - 0.3f, 0.12f, 0.03f, new Color(0.14f, 0.15f, 0.18f), new Color(0.08f, 0.09f, 0.11f));
        var soft = AtlasVanillaCrisis.SoftSprite();
        // Kabelkanaele, Warnstreifen
        for (int r = 0; r < Rows; r++)
            VcKit.Spr(_f, rail, new Vector2(c.x, c.y + (1 - r) * 0.98f - 0.43f), 3, 1f, Color.white);
        for (int i = 0; i < 14; i++)
            MatchKit.Box(_f, new Vector2(c.x - VcKit.HW + 0.2f + i * 0.38f, c.y - VcKit.HH + 0.07f), new Vector2(0.19f, 0.1f), new Color(0.95f, 0.78f, 0.15f), 3);
        for (int i = 0; i < _brk.Length; i++)
        {
            var p = new Vector2(c.x + (i % Cols - (Cols - 1) / 2f) * 1.25f, c.y + (1 - i / Cols) * 0.98f + 0.06f);
            var b = _brk[i] = new Brk { P = p };
            VcKit.Spr(_f, housing, p, 4, 1f, Color.white);
            VcKit.Spr(_f, slot, p + new Vector2(-0.12f, 0f), 5, 1f, Color.white);
            b.LeverSr = VcKit.Spr(_f, lever, p, 7, 1f, LeverOn);
            b.Lever = b.LeverSr.transform;
            b.Glow = VcKit.Spr(_f, soft, p + new Vector2(0.24f, 0.2f), 6, 0.42f, LedOn);
            VcKit.Spr(_f, VcArt.Disc(), p + new Vector2(0.24f, 0.2f), 6, 0.19f, new Color(0.1f, 0.1f, 0.12f));
            b.Led = VcKit.Spr(_f, VcArt.Disc(), p + new Vector2(0.24f, 0.2f), 7, 0.14f, LedOn);
            VcKit.Spr(_f, VcArt.Disc(), p + new Vector2(-0.37f, 0.31f), 6, 0.07f, new Color(0.6f, 0.62f, 0.66f));
            VcKit.Spr(_f, VcArt.Disc(), p + new Vector2(0.37f, -0.31f), 6, 0.07f, new Color(0.6f, 0.62f, 0.66f));
            MatchKit.Text(_f, p + new Vector2(0.24f, -0.16f), (i + 1).ToString(), 1.0f, new Color(0.88f, 0.9f, 0.93f), 7);
        }
        // warmer Schein der Lampe unter der Dunkelheit
        _lamp = VcKit.Spr(_f, soft, c, 10, LampR * 2.2f, new Color(1f, 0.85f, 0.55f, 0.16f));
        _bits = new VcBits(_f);
        // zu Beginn sind vier Sicherungen draussen
        for (int n = 0; n < 4; n++) { var b = RandomBrk(false); if (b != null) { b.Trip = true; b.Pos = 0f; } }

        _tex = new Texture2D(TW, TH, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        _pix = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32>(TW * TH);
        var go = new GameObject("dark") { layer = 5 };
        go.transform.SetParent(_f, false);
        go.transform.localPosition = new Vector3(c.x, c.y, -0.12f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(_tex, new Rect(0, 0, TW, TH), new Vector2(0.5f, 0.5f), TW / (VcKit.HW * 2f));
        sr.sortingOrder = 12;
        Shade(new Vector2(99f, 99f), 0f);
        Apply(0f);
    }

    private Brk RandomBrk(bool tripped)
    {
        int n = 0;
        foreach (var b in _brk) if (b != null && b.Trip == tripped) n++;
        if (n == 0) return null;
        int k = Random.Range(0, n);
        foreach (var b in _brk) if (b != null && b.Trip == tripped && k-- == 0) return b;
        return null;
    }

    private void Trip(Brk b)
    {
        b.Trip = true;
        _sparks.Add((b.P, _t + 0.45f));
        // die Funken liegen ueber der Dunkelheit: wer hinsieht, weiss, wo es geknallt hat
        _bits.Burst(AtlasVanillaCrisis.SoftSprite(), b.P, 9, 0.6f, 2.2f, 0.4f, 0.13f, 0.02f, new Color(1f, 0.95f, 0.6f), new Color(1f, 0.5f, 0.1f, 0f), 13, 2.5f);
        _bits.Add(AtlasVanillaCrisis.SoftSprite(), b.P, Vector2.zero, 0.15f, 0.5f, 0.9f, new Color(1f, 1f, 0.85f, 0.9f), new Color(1f, 0.8f, 0.4f, 0f), 13);
        AtlasMaps.Sfx("clack", 0.3f);
    }

    /// <summary>Dunkelheit neu zeichnen: Lichtkegel der Lampe und die kurzen Funkenlichter.</summary>
    private void Shade(Vector2 lamp, float radius)
    {
        float x0 = VcKit.C.x - VcKit.HW, y0 = VcKit.C.y - VcKit.HH, step = VcKit.HW * 2f / TW;
        for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
            {
                var p = new Vector2(x0 + (x + 0.5f) * step, y0 + (y + 0.5f) * step);
                float light = radius > 0f ? AtlasVanillaCrisis.Smooth(radius, radius * 0.3f, Vector2.Distance(p, lamp)) : 0f;
                for (int s = 0; s < _sparks.Count; s++)
                {
                    float k = Mathf.Clamp01((_sparks[s].Until - _t) / 0.45f);
                    light = Mathf.Max(light, 0.8f * k * AtlasVanillaCrisis.Smooth(0.7f, 0.1f, Vector2.Distance(p, _sparks[s].P)));
                }
                _pix[y * TW + x] = new Color32(3, 5, 10, (byte)(255f * Dark * (1f - light)));
            }
        _tex.SetPixels32(_pix);
        _tex.Apply(false);
    }

    private void Apply(float dt)
    {
        foreach (var b in _brk)
        {
            b.Pos = Mathf.MoveTowards(b.Pos, b.Trip ? 0f : 1f, dt * 9f);
            b.Lever.localPosition = new Vector3(b.P.x - 0.12f, b.P.y + Mathf.Lerp(-0.14f, 0.14f, b.Pos), b.Lever.localPosition.z);
            b.LeverSr.color = Color.Lerp(LeverOff, LeverOn, b.Pos);
            b.Led.color = b.Trip ? LedOff : LedOn;
            b.Glow.color = b.Trip ? new Color(1f, 0.2f, 0.1f, 0.25f) : new Color(LedOn.r, LedOn.g, LedOn.b, 0.5f);
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (VcKit.Gone()) { CrisisLink.SetInput(0, false); Leave = true; return; }
        _t += dt;
        bool inside = VcKit.Inside(mouse);

        _nextTrip -= dt;
        if (_nextTrip <= 0f)
        {
            _nextTrip = Random.Range(1.7f, 2.7f);
            if (Tripped < 6) { var b = RandomBrk(false); if (b != null) Trip(b); }
        }

        if (pressed && inside)
        {
            Brk hit = null;
            foreach (var b in _brk) if (Mathf.Abs(mouse.x - b.P.x) < 0.45f && Mathf.Abs(mouse.y - b.P.y) < 0.4f) hit = b;
            if (hit != null && hit.Trip)
            {
                hit.Trip = false;
                AtlasMaps.Sfx("click", 0.35f);
                _bits.Add(AtlasVanillaCrisis.SoftSprite(), hit.P + new Vector2(0.24f, 0.2f), Vector2.zero, 0.3f, 0.3f, 1f, new Color(0.4f, 1f, 0.55f, 0.8f), new Color(0.4f, 1f, 0.55f, 0f), 11);
            }
            else if (hit != null) { Trip(hit); _wrongT = _t; }
        }

        for (int i = _sparks.Count - 1; i >= 0; i--) if (_sparks[i].Until <= _t) _sparks.RemoveAt(i);
        // die Lampe hat einen Wackelkontakt
        float flick = 0.9f + 0.1f * Mathf.PerlinNoise(_t * 9f, 0.3f);
        if (Mathf.PerlinNoise(_t * 1.7f, 4.2f) > 0.78f) flick *= 0.55f + 0.45f * Mathf.PerlinNoise(_t * 40f, 1.1f);
        Shade(mouse, inside ? LampR * flick : 0f);
        _lamp.transform.localPosition = new Vector3(mouse.x, mouse.y, _lamp.transform.localPosition.z);
        _lamp.color = new Color(1f, 0.85f, 0.55f, inside ? 0.16f * flick : 0f);
        Apply(dt);
        _bits.Tick(dt);

        int n = Tripped;
        bool on = n <= 1;
        _meter.Value = Mathf.MoveTowards(_meter.Value, 1f - n / 6f, dt * 1.5f);
        string msg = _t - _wrongT < 1.2f ? "THAT ONE WAS FINE" : on ? "POWER HOLDING" : !inside ? "MOVE THE FLASHLIGHT OVER THE PANEL" : $"{n} BREAKERS TRIPPED";
        _meter.Tick(dt, on, msg);
    }

    // Autotest: zur naechsten ausgeloesten Sicherung leuchten und druecken
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _simT += dt;
        mouse = VcKit.C; down = false;
        foreach (var b in _brk)
            if (b.Trip) { mouse = b.P; down = _simT % 0.5f < 0.12f; return; }
    }

    public void Dispose()
    {
        CrisisLink.SetInput(0, false);
        if (_tex != null) Object.Destroy(_tex);
    }
}
