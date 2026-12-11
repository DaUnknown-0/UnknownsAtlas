// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "siren" (Restore Oxy, Sabotage "Avalanche Warning", Glacier Gruppe A 11.12.). Handsirene: die Kurbel mit schnellen
// Kreisen drehen, der Tonbalken steigt mit dem Tempo und sinkt beim Nachlassen. Zwei Sekunden am Stueck oben im Warnfeld
// halten, dann wird der rote Warnflaggen-Hebel frei: umlegen, und diese Station ist erledigt
// (LifeSuppSystemType.AddUserOp | Konsole). Beide Stationen muessen erledigt sein, wie beim Baustein "climatefail"; das
// Minispiel schliesst auch, wenn die Station oder die Sabotage schon anders erledigt ist. Im Autotest mit Schritt
// ("siren@0") laeuft es ohne Netz.
// Feinschliff 11.12.: task_siren_scene.png (Hang mit Lawinenzaeunen, Szene im Tafelrahmen), Tonpegel als gerundete Anzeige
// mit Teilstrichen (GaBar), Hebelbahn als Schiene mit Kontur und gruener Endmarke, Achskappen und Lampe mit Fassung.
// Bilder (TaskArt der Karte): task_siren_body.png (Handsirene von der Seite, Trichter rechts, 240x180),
// task_siren_crank.png (Kurbelarm waagrecht, Drehpunkt links, Griff rechts, 130x48), task_siren_lever.png (Hebel mit roter
// Flagge, senkrecht, Drehpunkt unten, 70x170). Tonbalken und Schallbogen zeichnet der Baustein.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaSirenMechanic : IAtlasMechanic
{
    public string Name => "siren";
    // Full 600 (Pruefung 11.12., vorher 900): oben im Warnfeld ab 480 Grad je Sekunde, mit der Maus sicher zu halten
    const float Full = 600f, Top = 0.8f, HoldNeed = 2f, CrankLen = 0.95f, LeverLen = 1.55f, LeverDone = 70f;
    static readonly Vector2 BodyAt = new(-1.55f, 0.45f), Hub = new(-1.7f, 0.3f), Horn = new(-0.3f, 0.5f);
    static readonly Vector2 BarAt = new(0.55f, -0.15f), BarSize = new(0.42f, 3.1f), LeverPivot = new(2.75f, -1.45f);

    private Transform _crank, _lever;
    private Rotary _rot;
    private GaBar _bar;
    private readonly LineRenderer[] _waves = new LineRenderer[3];
    private SpriteRenderer _leverPic;
    private GaLamp _lamp;
    private TextMeshPro _msg;
    private int _console;
    private bool _live, _ready, _leverDrag;
    private float _speed, _level, _held, _t, _leverAng, _shake, _simA, _crankAng;
    private InputScript _leverScript;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress => Done ? 1f : _ready ? 0.8f + 0.2f * Mathf.Clamp01(_leverAng / LeverDone) : _level * 0.4f + _held / HoldNeed * 0.4f;

    private LifeSuppSystemType Sys => SabKit.Sys<LifeSuppSystemType>(SystemTypes.LifeSupp);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _console = ctx.ConsoleId;
        _live = AtlasMinigame.DiagStep < 0;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GbKit.Scene(root, "task_siren_scene.png");
        GaKit.Pic(root, "task_siren_body.png", BodyAt, 2, new Vector2(2.4f, 1.8f), new Color(0.85f, 0.2f, 0.18f));
        for (int i = 0; i < _waves.Length; i++) _waves[i] = GaKit.Arc(root, Horn, 0.25f + i * 0.2f, -45f, 45f, new Color(1f, 1f, 1f, 0f), 0.06f, 3, 16);
        _crank = GaKit.Pivot(root, "task_siren_crank.png", Hub, new Vector2(CrankLen * 0.5f, 0f), 5, new Vector2(CrankLen + 0.35f, 0.48f),
            new Color(0.35f, 0.35f, 0.4f));
        GaShapes.Cap(root, Hub, 0.26f, new Color(0.5f, 0.52f, 0.58f), 6);
        _rot = new Rotary(Hub, 0.2f, 1.7f);
        _bar = new GaBar(root, BarAt, BarSize, true, 3);
        _bar.Zone(Top, 1f, new Color(1f, 0.55f, 0.2f, 0.45f), 3);
        _bar.Mark(Top, Color.white, 6);
        _lamp = new GaLamp(root, BarAt + new Vector2(0f, BarSize.y / 2f + 0.3f), 0.3f, GaKit.LampOff, 6);
        // Warnflaggen-Hebel: Rastbogen und Hebel, gesperrt bis der Ton steht
        GaShapes.Track(root, LeverPivot, LeverLen * 0.85f, 90f, 90f + LeverDone + 8f, new Color(0.4f, 0.42f, 0.48f), 0.14f, 3);
        WmcShapes.Pill(root, GaKit.Polar(LeverPivot, LeverLen * 0.85f, 90f + LeverDone), new Vector2(0.2f, 0.2f), new Color(0.45f, 0.95f, 0.5f), 4, 0.1f);
        _lever = GaKit.Pivot(root, "task_siren_lever.png", LeverPivot, new Vector2(0f, LeverLen * 0.52f - 0.12f), 7, new Vector2(0.7f, LeverLen * 1.1f),
            new Color(0.85f, 0.2f, 0.18f));
        _leverPic = _lever.GetComponentInChildren<SpriteRenderer>();
        GaShapes.Cap(root, LeverPivot, 0.3f, new Color(0.5f, 0.52f, 0.58f), 8);
        _msg = GaKit.Head(root, "CRANK THE SIREN AS FAST AS YOU CAN");
        Show();
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _shake = Mathf.Max(0f, _shake - dt * 3f);
        var sys = Sys;
        if (!Done && _live && sys != null && (!sys.IsActive || sys.GetConsoleComplete(_console))) { Done = true; GaKit.Say(_msg, "WARNING SENT"); }
        if (Done)
        {
            _leverAng = Mathf.MoveTowards(_leverAng, LeverDone, dt * 300f);
            _level = Mathf.MoveTowards(_level, 0f, dt * 0.5f);
            Show();
            return;
        }

        // Kurbel: Tempo in Grad je Sekunde, geglaettet; der Ton folgt dem Tempo
        _rot.Tick(mouse, down && !_leverDrag, pressed && !_leverDrag && !NearLever(mouse));
        float inst = dt > 0f && _rot.Active ? Mathf.Abs(_rot.Delta) / dt : 0f;
        _speed = Mathf.Lerp(_speed, inst, Mathf.Clamp01(dt * 10f));
        // Winkel verwaltet mitfuehren statt je Frame vom Transform zurueckzulesen (Pruefung 11.12.)
        if (_rot.Active) { _crankAng = Mathf.Repeat(_crankAng + _rot.Delta, 360f); GaKit.Rotate(_crank, _crankAng); }
        float want = Mathf.Clamp01(_speed / Full);
        _level = want > _level ? Mathf.MoveTowards(_level, want, dt * 1.1f) : Mathf.MoveTowards(_level, want, dt * 0.45f);

        if (!_ready)
        {
            // ein kurzer Aussetzer unter der Marke baut die Haltezeit langsam ab, statt sie zu nullen (Pruefung 11.12.)
            _held = _level >= Top ? _held + dt : Mathf.Max(0f, _held - dt * 2f);
            GaKit.Say(_msg, _level >= Top ? "KEEP IT UP..." : "CRANK THE SIREN AS FAST AS YOU CAN");
            if (_held >= HoldNeed)
            {
                _ready = true;
                GaKit.Sfx("pop", 0.55f);
                GaKit.Say(_msg, "NOW PULL THE FLAG LEVER");
            }
        }

        if (pressed && NearLever(mouse))
        {
            if (_ready) _leverDrag = true;
            else { _shake = 1f; GaKit.Sfx("click", 0.4f); GaKit.Say(_msg, "THE SIREN FIRST"); }
        }
        if (_leverDrag && down)
        {
            _leverAng = Mathf.Clamp(GaKit.LeverAngle(LeverPivot, mouse), 0f, LeverDone);
            if (_leverAng >= LeverDone - 3f)
            {
                _leverAng = LeverDone;
                _leverDrag = false;
                Done = true;
                GaKit.Sfx("thud", 0.55f);
                if (_live) SabKit.Send(SystemTypes.LifeSupp, LifeSuppSystemType.AddUserOp | (_console & LifeSuppSystemType.ConsoleIdMask));
                GaKit.Say(_msg, "WARNING SENT");
            }
        }
        else
        {
            _leverDrag = false;
            _leverAng = Mathf.MoveTowards(_leverAng, 0f, dt * 300f);
        }
        Show();
    }

    private bool NearLever(Vector2 m) =>
        Vector2.Distance(m, GaKit.LeverTip(LeverPivot, LeverLen * 0.9f, _leverAng)) < 0.55f
        || Vector2.Distance(m, GaKit.LeverTip(LeverPivot, LeverLen * 0.5f, _leverAng)) < 0.35f;

    private void Show()
    {
        bool top = _level >= Top;
        _bar.Set(_level, _ready || Done ? GaKit.LampGo : top ? new Color(1f, 0.6f, 0.25f) : new Color(1f, 0.85f, 0.35f));
        _lamp.Color = _ready || Done ? GaKit.LampGo : top ? (Mathf.Repeat(_t * 4f, 1f) < 0.5f ? GaKit.LampNext : GaKit.LampOff) : GaKit.LampOff;
        for (int i = 0; i < _waves.Length; i++)
        {
            float a = Mathf.Clamp01(_level * 1.3f - i * 0.25f) * (0.55f + 0.45f * Mathf.Sin(_t * 14f - i * 1.3f));
            _waves[i].startColor = _waves[i].endColor = new Color(1f, 1f, 1f, a);
        }
        float shake = _shake > 0f ? Mathf.Sin(_t * 70f) * 4f * _shake : 0f;
        GaKit.Rotate(_lever, _leverAng + shake);
        if (_leverPic != null) _leverPic.color = _ready || Done ? Color.white : new Color(0.7f, 0.7f, 0.72f);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (!_ready)
        {
            _simA += 18f * dt;                                            // gut 2,8 Umdrehungen je Sekunde
            mouse = GaKit.Polar(Hub, 0.85f, _simA * Mathf.Rad2Deg);
            down = _t > 0.1f;
            return;
        }
        if (_leverScript == null)
        {
            var tip = GaKit.LeverTip(LeverPivot, LeverLen * 0.9f, 0f);
            _leverScript = new InputScript().Seg(tip, tip, 0.1f, false)
                .Arc(LeverPivot, LeverLen * 0.9f, 90f, LeverDone + 6f, 0.4f).Wait(LeverPivot, 1f);
        }
        _leverScript.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
