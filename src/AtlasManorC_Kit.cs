// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Helfer der Bausteine aus Gruppe C (AtlasManorC_*.cs): Bild mit Flaechen-Ersatz, Gruppen, kleine Rechenhilfen.
// Jedes Bild haengt an einem eigenen Halter (Transform), damit die Bausteine es frei bewegen, drehen und skalieren koennen,
// auch wenn statt des Bildes nur eine schlichte Flaeche steht (MatchKit.Box skaliert sich selbst).

using UnityEngine;

namespace UnknownsAtlas;

/// <summary>Ein Bild eines Bausteins: Halter zum Bewegen, Renderer zum Toenen; Plain = Ersatzflaeche (Bild fehlt).</summary>
internal sealed class WmcPic
{
    public Transform T;
    public SpriteRenderer R;
    public bool Plain;
    public Color Base = Color.white;

    public Vector2 Pos
    {
        get => T.localPosition;
        set => T.localPosition = new Vector3(value.x, value.y, T.localPosition.z);
    }
    public float Angle { set => T.localEulerAngles = new Vector3(0f, 0f, value); }
    public float Scale { set => T.localScale = new Vector3(value, value, 1f); }
    public bool On { set { if (T != null) T.gameObject.SetActive(value); } }

    /// <summary>Toenen: beim Bild multipliziert, bei der Ersatzflaeche auf deren Grundfarbe.</summary>
    public void Tint(Color c)
    {
        if (R == null) return;
        R.color = Plain ? new Color(Base.r * c.r, Base.g * c.g, Base.b * c.b, Base.a * c.a) : c;
    }
}

internal static class WmcKit
{
    /// <summary>Datei dieser Karte: erst der Name im Baustein (ueber TaskArt umgeleitet), dann "task_&lt;praefix&gt;_&lt;rest&gt;" im
    /// Kartenpaket (so findet eine Karte ihre Bilder auch ohne TaskArt-Eintrag). null = kein Bild.</summary>
    internal static string Find(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        if (AtlasAssets.TaskArtExists(file)) return file;
        var d = AtlasMuseumBuilder.Active || AtlasMuseumBuilder.Building ? AtlasMuseumBuilder.D : null;
        if (d != null && !string.IsNullOrEmpty(d.ResourcePrefix) && file.StartsWith("task_", System.StringComparison.Ordinal))
        {
            string alt = "task_" + d.ResourcePrefix + "_" + file.Substring(5);
            if (AtlasAssets.TaskArtExists(alt)) return alt;
        }
        return null;
    }

