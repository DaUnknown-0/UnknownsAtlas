// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "dome" (10.12.2026), "Chart the Winter Stars" (Chart Course in Hollowmere Winter): der Himmel zieht hinter dem
// Spalt der Sternwartenkuppel vorbei, wenn man seitlich zieht. Steht das Sternbild von der Karte im Spalt, seine drei
// Hauptsterne antippen. Drei Sternbilder am Himmel (Winter: Orion, Grosser Wagen, Zwillinge), eines ist je Runde gesucht.
// Sterne, Linien und Spalt zeichnet der Code (sie muessen genau sitzen); ein zweites Kleid tauscht Bilder und Namen
// (Kartentexte "dome:ORION", "dome:BIG DIPPER", "dome:GEMINI").
// Bilder: task_dome_dome (Kuppel mit freiem Spalt, 500 x 430 px), task_dome_card (.png); beide duerfen fehlen.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class MbDomeMechanic : IAtlasMechanic
{
    public string Name => "dome";
    const float SlitX = 0.75f, SlitHalf = 1.0f, SkyLo = -1.75f, SkyHi = 1.85f, Strip = 12f, Spacing = 4f, TapReach = 0.3f;
    static readonly Vector2 DomeAt = new(0.75f, -0.1f), CardAt = new(-2.45f, 0.3f);
    static readonly Color StarC = new(1f, 0.97f, 0.85f), LineC = new(0.6f, 0.75f, 1f, 0.45f), GoldC = new(1f, 0.82f, 0.3f);

    private sealed class Sign
    {
        public string Name;
        public Vector2[] Stars;
        public int[] Main;
        public (int, int)[] Lines;
    }

    // Lage in Einheiten um die Mitte des Sternbilds (vereinfacht, wie man es auf einer Sternkarte zeichnet)
    private static readonly Sign[] Signs =
    {
        new() { Name = "ORION",
            Stars = new Vector2[] { new(-0.5f, 1.0f), new(0.45f, 0.9f), new(-0.18f, 0.0f), new(0f, 0.06f), new(0.18f, 0.12f), new(-0.4f, -0.95f), new(0.5f, -0.9f) },
            Main = new[] { 0, 3, 6 }, Lines = new[] { (0, 1), (0, 2), (1, 4), (2, 3), (3, 4), (2, 5), (4, 6) } },
        new() { Name = "BIG DIPPER",
            Stars = new Vector2[] { new(-0.9f, 0.45f), new(-0.55f, 0.55f), new(-0.25f, 0.45f), new(0.1f, 0.3f), new(0.15f, -0.15f), new(0.75f, -0.2f), new(0.7f, 0.35f) },
            Main = new[] { 0, 5, 6 }, Lines = new[] { (0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 3) } },
        new() { Name = "GEMINI",
            Stars = new Vector2[] { new(-0.3f, 1.05f), new(0.3f, 0.95f), new(-0.35f, 0.35f), new(0.3f, 0.3f), new(-0.45f, -0.35f), new(0.35f, -0.3f), new(-0.55f, -1.0f), new(0.45f, -0.95f) },
            Main = new[] { 0, 1, 7 }, Lines = new[] { (0, 2), (2, 4), (4, 6), (1, 3), (3, 5), (5, 7), (2, 3) } },
    };

    private sealed class StarR { public int Sign, Index; public bool Main; public Vector2 Base; public SpriteRenderer R, Glow, Ring; }
    private sealed class LineR { public int Sign; public Vector2 A, B; public LineRenderer L; }

    private Transform _root;
    private int _target;
    private float _s, _t, _pressT;
    private readonly List<StarR> _stars = new();
    private readonly List<LineR> _lines = new();
    private readonly List<(Vector2 Base, SpriteRenderer R)> _dust = new();
    private readonly bool[] _lit = new bool[3];
    private int _litCount;
    private bool _dragging;
    private Vector2 _pressAt, _lastMouse;
    private float _moved, _flash;
    private StarR _flashStar;
    private TextMeshPro _msg;
    private InputScript _script;

    public float Progress => Done ? 1f : (Aligned ? 0.1f : 0f) + _litCount / 3f * 0.85f;
    public bool Done { get; private set; }
    public int Errors { get; private set; }

    private static float Wrap(float x) => Mathf.Repeat(x + Strip / 2f, Strip) - Strip / 2f;
    private float SignX(int i) => Wrap(i * Spacing + _s);
    private bool Aligned => Mathf.Abs(SignX(_target)) < 0.35f;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        var rnd = MbKit.RoundRandom(1301);
        _target = rnd.Next(Signs.Length);
        do _s = (float)rnd.NextDouble() * Strip; while (Mathf.Abs(SignX(_target)) < 2.2f);

        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        MatchKit.Box(root, new Vector2(SlitX, (SkyLo + SkyHi) / 2f), new Vector2(SlitHalf * 2f + 0.1f, SkyHi - SkyLo + 0.1f), new Color(0.05f, 0.07f, 0.18f), 1);
        // feiner Sternenstaub, zieht mit
        var dustRnd = new System.Random(77);
        for (int i = 0; i < 46; i++)
        {
            var b = new Vector2((float)dustRnd.NextDouble() * Strip, SkyLo + 0.1f + (float)dustRnd.NextDouble() * (SkyHi - SkyLo - 0.2f));
            float sz = 0.05f + (float)dustRnd.NextDouble() * 0.06f;
            _dust.Add((b, MatchKit.Symbol(root, Vector2.zero, 2, sz, new Color(0.8f, 0.85f, 1f, 0.35f + (float)dustRnd.NextDouble() * 0.35f), 2)));
        }
        for (int si = 0; si < Signs.Length; si++)
        {
            var sg = Signs[si];
            foreach (var (a, b) in sg.Lines)
                _lines.Add(new LineR { Sign = si, A = sg.Stars[a], B = sg.Stars[b], L = MatchKit.Line(root, LineC, 0.035f, 2) });
            for (int k = 0; k < sg.Stars.Length; k++)
            {
                bool main = System.Array.IndexOf(sg.Main, k) >= 0;
                var st = new StarR { Sign = si, Index = k, Main = main, Base = sg.Stars[k] };
                if (main) st.Glow = MbKit.Glow(root, Vector2.zero, 0.6f, new Color(1f, 0.95f, 0.75f, 0.35f), 3);
                st.R = MatchKit.Symbol(root, Vector2.zero, 2, main ? 0.24f : 0.15f, StarC, 4);
                if (main && si == _target)
                {
                    st.Ring = MatchKit.Symbol(root, Vector2.zero, 2, 0.5f, new Color(GoldC.r, GoldC.g, GoldC.b, 0f), 3);
                }
                _stars.Add(st);
            }
        }
        // Kuppel: Bild mit freiem Spalt, sonst Holzflaechen links und rechts davon
        if (MbKit.Has("task_dome_dome.png")) MbKit.Part(root, "task_dome_dome.png", DomeAt, 6, Vector2.one, Color.white);
        else
        {
            var wood = new Color(0.3f, 0.24f, 0.2f);
            MatchKit.Box(root, new Vector2((DomeAt.x - 2.5f + SlitX - SlitHalf) / 2f, DomeAt.y), new Vector2(SlitX - SlitHalf - (DomeAt.x - 2.5f), 4.3f), wood, 6);
            MatchKit.Box(root, new Vector2((SlitX + SlitHalf + DomeAt.x + 2.5f) / 2f, DomeAt.y), new Vector2(DomeAt.x + 2.5f - SlitX - SlitHalf, 4.3f), wood, 6);
            MatchKit.Box(root, new Vector2(SlitX, SkyHi + 0.1f), new Vector2(SlitHalf * 2f, 0.2f), wood, 6);
            MatchKit.Box(root, new Vector2(SlitX, SkyLo - 0.25f), new Vector2(SlitHalf * 2f, 0.5f), wood, 6);
        }
        // Sternkarte mit dem gesuchten Bild
        MbKit.Part(root, "task_dome_card.png", CardAt, 6, new Vector2(1.5f, 1.95f), new Color(0.93f, 0.87f, 0.72f));
        var tg = Signs[_target];
        const float cs = 0.55f;
        var ink = new Color(0.2f, 0.17f, 0.25f);
        var cardC = CardAt + new Vector2(0f, 0.12f);
        foreach (var (a, b) in tg.Lines)
        {
            var l = MatchKit.Line(root, new Color(ink.r, ink.g, ink.b, 0.6f), 0.03f, 7);
            MatchKit.Set(l, 0, cardC + tg.Stars[a] * cs, 7);
            MatchKit.Set(l, 1, cardC + tg.Stars[b] * cs, 7);
        }
        for (int k = 0; k < tg.Stars.Length; k++)
        {
            bool main = System.Array.IndexOf(tg.Main, k) >= 0;
            MatchKit.Symbol(root, cardC + tg.Stars[k] * cs, main ? 3 : 2, main ? 0.2f : 0.11f, main ? new Color(0.75f, 0.45f, 0.1f) : ink, 8);
        }
        MatchKit.Text(root, CardAt + new Vector2(0f, -0.78f), tg.Name, 1.5f, ink, 8);
        _msg = MbKit.Msg(root, "FIND THIS CONSTELLATION");
        Layout();
    }

    private bool InSlit(float x) => Mathf.Abs(x - SlitX) <= SlitHalf;

    private void Layout()
    {
        for (int i = 0; i < _dust.Count; i++)
        {
            var (b, r) = _dust[i];
            float x = SlitX + Wrap(b.x + _s);
            r.enabled = InSlit(x);
            if (r.enabled) MbKit.Place(r, new Vector2(x, b.y));
        }
        foreach (var st in _stars)
        {
            var p = new Vector2(SlitX + SignX(st.Sign) + st.Base.x, 0.05f + st.Base.y);
            bool on = InSlit(p.x);
            st.R.enabled = on;
            if (st.Glow != null) { st.Glow.enabled = on; MbKit.Place(st.Glow, p); }
            if (st.Ring != null) { st.Ring.enabled = on; MbKit.Place(st.Ring, p); }
            MbKit.Place(st.R, p);
        }
        float lo = SlitX - SlitHalf, hi = SlitX + SlitHalf;
        foreach (var ln in _lines)
        {
            float cx = SlitX + SignX(ln.Sign);
            var a = new Vector2(cx + ln.A.x, 0.05f + ln.A.y);
            var b = new Vector2(cx + ln.B.x, 0.05f + ln.B.y);
            if (a.x > b.x) (a, b) = (b, a);
            bool on = b.x > lo && a.x < hi;
            ln.L.enabled = on;
            if (!on) continue;
            // am Spaltrand abschneiden
            if (a.x < lo) a = Vector2.Lerp(a, b, (lo - a.x) / Mathf.Max(1e-4f, b.x - a.x));
            if (b.x > hi) b = Vector2.Lerp(a, b, (hi - a.x) / Mathf.Max(1e-4f, b.x - a.x));
            MatchKit.Set(ln.L, 0, a, 2);
            MatchKit.Set(ln.L, 1, b, 2);
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        Twinkle();
        if (Done) return;
        if (_flash > 0f)
        {
            _flash -= dt;
            if (_flashStar != null) _flashStar.R.color = _flash > 0f ? new Color(1f, 0.35f, 0.3f) : StarC;
        }
        bool inDome = MatchKit.In(mouse, new Vector2(DomeAt.x, (SkyLo + SkyHi) / 2f), new Vector2(2.5f, (SkyHi - SkyLo) / 2f + 0.2f));
        if (pressed && inDome) { _dragging = true; _pressAt = mouse; _lastMouse = mouse; _moved = 0f; _pressT = 0f; }
        if (_dragging)
        {
            _pressT += dt;
            float dx = mouse.x - _lastMouse.x;
            _moved += Mathf.Abs(dx) + Mathf.Abs(mouse.y - _lastMouse.y);
            _lastMouse = mouse;
            if (dx != 0f) { _s = Mathf.Repeat(_s + dx, Strip); Layout(); }
            if (!down)
            {
                _dragging = false;
                if (_moved < 0.15f) Tap(mouse);
            }
        }
        MbKit.Say(_msg, Aligned ? "TAP ITS THREE BRIGHT STARS" : "FIND THIS CONSTELLATION");
    }

    private void Tap(Vector2 p)
    {
        StarR hit = null;
        float best = TapReach;
        foreach (var st in _stars)
        {
            if (!st.Main || !st.R.enabled) continue;
            float d = Vector2.Distance(p, st.R.transform.localPosition);
            if (d < best) { best = d; hit = st; }
        }
        if (hit == null) return;
        if (hit.Sign != _target)
        {
            Errors++;
            _flash = 0.35f;
            _flashStar = hit;
            return;
        }
        int slot = System.Array.IndexOf(Signs[_target].Main, hit.Index);
        if (slot < 0 || _lit[slot]) return;
        _lit[slot] = true;
        _litCount++;
        hit.R.color = GoldC;
        hit.R.transform.localScale *= 1.25f;
        if (hit.Ring != null) hit.Ring.color = new Color(GoldC.r, GoldC.g, GoldC.b, 0.55f);
        if (_litCount == 3)
        {
            Done = true;
            foreach (var ln in _lines) if (ln.Sign == _target) { ln.L.startColor = ln.L.endColor = new Color(GoldC.r, GoldC.g, GoldC.b, 0.95f); ln.L.startWidth = ln.L.endWidth = 0.06f; }
            MbKit.Say(_msg, "CHARTED!");
        }
    }

    private void Twinkle()
    {
        foreach (var st in _stars)
            if (st.Glow != null) { float a = 0.28f + 0.12f * Mathf.Sin(_t * 3f + st.Index * 1.7f + st.Sign); st.Glow.color = new Color(1f, 0.95f, 0.75f, Done && st.Sign == _target ? 0.7f : a); }
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            float d = -SignX(_target);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(d) / 2.4f));
            float cl = d / steps;
            for (int i = 0; i < steps; i++)
            {
                var a = new Vector2(SlitX - cl / 2f, -1.2f);
                _script.Drag(a, a + new Vector2(cl, 0f), 0.3f);
            }
            _script.Wait(new Vector2(SlitX, 0f), 0.3f);
            foreach (int k in Signs[_target].Main)
                _script.Tap(new Vector2(SlitX + Signs[_target].Stars[k].x, 0.05f + Signs[_target].Stars[k].y)).Wait(new Vector2(SlitX, 0f), 0.15f);
            _script.Wait(new Vector2(SlitX, 0f), 1f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
