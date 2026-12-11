// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "tapedeck" (Upload Data, Gruppe A 10.12.). Schritt 0 an den Abholorten: die Aufnahme laeuft vier Sekunden, das
// Signal schwankt, mit dem Regler haelt man den Zeiger im gruenen Feld; zu leise haelt die Aufnahme an, uebersteuert
// springt sie eine Sekunde zurueck. Schritt 1 an der Abgabe: das Band mit der Maus durch drei Rollen fuehren und den Hebel
// umlegen, das Geraet laeuft an.
// Bilder (ueber TaskArt der Karte): task_tapedeck_mic.png (Aufnahmeplatz, 240x340), task_tapedeck_reel.png (Spule, 120),
// task_tapedeck_knob.png (Reglerkappe, 50x64), task_tapedeck_player.png (Abspielgeraet, 300x340),
// task_tapedeck_roller.png (Rolle, 56), task_tapedeck_lever.png (Hebel, 40x120, Drehpunkt unten), task_tapedeck_note.png
// (aufsteigende Note, 40). Ohne Bilder zeichnet sich alles aus Flaechen.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class TapeDeckMechanic : IAtlasMechanic
{
    public string Name => "tapedeck";

    // ---- Schritt 0: Aufnahme
    const float Need = 4f, GLo = 0.42f, GHi = 0.68f, Red = 0.86f, Cool = 0.8f;
    const float MeterW = 3.4f, FaderX0 = 0.0f, FaderX1 = 2.6f;
    static readonly Vector2 MicAt = new(-1.85f, -0.1f), MeterC = new(1.3f, 1.25f), ReelA = new(0.55f, 0.05f), ReelB = new(2.05f, 0.05f);
    static readonly Vector2 LampAt = new(1.3f, 0.62f);
    // Feinschliff MF: gezeichnetes VU-Meter (task_tapedeck_meter.png, 240x100, Drehpunkt 10 px ueber der Unterkante, Skala
    // als Bogen von 145 Grad (leise) bis 35 Grad (laut); Felder GLo/GHi/Red sind im Bild (make_images_mf2.py) an genau diesen
    // Stellen gezeichnet)
    static readonly Vector2 DialC = new(1.3f, 1.3f), DialPivot = new(1.3f, 0.9f);
    const float DialFrom = 145f, DialSweep = 110f, NeedleLen = 0.62f;
    const float FaderY = -1.45f;

    // ---- Schritt 1: Einfaedeln
    static readonly Vector2 PlayerAt = new(-1.75f, 0.0f), Spool = new(2.55f, 1.15f), LeverPivot = new(2.45f, -1.75f);
    static readonly Vector2[] Rollers = { new(1.55f, -0.35f), new(0.75f, 1.05f), new(0.05f, -0.75f) };
    static readonly Vector2 Inlet = new(-0.85f, 0.25f);
    const float LeverLen = 1.05f, LeverOff = -38f, LeverOn = 40f, Catch = 0.34f;

    private int _mode;
    private TextMeshPro _msg;
    private InputScript _script;
    private float _t;

    // Aufnahme
    private float _rec, _cool, _gain = 0.5f, _phi1, _phi2, _needle, _red;
    private bool _grab;
    private Transform _knob, _needleT, _reelA, _reelB;
    private SpriteRenderer _lamp, _meterBack;
    private bool _dial;

    // Einfaedeln
    private readonly List<Vector2> _path = new();
    private readonly List<SpriteRenderer> _rollers = new();
    private int _attached;                                   // erreichte Punkte nach der Spule (Rollen, dann Einlass)
    private bool _drag, _leverGrab, _on;
    private float _lever = LeverOff, _run;
    private LineRenderer _tape;
    private Transform _leverT, _player, _spool;
    private readonly List<(Transform T, float Age)> _notes = new();
    private Transform _root;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress => _mode == 0 ? Mathf.Clamp01(_rec / Need) : Done ? 1f : _attached / 4f * 0.75f + (_on ? 0.25f : 0f);

    public TapeDeckMechanic(int step) { _mode = step == 0 ? 0 : 1; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        _mode = ctx.Step == 0 ? 0 : 1;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        if (_mode == 0) BuildRecord(root); else BuildThread(root);
    }

    // ================================================================ Schritt 0

    private void BuildRecord(Transform root)
    {
        _phi1 = Random.Range(0f, 6.28f);
        _phi2 = Random.Range(0f, 6.28f);
        ManorKitA.Pic(root, "task_tapedeck_mic.png", MicAt, 2, new Vector2(2.2f, 3.2f), new Color(0.55f, 0.5f, 0.45f));

        _dial = ManorKitA.Has("task_tapedeck_meter.png");
        if (_dial)
        {
            // VU-Meter: Bild mit Skala, Zeiger als schmale Form um den Drehpunkt, Nabe darueber
            _meterBack = ManorKitA.Pic(root, "task_tapedeck_meter.png", DialC, 3, new Vector2(2.4f, 1.0f), new Color(0.93f, 0.88f, 0.74f));
            _needleT = WmcShapes.Pill(root, DialPivot, new Vector2(0.05f, NeedleLen), new Color(0.72f, 0.12f, 0.1f), 6, 0.025f, new Vector2(0.5f, 0f)).P.T;
            WmcShapes.Icon(root, DialPivot, 2, 0.16f, new Color(0.2f, 0.18f, 0.17f), 7);
        }
        else BuildBar(root);

        // Spulen und Band dazwischen, rote Aufnahmelampe
        var band = MatchKit.Line(root, new Color(0.25f, 0.17f, 0.12f), 0.05f, 3);
        MatchKit.Set(band, 0, ReelA + new Vector2(0f, -0.5f), 3);
        MatchKit.Set(band, 1, ReelB + new Vector2(0f, -0.5f), 3);
        _reelA = ManorKitA.Pic(root, "task_tapedeck_reel.png", ReelA, 4, new Vector2(1.1f, 1.1f), new Color(0.45f, 0.4f, 0.36f)).transform;
        _reelB = ManorKitA.Pic(root, "task_tapedeck_reel.png", ReelB, 4, new Vector2(1.1f, 1.1f), new Color(0.45f, 0.4f, 0.36f)).transform;
        _lamp = ManorKitA.Glow(root, LampAt, 0.3f, new Color(0.4f, 0.1f, 0.1f), 6);

        // Regler: Kulisse mit Schlitz und Kappe, Ende links leise, rechts laut
        WmfKit.Slot(root, new Vector2((FaderX0 + FaderX1) / 2f, FaderY), new Vector2(FaderX1 - FaderX0 + 0.55f, 0.36f), false, 3);
        for (int i = 0; i <= 6; i++)
            MatchKit.Box(root, new Vector2(Mathf.Lerp(FaderX0, FaderX1, i / 6f), FaderY - 0.32f), new Vector2(0.04f, 0.14f + (i % 3 == 0 ? 0.08f : 0f)),
                new Color(0.85f, 0.8f, 0.7f, 0.8f), 3);
        _knob = ManorKitA.Pic(root, "task_tapedeck_knob.png", new Vector2(FaderX(_gain), FaderY), 8, new Vector2(0.42f, 0.58f), new Color(0.85f, 0.82f, 0.75f)).transform;
        // Start nie so hoch, dass die Nadel ohne Zutun ins Rot geht (Signal hoechstens 1,55: ab Regler 0,66 moeglich; RV2)
        _gain = Random.Range(0.15f, 0.6f);
        ManorKitA.Move(_knob, new Vector2(FaderX(_gain), FaderY));
        _msg = ManorKitA.Head(root, "KEEP THE NEEDLE IN THE GREEN");
    }

    /// <summary>Ersatz ohne Meter-Bild: waagerechte Bahn mit Feldern und Zeiger.</summary>
    private void BuildBar(Transform root)
    {
        _meterBack = MatchKit.Box(root, MeterC, new Vector2(MeterW + 0.2f, 0.62f), new Color(0.1f, 0.08f, 0.07f, 0.95f), 3);
        MatchKit.Box(root, MeterC, new Vector2(MeterW, 0.42f), new Color(0.93f, 0.88f, 0.74f), 4);
        MatchKit.Box(root, MeterPos(GLo * 0.5f), new Vector2(MeterW * GLo, 0.12f), new Color(0.55f, 0.55f, 0.6f), 5);
        MatchKit.Box(root, MeterPos((GLo + GHi) / 2f), new Vector2(MeterW * (GHi - GLo), 0.42f), new Color(0.35f, 0.78f, 0.38f), 5);
        MatchKit.Box(root, MeterPos((Red + 1f) / 2f), new Vector2(MeterW * (1f - Red), 0.42f), new Color(0.86f, 0.25f, 0.2f), 5);
        _needleT = MatchKit.Box(root, MeterPos(0f), new Vector2(0.07f, 0.58f), new Color(0.12f, 0.1f, 0.1f), 7).transform;
    }

    private void ShowNeedle()
    {
        if (_dial) _needleT.localEulerAngles = new Vector3(0f, 0f, DialFrom - DialSweep * Mathf.Clamp01(_needle) - 90f);
        else ManorKitA.Move(_needleT, MeterPos(_needle));
    }

    private static Vector2 MeterPos(float v) => MeterC + new Vector2(-MeterW / 2f + MeterW * Mathf.Clamp01(v), 0f);
    private static float FaderX(float g) => Mathf.Lerp(FaderX0, FaderX1, g);

    /// <summary>Lautstaerke der Saenger (schwankt langsam, je Runde andere Phase), 0,45 bis 1,55.</summary>
    private float Signal(float t) => 1f + 0.4f * Mathf.Sin(0.6f * t + _phi1) + 0.15f * Mathf.Sin(1.5f * t + _phi2);
    private static float Level(float signal, float gain) => signal * (0.25f + 1.15f * gain) * 0.55f;

    private void TickRecord(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _red = Mathf.Max(0f, _red - dt * 2.5f);
        if (Done)
        {
            _lamp.color = new Color(0.35f, 0.9f, 0.4f);
            return;
        }
        if (pressed && (ManorKitA.Dist(mouse, _knob) < 0.5f || MatchKit.In(mouse, new Vector2((FaderX0 + FaderX1) / 2f, FaderY), new Vector2(1.5f, 0.3f))))
            _grab = true;
        if (!down) _grab = false;
        if (_grab) _gain = Mathf.Clamp01(Mathf.InverseLerp(FaderX0, FaderX1, mouse.x));
        ManorKitA.Move(_knob, new Vector2(FaderX(_gain), FaderY));
        _knob.localScale = Vector3.one * (_grab ? 1.08f : 1f);

        float level = Level(Signal(_t), _gain);
        _needle = Mathf.MoveTowards(_needle, level + Mathf.Sin(_t * 23f) * 0.012f, dt * 2.2f);
        ShowNeedle();

        float spin = 0f;
        if (_cool > 0f) { _cool -= dt; ManorKitA.Say(_msg, "TOO LOUD! TAPE WOUND BACK"); spin = 260f; }
        else if (_needle > Red)
        {
            _rec = Mathf.Max(0f, _rec - 1f);
            _cool = Cool;
            _red = 1f;
            Errors++;
            ManorKitA.Sfx("spark", 0.45f);
        }
        else if (_needle >= GLo && _needle <= GHi)
        {
            _rec += dt;
            spin = -160f;
            ManorKitA.Say(_msg, "RECORDING");
        }
        else ManorKitA.Say(_msg, _needle < GLo ? "TOO QUIET, TURN IT UP" : "A BIT LOUD, TURN IT DOWN");

        _reelA.localEulerAngles += new Vector3(0f, 0f, spin * dt);
        _reelB.localEulerAngles += new Vector3(0f, 0f, spin * dt * 0.8f);
        bool blink = spin < 0f && Mathf.Repeat(_t, 0.8f) < 0.5f;
        _lamp.color = blink ? new Color(1f, 0.22f, 0.18f) : new Color(0.4f, 0.1f, 0.1f);
        _meterBack.color = _dial ? Color.Lerp(Color.white, new Color(1f, 0.45f, 0.4f), _red)
                                 : Color.Lerp(new Color(0.1f, 0.08f, 0.07f, 0.95f), new Color(0.85f, 0.15f, 0.1f, 1f), _red);
        if (_rec >= Need)
        {
            Done = true;
            ManorKitA.Say(_msg, "CAROLS RECORDED");
        }
    }

    // ================================================================ Schritt 1

    private void BuildThread(Transform root)
    {
        _player = ManorKitA.Pic(root, "task_tapedeck_player.png", PlayerAt, 2, new Vector2(2.9f, 3.3f), new Color(0.5f, 0.35f, 0.22f)).transform;
        _spool = ManorKitA.Pic(root, "task_tapedeck_reel.png", Spool, 4, new Vector2(1.0f, 1.0f), new Color(0.45f, 0.4f, 0.36f)).transform;
        _path.Add(Spool);
        _path.AddRange(Rollers);
        _path.Add(Inlet);

        // Fuehrungslinie aus Punkten: dort laeuft das Band
        for (int i = 0; i + 1 < _path.Count; i++)
        {
            float len = Vector2.Distance(_path[i], _path[i + 1]);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.22f));
            for (int k = 1; k < n; k++)
                ManorKitA.Glow(root, Vector2.Lerp(_path[i], _path[i + 1], k / (float)n), 0.09f, new Color(1f, 0.95f, 0.8f, 0.45f), 3);
        }
        foreach (var r in Rollers)
            _rollers.Add(ManorKitA.Pic(root, "task_tapedeck_roller.png", r, 5, new Vector2(0.5f, 0.5f), new Color(0.78f, 0.65f, 0.35f)));
        ManorKitA.Glow(root, Inlet, 0.36f, new Color(0.15f, 0.1f, 0.08f, 0.9f), 4);

        _tape = MatchKit.Line(root, new Color(0.3f, 0.2f, 0.13f), 0.08f, 6, 2);

        // Hebel: Platte, Arm um den Drehpunkt unten
        WmcShapes.Pill(root, LeverPivot + new Vector2(0f, -0.05f), new Vector2(1.2f, 0.32f), new Color(0.42f, 0.29f, 0.18f), 4, 0.14f);
        _leverT = ManorKitA.Pivot(root, "task_tapedeck_lever.png", LeverPivot, new Vector2(0f, LeverLen / 2f), 6,
            new Vector2(0.18f, LeverLen), new Color(0.8f, 0.68f, 0.35f));
        SetLever();
        _msg = ManorKitA.Head(root, "THREAD THE TAPE");
        UpdateTape(Spool, false);
    }

    private Vector2 LeverTip => LeverPivot + (Vector2)(Quaternion.Euler(0f, 0f, -_lever) * new Vector3(0f, LeverLen, 0f));
    private void SetLever() => _leverT.localEulerAngles = new Vector3(0f, 0f, -_lever);
    private Vector2 TapeEnd => _path[_attached];

    private void UpdateTape(Vector2 mouse, bool dragging)
    {
        int n = _attached + 1 + (dragging ? 1 : 0);
        if (_tape.positionCount != n) _tape.positionCount = n;
        for (int i = 0; i <= _attached; i++) MatchKit.Set(_tape, i, _path[i], 6);
        if (dragging) MatchKit.Set(_tape, n - 1, mouse, 6);
    }

    private void TickThread(float dt, Vector2 mouse, bool down, bool pressed)
    {
        for (int i = _notes.Count - 1; i >= 0; i--)
        {
            var (t, age) = _notes[i];
            age += dt;
            _notes[i] = (t, age);
            t.localPosition += new Vector3(Mathf.Sin(age * 5f + i) * 0.4f * dt, 0.9f * dt, 0f);
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr != null) { var c = sr.color; c.a = Mathf.Clamp01(1.4f - age); sr.color = c; }
        }
        if (_on)
        {
            _run += dt;
            _player.localScale = new Vector3(1f + Mathf.Sin(_run * 18f) * 0.012f, 1f + Mathf.Sin(_run * 18f + 1f) * 0.012f, 1f);
            _spool.localEulerAngles += new Vector3(0f, 0f, -220f * dt);
            if (_notes.Count < 6 && _run > _notes.Count * 0.22f)
            {
                var n = ManorKitA.Pic(_root, "task_tapedeck_note.png", PlayerAt + new Vector2(0.5f + Random.Range(-0.3f, 0.3f), 1.2f), 9,
                    new Vector2(0.22f, 0.3f), new Color(1f, 0.92f, 0.6f));
                _notes.Add((n.transform, 0f));
            }
            if (_run >= 0.7f) Done = true;
            return;
        }

        if (_attached < _path.Count - 1)
        {
            // ---- Band fuehren: am Bandende fassen, durch die naechste Rolle ziehen
            if (pressed && Vector2.Distance(mouse, TapeEnd) < 0.5f) _drag = true;
            if (!down) _drag = false;
            if (_drag)
            {
                var next = _path[_attached + 1];
                if (Vector2.Distance(mouse, next) < Catch)
                {
                    _attached++;
                    if (_attached - 1 < _rollers.Count) _rollers[_attached - 1].color = new Color(0.75f, 1f, 0.75f);
                    ManorKitA.Sfx("click", 0.5f);
                }
            }
            foreach (var r in _rollers) r.transform.localEulerAngles += new Vector3(0f, 0f, (_drag ? -200f : 0f) * dt);
            UpdateTape(mouse, _drag && _attached < _path.Count - 1);
            if (_attached == _path.Count - 1) { _drag = false; ManorKitA.Say(_msg, "PULL THE LEVER"); }
            return;
        }

        // ---- Hebel umlegen
        if (pressed && Vector2.Distance(mouse, LeverTip) < 0.5f) _leverGrab = true;
        if (!down) _leverGrab = false;
        if (_leverGrab)
        {
            var d = mouse - LeverPivot;
            _lever = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(0.05f, d.y)) * Mathf.Rad2Deg, LeverOff, LeverOn);
        }
        else _lever = Mathf.MoveTowards(_lever, LeverOff, 260f * dt);
        if (_lever >= LeverOn - 4f)
        {
            _lever = LeverOn;
            _on = true;
            ManorKitA.Sfx("pop", 0.6f);
            ManorKitA.Say(_msg, "PLAYING");
        }
        SetLever();
    }

    // ================================================================

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        if (_mode == 0) TickRecord(dt, mouse, down, pressed); else TickThread(dt, mouse, down, pressed);
    }

    // Autotest: Schritt 0 fuehrt den Regler nach (Ziel aus dem kommenden Signal), Schritt 1 zieht das Band und den Hebel
    private bool _simGrabbed;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_mode == 0)
        {
            float want = Mathf.Clamp01(((GLo + GHi) / 2f / 0.55f / Signal(_t + 0.15f) - 0.25f) / 1.15f);
            if (!_simGrabbed) { mouse = _knob.localPosition; down = false; _simGrabbed = true; return; }
            mouse = new Vector2(FaderX(want), FaderY);
            down = true;
            return;
        }
        if (_script == null)
        {
            _script = new InputScript().Path(_path, 0.35f);
            var tip0 = LeverPivot + (Vector2)(Quaternion.Euler(0f, 0f, -LeverOff) * new Vector3(0f, LeverLen, 0f));
            var tip1 = LeverPivot + (Vector2)(Quaternion.Euler(0f, 0f, -LeverOn - 6f) * new Vector3(0f, LeverLen, 0f));
            _script.Wait(tip0, 0.2f).Drag(tip0, tip1, 0.4f).Wait(tip1, 1.2f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
