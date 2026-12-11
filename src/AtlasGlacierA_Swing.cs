// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "swing" (Stabilize Steering, Glacier Gruppe A 11.12.). Eine Kabine haengt am Seil und pendelt; Windboeen stossen
// sie an (Windstriche zeigen die Richtung). Mit gedrueckter Maus haelt man dagegen: die Kabine folgt der Maus traege wie an
// einer Feder. Geschafft, wenn sie drei Sekunden am Stueck im ruhigen Bereich (gruenes Band unter ihr) haengt; verlaesst
// sie ihn, beginnt das Halten von vorn.
// Bilder (TaskArt der Karte): task_swing_sky.png (Ausblick, 640x380), task_swing_cabin.png (Kabine ohne Gehaenge, 150x140).
// Seil, Gehaenge, Band und Windstriche zeichnet der Baustein.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaSwingMechanic : IAtlasMechanic
{
    public string Name => "swing";
    const float L = 2.3f, Calm = 0.3f, HoldNeed = 3f, BandR = 3.2f;
    const float K0 = 1.4f, C0 = 0.15f, KM = 7f, CM = 2.2f;
    static readonly Vector2 Hook = new(0f, 1.62f);

    private Transform _root, _cabin;
    private LineRenderer _rod, _band;
    private readonly LineRenderer[] _wind = new LineRenderer[3];
    private GaBar _hold;
    private TextMeshPro _msg;
    private float _x, _v, _held, _gustIn, _gustT = -1f, _gustDir, _t, _simT;

    public bool Done { get; private set; }
    public float Progress => Done ? 1f : Mathf.Clamp01(_held / HoldNeed);

    private float Theta => Mathf.Asin(Mathf.Clamp(_x / L, -0.95f, 0.95f)) * Mathf.Rad2Deg;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GaKit.Pic(root, "task_swing_sky.png", new Vector2(0f, -0.1f), 1, new Vector2(6.4f, 3.8f), new Color(0.55f, 0.72f, 0.9f));
        // Feinschliff 11.12.: Seil und Ruhebogen mit Kontur, Haltebalken gerundet (GaBar), Achskappe
        GaShapes.Rail(root, new Vector2(-3.2f, Hook.y - 0.12f), new Vector2(3.2f, Hook.y + 0.12f), new Color(0.32f, 0.33f, 0.38f), 0.07f, 3);
        // ruhiger Bereich: Bogen unter der Kabine
        float a = Mathf.Asin(Calm / L) * Mathf.Rad2Deg;
        GaShapes.Track(root, Hook, BandR, -90f - a * 1.6f, -90f + a * 1.6f, new Color(0.16f, 0.2f, 0.26f, 0.9f), 0.2f, 3);
        _band = GaKit.Arc(root, Hook, BandR, -90f - a, -90f + a, new Color(0.4f, 0.95f, 0.5f, 0.95f), 0.13f, 5);
        _rod = MatchKit.Line(root, new Color(0.2f, 0.2f, 0.24f), 0.07f, 5);
        _cabin = GaKit.Group(root, "cabin", Hook);
        GaKit.Pic(_cabin, "task_swing_cabin.png", new Vector2(0f, -L), 6, new Vector2(1.5f, 1.4f), new Color(0.85f, 0.25f, 0.2f));
        GaShapes.Cap(root, Hook, 0.24f, new Color(0.55f, 0.58f, 0.64f), 7);
        for (int i = 0; i < _wind.Length; i++)
        {
            _wind[i] = MatchKit.Line(root, new Color(1f, 1f, 1f, 0f), 0.05f, 8);
            _wind[i].enabled = false;
        }
        _hold = new GaBar(root, new Vector2(0f, -1.84f), new Vector2(2.2f, 0.13f), false, 8, false);
        _x = (Random.value < 0.5f ? -1f : 1f) * Random.Range(1.0f, 1.3f);
        _gustIn = Random.Range(1.2f, 1.8f);
        _msg = GaKit.Head(root, "HOLD THE MOUSE TO STEADY THE CABIN");
        Show();
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        dt = Mathf.Min(dt, 0.05f);
        if (!Done)
        {
            _gustIn -= dt;
            if (_gustIn <= 0f)
            {
                // Boee: Stoss gegen die Kabine, Richtung zufaellig, eher in die Richtung, in die sie gerade nicht schwingt
                _gustDir = Random.value < 0.65f ? (_v >= 0f ? -1f : 1f) : (Random.value < 0.5f ? -1f : 1f);
                _v += _gustDir * Random.Range(0.7f, 1.15f);
                _gustIn = Random.Range(1.1f, 1.8f);
                _gustT = 0f;
                GaKit.Sfx("spark", 0.2f);
            }
        }
        float acc = -K0 * _x - C0 * _v;
        if (Done) acc = -6f * _x - 3f * _v;                             // nach dem Schaffen kommt sie zur Ruhe
        else if (down) acc += KM * (Mathf.Clamp(mouse.x, -2.4f, 2.4f) - _x) - CM * _v;
        _v += acc * dt;
        _x = Mathf.Clamp(_x + _v * dt, -1.9f, 1.9f);
        if (Mathf.Abs(_x) >= 1.9f) _v *= -0.4f;

        if (!Done)
        {
            bool calm = Mathf.Abs(_x) <= Calm;
            _held = calm ? _held + dt : 0f;
            GaKit.Say(_msg, calm ? "KEEP IT STEADY" : down ? "LEAN AGAINST THE SWING" : "HOLD THE MOUSE TO STEADY THE CABIN");
            if (_held >= HoldNeed)
            {
                Done = true;
                GaKit.Sfx("pop", 0.6f);
                GaKit.Say(_msg, "THE CABIN IS STEADY");
            }
        }
        Show();
    }

    private void Show()
    {
        float th = Theta;
        GaKit.Rotate(_cabin, th);
        MatchKit.Set(_rod, 0, Hook, 5);
        MatchKit.Set(_rod, 1, GaKit.Polar(Hook, L - 0.6f, -90f + th), 5);
        bool calm = Mathf.Abs(_x) <= Calm;
        float pulse = calm ? 0.75f + 0.25f * Mathf.Sin(_t * 8f) : 0.45f;
        _band.startColor = _band.endColor = calm ? new Color(0.45f, 1f, 0.55f, pulse) : new Color(0.4f, 0.8f, 0.5f, 0.5f);
        _hold.Set(Done ? 1f : _held / HoldNeed, new Color(0.45f, 1f, 0.55f));
        // Windstriche der letzten Boee ziehen ueber die Tafel
        if (_gustT >= 0f)
        {
            _gustT += Time.deltaTime;
            float k = _gustT / 0.7f;
            for (int i = 0; i < _wind.Length; i++)
            {
                var lr = _wind[i];
                lr.enabled = k < 1f;
                if (k >= 1f) continue;
                float y = 0.9f - i * 0.75f, x = Mathf.Clamp(Mathf.Lerp(-2.4f, 3f, k + i * 0.08f), -2.4f, 3f) * _gustDir;
                MatchKit.Set(lr, 0, new Vector2(x - 0.8f * _gustDir, y), 8);
                MatchKit.Set(lr, 1, new Vector2(x, y), 8);
                lr.startColor = lr.endColor = new Color(1f, 1f, 1f, 0.7f * Mathf.Sin(k * Mathf.PI));
            }
            if (k >= 1f) _gustT = -1f;
        }
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _simT += dt;
        // gegensteuern: Maus etwas auf die andere Seite des Ausschlags und gegen die Bewegung
        mouse = new Vector2(Mathf.Clamp(-0.7f * _x - 0.35f * _v, -2.4f, 2.4f), -0.6f);
        down = _simT > 0.2f;
    }

    public void Dispose() { }
}
