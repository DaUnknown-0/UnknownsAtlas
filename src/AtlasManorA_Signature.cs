// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "signature" (Swipe Card, Gruppe A 10.12.). Die Feder erst ins Tintenfass tippen, dann mit gedrueckter Maus einen
// Schriftzug auf die Linie ziehen (die Form ist frei; es zaehlen die Laenge und dass man in der Zeile bleibt, die Tinte
// erscheint unter der Maus), zum Schluss die Loeschwiege ueber die Unterschrift rollen. Verlaesst ein Strich die Zeile, gibt
// es einen Fehler und der Strich ausserhalb zaehlt nicht; geht die Tinte aus, wieder eintauchen.
// Bilder (TaskArt der Karte): task_signature_book.png (aufgeschlagenes Buch, 640x380), task_signature_ink.png (Tintenfass,
// 80x80), task_signature_quill.png (Feder, 110x110, Spitze unten links), task_signature_blotter.png (Loeschwiege, 130x70).

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class SignatureMechanic : IAtlasMechanic
{
    public string Name => "signature";
    const float LineY = -0.55f, LineX0 = 0.45f, LineX1 = 2.75f, Band = 0.4f;
    const float InkMax = 7f, NeedLen = 2.6f, NeedSpan = 1.5f, Step = 0.03f;
    const int Buckets = 10;
    static readonly Vector2 BookAt = new(0f, -0.15f), InkAt = new(-2.35f, -1.35f), BlotHome = new(-1.05f, 0.95f);
    static readonly Vector2 QuillSize = new(1.1f, 1.1f);
    static readonly Color Wet = new(0.08f, 0.1f, 0.3f), Dry = new(0.2f, 0.22f, 0.3f);

    private int _phase;                         // 0 eintauchen, 1 schreiben, 2 abloeschen
    private float _ink, _good, _minX = 99f, _maxX = -99f, _red, _t, _hint, _dryT = -1f;
    private readonly List<LineRenderer> _strokes = new();
    private LineRenderer _cur;
    private Vector2 _last;
    private bool _curOut, _blotGrab;
    private readonly bool[] _blotted = new bool[Buckets];
    private Transform _root, _quill, _blot;
    private SpriteRenderer _line, _nib, _inkwell;
    private TextMeshPro _msg;
    private InputScript _script;
    private Vector2 _blotPrev;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            if (_phase < 2) return _phase == 0 ? 0f : 0.1f + 0.5f * Mathf.Clamp01(_good / NeedLen);
            int n = 0;
            foreach (bool b in _blotted) if (b) n++;
            return 0.6f + 0.4f * n / Buckets;
        }
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        ManorKitA.Pic(root, "task_signature_book.png", BookAt, 1, new Vector2(6.3f, 3.7f), new Color(0.95f, 0.9f, 0.78f));

        // fruehere Gaeste auf der linken Seite: blasse Schnoerkel auf Linien
        for (int r = 0; r < 3; r++)
        {
            float y = 0.55f - r * 0.55f - 0.25f;
            MatchKit.Box(root, new Vector2(-1.35f, y - 0.12f), new Vector2(1.9f, 0.025f), new Color(0.45f, 0.38f, 0.3f, 0.5f), 2);
            var old = MatchKit.Line(root, new Color(0.25f, 0.25f, 0.4f, 0.55f), 0.035f, 3, 24);
            float x0 = -2.2f + Random.Range(0f, 0.3f), f = Random.Range(8f, 13f), a = Random.Range(0.06f, 0.12f), len = Random.Range(1.1f, 1.6f);
            for (int i = 0; i < 24; i++) { float x = x0 + len * i / 23f; MatchKit.Set(old, i, new Vector2(x, y + Mathf.Sin(x * f + r) * a), 3); }
        }

        // Zeile der Unterschrift
        _line = MatchKit.Box(root, new Vector2((LineX0 + LineX1) / 2f, LineY - 0.15f), new Vector2(LineX1 - LineX0, 0.035f), new Color(0.35f, 0.28f, 0.2f), 2);
        MatchKit.Box(root, new Vector2(LineX0 - 0.2f, LineY - 0.05f), new Vector2(0.18f, 0.03f), new Color(0.35f, 0.28f, 0.2f), 2).transform.localEulerAngles =
            new Vector3(0f, 0f, 45f);
        MatchKit.Box(root, new Vector2(LineX0 - 0.2f, LineY - 0.05f), new Vector2(0.18f, 0.03f), new Color(0.35f, 0.28f, 0.2f), 2).transform.localEulerAngles =
            new Vector3(0f, 0f, -45f);

        _inkwell = ManorKitA.Pic(root, "task_signature_ink.png", InkAt, 4, new Vector2(0.8f, 0.8f), new Color(0.15f, 0.15f, 0.25f));
        _blot = ManorKitA.Pic(root, "task_signature_blotter.png", BlotHome, 5, new Vector2(1.3f, 0.7f), new Color(0.55f, 0.35f, 0.2f)).transform;

        // Feder: Gruppe mit der Spitze im Ursprung, Bild nach rechts oben versetzt
        _quill = ManorKitA.Group(root, "quill", InkAt + new Vector2(0.05f, 0.1f));
        MatchKit.SetZ(_quill, 12);
        ManorKitA.Pic(_quill, "task_signature_quill.png", new Vector2(QuillSize.x / 2f - 0.04f, QuillSize.y / 2f - 0.04f), 12, QuillSize,
            new Color(0.95f, 0.93f, 0.88f));
        _nib = ManorKitA.Glow(_quill, Vector2.zero, 0.1f, new Color(0.6f, 0.55f, 0.45f), 13);
        _msg = ManorKitA.Head(root, "DIP THE QUILL IN THE INK");
    }

    private bool InBand(Vector2 p) => Mathf.Abs(p.y - LineY) <= Band && p.x >= LineX0 - 0.15f && p.x <= LineX1 + 0.15f;

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _red = Mathf.Max(0f, _red - dt * 2.5f);
        _line.color = Color.Lerp(new Color(0.35f, 0.28f, 0.2f), new Color(0.9f, 0.2f, 0.15f), _red);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f) Hint(); }
        if (_dryT >= 0f)
        {
            // Tinte trocknet: glaenzend dunkelblau -> matt
            _dryT += dt;
            var c = Color.Lerp(Wet, Dry, Mathf.Clamp01(_dryT / 0.4f));
            foreach (var s in _strokes) s.startColor = s.endColor = c;
            ManorKitA.Move(_blot, Vector2.Lerp(_blot.localPosition, BlotHome, Mathf.Clamp01(dt * 6f)));
            _blot.localEulerAngles = Vector3.zero;
        }
        if (Done) return;

        if (_phase < 2)
        {
            ManorKitA.Move(_quill, mouse);
            if (pressed && Vector2.Distance(mouse, InkAt) < 0.5f)
            {
                _ink = InkMax;
                _phase = 1;
                _inkwell.transform.localScale = new Vector3(1.06f, 0.94f, 1f);
                ManorKitA.Sfx("pop", 0.35f);
                Hint();
                return;
            }
            _inkwell.transform.localScale = Vector3.MoveTowards(_inkwell.transform.localScale, Vector3.one, dt * 0.6f);
            _nib.color = _ink > 0f ? Wet : new Color(0.6f, 0.55f, 0.45f);
            if (_phase == 1) Write(mouse, down, pressed);
            else if (pressed && InBand(mouse)) { ManorKitA.Say(_msg, "DIP THE QUILL FIRST"); _hint = 1.2f; }
            return;
        }

        // ---- Loeschwiege rollen
        if (pressed && ManorKitA.Dist(mouse, _blot) < 0.7f) { _blotGrab = true; _blotPrev = mouse; }
        if (!down) _blotGrab = false;
        if (!_blotGrab) return;
        ManorKitA.Move(_blot, mouse);
        _blot.localEulerAngles = new Vector3(0f, 0f, Mathf.Clamp((mouse.x - _blotPrev.x) / Mathf.Max(dt, 0.001f) * -2.5f, -14f, 14f));
        _blotPrev = mouse;
        if (Mathf.Abs(mouse.y - LineY) < 0.5f)
        {
            int b = Mathf.FloorToInt((mouse.x - LineX0) / (LineX1 - LineX0) * Buckets);
            // die Wiege ist breiter als ein Fach: sie deckt auch die Nachbarn
            for (int k = b - 1; k <= b + 1; k++) if (k >= 0 && k < Buckets) _blotted[k] = true;
        }
        bool all = true;
        foreach (bool x in _blotted) if (!x) all = false;
        if (all)
        {
            Done = true;
            _dryT = 0f;
            ManorKitA.Say(_msg, "WELCOME, GUEST!");
        }
    }

    private void Write(Vector2 mouse, bool down, bool pressed)
    {
        if (!down) { _cur = null; return; }
        if (_ink <= 0f)
        {
            if (pressed) { ManorKitA.Say(_msg, "OUT OF INK, DIP AGAIN"); _hint = 1.2f; _phase = 0; }
            return;
        }
        if (_cur == null)
        {
            if (!pressed) return;
            _cur = MatchKit.Line(_root, Wet, 0.06f, 8, 1);
            MatchKit.Set(_cur, 0, mouse, 8);
            _strokes.Add(_cur);
            _last = mouse;
            _curOut = !InBand(mouse);
            if (_curOut) Slip();
            return;
        }
        float ds = Vector2.Distance(mouse, _last);
        if (ds < Step) return;
        int n = _cur.positionCount + 1;
        _cur.positionCount = n;
        MatchKit.Set(_cur, n - 1, mouse, 8);
        _ink -= ds;
        bool inside = InBand(mouse);
        if (inside)
        {
            _good += ds;
            _minX = Mathf.Min(_minX, mouse.x);
            _maxX = Mathf.Max(_maxX, mouse.x);
            _curOut = false;
        }
        else if (!_curOut) { _curOut = true; Slip(); }
        _last = mouse;
        if (_good >= NeedLen && _maxX - _minX >= NeedSpan)
        {
            _phase = 2;
            _cur = null;
            ManorKitA.Move(_quill, InkAt + new Vector2(0.05f, 0.1f));
            ManorKitA.Say(_msg, "BLOT THE INK");
            ManorKitA.Sfx("pop", 0.4f);
            return;
        }
        if (_ink <= 0f) { _phase = 0; ManorKitA.Say(_msg, "OUT OF INK, DIP AGAIN"); _hint = 1.2f; }
    }

    /// <summary>Strich verlaesst die Zeile: die Zeile blinkt rot, ein Fehler.</summary>
    private void Slip()
    {
        _red = 1f;
        Errors++;
        ManorKitA.Say(_msg, "STAY ON THE LINE");
        _hint = 1.2f;
    }

    private void Hint() => ManorKitA.Say(_msg, _phase == 0 ? "DIP THE QUILL IN THE INK" : _phase == 1 ? "SIGN ON THE LINE" : "BLOT THE INK");

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            _script.Tap(InkAt).Wait(new Vector2(LineX0, LineY), 0.2f);
            var pts = new List<Vector2>();
            for (int i = 0; i <= 44; i++)
            {
                float k = i / 44f, x = Mathf.Lerp(LineX0 + 0.1f, LineX1 - 0.25f, k);
                pts.Add(new Vector2(x + Mathf.Cos(k * 40f) * 0.08f, LineY + 0.08f + Mathf.Sin(k * 40f) * 0.17f));
            }
            _script.Path(pts, 0.03f).Wait(BlotHome, 0.2f);
            _script.Path(new List<Vector2> { BlotHome, new(LineX0 - 0.1f, LineY + 0.1f), new(LineX1 + 0.1f, LineY + 0.1f) }, 0.45f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
