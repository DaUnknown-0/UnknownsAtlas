// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "boilers" (Reset Breakers, Gruppe A 10.12.). Drei Manometer steigen verschieden schnell (je Runde neu verteilt).
// Am Rad unter einem Manometer drehen (Kreisbewegung oder ziehen) senkt dessen Druck, losgelassen steigt er wieder.
// Geschafft, wenn alle drei gleichzeitig zwei Sekunden im gruenen Feld stehen; die Laempchen zeigen, welche passen, und
// fuellen sich gemeinsam, solange alle drei gruen sind. Bei vollem Druck zischt Dampf (kein Fehler).
// Bilder (TaskArt der Karte): task_boilers_pipes.png (Rohre im Hintergrund, 660x390), task_boilers_gauge.png
// (Manometer mit leerem Zifferblatt, 150), task_boilers_wheel.png (Handrad, 130), task_boilers_steam.png (Dampfwolke, 90).
// Skala, Zeiger und Felder zeichnet der Baustein.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class BoilersMechanic : IAtlasMechanic
{
    public string Name => "boilers";
    const int N = 3;
    const float GLo = 0.3f, GHi = 0.62f, RedLo = 0.85f, HoldNeed = 2f, PerTurn = 0.55f, FaceR = 0.5f;
    const float GaugeY = 0.82f, WheelY = -1.05f, Dx = 2.1f, HoldY = -0.2f;
    static readonly float[] Rates = { 0.045f, 0.07f, 0.095f };

    private readonly float[] _p = new float[N], _rate = new float[N], _hiss = new float[N];
    private readonly Rotary[] _rot = new Rotary[N];
    private readonly Transform[] _needle = new Transform[N], _wheel = new Transform[N];
    private readonly SpriteRenderer[] _lamp = new SpriteRenderer[N], _steam = new SpriteRenderer[N];
    private SpriteRenderer _holdBar;
    private float _hold, _t;
    private TextMeshPro _msg;

    public bool Done { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            int g = 0;
            for (int i = 0; i < N; i++) if (Green(i)) g++;
            return g / (float)N * 0.45f + _hold / HoldNeed * 0.55f;
        }
    }

    private static Vector2 GaugeAt(int i) => new((i - 1) * Dx, GaugeY);
    private static Vector2 WheelAt(int i) => new((i - 1) * Dx, WheelY);
    private bool Green(int i) => _p[i] >= GLo && _p[i] <= GHi;
    /// <summary>Druck -> Winkel: 0 unten links (225 Grad), 1 unten rechts (-45 Grad).</summary>
    private static float Ang(float p) => 225f - 270f * p;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        ManorKitA.Pic(root, "task_boilers_pipes.png", new Vector2(0f, -0.05f), 1, new Vector2(6.6f, 3.9f), new Color(0.35f, 0.4f, 0.45f));
        var rates = new List<float>(Rates);
        ManorKitA.Shuffle(rates);
        for (int i = 0; i < N; i++)
        {
            _rate[i] = rates[i] + Random.Range(-0.008f, 0.008f);
            _p[i] = Random.Range(0.72f, 0.93f);
            var g = GaugeAt(i);
            ManorKitA.Pic(root, "task_boilers_gauge.png", g, 3, new Vector2(1.5f, 1.5f), new Color(0.92f, 0.9f, 0.84f));
            // Skala: Felder als Boegen, Striche, Zeiger
            ManorKitA.Arc(root, g, FaceR, Ang(0f), Ang(1f), new Color(0.25f, 0.22f, 0.2f, 0.7f), 0.03f, 4);
            ManorKitA.Arc(root, g, FaceR - 0.04f, Ang(GLo), Ang(GHi), new Color(0.3f, 0.75f, 0.35f), 0.11f, 5);
            ManorKitA.Arc(root, g, FaceR - 0.04f, Ang(RedLo), Ang(1f), new Color(0.85f, 0.22f, 0.18f), 0.11f, 5);
            for (int k = 0; k <= 10; k++)
            {
                float a = Ang(k / 10f) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var tick = MatchKit.Line(root, new Color(0.2f, 0.18f, 0.16f), k % 5 == 0 ? 0.035f : 0.02f, 6);
                MatchKit.Set(tick, 0, g + dir * (FaceR + 0.02f), 6);
                MatchKit.Set(tick, 1, g + dir * (FaceR - (k % 5 == 0 ? 0.16f : 0.1f)), 6);
            }
            _needle[i] = ManorKitA.Group(root, "needle", g);
            MatchKit.SetZ(_needle[i], 7);
            MatchKit.Box(_needle[i], new Vector2(0f, 0.2f), new Vector2(0.05f, 0.46f), new Color(0.6f, 0.12f, 0.1f), 7);
            ManorKitA.Glow(root, g, 0.14f, new Color(0.25f, 0.22f, 0.2f), 8);
            _steam[i] = ManorKitA.Pic(root, "task_boilers_steam.png", g + new Vector2(0.45f, 0.7f), 9, new Vector2(0.9f, 0.7f), new Color(1f, 1f, 1f, 0.8f));
            _steam[i].gameObject.SetActive(false);
            _lamp[i] = ManorKitA.Glow(root, g + new Vector2(0.8f, -0.6f), 0.2f, new Color(0.25f, 0.2f, 0.18f), 6);
            _wheel[i] = ManorKitA.Pic(root, "task_boilers_wheel.png", WheelAt(i), 5, new Vector2(1.3f, 1.3f), new Color(0.75f, 0.2f, 0.18f)).transform;
            _rot[i] = new Rotary(WheelAt(i), 0f, 0.75f);
        }
        // gemeinsame Halteanzeige zwischen den Laempchen
        MatchKit.Box(root, new Vector2(0f, HoldY), new Vector2(3.2f, 0.1f), new Color(0.08f, 0.07f, 0.06f, 0.8f), 6);
        _holdBar = MatchKit.Box(root, new Vector2(-1.6f, HoldY), new Vector2(0.01f, 0.07f), new Color(0.45f, 1f, 0.5f), 7);
        _msg = ManorKitA.Head(root, "TURN THE WHEELS: ALL THREE IN THE GREEN");
        Apply();
    }

    private void Apply()
    {
        for (int i = 0; i < N; i++)
        {
            float shake = _p[i] >= 1f ? Mathf.Sin(_t * 60f + i) * 3f : 0f;
            _needle[i].localEulerAngles = new Vector3(0f, 0f, Ang(_p[i]) - 90f + shake);
            bool g = Green(i);
            _lamp[i].color = g ? (_hold > 0f && Mathf.Repeat(_t * 4f, 1f) < 0.5f ? new Color(0.7f, 1f, 0.7f) : new Color(0.4f, 1f, 0.45f))
                               : _p[i] > GHi ? new Color(0.9f, 0.35f, 0.2f) : new Color(0.3f, 0.45f, 0.7f);
            _steam[i].gameObject.SetActive(_hiss[i] > 0f);
            if (_hiss[i] > 0f)
            {
                float k = Mathf.Repeat(_t * 2f + i * 0.3f, 1f);
                _steam[i].transform.localScale = Vector3.one * (0.7f + 0.5f * k);
                var c = _steam[i].color; c.a = 0.9f * (1f - k); _steam[i].color = c;
            }
        }
        float w = Mathf.Max(0.01f, 3.2f * Mathf.Clamp01(_hold / HoldNeed));
        _holdBar.transform.localScale = new Vector3(w / 0.16f, 0.07f / 0.16f, 1f);
        ManorKitA.Move(_holdBar.transform, new Vector2(-1.6f + w / 2f, HoldY));
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        if (Done) { Apply(); return; }
        for (int i = 0; i < N; i++)
        {
            _rot[i].Tick(mouse, down, pressed);
            if (_rot[i].Active)
            {
                float d = Mathf.Abs(_rot[i].Delta);
                _p[i] = Mathf.Max(0f, _p[i] - d / 360f * PerTurn);
                _wheel[i].localEulerAngles += new Vector3(0f, 0f, _rot[i].Delta);
            }
            else _p[i] = Mathf.Min(1f, _p[i] + _rate[i] * dt);
            _hiss[i] = _p[i] >= 1f ? 1f : Mathf.Max(0f, _hiss[i] - dt);
        }
        bool all = true;
        for (int i = 0; i < N; i++) if (!Green(i)) all = false;
        _hold = all ? _hold + dt : Mathf.Max(0f, _hold - dt * 3f);
        ManorKitA.Say(_msg, all ? "HOLD IT THERE" : "TURN THE WHEELS: ALL THREE IN THE GREEN");
        if (_hold >= HoldNeed)
        {
            _hold = HoldNeed;
            Done = true;
            ManorKitA.Sfx("pop", 0.6f);
            ManorKitA.Say(_msg, "PRESSURE RELEASED");
        }
        Apply();
    }

    // Autotest: immer das Manometer mit dem hoechsten Druck herunterdrehen, sobald es das gruene Feld zu verlassen droht
    private int _simWheel = -1;
    private float _simAng;
    private bool _simPress;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_simWheel >= 0)
        {
            if (_p[_simWheel] <= GLo + 0.025f)
            {
                mouse = WheelAt(_simWheel) + new Vector2(Mathf.Cos(_simAng), Mathf.Sin(_simAng)) * 0.5f;
                down = false;
                _simWheel = -1;
                return;
            }
            if (_simPress) { _simPress = false; mouse = WheelAt(_simWheel) + new Vector2(Mathf.Cos(_simAng), Mathf.Sin(_simAng)) * 0.5f; down = false; return; }
            _simAng += 9.5f * dt;
            mouse = WheelAt(_simWheel) + new Vector2(Mathf.Cos(_simAng), Mathf.Sin(_simAng)) * 0.5f;
            down = true;
            return;
        }
        int best = -1;
        for (int i = 0; i < N; i++) if (_p[i] > GHi - 0.12f && (best < 0 || _p[i] > _p[best])) best = i;
        if (best >= 0 && !Done) { _simWheel = best; _simPress = true; _simAng = 0f; }
        mouse = best >= 0 ? WheelAt(best) + new Vector2(0.5f, 0f) : Vector2.zero;
        down = false;
    }

    public void Dispose() { }
}
