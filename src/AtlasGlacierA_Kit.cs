// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Helfer der Glacier-Gruppe A (AtlasGlacierA_*.cs). Bild oder Ersatzflaeche, Drehgruppen, Boegen und Klaenge kommen aus
// ManorKitA (gleiche Regeln: alle Bilder ueber AtlasTaskKit.Sprite und damit ueber AtlasMapDef.TaskArt der Karte, fehlt ein
// Bild, steht eine farbige Flaeche da). Neu hier: fliegende Splitter (GaBits), Balkenanzeigen (GaBar), Hebel-Winkel.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal static class GaKit
{
    public static readonly Color Ice = new(0.82f, 0.93f, 1f), Steel = new(0.45f, 0.5f, 0.56f), Dark = new(0.12f, 0.13f, 0.16f);
    public static readonly Color LampOff = new(0.22f, 0.22f, 0.25f), LampGo = new(0.45f, 1f, 0.5f), LampNext = new(1f, 0.85f, 0.3f),
        LampBad = new(1f, 0.3f, 0.22f);

    public static SpriteRenderer Pic(Transform parent, string file, Vector2 pos, int order, Vector2 size, Color plain) =>
        ManorKitA.Pic(parent, file, pos, order, size, plain);

    public static Transform Pivot(Transform parent, string file, Vector2 pivot, Vector2 offset, int order, Vector2 size, Color plain) =>
        ManorKitA.Pivot(parent, file, pivot, offset, order, size, plain);

    public static Transform Group(Transform parent, string name, Vector2 pos) => ManorKitA.Group(parent, name, pos);
    public static TextMeshPro Head(Transform root, string text) => ManorKitA.Head(root, text);
    public static void Say(TextMeshPro t, string text) => ManorKitA.Say(t, text);
    public static SpriteRenderer Glow(Transform parent, Vector2 pos, float size, Color c, int order) => ManorKitA.Glow(parent, pos, size, c, order);
    public static void Move(Transform t, Vector2 p) => ManorKitA.Move(t, p);
    public static void Sfx(string name, float vol = 0.5f) => ManorKitA.Sfx(name, vol);
    public static void Shuffle<T>(IList<T> list) => ManorKitA.Shuffle(list);
    public static LineRenderer Arc(Transform parent, Vector2 c, float r, float a0, float a1, Color col, float width, int order, int n = 32) =>
        ManorKitA.Arc(parent, c, r, a0, a1, col, width, order, n);

    /// <summary>Kleine Statuszeile (Wort-Umbruch in einem Feld), z. B. "WAITING FOR PARTNER".</summary>
    public static TextMeshPro Note(Transform root, Vector2 pos, float width, int order)
    {
        var t = MatchKit.Text(root, pos, "", 1.7f, Color.white, order);
        t.enableWordWrapping = true;
        t.rectTransform.sizeDelta = new Vector2(width, 1.0f);
        return t;
    }

    /// <summary>Punkt auf einem Kreis (Grad, mathematisch: 0 = rechts, gegen den Uhrzeigersinn).</summary>
    public static Vector2 Polar(Vector2 c, float r, float deg) =>
        c + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;

    /// <summary>Winkel eines Hebels, der vom Drehpunkt nach oben zeigt (0 = senkrecht, positiv = nach links geneigt).</summary>
    public static float LeverAngle(Vector2 pivot, Vector2 mouse)
    {
        var d = mouse - pivot;
        return Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg;
    }

    /// <summary>Spitze eines Hebels der Laenge len beim Winkel phi (wie LeverAngle).</summary>
    public static Vector2 LeverTip(Vector2 pivot, float len, float phi) =>
        pivot + new Vector2(-Mathf.Sin(phi * Mathf.Deg2Rad), Mathf.Cos(phi * Mathf.Deg2Rad)) * len;

    public static void Rotate(Transform t, float deg) => t.localEulerAngles = new Vector3(0f, 0f, deg);

    /// <summary>Kurzes Wackeln (Klemmen, falscher Griff): Versatz in x fuer die Restzeit k (1 .. 0).</summary>
    public static float Rattle(float k, float t) => Mathf.Sin(t * 70f) * 0.07f * Mathf.Clamp01(k);
}

/// <summary>Fliegende Teile (Splitter, Schneebrocken, Dampf): Geschwindigkeit, Schwerkraft, Drehung, Ausblenden.</summary>
internal sealed class GaBits
{
    // Lage, Winkel, Groesse und Farbe werden beim Hinzufuegen einmal gelesen und danach verwaltet mitgefuehrt (Pruefung 11.12.:
    // jedes Zuruecklesen vom Transform legt je Frame und Splitter ein Objekt im Il2Cpp-Heap an)
    private readonly List<(SpriteRenderer R, Vector2 V, float Life, float Max, float G, float Spin, float Grow, Vector3 P, float Ang, Vector3 S, Color C)> _list = new();

