// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "sack" (Empty Garbage, Gruppe A 10.12.). Schritt 0 an den Muellstellen: fuenf Stuecke liegen herum und kommen in
// den offenen Sack, der sichtbar voller wird; dann die Kordel mit einer Kreisbewegung um den Sackhals zuziehen. Schritt 1 am
// Abwurf: den Sack greifen, zurueckziehen und loslassen; die Kraftanzeige zeigt den Schwung, zu schwach und er rutscht
// zurueck.
// Bilder (TaskArt der Karte): task_sack_open.png (offener Sack, 220x260), task_sack_closed.png (zugebunden, 170x200),
// task_sack_item0.png .. task_sack_item4.png (Stuecke, je etwa 100), task_sack_chute.png (Abwurf, 180x240).

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class SackMechanic : IAtlasMechanic
{
    public string Name => "sack";
    const int Count = 5, Kinds = 5;
    const float TurnNeed = 720f, FlyIn = 0.3f;
    static readonly Vector2 SackAt = new(1.55f, -0.45f), Mouth = new(1.55f, 0.55f);
    static readonly Vector2 SackHalf = new(1.15f, 1.35f);
    static readonly Color[] Plain =
    {
        new(0.85f, 0.2f, 0.2f), new(0.2f, 0.6f, 0.3f), new(0.95f, 0.78f, 0.25f), new(0.7f, 0.55f, 0.35f), new(0.3f, 0.5f, 0.85f),
    };

    // Schritt 1
    static readonly Vector2 Home = new(-0.4f, -0.55f), ChuteAt = new(2.22f, 0.05f), ChuteMouth = new(2.22f, 0.85f);   // 0,13 nach links: stiess an den Rand
    static readonly Vector2 MeterC = new(0.92f, -0.35f);
    static readonly Color MeterWood = new(0.45f, 0.3f, 0.18f);
    const float MeterH = 2.6f, PullMax = 2.2f, Need = 0.62f, FlyTime = 0.55f, SlideBack = 0.35f;

    private int _mode;
    private TextMeshPro _msg;
    private InputScript _script;
    private float _t;

    // Schritt 0
    private readonly List<(Transform T, Vector2 Home, bool In, float Fly, Vector2 From, Vector2 To)> _items = new();
    private SpriteRenderer _open, _closed;
    private Vector3 _openScale;
    private int _drag = -1, _inSack;
    private Vector2 _grabOff;
    private Rotary _rot;
    private float _turned, _shut = -1f;
    private LineRenderer _cord;

    // Schritt 1
    private Transform _sack, _chute;
    private SpriteRenderer _meterBack;
    private WmcPill _fill;
    private bool _grab;
    private float _power, _fly = -1f, _slide = -1f, _red, _bounce;
    private Vector2 _from;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress => Done ? 1f : _mode == 0 ? _inSack / (float)Count * 0.6f + Mathf.Clamp01(_turned / TurnNeed) * 0.4f
                                                   : _fly >= 0f ? 0.6f + 0.4f * Mathf.Clamp01(_fly / FlyTime) : Mathf.Min(_power, Need) / Need * 0.55f;

    public SackMechanic(int step) { _mode = step == 0 ? 0 : 1; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _mode = ctx.Step == 0 ? 0 : 1;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        if (_mode == 0) BuildFill(root); else BuildThrow(root);
    }

    // ================================================================ Schritt 0: fuellen und zubinden

    private void BuildFill(Transform root)
    {
        _open = ManorKitA.Pic(root, "task_sack_open.png", SackAt, 10, new Vector2(2.1f, 2.5f), new Color(0.75f, 0.2f, 0.18f));
        _openScale = _open.transform.localScale;
        SetFullness();
        _closed = ManorKitA.Pic(root, "task_sack_closed.png", SackAt + new Vector2(0f, -0.2f), 10, new Vector2(1.6f, 1.9f), new Color(0.75f, 0.2f, 0.18f));
        _closed.gameObject.SetActive(false);

        // fuenf Stuecke links verteilt: Raster aus sechs Plaetzen, einer bleibt frei
        var spots = new List<Vector2>();
        for (int i = 0; i < 6; i++) spots.Add(new Vector2(-2.55f + (i % 3) * 1.1f, 0.95f - (i / 3) * 1.75f));
        ManorKitA.Shuffle(spots);
        var kinds = new List<int>();
        for (int i = 0; i < Kinds; i++) kinds.Add(i);
        ManorKitA.Shuffle(kinds);
        for (int i = 0; i < Count; i++)
        {
            int k = kinds[i % Kinds];
            var home = spots[i] + new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(-0.2f, 0.2f));
            var r = ManorKitA.Pic(root, $"task_sack_item{k}.png", home, 12 + i, new Vector2(0.8f, 0.7f), Plain[k]);
            r.transform.localEulerAngles = new Vector3(0f, 0f, Random.Range(-25f, 25f));
            _items.Add((r.transform, home, false, -1f, home, home));
        }
        _rot = new Rotary(Mouth, 0.25f, 1.6f);
        _cord = MatchKit.Line(root, new Color(0.92f, 0.82f, 0.45f), 0.07f, 11, 33);
        _cord.gameObject.SetActive(false);
        _msg = ManorKitA.Head(root, "PUT THE PAPER IN THE SACK");
    }

    /// <summary>Der Sack baucht mit jedem Stueck etwas mehr aus.</summary>
    private void SetFullness()
    {
        float k = _inSack / (float)Count;
        _open.transform.localScale = new Vector3(_openScale.x * Mathf.Lerp(0.86f, 1.06f, k), _openScale.y * Mathf.Lerp(0.92f, 1.04f, k), 1f);
    }

    private void TickFill(float dt, Vector2 mouse, bool down, bool pressed)
    {
        // Stuecke im Flug landen im Sackhals und schauen oben heraus (hinter dem Sack einsortiert)
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            if (it.Fly < 0f || it.Fly >= 1f) continue;
            it.Fly = Mathf.Min(1f, it.Fly + dt / FlyIn);
            float k = Mathf.SmoothStep(0f, 1f, it.Fly);
            ManorKitA.Move(it.T, Vector2.Lerp(it.From, it.To, k) + new Vector2(0f, Mathf.Sin(k * Mathf.PI) * 0.35f));
            it.T.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, k);
            _items[i] = it;
        }
        if (_shut >= 0f)
        {
            _shut += dt;
            float s = 1f + Mathf.Sin(Mathf.Min(1f, _shut / 0.3f) * Mathf.PI) * 0.12f;
            _closed.transform.localScale = new Vector3(s, 2f - s, 1f);
            return;
        }
        if (Done) return;

        if (_inSack < Count)
        {
            if (pressed && _drag < 0)
            {
                float best = 0.6f;
                for (int i = 0; i < _items.Count; i++)
                {
                    if (_items[i].In) continue;
                    float d = ManorKitA.Dist(mouse, _items[i].T);
                    if (d < best) { best = d; _drag = i; _grabOff = (Vector2)_items[i].T.localPosition - mouse; }
                }
            }
            if (_drag < 0) return;
            var it = _items[_drag];
            var p = mouse + _grabOff;
            ManorKitA.Move(it.T, p);
            it.T.localScale = Vector3.one * 1.1f;
            if (down) return;
            if (MatchKit.In(mouse, SackAt, SackHalf))
            {
                it.In = true;
                it.Fly = 0f;
                it.From = p;
                it.To = Mouth + new Vector2(Random.Range(-0.45f, 0.45f), -0.05f + _inSack * 0.06f);
                it.T.GetComponent<SpriteRenderer>().sortingOrder = 9;
                MatchKit.SetZ(it.T, 9);
                _inSack++;
                SetFullness();
                ManorKitA.Sfx("thud", 0.35f);
                if (_inSack == Count)
                {
                    _cord.gameObject.SetActive(true);
                    ManorKitA.Say(_msg, "TIE THE CORD: CIRCLE THE TOP");
                }
            }
            else
            {
                ManorKitA.Move(it.T, it.Home);
                it.T.localScale = Vector3.one;
            }
            _items[_drag] = it;
            _drag = -1;
            return;
        }

        // ---- Kordel: Kreisbewegung um den Sackhals, die Schlinge wird enger
        _rot.Tick(mouse, down, pressed);
        _turned += Mathf.Abs(_rot.Delta);
        float c = Mathf.Clamp01(_turned / TurnNeed);
        ManorKitA.Ellipse(_cord, Mouth + new Vector2(0f, -0.15f), Mathf.Lerp(0.95f, 0.22f, c), Mathf.Lerp(0.28f, 0.1f, c), 11);
        _open.transform.localScale = new Vector3(_openScale.x * Mathf.Lerp(1.06f, 0.9f, c), _openScale.y * 1.04f, 1f);
        if (c >= 1f)
        {
            Done = true;
            _shut = 0f;
            _open.gameObject.SetActive(false);
            _cord.gameObject.SetActive(false);
            foreach (var it in _items) it.T.gameObject.SetActive(false);
            _closed.gameObject.SetActive(true);
            ManorKitA.Sfx("pop", 0.6f);
            ManorKitA.Say(_msg, "SACK TIED");
        }
    }

    // ================================================================ Schritt 1: werfen

    private void BuildThrow(Transform root)
    {
        // Feinschliff MF: Hof mit Hauswand als Hintergrund (die Tafel war links leer), Abwurf mit Schatten; das Abwurfbild ist
        // gerahmt (abgerundet, Kontur), damit sein Steingrund wie ein Mauerstueck wirkt und nicht wie aufgeklebt
        WmcScene.Put(root, "task_sack_scene.png", 1);
        WmcScene.Shadow(root, ChuteAt + new Vector2(0.05f, -1.22f), 1.9f, 0.22f, 2, 0.3f);
        _chute = ManorKitA.Pic(root, "task_sack_chute.png", ChuteAt, 3, new Vector2(1.8f, 2.4f), new Color(0.35f, 0.3f, 0.28f)).transform;
        _sack = ManorKitA.Pic(root, "task_sack_closed.png", Home, 8, new Vector2(1.6f, 1.9f), new Color(0.75f, 0.2f, 0.18f)).transform;
        // Kraftanzeige: Rahmen, Mindestmarke, Fuellung von unten
        // Kraftanzeige als Thermometer-Saeule: Holzrahmen, gruenes Feld ab Need, Fuellung von unten, Marke mit zwei Pfeilen
        _meterBack = WmcShapes.Pill(root, MeterC, new Vector2(0.56f, MeterH + 0.2f), MeterWood, 4, 0.2f).P.R;
        WmcShapes.Pill(root, MeterC, new Vector2(0.34f, MeterH), new Color(0.12f, 0.1f, 0.1f), 5, 0.12f);
        WmcShapes.Pill(root, MeterC + new Vector2(0f, -MeterH / 2f + MeterH * (Need + 1f) / 2f), new Vector2(0.26f, MeterH * (1f - Need) - 0.04f),
            new Color(0.3f, 0.65f, 0.35f, 0.55f), 6, 0.1f, null, true);
        _fill = WmcShapes.Pill(root, MeterC + new Vector2(0f, -MeterH / 2f + 0.04f), new Vector2(0.24f, 0.04f), new Color(1f, 0.7f, 0.25f), 7, 0.1f,
            new Vector2(0.5f, 0f));
        var mark = MeterC + new Vector2(0f, -MeterH / 2f + MeterH * Need);
        WmcShapes.Pill(root, mark, new Vector2(0.44f, 0.07f), Color.white, 8, 0.035f);
        WmcShapes.Icon(root, mark + new Vector2(-0.36f, 0f), 1, 0.2f, Color.white, 8);
        WmcShapes.Icon(root, mark + new Vector2(0.36f, 0f), 1, 0.2f, Color.white, 8).transform.localEulerAngles = new Vector3(0f, 0f, 180f);
        _msg = ManorKitA.Head(root, "PULL BACK AND LET GO");
    }

    private void SetPower(float p)
    {
        _power = p;
        float h = Mathf.Max(0.01f, MeterH * Mathf.Clamp01(p));
        _fill.SetSize(new Vector2(0.24f, Mathf.Max(0.04f, h - 0.08f)));
        _fill.Tint(p >= Need ? new Color(0.4f, 0.9f, 0.45f) : new Color(1f, 0.7f, 0.25f));
    }

    private void TickThrow(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _red = Mathf.Max(0f, _red - dt * 2f);
        _meterBack.color = Color.Lerp(MeterWood, new Color(0.85f, 0.2f, 0.15f, 1f), _red);
        if (_bounce > 0f)
        {
            _bounce = Mathf.Max(0f, _bounce - dt * 3f);
            _chute.localScale = new Vector3(1f + Mathf.Sin(_bounce * 12f) * 0.06f * _bounce, 1f - Mathf.Sin(_bounce * 12f) * 0.05f * _bounce, 1f);
        }
        if (_fly >= 0f)
        {
            // Flugbahn in den Abwurf, der Sack dreht sich und wird kleiner
            _fly += dt;
            float k = Mathf.Clamp01(_fly / FlyTime);
            var p = Vector2.Lerp(_from, ChuteMouth, k) + new Vector2(0f, Mathf.Sin(k * Mathf.PI) * 1.2f);
            ManorKitA.Move(_sack, p);
            _sack.localEulerAngles = new Vector3(0f, 0f, -k * 200f);
            _sack.localScale = Vector3.one * Mathf.Lerp(1f, 0.45f, k);
            if (k >= 1f && !Done)
            {
                Done = true;
                _sack.gameObject.SetActive(false);
                _bounce = 1f;
                ManorKitA.Sfx("thud", 0.6f);
                ManorKitA.Say(_msg, "GONE!");
            }
            return;
        }
        if (_slide >= 0f)
        {
            _slide += dt;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_slide / SlideBack));
            ManorKitA.Move(_sack, Vector2.Lerp(_from, Home, k));
            _sack.localEulerAngles = Vector3.zero;
            SetPower(Mathf.Lerp(_power, 0f, k));
            if (k >= 1f) _slide = -1f;
            return;
        }
        if (pressed && MatchKit.In(mouse, (Vector2)_sack.localPosition, new Vector2(0.8f, 0.95f))) _grab = true;
        if (_grab)
        {
            // nur nach hinten (links und unten) ziehen, hoechstens PullMax weit
            var d = mouse - Home;
            d.x = Mathf.Min(0f, d.x);
            d.y = Mathf.Clamp(d.y, -0.9f, 0.4f);
            if (d.magnitude > PullMax) d = d.normalized * PullMax;
            ManorKitA.Move(_sack, Home + d);
            _sack.localEulerAngles = new Vector3(0f, 0f, d.x * 6f);
            SetPower(d.magnitude / PullMax);
            if (!down)
            {
                _grab = false;
                _from = Home + d;
                if (_power >= Need) { _fly = 0f; ManorKitA.Say(_msg, "HEAVE!"); }
                else if (_power > 0.08f) { _slide = 0f; _red = 1f; Errors++; ManorKitA.Say(_msg, "TOO WEAK, PULL FURTHER"); }
                else { _slide = 0f; }
            }
        }
    }

    // ================================================================

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        if (_mode == 0) TickFill(dt, mouse, down, pressed); else TickThrow(dt, mouse, down, pressed);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            if (_mode == 0)
            {
                foreach (var it in _items) _script.Drag(it.Home, SackAt + new Vector2(0f, 0.2f), 0.35f);
                _script.Wait(Mouth, FlyIn + 0.1f).Arc(Mouth + new Vector2(0f, -0.15f), 0.8f, 0f, -TurnNeed - 60f, 1.6f);
            }
            else _script.Drag(Home, Home + new Vector2(-1.9f, -0.6f), 0.5f).Wait(Home, FlyTime + 1f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
