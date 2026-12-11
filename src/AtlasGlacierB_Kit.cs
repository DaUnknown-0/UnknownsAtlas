// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Helfer der Glacier-Gruppe B (AtlasGlacierB_*.cs). Bilder, Flaechen und Woelkchen kommen aus WmcKit (AtlasManorC_Kit.cs, gleiche
// Regeln: alle Bilder ueber AtlasTaskKit.Sprite und damit ueber AtlasMapDef.TaskArt der Karte, fehlt ein Bild, steht eine Flaeche).
// Neu hier: Tafel und Ueberschrift, Klaenge, die Gefahrenstufe des Schneeberichts und eine Selbstspiel-Taste.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal static class GbKit
{
    /// <summary>Farben der vier Gefahrenstufen (Sonde und Lawinentafel): gruen, gelb, orange, rot.</summary>
    public static readonly Color[] Danger =
    {
        new(0.35f, 0.78f, 0.35f), new(0.98f, 0.85f, 0.2f), new(0.98f, 0.55f, 0.15f), new(0.88f, 0.2f, 0.18f),
    };

    /// <summary>Tafel der Karte (Glacier ordnet "task_museum_panel.png" seinem Tafelbild zu) und Ueberschrift.</summary>
    public static TextMeshPro Panel(Transform root, string head)
    {
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        return MatchKit.Text(root, new Vector2(0f, 2.08f), head, 2.3f, Color.white, 30);
    }

    public static void Say(TextMeshPro t, string text) { if (t != null) t.text = AtlasTaskKit.T(text); }

    /// <summary>Hintergrundszene wie WmcScene.Put (Stufe 1), aber eine halbe Stufe tiefer gelegt: Teile, die ebenfalls auf
    /// Stufe 1 liegen (Tresen, Werkbank, Schatten), landen so sicher davor statt zufaellig dahinter.</summary>
    public static void Scene(Transform root, string file)
    {
        if (WmcKit.Find(file) == null) return;
        var p = WmcKit.Img(root, file, new Vector2(0f, -0.03f), 1, new Vector2(6.44f, 4.0f), new Color(0.2f, 0.15f, 0.12f));
        if (p.R == null) return;
        var t = p.R.transform;
        t.localPosition = new Vector3(t.localPosition.x, t.localPosition.y, -0.005f);
    }

    /// <summary>"click", "spark", "pop", "thud" (kurze erzeugte Toene, wie in Gruppe A).</summary>
    public static void Sfx(string name, float vol = 0.5f) => ManorKitA.Sfx(name, vol);

    /// <summary>Gefahrenstufe 0..3 des Schneeberichts dieser Aufgabe. Sonde (Schritt 0) und Tafel (Schritt 1) sind zwei
    /// Minispiele; damit beide dieselbe Stufe sehen, ohne Zustand ueber die Runde hinaus, wird sie aus der Aufgabe und dem
    /// ShipStatus der Runde berechnet. Ohne Aufgabe (Vorschau) zufaellig.</summary>
    public static int SnowLevel(AtlasTaskCtx ctx)
    {
        try
        {
            if (ctx?.Task == null) return Random.Range(0, 4);
            int round = ShipStatus.Instance != null ? ShipStatus.Instance.GetInstanceID() : 0;
            int who = PlayerControl.LocalPlayer != null ? PlayerControl.LocalPlayer.PlayerId : 0;
            uint h = (uint)(round * 73856093) ^ (uint)((int)ctx.Task.Id * 19349663) ^ (uint)(who * 83492791) ^ 0x5bd1e995u;
            h ^= h >> 13; h *= 0x85ebca6bu; h ^= h >> 16;
            return (int)(h % 4u);
        }
        catch { return 0; }
    }

    /// <summary>Zaehler oben links (Feinschliff 11.12.): kleines Holzschild mit n Bildchen (z. B. Kellen, Scheite), erst dunkel,
    /// erledigte hell. Mitte der Reihe bei c, Abstand dx.</summary>
    public static WmcPic[] Counter(Transform root, Vector2 c, int n, float dx, string file, Vector2 plain, Color plainC, float scale, float angle)
    {
        WmcShapes.Pill(root, c, new Vector2(n * dx + 0.2f, 0.56f), new Color(0.36f, 0.25f, 0.16f, 0.95f), 3, 0.16f);
        var r = new WmcPic[n];
        for (int i = 0; i < n; i++)
        {
            r[i] = WmcKit.Img(root, file, c + new Vector2((i - (n - 1) / 2f) * dx, 0f), 4, plain, plainC);
            r[i].Scale = scale;
            r[i].Angle = angle;
            r[i].Tint(Dim);
        }
        return r;
    }

    public static readonly Color Dim = new(0.18f, 0.14f, 0.12f, 0.75f);

    /// <summary>Zaehler-Bildchen als erledigt zeigen.</summary>
    public static void CountOn(WmcPic p, float scale)
    {
        if (p == null) return;
        p.Tint(Color.white);
        p.Scale = scale * 1.15f;
    }

    /// <summary>Abstand eines Punktes zu einem Rechteck (0 = innen).</summary>
    public static bool InRect(Vector2 p, Vector2 c, Vector2 size) => MatchKit.In(p, c, size * 0.5f);
}

/// <summary>Selbstspiel mit Rueckkopplung: kurze Klicks und Halten, gesteuert aus dem Zustand des Bausteins.</summary>
internal sealed class GbSim
{
    private float _hold, _pause;
    public bool Down => _hold > 0f;

    /// <summary>Einen Klick ausloesen (nur wenn frei).</summary>
    public void Click(float len = 0.08f) { if (_hold <= 0f && _pause <= 0f) { _hold = len; _pause = len + 0.1f; } }
    public bool Free => _hold <= 0f && _pause <= 0f;