    public void Add(SpriteRenderer r, Vector2 v, float life, float gravity = 5f, float spin = 0f, float grow = 0f)
    {
        if (r == null) return;
        var t = r.transform;
        _list.Add((r, v, life, life, gravity, spin, grow, t.localPosition, spin != 0f ? t.localEulerAngles.z : 0f,
            grow != 0f ? t.localScale : Vector3.one, r.color));
    }

    /// <summary>Ein Haeufchen weisser Splitter an einer Stelle.</summary>
    public void Burst(Transform root, Vector2 at, int n, Color c, float speed, int order, float size = 0.07f, float gravity = 5f)
    {
        for (int i = 0; i < n; i++)
        {
            var b = MatchKit.Box(root, at, new Vector2(size, size), c, order);
            float a = Random.Range(0f, Mathf.PI * 2f);
            Add(b, new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.7f + 0.6f) * speed * Random.Range(0.5f, 1f), Random.Range(0.35f, 0.6f), gravity,
                Random.Range(-400f, 400f));
        }
    }

    public void Tick(float dt)
    {
        for (int i = _list.Count - 1; i >= 0; i--)
        {
            var b = _list[i];
            b.Life -= dt;
            if (b.R == null || b.Life <= 0f)
            {
                if (b.R != null) Object.Destroy(b.R.gameObject);
                _list.RemoveAt(i);
                continue;
            }
            b.V.y -= b.G * dt;
            var t = b.R.transform;
            b.P += (Vector3)(b.V * dt);
            t.localPosition = b.P;
            if (b.Spin != 0f) { b.Ang += b.Spin * dt; t.localEulerAngles = new Vector3(0f, 0f, b.Ang); }
            if (b.Grow != 0f) { b.S *= 1f + b.Grow * dt; t.localScale = b.S; }
            var c = b.C;
            b.R.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(b.Life / (b.Max * 0.6f)));
            _list[i] = b;
        }
    }
}

/// <summary>Balkenanzeige (Feinschliff 11.12.): Gehaeuse und Rille als abgerundete Flaechen mit Kontur, Fuellung als Kapsel, die
/// waagrecht von links oder senkrecht von unten waechst, Teilstriche an der Seite. Marken und Felder ebenfalls gerundet.</summary>
internal sealed class GaBar
{
    private readonly WmcPill _back, _groove, _fill;
    private readonly Transform _root;
    private readonly Vector2 _c, _size;
    private readonly bool _vertical;
    private readonly int _order;

    public GaBar(Transform root, Vector2 c, Vector2 size, bool vertical, int order, bool ticks = true)
    {
        _root = root; _c = c; _size = size; _vertical = vertical; _order = order;
        float thin = vertical ? size.x : size.y;
        _back = WmcShapes.Pill(root, c, size + new Vector2(0.22f, 0.22f), new Color(0.36f, 0.38f, 0.44f), order, thin * 0.5f + 0.11f);
        _groove = WmcShapes.Pill(root, c, size + new Vector2(0.06f, 0.06f), new Color(0.2f, 0.21f, 0.25f), order, thin * 0.5f + 0.03f);
        // Teilstriche neben dem Balken (jeder zehnte Teil, die Mitte laenger)
        for (int k = 1; k < 10 && ticks; k++)
        {
            float f = k / 10f, len = k == 5 ? 0.2f : 0.12f;
            var p = vertical ? c + new Vector2(size.x / 2f + 0.17f + len / 2f, -size.y / 2f + size.y * f)
                             : c + new Vector2(-size.x / 2f + size.x * f, -size.y / 2f - 0.17f - len / 2f);
            WmcShapes.Pill(root, p, vertical ? new Vector2(len, 0.045f) : new Vector2(0.045f, len), WmcShapes.Ink, order, 0.02f, null, true);
        }
        _fill = WmcShapes.Pill(root, vertical ? c - new Vector2(0f, size.y / 2f) : c - new Vector2(size.x / 2f, 0f), size, Color.white, order + 3,
            thin * 0.5f, vertical ? new Vector2(0.5f, 0f) : new Vector2(0f, 0.5f));
        Set(0f, Color.white);
    }

    public SpriteRenderer Back => _back.P.R;

    /// <summary>Marke quer zum Balken bei Anteil k (Zielhoehe, Mindestwert): Kapsel mit Kontur, ragt seitlich etwas heraus.</summary>
    public WmcPill Mark(float k, Color c, int order, float thick = 0.07f)
    {
        var p = _vertical ? _c + new Vector2(0f, -_size.y / 2f + _size.y * k) : _c + new Vector2(-_size.x / 2f + _size.x * k, 0f);
        thick = Mathf.Max(0.07f, thick);
        return WmcShapes.Pill(_root, p, _vertical ? new Vector2(_size.x + 0.34f, thick) : new Vector2(thick, _size.y + 0.34f), c,
            Mathf.Max(order, _order + 4), thick * 0.5f);
    }

