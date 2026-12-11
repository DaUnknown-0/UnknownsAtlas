// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "riskboard" (11.12.): Abgabe des Schneeberichts im Ski Patrol HQ. Links die Messkarte mit der Kerbe (Farbband =
// Gefahrenstufe), rechts die Lawinentafel mit vier Farbfeldern. Den Zeiger unter das Feld schieben, das zur Kerbe passt (er
// rastet am naechsten Feld ein), dann den Riegel nach rechts schieben, um die Tafel zu sichern. Falsches Feld: der Riegel
// springt zurueck, die Tafel wackelt (Fehler). Schritt 1 von "Log the Snow Report" (UploadData; Fabrik: "snowprobe" ab Schritt 1).
// Die Stufe kommt aus GbKit.SnowLevel (dieselbe wie an der Sonde).
// Bilder (ueber TaskArt): task_riskboard_board.png (Holztafel mit leerer Flaeche), task_riskboard_pointer.png (Zeigerpfeil nach
// oben), task_riskboard_bolt.png (Schiebriegel, Knauf rechts), task_riskboard_card.png (Messkarte, wie bei der Sonde).
// Farbfelder, Schiene, Fuehrungen und Schliessbuegel gezeichnet (gerundet mit Kontur). Feinschliff 11.12.: alles liegt innerhalb der
// hellen Tafelflaeche (Bild 350 x 290, Flaeche x 42..307, y 44..245 px = Welt x -0,48..2,17, y -0,85..1,16).

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GbRiskboardMechanic : IAtlasMechanic
{
    public string Name => "riskboard";
    static readonly Vector2 BoardC = new(0.85f, 0.15f), CardC = new(-2.25f, -0.1f);
    // Tafel 3,5 x 2,9 (Holzrahmen, helle Flaeche 2,65 x 2,0): Felder, Schiene und Riegel liegen innerhalb dieser Flaeche
    const float FieldY = 0.6f, RailY = -0.2f, BoltY = -0.58f, BoltOpen = 0.85f, BoltShut = 1.4f, KeeperX = 1.97f;
    static readonly float[] FieldX = { -0.055f, 0.545f, 1.145f, 1.745f };

    private Transform _board;
    private WmcPic _pointer, _bolt;
    private WmcPill _frame;
    private readonly WmcPill[] _fields = new WmcPill[4];
    private GbCard _card;
    private TextMeshPro _msg;
    private int _level, _at, _errors;
    private float _px, _bx = BoltOpen, _t, _shake, _hint, _doneAt;
    private bool _dragP, _dragB;
    public int Errors => _errors;
    public float Progress => Done ? 1f : (_at == _level ? 0.4f : 0f) + Mathf.InverseLerp(BoltOpen, BoltShut, _bx) * 0.5f;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "SET THE LEVEL FROM THE CARD");
        _level = GbKit.SnowLevel(ctx);
        _card = new GbCard(root, "task_riskboard_card.png", CardC, 2);
        _card.Punch(GbCard.DepthFor(_level, Random.Range(-0.12f, 0.12f)));

        _board = WmcKit.Group(root, "board", BoardC);
        WmcScene.Shadow(_board, new Vector2(0.1f, -0.12f), 3.4f, 2.8f, 1, 0.3f);
        WmcKit.Img(_board, "task_riskboard_board.png", Vector2.zero, 2, new Vector2(3.5f, 2.9f), new Color(0.55f, 0.38f, 0.22f));
        // weisser Rahmen um das gewaehlte Feld (die Felder bleiben vollfarbig, damit sie wie die Karte aussehen)
        _frame = WmcShapes.Pill(_board, Vector2.zero, new Vector2(0.64f, 0.78f), Color.white, 3, 0.12f);
        for (int i = 0; i < 4; i++)
            _fields[i] = WmcShapes.Pill(_board, new Vector2(FieldX[i] - BoardC.x, FieldY - BoardC.y), new Vector2(0.5f, 0.62f), GbKit.Danger[i], 4, 0.08f);
        // Schiene des Zeigers mit einer Raste unter jedem Feld
        float railL = FieldX[0] - 0.25f, railR = FieldX[3] + 0.25f;
        WmcShapes.Pill(_board, new Vector2((railL + railR) / 2f - BoardC.x, RailY - BoardC.y), new Vector2(railR - railL, 0.12f),
            new Color(0.42f, 0.33f, 0.24f), 3, 0.06f);
        for (int i = 0; i < 4; i++)
            WmcShapes.Pill(_board, new Vector2(FieldX[i] - BoardC.x, RailY - 0.13f - BoardC.y), new Vector2(0.06f, 0.14f), WmcShapes.Ink, 3, 0.03f, null, true);
        // Riegelbahn: Fuehrungsschiene, zwei Laschen ueber dem Riegel, Schliessbuegel rechts (in den der Riegel faehrt)
        WmcShapes.Pill(_board, new Vector2((BoltOpen - 0.6f + KeeperX) / 2f - BoardC.x, BoltY - BoardC.y), new Vector2(KeeperX - BoltOpen + 0.6f, 0.2f),
            new Color(0.3f, 0.31f, 0.35f), 4, 0.1f);
        foreach (float lx in new[] { 0.45f, 0.95f })
            WmcShapes.Pill(_board, new Vector2(lx - BoardC.x, BoltY - BoardC.y), new Vector2(0.14f, 0.46f), new Color(0.62f, 0.64f, 0.7f), 6, 0.06f);
        WmcShapes.Pill(_board, new Vector2(KeeperX - BoardC.x, BoltY - BoardC.y), new Vector2(0.18f, 0.5f), new Color(0.62f, 0.64f, 0.7f), 6, 0.07f);
        WmcShapes.Pill(_board, new Vector2(KeeperX - BoardC.x, BoltY - BoardC.y), new Vector2(0.07f, 0.24f), new Color(0.15f, 0.15f, 0.18f), 7, 0.03f, null, true);
        _at = (_level + 1 + Random.Range(0, 3)) % 4;
        _px = FieldX[_at];
        _pointer = WmcKit.Img(_board, "task_riskboard_pointer.png", Vector2.zero, 5, new Vector2(0.42f, 0.5f), new Color(0.15f, 0.15f, 0.18f));
        _bolt = WmcKit.Img(_board, "task_riskboard_bolt.png", Vector2.zero, 5, new Vector2(1.1f, 0.36f), new Color(0.6f, 0.62f, 0.66f));
        Place();
    }

    private void Place()
    {
        _pointer.Pos = new Vector2(_px - BoardC.x, RailY - BoardC.y);
        _bolt.Pos = new Vector2(_bx - BoardC.x, BoltY - BoardC.y);
        var s = WmcKit.Shake(_shake, _t, 0.08f);
        _board.localPosition = new Vector3(BoardC.x + s.x, BoardC.y + s.y, 0f);
        _frame.Pos = new Vector2(FieldX[_at] - BoardC.x, FieldY - BoardC.y);
        float pulse = Done ? Mathf.Abs(Mathf.Sin((_t - _doneAt) * 6f)) * Mathf.Clamp01(1.5f - (_t - _doneAt)) : 0f;
        _frame.P.Scale = 1f + 0.12f * pulse;
        _frame.Tint(Done ? new Color(0.6f, 1f, 0.6f, 1f) : Color.white);
    }

    // Griffe in Tafel-Koordinaten (die Tafel wackelt nur sichtbar)
    private Vector2 PointerGrip => new(_px, RailY);
    private Vector2 BoltGrip => new(_bx + 0.4f, BoltY);

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _shake = WmcKit.Decay(_shake, dt, 3f);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) GbKit.Say(_msg, "SET THE LEVEL FROM THE CARD"); }
        if (!Done)
        {
            if (pressed)
            {
                if (Vector2.Distance(mouse, BoltGrip) < 0.55f) _dragB = true;
                else if (Mathf.Abs(mouse.x - _px) < 0.5f && Mathf.Abs(mouse.y - RailY) < 0.55f) _dragP = true;
                else if (mouse.y > FieldY - 0.45f && mouse.y < FieldY + 0.45f)
                {
                    // Feld antippen schiebt den Zeiger dorthin
                    for (int i = 0; i < 4; i++) if (Mathf.Abs(mouse.x - FieldX[i]) < 0.35f) { _dragP = true; break; }
                }
            }
            if (_dragP)
            {
                if (down)
                {
                    _px = Mathf.Lerp(_px, Mathf.Clamp(mouse.x, FieldX[0] - 0.2f, FieldX[3] + 0.2f), Mathf.Min(1f, dt * 20f));
                    _at = Nearest(_px);
                }
                else { _dragP = false; GbKit.Sfx("click", 0.4f); }
            }
            else _px = Mathf.MoveTowards(_px, FieldX[_at], dt * 6f);

            if (_dragB)
            {
                if (down) _bx = Mathf.Clamp(mouse.x - 0.4f, BoltOpen, BoltShut);
                else
                {
                    _dragB = false;
                    if (_bx >= BoltShut - 0.15f)
                    {
                        if (_at == _level && !_dragP)
                        {
                            _bx = BoltShut; Done = true; _doneAt = _t;
                            GbKit.Sfx("pop", 0.55f);
                            GbKit.Say(_msg, "BOARD SECURED");
                        }
                        else
                        {
                            _errors++;
                            _shake = 1f;
                            GbKit.Sfx("spark", 0.5f);
                            GbKit.Say(_msg, "WRONG LEVEL, CHECK THE CARD");
                            _hint = 1.5f;
                        }
                    }
                }
            }
            if (!_dragB && !Done) _bx = Mathf.MoveTowards(_bx, BoltOpen, dt * 5f);
        }
        Place();
    }

    private static int Nearest(float x)
    {
        int best = 0;
        for (int i = 1; i < 4; i++) if (Mathf.Abs(x - FieldX[i]) < Mathf.Abs(x - FieldX[best])) best = i;
        return best;
    }

    // Selbstlauf: Zeiger unter das passende Feld ziehen, dann den Riegel zuschieben
    private InputScript _script;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            var p0 = PointerGrip;
            var p1 = new Vector2(FieldX[_level], RailY);
            var b0 = BoltGrip;
            var b1 = new Vector2(BoltShut + 0.6f, BoltY);
            _script = new InputScript().Wait(p0, 0.3f).Drag(p0, p1, 0.4f).Wait(p1, 0.3f).Drag(b0, b1, 0.35f).Wait(b1, 1.5f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