    public void Tick(float dt)
    {
        if (_hold > 0f) _hold -= dt;
        if (_pause > 0f) _pause -= dt;
    }
}

/// <summary>Ausschnitt eines Bildes (Feinschliff 11.12.): zeigt nur die Spalten x0..x1 und Zeilen y0..y1 (Pixel, Ursprung unten links)
/// an der Stelle, an der sie im ganzen Bild laegen. So waechst z. B. eine Wachsschicht in Skiform von links nach rechts. Fehlt das
/// Bild, steht eine schlichte Flaeche im selben Ausschnitt.</summary>
internal sealed class GbClip
{
    public WmcPic P;
    private Texture2D _tex;
    private string _file;
    private int _w, _h, _k0 = -1, _k1, _k2, _k3;
    private Vector2 _origin;                                  // Lage der linken unteren Bildecke
    private Sprite _cur;                                      // zuletzt gezeigter Ausschnitt (fuer den Ueberlauf des Caches)
    private static readonly System.Collections.Generic.Dictionary<string, Sprite> _cache = new();
    // Ausschnitte mit Bild, deren Renderer noch leben koennen: beim Ueberlauf bleiben ihre gezeigten Sprites erhalten (Pruefung 11.12.)
    private static readonly System.Collections.Generic.List<GbClip> _live = new();

    internal static GbClip Make(Transform parent, string file, Vector2 center, Vector2 size, int order, Color c)
    {
        var g = new GbClip { _w = Mathf.RoundToInt(size.x * 100f), _h = Mathf.RoundToInt(size.y * 100f) };
        g.P = new WmcPic { T = WmcKit.Group(parent, "clip", center - size / 2f), Base = c };
        string found = WmcKit.Find(file);
        Sprite full = found != null ? AtlasAssets.TaskSprite(found, 100f, Vector2.zero) : null;
        if (full != null && full.texture != null)
        {
            g._tex = full.texture; g._file = found; g._w = g._tex.width; g._h = g._tex.height;
            var go = new GameObject("cut") { layer = 5 };
            go.transform.SetParent(g.P.T, false);
            go.transform.localPosition = new Vector3(0f, 0f, -order * 0.01f);
            g.P.R = go.AddComponent<SpriteRenderer>();
            g.P.R.sortingOrder = order;
            g.P.R.color = c;
            _live.RemoveAll(x => x.P.R == null);
            _live.Add(g);
        }
        else
        {
            g.P.Plain = true;
            g.P.R = MatchKit.Box(g.P.T, Vector2.zero, new Vector2(0.16f, 0.16f), c, order);
        }
        g._origin = center - new Vector2(g._w, g._h) / 200f;
        g.P.T.localPosition = new Vector3(g._origin.x, g._origin.y, 0f);
        g.Show(0, 0, 0, 0);
        return g;
    }

    public int Width => _w;
    public bool On { set => P.On = value; }
    public void Tint(Color c) => P.Tint(c);

    /// <summary>Spalte eines Weltpunktes (x) im Bild.</summary>
    public int Col(float x) => Mathf.Clamp(Mathf.RoundToInt((x - _origin.x) * 100f), 0, _w);

    public void Show(int x0, int x1, int y0, int y1)
    {
        x0 = Mathf.Clamp(x0, 0, _w); x1 = Mathf.Clamp(x1, 0, _w); y0 = Mathf.Clamp(y0, 0, _h); y1 = Mathf.Clamp(y1, 0, _h);
        // auf 3 px runden: weniger neue Sprites, sieht man nicht
        if (x1 < _w) x1 -= x1 % 3;
        if (x0 > 0) x0 -= x0 % 3;
        if (x1 - x0 < 1 || y1 - y0 < 1) { P.R.enabled = false; return; }
        P.R.enabled = true;
        if (P.Plain)
        {
            var size = new Vector2(x1 - x0, y1 - y0) / 100f;
            P.R.transform.localPosition = new Vector3(x0 / 100f + size.x / 2f, y0 / 100f + size.y / 2f, P.R.transform.localPosition.z);
            P.R.transform.localScale = new Vector3(size.x / 0.16f, size.y / 0.16f, 1f);
            return;
        }
        if (x0 == _k0 && x1 == _k1 && y0 == _k2 && y1 == _k3 && P.R.sprite != null) return;
        _k0 = x0; _k1 = x1; _k2 = y0; _k3 = y1;
        string key = $"{_file}#{x0}#{x1}#{y0}#{y1}";
        if (!_cache.TryGetValue(key, out var s) || s == null || s.texture != _tex)
        {
            if (_cache.Count > 600)
            {
                // nur zerstoeren, was keine lebende Spur gerade zeigt (Pruefung 11.12.: fertige Spuren werden nicht nachgezeichnet
                // und verloren sonst ihr Bild)
                _live.RemoveAll(x => x.P.R == null);
                var kept = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, Sprite>>();
                foreach (var kv in _cache)
                {
                    if (kv.Value == null) continue;
                    bool shown = false;
                    foreach (var c in _live) if (ReferenceEquals(c._cur, kv.Value)) { shown = true; break; }
                    if (shown) kept.Add(kv);
                    else Object.Destroy(kv.Value);
                }
                _cache.Clear();
                foreach (var kv in kept) _cache[kv.Key] = kv.Value;
            }
            s = Sprite.Create(_tex, new Rect(x0, y0, x1 - x0, y1 - y0), Vector2.zero, 100f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            _cache[key] = s;
        }
        P.R.sprite = _cur = s;
        P.R.transform.localPosition = new Vector3(x0 / 100f, y0 / 100f, P.R.transform.localPosition.z);
    }
}