    /// <summary>Feld zwischen den Anteilen a und b (z. B. Haltefeld): weich gerundet in der Rille, hinter der Fuellung.</summary>
    public WmcPill Zone(float a, float b, Color c, int order)
    {
        var p = _vertical ? _c + new Vector2(0f, -_size.y / 2f + _size.y * (a + b) / 2f) : _c + new Vector2(-_size.x / 2f + _size.x * (a + b) / 2f, 0f);
        var s = _vertical ? new Vector2(_size.x + 0.04f, _size.y * (b - a)) : new Vector2(_size.x * (b - a), _size.y + 0.04f);
        return WmcShapes.Pill(_root, p, s, new Color(c.r, c.g, c.b, Mathf.Max(0.55f, c.a)), _order + 1, Mathf.Min(s.x, s.y) * 0.5f, null, true);
    }

    public void Set(float k, Color c)
    {
        k = Mathf.Clamp01(k);
        _fill.Tint(c);
        float thin = _vertical ? _size.x : _size.y, len = (_vertical ? _size.y : _size.x) * k;
        _fill.On = len > 0.01f;
        if (len <= 0.01f) return;
        // unter einer Kapselbreite schrumpft die Kapsel mit (sonst stuende ein Kreis bei fast leerem Balken)
        float l = Mathf.Max(len, Mathf.Min(thin, len));
        _fill.SetSize(_vertical ? new Vector2(thin, l) : new Vector2(l, thin));
    }
}

/// <summary>Lampe mit Fassung: dunkler Metallring mit Kontur, darin eine runde Linse (getoent), dahinter ein weicher Schein.</summary>
internal sealed class GaLamp
{
    private readonly SpriteRenderer _lens;
    private readonly WmcPill _halo;
    public GaLamp(Transform root, Vector2 pos, float size, Color c, int order)
    {
        _halo = WmcShapes.Pill(root, pos, new Vector2(size * 1.9f, size * 1.9f), new Color(c.r, c.g, c.b, 0f), order, size * 0.95f, null, true);
        WmcShapes.Pill(root, pos, new Vector2(size * 1.18f, size * 1.18f), new Color(0.42f, 0.44f, 0.5f), order, size * 0.59f);
        _lens = WmcShapes.Icon(root, pos, 2, size, c, order + 1);
        Color = c;
    }

    public Color Color
    {
        set
        {
            _lens.color = value;
            // nur helle Farben (an) scheinen; die Aus-Farbe ist dunkel
            float lum = (value.r + value.g + value.b) / 3f;
            _halo.Tint(new Color(value.r, value.g, value.b, Mathf.Clamp01((lum - 0.35f) * 1.4f) * 0.55f));
        }
    }
}

internal static class GaShapes
{
    /// <summary>Bogenschiene (Hebelbahn, Kurbelweg): breite dunkle Kontur, darin eine hellere Rille.</summary>
    public static LineRenderer Track(Transform parent, Vector2 c, float r, float a0, float a1, Color groove, float width, int order, int n = 32)
    {
        GaKit.Arc(parent, c, r, a0, a1, WmcShapes.Ink, width + 0.08f, order, n);
        return GaKit.Arc(parent, c, r, a0, a1, groove, width, order + 1, n);
    }

    /// <summary>Gerade Schiene mit Kontur (Seil, Stange): dunkle Linie, darauf eine hellere.</summary>
    public static LineRenderer Rail(Transform parent, Vector2 a, Vector2 b, Color c, float width, int order)
    {
        var o = MatchKit.Line(parent, WmcShapes.Ink, width + 0.07f, order);
        MatchKit.Set(o, 0, a, order); MatchKit.Set(o, 1, b, order);
        var i = MatchKit.Line(parent, c, width, order + 1);
        MatchKit.Set(i, 0, a, order + 1); MatchKit.Set(i, 1, b, order + 1);
        return i;
    }

    /// <summary>Achskappe (Drehpunkt): runde Kappe mit Kontur und kleinem Glanzpunkt.</summary>
    public static SpriteRenderer Cap(Transform parent, Vector2 pos, float size, Color c, int order)
    {
        var r = WmcShapes.Icon(parent, pos, 2, size, c, order);
        WmcShapes.Pill(parent, pos + new Vector2(-size * 0.16f, size * 0.16f), new Vector2(size * 0.26f, size * 0.26f), new Color(1f, 1f, 1f, 0.55f),
            order + 1, size * 0.13f, null, true);
        return r;
    }
}
