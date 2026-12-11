// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "measure" (10.12.): drei Pflanzen genau nach Mass giessen. Zuerst die Kanne am Hahn fuellen (Hahn gedrueckt
// halten), dann die Kanne greifen und ueber einen Topf halten: solange die Taste unten ist, giesst sie, die Erde wird von
// unten nach oben dunkel. Jeder Topf traegt eine Strichmarke (wenig, mittel, viel); an der Marke loslassen. Zu viel laeuft
// ueber (Fehler) und der Topf muss neu angegossen werden. Ist die Kanne leer, wieder an den Hahn.
// Bilder (ueber TaskArt): task_measure_tap.png (Wasserhahn an der Wand, Griff oben), task_measure_can.png (Giesskanne,
// Tuelle rechts), task_measure_pot.png (leerer Topf mit heller Erde, vorn glatt), task_measure_plant0..2.png (die drei
// Pflanzen ohne Topf). Feinschliff 11.12.: task_measure_scene.png (Gewaechshausbank), task_measure_window.png (Sichtfenster mit
// Rahmen und trockener Erde, gleiche Leinwand wie der Topf), task_measure_wet.png (nasse Erde in derselben Innenform; sie wird von
// oben her gezeigt, das Wasser sickert ein). Marken (Linie mit zwei Pfeilen), Wasserstand der Kanne und Strahlen sind im Code
// gezeichnete Formen; der Giessstrahl setzt an der Tuelle an und faellt als Bogen in den Topf.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmMeasureMechanic : IAtlasMechanic
{
    public string Name => "measure";
    const float PourRate = 0.42f, TapRate = 0.7f, Tol = 0.07f, CanUse = 0.6f;
    static readonly Vector2 Tap = new(-2.55f, 1.15f), CanHome = new(-2.45f, -0.75f);
    static readonly float[] PotX = { -0.75f, 0.85f, 2.45f };
    const float PotY = -1.35f;                                      // Topfmitte
    const float SoilBottom = -1.71f, SoilH = 0.52f, SoilW = 0.6f;  // Erdfenster vorn am Topf (Bildzeilen 14..66 von unten)
    const int WinLo = 14, WinHi = 66;
    static readonly Vector2 SpoutLocal = new(0.5f, 0.27f);              // Tuelle im Kannenbild (Mitte = 0)
    static readonly Color Dry = new(0.62f, 0.47f, 0.32f), Wet = new(0.25f, 0.16f, 0.1f), Water = new(0.45f, 0.72f, 1f, 0.9f);

    private readonly WmcPic[] _plant = new WmcPic[3], _pot = new WmcPic[3];
    private readonly WmcFill[] _soil = new WmcFill[3];
    private readonly WmcPill[] _mark = new WmcPill[3];
    private readonly SpriteRenderer[] _arrowL = new SpriteRenderer[3], _arrowR = new SpriteRenderer[3];
    private readonly float[] _need = new float[3], _wet = new float[3];
    private readonly bool[] _ok = new bool[3];
    private readonly float[] _bounce = new float[3], _shake = new float[3];
    private WmcPic _can, _tapHandle;
    private WmcPill _canFill;
    private WmcStream _tapStream, _pourStream;
    private WmcPuffs _spill, _drops;
    private TextMeshPro _msg;
    private float _water, _t, _hint, _red, _overT;
    private bool _drag;
    private int _over = -1, _okCount, _errors;
    private Vector2 _canPos = CanHome, _grabOff;
    public int Errors => _errors;
    public float Progress => Done ? 1f : Mathf.Clamp01((_okCount + PartSum()) / 3f);
    public bool Done { get; private set; }

    private float PartSum()
    {
        float s = 0f;
        for (int i = 0; i < 3; i++) if (!_ok[i] && _need[i] > 0f) s += Mathf.Clamp01(_wet[i] / _need[i]) * 0.9f;
        return s;
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_measure_scene.png");
        bool soilArt = WmcKit.Find("task_measure_wet.png") != null;
        // Mengen je Runde gemischt: eine wenig, eine mittel, eine viel
        var o = WmcKit.Shuffled(3);
        float[] amounts = { 0.32f, 0.58f, 0.84f };
        for (int i = 0; i < 3; i++)
        {
            _need[i] = amounts[o[i]];
            var pc = new Vector2(PotX[i], PotY);
            _plant[i] = WmcKit.Img(root, $"task_measure_plant{i}.png", pc + new Vector2(0f, 0.45f), 2, new Vector2(0.9f, 1.3f),
                new Color(0.3f, 0.6f, 0.3f), new Vector2(0.5f, 0.05f));
            WmcScene.Shadow(root, pc + new Vector2(0.04f, -0.5f), 1.1f, 0.2f, 2);
            _pot[i] = WmcKit.Img(root, "task_measure_pot.png", pc, 4, new Vector2(1.2f, 1.0f), new Color(0.75f, 0.38f, 0.25f));
            if (WmcKit.Find("task_measure_window.png") != null)
                WmcKit.Img(_pot[i].T, "task_measure_window.png", Vector2.zero, 5, new Vector2(1.2f, 1.0f), Color.white);
            // nasse Erde: von oben her (Range 1 - nass .. 1), Unterkante = Unterkante des Topfbilds
            _soil[i] = WmcFill.Make(_pot[i].T, "task_measure_wet.png", new Vector2(0f, -0.5f), 6, WinLo, WinHi, SoilW, soilArt ? Color.white : Wet);
            // Marke: feine Linie quer ueber das Fenster, links und rechts ein Pfeil, der auf die Linie zeigt
            float my = MarkY(i);
            float hw = Mathf.Lerp(0.24f, 0.31f, (my - SoilBottom) / SoilH) + 0.17f;
            var ink = new Color(1f, 0.97f, 0.88f);
            _mark[i] = WmcShapes.Pill(root, new Vector2(PotX[i], my), new Vector2(hw * 2f - 0.1f, 0.06f), ink, 7, 0.03f);
            _arrowL[i] = WmcShapes.Icon(root, new Vector2(PotX[i] - hw, my), 1, 0.26f, ink, 7);
            _arrowR[i] = WmcShapes.Icon(root, new Vector2(PotX[i] + hw, my), 1, 0.26f, ink, 7);
            _arrowR[i].transform.localEulerAngles = new Vector3(0f, 0f, 180f);
        }
        _tapHandle = WmcKit.Img(root, "task_measure_tap.png", Tap, 3, new Vector2(0.9f, 0.7f), new Color(0.7f, 0.72f, 0.76f));
        _tapStream = new WmcStream(root, Water, 0.1f, 2, 4);
        _tapStream.On = false;
        _can = WmcKit.Img(root, "task_measure_can.png", CanHome, 9, new Vector2(1.2f, 0.85f), new Color(0.3f, 0.55f, 0.4f));
        // Wasserstand der Kanne: kleines Schauglas auf dem Kannenbauch (dreht mit der Kanne)
        WmcShapes.Pill(_can.T, new Vector2(-0.16f, -0.18f), new Vector2(0.6f, 0.17f), new Color(0.16f, 0.2f, 0.26f), 10, 0.085f);
        _canFill = WmcShapes.Pill(_can.T, new Vector2(-0.43f, -0.18f), new Vector2(0.54f, 0.09f), Water, 11, 0.045f, new Vector2(0f, 0.5f), true);
        _pourStream = new WmcStream(root, Water, 0.09f, 3, 10);
        _pourStream.On = false;
        _spill = new WmcPuffs(root, 10, Water, 8) { Spread = 0.45f, Rise = -0.3f, Size = 0.14f, Rate = 0f };
        _drops = new WmcPuffs(root, 8, new Color(0.75f, 0.88f, 1f, 0.9f), 8) { Spread = 0.1f, Rise = 0.12f, Size = 0.07f, Rate = 0f };
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "FILL THE CAN AT THE TAP", 2.3f, Color.white, 30);
    }

    private float MarkY(int i) => SoilBottom + SoilH - _need[i] * SoilH;     // Marke von oben gemessen (Wasser sickert ein)

    /// <summary>Tuelle der Kanne in Tafelkoordinaten (dreht mit der Kanne).</summary>
    private Vector2 SpoutNow()
    {
        float a = _can.T.localEulerAngles.z * Mathf.Deg2Rad;
        return _canPos + new Vector2(SpoutLocal.x * Mathf.Cos(a) - SpoutLocal.y * Mathf.Sin(a), SpoutLocal.x * Mathf.Sin(a) + SpoutLocal.y * Mathf.Cos(a));
    }

    /// <summary>Ueber welchem Topf haengt die Tuelle? -1 = keinem.</summary>
    private int PotUnder(Vector2 canPos)
    {
        var spout = canPos + new Vector2(0.62f, 0.12f);
        for (int i = 0; i < 3; i++) if (Mathf.Abs(spout.x - PotX[i]) < 0.55f && spout.y > PotY + 0.2f && spout.y < PotY + 2.6f) return i;
        return -1;
    }

    private bool UnderTap(Vector2 canPos) => Mathf.Abs(canPos.x - (Tap.x + 0.1f)) < 0.6f && canPos.y < Tap.y - 0.4f;

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _red = WmcKit.Decay(_red, dt, 2.5f);
        _spill.Tick(dt);
        _drops.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) _msg.text = AtlasTaskKit.T(_water < 0.05f ? "FILL THE CAN AT THE TAP" : "WATER TO THE LINE"); }
        for (int i = 0; i < 3; i++)
        {
            _bounce[i] = WmcKit.Decay(_bounce[i], dt, 2f);
            _shake[i] = WmcKit.Decay(_shake[i], dt, 2.5f);
            float s = 1f + 0.12f * Mathf.Sin(_bounce[i] * Mathf.PI * 2f) * _bounce[i];
            _plant[i].T.localScale = new Vector3(s, 1f + (s - 1f) * 1.5f, 1f);
            _pot[i].Pos = new Vector2(PotX[i], PotY) + WmcKit.Shake(_shake[i], _t, 0.06f);
            _soil[i].Range(1f - Mathf.Min(_wet[i], 1f), 1f);
            _soil[i].Tint(_ok[i] ? Color.white : Color.Lerp(Color.white, new Color(0.55f, 0.65f, 1f), _shake[i]));
        }
        _canFill.SetSize(new Vector2(Mathf.Max(0.002f, _water * 0.54f), 0.09f));
        _canFill.On = _water > 0.01f;
        if (Done) { _tapStream.On = false; _pourStream.On = false; _drops.Rate = 0f; return; }

        // Hahn: halten, solange die Kanne darunter steht
        bool tapHeld = !_drag && down && Vector2.Distance(mouse, Tap) < 0.55f;
        bool filling = tapHeld && UnderTap(_canPos) && _water < 1f;
        _tapStream.On = tapHeld;
        if (tapHeld)
        {
            var from = Tap + new Vector2(0.1f, -0.3f);
            _tapStream.Arc(from, new Vector2(from.x, Mathf.Min(from.y - 0.1f, _canPos.y + 0.35f)), 0f, 0.012f, _t);
        }
        if (filling) { _water = Mathf.Min(1f, _water + TapRate * dt); if (_water >= 1f) { _msg.text = AtlasTaskKit.T("WATER TO THE LINE"); } }

        // Kanne greifen und tragen
        if (pressed && !tapHeld && Vector2.Distance(mouse, _canPos) < 0.6f) { _drag = true; _grabOff = _canPos - mouse; }
        if (!down)
        {
            if (_drag && _over >= 0) Release(_over);
            _drag = false;
            _over = -1;
        }
        if (_drag)
        {
            var p = mouse + _grabOff;
            _canPos = new Vector2(Mathf.Clamp(p.x, -2.9f, 2.6f), Mathf.Clamp(p.y, -1.3f, 1.6f));
        }
        else if (!UnderTap(_canPos) && PotUnder(_canPos) < 0) _canPos = Vector2.MoveTowards(_canPos, CanHome, dt * 6f);

        int pot = _drag ? PotUnder(_canPos) : -1;
        if (pot >= 0 && _ok[pot]) pot = -1;
        if (pot != _over)
        {
            if (_over >= 0 && _drag) Release(_over);                    // weitergezogen: wie loslassen
            _overT = 0f;
        }
        else _overT += dt;
        _over = pot;
        // erst nach kurzem Verweilen kippen: wer nur darueber hinwegzieht, giesst nicht
        bool pouring = pot >= 0 && _water > 0f && _overT > 0.15f;
        float tilt = pouring ? -38f : 0f;
        _can.Pos = _canPos;
        _can.Angle = Mathf.MoveTowardsAngle(_can.T.localEulerAngles.z, tilt, dt * 260f);
        _pourStream.On = pouring;
        _drops.Rate = 0f;
        if (pouring)
        {
            // Bogen von der Tuelle in den Topf (Erde oben im Topf, hinter dem vorderen Rand)
            var sp = SpoutNow();
            var land = new Vector2(Mathf.Clamp(sp.x + 0.2f, PotX[pot] - 0.28f, PotX[pot] + 0.28f), PotY + 0.4f);
            _pourStream.Arc(sp, land, 0.22f, 0.012f, _t);
            _drops.From = land; _drops.Rate = 9f;
            _water = Mathf.Max(0f, _water - dt * PourRate * CanUse);
            _wet[pot] += PourRate * dt;
            if (_wet[pot] > _need[pot] + Tol)
            {
                // ueber die Marke: laeuft ueber, Topf trocknet nicht, sondern wird neu angegossen
                _errors++; _red = 1f; _shake[pot] = 1f;
                _wet[pot] = 0f;
                _spill.From = new Vector2(PotX[pot], PotY + 0.4f);
                _spill.Rate = 60f; _spill.Tick(0.15f); _spill.Rate = 0f;
                _msg.text = AtlasTaskKit.T("OVERFLOW! START AGAIN");
                _hint = 1.3f;
                _drag = false; _over = -1;
            }
            if (_water <= 0f) { _msg.text = AtlasTaskKit.T("CAN IS EMPTY"); _hint = 1.4f; }
        }
    }

    private void Release(int pot)
    {
        if (pot < 0 || _ok[pot]) return;
        if (Mathf.Abs(_wet[pot] - _need[pot]) <= Tol)
        {
            _ok[pot] = true; _okCount++;
            _wet[pot] = _need[pot];
            _bounce[pot] = 1f;
            var green = new Color(0.45f, 0.95f, 0.5f);
            _mark[pot].Tint(green); _arrowL[pot].color = green; _arrowR[pot].color = green;
            if (_okCount >= 3) { Done = true; _msg.text = AtlasTaskKit.T("ALL WATERED"); _canPos = CanHome; }
        }
    }

    // ---- Selbstlauf: Hahn halten bis voll, dann je Topf: Kanne greifen, hinueber, halten bis zur Marke, loslassen
    private int _simPhase, _simPot;
    private float _simWait = 0.4f;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = _canPos; down = false;
        if (_simWait > 0f) { _simWait -= dt; return; }
        switch (_simPhase)
        {
            case 0:                                                     // fuellen
                mouse = Tap; down = true;
                if (_water >= 1f) { _simPhase = 1; _simWait = 0.2f; }
                return;
            case 1:                                                     // naechster offener Topf, Kanne greifen
                _simPot = -1;
                for (int i = 0; i < 3; i++) if (!_ok[i]) { _simPot = i; break; }
                if (_simPot < 0) return;
                if (_water < (_need[_simPot] - _wet[_simPot]) * CanUse + 0.05f) { _simPhase = 4; return; }
                mouse = _canPos; down = false;
                _simPhase = 2; _simWait = 0.08f;
                return;
            case 2:                                                     // hinueber tragen (Taste unten)
            {
                var target = new Vector2(PotX[_simPot] - 0.62f, PotY + 1.4f);
                var cur = _canPos - _grabOffSafe();
                mouse = Vector2.MoveTowards(_drag ? cur : _canPos, target, dt * 7f);
                down = true;
                if (_drag && PotUnder(_canPos) == _simPot) _simPhase = 3;
                return;
            }
            case 3:                                                     // giessen bis zur Marke
                mouse = _canPos - _grabOffSafe(); down = true;
                if (_wet[_simPot] >= _need[_simPot] - 0.02f || !_drag) { down = false; _simPhase = 1; _simWait = 0.25f; }
                return;
            case 4:                                                     // zurueck zum Hahn tragen
            {
                var target = new Vector2(Tap.x + 0.1f, Tap.y - 1.3f);
                mouse = Vector2.MoveTowards(_drag ? _canPos - _grabOffSafe() : _canPos, target - _grabOffSafe(), dt * 7f);
                down = true;
                if (_drag && UnderTap(_canPos)) { down = false; _simPhase = 0; _simWait = 0.2f; }
                return;
            }
        }
    }

    private Vector2 _grabOffSafe() => _drag ? _grabOff : Vector2.zero;

    public void Dispose() { }
}
