// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "handpump" (10.12.): Kanister an der Handpumpe fuellen. Den Griff fassen und nach unten ziehen, jeder volle Hub
// hebt den Fuellstand; losgelassen federt der Griff nach oben. Der erste Hub klemmt (eingefroren): der Griff ruckt nur ein
// Stueck, beim zweiten Ruck bricht das Eis. Mehrstufig wie "refuel": in der Fabrik gerade Schritte (Kanister), ungerade
// Schritte gehen an "funnel" (WmFunnelMechanic).
// Bilder (ueber TaskArt): task_handpump_pump.png (Pumpenkoerper, Auslauf rechts), task_handpump_handle.png (T-Griff mit
// Stange, Griff oben), task_handpump_can.png (Kanister), task_handpump_ice.png (Eiskruste). Feinschliff 11.12.:
// task_handpump_scene.png (Generatorraum); Schauglas (Messingrahmen, Glas, Fuellung, Teilstriche je Hub, Voll-Marke) und
// Strahl (Linie mit Kontur) sind im Code gezeichnete Formen.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmHandpumpMechanic : IAtlasMechanic
{
    public string Name => "handpump";
    const int Strokes = 6;
    const float Top = 1.55f, Bottom = 0.42f, StuckDrop = 0.16f;
    static readonly Vector2 PumpC = new(-1.35f, -0.25f), CanC = new(-1.04f, -1.25f), Spout = new(-0.75f, -0.22f);
    static readonly Vector2 Gauge = new(2.85f, -0.35f);
    const float GaugeH = 2.3f;
    static readonly Color Fuel = new(0.95f, 0.68f, 0.15f);

    private WmcPic _handle, _ice, _can;
    private WmcPill _fill;
    private WmcStream _gush;
    private TextMeshPro _msg;
    private WmcPuffs _shards, _breath;
    private float _y = Top, _level, _shown, _t, _shake, _gushT;
    private bool _grab, _armed = true;
    private int _frozen = 2;                     // 2 = Eis fest, 1 = einmal geruckt, 0 = frei
    private int _strokes;
    public float Progress => Done ? 1f : _shown;
    public bool Done { get; private set; }

    private float HandleX => PumpC.x;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_handpump_scene.png");
        WmcScene.Shadow(root, PumpC + new Vector2(0.05f, -0.98f), 1.3f, 0.22f, 1);
        WmcScene.Shadow(root, CanC + new Vector2(0.06f, -0.78f), 1.5f, 0.22f, 1);
        // Stange und Griff liegen hinter dem Pumpenkoerper (der Koerper verdeckt das untere Ende der Stange)
        _handle = WmcKit.Img(root, "task_handpump_handle.png", new Vector2(HandleX, Top), 2, new Vector2(1.1f, 0.22f),
            new Color(0.3f, 0.3f, 0.33f), new Vector2(0.5f, 0.88f));
        if (_handle.Plain) WmcKit.Flat(_handle.T, new Vector2(0f, -0.75f), new Vector2(0.1f, 1.5f), new Color(0.45f, 0.45f, 0.5f), 1);
        WmcKit.Img(root, "task_handpump_pump.png", PumpC, 3, new Vector2(1.3f, 2.0f), new Color(0.25f, 0.4f, 0.55f));
        _ice = WmcKit.Img(root, "task_handpump_ice.png", PumpC + new Vector2(0f, 0.72f), 4, new Vector2(1.0f, 0.4f), new Color(0.8f, 0.92f, 1f, 0.9f));
        _gush = new WmcStream(root, Fuel, 0.12f, 2, 5);
        _gush.On = false;
        _can = WmcKit.Img(root, "task_handpump_can.png", CanC, 5, new Vector2(1.5f, 1.6f), new Color(0.75f, 0.15f, 0.12f));
        // Schauglas rechts: Messingrahmen, dunkles Glas, Fuellung (waechst von unten), Teilstriche je Hub, Voll-Marke, Glanz
        WmcShapes.Pill(root, Gauge, new Vector2(0.66f, GaugeH + 0.36f), new Color(0.78f, 0.62f, 0.32f), 2, 0.2f);
        WmcShapes.Pill(root, Gauge, new Vector2(0.4f, GaugeH + 0.06f), new Color(0.14f, 0.16f, 0.19f), 3, 0.16f);
        _fill = WmcShapes.Pill(root, Gauge + new Vector2(0f, -GaugeH / 2f + 0.01f), new Vector2(0.3f, 0.01f), Fuel, 4, 0.12f, new Vector2(0.5f, 0f));
        _fill.On = false;
        for (int i = 1; i < Strokes; i++)
            WmcShapes.Pill(root, Gauge + new Vector2(0.27f, -GaugeH / 2f + GaugeH * i / Strokes), new Vector2(0.14f, 0.045f), new Color(0.3f, 0.22f, 0.12f), 3, 0.02f, null, true);
        WmcShapes.Pill(root, Gauge + new Vector2(0f, GaugeH / 2f - 0.02f), new Vector2(0.74f, 0.08f), new Color(0.45f, 0.92f, 0.5f), 5, 0.04f);
        WmcShapes.Pill(root, Gauge + new Vector2(-0.1f, 0f), new Vector2(0.05f, GaugeH - 0.3f), new Color(1f, 1f, 1f, 0.25f), 6, 0.025f, null, true);
        _shards = new WmcPuffs(root, 12, new Color(0.85f, 0.95f, 1f, 0.95f), 6) { From = PumpC + new Vector2(0f, 0.72f), Spread = 0.4f, Rise = 0.5f, Size = 0.14f, Rate = 0f };
        _breath = new WmcPuffs(root, 6, new Color(1f, 1f, 1f, 0.35f), 6) { From = CanC + new Vector2(0.2f, 0.85f), Spread = 0.2f, Rise = 0.5f, Size = 0.3f, Rate = 0f };
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "PUMP TO FILL THE CAN", 2.3f, Color.white, 30);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _shake = WmcKit.Decay(_shake, dt, 3f);
        _gushT = WmcKit.Decay(_gushT, dt, 2.2f);
        _shards.Tick(dt);
        _breath.Tick(dt);
        _shown = Mathf.MoveTowards(_shown, _level, dt * 1.2f);
        _fill.On = _shown > 0.01f;
        _fill.SetSize(new Vector2(0.3f, Mathf.Max(0.02f, _shown * GaugeH - 0.02f)));
        _gush.On = _gushT > 0f;
        if (_gushT > 0f)
        {
            _gush.Width(0.06f + _gushT * 0.08f);
            _gush.Arc(Spout, Spout + new Vector2(0.06f, -0.34f), 0.05f, 0.01f, _t);
        }
        _breath.Rate = _gushT > 0f ? 6f : 0f;
        if (Done)
        {
            _can.Pos = CanC + new Vector2(0f, Mathf.Abs(Mathf.Sin(_t * 9f)) * 0.05f * Mathf.Clamp01(1.2f - (_t - _doneAt)));
            _y = Mathf.MoveTowards(_y, Top, dt * 4f);
            ApplyHandle();
            return;
        }

        var grip = new Vector2(HandleX, _y);
        if (pressed && Vector2.Distance(mouse, grip) < 0.6f)
        {
            _grab = true;
            if (_frozen == 1)
            {
                // zweiter Ruck: das Eis bricht
                _frozen = 0;
                _ice.On = false;
                _shards.Rate = 90f; _shards.Tick(0.12f); _shards.Rate = 0f;   // Splitter auf einmal
                _msg.text = AtlasTaskKit.T("PUMP TO FILL THE CAN");
            }
        }
        if (!down)
        {
            if (_grab && _frozen == 2 && _y < Top - 0.02f)
            {
                _frozen = 1;
                _msg.text = AtlasTaskKit.T("FROZEN! PULL AGAIN");
            }
            _grab = false;
        }
        float lo = _frozen > 0 ? Top - StuckDrop : Bottom;
        if (_grab)
        {
            float want = Mathf.Clamp(mouse.y, lo, Top);
            _y = Mathf.MoveTowards(_y, want, dt * 14f);
            if (_frozen > 0 && mouse.y < lo - 0.2f) _shake = 1f;       // haengt fest: ruckelt
        }
        else _y = Mathf.MoveTowards(_y, Top, dt * 5f);                // Feder zieht hoch

        if (_y >= Top - 0.12f) _armed = true;
        if (_armed && _frozen == 0 && _y <= Bottom + 0.08f)
        {
            _armed = false;
            _strokes++;
            _level = Mathf.Min(1f, _strokes / (float)Strokes);
            _gushT = 1f;
            if (_strokes >= Strokes) { Done = true; _doneAt = _t; _msg.text = AtlasTaskKit.T("CAN IS FULL"); }
        }
        ApplyHandle();
    }

    private float _doneAt;

    private void ApplyHandle()
    {
        var s = WmcKit.Shake(_shake, _t, 0.06f);
        _handle.Pos = new Vector2(HandleX + s.x, _y);
        if (_ice.T.gameObject.activeSelf) _ice.Pos = PumpC + new Vector2(s.x * 0.5f, 0.72f);
    }

    // Selbstlauf: Griff fassen, nach unten ziehen, loslassen; der erste Zug haengt, der zweite bricht das Eis
    private InputScript _script;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript().Wait(new Vector2(HandleX, Top), 0.3f);
            for (int i = 0; i < Strokes + 2; i++)
                _script.Drag(new Vector2(HandleX, Top), new Vector2(HandleX, Bottom - 0.4f), 0.22f).Wait(new Vector2(HandleX, Top), 0.28f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
