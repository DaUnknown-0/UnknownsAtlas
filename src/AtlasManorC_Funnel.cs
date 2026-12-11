// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "funnel" (10.12.): Kanister in den Trichter des Generators leeren. Maustaste halten und nach rechts ziehen kippt
// den Kanister; je staerker gekippt, desto weiter reicht der Strahl. Der Generator ruettelt und wandert dabei hin und her,
// die Neigung muss nachgefuehrt werden. Trifft der Strahl daneben, waechst eine Pfuetze (laengeres Danebengiessen zaehlt als
// Fehler). Schritt 2/4 von "Refuel" (Fabrik: "handpump" an ungeraden Schritten).
// Bilder (ueber TaskArt): task_funnel_can.png (Kanister, Ausguss rechts oben), task_funnel_generator.png (Generator),
// task_funnel_funnel.png (Trichter). Feinschliff 11.12.: task_funnel_scene.png (Generatorraum); Strahl (Linie mit Kontur,
// duenner werdend), Spritzer am Trichter, Pfuetze und Tankanzeige sind im Code gezeichnete Formen.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmFunnelMechanic : IAtlasMechanic
{
    public string Name => "funnel";
    const float FillRate = 0.3f, MinTilt = 28f, MaxTilt = 95f, HitHalf = 0.3f, MissGrace = 0.45f;
    static readonly Vector2 CanPivot = new(-2.15f, 0.15f), GenC = new(1.45f, -1.05f);
    const float FunnelDy = 1.0f;                    // Trichteroeffnung ueber der Generatormitte
    const float LandY = 0.22f;                      // Hoehe der Trichteroeffnung (Strahl endet dort)
    const float ArcLift = 0.42f;                    // Scheitel des Strahlbogens ueber der Linie Ausguss-Trichter
    static readonly Color Fuel = new(0.95f, 0.68f, 0.15f);

    private WmcPic _can, _gen, _funnel;
    private WmcPill _puddle, _puddleHi, _tank;
    private WmcStream _jet;
    private TextMeshPro _msg;
    private WmcPuffs _splash;
    private float _tilt, _level, _t, _miss, _red, _puddleK, _doneAt;
    private int _errors;
    private bool _missCounted;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _level;
    public bool Done { get; private set; }

    /// <summary>Generator wandert und ruettelt (Versatz zur Ruhelage).</summary>
    private Vector2 GenShake(float t) => Done
        ? new Vector2(Mathf.Sin(t * 50f) * 0.015f, 0f)
        : new Vector2(0.55f * Mathf.Sin(t * 1.25f) + 0.16f * Mathf.Sin(t * 3.9f + 1f), 0.03f * Mathf.Sin(t * 41f));

    private float FunnelX(float t) => GenC.x + GenShake(t).x;

    /// <summary>Auftreffpunkt des Strahls auf Trichterhoehe aus der Neigung (linear, damit man es fuehlen kann).</summary>
    private static float LandX(float tilt) => -1.1f + (tilt - MinTilt) / (MaxTilt - MinTilt) * 4.0f;
    private static float TiltFor(float x) => MinTilt + (x + 1.1f) / 4.0f * (MaxTilt - MinTilt);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_funnel_scene.png");
        _puddle = WmcShapes.Pill(root, new Vector2(0.3f, -1.88f), new Vector2(0.02f, 0.18f), new Color(0.7f, 0.46f, 0.08f, 0.85f), 2, 0.09f, null, true);
        _puddleHi = WmcShapes.Pill(root, new Vector2(0.22f, -1.86f), new Vector2(0.02f, 0.07f), new Color(1f, 0.85f, 0.45f, 0.7f), 2, 0.035f, null, true);
        _puddle.On = false; _puddleHi.On = false;
        WmcScene.Shadow(root, GenC + new Vector2(0.05f, -0.75f), 2.0f, 0.24f, 1);
        _gen = WmcKit.Img(root, "task_funnel_generator.png", GenC, 2, new Vector2(2.0f, 1.55f), new Color(0.2f, 0.45f, 0.3f));
        _funnel = WmcKit.Img(root, "task_funnel_funnel.png", GenC + new Vector2(0f, FunnelDy), 3, new Vector2(0.75f, 0.6f), new Color(0.6f, 0.6f, 0.65f));
        // Tankanzeige auf dem Generator
        WmcShapes.Pill(_gen.T, new Vector2(-0.2f, -0.2f), new Vector2(1.04f, 0.24f), new Color(0.16f, 0.17f, 0.19f), 4, 0.12f);
        _tank = WmcShapes.Pill(_gen.T, new Vector2(-0.65f, -0.2f), new Vector2(0.02f, 0.12f), Fuel, 5, 0.06f, new Vector2(0f, 0.5f));
        _tank.On = false;
        _can = WmcKit.Img(root, "task_funnel_can.png", CanPivot, 6, new Vector2(1.3f, 1.45f), new Color(0.75f, 0.15f, 0.12f), new Vector2(0.3f, 0.2f));
        _jet = new WmcStream(root, Fuel, 0.11f, 4, 8);
        _jet.On = false;
        _splash = new WmcPuffs(root, 8, new Color(Fuel.r, Fuel.g, Fuel.b, 0.9f), 7) { Spread = 0.12f, Rise = 0.35f, Size = 0.12f, Rate = 0f };
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "HOLD AND TILT INTO THE FUNNEL", 2.3f, Color.white, 30);
    }

    /// <summary>Ausguss des Kanisters: rechts oben am Bild, mit dem Kanister gedreht (im Uhrzeigersinn = negative Winkel).</summary>
    private Vector2 SpoutPos()
    {
        var local = new Vector2(0.58f, 1.07f);
        float a = -_tilt * Mathf.Deg2Rad;
        return CanPivot + new Vector2(local.x * Mathf.Cos(a) - local.y * Mathf.Sin(a), local.x * Mathf.Sin(a) + local.y * Mathf.Cos(a));
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _red = WmcKit.Decay(_red, dt, 2.5f);
        _splash.Tick(dt);
        var gs = GenShake(_t);
        _gen.Pos = GenC + gs;
        _funnel.Pos = GenC + new Vector2(gs.x, FunnelDy + gs.y);
        _tank.On = _level > 0.01f;
        _tank.SetSize(new Vector2(Mathf.Max(0.02f, Mathf.Clamp01(_level) * 0.9f), 0.12f));
        _puddle.On = _puddleHi.On = _puddleK > 0.005f;
        _puddle.SetSize(new Vector2(Mathf.Max(0.02f, _puddleK * 2.4f), 0.18f));
        _puddleHi.SetSize(new Vector2(Mathf.Max(0.02f, _puddleK * 1.2f), 0.06f));
        _puddle.Tint(new Color(1f, 1f - _red * 0.4f, 1f, 1f));

        float want = 0f;
        if (!Done && down) want = Mathf.Clamp(MinTilt - 8f + (mouse.x - CanPivot.x) / 4.6f * (MaxTilt - MinTilt + 16f), 0f, MaxTilt);
        _tilt = Mathf.MoveTowards(_tilt, want, dt * 220f);
        _can.Angle = -_tilt;

        bool pouring = !Done && _tilt >= MinTilt;
        _jet.On = pouring;
        _splash.Rate = 0f;
        if (!pouring) { _miss = 0f; _missCounted = false; return; }

        float lx = LandX(_tilt);
        bool hit = Mathf.Abs(lx - FunnelX(_t)) <= HitHalf;
        var sp = SpoutPos();
        // Wurfbogen vom Ausguss zum Auftreffpunkt (bei Fehlwurf bis zum Boden): steigt erst etwas, faellt dann von oben in den
        // Trichter; der Scheitel liegt ArcLift ueber der Verbindungslinie, leicht flackernd
        float endY = hit ? LandY + gs.y : -1.95f;
        var end = new Vector2(lx + (hit ? 0f : (lx - sp.x) * 0.25f), endY);
        float lift = ArcLift * (1f + 0.04f * Mathf.Sin(_t * 23f));
        for (int i = 0; i < 8; i++)
        {
            float k = i / 7f;
            var p = new Vector2(Mathf.Lerp(sp.x, end.x, k), Mathf.Lerp(sp.y, end.y, k) + lift * 4f * k * (1f - k));
            _jet.Point(i, p);
        }
        _splash.From = end;
        _splash.Rate = hit ? 22f : 14f;
        if (hit)
        {
            _miss = 0f; _missCounted = false;
            _level += FillRate * dt;
            if (_level >= 1f)
            {
                _level = 1f; Done = true; _doneAt = _t;
                _jet.On = false;
                _msg.text = AtlasTaskKit.T("TANK IS FULL");
            }
        }
        else
        {
            _miss += dt;
            _puddleK = Mathf.Min(1f, _puddleK + dt * 0.25f);
            if (_miss > MissGrace && !_missCounted) { _missCounted = true; _errors++; _red = 1f; _msg.text = AtlasTaskKit.T("MISSED THE FUNNEL"); _hint = 1.2f; }
        }
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) _msg.text = AtlasTaskKit.T("HOLD AND TILT INTO THE FUNNEL"); }
    }

    private float _hint;

    // Selbstlauf: halten und die Maus so fuehren, dass der Strahl dem Trichter folgt (ein Stueck voraus, wie ein Spieler)
    private float _st;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _st += dt;
        float tilt = TiltFor(FunnelX(_t + 0.08f));
        float mx = CanPivot.x + (tilt - MinTilt + 8f) / (MaxTilt - MinTilt + 16f) * 4.6f;
        mouse = new Vector2(mx, 0f);
        down = _st > 0.4f;
    }

    public void Dispose() { }
}
