// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "orders" (10.12.): drei Becher nach Bestellzettel. Der Zettel zeigt je Zeile ein Bildchen der Zutat. Je Becher:
// einen leeren Becher vom Stapel unter den Spender ziehen, den Hebel halten, bis der Becher bis zum Strich voll ist (zu viel
// laeuft ueber, Fehler, neuer Becher), die Zutat der aktuellen Zeile antippen (falsche Zutat = Fehler), den Becher aufs
// Tablett ziehen.
// Bilder (ueber TaskArt): task_orders_dispenser.png (Spender, Auslauf unten Mitte, Hebel rechts aussen nicht im Bild),
// task_orders_lever.png (Hebelgriff), task_orders_cup.png (leerer Becher), task_orders_top0..2.png (Zutaten-Bildchen:
// Sahne, Marshmallows, Zimt), task_orders_slip.png (leerer Zettel), task_orders_tray.png (Tablett). Feinschliff 11.12.: enger an
// einer Theke (task_orders_scene.png), der Bon haengt mit Klammer an einer Leiste, der Spender steht auf einem Wandbord, die Zutaten
// auf einem zweiten. Der Becher ist ein Glasbecher; task_orders_fill.png ist seine Innenform (Zeilen FillLo..FillHi von unten), der
// Kakao wird daraus ausgeschnitten und bleibt so im Glas. Strich, Haken, Leisten und Strahl sind im Code gezeichnete Formen.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmOrdersMechanic : IAtlasMechanic
{
    public string Name => "orders";
    const int Cups = 3;
    const float FillRate = 0.55f, Line = 0.8f, Tol = 0.09f;
    static readonly Vector2 Slip = new(-2.4f, 0.45f), Stack = new(-0.95f, -1.3f), Under = new(0.3f, -1.15f), Spout = new(0.3f, 0.25f);
    static readonly Vector2 Lever = new(1.35f, 0.75f), Tray = new(2.2f, -1.48f);
    static readonly Vector2[] TopAt = { new(1.55f, -0.12f), new(2.2f, -0.12f), new(2.85f, -0.12f) };
    // Glasbecher 76 x 84 px (Henkel rechts): Fuellbild auf derselben Leinwand, Innenraum Zeilen FillLo..FillHi von unten,
    // Mitte und Breite des Innenraums (fuer Strich, Zutat und den Ersatz ohne Bild)
    static readonly Vector2 CupSize = new(0.76f, 0.84f);
    const int FillLo = 12, FillHi = 63;
    const float FillX = -0.085f, FillW = 0.45f;
    static readonly Color Cocoa = new(0.45f, 0.26f, 0.15f);
    static readonly Color[] TopC = { new(0.98f, 0.97f, 0.93f), new(0.98f, 0.85f, 0.9f), new(0.72f, 0.42f, 0.2f) };

    private readonly int[] _want = new int[Cups];
    private readonly WmcPic[] _rowTick = new WmcPic[Cups], _trayCups = new WmcPic[Cups];
    private readonly WmcPic[] _jars = new WmcPic[3];
    private WmcPic _cup, _topping, _lever;
    private WmcFill _fill;
    private WmcPill _lineMark;
    private WmcStream _stream;
    private readonly WmcPill[] _rowGlow = new WmcPill[Cups];
    private TextMeshPro _msg;
    private WmcPuffs _steam;
    private Vector2 _cupPos = Stack;
    private float _level, _t, _hint, _red, _leverK, _jarShake;
    private int _done, _stage, _errors, _wrongJar = -1;  // Stufe: 0 Becher holen, 1 fuellen, 2 Zutat, 3 aufs Tablett
    private bool _dragCup, _holdLever;
    private Vector2 _grabOff;
    public int Errors => _errors;
    public float Progress => Done ? 1f : (_done + _stage / 4f) / Cups;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_orders_scene.png");
        for (int i = 0; i < Cups; i++) _want[i] = Random.Range(0, 3);
        // Bestellzettel: haengt mit einer Klammer an einer Leiste; drei Zeilen mit Becher-Bildchen und Zutat
        var wood = new Color(0.5f, 0.32f, 0.18f);
        WmcShapes.Pill(root, Slip + new Vector2(0f, 1.2f), new Vector2(1.6f, 0.16f), wood, 2, 0.08f);
        WmcKit.Img(root, "task_orders_slip.png", Slip, 3, new Vector2(1.3f, 2.3f), new Color(0.97f, 0.95f, 0.88f));
        WmcShapes.Pill(root, Slip + new Vector2(0f, 1.14f), new Vector2(0.4f, 0.22f), new Color(0.74f, 0.76f, 0.8f), 6, 0.07f);
        for (int i = 0; i < Cups; i++)
        {
            var row = RowPos(i);
            _rowGlow[i] = WmcShapes.Pill(root, row, new Vector2(1.16f, 0.6f), new Color(1f, 0.86f, 0.35f, 0.5f), 4, 0.2f, null, true);
            Mug(root, row + new Vector2(-0.3f, 0f), 5, 0.55f, false);
            WmcKit.Img(root, $"task_orders_top{_want[i]}.png", row + new Vector2(0.28f, 0f), 5, new Vector2(0.4f, 0.4f), TopC[_want[i]]).Scale = 0.6f;
            var tk = WmcShapes.Icon(root, row + new Vector2(0.48f, 0.18f), 0, 0.3f, new Color(0.4f, 0.88f, 0.42f), 7);
            _rowTick[i] = new WmcPic { T = tk.transform, R = tk };
            _rowTick[i].On = false;
        }
        // Wandbord mit Spender, Strahl, Hebel an einer kurzen Schiene
        WmcShapes.Pill(root, new Vector2(Spout.x, Spout.y - 0.17f), new Vector2(1.7f, 0.16f), wood, 2, 0.08f);
        WmcKit.Img(root, "task_orders_dispenser.png", Spout + new Vector2(0f, 0.65f), 3, new Vector2(1.5f, 1.6f), new Color(0.55f, 0.3f, 0.2f));
        _stream = new WmcStream(root, Cocoa, 0.1f, 6, 5);
        _stream.On = false;
        WmcShapes.Pill(root, Lever + new Vector2(-0.22f, 0f), new Vector2(0.55f, 0.11f), new Color(0.3f, 0.3f, 0.33f), 3, 0.055f);
        _lever = WmcKit.Img(root, "task_orders_lever.png", Lever, 4, new Vector2(0.35f, 0.5f), new Color(0.15f, 0.15f, 0.15f));
        // Zutaten auf einem zweiten Bord
        WmcShapes.Pill(root, new Vector2(TopAt[1].x, TopAt[1].y - 0.36f), new Vector2(2.05f, 0.14f), wood, 2, 0.07f);
        for (int i = 0; i < 3; i++)
        {
            _jars[i] = WmcKit.Img(root, $"task_orders_top{i}.png", TopAt[i], 3, new Vector2(0.5f, 0.6f), TopC[i]);
            _jars[i].Scale = 0.95f;
        }
        WmcScene.Shadow(root, Tray + new Vector2(0.04f, -0.2f), 1.9f, 0.2f, 1);
        WmcKit.Img(root, "task_orders_tray.png", Tray, 2, new Vector2(1.8f, 0.4f), new Color(0.55f, 0.35f, 0.2f));
        for (int i = 0; i < Cups; i++)
        {
            var g = Mug(root, Tray + new Vector2(-0.55f + i * 0.55f, 0.3f), 4, 0.6f, true);
            _trayCups[i] = new WmcPic { T = g };
            var top = WmcKit.Img(g, $"task_orders_top{_want[i]}.png", new Vector2(FillX, TopY()), 6, new Vector2(0.4f, 0.22f), TopC[_want[i]]);
            top.Scale = 0.6f;
            _trayCups[i].On = false;
        }
        WmcScene.Shadow(root, Stack + new Vector2(0.06f, -0.4f), 0.8f, 0.14f, 1);
        Mug(root, Stack + new Vector2(0.06f, 0.08f), 4, 1f, false);
        // der aktive Becher (mit Fuellung, Strich und Zutat obendrauf)
        _cup = WmcKit.Img(root, "task_orders_cup.png", Stack, 6, CupSize, new Color(0.85f, 0.92f, 0.95f, 0.9f));
        _fill = WmcFill.Make(_cup.T, "task_orders_fill.png", new Vector2(0f, -CupSize.y / 2f), 7, FillLo, FillHi, FillW, Cocoa);
        _lineMark = WmcShapes.Pill(_cup.T, new Vector2(FillX, LevelY(Line)), new Vector2(FillW + 0.12f, 0.05f), new Color(1f, 0.97f, 0.88f), 8, 0.025f);
        _topping = WmcKit.Img(_cup.T, "task_orders_top0.png", new Vector2(FillX, TopY()), 9, new Vector2(0.4f, 0.22f), TopC[0]);
        _topping.On = false;
        _steam = new WmcPuffs(root, 8, new Color(1f, 1f, 1f, 0.3f), 10) { Spread = 0.15f, Rise = 0.6f, Size = 0.3f, Rate = 0f };
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "MOVE A CUP UNDER THE TAP", 2.3f, Color.white, 30);
        ShowRow();
    }

    private void ShowRow() { for (int i = 0; i < Cups; i++) _rowGlow[i].On = i == _done && !Done; }

    private static Vector2 RowPos(int i) => Slip + new Vector2(0f, 0.62f - i * 0.66f);

    /// <summary>Hoehe (im Becher, Mitte = 0) des Kakaos bei Stand level (0..1 = Zeilen FillLo..FillHi).</summary>
    private static float LevelY(float level) => -CupSize.y / 2f + (FillLo + level * (FillHi - FillLo)) / 100f;

    private static float TopY() => -CupSize.y / 2f + FillHi / 100f + 0.04f;

    /// <summary>Becher als Bildchen (Zettel, Stapel, Tablett): Glas, auf Wunsch voll Kakao.</summary>
    private static Transform Mug(Transform root, Vector2 at, int order, float scale, bool full)
    {
        var g = WmcKit.Group(root, "mug", at);
        g.localScale = new Vector3(scale, scale, 1f);
        WmcKit.Img(g, "task_orders_cup.png", Vector2.zero, order, CupSize, new Color(0.85f, 0.92f, 0.95f, 0.9f));
        if (full) WmcFill.Make(g, "task_orders_fill.png", new Vector2(0f, -CupSize.y / 2f), order + 1, FillLo, FillHi, FillW, Cocoa).Range(0f, Line);
        return g;
    }

    private void NewCup()
    {
        _cupPos = Stack; _level = 0f; _stage = 0; _topping.On = false;
        _fill.Range(0f, 0f);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _red = WmcKit.Decay(_red, dt, 2.5f);
        _jarShake = WmcKit.Decay(_jarShake, dt, 2.5f);
        _steam.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f) Prompt(); }
        if (Done) { _cup.On = false; _stream.On = false; return; }

        if (!down)
        {
            if (_dragCup)
            {
                _dragCup = false;
                if (_stage == 0 && Vector2.Distance(_cupPos, Under) < 0.6f) { _cupPos = Under; _stage = 1; Prompt(); }
                else if (_stage == 3 && MatchKit.In(_cupPos, Tray, new Vector2(1.1f, 0.6f))) Serve();
            }
            _holdLever = false;
        }
        if (pressed && (_stage == 0 || _stage == 3) && Vector2.Distance(mouse, _cupPos) < 0.5f) { _dragCup = true; _grabOff = _cupPos - mouse; }
        if (pressed && _stage == 1 && Vector2.Distance(mouse, Lever) < 0.45f) _holdLever = true;
        if (pressed && _stage == 2)
            for (int i = 0; i < 3; i++)
            {
                if (!MatchKit.In(mouse, TopAt[i], new Vector2(0.32f, 0.38f))) continue;
                if (i == _want[_done]) { _topping.On = true; SetTopping(i); _stage = 3; Prompt(); }
                else { _errors++; _red = 1f; _jarShake = 1f; _wrongJar = i; _msg.text = AtlasTaskKit.T("NOT ON THE ORDER"); _hint = 1.1f; }
                break;
            }
        if (_dragCup) _cupPos = mouse + _grabOff;
        else if (_stage == 0) _cupPos = Vector2.MoveTowards(_cupPos, Stack, dt * 8f);
        else if (_stage == 3 && !MatchKit.In(_cupPos, Under, new Vector2(0.1f, 0.1f))) _cupPos = Vector2.MoveTowards(_cupPos, Under, dt * 8f);

        bool filling = _stage == 1 && _holdLever && down;
        _leverK = Mathf.MoveTowards(_leverK, filling ? 1f : 0f, dt * 8f);
        _lever.Pos = Lever + new Vector2(0f, -0.35f * _leverK);
        _stream.On = filling;
        if (filling)
        {
            _stream.Arc(Spout, new Vector2(Spout.x + 0.02f, Under.y + LevelY(_level)), 0.03f, 0.012f, _t);
            _level += FillRate * dt;
            if (_level > Line + Tol)
            {
                _errors++; _red = 1f; _holdLever = false;
                _msg.text = AtlasTaskKit.T("OVERFLOW! NEW CUP"); _hint = 1.3f;
                NewCup();
            }
        }
        else if (_stage == 1 && _level > 0f && !_holdLever)
        {
            // Hebel losgelassen: am Strich? weiter zur Zutat. Zu wenig: nachfuellen.
            if (Mathf.Abs(_level - Line) <= Tol) { _stage = 2; _steam.Rate = 3f; Prompt(); }
        }
        _fill.Range(0f, _level);
        _cup.Pos = _cupPos + (_stage == 1 ? WmcKit.Shake(_red, _t, 0.05f) : Vector2.zero);
        _steam.From = _cupPos + new Vector2(0f, 0.45f);
        if (_stage < 2) _steam.Rate = 0f;
        for (int i = 0; i < 3; i++) _jars[i].Pos = TopAt[i] + (i == _wrongJar ? WmcKit.Shake(_jarShake, _t) : Vector2.zero);
    }

    private void SetTopping(int i)
    {
        string f = WmcKit.Find($"task_orders_top{i}.png");
        if (f != null && !_topping.Plain) _topping.R.sprite = AtlasAssets.TaskSprite(f, 100f, new Vector2(0.5f, 0.5f));
        else _topping.R.color = TopC[i];
        _topping.Scale = 0.6f;
    }

    private void Serve()
    {
        _trayCups[_done].On = true;
        _rowTick[_done].On = true;
        _done++;
        _steam.Rate = 0f;
        if (_done >= Cups) { Done = true; _msg.text = AtlasTaskKit.T("COCOA IS SERVED"); ShowRow(); return; }
        NewCup();
        ShowRow();
        Prompt();
    }

    private void Prompt()
    {
        if (Done) return;
        _msg.text = AtlasTaskKit.T(_stage switch
        {
            0 => "MOVE A CUP UNDER THE TAP",
            1 => "HOLD THE LEVER TO THE LINE",
            2 => "ADD WHAT THE ORDER SAYS",
            _ => "PUT IT ON THE TRAY",
        });
    }

    // Selbstlauf: Becher holen, Hebel halten bis zum Strich, Zutat, Tablett
    private int _sp;
    private float _sw = 0.4f;
    private Vector2 _sm = Stack;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = _sm; down = false;
        if (_sw > 0f) { _sw -= dt; return; }
        switch (_stage)
        {
            case 0:
                if (!_dragCup) { mouse = _sm = _cupPos; down = _sp++ % 2 == 1; return; }
                mouse = _sm = Vector2.MoveTowards(mouse, Under - _grabOff, dt * 9f); down = Vector2.Distance(_cupPos, Under) > 0.05f;
                if (!down) _sw = 0.15f;
                return;
            case 1:
                mouse = _sm = Lever;
                down = !_holdLever ? _sp++ % 2 == 1 : _level < Line - 0.02f;
                if (_holdLever && !down) _sw = 0.2f;
                return;
            case 2:
                mouse = _sm = TopAt[_want[_done]];
                down = _sp++ % 2 == 1;
                if (down) _sw = 0.2f;
                return;
            default:
                if (!_dragCup) { mouse = _sm = _cupPos; down = _sp++ % 2 == 1; return; }
                mouse = _sm = Vector2.MoveTowards(mouse, Tray - _grabOff, dt * 9f); down = Vector2.Distance(_cupPos, Tray) > 0.05f;
                if (!down) _sw = 0.2f;
                return;
        }
    }

    public void Dispose() { }
}
