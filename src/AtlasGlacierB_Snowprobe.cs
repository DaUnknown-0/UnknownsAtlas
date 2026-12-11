// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "snowprobe" (11.12.): Messpunkt des Schneeberichts. Schnitt durch die Schneedecke; Maustaste halten drueckt die
// Lawinensonde hinein, sie sinkt, bis die Spitze auf den Grund stoesst (sichtbarer Ruck, dumpfer Schlag). Dann sofort loslassen:
// die Tiefe wird als Kerbe auf der Messkarte gestanzt. Zu lange gehalten verbiegt die Sonde (Fehler, sie wird herausgezogen,
// noch einmal). Loslassen vor dem Grund haelt sie nur an. Schritt 0 von "Log the Snow Report" (UploadData); die Gefahrenstufe
// (Farbband der Kerbe) kommt aus GbKit.SnowLevel, damit die Lawinentafel (GbRiskboardMechanic, Schritt 1) dieselbe sieht.
// Bilder (ueber TaskArt): task_snowprobe_grip.png (T-Griff der Sonde mit kurzem Stab), task_snowprobe_rock.png (Fels- und
// Erdkante, breit), task_snowprobe_flag.png (Markierungsstange mit Faehnchen), task_snowprobe_card.png (leere Messkarte, auch
// fuer die Tafel). Feinschliff 11.12.: task_snowprobe_snow.png (Schneeschnitt mit welliger Oberflaeche, Schichtlinien und Rahmen),
// task_snowprobe_ground.png (Erdkante mit Grasresten), task_snowprobe_rock.png (Fels im gleichen Rahmen, wird von unten bis zur
// Grundtiefe der Runde gezeigt), task_snowprobe_scene.png (Hang und Himmel dahinter). Stab und Spitze gezeichnet.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

/// <summary>Messkarte mit vier Farbbaendern (Gefahrenstufen) und einer gestanzten Kerbe fuer die Tiefe. Feinschliff 11.12.: das
/// Kartenbild (130 x 260 px, Aufhaengeloch oben, Lochspalte links gestrichelt) ist mit Pillow gezeichnet, damit die Baender genau
/// auf der Karte liegen; Baender, Loch und Kerbe sind gerundete Flaechen mit Kontur.</summary>
internal sealed class GbCard
{
    public const float DepthLo = 0.5f, DepthHi = 2.3f;            // Tiefenbereich der Karte (oben bis unten)
    public const float Band = (DepthHi - DepthLo) / 4f;           // ein Farbband je Gefahrenstufe
    const float BandX = 0.17f, BandW = 0.6f, HoleX = -0.36f;
    private readonly float _top, _bottom;
    private readonly WmcPill _notch, _hole;
    public readonly Transform T;

    /// <summary>Tiefe in der Mitte des Bandes einer Stufe (+/- Streuung bleibt im Band).</summary>
    public static float DepthFor(int level, float jitter) => DepthLo + Band * (level + 0.5f) + Mathf.Clamp(jitter, -0.12f, 0.12f);
    public static int LevelOf(float depth) => Mathf.Clamp(Mathf.FloorToInt((depth - DepthLo) / Band), 0, 3);

    public GbCard(Transform root, string file, Vector2 c, int order)
    {
        T = WmcKit.Group(root, "card", c);
        WmcScene.Shadow(T, new Vector2(0.08f, -0.1f), 1.32f, 2.6f, order - 1, 0.3f);
        WmcKit.Img(T, file, Vector2.zero, order, new Vector2(1.3f, 2.6f), new Color(0.95f, 0.93f, 0.85f));
        _top = 0.92f; _bottom = -1.12f;
        float bh = (_top - _bottom) / 4f;
        for (int i = 0; i < 4; i++)
            WmcShapes.Pill(T, new Vector2(BandX, _top - bh * (i + 0.5f)), new Vector2(BandW, bh - 0.06f), GbKit.Danger[i], order + 1, 0.07f);
        // Stanzloch in der Lochspalte und Kerbe quer durch das Band
        _notch = WmcShapes.Pill(T, Vector2.zero, new Vector2(0.98f, 0.07f), new Color(0.16f, 0.13f, 0.11f), order + 3, 0.035f, null, true);
        _hole = WmcShapes.Pill(T, Vector2.zero, new Vector2(0.24f, 0.17f), new Color(0.2f, 0.17f, 0.15f), order + 4, 0.085f);
        _hole.On = _notch.On = false;
    }