    internal static Transform Group(Transform parent, string name, Vector2 pos)
    {
        var go = new GameObject(name) { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        return go.transform;
    }

    /// <summary>Bild an pos; fehlt es, eine Flaeche der Groesse plain in plainC (Pivot wie beim Bild).</summary>
    internal static WmcPic Img(Transform parent, string file, Vector2 pos, int order, Vector2 plain, Color plainC, Vector2? pivot = null)
    {
        var pic = new WmcPic { T = Group(parent, file, pos) };
        var pv = pivot ?? new Vector2(0.5f, 0.5f);
        string f = Find(file);
        if (f != null)
        {
            pic.R = AtlasTaskKit.Sprite(pic.T, f, 100f, Vector2.zero, order, pv);
            if (pic.R.sprite != null) return pic;
            Object.Destroy(pic.R.gameObject);                                  // Bild angekuendigt, aber (noch) nicht da
        }
        pic.Plain = true;
        pic.Base = plainC;
        pic.R = MatchKit.Box(pic.T, new Vector2((0.5f - pv.x) * plain.x, (0.5f - pv.y) * plain.y), plain, plainC, order);
        return pic;
    }

    /// <summary>Flaeche als WmcPic (fuer Dinge, die nie ein Bild haben: Linien, Marken, Fuellstaende).</summary>
    internal static WmcPic Flat(Transform parent, Vector2 pos, Vector2 size, Color c, int order, Vector2? pivot = null)
    {
        var pv = pivot ?? new Vector2(0.5f, 0.5f);
        var pic = new WmcPic { T = Group(parent, "flat", pos), Plain = true, Base = c };
        pic.R = MatchKit.Box(pic.T, new Vector2((0.5f - pv.x) * size.x, (0.5f - pv.y) * size.y), size, c, order);
        return pic;
    }

    /// <summary>Fuellstand: Flaeche mit fester Breite, die von unten (Pivot unten Mitte) bis h waechst.</summary>
    internal static void SetHeight(WmcPic p, float h)
    {
        if (p == null) return;
        p.T.localScale = new Vector3(1f, Mathf.Max(0.001f, h), 1f);
    }

    /// <summary>Ein Kreis aus den Farbenblind-Symbolen (Tropfen, Funken, Dampf).</summary>
    internal static SpriteRenderer Dot(Transform parent, Vector2 pos, float size, Color c, int order) =>
        MatchKit.Symbol(parent, pos, 2, size, c, order);

    /// <summary>Abklingen in Richtung 0.</summary>
    internal static float Decay(float v, float dt, float rate) => Mathf.Max(0f, v - dt * rate);

    /// <summary>Wackeln (Fehler, Rueckmeldung): Versatz aus einer Restzeit.</summary>
    internal static Vector2 Shake(float k, float t, float amp = 0.08f) =>
        k <= 0f ? Vector2.zero : new Vector2(Mathf.Sin(t * 70f), Mathf.Cos(t * 53f) * 0.5f) * amp * k;

    internal static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>Gemischte Reihenfolge 0..n-1 (je Runde neu).</summary>
    internal static int[] Shuffled(int n)
    {
        var a = new int[n];
        for (int i = 0; i < n; i++) a[i] = i;
        for (int i = n - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (a[i], a[j]) = (a[j], a[i]); }
        return a;
    }
}

/// <summary>Kleine aufsteigende Woelkchen (Dampf, Rauch, Funken): Kreise, die steigen, wachsen und verblassen.</summary>
internal sealed class WmcPuffs
{
    private readonly Transform _parent;
    private readonly SpriteRenderer[] _r;
    private readonly Vector2[] _p;
    private readonly float[] _age, _life;
    private readonly Color _c;
    private readonly int _order;
    private int _next;
    private float _acc;
    public Vector2 From;
    public float Spread = 0.4f, Rise = 0.7f, Size = 0.35f, Rate = 4f;
    public bool Emit = true;

    public WmcPuffs(Transform parent, int count, Color c, int order)
    {
        _parent = parent; _c = c; _order = order;
        _r = new SpriteRenderer[count]; _p = new Vector2[count]; _age = new float[count]; _life = new float[count];
        for (int i = 0; i < count; i++)
        {
            _r[i] = WmcKit.Dot(parent, Vector2.zero, Size, c, order);
            _r[i].enabled = false;
            _age[i] = _life[i] = 1f;
        }
    }

