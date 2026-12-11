// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Gemeinsame Helfer der Bausteine aus Gruppe B (AtlasManorB_*.cs, 10.12.2026):
//   MbPart      ein Teil mit Halter (Lage, Drehung, Groesse) und Bild; fehlt das Bild (AtlasAssets.TaskArtExists), steht
//               eine schlichte Flaeche in derselben Groesse da, damit der Baustein ohne Grafik spielbar bleibt
//   MbKit       Teile, weiche Lichtflecken, Meldezeile, Rundenzufall
//   MbDarkness  Dunkelheit ueber einer Flaeche mit einem runden Lichtloch (Kerzenschein, Fernrohr)
//   MbBits      kleine Teilchen (Splitter, Russ, Luftstoesse), die fliegen, fallen und verblassen
// Dateinamen der Bilder heissen task_<art>_<teil>.png; die Karte leitet sie ueber AtlasMapDef.TaskArt auf ihre Dateien um.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

/// <summary>Ein Teil eines Minispiels: Halter T (bewegen, drehen, skalieren) und darunter das Bild R.</summary>
internal sealed class MbPart
{
    public Transform T;
    public SpriteRenderer R;
    public bool Plain;                          // kein Bild: schlichte Flaeche
    public Color Base = Color.white;            // Farbe der schlichten Flaeche

    public Vector2 Pos
    {
        get => T.localPosition;
        set => T.localPosition = new Vector3(value.x, value.y, T.localPosition.z);
    }
    public float Rot { set => T.localEulerAngles = new Vector3(0f, 0f, value); }
    public float Scale { set => T.localScale = new Vector3(value, value, 1f); }
    public void Scale2(float x, float y) => T.localScale = new Vector3(x, y, 1f);
    public bool Shown { get => T.gameObject.activeSelf; set { if (T.gameObject.activeSelf != value) T.gameObject.SetActive(value); } }

    /// <summary>Toenen: beim Bild die Farbe selbst, bei der Ersatzflaeche mit deren Grundfarbe multipliziert.</summary>
    public void Tint(Color c) => R.color = Plain ? new Color(Base.r * c.r, Base.g * c.g, Base.b * c.b, Base.a * c.a) : c;
    public void Alpha(float a) => Tint(new Color(1f, 1f, 1f, a));
}

internal static class MbKit
{
    public static readonly Color Ink = new(0.12f, 0.09f, 0.08f);
    public const float MsgY = 2.12f;           // Meldezeile (frei vom Titelschild ab y 2,39)

