// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "matchlight" (10.12.): vier Kerzen am Kranz anzuenden, vom kuerzesten Docht zum laengsten. Ein Streichholz aus der
// Schachtel nehmen (Taste halten, es haengt an der Maus) und mit einem schnellen Strich ueber die Reibflaeche ziehen: es
// brennt. Die Flamme an einen Docht halten, bis die Kerze brennt. Ein Streichholz brennt nur kurz und reicht fuer zwei Kerzen;
// loslassen laesst es fallen. Falsche Reihenfolge: die Kerze zischt aus (Fehler).
// Bilder (ueber TaskArt): task_matchlight_wreath.png (Kranz von vorn, ohne Kerzen), task_matchlight_candle.png (Kerze ohne
// Docht), task_matchlight_box.png (Schachtel, Reibflaeche oben als heller Streifen), task_matchlight_match.png (Streichholz,
// Kopf rechts), task_matchlight_flame.png. Feinschliff 11.12.: task_matchlight_scene.png (Tisch mit Tannengruen); die Schachtel
// ist mit Pillow gezeichnet (Reibflaeche oben, passt zur Trefferflaeche Strip). Dochte sind duenne, leicht gebogene Linien (die
// Laenge ist die Aufgabe), nach dem Anzuenden mit Glutpunkt.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmMatchlightMechanic : IAtlasMechanic
{
    public string Name => "matchlight";
    const int Count = 4;
    const float StrikeSpeed = 5f, BurnTime = 5.5f, LightTime = 0.35f, WickReach = 0.32f;
    static readonly Vector2 Box = new(-2.35f, -1.2f), Strip = new(-2.35f, -0.92f), Wreath = new(0.75f, -1.15f);
    static readonly float[] CandleX = { -0.6f, 0.3f, 1.2f, 2.1f };
    const float CandleBase = -1.0f, CandleH = 1.25f;
    static readonly float[] WickLen = { 0.09f, 0.17f, 0.25f, 0.33f };
    static readonly Vector2 StripHalf = new(0.6f, 0.13f);

    private readonly WmcPic[] _candle = new WmcPic[Count], _flame = new WmcPic[Count];
    private readonly LineRenderer[] _wick = new LineRenderer[Count];
    private readonly SpriteRenderer[] _ember = new SpriteRenderer[Count];
    private readonly int[] _len = new int[Count];        // Dochtlaenge je Kerze (Index in WickLen)
    private readonly bool[] _lit = new bool[Count];
    private readonly float[] _touch = new float[Count], _hiss = new float[Count];
    private WmcPic _match, _matchFlame;
    private TextMeshPro _msg;
    private WmcPuffs _sparks, _smoke;
    private Vector2 _mPos, _prevMouse;
    private float _t, _hint, _burn;
    private bool _holding, _burning, _wasOnStrip, _spent;         // _spent: abgebrannt, zuendet nicht mehr (RV2)
    private int _litCount, _byThisMatch, _errors;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _litCount / (float)Count;
    public bool Done { get; private set; }

    private Vector2 WickTop(int i) => new(CandleX[i], CandleBase + CandleH + WickLen[_len[i]]);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_matchlight_scene.png");
        var mix = WmcKit.Shuffled(Count);
        for (int i = 0; i < Count; i++)
        {
            _len[i] = mix[i];
            float h = CandleH;
            _candle[i] = WmcKit.Img(root, "task_matchlight_candle.png", new Vector2(CandleX[i], CandleBase), 3, new Vector2(0.5f, h),
                new Color(0.75f, 0.12f, 0.15f), new Vector2(0.5f, 0f));
            // Docht: duenn, leicht gebogen, Spitze genau bei WickTop (dort wird angezuendet)
            // Ansatz in der Mulde der Kerzenoberseite (Ellipsenmitte 10 px unter der Bildoberkante)
            float len = WickLen[_len[i]] + 0.10f, x = CandleX[i], y0 = CandleBase + h - 0.10f;
            _wick[i] = MatchKit.Line(root, new Color(0.14f, 0.11f, 0.09f), 0.035f, 4, 4);
            _wick[i].endWidth = 0.025f;
            MatchKit.Set(_wick[i], 0, new Vector2(x, y0), 4);
            MatchKit.Set(_wick[i], 1, new Vector2(x - 0.018f, y0 + len * 0.35f), 4);
            MatchKit.Set(_wick[i], 2, new Vector2(x - 0.012f, y0 + len * 0.7f), 4);
            MatchKit.Set(_wick[i], 3, new Vector2(x + 0.006f, y0 + len), 4);
            _ember[i] = WmcShapes.Icon(root, WickTop(i), 2, 0.075f, new Color(1f, 0.42f, 0.12f), 7);
            _ember[i].enabled = false;
            _flame[i] = WmcKit.Img(root, "task_matchlight_flame.png", WickTop(i) + new Vector2(0f, -0.04f), 6, new Vector2(0.22f, 0.4f),
                new Color(1f, 0.75f, 0.2f), new Vector2(0.5f, 0.1f));
            _flame[i].On = false;
        }
        WmcKit.Img(root, "task_matchlight_wreath.png", Wreath, 5, new Vector2(4.2f, 0.8f), new Color(0.2f, 0.45f, 0.25f));
        WmcScene.Shadow(root, Box + new Vector2(0.06f, -0.38f), 1.45f, 0.2f, 2);
        var box = WmcKit.Img(root, "task_matchlight_box.png", Box, 3, new Vector2(1.4f, 0.8f), new Color(0.85f, 0.3f, 0.2f));
        if (box.Plain) WmcShapes.Pill(root, Strip, new Vector2(StripHalf.x * 2f, 0.14f), new Color(0.42f, 0.27f, 0.17f), 4, 0.07f);
        _match = WmcKit.Img(root, "task_matchlight_match.png", Box, 8, new Vector2(0.9f, 0.08f), new Color(0.9f, 0.8f, 0.6f), new Vector2(0.95f, 0.5f));
        _match.On = false;
        _matchFlame = WmcKit.Img(_match.T, "task_matchlight_flame.png", Vector2.zero, 9, new Vector2(0.22f, 0.4f), new Color(1f, 0.75f, 0.2f), new Vector2(0.5f, 0.1f));
        _matchFlame.On = false;
        _sparks = new WmcPuffs(root, 10, new Color(1f, 0.8f, 0.35f, 1f), 10) { Spread = 0.08f, Rise = 0.25f, Size = 0.07f, Rate = 0f };
        _smoke = new WmcPuffs(root, 8, new Color(0.6f, 0.6f, 0.62f, 0.5f), 10) { Spread = 0.05f, Rise = 0.6f, Size = 0.18f, Rate = 0f };
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "STRIKE A MATCH", 2.3f, Color.white, 30);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _sparks.Tick(dt);
        _smoke.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) _msg.text = AtlasTaskKit.T(_burning ? "SHORTEST WICK FIRST" : _spent && _holding ? "TAKE A NEW MATCH" : "STRIKE A MATCH"); }
        for (int i = 0; i < Count; i++)
        {
            _hiss[i] = WmcKit.Decay(_hiss[i], dt, 2f);
            if (_lit[i]) _flame[i].T.localScale = new Vector3(0.9f + 0.1f * Mathf.Sin(_t * 13f + i), 0.9f + 0.15f * Mathf.Sin(_t * 17f + i * 2f), 1f);
            _ember[i].enabled = _lit[i];
            if (_lit[i]) _ember[i].color = new Color(1f, 0.42f + 0.15f * Mathf.Sin(_t * 9f + i), 0.12f);
            _candle[i].Pos = new Vector2(CandleX[i], CandleBase) + WmcKit.Shake(_hiss[i], _t, 0.05f);
        }
        if (Done) { _match.On = false; return; }

        if (pressed && !_holding && MatchKit.In(mouse, Box, new Vector2(0.75f, 0.45f)))
        {
            _holding = true; _burning = false; _spent = false; _byThisMatch = 0; _burn = 0f;
            _match.On = true; _matchFlame.On = false; _match.Tint(Color.white);
        }
        if (_holding && !down) Drop();
        if (!_holding) { _prevMouse = mouse; return; }

        // Kopf des Streichholzes sitzt am Mauszeiger
        float speed = dt > 0f ? Vector2.Distance(mouse, _prevMouse) / dt : 0f;
        _mPos = mouse;
        _match.Pos = _mPos;
        _match.Angle = _burning ? 25f : 0f;
        bool onStrip = MatchKit.In(mouse, Strip, StripHalf);
        if (!_burning && !_spent && onStrip && _wasOnStrip)
        {
            _sparks.From = mouse; _sparks.Rate = 25f;
            if (speed >= StrikeSpeed)
            {
                _burning = true; _matchFlame.On = true;
                _msg.text = AtlasTaskKit.T("SHORTEST WICK FIRST"); _hint = 0f;
            }
        }
        else _sparks.Rate = 0f;
        _wasOnStrip = onStrip;
        _prevMouse = mouse;

        if (_burning)
        {
            _burn += dt;
            float left = 1f - _burn / BurnTime;
            _matchFlame.T.localScale = new Vector3(0.6f + 0.4f * left, 0.6f + 0.4f * left + 0.1f * Mathf.Sin(_t * 20f), 1f);
            _match.Tint(Color.Lerp(new Color(0.35f, 0.3f, 0.28f), Color.white, left));
            if (_burn >= BurnTime) { BurnOut("THE MATCH WENT OUT"); return; }
            for (int i = 0; i < Count; i++)
            {
                if (_lit[i]) continue;
                if (Vector2.Distance(_mPos, WickTop(i)) > WickReach) { _touch[i] = 0f; continue; }
                if (_touch[i] < 0f) continue;                       // falsche Kerze schon gezaehlt: erst wegziehen (RV2)
                _touch[i] += dt;
                if (_touch[i] < LightTime) continue;
                _touch[i] = 0f;
                if (_len[i] == _litCount)
                {
                    _lit[i] = true; _flame[i].On = true; _litCount++; _byThisMatch++;
                    if (_litCount >= Count) { Done = true; _match.On = false; _msg.text = AtlasTaskKit.T("ALL FOUR ARE BURNING"); return; }
                    if (_byThisMatch >= 2) { BurnOut("TAKE A NEW MATCH"); return; }
                }
                else
                {
                    _errors++; _hiss[i] = 1f;
                    _touch[i] = -1f;                                   // ein Fehler je Beruehrung, nicht alle 0,35 s
                    _smoke.From = WickTop(i); _smoke.Rate = 30f; _smoke.Tick(0.1f); _smoke.Rate = 0f;
                    _msg.text = AtlasTaskKit.T("WRONG ORDER"); _hint = 1.2f;
                }
            }
        }
    }

    private void BurnOut(string msg)
    {
        _burning = false; _matchFlame.On = false;
        _spent = true;                                             // vorher liess sich das abgebrannte Holz neu anreissen
        _smoke.From = _mPos; _smoke.Rate = 30f; _smoke.Tick(0.1f); _smoke.Rate = 0f;
        _match.Tint(new Color(0.3f, 0.27f, 0.25f));
        _msg.text = AtlasTaskKit.T(msg); _hint = 1.3f;
    }

    private void Drop()
    {
        _holding = false; _burning = false; _wasOnStrip = false;
        _match.On = false; _sparks.Rate = 0f;
    }

    // Selbstlauf: Holz nehmen, schnell ueber die Reibflaeche, dann die Dochte der Laenge nach; nach zwei Kerzen ein neues
    private int _sp, _target;
    private float _sw = 0.4f, _sa;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = _mPos; down = _holding;
        if (_sw > 0f) { _sw -= dt; mouse = Box; down = false; return; }
        switch (_sp)
        {
            case 0: mouse = Box; down = false; _sp = 1; return;
            case 1: mouse = Box; down = true; if (_holding) { _sp = 2; _sa = 0f; } return;
            case 2:
                // auf den Anfang der Reibflaeche, dann in 0,15 s quer drueber
                _sa += dt;
                mouse = _sa < 0.15f ? Strip - new Vector2(StripHalf.x * 0.9f, 0f)
                    : Vector2.Lerp(Strip - new Vector2(StripHalf.x * 0.9f, 0f), Strip + new Vector2(StripHalf.x * 0.9f, 0f), (_sa - 0.15f) / 0.15f);
                down = true;
                if (_burning) { _sp = 3; }
                else if (_sa > 0.4f) { _sp = 0; _sw = 0.2f; }
                return;
            case 3:
                if (!_holding || !_burning) { _sp = 0; _sw = 0.3f; mouse = Box; down = false; return; }
                for (int i = 0; i < Count; i++) if (!_lit[i] && _len[i] == _litCount) _target = i;
                mouse = Vector2.MoveTowards(_mPos, WickTop(_target) + new Vector2(0f, 0.05f), dt * 9f);
                down = true;
                return;
        }
    }

    public void Dispose() { }
}