    public void Tick(float dt)
    {
        if (Emit && Rate > 0f)
        {
            _acc += dt * Rate;
            while (_acc >= 1f)
            {
                _acc -= 1f;
                int i = _next; _next = (_next + 1) % _r.Length;
                _p[i] = From + new Vector2(Random.Range(-Spread, Spread), Random.Range(-0.05f, 0.05f));
                _age[i] = 0f; _life[i] = Random.Range(0.9f, 1.4f);
            }
        }
        for (int i = 0; i < _r.Length; i++)
        {
            if (_age[i] >= _life[i]) { _r[i].enabled = false; continue; }
            _age[i] += dt;
            float k = Mathf.Clamp01(_age[i] / _life[i]);
            var p = _p[i] + new Vector2(Mathf.Sin((_age[i] + i) * 3f) * 0.08f, Rise * k);
            _r[i].enabled = true;
            _r[i].transform.localPosition = new Vector3(p.x, p.y, -_order * 0.01f);
            float s = Size * (0.6f + k * 0.9f);
            _r[i].transform.localScale = new Vector3(s, s, 1f);
            _r[i].color = new Color(_c.r, _c.g, _c.b, _c.a * (1f - k) * Mathf.Clamp01(k * 6f));
        }
    }
}

// ============================================================ Feinschliff 11.12.: Formen, Fuellungen, Strahlen, Szenen
// Alles im Code gezeichnet (keine Bilddatei), damit es genau sitzt: abgerundete Flaechen mit Kontur und Schattenstufe
// (9-Slice, beliebige Groesse), Haken, Pfeil und Punkt mit Kontur, Fluessigkeiten als von unten beschnittene Bilder,
// Strahlen als Linie mit dunkler Kontur.

/// <summary>Abgerundete Flaeche beliebiger Groesse (9-Slice): weisse Innenflaeche (getoent), dunkle Kontur in der Farbe der
/// Bildkonturen, eine Schattenstufe am unteren Rand. Soft = ohne Kontur und Schatten (Schein, Hervorhebung).</summary>
internal sealed class WmcPill
{
    public WmcPic P;
    public Vector2 Pivot;
    public float Radius;
    public bool Soft;
    private Vector2 _size;

    public Vector2 Size => _size;
    public Vector2 Pos { get => P.Pos; set => P.Pos = value; }
    public bool On { set => P.On = value; }
    public void Tint(Color c) => P.Tint(c);

    /// <summary>Groesse setzen (Ecken bleiben rund; kleiner als zwei Radien wird der Radius kleiner).</summary>
    public void SetSize(Vector2 s)
    {
        s = new Vector2(Mathf.Max(0.002f, s.x), Mathf.Max(0.002f, s.y));
        _size = s;
        float r = Mathf.Max(0.01f, Mathf.Min(Radius, Mathf.Min(s.x, s.y) * 0.5f));
        P.R.sprite = WmcShapes.PillSprite(Soft, r);
        P.R.size = s;
        var t = P.R.transform;
        t.localPosition = new Vector3((0.5f - Pivot.x) * s.x, (0.5f - Pivot.y) * s.y, t.localPosition.z);
    }
}

internal static class WmcShapes
{
    internal static readonly Color Ink = new(0.13f, 0.1f, 0.09f);      // Konturfarbe der Bilder
    private const int N = 64, Border = 24;
    private static Texture2D _pillTex, _softTex;
    private static readonly System.Collections.Generic.Dictionary<int, Sprite> _pills = new();
    private static readonly Sprite[] _icons = new Sprite[4];

    /// <summary>Abgerundete Flaeche: center ist die Lage des Pivots (Standard Mitte).</summary>
    internal static WmcPill Pill(Transform parent, Vector2 center, Vector2 size, Color c, int order, float radius = 0.08f,
        Vector2? pivot = null, bool soft = false)
    {
        var pic = new WmcPic { T = WmcKit.Group(parent, "pill", center), Plain = true, Base = c };
        var go = new GameObject("pill_sr") { layer = 5 };
        go.transform.SetParent(pic.T, false);
        go.transform.localPosition = new Vector3(0f, 0f, -order * 0.01f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = PillSprite(soft, radius);
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.sortingOrder = order;
        sr.color = c;
        pic.R = sr;
        var p = new WmcPill { P = pic, Pivot = pivot ?? new Vector2(0.5f, 0.5f), Radius = radius, Soft = soft };
        p.SetSize(size);
        return p;
    }

    /// <summary>Sprite der Flaeche fuer einen Radius (der Rand von 24 px ist genau ein Radius).</summary>
    internal static Sprite PillSprite(bool soft, float radius)
    {
        int ppu = Mathf.Clamp(Mathf.RoundToInt(Border / Mathf.Max(0.01f, radius)), 20, 2400);
        int key = soft ? -ppu : ppu;
        if (_pills.TryGetValue(key, out var have) && have != null) return have;
        var tex = soft ? (_softTex != null ? _softTex : _softTex = PillTexture(true)) : (_pillTex != null ? _pillTex : _pillTex = PillTexture(false));
        var s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect,
            new Vector4(Border, Border, Border, Border));
        s.hideFlags = HideFlags.HideAndDontSave;
        _pills[key] = s;
        return s;
    }

