// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "recipe" (10.12.): nach Rezeptkarte mischen, ziehen lassen, Probe vergleichen. Zweiteilig mit Wartezeit wie
// SampleMechanic (Zustand aus NormalPlayerTask.TimerStarted): Teil 1 drei Zutaten in der Reihenfolge der Karte eingiessen
// (Flasche antippen und halten = kippen, an der Linie loslassen; zu viel laeuft ueber, Fehler, die Schicht ist weg), dann im
// Kreis umruehren; dann muss es ziehen (weggehen). Teil 2: die Probe auf dem Loeffel mit der Farbkarte vergleichen, die
// passende von drei Farben antippen.
// Bilder (ueber TaskArt): task_recipe_pot.png (Glaskanne, Innenraum hell), task_recipe_card.png (leere Karte),
// task_recipe_ing0..2.png (die drei Zutaten), task_recipe_ladle.png (Kelle zum Ruehren), task_recipe_spoon.png (Loeffel,
// Laffe links). Feinschliff 11.12.: task_recipe_scene.png (Kuechentisch mit Fliesenwand), task_recipe_trivet.png (Untersetzer),
// task_recipe_fill.png (Innenform der Kanne, weiss; Zeilen FillLo..FillHi von unten = Stand 0..1, die Schichten werden daraus
// ausgeschnitten und folgen so dem Glas), task_recipe_gloss.png (Glanz ueber der Fluessigkeit). Marken, Haken, Pfeil, Mengenbalken
// und Farbmuster-Kaertchen sind im Code gezeichnete Formen (WmcShapes). Fehlt ein Bild, steht eine schlichte Flaeche.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmRecipeMechanic : IAtlasMechanic
{
    public string Name => "recipe";
    const float Wait = 60f;
    const float PourRate = 0.26f, Tol = 0.05f, StirNeed = 720f;
    // Kanne: Innenraum (Fluessigkeit) von LiqBottom aufwaerts, LiqH hoch, LiqW breit
    static readonly Vector2 Pot = new(0.15f, -0.45f);
    const float LiqBottom = -1.42f, LiqH = 1.75f, LiqW = 1.15f;
    const int FillLo = 13, FillHi = 188;                 // Zeilen des Fuellbilds (von unten) fuer Stand 0 und 1
    static readonly Vector2 Card = new(-2.45f, 0.25f), PourAt = new(1.0f, 1.25f);
    const float RowTop = 0.5f, RowStep = 0.72f;          // Zeilen der Rezeptkarte (unter der Klammer)
    static readonly Vector2[] Shelf = { new(1.85f, -0.75f), new(2.5f, -0.75f), new(3.12f, -0.75f) };
    static readonly Color[] IngC = { new(0.52f, 0.06f, 0.12f), new(0.98f, 0.55f, 0.12f), new(0.55f, 0.32f, 0.16f) };
    static readonly Color[] SampleC = { new(0.62f, 0.09f, 0.14f), new(0.78f, 0.3f, 0.1f), new(0.42f, 0.1f, 0.3f) };

    private AtlasTaskCtx _ctx;
    private int _state;                                  // 0 mischen, 1 zieht, 2 vergleichen
    private int _shownSec = -1;                       // zuletzt gezeigte Sekunde der Ziehzeit
    private TextMeshPro _msg;
    private float _t, _red, _hintT;
    private int _errors;
    public int Errors => _errors;
    public bool Done { get; private set; }
    public bool Leave { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            if (_state == 0) return 0.5f * Mathf.Clamp01((_poured + PartPour()) / 3f * 0.75f + Mathf.Min(_stir, StirNeed) / StirNeed * 0.25f);
            return 0.5f;
        }
    }

    // ---- Teil 1
    private readonly int[] _order = new int[3];          // Reihenfolge der Zutaten (Kartenzeilen)
    private readonly float[] _amount = new float[3];     // Anteil je Zeile
    private readonly WmcPic[] _bottle = new WmcPic[3];
    private readonly WmcFill[] _layer = new WmcFill[3];
    private readonly WmcPic[] _tick = new WmcPic[3];
    private WmcPic _pot, _lineIcon, _ladle, _ptr;
    private WmcPill _line, _rowGlow;
    private WmcStream _stream;
    private WmcPuffs _steam;
    private Rotary _rot;
    private int _poured, _active = -1;                    // Zahl fertiger Zeilen, gehaltene Flasche
    private float _level, _start, _tilt, _stir;
    private bool _stirring;

    private float Target => _start + _amount[_poured];
    private float PartPour() => _poured < 3 && _amount[_poured] > 0f ? Mathf.Clamp01((_level - _start) / _amount[_poured]) : 0f;

    // ---- Teil 2
    private readonly WmcPic[] _swatch = new WmcPic[3];
    private readonly bool[] _crossed = new bool[3];
    private int _answer;
    private WmcPic _spoon, _sample;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _ctx = ctx;
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_recipe_scene.png");
        var t = ctx.Task;
        if (AtlasMinigame.DiagStep >= 0) _state = AtlasMinigame.DiagStep == 0 ? 0 : 2;
        else if (t != null) _state = t.TimerStarted == NormalPlayerTask.TimerState.NotStarted ? 0 : t.TimerStarted == NormalPlayerTask.TimerState.Started ? 1 : 2;
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "", 2.3f, Color.white, 30);
        if (_state == 2) BuildCompare(root);
        else BuildMix(root);
    }

    private void BuildMix(Transform root)
    {
        PotOn(root, Pot);
        for (int i = 0; i < 3; i++) _layer[i] = Liquid(root, Pot, IngC[i]);
        Gloss(root, Pot);
        // Marke: feine helle Linie quer ueber das Glas, links ein Pfeil in der Farbe der Zutat
        _line = WmcShapes.Pill(root, new Vector2(Pot.x, LiqBottom), new Vector2(LiqW + 0.3f, 0.07f), new Color(1f, 0.97f, 0.88f), 7, 0.035f);
        var li = WmcShapes.Icon(root, new Vector2(Pot.x - LiqW / 2f - 0.33f, LiqBottom), 1, 0.36f, Color.white, 7);
        _lineIcon = new WmcPic { T = li.transform, R = li };
        _stream = new WmcStream(root, IngC[0], 0.1f, 5, 6);
        _stream.On = false;
        _steam = new WmcPuffs(root, 10, new Color(1f, 1f, 1f, 0.5f), 7) { From = new Vector2(Pot.x, LiqBottom + LiqH + 0.15f), Spread = 0.6f, Rate = 0f };

        // Rezept: Reihenfolge und Mengen je Runde neu (die drei Mengen ergeben zusammen 0,72 bis 0,84 der Kanne)
        var o = WmcKit.Shuffled(3);
        for (int i = 0; i < 3; i++) { _order[i] = o[i]; _amount[i] = Random.Range(0.2f, 0.3f); }
        WmcKit.Img(root, "task_recipe_card.png", Card, 2, new Vector2(1.55f, 2.7f), new Color(0.95f, 0.9f, 0.78f));
        // Schein hinter der Zeile, die gerade dran ist, und ein Pfeil links an der Karte
        _rowGlow = WmcShapes.Pill(root, RowPos(0), new Vector2(1.3f, 0.6f), new Color(1f, 0.86f, 0.35f, 0.45f), 3, 0.2f, null, true);
        var pi = WmcShapes.Icon(root, RowPos(0) + new Vector2(1.0f, 0f), 1, 0.42f, new Color(1f, 0.86f, 0.35f), 7);
        _ptr = new WmcPic { T = pi.transform, R = pi };
        _ptr.Angle = 180f;                                                   // rechts neben der Karte, zeigt auf die Zeile
        for (int i = 0; i < 3; i++)
        {
            var row = RowPos(i);
            var icon = WmcKit.Img(root, $"task_recipe_ing{_order[i]}.png", row + new Vector2(-0.36f, 0f), 4, new Vector2(0.3f, 0.6f), IngC[_order[i]]);
            icon.Scale = 0.42f;
            // Menge als Balken (Laenge = Anteil), ueber dem Bildchen der Haken, sobald die Zeile fertig ist
            WmcShapes.Pill(root, row + new Vector2(-0.06f, -0.02f), new Vector2(_amount[i] * 2.1f, 0.2f), IngC[_order[i]], 4, 0.1f, new Vector2(0f, 0.5f));
            var tk = WmcShapes.Icon(root, row + new Vector2(-0.2f, -0.14f), 0, 0.34f, new Color(0.4f, 0.88f, 0.42f), 6);
            _tick[i] = new WmcPic { T = tk.transform, R = tk };
            _tick[i].On = false;
        }
        for (int i = 0; i < 3; i++)
            _bottle[i] = WmcKit.Img(root, $"task_recipe_ing{i}.png", Shelf[i], 8, new Vector2(0.42f, 1.0f), IngC[i], new Vector2(0.5f, 0.15f));
        _ladle = WmcKit.Img(root, "task_recipe_ladle.png", Pot, 9, new Vector2(0.18f, 1.5f), new Color(0.55f, 0.4f, 0.25f), new Vector2(0.5f, 0.1f));
        _ladle.On = false;
        _rot = new Rotary(Pot + new Vector2(0f, -0.25f), 0.15f, 1.9f);

        if (_state == 1)
        {
            // es zieht: volle Kanne, Dampf, Restzeit
            for (int i = 0; i < 3; i++) _layer[i].Range(0f, i == 0 ? 0.78f : 0f);
            _layer[0].Tint(SampleC[0]);
            _line.On = false; _lineIcon.On = false; _rowGlow.On = false; _ptr.On = false;
            for (int i = 0; i < 3; i++) _tick[i].On = true;
            foreach (var b in _bottle) b.On = false;
            _steam.Rate = 5f;
            return;
        }
        ShowLine();
        _msg.text = AtlasTaskKit.T("POUR AS THE CARD SAYS");
    }

    private static Vector2 RowPos(int i) => Card + new Vector2(0f, RowTop - i * RowStep);

    /// <summary>Untersetzer und Kanne (Mitte bei at).</summary>
    private WmcPic PotOn(Transform root, Vector2 at)
    {
        WmcKit.Img(root, "task_recipe_trivet.png", at + new Vector2(0f, -1.16f), 2, new Vector2(1.9f, 0.46f), new Color(0.55f, 0.36f, 0.22f));
        return _pot = WmcKit.Img(root, "task_recipe_pot.png", at, 3, new Vector2(2.1f, 2.2f), new Color(0.82f, 0.88f, 0.92f));
    }

    /// <summary>Fluessigkeit in der Kanne bei at: Fuellbild, Unterkante = Unterkante des Kannenbilds (2,2 hoch).</summary>
    private static WmcFill Liquid(Transform root, Vector2 at, Color c) =>
        WmcFill.Make(root, "task_recipe_fill.png", at + new Vector2(0f, -1.1f), 4, FillLo, FillHi, LiqW, c);

    private static void Gloss(Transform root, Vector2 at)
    {
        if (WmcKit.Find("task_recipe_gloss.png") != null)
            WmcKit.Img(root, "task_recipe_gloss.png", at, 5, new Vector2(2.1f, 2.2f), Color.white);
    }

    private void BuildCompare(Transform root)
    {
        var pot = new Vector2(-1.3f, -0.55f);
        PotOn(root, pot);
        var wine = Liquid(root, pot, SampleC[0]);
        wine.Range(0f, 0.78f);
        Gloss(root, pot);
        _steam = new WmcPuffs(root, 10, new Color(1f, 1f, 1f, 0.5f), 7) { From = new Vector2(pot.x, pot.y + 1.3f), Spread = 0.6f, Rate = 5f };
        _answer = Random.Range(0, 3);
        wine.Tint(SampleC[_answer]);
        // Loeffel mit der Probe ueber der Kanne
        _spoon = WmcKit.Img(root, "task_recipe_spoon.png", new Vector2(-0.55f, 1.05f), 8, new Vector2(2.0f, 0.22f), new Color(0.75f, 0.76f, 0.8f));
        _sample = new WmcPic { T = WmcKit.Group(root, "sample", new Vector2(-1.17f, 1.06f)) };
        _sample.R = WmcShapes.Icon(_sample.T, Vector2.zero, 2, 0.34f, SampleC[_answer], 9);
        // drei Farbmuster-Kaertchen rechts (weisse Karte mit Kontur, Farbfeld, leeres Namensfeld), gemischte Reihenfolge
        var mix = WmcKit.Shuffled(3);
        for (int i = 0; i < 3; i++)
        {
            var g = WmcKit.Group(root, "swatch", SwatchPos(i));
            WmcScene.Shadow(g, new Vector2(0.05f, -0.07f), 1.02f, 0.86f, 2, 0.3f);
            WmcShapes.Pill(g, Vector2.zero, new Vector2(1.0f, 0.84f), new Color(0.97f, 0.95f, 0.9f), 3, 0.1f);
            var chip = WmcShapes.Pill(g, new Vector2(0f, 0.08f), new Vector2(0.8f, 0.48f), SampleC[mix[i]], 4, 0.07f);
            WmcShapes.Pill(g, new Vector2(-0.12f, -0.27f), new Vector2(0.5f, 0.09f), new Color(0.78f, 0.75f, 0.7f), 4, 0.045f, null, true);
            _swatch[i] = new WmcPic { T = g, R = chip.P.R };
            if (mix[i] == _answer) _answer = 100 + i;                         // Feldnummer merken (ueber 100 = gefunden)
        }
        _answer -= 100;
        _msg.text = AtlasTaskKit.T("MATCH THE SAMPLE");
    }

    private static Vector2 SwatchPos(int i) => new(1.95f, 0.75f - i * 0.95f);

    private void ShowLine()
    {
        bool on = _poured < 3;
        _line.On = on; _lineIcon.On = on; _rowGlow.On = on; _ptr.On = on;
        if (!on) return;
        _rowGlow.Pos = RowPos(_poured);
        float y = LiqBottom + Target * LiqH;
        _line.Pos = new Vector2(Pot.x, y);
        _lineIcon.Pos = new Vector2(Pot.x - LiqW / 2f - 0.32f, y);
        _lineIcon.R.color = IngC[_order[_poured]];
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _red = WmcKit.Decay(_red, dt, 2.5f);
        _steam?.Tick(dt);
        if (_ptr != null && _poured < 3) _ptr.Pos = RowPos(_poured) + new Vector2(1.0f + 0.06f * Mathf.Sin(_t * 6f), 0f);
        var t = _ctx.Task;
        if (_state == 1)
        {
            if (t != null && AtlasMinigame.DiagStep < 0 && t.TimerStarted == NormalPlayerTask.TimerState.Finished)
            {
                _msg.text = AtlasTaskKit.T("READY TO TASTE");
                Leave = true;
                return;
            }
            float left = t != null ? t.TaskTimer : 0f;
            int sec = Mathf.CeilToInt(Mathf.Max(0f, left));
            if (sec != _shownSec) { _shownSec = sec; _msg.text = $"{AtlasTaskKit.T("STEEPING")}  {sec}s"; }   // nur bei Wechsel neu (RV2)
            return;
        }
        if (_state == 2) { TickCompare(dt, mouse, pressed); return; }
        if (Done || Leave) return;
        if (_hintT > 0f) { _hintT -= dt; if (_hintT <= 0f && _poured < 3) _msg.text = AtlasTaskKit.T("POUR AS THE CARD SAYS"); }

        if (_poured < 3) TickPour(dt, mouse, down, pressed);
        else TickStir(dt, mouse, down, pressed);

        // Flaschen: die gehaltene schwebt ueber der Kanne und kippt, die anderen stehen im Regal
        for (int i = 0; i < 3; i++)
        {
            var b = _bottle[i];
            bool held = i == _active;
            var home = Shelf[i];
            var target = held ? PourAt : home;
            var p = Vector2.Lerp(b.Pos, target, Mathf.Clamp01(dt * 14f));
            if (!held && _red > 0f && i == _wrongBottle) p += WmcKit.Shake(_red, _t);
            b.Pos = p;
            float ang = held ? Mathf.Lerp(0f, 118f, _tilt) : 0f;
            b.Angle = ang;
        }
        if (_stream.On)
        {
            var mouth = MouthPos();
            float bottom = LiqBottom + _level * LiqH;
            _stream.Arc(mouth, new Vector2(mouth.x + 0.04f, bottom), 0.08f, 0.015f, _t);
        }
        for (int i = 0; i < 3; i++) _layer[i].P.T.localPosition = new Vector3(Pot.x + WmcKit.Shake(i == _poured ? _red : 0f, _t, 0.04f).x, _layer[i].P.T.localPosition.y, 0f);
    }

    private int _wrongBottle = -1;

    private Vector2 MouthPos()
    {
        // Flaschenhals: 0,8 ueber dem Drehpunkt, mit der Flasche gedreht
        float a = (Mathf.Lerp(0f, 118f, _tilt) + 90f) * Mathf.Deg2Rad;
        return (Vector2)_bottle[_active].Pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f;
    }

    private void TickPour(float dt, Vector2 mouse, bool down, bool pressed)
    {
        int need = _order[_poured];
        if (pressed && _active < 0)
        {
            for (int i = 0; i < 3; i++)
            {
                if (!MatchKit.In(mouse, Shelf[i] + new Vector2(0f, 0.35f), new Vector2(0.3f, 0.6f))) continue;
                if (i == need) _active = i;
                else { _errors++; _red = 1f; _wrongBottle = i; _msg.text = AtlasTaskKit.T("NOT THAT ONE YET"); _hintT = 1.2f; }
                break;
            }
        }
        if (_active >= 0 && !down)
        {
            // losgelassen: an der Linie? dann ist die Zeile fertig
            if (Mathf.Abs(_level - Target) <= Tol)
            {
                _level = Target;
                _tick[_poured].On = true;
                _poured++;
                _start = _level;
                if (_poured >= 3) { _msg.text = AtlasTaskKit.T("NOW STIR"); _ladle.On = true; _steam.Rate = 3f; }
                ShowLine();
            }
            _active = -1;
        }
        bool pouring = _active >= 0 && _tilt > 0.85f;
        _tilt = Mathf.MoveTowards(_tilt, _active >= 0 ? 1f : 0f, dt * 4f);
        _stream.On = pouring;
        if (pouring)
        {
            _stream.SetColor(IngC[_active]);
            _level += PourRate * dt;
            if (_level > Target + Tol)
            {
                // uebergelaufen: die Schicht ist weg, noch einmal
                _errors++; _red = 1f; _wrongBottle = -1;
                _level = _start;
                _active = -1; _stream.On = false;
                _msg.text = AtlasTaskKit.T("TOO MUCH! AGAIN");
                _hintT = 1.3f;
            }
        }
        // Schichten liegen uebereinander: jede Schicht ist der Ausschnitt des Fuellbilds von ihrem Anfang bis zu ihrem Ende
        float acc = 0f;
        for (int i = 0; i < 3; i++)
        {
            int ing = _order[i];
            float part = i < _poured ? _amount[i] : i == _poured ? Mathf.Max(0f, _level - _start) : 0f;
            _layer[ing].Range(acc, acc + part);
            acc += part;
        }
    }

    private void TickStir(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _rot.Tick(mouse, down, pressed);
        _stirring = _rot.Active;
        if (_stirring) _stir += Mathf.Abs(_rot.Delta);
        float k = Mathf.Clamp01(_stir / StirNeed);
        // Kelle folgt der Maus auf dem Kreis, Schichten mischen sich zur Endfarbe
        var c = _rot.C;
        var dir = _stirring ? (mouse - c).normalized : new Vector2(Mathf.Cos(_t), Mathf.Sin(_t) * 0.3f);
        _ladle.Pos = c + new Vector2(dir.x * 0.55f, dir.y * 0.18f - 0.1f);
        _ladle.Angle = -dir.x * 12f;
        var mixC = SampleC[0];
        for (int i = 0; i < 3; i++) _layer[i].Tint(Color.Lerp(IngC[i], mixC, k));
        _steam.Rate = 3f + 5f * k;
        if (_stir >= StirNeed)
        {
            _msg.text = AtlasTaskKit.T("LET IT STEEP");
            var t = _ctx.Task;
            if (t != null && AtlasMinigame.DiagStep < 0)
            {
                t.TimerStarted = NormalPlayerTask.TimerState.Started;
                t.TaskTimer = Wait;
            }
            _ladle.On = false;
            Leave = true;
        }
        else if (!_stirring && _stir <= 0f) _msg.text = AtlasTaskKit.T("NOW STIR");
    }

    private void TickCompare(float dt, Vector2 mouse, bool pressed)
    {
        if (_sample != null) _sample.Pos = new Vector2(-1.17f, 1.06f + Mathf.Sin(_t * 2f) * 0.02f);
        if (_spoon != null) _spoon.Pos = new Vector2(-0.55f, 1.05f + Mathf.Sin(_t * 2f) * 0.02f);
        for (int i = 0; i < 3; i++)
        {
            if (_swatch[i] == null) continue;
            var p = SwatchPos(i);
            _swatch[i].Pos = p + (i == _wrongBottle ? WmcKit.Shake(_red, _t) : Vector2.zero);
            if (Done && i == _answer) _swatch[i].Scale = 1f + 0.1f * Mathf.Sin(Mathf.Min(_t - _doneAt, 0.5f) * Mathf.PI * 2f);
        }
        if (Done || !pressed) return;
        for (int i = 0; i < 3; i++)
        {
            if (_crossed[i] || !MatchKit.In(mouse, SwatchPos(i), new Vector2(0.48f, 0.42f))) continue;
            if (i == _answer) { Done = true; _doneAt = _t; _msg.text = AtlasTaskKit.T("PERFECT BATCH"); }
            else
            {
                _errors++; _red = 1f; _wrongBottle = i; _crossed[i] = true;
                var c = _swatch[i].R.color;
                _swatch[i].R.color = new Color(c.r, c.g, c.b, 0.3f);
                _msg.text = AtlasTaskKit.T("NOT QUITE");
            }
            break;
        }
    }

    private float _doneAt;

    // ---- Selbstlauf: Flasche halten, bis die Linie erreicht ist; dann zwei Runden ruehren; Teil 2 die richtige Farbe
    private float _st, _wait = 0.4f;
    private bool _simHold;
    private float _simAng;

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _st += dt;
        mouse = Vector2.zero; down = false;
        if (_wait > 0f) { _wait -= dt; return; }
        if (_state == 2)
        {
            mouse = SwatchPos(Mathf.Clamp(_answer, 0, 2));
            down = _st % 0.6f < 0.1f;
            return;
        }
        if (_state != 0) return;
        if (_poured < 3)
        {
            var b = Shelf[_order[_poured]] + new Vector2(0f, 0.35f);
            if (!_simHold)
            {
                // neu ansetzen: kurz loslassen, dann druecken
                mouse = b; down = _st % 0.3f > 0.15f;
                if (down && _active >= 0) _simHold = true;
                return;
            }
            mouse = b;
            down = _level < Target - 0.012f || _tilt < 0.85f;
            if (!down) { _simHold = false; _wait = 0.25f; }
            return;
        }
        // ruehren: Kreis um die Mitte
        _simAng += dt * 420f;
        var c = _rot.C;
        mouse = c + new Vector2(Mathf.Cos(_simAng * Mathf.Deg2Rad), Mathf.Sin(_simAng * Mathf.Deg2Rad)) * 0.9f;
        down = true;
    }

    public void Dispose() { }
}
