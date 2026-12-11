// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "skipass" (Swipe Card, Glacier Gruppe A 11.12.). Den Pass an das Lesegeraet halten: ein Licht laeuft die
// Leiste entlang, erst wenn es am Ende gruen aufleuchtet, darf der Pass weg (Zeitfenster). Zu frueh weggenommen oder zu
// lange gehalten: rotes Licht, noch einmal. Danach den Arm des Drehkreuzes mit einem Zug nach unten durchdruecken;
// losgelassen vor dem Anschlag federt er zurueck.
// Bilder (TaskArt der Karte): task_skipass_reader.png (Lesegeraet, 160x130), task_skipass_card.png (Pass, 120x80),
// task_skipass_post.png (Drehkreuz-Saeule, 120x170), task_skipass_arm.png (Arm waagrecht, Drehpunkt rechts, 200x32).
// Die Lichtleiste zeichnet der Baustein. Feinschliff 11.12.: task_skipass_scene.png (Talstation, Szene im Tafelrahmen), Ablage fuer
// den Pass, Traeger zwischen Leser und Saeule, Leiste als Gehaeuse mit runden LEDs, Lampe mit Fassung.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaSkiPassMechanic : IAtlasMechanic
{
    public string Name => "skipass";
    const int Leds = 8;
    const float Sweep = 1.1f, Window = 0.6f, ArmLen = 1.75f, ArmDone = 262f;
    static readonly Vector2 ReaderAt = new(1.55f, 0.75f), ReaderHalf = new(0.85f, 0.7f), CardHome = new(-2.2f, -0.75f);
    static readonly Vector2 PostAt = new(1.75f, -1.05f), ArmPivot = new(1.45f, -0.55f);
    static readonly Vector2 LedC = new(1.55f, 0.32f);
    const float LedDx = 0.15f;

    private Transform _root, _card, _arm;
    private readonly SpriteRenderer[] _led = new SpriteRenderer[Leds];
    private GaLamp _lamp;
    private TextMeshPro _msg;
    private InputScript _script;
    private bool _drag, _onReader, _valid, _armDrag, _lift;
    private float _read = -1f, _red, _green, _t, _arm0 = 180f, _armAng = 180f, _back, _shake;
    private Vector2 _grab;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress => Done ? 1f : _valid ? 0.5f + 0.5f * Mathf.InverseLerp(180f, ArmDone, _armAng)
                                               : _read >= 0f ? 0.4f * Mathf.Clamp01(_read / Sweep) : 0f;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GbKit.Scene(root, "task_skipass_scene.png");
        // Ablage, auf der der Pass liegt (zwei Konsolen darunter)
        WmcScene.Shadow(root, CardHome + new Vector2(0.06f, -0.55f), 1.6f, 0.16f, 1, 0.3f);
        foreach (float bx in new[] { -0.55f, 0.55f })
            WmcShapes.Pill(root, CardHome + new Vector2(bx, -0.66f), new Vector2(0.12f, 0.34f), new Color(0.4f, 0.27f, 0.17f), 2, 0.05f);
        WmcShapes.Pill(root, CardHome + new Vector2(0f, -0.48f), new Vector2(1.6f, 0.17f), new Color(0.66f, 0.45f, 0.27f), 3, 0.06f);
        // Traeger zwischen Leser und Drehkreuz-Saeule
        WmcShapes.Pill(root, new Vector2(ReaderAt.x, (ReaderAt.y + PostAt.y) / 2f + 0.2f), new Vector2(0.22f, ReaderAt.y - PostAt.y - 0.2f),
            new Color(0.5f, 0.54f, 0.6f), 1, 0.09f);
        GaKit.Pic(root, "task_skipass_post.png", PostAt, 2, new Vector2(1.2f, 1.7f), new Color(0.55f, 0.6f, 0.66f));
        GaKit.Pic(root, "task_skipass_reader.png", ReaderAt, 3, new Vector2(1.6f, 1.3f), new Color(0.3f, 0.34f, 0.4f));
        // Lichtleiste unter dem Schirm des Lesers: Gehaeuse mit Kontur, runde LEDs
        WmcShapes.Pill(root, LedC, new Vector2(LedDx * Leds + 0.16f, 0.25f), new Color(0.16f, 0.17f, 0.2f), 4, 0.1f);
        for (int i = 0; i < Leds; i++)
            _led[i] = WmcShapes.Icon(root, LedC + new Vector2((i - (Leds - 1) / 2f) * LedDx, 0f), 2, 0.16f, GaKit.LampOff, 5);
        _lamp = new GaLamp(root, ReaderAt + new Vector2(0f, 0.25f), 0.36f, GaKit.LampOff, 5);
        _arm = GaKit.Pivot(root, "task_skipass_arm.png", ArmPivot, new Vector2(-0.77f, 0f), 6, new Vector2(ArmLen + 0.1f, 0.3f),
            new Color(0.75f, 0.78f, 0.82f));
        GaShapes.Cap(root, ArmPivot, 0.36f, new Color(0.62f, 0.65f, 0.7f), 7);
        _card = GaKit.Pic(root, "task_skipass_card.png", CardHome, 10, new Vector2(1.2f, 0.8f), new Color(0.3f, 0.6f, 0.95f)).transform;
        _msg = GaKit.Head(root, "HOLD YOUR PASS TO THE READER");
        ShowArm();
    }

    private void ShowArm()
    {
        float shake = _shake > 0f ? Mathf.Sin(_t * 70f) * 4f * _shake : 0f;
        GaKit.Rotate(_arm, _armAng - 180f + shake);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _red = Mathf.Max(0f, _red - dt * 1.6f);
        _green = Mathf.Max(0f, _green - dt);
        _shake = Mathf.Max(0f, _shake - dt * 3f);
        if (!_valid) TickCard(dt, mouse, down, pressed);
        else TickArm(dt, mouse, down, pressed);
        ShowLeds();
        ShowArm();
    }

    private void TickCard(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (_back > 0f)
        {
            // Pass gleitet zurueck in die Hand
            _back = Mathf.Max(0f, _back - dt / 0.25f);
            GaKit.Move(_card, Vector2.Lerp(CardHome, _grab, _back));
            return;
        }
        if (!down) _lift = false;
        if (pressed && !_lift && MatchKit.In(mouse, (Vector2)_card.localPosition, new Vector2(0.65f, 0.45f))) _drag = true;
        if (pressed && !_drag && MatchKit.In(mouse, ArmPivot + new Vector2(-ArmLen / 2f, 0f), new Vector2(ArmLen / 2f, 0.3f)))
        {
            _shake = 1f;
            GaKit.Sfx("click", 0.4f);
            GaKit.Say(_msg, "VALIDATE YOUR PASS FIRST");
        }
        if (!_drag) return;
        bool at = MatchKit.In(mouse, ReaderAt, ReaderHalf);
        GaKit.Move(_card, at ? ReaderAt + new Vector2(0f, -0.05f) : mouse);
        if (at && down)
        {
            if (!_onReader) { _onReader = true; _read = 0f; GaKit.Sfx("click", 0.4f); GaKit.Say(_msg, "HOLD IT... TAKE IT AWAY ON GREEN"); }
            else _read += dt;
            if (_read > Sweep + Window)
            {
                Fail("TOO LATE, TRY AGAIN");
                _lift = true;                                           // erst loslassen, dann neu greifen
            }
            return;
        }
        if (_onReader)
        {
            // Pass vom Leser genommen (losgelassen oder weggezogen)
            if (_read >= Sweep) Pass();
            else Fail("TOO EARLY, TRY AGAIN");
            return;
        }
        if (!down) { _drag = false; _grab = mouse; _back = 1f; }
    }

    private void Fail(string why)
    {
        Errors++;
        _red = 1f;
        _onReader = false;
        _drag = false;
        _read = -1f;
        _grab = (Vector2)_card.localPosition;
        _back = 1f;
        GaKit.Sfx("spark", 0.45f);
        GaKit.Say(_msg, why);
    }

    private void Pass()
    {
        _valid = true;
        _onReader = false;
        _drag = false;
        _green = 99f;
        _grab = (Vector2)_card.localPosition;
        GaKit.Move(_card, CardHome);
        GaKit.Sfx("pop", 0.55f);
        GaKit.Say(_msg, "PUSH THE TURNSTILE THROUGH");
    }

    private void TickArm(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (Done)
        {
            _armAng = Mathf.MoveTowards(_armAng, 270f, dt * 300f);
            return;
        }
        var tip = GaKit.Polar(ArmPivot, ArmLen * 0.75f, _armAng);
        if (pressed && (Vector2.Distance(mouse, tip) < 0.6f || MatchKit.In(mouse, ArmPivot + new Vector2(-ArmLen / 2f, 0f), new Vector2(ArmLen / 2f, 0.3f))))
        {
            _armDrag = true;
            _arm0 = _armAng;
        }
        if (_armDrag && down)
        {
            var d = mouse - ArmPivot;
            float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            if (a < 0f) a += 360f;
            // nur nach unten durchdruecken (180 .. 270 Grad), nie zurueck nach oben
            _armAng = Mathf.Clamp(a, 180f, 275f);
            if (_armAng >= ArmDone)
            {
                _armDrag = false;
                Done = true;
                GaKit.Sfx("thud", 0.6f);
                GaKit.Say(_msg, "ENJOY THE SLOPES");
            }
            return;
        }
        _armDrag = false;
        // losgelassen vor dem Anschlag: Feder zieht den Arm zurueck
        if (_armAng > 180f)
        {
            bool was = _armAng > 200f;
            _armAng = Mathf.MoveTowards(_armAng, 180f, dt * 400f);
            if (was && _armAng <= 200f) GaKit.Sfx("click", 0.4f);
        }
    }

    private void ShowLeds()
    {
        int lit = _onReader ? Mathf.Clamp(Mathf.FloorToInt(_read / Sweep * Leds), 0, Leds - 1) : -1;
        bool green = _onReader && _read >= Sweep;
        for (int i = 0; i < Leds; i++)
        {
            Color c = GaKit.LampOff;
            if (_red > 0f) c = Color.Lerp(GaKit.LampOff, GaKit.LampBad, _red);
            else if (_valid || green) c = GaKit.LampGo;
            else if (i == lit) c = new Color(0.55f, 0.85f, 1f);
            else if (i < lit) c = new Color(0.25f, 0.4f, 0.55f);
            _led[i].color = c;
        }
        _lamp.Color = _red > 0f ? Color.Lerp(GaKit.LampOff, GaKit.LampBad, _red)
                    : _valid || green ? GaKit.LampGo : _onReader ? new Color(0.4f, 0.6f, 0.9f) : GaKit.LampOff;
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            var reader = ReaderAt + new Vector2(0f, -0.05f);
            _script = new InputScript()
                .Seg(CardHome, CardHome, 0.08f, false).Seg(CardHome, CardHome, 0.06f, true)
                .Seg(CardHome, reader, 0.35f, true).Seg(reader, reader, Sweep + 0.25f, true).Seg(reader, reader, 0.3f, false)
                .Arc(ArmPivot, ArmLen * 0.75f, 180f, 88f, 0.45f).Wait(ArmPivot, 1f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