    private static Texture2D PillTexture(bool soft)
    {
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        float half = N / 2f, r = Border - 1f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                // Abstand zum Rand eines abgerundeten Quadrats (negativ = innen), in Pixeln
                float qx = Mathf.Abs(x + 0.5f - half) - (half - 1f - r), qy = Mathf.Abs(y + 0.5f - half) - (half - 1f - r);
                float d = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                float a = Mathf.Clamp01(0.5f - d);
                px[y * N + x] = soft ? new Color32(255, 255, 255, (byte)(Mathf.Clamp01(-d / 10f) * 255f)) : Shade(d, y, a);
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    // Kontur 6 px, darueber innen weiss mit einer Schattenstufe (8 px) am unteren Rand
    private static Color32 Shade(float d, int y, float a)
    {
        const float Out = 6f;
        float ink = Mathf.Clamp01(d + Out + 0.5f);              // 1 im Konturband, 0 innen
        float shade = y < 15 ? 0.78f : 1f;
        float v = Mathf.Lerp(shade, 0f, ink);
        var c = Color.Lerp(new Color(v, v, v), Ink, ink);
        return new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(a * 255f));
    }

    /// <summary>Zeichen mit Kontur: 0 Haken, 1 Pfeil nach rechts, 2 Punkt, 3 Tropfen (Spitze oben). Innen weiss (getoent).</summary>
    internal static SpriteRenderer Icon(Transform parent, Vector2 pos, int kind, float size, Color c, int order)
    {
        kind = Mathf.Clamp(kind, 0, 3);
        if (_icons[kind] == null)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float d = IconDist(kind, u, v) * N / 2f;           // in Pixeln
                    float a = Mathf.Clamp01(0.5f - d);
                    float ink = Mathf.Clamp01(d + 4f + 0.5f);
                    float shade = v < -0.25f && kind != 0 ? 0.8f : 1f;
                    float g = Mathf.Lerp(shade, 0f, ink);
                    var col = Color.Lerp(new Color(g, g, g), Ink, ink);
                    px[y * N + x] = new Color32((byte)(col.r * 255f), (byte)(col.g * 255f), (byte)(col.b * 255f), (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _icons[kind] = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            _icons[kind].hideFlags = HideFlags.HideAndDontSave;
        }
        var go = new GameObject("icon") { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, -order * 0.01f);
        go.transform.localScale = Vector3.one * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _icons[kind];
        sr.color = c;
        sr.sortingOrder = order;
        return sr;
    }

    private static float Seg(float u, float v, float ax, float ay, float bx, float by)
    {
        float px = u - ax, py = v - ay, dx = bx - ax, dy = by - ay;
        float t = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
        float ex = px - dx * t, ey = py - dy * t;
        return Mathf.Sqrt(ex * ex + ey * ey);
    }

    private static float IconDist(int kind, float u, float v)
    {
        switch (kind)
        {
            case 0:  // Haken aus zwei Strichen
                return Mathf.Min(Seg(u, v, -0.55f, 0.02f, -0.2f, -0.4f), Seg(u, v, -0.2f, -0.45f, 0.66f, 0.55f)) - 0.24f;
            case 1:  // Pfeil nach rechts: Spitze und Schaft, gerundet
            {
                float head = Mathf.Max(Mathf.Max(-u - 0.05f, 0.5f * u + 0.866f * v - 0.42f), 0.5f * u - 0.866f * v - 0.42f) - 0.06f;
                float shaft = Seg(u, v, -0.72f, 0f, 0.1f, 0f) - 0.25f;
                return Mathf.Min(head, shaft);
            }
            case 3:  // Tropfen: Kreis unten, Spitze oben
            {
                float circle = Mathf.Sqrt(u * u + (v + 0.25f) * (v + 0.25f)) - 0.55f;
                float cone = Mathf.Max(Mathf.Abs(u) * 0.83f + (v - 0.85f) * 0.55f, -v - 0.3f);
                return Mathf.Min(circle, cone);
            }
            default: // Punkt
                return Mathf.Sqrt(u * u + v * v) - 0.78f;
        }
    }
}

/// <summary>Fluessigkeit, die der Innenform ihres Gefaesses folgt: ein vorgerechnetes Fuellbild (Innenform des Gefaesses, weiss,
/// getoent) wird zwischen zwei Hoehen ausgeschnitten. Lage = Unterkante des Bildes; die Zeilen Lo..Hi (Pixel von unten) sind
/// der Bereich, den Range(0..1) abdeckt. Fehlt das Bild, steht eine schlichte Flaeche der Breite plainW.</summary>
internal sealed class WmcFill
{
    public WmcPic P;
    private Texture2D _tex;
    private string _file;
    private float _lo, _hi, _plainW, _plainH;
    private int _order;
    private int _r0 = -1, _r1 = -1;
    private static readonly System.Collections.Generic.Dictionary<string, Sprite> _cache = new();