    public static Transform Group(Transform parent, string name, Vector2 pos)
    {
        var go = new GameObject(name) { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        return go.transform;
    }

    /// <summary>Teil mit Bild; ohne Bild eine Flaeche (round: Kreis) in der Groesse plain. pivot wie beim Bild.</summary>
    public static MbPart Part(Transform parent, string file, Vector2 pos, int order, Vector2 plain, Color plainColor,
        bool round = false, Vector2? pivot = null)
    {
        var p = new MbPart { T = Group(parent, file, pos) };
        if (AtlasAssets.TaskArtExists(file))
        {
            p.R = AtlasTaskKit.Sprite(p.T, file, 100f, Vector2.zero, order, pivot);
            return p;
        }
        p.Plain = true;
        p.Base = plainColor;
        var pv = pivot ?? new Vector2(0.5f, 0.5f);
        var off = new Vector2((0.5f - pv.x) * plain.x, (0.5f - pv.y) * plain.y);
        p.R = round ? MatchKit.Symbol(p.T, off, 2, plain.x / 0.8f, plainColor, order)
                    : MatchKit.Box(p.T, off, plain, plainColor, order);
        if (round) p.R.transform.localScale = new Vector3(plain.x / 0.8f, plain.y / 0.8f, 1f);
        return p;
    }

    /// <summary>Gibt es das Bild (fuer Entscheidungen wie: Gravur aus Bild oder aus Symbol)?</summary>
    public static bool Has(string file) => AtlasAssets.TaskArtExists(file);

    public static TextMeshPro Msg(Transform root, string text, int order = 30) =>
        MatchKit.Text(root, new Vector2(0f, MsgY), text, 2.2f, Color.white, order);

    /// <summary>Meldung setzen (Kartentext ueber TaskText), nur wenn sie sich aendert.</summary>
    public static void Say(TextMeshPro t, string key)
    {
        if (t == null) return;
        string s = AtlasTaskKit.T(key);
        if (t.text != s) t.text = s;
    }

    /// <summary>Zufall je Runde: gleich, solange dieselbe Karte steht (ShipStatus lebt eine Runde), sonst neu.</summary>
    public static System.Random RoundRandom(int salt)
    {
        int seed;
        try { seed = ShipStatus.Instance != null ? ShipStatus.Instance.GetInstanceID() * 7919 + salt * 104729 : Random.Range(1, int.MaxValue); }
        catch { seed = Random.Range(1, int.MaxValue); }
        return new System.Random(seed);
    }

    // ---- runde Flecken: Lichtfleck (innen voll, aussen weich), Loch (innen klar, aussen weich dunkel), scharfes Loch
    private static Sprite _soft, _hole, _sharp;
    private const int N = 128;

    private static Sprite Radial(int mode)
    {
        int n = mode == 2 ? 256 : N;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(u * u + v * v);
                float a = mode switch
                {
                    0 => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 1f, d)),
                    1 => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, d)),
                    _ => Mathf.Clamp01((d - 0.985f) * n / 2f + 0.5f),
                };
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }

    private static SpriteRenderer RadialRenderer(Transform parent, Vector2 pos, float diameter, Color c, int order, int mode)
    {
        if (mode == 0 && _soft == null) _soft = Radial(0);
        if (mode == 1 && _hole == null) _hole = Radial(1);
        if (mode == 2 && _sharp == null) _sharp = Radial(2);
        var go = new GameObject(mode == 0 ? "glow" : "hole") { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, -order * 0.01f);
        go.transform.localScale = new Vector3(diameter, diameter, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = mode == 0 ? _soft : mode == 1 ? _hole : _sharp;
        sr.color = c;
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>Weicher Lichtfleck (Glut, Leuchten der Siegel, Gravur).</summary>
    public static SpriteRenderer Glow(Transform parent, Vector2 pos, float diameter, Color c, int order) =>
        RadialRenderer(parent, pos, diameter, c, order, 0);

    /// <summary>Dunkle Scheibe mit klarem Kern; sharp: scharfer Rand (Fernrohr) statt weich auslaufendem Kerzenschein.</summary>
    public static SpriteRenderer Hole(Transform parent, Vector2 pos, float diameter, Color c, int order, bool sharp = false) =>
        RadialRenderer(parent, pos, diameter, c, order, sharp ? 2 : 1);

    public static void Place(SpriteRenderer r, Vector2 p)
    {
        var t = r.transform;
        t.localPosition = new Vector3(p.x, p.y, t.localPosition.z);
    }

    /// <summary>Flaeche aus MatchKit.Box neu legen (Mitte und Groesse).</summary>
    public static void Fit(SpriteRenderer box, Vector2 center, Vector2 size)
    {
        bool on = size.x > 0.001f && size.y > 0.001f;
        if (box.enabled != on) box.enabled = on;
        if (!on) return;
        Place(box, center);
        box.transform.localScale = new Vector3(size.x / 0.16f, size.y / 0.16f, 1f);
    }

    public static float Ease(float k) { k = Mathf.Clamp01(k); return 1f - (1f - k) * (1f - k); }
}

/// <summary>Dunkelheit ueber einem Rechteck mit einem runden Lichtloch, aus vier Flaechen und einer Lochscheibe.</summary>
internal sealed class MbDarkness
{
    private readonly SpriteRenderer _hole, _l, _r, _t, _b;
    private readonly Rect _area;
    private Color _c;
    public Vector2 Center { get; private set; }
    public float Radius { get; private set; }

    public MbDarkness(Transform root, Rect area, Color c, int order, bool sharp = false)
    {
        _area = area;
        _c = c;
        _hole = MbKit.Hole(root, area.center, 1f, c, order, sharp);
        _l = MatchKit.Box(root, area.center, Vector2.one, c, order);
        _r = MatchKit.Box(root, area.center, Vector2.one, c, order);
        _t = MatchKit.Box(root, area.center, Vector2.one, c, order);
        _b = MatchKit.Box(root, area.center, Vector2.one, c, order);
    }

    /// <summary>Lichtkreis bei center mit radius (weich: der klare Kern ist etwa 55 % davon, der Rand laeuft aus).</summary>
    public void Set(Vector2 center, float radius)
    {
        radius = Mathf.Max(0.05f, radius);
        center.x = Mathf.Clamp(center.x, _area.xMin + radius, _area.xMax - radius);
        center.y = Mathf.Clamp(center.y, _area.yMin + radius, _area.yMax - radius);
        Center = center;
        Radius = radius;
        const float o = 0.01f;                                          // Ueberlappung gegen Haarfugen
        MbKit.Place(_hole, center);
        _hole.transform.localScale = new Vector3(radius * 2f + o, radius * 2f + o, 1f);
        float x0 = center.x - radius, x1 = center.x + radius, y0 = center.y - radius, y1 = center.y + radius;
        MbKit.Fit(_l, new Vector2((_area.xMin + x0) / 2f, _area.center.y), new Vector2(x0 - _area.xMin + o, _area.height));
        MbKit.Fit(_r, new Vector2((x1 + _area.xMax) / 2f, _area.center.y), new Vector2(_area.xMax - x1 + o, _area.height));
        MbKit.Fit(_b, new Vector2(center.x, (_area.yMin + y0) / 2f), new Vector2(radius * 2f + o, y0 - _area.yMin + o));
        MbKit.Fit(_t, new Vector2(center.x, (y1 + _area.yMax) / 2f), new Vector2(radius * 2f + o, _area.yMax - y1 + o));
    }

    public void Fade(float a)
    {
        var c = new Color(_c.r, _c.g, _c.b, _c.a * Mathf.Clamp01(a));
        _hole.color = _l.color = _r.color = _t.color = _b.color = c;
    }
}

/// <summary>Kleine Teilchen: fliegen mit Anfangsgeschwindigkeit, fallen mit Schwerkraft, verblassen zum Ende.</summary>
internal sealed class MbBits
{
    private sealed class Bit { public SpriteRenderer R; public Vector2 V; public float Life, Max, Spin, A0; }
    private readonly List<Bit> _bits = new();

    public void Add(SpriteRenderer r, Vector2 v, float life, float spin = 0f)
    {
        if (r == null) return;
        _bits.Add(new Bit { R = r, V = v, Life = life, Max = life, Spin = spin, A0 = r.color.a });
    }

    public void Tick(float dt, float gravity)
    {
        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            var b = _bits[i];
            b.Life -= dt;
            if (b.R == null || b.Life <= 0f)
            {
                if (b.R != null) Object.Destroy(b.R.gameObject);
                _bits.RemoveAt(i);
                continue;
            }
            b.V.y -= gravity * dt;
            var t = b.R.transform;
            t.localPosition += new Vector3(b.V.x * dt, b.V.y * dt, 0f);
            if (b.Spin != 0f) t.localEulerAngles += new Vector3(0f, 0f, b.Spin * dt);
            var c = b.R.color;
            c.a = b.A0 * Mathf.Clamp01(b.Life / (b.Max * 0.35f));
            b.R.color = c;
        }
    }
}
