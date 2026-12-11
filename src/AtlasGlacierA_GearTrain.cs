// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "geartrain" (Start Reactor, Glacier Gruppe A 11.12.). Drei Zahnraeder liegen links neben dem Getriebe (Plaetze je
// Runde neu), auf der Platte stehen drei Achsen. Ein blasser Ring um jede Achse zeigt, welche Groesse dort hingehoert. Rad
// auf die passende Achse ziehen: es rastet ein. Auf die falsche Achse: es klemmt, wackelt und springt zurueck (Fehler).
// Sitzen alle drei, leuchtet der Startknopf; ein Druck, und die Raeder drehen sich ineinander, das Seil oben laeuft an.
// Bilder (TaskArt der Karte): task_geartrain_plate.png (Getriebeplatte, 420x330), task_geartrain_gear0/1/2.png (Raeder
// gross, mittel, klein: 156, 110, 72), task_geartrain_button.png (Startknopf, 80), task_geartrain_pulley.png (Seilrolle, 90).
// Achsen, Ringe, Riemen, Seil und Sessel zeichnet der Baustein.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaGearTrainMechanic : IAtlasMechanic
{
    public string Name => "geartrain";
    const int N = 3;
    static readonly float[] R = { 0.78f, 0.55f, 0.36f };
    static readonly Vector2 PlateAt = new(0.45f, -0.3f), ButtonAt = new(2.62f, -1.35f), PulleyAt = new(2.7f, 1.05f);
    static readonly Vector2[] Axle = { new(-0.6f, -0.6f), new(0.56f, 0.02f), new(1.42f, -0.26f) };
    static readonly Vector2[] Slots = { new(-2.45f, 1.08f), new(-2.25f, -0.32f), new(-2.55f, -1.45f) };
    static readonly Color[] Plain = { new(0.72f, 0.55f, 0.3f), new(0.6f, 0.62f, 0.66f), new(0.8f, 0.45f, 0.25f) };
    const float CableY = 1.62f, RunNeed = 1.1f, Spin0 = 110f;

    private Transform _root;
    private readonly Transform[] _gear = new Transform[N];
    private readonly Vector2[] _home = new Vector2[N];
    private readonly bool[] _seated = new bool[N];
    private readonly LineRenderer[] _ring = new LineRenderer[N];
    private readonly List<Transform> _chairs = new();
    private SpriteRenderer _button, _buttonGlow;
    private Transform _pulley;
    private TextMeshPro _msg;
    private InputScript _script;
    private int _drag = -1, _jam = -1;
    private float _jamT, _flyT = -1f, _run = -1f, _t, _rot, _push;
    private Vector2 _grabOff, _flyFrom;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            int n = 0;
            for (int i = 0; i < N; i++) if (_seated[i]) n++;
            return n / (float)N * 0.75f + (_run >= 0f ? 0.25f * Mathf.Clamp01(_run / RunNeed) : 0f);
        }
    }

    private bool AllSeated => _seated[0] && _seated[1] && _seated[2];

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GaKit.Pic(root, "task_geartrain_plate.png", PlateAt, 1, new Vector2(4.2f, 3.3f), new Color(0.36f, 0.4f, 0.45f));
        // Seil mit Sesseln oben, Seilrolle rechts, Riemen von der kleinen Achse zur Rolle
        // Feinschliff 11.12.: Seil und Riemen mit Kontur, kleine Gondeln (Bild der Gondel) an Gehaengen statt Flaechen
        GaShapes.Rail(root, new Vector2(-3.2f, CableY), PulleyAt + new Vector2(0f, 0.42f), new Color(0.42f, 0.44f, 0.5f), 0.07f, 2);
        for (int i = 0; i < 5; i++)
        {
            var c = GaKit.Group(root, "chair", new Vector2(-2.9f + i * 1.25f, CableY));
            WmcShapes.Pill(c, new Vector2(0f, -0.1f), new Vector2(0.06f, 0.24f), new Color(0.3f, 0.31f, 0.35f), 3, 0.03f);
            WmcShapes.Icon(c, Vector2.zero, 2, 0.13f, new Color(0.55f, 0.57f, 0.62f), 4);
            var cab = WmcKit.Img(c, "task_geartrain_cabin.png", new Vector2(0f, -0.38f), 3, new Vector2(0.4f, 0.36f), new Color(0.78f, 0.25f, 0.2f));
            if (!cab.Plain) cab.Scale = 0.28f;
            _chairs.Add(c);
        }
        GaShapes.Rail(root, Axle[2], PulleyAt, new Color(0.24f, 0.24f, 0.27f), 0.11f, 2);
        _pulley = GaKit.Pic(root, "task_geartrain_pulley.png", PulleyAt, 3, new Vector2(0.9f, 0.9f), new Color(0.5f, 0.52f, 0.56f)).transform;
        for (int i = 0; i < N; i++)
        {
            _ring[i] = GaKit.Arc(root, Axle[i], R[i] * 0.92f, 0f, 360f, new Color(1f, 1f, 1f, 0.35f), 0.05f, 2, 48);
            WmcShapes.Pill(root, Axle[i], Vector2.one * (0.2f + R[i] * 0.22f), new Color(0.2f, 0.2f, 0.23f), 3, (0.2f + R[i] * 0.22f) * 0.5f);
            GaShapes.Cap(root, Axle[i], 0.14f, new Color(0.7f, 0.72f, 0.75f), 4);
        }
        var slots = new List<Vector2>(Slots);
        GaKit.Shuffle(slots);
        // das grosse Rad nie in die unterste Reihe (es ragte sonst in die Leiste)
        int big = slots.IndexOf(Slots[2]);
        if (big == 0) (slots[0], slots[1]) = (slots[1], slots[0]);
        for (int i = 0; i < N; i++)
        {
            _home[i] = slots[i];
            _gear[i] = GaKit.Pic(root, $"task_geartrain_gear{i}.png", _home[i], 6 + i, new Vector2(R[i] * 2f, R[i] * 2f), Plain[i]).transform;
            GaKit.Rotate(_gear[i], Random.Range(0f, 360f));
        }
        _buttonGlow = GaKit.Glow(root, ButtonAt, 1.0f, new Color(1f, 0.4f, 0.3f, 0f), 4);
        _button = GaKit.Pic(root, "task_geartrain_button.png", ButtonAt, 5, new Vector2(0.8f, 0.8f), new Color(0.85f, 0.2f, 0.18f));
        _msg = GaKit.Head(root, "PUT EACH GEAR ON ITS AXLE");
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _push = Mathf.Max(0f, _push - dt * 4f);
        TickJam(dt);
        if (_run >= 0f)
        {
            // laufendes Getriebe: Raeder ineinander, Rolle, Seil mit Sesseln
            _run += dt;
            float spin = Spin0 * Mathf.Clamp01(_run / 0.4f);
            _rot += spin * dt;
            GaKit.Rotate(_gear[0], _rot);
            GaKit.Rotate(_gear[1], -_rot * R[0] / R[1] + 15f);
            GaKit.Rotate(_gear[2], _rot * R[0] / R[2]);
            GaKit.Rotate(_pulley, _rot * R[0] / R[2] * 0.4f);
            foreach (var c in _chairs)
            {
                var p = (Vector2)c.localPosition + new Vector2(-spin / Spin0 * 1.1f * dt, 0f);
                if (p.x < -3.1f) p.x += 6.25f;
                GaKit.Move(c, p);
                c.gameObject.SetActive(p.x < PulleyAt.x - 0.2f);
            }
            if (!Done && _run >= RunNeed) { Done = true; GaKit.Say(_msg, "THE LIFT IS RUNNING"); }
            ShowButton();
            return;
        }
        ShowButton();
        if (_jam >= 0 || _flyT >= 0f) return;

        if (pressed && _drag < 0)
        {
            if (Vector2.Distance(mouse, ButtonAt) < 0.45f)
            {
                _push = 1f;
                if (AllSeated) { _run = 0f; GaKit.Sfx("click", 0.6f); GaKit.Say(_msg, "STARTING..."); }
                else { GaKit.Sfx("spark", 0.35f); GaKit.Say(_msg, "FIT ALL THREE GEARS FIRST"); }
                return;
            }
            for (int i = N - 1; i >= 0; i--)
            {
                if (_seated[i] || Vector2.Distance(mouse, _gear[i].localPosition) > R[i] * 0.95f) continue;
                _drag = i;
                _grabOff = (Vector2)_gear[i].localPosition - mouse;
                break;
            }
        }
        if (_drag < 0) return;
        var g = _gear[_drag];
        GaKit.Move(g, mouse + _grabOff);
        g.localScale = Vector3.one * 1.06f;
        if (down) return;
        g.localScale = Vector3.one;
        int at = -1;
        float best = 0.55f;
        for (int k = 0; k < N; k++)
        {
            if (_seated[k]) continue;
            float d = Vector2.Distance(g.localPosition, Axle[k]);
            if (d < best) { best = d; at = k; }
        }
        if (at == _drag)
        {
            _seated[at] = true;
            GaKit.Move(g, Axle[at]);
            _ring[at].gameObject.SetActive(false);
            GaKit.Sfx("pop", 0.55f);
            GaKit.Say(_msg, AllSeated ? "PRESS START" : "PUT EACH GEAR ON ITS AXLE");
        }
        else if (at >= 0)
        {
            // falsche Achse: klemmt, wackelt, springt zurueck
            _jam = _drag;
            _jamT = 0.4f;
            GaKit.Move(g, Axle[at]);
            Errors++;
            GaKit.Sfx("spark", 0.45f);
            GaKit.Say(_msg, "WRONG SIZE: IT JAMS");
        }
        else { _flyFrom = g.localPosition; _flyT = 0f; _jam = -1; _flyGear = _drag; }
        _drag = -1;
    }

    private int _flyGear = -1;

    private void TickJam(float dt)
    {
        if (_jam >= 0)
        {
            _jamT -= dt;
            var g = _gear[_jam];
            GaKit.Rotate(g, g.localEulerAngles.z + Mathf.Sin(_t * 60f) * 2.5f);
            if (_jamT <= 0f) { _flyFrom = g.localPosition; _flyT = 0f; _flyGear = _jam; _jam = -1; }
            return;
        }
        if (_flyT < 0f || _flyGear < 0) return;
        _flyT = Mathf.Min(1f, _flyT + dt / 0.3f);
        float k = Mathf.SmoothStep(0f, 1f, _flyT);
        GaKit.Move(_gear[_flyGear], Vector2.Lerp(_flyFrom, _home[_flyGear], k) + new Vector2(0f, Mathf.Sin(k * Mathf.PI) * 0.4f));
        if (_flyT >= 1f) { _flyT = -1f; _flyGear = -1; }
    }

    private void ShowButton()
    {
        bool ready = AllSeated && _run < 0f;
        float a = ready ? 0.35f + 0.3f * Mathf.Sin(_t * 6f) : _run >= 0f ? 0.25f : 0f;
        _buttonGlow.color = new Color(1f, _run >= 0f ? 0.9f : 0.4f, 0.3f, a);
        float s = 1f - 0.12f * _push;
        _button.transform.localScale = new Vector3(s, s, 1f);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            for (int i = 0; i < N; i++) _script.Drag(_home[i], Axle[i], 0.35f).Wait(Axle[i], 0.1f);
            _script.Tap(ButtonAt).Wait(ButtonAt, 2f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