    public float YOf(float depth) => Mathf.Lerp(_top, _bottom, Mathf.InverseLerp(DepthLo, DepthHi, depth));

    public void Punch(float depth)
    {
        float y = YOf(depth);
        _hole.On = _notch.On = true;
        _hole.Pos = new Vector2(HoleX, y);
        _notch.Pos = new Vector2(0.02f, y);
    }
}

internal sealed class GbSnowprobeMechanic : IAtlasMechanic
{
    public string Name => "snowprobe";
    const float Surface = 0.6f, Sink = 1.0f, Window = 0.45f, ProbeX = -1.4f, SnowL = -3.0f, SnowR = 0.2f, Floor = -1.95f;
    const int CutPx = 255;                                       // Hoehe von Schnee- und Felsbild (Surface bis Floor)
    static readonly Vector2 CardC = new(2.1f, -0.15f);
    static readonly Color Rod = new(0.75f, 0.78f, 0.82f), Bent = new(0.95f, 0.35f, 0.3f);

    private WmcPic _grip;
    private WmcPill _rod;
    private SpriteRenderer _tip;
    private WmcFill _rock;
    private GbCard _card;
    private TextMeshPro _msg;
    private WmcPuffs _puff;
    private int _level, _errors, _state;         // 0 drueckt, 1 Grund erreicht (loslassen!), 2 verbogen, zieht heraus, 3 fertig
    private float _ground, _depth, _hitT, _t, _shake, _stateT, _hint;
    public int Errors => _errors;
    public float Progress => Done ? 1f : Mathf.Clamp01(_depth / Mathf.Max(0.1f, _ground)) * 0.9f;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "HOLD TO PROBE, RELEASE ON THE GROUND");
        _level = GbKit.SnowLevel(ctx);
        _ground = GbCard.DepthFor(_level, Random.Range(-0.12f, 0.12f));
        float gy = Surface - _ground;

        // Schnitt: Hang dahinter, Schneeschnitt (ein Bild von der Oberflaeche bis zum Boden), Fels von unten bis zum Grund dieser
        // Runde (Fuellbild, oben gerade abgeschnitten), darueber die Erdkante
        float w = SnowR - SnowL, cx = (SnowL + SnowR) / 2f;
        GbKit.Scene(root, "task_snowprobe_scene.png");
        WmcKit.Img(root, "task_snowprobe_snow.png", new Vector2(cx, Floor), 2, new Vector2(w, Surface - Floor), new Color(0.9f, 0.95f, 1f),
            new Vector2(0.5f, 0f));
        _rock = WmcFill.Make(root, "task_snowprobe_rock.png", new Vector2(cx, Floor), 3, 0, CutPx, w, new Color(0.4f, 0.36f, 0.34f));
        _rock.Tint(Color.white);
        _rock.Level(Mathf.Clamp01((gy - Floor) / (Surface - Floor)));
        WmcKit.Img(root, "task_snowprobe_ground.png", new Vector2(cx, gy), 4, new Vector2(w, 0.2f), new Color(0.36f, 0.28f, 0.22f));
        WmcKit.Img(root, "task_snowprobe_flag.png", new Vector2(SnowL + 0.45f, Surface), 3, new Vector2(0.55f, 1.0f), new Color(0.95f, 0.45f, 0.2f),
            new Vector2(0.5f, 0.05f));

        _rod = WmcShapes.Pill(root, new Vector2(ProbeX, Surface + 0.3f), new Vector2(0.09f, 1f), Rod, 6, 0.045f, new Vector2(0.5f, 1f));
        _tip = WmcShapes.Icon(root, Vector2.zero, 3, 0.24f, new Color(0.55f, 0.58f, 0.64f), 7);
        _tip.transform.localEulerAngles = new Vector3(0f, 0f, 180f);
        _grip = WmcKit.Img(root, "task_snowprobe_grip.png", Vector2.zero, 8, new Vector2(0.6f, 0.8f), new Color(0.95f, 0.75f, 0.15f),
            new Vector2(0.5f, 0.05f));
        _puff = new WmcPuffs(root, 10, new Color(1f, 1f, 1f, 0.8f), 9) { From = new Vector2(ProbeX, Surface), Spread = 0.2f, Rise = 0.25f, Size = 0.15f, Rate = 0f };
        _card = new GbCard(root, "task_snowprobe_card.png", CardC, 5);
        Place();
    }

    private void Place()
    {
        var s = WmcKit.Shake(_shake, _t, 0.05f);
        float tipY = Surface - _depth;
        // Griff bleibt unter der Ueberschrift (Oberkante hoechstens 1,9) und sinkt beim Druecken ein Stueck mit
        float gripY = Surface + 0.5f - 0.35f * Mathf.Clamp01(_depth / GbCard.DepthHi);
        _grip.Pos = new Vector2(ProbeX + s.x, gripY + s.y * 0.5f);
        _rod.Pos = new Vector2(ProbeX + s.x, gripY + 0.05f);
        _rod.SetSize(new Vector2(0.09f, Mathf.Max(0.1f, gripY + 0.05f - tipY - 0.14f)));
        float bend = _state == 2 ? Mathf.Clamp01(_stateT * 4f) * 14f : 0f;
        // Spitze sitzt am Stabende (auch wenn der Stab sich verbiegt und kippt)
        float len = gripY + 0.05f - tipY - 0.14f, a = bend * 0.5f * Mathf.Deg2Rad;
        var tip = new Vector2(ProbeX + s.x + Mathf.Sin(a) * len, gripY + 0.05f - Mathf.Cos(a) * len - 0.04f);
        _tip.transform.localPosition = new Vector3(tip.x, tip.y, _tip.transform.localPosition.z);
        _tip.transform.localEulerAngles = new Vector3(0f, 0f, 180f + bend * 0.5f);
        _grip.Angle = bend;
        _rod.P.T.localEulerAngles = new Vector3(0f, 0f, bend * 0.5f);
        _rod.Tint(_state == 2 ? Bent : Color.white);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _stateT += dt;
        _shake = WmcKit.Decay(_shake, dt, 4f);
        _puff.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) GbKit.Say(_msg, "HOLD TO PROBE, RELEASE ON THE GROUND"); }
        switch (_state)
        {
            case 0:
                if (down)
                {
                    if (_depth < 0.05f && _depth + Sink * dt >= 0.05f) { _puff.Rate = 40f; _puff.Tick(0.08f); _puff.Rate = 0f; }
                    _depth = Mathf.Min(_ground, _depth + Sink * dt);
                    if (_depth >= _ground)
                    {
                        // Grund: Ruck und dumpfer Schlag
                        _state = 1; _stateT = 0f; _hitT = 0f; _shake = 1f;
                        GbKit.Sfx("thud", 0.65f);
                    }
                }
                break;
            case 1:
                _hitT += dt;
                if (!down)
                {
                    _state = 3; Done = true;
                    _card.Punch(_ground);
                    _card.T.localScale = new Vector3(1.08f, 1.08f, 1f);
                    GbKit.Sfx("pop", 0.55f);
                    GbKit.Say(_msg, "DEPTH LOGGED");
                }
                else if (_hitT > Window)
                {
                    _errors++;
                    _state = 2; _stateT = 0f;
                    GbKit.Sfx("spark", 0.5f);
                    GbKit.Say(_msg, "BENT! TRY AGAIN");
                    _hint = 1.6f;
                }
                break;
            case 2:
                // verbogen: Sonde herausziehen, dann von vorn
                if (_stateT > 0.5f) _depth = Mathf.MoveTowards(_depth, 0f, dt * 4f);
                if (_stateT > 0.5f && _depth <= 0f && !down) { _state = 0; _stateT = 0f; }
                break;
            case 3:
                _card.T.localScale = Vector3.Lerp(_card.T.localScale, Vector3.one, dt * 8f);
                break;
        }
        Place();
    }

    // Selbstlauf: halten, bis die Sonde aufschlaegt, kurz danach loslassen
    private float _simGap;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = new Vector2(ProbeX, Surface + 0.6f);
        _simGap += dt;
        down = _simGap > 0.4f && !Done && (_state == 0 || (_state == 1 && _hitT < 0.12f));
    }

    public void Dispose() { }
}
