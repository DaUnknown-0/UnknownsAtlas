// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "brakewheel" (Reset Reactor, Sabotage "Runaway Gondola", Glacier Gruppe A 11.12.). An jeder der beiden Stationen
// ein Notbrems-Handrad: Kreisbewegungen am Rad pumpen Bremsdruck auf, ohne Kurbeln faellt er. Zu viel Druck oeffnet das
// Ueberdruckventil (rot, zischt). Die Station gilt als gehalten, solange der Zeiger im gruenen Haltefeld steht: dann meldet
// sie sich wie der Baustein "alarm" an (ReactorSystemType.AddUserOp | Konsole), verlaesst er das Feld, nach kurzer
// Gnadenfrist wieder ab (RemoveUserOp). Die Zwei-Personen-Regel bleibt die des Spiels; das Minispiel schliesst, sobald der
// Reaktor repariert ist, egal von wem. Im Autotest mit Schritt ("brakewheel@0") gilt es nach 2,5 s Halten als geschafft.
// Bilder (TaskArt der Karte): task_brakewheel_wheel.png (Handrad, 260), task_brakewheel_gauge.png (Manometer mit leerem
// Zifferblatt, 180). Skala, Felder und Zeiger zeichnet der Baustein. Feinschliff 11.12.: task_brakewheel_scene.png (genietete
// Stahlwand, Szene im Tafelrahmen), Saeume der Bilder entfernt, Zeiger als Kapsel mit Kontur und Kappe, Lampe mit Fassung.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaBrakeWheelMechanic : IAtlasMechanic
{
    public string Name => "brakewheel";
    const float FLo = 0.55f, FHi = 0.82f, RedLo = 0.93f, PerTurn = 0.34f, Leak = 0.15f, Grace = 0.3f, FaceR = 0.6f;
    static readonly Vector2 WheelAt = new(-1.2f, -0.25f), GaugeAt = new(1.85f, 0.55f), StatusAt = new(1.85f, -0.75f);

    private Transform _wheel, _needle;
    private Rotary _rot;
    private SpriteRenderer _steam;
    private GaLamp _lamp;
    private TextMeshPro _msg, _status;
    private readonly GaBits _bits = new();
    private Transform _root;
    private int _console;
    private bool _engaged, _diag;
    private float _p = 0.12f, _grace, _held, _t, _simA, _hiss, _wheelAng;
    private string _statusShown = "";

    public float Progress => Done ? 1f : _engaged ? 0.5f + Mathf.Clamp01(_held / 2.5f) * 0.3f : Mathf.Clamp01(_p / FLo) * 0.45f;
    public bool Done { get; private set; }

    private ReactorSystemType Reactor => SabKit.Sys<ReactorSystemType>(SystemTypes.Reactor);
    private static float Ang(float p) => 225f - 270f * p;
    private bool InField => _p >= FLo && _p <= FHi;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        _console = ctx.ConsoleId;
        _diag = AtlasMinigame.DiagStep >= 0;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GbKit.Scene(root, "task_brakewheel_scene.png");
        WmcScene.Shadow(root, WheelAt + new Vector2(0.1f, -0.14f), 2.5f, 2.5f, 2, 0.35f);
        WmcScene.Shadow(root, GaugeAt + new Vector2(0.08f, -0.1f), 1.75f, 1.75f, 2, 0.35f);
        _wheel = GaKit.Pic(root, "task_brakewheel_wheel.png", WheelAt, 3, new Vector2(2.6f, 2.6f), new Color(0.8f, 0.22f, 0.18f)).transform;
        _rot = new Rotary(WheelAt, 0.25f, 1.6f);
        GaKit.Pic(root, "task_brakewheel_gauge.png", GaugeAt, 3, new Vector2(1.8f, 1.8f), new Color(0.92f, 0.9f, 0.84f));
        GaKit.Arc(root, GaugeAt, FaceR, Ang(0f), Ang(1f), new Color(0.25f, 0.22f, 0.2f, 0.7f), 0.03f, 4);
        GaKit.Arc(root, GaugeAt, FaceR - 0.05f, Ang(FLo), Ang(FHi), new Color(0.3f, 0.78f, 0.35f), 0.14f, 5);
        GaKit.Arc(root, GaugeAt, FaceR - 0.05f, Ang(RedLo), Ang(1f), new Color(0.88f, 0.22f, 0.18f), 0.14f, 5);
        for (int k = 0; k <= 10; k++)
        {
            var tick = MatchKit.Line(root, new Color(0.2f, 0.18f, 0.16f), k % 5 == 0 ? 0.04f : 0.022f, 6);
            MatchKit.Set(tick, 0, GaKit.Polar(GaugeAt, FaceR + 0.03f, Ang(k / 10f)), 6);
            MatchKit.Set(tick, 1, GaKit.Polar(GaugeAt, FaceR - (k % 5 == 0 ? 0.18f : 0.11f), Ang(k / 10f)), 6);
        }
        _needle = GaKit.Group(root, "needle", GaugeAt);
        MatchKit.SetZ(_needle, 7);
        WmcShapes.Pill(_needle, new Vector2(0f, -0.08f), new Vector2(0.09f, 0.6f), new Color(0.78f, 0.16f, 0.12f), 7, 0.045f, new Vector2(0.5f, 0f));
        GaShapes.Cap(root, GaugeAt, 0.22f, new Color(0.35f, 0.32f, 0.3f), 8);
        _steam = GaKit.Glow(root, GaugeAt + new Vector2(0.75f, 0.75f), 0.5f, new Color(1f, 1f, 1f, 0f), 9);
        _lamp = new GaLamp(root, GaugeAt + new Vector2(-0.95f, 0.75f), 0.3f, GaKit.LampOff, 6);
        _status = GaKit.Note(root, StatusAt, 2.0f, 8);
        _msg = GaKit.Head(root, "CRANK THE WHEEL: NEEDLE IN THE GREEN");
        Show();
    }

    private void SetEngaged(bool on)
    {
        if (on == _engaged) return;
        _engaged = on;
        if (_diag) return;                                             // Autotest ohne Sabotage: kein Netz
        SabKit.Send(SystemTypes.Reactor, (on ? ReactorSystemType.AddUserOp : ReactorSystemType.RemoveUserOp) | (_console & ReactorSystemType.ConsoleIdMask));
        if (AtlasMapShot.AutotestRun)
        {
            var r = Reactor;
            AtlasPlugin.Logger.LogInfo($"[Atlas/Task] brakewheel: {(on ? "holding" : "released")} console {_console}, reactor users {(r != null ? r.UserCount : -1)}, active {(r != null && r.IsActive)}");
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt);
        var r = Reactor;
        if (!Done && !_diag && r != null && !r.IsActive) { SetEngaged(false); Done = true; GaKit.Say(_msg, "THE GONDOLA HAS STOPPED"); }
        if (Done) { Show(); return; }

        _rot.Tick(mouse, down, pressed);
        if (_rot.Active && _rot.Delta != 0f)
        {
            _p += Mathf.Abs(_rot.Delta) / 360f * PerTurn;
            // Winkel verwaltet mitfuehren statt je Frame vom Transform zurueckzulesen (Pruefung 11.12.)
            _wheelAng = Mathf.Repeat(_wheelAng + _rot.Delta, 360f);
            GaKit.Rotate(_wheel, _wheelAng);
        }
        _p -= Leak * dt;
        if (_p >= RedLo)
        {
            // Ueberdruckventil: zischt und laesst ab
            _hiss = 0.4f;
            if (_p > 1f) _p = 1f;
            if (Random.value < dt * 20f) _bits.Burst(_root, GaugeAt + new Vector2(0.75f, 0.75f), 2, Color.white, 1.2f, 9, 0.06f, -1f);
        }
        _hiss = Mathf.Max(0f, _hiss - dt);
        _p = Mathf.Clamp01(_p);

        _grace = InField ? Grace : _grace - dt;
        SetEngaged(_grace > 0f);
        _held = _engaged ? _held + dt : 0f;
        if (_diag && _held > 2.5f) { Done = true; GaKit.Say(_msg, "BRAKE HOLDS"); Show(); return; }
        int users = r != null ? r.UserCount : 0;
        // Statuszeile nur bei Aenderung setzen (Pruefung 11.12.: sonst TMP-Neuaufbau je Frame, auch beim langen Warten)
        string status = _engaged ? AtlasTaskKit.T(users >= 2 || _diag ? "HOLDING..." : "WAITING FOR PARTNER") : "";
        if (status != _statusShown) { _statusShown = status; _status.text = status; }
        GaKit.Say(_msg, _p > FHi ? "TOO MUCH PRESSURE" : _engaged ? "KEEP THE BRAKE ON" : "CRANK THE WHEEL: NEEDLE IN THE GREEN");
        Show();
    }

    private void Show()
    {
        float shake = _hiss > 0f ? Mathf.Sin(_t * 60f) * 3f : 0f;
        GaKit.Rotate(_needle, Ang(_p) - 90f + shake);
        bool on = _engaged || Done;
        _lamp.Color = on ? (Mathf.Repeat(_t * 3f, 1f) < 0.6f ? GaKit.LampGo : new Color(0.3f, 0.7f, 0.35f))
                         : _p > FHi ? GaKit.LampBad : GaKit.LampOff;
        _steam.color = new Color(1f, 1f, 1f, _hiss > 0f ? 0.5f : 0f);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        // kurbeln, solange der Druck unter der Feldmitte liegt, sonst die Hand am Rad ruhen lassen
        if (_p < (FLo + FHi) / 2f) _simA -= 7f * dt;
        mouse = WheelAt + new Vector2(Mathf.Cos(_simA), Mathf.Sin(_simA)) * 0.95f;
        down = _t > 0.15f;
    }

    public void Dispose() => SetEngaged(false);
}
