// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "chop" (11.12.): drei Scheite am Holzstapel spalten. Die Axt schwingt ueber dem Hackklotz hin und her; ein Klick
// laesst sie niederfahren. Trifft sie die Zielmarke auf dem Scheit, fliegen zwei Haelften auseinander und das naechste Scheit
// kommt (die Axt schwingt dann etwas schneller). Daneben bleibt sie stecken (Fehler): die Axt fassen und mit einem Ruck nach oben
// herausziehen. Schritt am Holzstapel von "Stoke the Stoves" (FuelEngines; Fabrik: "chop" an geraden Schritten, "stoke" an
// ungeraden, wie "refuel").
// Bilder (ueber TaskArt): task_chop_stump.png (Hackklotz), task_chop_log.png (stehendes Scheit), task_chop_half.png (linke
// Haelfte eines gespaltenen Scheits, die rechte ist gespiegelt), task_chop_axe.png (Axt, Schneide unten, Stiel nach oben),
// task_chop_pile.png (Holzstapel). Zielmarke aus Flaechen. Feinschliff 11.12.: task_chop_scene.png (Holzplatz hinter der Lodge,
// Szene im Tafelrahmen), Zaehler als Holzschild mit drei kleinen Scheiten, Zielmarke als Kapsel mit Kontur.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GbChopMechanic : IAtlasMechanic
{
    public string Name => "chop";
    const int Logs = 3;
    // Scheit steht auf der Oberflaeche des Hackklotzes (Klotz 1,5 x 1,25, Oberflaeche etwa 0,1 unter der Bildkante)
    // HitHalf 0,28 (Pruefung 11.12., vorher 0,2): die Axt quert die Marke mit bis 6,4 E/s, das Fenster lag bei 60 bis 90 ms
    const float HitHalf = 0.28f, LogHalf = 0.42f, SwingAmp = 1.9f, SwingW = 2.4f, LogTop = 0.1f, StumpTop = -0.93f;
    static readonly Vector2 StumpC = new(-0.4f, -1.45f), PileC = new(2.35f, -0.95f);
    const float SwingX = -0.4f, SwingY = 0.75f, LogY = -0.425f;
    static readonly Color Mark = new(0.4f, 1f, 0.45f, 0.9f);

    private WmcPic _axe, _log, _halfL, _halfR;
    private WmcPill _zone;
    private readonly WmcPic[] _marks = new WmcPic[Logs];
    private TextMeshPro _msg;
    private WmcPuffs _chips;
    private int _split, _errors, _state;        // 0 schwingt, 1 faehrt nieder, 2 steckt fest, 3 kommt frei, 4 Scheit faellt
    private float _t, _phase, _stateT, _logX, _axeX, _axeY, _strikeY, _hint, _shake, _grabY, _grabT, _splitT = -1f;
    private bool _grab, _hit;
    private Vector2 _freeFrom;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _split / (float)Logs;
    public bool Done { get; private set; }

    private float Speed => SwingW * (1f + 0.2f * _split);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "CLICK TO SPLIT ON THE MARK");
        GbKit.Scene(root, "task_chop_scene.png");
        WmcKit.Img(root, "task_chop_pile.png", PileC, 1, new Vector2(1.6f, 1.9f), new Color(0.55f, 0.36f, 0.2f));
        WmcKit.Img(root, "task_chop_stump.png", StumpC, 2, new Vector2(1.5f, 1.25f), new Color(0.5f, 0.33f, 0.2f));
        _log = WmcKit.Img(root, "task_chop_log.png", new Vector2(0f, LogY), 3, new Vector2(0.85f, 1.05f), new Color(0.72f, 0.52f, 0.32f));
        _zone = WmcShapes.Pill(root, Vector2.zero, new Vector2(HitHalf * 2f, 0.1f), Mark, 4, 0.05f);
        _halfL = WmcKit.Img(root, "task_chop_half.png", Vector2.zero, 3, new Vector2(0.42f, 1.05f), new Color(0.72f, 0.52f, 0.32f));
        _halfR = WmcKit.Img(root, "task_chop_half.png", Vector2.zero, 3, new Vector2(0.42f, 1.05f), new Color(0.72f, 0.52f, 0.32f));
        _halfR.T.localScale = new Vector3(-1f, 1f, 1f);
        _halfL.On = _halfR.On = false;
        _axe = WmcKit.Img(root, "task_chop_axe.png", new Vector2(SwingX, SwingY), 6, new Vector2(0.65f, 1.2f), new Color(0.6f, 0.62f, 0.66f),
            new Vector2(0.5f, 0f));
        _chips = new WmcPuffs(root, 14, new Color(0.9f, 0.75f, 0.5f), 7) { Spread = 0.3f, Rise = 0.45f, Size = 0.12f, Rate = 0f };
        var marks = GbKit.Counter(root, new Vector2(-2.05f, 1.55f), Logs, 0.48f, "task_chop_log.png", new Vector2(0.85f, 1.05f),
            new Color(0.72f, 0.52f, 0.32f), 0.34f, 0f);
        for (int i = 0; i < Logs; i++) _marks[i] = marks[i];
        NewLog(false);
    }

    private void NewLog(bool drop)
    {
        _logX = StumpC.x + Random.Range(-0.35f, 0.35f);
        _log.On = true;
        _log.Pos = new Vector2(_logX, drop ? 1.5f : LogY);
        _state = drop ? 4 : 0;
        _stateT = 0f;
    }

    private void SwingPos()
    {
        float s = Mathf.Sin(_phase);
        _axeX = SwingX + SwingAmp * s;
        _axeY = SwingY + 0.1f * s * s;
        _axe.Angle = -Mathf.Cos(_phase) * 14f;
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _stateT += dt;
        _shake = WmcKit.Decay(_shake, dt, 3f);
        _chips.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done && _state != 2) GbKit.Say(_msg, "CLICK TO SPLIT ON THE MARK"); }
        TickHalves(dt);
        _zone.On = _log.T.gameObject.activeSelf && _state != 4 && !Done;
        if (_zone.P.T.gameObject.activeSelf) _zone.Pos = new Vector2(_logX, LogTop + 0.02f);

        switch (_state)
        {
            case 0:
                if (Done) { _axeY = Mathf.MoveTowards(_axeY, SwingY + 0.3f, dt); _axe.Angle = 0f; break; }
                _phase += dt * Speed;
                SwingPos();
                if (pressed)
                {
                    float off = Mathf.Abs(_axeX - _logX);
                    _hit = off <= HitHalf;
                    _strikeY = off <= LogHalf ? LogTop : Mathf.Abs(_axeX - StumpC.x) <= 0.7f ? StumpTop : -1.9f;
                    _state = 1; _stateT = 0f;
                    _freeFrom = new Vector2(_axeX, _axeY);
                }
                break;
            case 1:
            {
                float k = Mathf.Clamp01(_stateT / 0.08f);
                _axeY = Mathf.Lerp(_freeFrom.y, _strikeY, k);
                _axe.Angle = Mathf.Lerp(_axe.T.localEulerAngles.z > 180f ? _axe.T.localEulerAngles.z - 360f : _axe.T.localEulerAngles.z, 0f, k);
                if (k < 1f) break;
                GbKit.Sfx("thud", 0.6f);
                _shake = 0.6f;
                if (_hit)
                {
                    _split++;
                    GbKit.CountOn(_marks[_split - 1], 0.34f);
                    _chips.From = new Vector2(_logX, LogTop); _chips.Rate = 80f; _chips.Tick(0.12f); _chips.Rate = 0f;
                    _log.On = false;
                    _halfL.On = _halfR.On = true;
                    _halfL.Pos = new Vector2(_logX - 0.2f, LogY); _halfR.Pos = new Vector2(_logX + 0.2f, LogY);
                    _splitT = 0f;
                    GbKit.Sfx("pop", 0.4f);
                    if (_split >= Logs) { Done = true; GbKit.Say(_msg, "FIREWOOD READY"); }
                    _state = 3; _stateT = 0f;
                    _freeFrom = new Vector2(_axeX, _axeY);
                }
                else
                {
                    _errors++;
                    _state = 2; _stateT = 0f;
                    GbKit.Say(_msg, "STUCK! YANK IT UP");
                }
                break;
            }
            case 2:
            {
                // festgesteckt: fassen und schnell nach oben ziehen
                var grip = new Vector2(_axeX, _strikeY + 0.9f);
                if (pressed && Vector2.Distance(mouse, grip) < 0.9f) { _grab = true; _grabY = mouse.y; _grabT = 0f; }
                if (_grab && down)
                {
                    _grabT += dt;
                    float pull = mouse.y - _grabY;
                    _axeY = _strikeY + Mathf.Clamp(pull * 0.12f, 0f, 0.12f) + Mathf.Sin(_t * 60f) * 0.015f;
                    if (pull > 0.8f && _grabT < 0.5f)
                    {
                        _grab = false;
                        _state = 3; _stateT = 0f;
                        _freeFrom = new Vector2(_axeX, _axeY);
                        _chips.From = new Vector2(_axeX, _strikeY); _chips.Rate = 40f; _chips.Tick(0.1f); _chips.Rate = 0f;
                        GbKit.Sfx("click", 0.5f);
                        GbKit.Say(_msg, "CLICK TO SPLIT ON THE MARK");
                    }
                    else if (_grabT >= 0.5f && pull < 0.8f) { GbKit.Say(_msg, "FASTER! ONE HARD YANK"); _shake = 0.4f; }
                }
                else { _grab = false; _axeY = Mathf.MoveTowards(_axeY, _strikeY, dt * 2f); }
                break;
            }
            case 3:
            {
                // Axt hebt sich zurueck in den Schwung
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stateT / 0.3f));
                float s = Mathf.Sin(_phase);
                var to = new Vector2(SwingX + SwingAmp * s, SwingY + 0.1f * s * s);
                _axeX = Mathf.Lerp(_freeFrom.x, to.x, k);
                _axeY = Mathf.Lerp(_freeFrom.y, to.y, k);
                if (k >= 1f)
                {
                    if (Done) { _state = 0; break; }
                    if (_log.T.gameObject.activeSelf) { _state = 0; _stateT = 0f; }
                    else if (_stateT > 0.65f) NewLog(true);
                }
                break;
            }
            case 4:
            {
                // neues Scheit faellt auf den Klotz, die Axt schwingt schon weiter
                _phase += dt * Speed;
                SwingPos();
                float k = Mathf.Clamp01(_stateT / 0.25f);
                _log.Pos = new Vector2(_logX, Mathf.Lerp(1.5f, LogY, k * k));
                if (k >= 1f) { _state = 0; _stateT = 0f; GbKit.Sfx("thud", 0.3f); }
                break;
            }
        }
        var sh = WmcKit.Shake(_shake, _t, 0.05f);
        _axe.Pos = new Vector2(_axeX, _axeY) + sh;
    }

    private void TickHalves(float dt)
    {
        if (_splitT < 0f) return;
        _splitT += dt;
        float k = Mathf.Clamp01(_splitT / 0.5f);
        float y = LogY + Mathf.Sin(k * Mathf.PI) * 0.35f - k * 0.35f;
        _halfL.Pos = new Vector2(_logX - 0.2f - k * 0.9f, y);
        _halfR.Pos = new Vector2(_logX + 0.2f + k * 0.9f, y);
        _halfL.Angle = k * 70f;
        _halfR.Angle = -k * 70f;
        if (_splitT > 0.75f && !Done) { _halfL.On = _halfR.On = false; _splitT = -1f; }
    }

    // Selbstlauf: klicken, wenn die Axt gleich ueber der Marke steht; steckt sie fest, mit einem Ruck herausziehen
    private readonly GbSim _sim = new();
    private InputScript _yank;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _sim.Tick(dt);
        mouse = new Vector2(_axeX, _axeY + 0.5f);
        if (_state == 2)
        {
            var g = new Vector2(_axeX, _strikeY + 0.9f);
            _yank ??= new InputScript().Seg(g, g, 0.15f, false).Seg(g, g, 0.06f, true).Seg(g, g + new Vector2(0f, 1.3f), 0.15f, true)
                .Seg(g + new Vector2(0f, 1.3f), g + new Vector2(0f, 1.3f), 0.15f, false);
            _yank.Next(dt, out mouse, out down);
            return;
        }
        _yank = null;
        if (_state == 0 && !Done && _sim.Free)
        {
            float next = SwingX + SwingAmp * Mathf.Sin(_phase + Speed * 0.03f);
            if (Mathf.Abs(next - _logX) < 0.07f) _sim.Click();
        }
        down = _sim.Down;
    }

    public void Dispose() { }
}
