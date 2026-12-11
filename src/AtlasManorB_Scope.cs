// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "scope" (10.12.2026), "Focus the Telescope" (Stabilize Steering in Hollowmere Winter): Blick durchs Okular. Erst am
// Fokusrad drehen, bis das Bild scharf ist (Unschaerfe: zwei versetzte, halbdurchsichtige Kopien des Objekts, die mit dem
// Fokus zusammenlaufen). Dann driftet das Objekt langsam weg; man zieht das Fernrohr nach (ziehen im Okular), bis es drei
// Sekunden im Fadenkreuz war (verlassen kostet etwas, setzt aber nicht zurueck). Winter: ein Komet; ganz selten (1 zu 20)
// zieht ein Schlitten durchs Bild.
// Bilder: task_scope_ring (Okularrand, 390 px), task_scope_comet, task_scope_sleigh, task_scope_knob (.png); jedes darf fehlen.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class MbScopeMechanic : IAtlasMechanic
{
    public string Name => "scope";
    const float R = 1.85f, SharpTol = 0.05f, BlurAt = 0.6f, Drift = 0.42f, InRing = 0.36f, HoldNeed = 3f, MaxOff = 1.3f;
    static readonly Vector2 V = new(-0.75f, -0.05f), K = new(2.35f, 0.1f);
    // Feinschliff MF: Dunkel ueber die ganze Tafel (vorher endete es mit harter Kante an der Tapete); der Fokusknopf sitzt
    // auf einer eigenen Holzplatte
    static readonly Rect Dark = new(-3.25f, -2.25f, 6.5f, 4.5f);

    private Transform _root;
    private MbPart _comet, _ghostA, _ghostB, _sleigh, _knob;
    private readonly List<(Vector2 P, SpriteRenderer R, float Size)> _stars = new();
    private readonly List<sbyte> _starOn = new();     // zuletzt gesetztes enabled je Stern (-1 unbekannt); spart den Il2Cpp-Lesezugriff je Frame (RV2)
    private LineRenderer _hx, _hy, _ring;
    private readonly List<SpriteRenderer> _ticks = new();
    private Rotary _rot;
    private TextMeshPro _msg;
    private InputScript _script;

    private int _stage;                              // 0 scharf stellen, 1 nachfuehren
    private float _focus, _sharpT, _hold, _t, _heading, _sleighT = -1f;
    private Vector2 _obj, _pan, _vel, _last;
    private bool _panning, _sled, _simDown;
    private Vector2 _simMouse;

    public float Progress => Done ? 1f : _stage == 0 ? Mathf.Clamp01(1f - Mathf.Abs(_focus) / 1.1f) * 0.4f : 0.4f + _hold / HoldNeed * 0.6f;
    public bool Done { get; private set; }

    private Vector2 Off => _obj + _pan;                   // Objekt relativ zur Okularmitte

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        _focus = (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.6f, 1.0f);
        _obj = Random.insideUnitCircle * 0.45f;
        _heading = Random.Range(0f, 360f);
        // Autotest "scope@1": der seltene Schlitten fliegt sicher durchs Bild (StabilizeSteering hat nur einen Schritt)
        _sled = Random.value < 0.05f || (AtlasMapShot.AutotestRun && ctx.Step == 1);

        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        MatchKit.Box(root, V, new Vector2(R * 2f, R * 2f), new Color(0.04f, 0.06f, 0.16f), 1);
        var rnd = new System.Random(31);
        for (int i = 0; i < 70; i++)
        {
            var p = new Vector2((float)rnd.NextDouble() * 6f - 3f, (float)rnd.NextDouble() * 6f - 3f);
            float sz = 0.05f + (float)rnd.NextDouble() * 0.07f;
            _stars.Add((p, MatchKit.Symbol(root, V, 2, sz, new Color(0.85f, 0.9f, 1f, 0.5f + (float)rnd.NextDouble() * 0.4f), 2), sz));
        }
        var cometSize = new Vector2(1.3f, 0.55f);
        var cometC = new Color(0.8f, 0.92f, 1f);
        _ghostA = MbKit.Part(root, "task_scope_comet.png", V, 3, cometSize, cometC, true);
        _ghostB = MbKit.Part(root, "task_scope_comet.png", V, 3, cometSize, cometC, true);
        _comet = MbKit.Part(root, "task_scope_comet.png", V, 4, cometSize, cometC, true);
        _sleigh = MbKit.Part(root, "task_scope_sleigh.png", V, 4, new Vector2(1.1f, 0.45f), new Color(0.1f, 0.1f, 0.12f));
        _sleigh.Shown = false;

        // Fadenkreuz und Ring (genaue Lage: Code)
        var cross = new Color(1f, 0.45f, 0.4f, 0.7f);
        _hx = MatchKit.Line(root, cross, 0.025f, 6); MatchKit.Set(_hx, 0, V + new Vector2(-R, 0f), 6); MatchKit.Set(_hx, 1, V + new Vector2(R, 0f), 6);
        _hy = MatchKit.Line(root, cross, 0.025f, 6); MatchKit.Set(_hy, 0, V + new Vector2(0f, -R), 6); MatchKit.Set(_hy, 1, V + new Vector2(0f, R), 6);
        _ring = MatchKit.Line(root, cross, 0.03f, 6, 33);
        for (int i = 0; i <= 32; i++)
        {
            float a = i / 32f * Mathf.PI * 2f;
            MatchKit.Set(_ring, i, V + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * InRing, 6);
        }
        for (int i = 0; i < 12; i++)
        {
            float a = (90f - i * 30f) * Mathf.Deg2Rad;
            _ticks.Add(MatchKit.Symbol(root, V + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.6f, 2, 0.09f, new Color(1f, 1f, 1f, 0.2f), 6));
        }
        var dark = new MbDarkness(root, Dark, new Color(0.03f, 0.03f, 0.05f, 1f), 8, sharp: true);
        dark.Set(V, R);
        MbKit.Part(root, "task_scope_ring.png", V, 9, new Vector2(R * 2f + 0.2f, R * 2f + 0.2f), new Color(0.55f, 0.45f, 0.25f, 0f), true);
        WmcShapes.Pill(root, K + new Vector2(0f, -0.22f), new Vector2(1.6f, 2.25f), new Color(0.32f, 0.21f, 0.13f), 9, 0.18f);
        _knob = MbKit.Part(root, "task_scope_knob.png", K, 10, new Vector2(1.4f, 1.4f), new Color(0.6f, 0.48f, 0.25f), true);
        if (_knob.Plain) MatchKit.Box(_knob.T, new Vector2(0f, 0.45f), new Vector2(0.1f, 0.4f), new Color(0.2f, 0.15f, 0.1f), 11);
        MatchKit.Text(root, K + new Vector2(0f, -0.95f), "FOCUS", 1.5f, Color.white, 11);
        _rot = new Rotary(K, 0.15f, 0.9f);
        _msg = MbKit.Msg(root, "TURN THE FOCUS WHEEL");
        Show();
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        if (Done) { Show(); return; }
        if (_stage == 0)
        {
            _rot.Tick(mouse, down, pressed);
            _focus -= _rot.Delta / 360f;
            _knob.Rot = _knob.T.localEulerAngles.z + _rot.Delta;
            _sharpT = Mathf.Abs(_focus) < SharpTol ? _sharpT + dt : 0f;
            if (_sharpT > 0.35f) { _stage = 1; _focus = 0f; _vel = Dir() * Drift; }
            MbKit.Say(_msg, Mathf.Abs(_focus) < 0.25f ? "ALMOST SHARP" : "TURN THE FOCUS WHEEL");
            Show();
            return;
        }

        // Objekt driftet; die Richtung dreht langsam, am Okularrand prallt es zurueck
        _heading += Mathf.Sin(_t * 0.9f) * 40f * dt;
        _vel = Vector2.Lerp(_vel, Dir() * Drift, dt * 0.8f);
        _obj += _vel * dt;
        if (Off.magnitude > MaxOff)
        {
            var n = Off.normalized;
            _obj -= n * (Off.magnitude - MaxOff);
            _heading = Mathf.Atan2(-n.y, -n.x) * Mathf.Rad2Deg + Random.Range(-40f, 40f);
            _vel = Dir() * Drift;
        }
        // Fernrohr nachfuehren: im Okular ziehen
        if (pressed && Vector2.Distance(mouse, V) < R) { _panning = true; _last = mouse; }
        if (!down) _panning = false;
        if (_panning)
        {
            _pan += mouse - _last;
            _last = mouse;
            if (Off.magnitude > MaxOff + 0.2f) _pan -= Off.normalized * (Off.magnitude - MaxOff - 0.2f);
        }
        bool on = Off.magnitude < InRing;
        _hold = on ? Mathf.Min(HoldNeed, _hold + dt) : Mathf.Max(0f, _hold - dt * 0.5f);
        if (_sled && _sleighT < 0f && _t > 1.2f) _sleighT = 0f;
        if (_sleighT >= 0f) _sleighT += dt;
        MbKit.Say(_msg, on ? "HOLD IT THERE" : "KEEP IT IN THE CROSSHAIR");
        if (_hold >= HoldNeed) { Done = true; MbKit.Say(_msg, "GOT IT!"); }
        Show();
    }

    private Vector2 Dir() => new(Mathf.Cos(_heading * Mathf.Deg2Rad), Mathf.Sin(_heading * Mathf.Deg2Rad));

    private void Show()
    {
        float blur = _stage == 0 ? Mathf.Clamp01(Mathf.Abs(_focus) / BlurAt) : 0f;
        var c = V + Off;
        var g = new Vector2(0.32f, 0.12f) * blur;
        _comet.Pos = c;
        _ghostA.Pos = c + g;
        _ghostB.Pos = c - g;
        _comet.Alpha(1f - 0.55f * blur);
        _ghostA.Alpha(0.45f * blur);
        _ghostB.Alpha(0.45f * blur);
        _comet.Scale = 1f + 0.15f * blur;
        while (_starOn.Count < _stars.Count) _starOn.Add(-1);
        for (int i = 0; i < _stars.Count; i++)
        {
            var (p, r, size) = _stars[i];
            var q = new Vector2(Mathf.Repeat(p.x + _pan.x + 3f, 6f) - 3f, Mathf.Repeat(p.y + _pan.y + 3f, 6f) - 3f);
            bool vis = q.magnitude < R;
            sbyte want = vis ? (sbyte)1 : (sbyte)0;
            if (_starOn[i] != want) { r.enabled = vis; _starOn[i] = want; }
            if (!vis) continue;
            MbKit.Place(r, V + q);
            float s = size * (1f + 2.2f * blur);
            r.transform.localScale = new Vector3(s, s, 1f);
        }
        bool on = _stage == 1 && Off.magnitude < InRing;
        var cc = Done ? new Color(0.45f, 1f, 0.55f, 0.9f) : on ? new Color(0.5f, 1f, 0.6f, 0.8f) : new Color(1f, 0.45f, 0.4f, 0.65f);
        _hx.startColor = _hx.endColor = _hy.startColor = _hy.endColor = _ring.startColor = _ring.endColor = cc;
        int lit = Mathf.FloorToInt(_hold / HoldNeed * 12f + 0.001f);
        for (int i = 0; i < _ticks.Count; i++) _ticks[i].color = i < lit ? new Color(0.5f, 1f, 0.6f, 0.95f) : new Color(1f, 1f, 1f, 0.2f);
        if (_sleighT >= 0f)
        {
            var sp = new Vector2(-R - 0.6f + _sleighT * 1.5f, 0.95f + Mathf.Sin(_sleighT * 2.2f) * 0.12f);
            _sleigh.Shown = sp.x < R + 0.6f;
            _sleigh.Pos = V + sp;
        }
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_stage == 0)
        {
            _script ??= new InputScript().Wait(K, 0.3f).Arc(K, 0.55f, 90f, _focus * 360f, 1.0f).Wait(K + new Vector2(0f, 0.55f), 0.6f);
            _script.Next(dt, out mouse, out down);
            _simMouse = V;
            return;
        }
        // nachfuehren wie eine ruhige Hand: zur Mitte ziehen, was vom Fadenkreuz weg ist
        if (!_simDown) { _simDown = true; mouse = V; down = false; return; }
        _simMouse += -Off * Mathf.Min(1f, dt * 5f);
        mouse = _simMouse;
        down = true;
    }

    public void Dispose() { }
}
