// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "windgauge" (Polish Ruby, Glacier Gruppe A 11.12.). Der Windmesser von oben: drei Schalen an Armen um eine Nabe,
// jede in Eis gepackt. Zwei Klicks je Schale: erst springt das Eis, dann splittert es ab. Danach das Rad mit einer schnellen
// Kreisbewegung anwerfen, bis es von allein laeuft (Ring um die Nabe fuellt sich); dann richtet sich die Windfahne nach dem
// Wind aus (Richtung je Runde neu), und der Windmesser arbeitet wieder.
// Bilder (TaskArt der Karte): task_windgauge_cup.png (Schale von oben, 70), task_windgauge_hub.png (Nabe, 60),
// task_windgauge_ice.png (Eisklumpen, 95), task_windgauge_crack.png (gesprungener Eisklumpen, 95), task_windgauge_vane.png
// (Windfahne von oben, Spitze rechts, 180x60), task_windgauge_mast.png (Mastplatte unter der Fahne, 120).
// Arme, Drehring, Windrose und Windstriche zeichnet der Baustein.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaWindGaugeMechanic : IAtlasMechanic
{
    public string Name => "windgauge";
    const int N = 3, Hits = 2;
    const float Arm = 1.2f, CupR = 0.45f, SelfRun = 520f, Cruise = 620f, AlignTime = 0.9f;
    static readonly Vector2 Hub = new(-1.0f, -0.25f), VaneAt = new(2.05f, 0.1f);

    private Transform _root, _rotor, _vane;
    private readonly Transform[] _cup = new Transform[N];
    private readonly SpriteRenderer[] _iceR = new SpriteRenderer[N], _crackR = new SpriteRenderer[N];
    private readonly int[] _hp = new int[N];
    private readonly float[] _knock = new float[N];
    private Rotary _rot;
    private LineRenderer _ring;
    private readonly LineRenderer[] _wind = new LineRenderer[3];
    private readonly GaBits _bits = new();
    private TextMeshPro _msg;
    private InputScript _script;
    private float _angle, _omega, _t, _vaneAng, _windAng, _vaneV, _aligned = -1f;
    private bool _running;

    public bool Done { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            int left = 0;
            for (int i = 0; i < N; i++) left += _hp[i];
            float free = 1f - left / (float)(N * Hits);
            return free * 0.5f + (_running ? 0.4f + 0.1f * Mathf.Clamp01(_aligned / AlignTime) : 0.4f * Mathf.Clamp01(Mathf.Abs(_omega) / SelfRun));
        }
    }

    private bool AllFree => _hp[0] == 0 && _hp[1] == 0 && _hp[2] == 0;
    private Vector2 CupAt(int i) => GaKit.Polar(Hub, Arm, _angle + 90f + i * 120f);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        // Feinschliff 11.12.: Gipfelhimmel als Szene, zwei Masten, Windrose und Drehring als Schienen mit Kontur, Arme als Kapseln
        GbKit.Scene(root, "task_windgauge_scene.png");
        WmcShapes.Pill(root, new Vector2(Hub.x, -2.1f), new Vector2(0.2f, Hub.y + 2.1f), new Color(0.5f, 0.53f, 0.6f), 1, 0.08f, new Vector2(0.5f, 0f));
        WmcShapes.Pill(root, new Vector2(VaneAt.x, -2.1f), new Vector2(0.16f, VaneAt.y + 2.1f), new Color(0.5f, 0.53f, 0.6f), 1, 0.07f, new Vector2(0.5f, 0f));
        // Windrose unter der Fahne: Ring und vier Striche
        GaKit.Pic(root, "task_windgauge_mast.png", VaneAt, 1, new Vector2(1.2f, 1.2f), new Color(0.4f, 0.44f, 0.5f));
        GaShapes.Track(root, VaneAt, 1.05f, 0f, 360f, new Color(0.88f, 0.92f, 0.97f), 0.06f, 2, 48);
        for (int k = 0; k < 4; k++)
        {
            var tick = WmcShapes.Pill(root, GaKit.Polar(VaneAt, 1.05f, 90f * k), new Vector2(k == 1 ? 0.13f : 0.09f, 0.34f),
                k == 1 ? new Color(0.95f, 0.35f, 0.25f) : new Color(0.88f, 0.92f, 0.97f), 3, 0.045f);
            tick.P.Angle = 90f * k - 90f;
        }
        GaShapes.Track(root, Hub, Arm + 0.62f, 0f, 360f, new Color(0.6f, 0.65f, 0.73f), 0.07f, 1, 48);
        _ring = GaKit.Arc(root, Hub, Arm + 0.62f, 90f, 90f, new Color(0.45f, 1f, 0.55f, 0.95f), 0.08f, 3, 48);
        _rotor = GaKit.Group(root, "rotor", Hub);
        for (int i = 0; i < N; i++)
        {
            var arm = WmcShapes.Pill(_rotor, Vector2.zero, new Vector2(Arm, 0.12f), new Color(0.42f, 0.45f, 0.5f), 3, 0.06f, new Vector2(0f, 0.5f));
            arm.P.Angle = 90f + i * 120f;
        }
        GaKit.Pic(_rotor, "task_windgauge_hub.png", Vector2.zero, 6, new Vector2(0.6f, 0.6f), new Color(0.6f, 0.62f, 0.66f));
        for (int i = 0; i < N; i++)
        {
            var p = GaKit.Polar(Hub, Arm, 90f + i * 120f);
            _cup[i] = GaKit.Pic(root, "task_windgauge_cup.png", p, 4, new Vector2(0.7f, 0.7f), new Color(0.85f, 0.3f, 0.2f)).transform;
            _iceR[i] = GaKit.Pic(root, "task_windgauge_ice.png", p, 7, new Vector2(0.95f, 0.95f), new Color(0.8f, 0.92f, 1f, 0.92f));
            _crackR[i] = GaKit.Pic(root, "task_windgauge_crack.png", p, 7, new Vector2(0.95f, 0.95f), new Color(0.7f, 0.85f, 0.95f, 0.92f));
            _crackR[i].gameObject.SetActive(false);
            _hp[i] = Hits;
        }
        _vane = GaKit.Pivot(root, "task_windgauge_vane.png", VaneAt, new Vector2(0.15f, 0f), 8, new Vector2(1.8f, 0.6f), new Color(0.9f, 0.75f, 0.25f));
        GaShapes.Cap(root, VaneAt, 0.22f, new Color(0.55f, 0.58f, 0.64f), 9);
        for (int i = 0; i < _wind.Length; i++) { _wind[i] = MatchKit.Line(root, new Color(1f, 1f, 1f, 0f), 0.05f, 10); _wind[i].enabled = false; }
        _vaneAng = Random.Range(0f, 360f);
        _windAng = _vaneAng + Random.Range(100f, 260f);
        _rot = new Rotary(Hub, 0.25f, Arm + 0.9f);
        _msg = GaKit.Head(root, "KNOCK THE ICE OFF THE CUPS");
        Show();
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt);
        for (int i = 0; i < N; i++) _knock[i] = Mathf.Max(0f, _knock[i] - dt * 4f);
        if (!AllFree)
        {
            if (pressed)
                for (int i = 0; i < N; i++)
                {
                    if (_hp[i] <= 0 || Vector2.Distance(mouse, CupAt(i)) > CupR) continue;
                    _hp[i]--;
                    _knock[i] = 1f;
                    if (_hp[i] == 1) { _crackR[i].gameObject.SetActive(true); _iceR[i].gameObject.SetActive(false); GaKit.Sfx("click", 0.55f); }
                    else
                    {
                        _crackR[i].gameObject.SetActive(false);
                        _bits.Burst(_root, CupAt(i), 12, GaKit.Ice, 2.4f, 11, 0.09f, 5f);
                        GaKit.Sfx("spark", 0.4f);
                        if (AllFree) { GaKit.Sfx("pop", 0.5f); GaKit.Say(_msg, "SPIN IT UP WITH A FAST CIRCLE"); }
                    }
                    break;
                }
        }
        else if (!_running)
        {
            // anwerfen: die Kreisbewegung treibt das Rad, ohne Antrieb laeuft es aus
            _rot.Tick(mouse, down, pressed);
            if (_rot.Active && dt > 0f)
            {
                float push = _rot.Delta / dt;
                if (Mathf.Abs(push) > Mathf.Abs(_omega)) _omega = Mathf.Lerp(_omega, push, Mathf.Clamp01(dt * 6f));
            }
            _omega *= Mathf.Exp(-0.9f * dt);
            if (Mathf.Abs(_omega) >= SelfRun)
            {
                _running = true;
                _aligned = 0f;
                GaKit.Sfx("pop", 0.55f);
                GaKit.Say(_msg, "IT RUNS!");
            }
        }
        if (_running)
        {
            // der Wind uebernimmt; die Fahne dreht in den Wind (gedaempfte Feder, schwingt kurz nach)
            _omega = Mathf.MoveTowards(_omega, Mathf.Sign(_omega) * Cruise, dt * 300f);
            float err = Mathf.DeltaAngle(_vaneAng, _windAng);
            _vaneV += (err * 18f - _vaneV * 6f) * dt;
            _vaneAng += _vaneV * dt;
            if (Mathf.Abs(err) < 4f && Mathf.Abs(_vaneV) < 40f) _aligned += dt;
            if (!Done && _aligned >= AlignTime) { Done = true; GaKit.Say(_msg, "THE WIND GAUGE READS AGAIN"); }
        }
        _angle += _omega * dt;
        Show();
    }

    private void Show()
    {
        GaKit.Rotate(_rotor, _angle);
        for (int i = 0; i < N; i++)
        {
            var p = CupAt(i) + new Vector2(_knock[i] > 0f ? Mathf.Sin(_t * 70f) * 0.05f * _knock[i] : 0f, 0f);
            GaKit.Move(_cup[i], p);
            GaKit.Rotate(_cup[i], _angle + i * 120f);
            GaKit.Move(_iceR[i].transform, p);
            GaKit.Move(_crackR[i].transform, p);
        }
        float k = _running ? 1f : Mathf.Clamp01(Mathf.Abs(_omega) / SelfRun);
        int n = _ring.positionCount;
        for (int i = 0; i < n; i++)
            MatchKit.Set(_ring, i, GaKit.Polar(Hub, Arm + 0.62f, 90f - 360f * k * i / (n - 1)), 2);
        _ring.enabled = AllFree;
        GaKit.Rotate(_vane, _vaneAng);
        // Windstriche in Windrichtung, sobald das Rad laeuft
        for (int i = 0; i < _wind.Length; i++)
        {
            var lr = _wind[i];
            lr.enabled = _running;
            if (!_running) continue;
            float u = Mathf.Repeat(_t * 0.9f + i * 0.33f, 1f);
            var dir = GaKit.Polar(Vector2.zero, 1f, _windAng);
            var side = new Vector2(-dir.y, dir.x) * ((i - 1) * 0.55f);
            var a = VaneAt + side + dir * Mathf.Lerp(-1.4f, 1.0f, u);
            MatchKit.Set(lr, 0, a, 10);
            MatchKit.Set(lr, 1, a + dir * 0.45f, 10);
            lr.startColor = lr.endColor = new Color(1f, 1f, 1f, 0.6f * Mathf.Sin(u * Mathf.PI));
        }
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            for (int i = 0; i < N; i++)
            {
                var p = GaKit.Polar(Hub, Arm, 90f + i * 120f);
                _script.Tap(p).Wait(p, 0.1f).Tap(p).Wait(p, 0.15f);
            }
            _script.Arc(Hub, Arm, 0f, -1260f, 1.8f).Wait(Hub + new Vector2(Arm, 0f), 3f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
