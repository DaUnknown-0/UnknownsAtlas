// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "stoke" (11.12.): den Ofen nachlegen. Die Ofentuer am Griff aufziehen (sie schwenkt um ihre rechte Angel), zwei
// Scheite aus dem Korb in die Feueroeffnung schieben, die Tuer wieder zuschieben: die Flamme lodert auf. Ein Scheit, das nicht in
// der offenen Feueroeffnung landet, rutscht in den Korb zurueck. Schritt am Ofen von "Stoke the Stoves" (FuelEngines; Fabrik:
// "chop" an ungeraden Schritten).
// Bilder (ueber TaskArt): task_stoke_stove.png (gusseiserner Ofen, Feueroeffnung vorn, ohne Tuer), task_stoke_door.png
// (Ofentuer mit Griff links und Sichtfenster), task_stoke_log.png (liegendes Scheit), task_stoke_basket.png (Holzkorb),
// task_stoke_fire.png (Flammen). Feinschliff 11.12.: der Feuerraum ist die dunkle Oeffnung im Ofenbild (x -1,27..-0,1, y -1,2..-0,37),
// task_stoke_embers.png (Glutbett mit Kontur, Pillow) liegt auf ihrem Boden; task_stoke_scene.png (Steinwand der Stube).

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GbStokeMechanic : IAtlasMechanic
{
    public string Name => "stoke";
    const float OpenAt = 0.8f, DoorW = 1.45f;
    static readonly Vector2 StoveC = new(-0.7f, -0.5f), MouthC = new(-0.63f, -0.82f), MouthSize = new(1.25f, 1.0f);
    static readonly Vector2 BasketC = new(2.25f, -1.45f);
    static readonly Vector2[] LogHome = { new(1.95f, -1.05f), new(2.55f, -0.95f) };
    static readonly Vector2[] LogSlot = { new(-0.65f, -1.12f), new(-0.6f, -0.86f) };      // uebereinander im Feuerraum
    private static float Hinge => MouthC.x + DoorW / 2f;

    private WmcPic _door, _fire, _glow;
    private readonly WmcPic[] _logs = new WmcPic[2];
    private readonly Vector2[] _logPos = new Vector2[2];
    private readonly bool[] _inside = new bool[2];
    private TextMeshPro _msg;
    private WmcPuffs _sparks, _smoke;
    private float _open, _t, _hint, _flare = -1f;
    private int _dragLog = -1, _phase;          // 0 aufziehen, 1 nachlegen, 2 zuschieben, 3 fertig
    private bool _dragDoor;
    public float Progress => Done ? 1f : (_phase == 0 ? _open * 0.2f : _phase == 1 ? 0.25f + Count() * 0.25f : 0.75f + (1f - _open) * 0.2f);
    public bool Done { get; private set; }

    private int Count() => (_inside[0] ? 1 : 0) + (_inside[1] ? 1 : 0);

    /// <summary>Griff der Tuer: linke Kante der geschwenkten Tuer.</summary>
    private Vector2 Handle => new(Hinge - DoorW * DoorScale + 0.15f, MouthC.y);
    private float DoorScale => 1f - 0.86f * _open;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "OPEN THE STOVE DOOR");
        GbKit.Scene(root, "task_stoke_scene.png");
        WmcScene.Shadow(root, StoveC + new Vector2(0.05f, -1.38f), 2.6f, 0.3f, 1, 0.35f);
        WmcKit.Img(root, "task_stoke_basket.png", BasketC, 1, new Vector2(1.6f, 0.95f), new Color(0.55f, 0.38f, 0.22f));
        WmcKit.Img(root, "task_stoke_stove.png", StoveC, 2, new Vector2(2.7f, 2.8f), new Color(0.22f, 0.22f, 0.25f));
        _glow = WmcKit.Img(root, "task_stoke_embers.png", new Vector2(-0.69f, -1.1f), 4, new Vector2(1.1f, 0.28f), new Color(1f, 0.45f, 0.1f, 0.85f));
        _fire = WmcKit.Img(root, "task_stoke_fire.png", MouthC + new Vector2(0f, -0.45f), 5, new Vector2(1.2f, 0.9f), new Color(1f, 0.55f, 0.12f),
            new Vector2(0.5f, 0f));
        _fire.Scale = 0.35f;
        for (int i = 0; i < 2; i++)
        {
            _logPos[i] = LogHome[i];
            _logs[i] = WmcKit.Img(root, "task_stoke_log.png", LogHome[i], 6, new Vector2(0.95f, 0.36f), new Color(0.6f, 0.4f, 0.24f));
        }
        _door = WmcKit.Img(root, "task_stoke_door.png", new Vector2(Hinge, MouthC.y), 8, new Vector2(DoorW, 1.15f), new Color(0.3f, 0.3f, 0.34f),
            new Vector2(1f, 0.5f));
        _sparks = new WmcPuffs(root, 14, new Color(1f, 0.75f, 0.3f), 9) { From = MouthC + new Vector2(0f, 0.1f), Spread = 0.5f, Rise = 0.9f, Size = 0.1f, Rate = 0f };
        _smoke = new WmcPuffs(root, 10, new Color(0.8f, 0.8f, 0.85f, 0.5f), 1) { From = StoveC + new Vector2(0.6f, 1.35f), Spread = 0.12f, Rise = 0.6f, Size = 0.35f, Rate = 1.2f };
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _sparks.Tick(dt);
        _smoke.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) Hint(); }

        if (!Done)
        {
            if (pressed)
            {
                if (Vector2.Distance(mouse, Handle) < 0.55f) _dragDoor = true;
                else
                    for (int i = 0; i < 2; i++)
                        if (!_inside[i] && Vector2.Distance(mouse, _logPos[i]) < 0.55f) { _dragLog = i; break; }
            }
            if (_dragDoor && down) _open = Mathf.Clamp01((1f - (Hinge + 0.15f - mouse.x) / DoorW) / 0.86f);
            else
            {
                // losgelassene Tuer: ueber der Haelfte schwingt sie auf, darunter faellt sie zu
                _dragDoor = false;
                _open = Mathf.MoveTowards(_open, _open >= 0.5f ? 1f : 0f, dt * 3f);
            }
            if (_phase == 0 && _open >= OpenAt) { _phase = 1; GbKit.Sfx("click", 0.45f); Hint(); }

            if (_dragLog >= 0)
            {
                int i = _dragLog;
                if (down) _logPos[i] = Vector2.Lerp(_logPos[i], mouse, Mathf.Min(1f, dt * 20f));
                else
                {
                    _dragLog = -1;
                    if (GbKit.InRect(_logPos[i], MouthC, MouthSize + new Vector2(0.3f, 0.3f)) && _open >= OpenAt)
                    {
                        _inside[i] = true;
                        GbKit.Sfx("thud", 0.45f);
                        _sparks.Rate = 60f; _sparks.Tick(0.1f); _sparks.Rate = 0f;
                        if (Count() == 2) { _phase = 2; Hint(); }
                    }
                    else if (GbKit.InRect(_logPos[i], MouthC, MouthSize + new Vector2(0.3f, 0.3f)))
                    {
                        GbKit.Say(_msg, "OPEN THE DOOR FIRST"); _hint = 1.0f;
                    }
                }
            }
            if (_phase == 2 && _open <= 0.02f) { _dragDoor = false; Shut(); }
        }

        for (int i = 0; i < 2; i++)
        {
            if (_inside[i]) _logPos[i] = Vector2.Lerp(_logPos[i], LogSlot[i], Mathf.Min(1f, dt * 12f));
            else if (_dragLog != i) _logPos[i] = Vector2.Lerp(_logPos[i], LogHome[i], Mathf.Min(1f, dt * 8f));
            _logs[i].Pos = _logPos[i];
            _logs[i].Angle = _inside[i] ? (i == 0 ? 4f : -6f) : 0f;
        }
        _door.T.localScale = new Vector3(DoorScale, 1f, 1f);

        // Feuer: Glut, nach jedem Scheit hoeher, nach dem Zuschieben lodert es (Flammen ueber die Tuer, Funken, mehr Rauch)
        float target = Done ? 1f : 0.35f + Count() * 0.18f;
        float f = Mathf.Lerp(0.95f, 1.05f, Mathf.PerlinNoise(_t * 3f, 0.3f));
        _fire.Scale = target * f;
        _glow.Tint(new Color(1f, 1f, 1f, 0.6f + 0.4f * Mathf.PerlinNoise(_t * 4f, 1.7f)));
        if (_flare >= 0f)
        {
            _flare += dt;
            float k = Mathf.Clamp01(_flare / 0.25f) * Mathf.Clamp01(1.4f - _flare);
            _door.Tint(Color.Lerp(Color.white, new Color(1f, 0.62f, 0.35f), 0.3f + 0.7f * k));
            _smoke.Rate = 4f;
        }
    }

    private void Shut()
    {
        _open = 0f;
        _phase = 3;
        Done = true;
        _flare = 0f;
        _sparks.From = StoveC + new Vector2(0.6f, 1.35f);
        _sparks.Rate = 80f; _sparks.Tick(0.12f); _sparks.Rate = 0f;
        GbKit.Sfx("thud", 0.55f);
        GbKit.Say(_msg, "THE STOVE ROARS");
    }

    private void Hint() => GbKit.Say(_msg, _phase == 0 ? "OPEN THE STOVE DOOR" : _phase == 1 ? "PUSH TWO LOGS IN" : "SHUT THE DOOR");

    // Selbstlauf: Tuer aufziehen, beide Scheite hineinschieben, Tuer zuschieben
    private InputScript _script;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            var closed = new Vector2(Hinge - DoorW + 0.15f, MouthC.y);
            var open = new Vector2(Hinge - DoorW * 0.14f + 0.15f, MouthC.y);
            _script = new InputScript().Wait(closed, 0.3f)
                .Drag(closed, open + new Vector2(0.4f, 0f), 0.4f).Wait(open, 0.2f)
                .Drag(LogHome[0], LogSlot[0], 0.4f).Wait(LogSlot[0], 0.2f)
                .Drag(LogHome[1], LogSlot[1], 0.4f).Wait(LogSlot[1], 0.2f)
                .Drag(open, closed - new Vector2(0.4f, 0f), 0.4f).Wait(closed, 1.5f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