    internal static WmcFill Make(Transform parent, string file, Vector2 bottom, int order, int loPx, int hiPx, float plainW, Color c)
    {
        var f = new WmcFill { _order = order, _lo = loPx, _hi = hiPx, _plainW = plainW, _plainH = (hiPx - loPx) / 100f };
        f.P = new WmcPic { T = WmcKit.Group(parent, "fill", bottom), Base = c };
        string found = WmcKit.Find(file);
        Sprite full = found != null ? AtlasAssets.TaskSprite(found, 100f, new Vector2(0.5f, 0f)) : null;
        if (full != null && full.texture != null)
        {
            f._tex = full.texture;
            f._file = found;
            f.P.R = AtlasTaskKit.Sprite(f.P.T, "task_white.png", 100f, Vector2.zero, order, new Vector2(0.5f, 0f));
            f.P.R.sprite = null;
            f.P.R.color = c;
        }
        else
        {
            f.P.Plain = true;
            f.P.R = MatchKit.Box(f.P.T, Vector2.zero, new Vector2(plainW, 0.16f), c, order);
        }
        f.Range(0f, 0f);
        return f;
    }

    public void Tint(Color c) => P.Tint(c);
    public bool On { set => P.On = value; }

    /// <summary>Zeigt den Bereich a..b (0 = Boden, 1 = hoechster Stand).</summary>
    public void Range(float a, float b)
    {
        a = Mathf.Clamp01(a); b = Mathf.Clamp01(b);
        if (P.Plain)
        {
            float h = Mathf.Max(0f, b - a) * _plainH;
            P.R.enabled = h > 0.001f;
            P.R.transform.localPosition = new Vector3(0f, _lo / 100f + (a * _plainH) + h / 2f, -_order * 0.01f);
            P.R.transform.localScale = new Vector3(_plainW / 0.16f, Mathf.Max(0.001f, h) / 0.16f, 1f);
            return;
        }
        int r0 = Mathf.RoundToInt(_lo + a * (_hi - _lo)), r1 = Mathf.RoundToInt(_lo + b * (_hi - _lo));
        r0 = Mathf.Clamp(r0, 0, _tex.height); r1 = Mathf.Clamp(r1, 0, _tex.height);
        if (r1 - r0 < 1) { P.R.enabled = false; return; }
        P.R.enabled = true;
        if (r0 == _r0 && r1 == _r1 && P.R.sprite != null) return;
        _r0 = r0; _r1 = r1;
        string key = $"{_file}#{r0}#{r1}";
        if (!_cache.TryGetValue(key, out var s) || s == null || s.texture != _tex)
        {
            if (_cache.Count > 800)
            {
                foreach (var old in _cache.Values) if (old != null) Object.Destroy(old);
                _cache.Clear();
            }
            s = Sprite.Create(_tex, new Rect(0, r0, _tex.width, r1 - r0), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            _cache[key] = s;
        }
        P.R.sprite = s;
        P.R.transform.localPosition = new Vector3(0f, r0 / 100f, -_order * 0.01f);
    }

    /// <summary>Fuellstand von unten: Range(0, level).</summary>
    public void Level(float level) => Range(0f, level);
}

/// <summary>Strahl (Wasser, Benzin, Kakao): Linie mit dunkler Kontur darunter, runde Enden, Spitze duenner.</summary>
internal sealed class WmcStream
{
    private readonly LineRenderer _in, _out;
    private readonly int _n, _order;
    private bool _on = true;

