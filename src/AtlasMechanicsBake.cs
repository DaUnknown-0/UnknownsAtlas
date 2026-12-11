// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "Backen" (09.12.): erst vier Stuecke aus dem Teig stechen (auf jede Markierung klicken, das Stueck wandert
// aufs Blech), dann das Blech backen: Maustaste halten, die Hitze steigt, im gruenen Bereich loslassen. Zu lange gehalten
// verbrennt die Ladung und es geht mit rohen Stuecken von vorn los. Fuer Karten anderer Plugins (Art "bake"); Grafik und
// Texte kommen ueber AtlasMapDef.TaskArt/TaskText ("bake:task_bake_board.png", "task_bake_tray.png", "task_bake_raw.png",
// "task_bake_done.png", "task_bake_cutter.png"; eigene Formen fuer das zweite bis vierte Stueck optional als
// "task_bake_raw_1.png" .. "_3.png" und "task_bake_done_1.png" .. "_3.png"). Ohne task_bake_raw/done.png zeichnet sich
// der Baustein aus Flaechen.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class BakeMechanic : IAtlasMechanic
{
    public string Name => "bake";
    const int Count = 4;
    const float FlyTime = 0.35f, SwitchTime = 0.6f, BakeTime = 2.4f, ZoneLo = 0.70f, ZoneHi = 0.94f, BurntPause = 0.9f;
    const float BarY = -1.6f, BarW = 4.4f, CutReach = 0.6f;
    static readonly Vector2 Board = new(-1.55f, 0.1f), TrayStart = new(2.05f, 0.1f), TrayBake = new(0f, 0.3f);
    static readonly Vector2[] SpotOff = { new(-0.72f, 0.55f), new(0.72f, 0.55f), new(-0.72f, -0.55f), new(0.72f, -0.55f) };
    static readonly Vector2[] SlotOff = { new(-0.55f, 0.48f), new(0.55f, 0.48f), new(-0.55f, -0.48f), new(0.55f, -0.48f) };
    static readonly Color RawC = new(0.93f, 0.85f, 0.66f), GoldC = new(0.85f, 0.58f, 0.25f), BurntC = new(0.3f, 0.21f, 0.17f);
    static readonly Color WarmTint = new(1f, 0.93f, 0.8f), HoleTint = new(0.5f, 0.4f, 0.27f, 0.9f);

    private bool _plain;
    private Transform _tray;
    private SpriteRenderer _glow, _cutter, _fill, _marker;
    private readonly List<SpriteRenderer> _boardParts = new();
    private readonly List<SpriteRenderer> _bar = new();
    private readonly SpriteRenderer[] _marks = new SpriteRenderer[Count];
    private readonly SpriteRenderer[] _cookies = new SpriteRenderer[Count];
    private readonly float[] _fly = new float[Count];
    private readonly bool[] _cut = new bool[Count];
    private readonly Sprite[] _raw = new Sprite[Count], _done = new Sprite[Count];
    private readonly string[] _rawFile = new string[Count];
    private TextMeshPro _msg;
    private InputScript _script;
    private int _cutCount, _errors;
    private float _switch = -1f, _heat, _burnt, _hint, _t;
    private bool _baking, _golden, _prevDown, _held;

    public int Errors => _errors;
    public bool Done { get; private set; }
    public float Progress => Done ? 1f : !_baking ? _cutCount / (float)Count * 0.5f : 0.5f + Mathf.Min(_heat, ZoneLo) / ZoneLo * 0.4f;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        _plain = !AtlasAssets.TaskArtExists("task_bake_raw.png") || !AtlasAssets.TaskArtExists("task_bake_done.png");
        _glow = MatchKit.Box(root, TrayBake, new Vector2(4.6f, 3.3f), new Color(1f, 0.45f, 0.1f, 0f), 1);

        if (AtlasAssets.TaskArtExists("task_bake_board.png")) _boardParts.Add(AtlasTaskKit.Sprite(root, "task_bake_board.png", 100f, Board, 2));
        else _boardParts.Add(MatchKit.Box(root, Board, new Vector2(3.3f, 2.6f), new Color(0.9f, 0.8f, 0.58f), 2));

        var group = new GameObject("tray") { layer = 5 };
        group.transform.SetParent(root, false);
        group.transform.localPosition = new Vector3(TrayStart.x, TrayStart.y, 0f);
        _tray = group.transform;
        if (AtlasAssets.TaskArtExists("task_bake_tray.png")) AtlasTaskKit.Sprite(_tray, "task_bake_tray.png", 100f, Vector2.zero, 2);
        else MatchKit.Box(_tray, Vector2.zero, new Vector2(2.5f, 2.3f), new Color(0.27f, 0.29f, 0.33f), 2);

        for (int i = 0; i < Count && !_plain; i++)
        {
            string raw = $"task_bake_raw_{i}.png", done = $"task_bake_done_{i}.png";
            _rawFile[i] = i > 0 && AtlasAssets.TaskArtExists(raw) ? raw : "task_bake_raw.png";
            _raw[i] = AtlasAssets.TaskSprite(_rawFile[i], 100f, new Vector2(0.5f, 0.5f));
            _done[i] = AtlasAssets.TaskSprite(i > 0 && AtlasAssets.TaskArtExists(done) ? done : "task_bake_done.png", 100f, new Vector2(0.5f, 0.5f));
        }
        for (int i = 0; i < Count; i++)
        {
            // Markierung im Teig: blass = hier ausstechen, nach dem Stich dunkel = Loch
            var m = Piece(root, Board + SpotOff[i], 3, i);
            m.color = _plain ? new Color(0.78f, 0.67f, 0.45f) : new Color(0.82f, 0.74f, 0.58f, 0.8f);
            _marks[i] = m;
            _boardParts.Add(m);
        }

        _bar.Add(MatchKit.Box(root, new Vector2(0f, BarY), new Vector2(BarW + 0.12f, 0.36f), new Color(0.08f, 0.07f, 0.07f, 0.9f), 6));
        _bar.Add(MatchKit.Box(root, new Vector2(-BarW / 2f + BarW * (ZoneLo + ZoneHi) / 2f, BarY), new Vector2(BarW * (ZoneHi - ZoneLo), 0.24f),
            new Color(0.35f, 0.8f, 0.4f), 7));
        _fill = MatchKit.Box(root, new Vector2(-BarW / 2f, BarY), new Vector2(0.01f, 0.1f), new Color(1f, 0.62f, 0.2f), 8);
        _marker = MatchKit.Box(root, new Vector2(-BarW / 2f, BarY), new Vector2(0.07f, 0.42f), Color.white, 9);
        _bar.Add(_fill);
        _bar.Add(_marker);
        foreach (var b in _bar) b.enabled = false;

        if (AtlasAssets.TaskArtExists("task_bake_cutter.png"))
            _cutter = AtlasTaskKit.Sprite(root, "task_bake_cutter.png", 100f, Vector2.zero, 10);
        _msg = MatchKit.Text(root, new Vector2(0f, 2.25f), "CUT OUT THE COOKIES", 2.2f, Color.white, 11);
    }

    /// <summary>Ein Stueck (Markierung, Loch oder Keks): die rohe Form, ohne Grafik ein Kreis.</summary>
    private SpriteRenderer Piece(Transform parent, Vector2 pos, int order, int i)
    {
        if (_plain) return MatchKit.Symbol(parent, pos, 2, 0.85f, RawC, order);
        return AtlasTaskKit.Sprite(parent, _rawFile[i], 100f, pos, order);
    }

    private void Paint(Color plain, Color tint, bool done)
    {
        for (int i = 0; i < Count; i++)
        {
            var c = _cookies[i];
            if (c == null) continue;
            if (_plain) { c.color = plain; continue; }
            c.sprite = done ? _done[i] : _raw[i];
            c.color = tint;
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        bool click = down && !_prevDown, released = !down && _prevDown;
        _prevDown = down;
        if (_cutter != null)
        {
            _cutter.enabled = !_baking && _switch < 0f && !Done;
            _cutter.transform.localPosition = new Vector3(mouse.x, mouse.y, _cutter.transform.localPosition.z);
        }

        // ---- Stuecke fliegen aufs Blech
        bool landed = true;
        for (int i = 0; i < Count; i++)
        {
            var c = _cookies[i];
            if (c == null || _fly[i] >= 1f) { if (c == null) landed = false; continue; }
            _fly[i] = Mathf.Min(1f, _fly[i] + dt / FlyTime);
            float k = Mathf.SmoothStep(0f, 1f, _fly[i]);
            var p = Vector2.Lerp(Board + SpotOff[i], TrayStart + SlotOff[i], k) + new Vector2(0f, Mathf.Sin(k * Mathf.PI) * 0.45f);
            c.transform.localPosition = new Vector3(p.x, p.y, c.transform.localPosition.z);
            if (_fly[i] < 1f) landed = false;
        }
        if (Done) return;

        if (!_baking && _switch < 0f)
        {
            // ---- Ausstechen
            if (click)
                for (int i = 0; i < Count; i++)
                {
                    if (_cut[i] || Vector2.Distance(mouse, Board + SpotOff[i]) > CutReach) continue;
                    _cut[i] = true;
                    _cutCount++;
                    _marks[i].color = _plain ? new Color(0.62f, 0.5f, 0.32f) : HoleTint;
                    _cookies[i] = Piece(_tray.parent, Board + SpotOff[i], 5, i);
                    break;
                }
            _msg.text = $"{AtlasTaskKit.T("CUT OUT THE COOKIES")}  {_cutCount}/{Count}";
            if (_cutCount == Count && landed)
            {
                _switch = 0f;
                foreach (var c in _cookies) c.transform.SetParent(_tray, true);
            }
            return;
        }

        if (!_baking)
        {
            // ---- Teig weg, Blech in die Mitte
            _switch = Mathf.Min(1f, _switch + dt / SwitchTime);
            float k = Mathf.SmoothStep(0f, 1f, _switch);
            foreach (var b in _boardParts) { var col = b.color; col.a = Mathf.Min(col.a, 1f - k); b.color = col; }
            var p = Vector2.Lerp(TrayStart, TrayBake, k);
            _tray.localPosition = new Vector3(p.x, p.y, 0f);
            _tray.localScale = Vector3.one * Mathf.Lerp(1f, 1.2f, k);
            _glow.color = new Color(1f, 0.45f, 0.1f, 0.08f * k);
            if (_switch >= 1f)
            {
                _baking = true;
                foreach (var b in _boardParts) b.enabled = false;
                foreach (var b in _bar) b.enabled = true;
                _msg.text = AtlasTaskKit.T("HOLD TO BAKE");
            }
            return;
        }

        // ---- Backen
        if (_burnt > 0f)
        {
            _burnt -= dt;
            if (_burnt <= 0f) { _heat = 0f; _golden = false; Paint(RawC, Color.white, false); _msg.text = AtlasTaskKit.T("HOLD TO BAKE"); }
            ShowHeat();
            return;
        }
        bool holding = down && MatchKit.In(mouse, TrayBake, new Vector2(1.9f, 1.6f));
        if (click && holding) _held = true;
        if (!down) { if (released && _held) Release(); _held = false; }
        if (_held && holding)
        {
            _heat += dt / BakeTime;
            if (_heat >= ZoneLo && !_golden) _golden = true;
            if (_heat > ZoneHi)
            {
                _errors++;
                _burnt = BurntPause;
                _held = false;
                Paint(BurntC, new Color(BurntC.r + 0.1f, BurntC.g + 0.1f, BurntC.b + 0.1f), true);
                _msg.text = AtlasTaskKit.T("BURNT! NEW BATCH");
                ShowHeat();
                return;
            }
            float k = Mathf.Clamp01(_heat / ZoneLo);
            if (_golden) Paint(GoldC, Color.white, true);
            else Paint(Color.Lerp(RawC, GoldC, k * 0.7f), Color.Lerp(Color.white, WarmTint, k), false);
            _msg.text = AtlasTaskKit.T(_golden ? "GOLDEN! LET GO" : "BAKING");
            _tray.localPosition = new Vector3(TrayBake.x + Mathf.Sin(_t * 41f) * 0.012f, TrayBake.y, 0f);
        }
        else if (_hint > 0f)
        {
            _hint -= dt;
            if (_hint <= 0f) _msg.text = AtlasTaskKit.T("HOLD TO BAKE");
        }
        ShowHeat();
    }

    private void Release()
    {
        if (_heat >= ZoneLo && _heat <= ZoneHi)
        {
            Done = true;
            Paint(GoldC, Color.white, true);
            _msg.text = AtlasTaskKit.T("FRESH FROM THE OVEN");
            _tray.localPosition = new Vector3(TrayBake.x, TrayBake.y, 0f);
            return;
        }
        if (_heat > 0f) { _hint = 1.2f; _msg.text = AtlasTaskKit.T("NOT GOLDEN YET"); }
    }

    private void ShowHeat()
    {
        float k = Mathf.Clamp01(_heat);
        float w = Mathf.Max(0.01f, BarW * k);
        _fill.transform.localPosition = new Vector3(-BarW / 2f + w / 2f, BarY, _fill.transform.localPosition.z);
        _fill.transform.localScale = new Vector3(w / 0.16f, 0.1f / 0.16f, 1f);
        _marker.transform.localPosition = new Vector3(-BarW / 2f + BarW * k, BarY, _marker.transform.localPosition.z);
        _glow.color = new Color(1f, 0.45f, 0.1f, 0.08f + 0.3f * k * (_held ? 1f : 0.5f));
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            foreach (var o in SpotOff) _script.Tap(Board + o);
            _script.Wait(TrayBake, FlyTime + SwitchTime + 0.4f).Hold(TrayBake, BakeTime * (ZoneLo + ZoneHi) / 2f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
