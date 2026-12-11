// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "snowcannon" (Clear Asteroids, Glacier Gruppe A 11.12.). Blick auf den Hang mit vier aperen Flecken (Lage je Runde
// neu). Die Maus stellt den Wurfbogen der Schneekanone ein (gepunktete Vorschau bis zum Landepunkt, das Rohr dreht mit), ein
// Klick schiesst eine Ladung Schnee. Ein Treffer deckt den Fleck mit Schnee zu; daneben staubt es nur. Nachladen 0,45 s.
// Clear Asteroids zaehlt im Original Treffer; AtlasMinigame behandelt das ganze Minispiel als eine Aufgabe.
// Bilder (TaskArt der Karte): task_snowcannon_slope.png (Hang, 640x380), task_snowcannon_base.png (Gestell, 130x100),
// task_snowcannon_barrel.png (Rohr waagrecht, Drehpunkt links, 130x50), task_snowcannon_patch.png (aperer Fleck, 100x55),
// task_snowcannon_snow.png (Schneedecke ueber dem Fleck, 110x60). Vorschaupunkte und Schneeball zeichnet der Baustein.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaSnowCannonMechanic : IAtlasMechanic
{
    public string Name => "snowcannon";
    const int N = 4, Dots = 14;
    const float HitR = 0.5f, Fly = 0.45f, Reload = 0.45f, BarrelLen = 1.0f;
    static readonly Vector2 BaseAt = new(-2.55f, -1.58f), Pivot = new(-2.5f, -1.3f);
    static readonly Vector2 AreaMin = new(-1.5f, -1.35f), AreaMax = new(2.55f, 1.15f);

    private Transform _root, _barrel, _ball;
    private readonly List<(Vector2 P, SpriteRenderer Patch, SpriteRenderer Snow, bool Hit, float Pop)> _spots = new();
    private readonly SpriteRenderer[] _dots = new SpriteRenderer[Dots];
    private readonly GaBits _bits = new();
    private TextMeshPro _msg;
    private InputScript _script;
    private float _fly = -1f, _reload, _t, _end = -1f;
    private Vector2 _from, _to, _aim;
    private float _h;
    private int _hits;
    private Vector3 _barrelScale = Vector3.one;   // verwaltet mitgefuehrt (Pruefung 11.12.: nicht je Frame zurueckzulesen)

    public bool Done { get; private set; }
    public float Progress => Done ? 1f : _hits / (float)N;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GaKit.Pic(root, "task_snowcannon_slope.png", new Vector2(0f, -0.1f), 1, new Vector2(6.4f, 3.8f), new Color(0.85f, 0.9f, 0.96f));
        // Flecken: zufaellig im Hang, mit Abstand zueinander
        var pts = new List<Vector2>();
        for (int guard = 0; guard < 400 && pts.Count < N; guard++)
        {
            var p = new Vector2(Random.Range(AreaMin.x, AreaMax.x), Random.Range(AreaMin.y, AreaMax.y));
            bool ok = Vector2.Distance(p, Pivot) > 1.6f;
            foreach (var q in pts) if (Vector2.Distance(p, q) < 1.25f) ok = false;
            if (ok) pts.Add(p);
        }
        while (pts.Count < N) pts.Add(new Vector2(-1f + pts.Count * 1.2f, 0.4f * (pts.Count % 2)));
        foreach (var p in pts)
        {
            var patch = GaKit.Pic(root, "task_snowcannon_patch.png", p, 2, new Vector2(1.0f, 0.55f), new Color(0.5f, 0.36f, 0.22f));
            var snow = GaKit.Pic(root, "task_snowcannon_snow.png", p + new Vector2(0f, 0.03f), 3, new Vector2(1.1f, 0.6f), Color.white);
            snow.gameObject.SetActive(false);
            _spots.Add((p, patch, snow, false, -1f));
        }
        for (int i = 0; i < Dots; i++) _dots[i] = MatchKit.Symbol(root, Pivot, 2, 0.1f, new Color(1f, 1f, 1f, 0.85f), 9);
        GaKit.Pic(root, "task_snowcannon_base.png", BaseAt, 6, new Vector2(1.3f, 1.0f), new Color(0.35f, 0.4f, 0.48f));
        _barrel = GaKit.Pivot(root, "task_snowcannon_barrel.png", Pivot, new Vector2(BarrelLen * 0.5f, 0f), 7, new Vector2(BarrelLen + 0.3f, 0.5f),
            new Color(0.75f, 0.78f, 0.82f));
        _ball = MatchKit.Symbol(root, Pivot, 2, 0.3f, Color.white, 10).transform;
        _ball.gameObject.SetActive(false);
        _aim = new Vector2(0.5f, 0f);
        _msg = GaKit.Head(root, "AIM AT THE BARE PATCHES AND CLICK");
        Aim(_aim);
    }

    /// <summary>Bogen vom Rohrende zum Landepunkt; das Rohr zeigt in die Abflugrichtung.</summary>
    private void Aim(Vector2 target)
    {
        _to = new Vector2(Mathf.Clamp(target.x, AreaMin.x - 0.3f, AreaMax.x + 0.2f), Mathf.Clamp(target.y, AreaMin.y - 0.2f, AreaMax.y + 0.4f));
        _h = 0.5f + 0.15f * Vector2.Distance(Pivot, _to);
        var dir0 = (_to - Pivot) + new Vector2(0f, 4f * _h);
        float ang = Mathf.Clamp(Mathf.Atan2(dir0.y, dir0.x) * Mathf.Rad2Deg, 15f, 85f);
        GaKit.Rotate(_barrel, ang);
        _from = GaKit.Polar(Pivot, BarrelLen, ang);
        for (int i = 0; i < Dots; i++)
        {
            float s = (i + 1) / (float)(Dots + 1);
            GaKit.Move(_dots[i].transform, ArcAt(s));
        }
    }

    private Vector2 ArcAt(float s) => Vector2.Lerp(_from, _to, s) + new Vector2(0f, _h * 4f * s * (1f - s));

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt);
        _reload = Mathf.Max(0f, _reload - dt);
        for (int i = 0; i < _spots.Count; i++)
        {
            var s = _spots[i];
            if (s.Pop < 0f || s.Pop >= 1f) continue;
            s.Pop = Mathf.Min(1f, s.Pop + dt / 0.3f);
            float k = s.Pop < 0.5f ? Mathf.Lerp(0.3f, 1.15f, s.Pop * 2f) : Mathf.Lerp(1.15f, 1f, (s.Pop - 0.5f) * 2f);
            s.Snow.transform.localScale = new Vector3(k, k, 1f);
            var pc = s.Patch.color; s.Patch.color = new Color(pc.r, pc.g, pc.b, 1f - s.Pop);
            _spots[i] = s;
        }
        if (_fly >= 0f)
        {
            // Ladung im Flug: waechst zur Mitte des Bogens etwas an
            _fly += dt;
            float k = Mathf.Clamp01(_fly / Fly);
            GaKit.Move(_ball, ArcAtShot(k));
            _ball.localScale = Vector3.one * 0.3f * (1f + 0.3f * Mathf.Sin(k * Mathf.PI));
            if (k >= 1f) Land();
        }
        if (Done) { if (_end >= 0f) _end += dt; return; }
        for (int i = 0; i < Dots; i++) _dots[i].color = new Color(1f, 1f, 1f, _reload > 0f ? 0.3f : 0.85f);
        Aim(mouse);
        if (pressed && _fly < 0f && _reload <= 0f)
        {
            _shotFrom = _from; _shotTo = _to; _shotH = _h;
            _fly = 0f;
            _reload = Reload;
            _ball.gameObject.SetActive(true);
            GaKit.Move(_ball, _from);
            _barrelScale = new Vector3(0.88f, 1.1f, 1f);
            GaKit.Sfx("thud", 0.45f);
            _bits.Burst(_root, _from, 5, Color.white, 1.4f, 9, 0.06f, 2f);
        }
        if (_barrelScale != Vector3.one)
        {
            _barrelScale = Vector3.Lerp(_barrelScale, Vector3.one, dt * 10f);
            if ((_barrelScale - Vector3.one).sqrMagnitude < 1e-6f) _barrelScale = Vector3.one;
            _barrel.localScale = _barrelScale;
        }
    }

    private Vector2 _shotFrom, _shotTo;
    private float _shotH;
    private Vector2 ArcAtShot(float s) => Vector2.Lerp(_shotFrom, _shotTo, s) + new Vector2(0f, _shotH * 4f * s * (1f - s));

    private void Land()
    {
        _fly = -1f;
        _ball.gameObject.SetActive(false);
        int hit = -1;
        float best = HitR;
        for (int i = 0; i < _spots.Count; i++)
        {
            if (_spots[i].Hit) continue;
            float d = Vector2.Distance(_spots[i].P, _shotTo);
            if (d < best) { best = d; hit = i; }
        }
        _bits.Burst(_root, _shotTo, hit >= 0 ? 12 : 7, Color.white, hit >= 0 ? 2.2f : 1.4f, 9, 0.08f, 3f);
        if (hit < 0) { GaKit.Sfx("spark", 0.25f); GaKit.Say(_msg, "MISSED: AIM AT A BARE PATCH"); return; }
        var s = _spots[hit];
        s.Hit = true;
        s.Pop = 0.01f;
        s.Snow.gameObject.SetActive(true);
        _spots[hit] = s;
        _hits++;
        GaKit.Sfx("pop", 0.5f);
        if (_hits >= N)
        {
            Done = true;
            _end = 0f;
            foreach (var d in _dots) d.gameObject.SetActive(false);
            GaKit.Say(_msg, "THE PISTE IS WHITE AGAIN");
        }
        else GaKit.Say(_msg, "GOOD SHOT");
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            var last = new Vector2(0.5f, 0f);
            foreach (var s in _spots)
            {
                _script.Seg(last, s.P, 0.3f, false).Tap(s.P).Wait(s.P, Fly + 0.15f);
                last = s.P;
            }
            _script.Wait(last, 1.5f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