    public WmcStream(Transform parent, Color c, float width, int order, int points = 10)
    {
        _n = Mathf.Max(2, points); _order = order;
        _out = MatchKit.Line(parent, WmcShapes.Ink, width + 0.06f, order, _n);
        _in = MatchKit.Line(parent, c, width, order + 1, _n);
        _out.startWidth = width + 0.06f; _out.endWidth = width * 0.75f + 0.06f;
        _in.startWidth = width; _in.endWidth = width * 0.75f;
    }

    public bool On
    {
        get => _on;
        set { _on = value; _in.enabled = value; _out.enabled = value; }
    }

    public void SetColor(Color c) { _in.startColor = _in.endColor = c; }

    /// <summary>Bogen von a nach b: dx0 = waagerechter Anlauf am Anfang (Wurfparabel), wobble = leichtes Flattern.</summary>
    public void Arc(Vector2 a, Vector2 b, float dx0, float wobble = 0f, float t = 0f)
    {
        for (int i = 0; i < _n; i++)
        {
            float k = i / (float)(_n - 1);
            // x: Anlauf in Richtung dx0, dann zum Ziel; y faellt quadratisch (wie geworfen)
            float x = Mathf.Lerp(a.x, b.x, k) + dx0 * k * (1f - k) * 2f;
            float y = Mathf.Lerp(a.y, b.y, k * k);
            if (wobble > 0f) x += Mathf.Sin(t * 31f + k * 9f) * wobble * k;
            var p = new Vector2(x, y);
            MatchKit.Set(_out, i, p, _order);
            MatchKit.Set(_in, i, p, _order + 1);
        }
    }

    public int Count => _n;

    /// <summary>Einen Punkt selbst setzen (eigene Bahnen).</summary>
    public void Point(int i, Vector2 p)
    {
        MatchKit.Set(_out, i, p, _order);
        MatchKit.Set(_in, i, p, _order + 1);
    }

    public void Width(float w)
    {
        _out.startWidth = w + 0.06f; _out.endWidth = w * 0.75f + 0.06f;
        _in.startWidth = w; _in.endWidth = w * 0.75f;
    }
}

internal static class WmcScene
{
    /// <summary>Szenenbild im Tafelrahmen (644 x 400 px, unter der Ueberschrift). Fehlt es, bleibt die Tapete.</summary>
    internal static void Put(Transform root, string file, int order = 1)
    {
        if (WmcKit.Find(file) == null) return;
        WmcKit.Img(root, file, new Vector2(0f, -0.03f), order, new Vector2(6.44f, 4.0f), new Color(0.2f, 0.15f, 0.12f));
    }

    /// <summary>Weicher Schatten unter einem Gegenstand (dunkle Ellipse ohne Kontur).</summary>
    internal static WmcPill Shadow(Transform parent, Vector2 center, float w, float h, int order, float alpha = 0.35f) =>
        WmcShapes.Pill(parent, center, new Vector2(w, h), new Color(0f, 0f, 0f, alpha), order, h * 0.5f, null, true);
}
