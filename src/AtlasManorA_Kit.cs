// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Helfer der Gruppe A (AtlasManorA_*.cs): Bild oder schlichte Ersatzflaeche, Drehgruppen mit frei gewaehltem Drehpunkt,
// Boegen und Kreise aus Linien, kurze synthetische Klickgeraeusche. Alle Bilder gehen ueber AtlasTaskKit.Sprite, also
// ueber AtlasMapDef.TaskArt der Karte ("art:datei" -> eigene Datei); fehlt ein Bild, steht eine farbige Flaeche da.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal static class ManorKitA
{
    /// <summary>Kopfzeile der Mechanik (unter dem Titelschild, y 2,05).</summary>
    public const float HeadY = 2.05f;

    /// <summary>Bild der Karte, sonst eine Flaeche in der erwarteten Groesse (der Baustein stuerzt ohne Bild nicht ab).</summary>
    public static SpriteRenderer Pic(Transform parent, string file, Vector2 pos, int order, Vector2 size, Color plain)
    {
        if (AtlasAssets.TaskArtExists(file))
        {
            var sr = AtlasTaskKit.Sprite(parent, file, 100f, pos, order);
            if (sr.sprite != null) return sr;
            Object.Destroy(sr.gameObject);
        }
        // Ersatz in Bildgroesse (Massstab 1 wie ein Bild, damit Skalieren und Drehen im Baustein gleich wirken)
        var go = new GameObject(file) { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, -order * 0.01f);
        var box = go.AddComponent<SpriteRenderer>();
        box.sprite = PlainSprite(size);
        box.color = plain;
        box.sortingOrder = order;
        return box;
    }

    private static readonly Dictionary<int, Sprite> Plains = new();

    /// <summary>Weisse Flaeche mit runden Ecken und dunklerem Rand, 50 px je Einheit, je Groesse einmal erzeugt.</summary>
    private static Sprite PlainSprite(Vector2 size)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(size.x * 50f), 4, 400), h = Mathf.Clamp(Mathf.RoundToInt(size.y * 50f), 4, 400);
        int key = w * 1000 + h;
        if (Plains.TryGetValue(key, out var s) && s != null) return s;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        float r = Mathf.Min(w, h) * 0.2f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Abstand zur abgerundeten Kante (negativ = innen)
                float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - w / 2f) - (w / 2f - r)), dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - h / 2f) - (h / 2f - r));
                float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                byte v = d > -2.5f ? (byte)150 : (byte)255;
                px[y * w + x] = Fast.C32(v, v, v, a);
            }
        Fast.Pixels(tex, px);
        tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0, 0, w, h), Fast.V2(0.5f, 0.5f), 50f);
        s.hideFlags = HideFlags.HideAndDontSave;
        Plains[key] = s;
        return s;
    }

    /// <summary>Gibt es das Bild auf dieser Karte?</summary>
    public static bool Has(string file) => AtlasAssets.TaskArtExists(file);

    /// <summary>Leere Gruppe (Drehpunkt, Sammelobjekt) an einer Stelle der Tafel.</summary>
    public static Transform Group(Transform parent, string name, Vector2 pos)
    {
        var go = new GameObject(name) { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        return go.transform;
    }

    /// <summary>Bild an einem Drehpunkt: die Gruppe sitzt auf pivot, das Bild mit seiner Mitte bei pivot + offset.
    /// Dreht man die Gruppe, dreht sich das Bild um den Drehpunkt (Hebel, Zeiger, Feder).</summary>
    public static Transform Pivot(Transform parent, string file, Vector2 pivot, Vector2 offset, int order, Vector2 size, Color plain)
    {
        var g = Group(parent, file + "_pivot", pivot);
        Pic(g, file, offset, order, size, plain);
        return g;
    }

    /// <summary>Kopfzeile in Grossbuchstaben (Text der Karte ueber TaskText).</summary>
    public static TextMeshPro Head(Transform root, string text, float size = 2.3f) =>
        MatchKit.Text(root, new Vector2(0f, HeadY), text, size, Color.white, 30);

    /// <summary>Text neu setzen (ueber TaskText der Karte).</summary>
    public static void Say(TextMeshPro t, string text)
    {
        if (t == null) return;
        string s = AtlasTaskKit.T(text);
        if (t.text != s) t.text = s;
    }

    /// <summary>Kreisbogen (Grad, mathematisch: 0 = rechts, gegen den Uhrzeigersinn) aus einer Linie.</summary>
    public static LineRenderer Arc(Transform parent, Vector2 c, float r, float a0, float a1, Color col, float width, int order, int n = 32)
    {
        var lr = MatchKit.Line(parent, col, width, order, n + 1);
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
            MatchKit.Set(lr, i, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, order);
        }
        return lr;
    }

    /// <summary>Ellipse (Kordel, Ring) neu setzen.</summary>
    public static void Ellipse(LineRenderer lr, Vector2 c, float rx, float ry, int order)
    {
        int n = lr.positionCount;
        for (int i = 0; i < n; i++)
        {
            float a = i / (float)(n - 1) * Mathf.PI * 2f;
            MatchKit.Set(lr, i, c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry), order);
        }
    }

    /// <summary>Weicher Lichtpunkt (Kreis, halb durchsichtig) fuer Gluehen und Lampen.</summary>
    public static SpriteRenderer Glow(Transform parent, Vector2 pos, float size, Color c, int order) =>
        MatchKit.Symbol(parent, pos, 2, size, c, order);

    public static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }
    }

    public static void Move(Transform t, Vector2 p) => t.localPosition = Fast.V3(p.x, p.y, t.localPosition.z);

    public static float Dist(Vector2 p, Transform t) => Vector2.Distance(p, t.localPosition);

    /// <summary>Abstand eines Punktes zu einer Strecke.</summary>
    public static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>Durchhaengendes Kabel von a nach b (Parabel), sag = Durchhang in der Mitte.</summary>
    public static void Sag(LineRenderer lr, Vector2 a, Vector2 b, float sag, int order)
    {
        int n = lr.positionCount;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)(n - 1);
            var p = Vector2.Lerp(a, b, k) - new Vector2(0f, sag * 4f * k * (1f - k));
            MatchKit.Set(lr, i, p, order);
        }
    }

    // ---- kurze Toene, einmal erzeugt (wie AtlasTaskUi)

    private const int Rate = 22050;
    private static readonly Dictionary<string, AudioClip> Clips = new();

    /// <summary>"click" (Raste, Schalter), "spark" (Funke, Fehlgriff), "pop" (eingerastet), "thud" (dumpfer Aufprall).</summary>
    public static void Sfx(string name, float vol = 0.5f)
    {
        try
        {
            if (SoundManager.Instance == null) return;
            if (!Clips.TryGetValue(name, out var c) || c == null)
            {
                c = AtlasSfx.Clip("task_" + name);
                if (c == null)
                {
                    float[] s = Make(name);
                    c = AudioClip.Create("atlas_manora_" + name, s.Length, 1, Rate, false);
                    c.hideFlags |= HideFlags.HideAndDontSave;
                    ClipFill.SetData(c, s, 1);
                }
                Clips[name] = c;
            }
            SoundManager.Instance.PlaySound(c, false, vol);
        }
        catch { }
    }

    private static float[] Make(string name)
    {
        float len = name switch { "click" => 0.05f, "pop" => 0.12f, "thud" => 0.22f, _ => 0.16f };
        int n = (int)(Rate * len);
        var s = new float[n];
        var rnd = new System.Random(name.Length * 31 + 3);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate, noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
            s[i] = name switch
            {
                "click" => (noise * 0.5f + Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.4f) * Mathf.Exp(-t * 160f),
                "pop" => Mathf.Sin(2f * Mathf.PI * (520f + 900f * t) * t) * Mathf.Exp(-t * 30f) * 0.5f,
                "thud" => (Mathf.Sin(2f * Mathf.PI * (110f - 120f * t) * t) * 0.7f + noise * 0.2f) * Mathf.Exp(-t * 18f),
                _ => noise * Mathf.Exp(-t * 26f) * 0.45f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 60f * t)),
            };
            s[i] *= Mathf.Min(1f, t * 600f);
        }
        return s;
    }
}

/// <summary>Feinschliff MF (11.12.): kleine Formen fuer die Gruppen A und B auf Basis von WmcShapes (Gruppe C).</summary>
internal static class WmfKit
{
    internal static readonly Color Metal = new(0.55f, 0.56f, 0.6f), SlotDark = new(0.14f, 0.13f, 0.14f), Brass = new(0.78f, 0.62f, 0.3f);

    /// <summary>Kulisse: Platte mit Schlitz (wie beim Gashebel in pullstart). Platte auf order, Schlitz auf order + 1.</summary>
    internal static void Slot(Transform root, Vector2 c, Vector2 size, bool vertical, int order, Color? plate = null)
    {
        WmcShapes.Pill(root, c, size, plate ?? Metal, order, Mathf.Min(0.1f, Mathf.Min(size.x, size.y) * 0.5f));
        var slot = vertical ? new Vector2(0.11f, size.y - 0.22f) : new Vector2(size.x - 0.22f, 0.11f);
        WmcShapes.Pill(root, c, slot, SlotDark, order + 1, 0.055f);
    }
}
