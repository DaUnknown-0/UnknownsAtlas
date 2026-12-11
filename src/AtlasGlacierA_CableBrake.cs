// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "cablebrake" (Unlock Manifolds, Glacier Gruppe A 11.12.). Drei Bremszangen sitzen am Seil, darunter je ein
// grosser Hebel. Die Lampe zeigt, welcher Hebel als naechster dran ist (Reihenfolge je Runde neu). Den Hebel gegen die
// Feder bis in die Raste ziehen; losgelassen vor der Raste schnappt er zurueck. Rastet er ein, oeffnet sich seine Zange.
// Ein Griff an den falschen Hebel: er klemmt, die Lampe blitzt rot (Fehler).
// Feinschliff 11.12.: task_cablebrake_scene.png (Maschinenraum, Szene im Tafelrahmen), Seil und Rastboegen mit Kontur,
// Lampen mit Fassung.
// Bilder (TaskArt der Karte): task_cablebrake_caliper.png (Zange geschlossen, 140x100), task_cablebrake_open.png (offen),
// task_cablebrake_lever.png (Hebel senkrecht, Drehpunkt unten, 44x170), task_cablebrake_base.png (Lagerbock, 150x90).
// Seil, Rastbogen und Lampen zeichnet der Baustein.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaCableBrakeMechanic : IAtlasMechanic
{
    public string Name => "cablebrake";
    const int N = 3;
    const float Rest = 38f, Lock = -38f, LockAt = -34f, Len = 1.5f, Follow = 360f, Dx = 2.15f;
    const float CableY = 1.35f, LampY = 0.62f, PivotY = -1.6f;

    private readonly Transform[] _lever = new Transform[N];
    private readonly SpriteRenderer[] _closed = new SpriteRenderer[N], _open = new SpriteRenderer[N];
    private readonly GaLamp[] _lamp = new GaLamp[N];
    private readonly float[] _ang = new float[N], _shake = new float[N], _bad = new float[N], _pop = new float[N];
    private readonly bool[] _locked = new bool[N];
    private readonly List<int> _order = new();
    private int _next, _drag = -1;
    private float _t;
    private TextMeshPro _msg;
    private InputScript _script;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            float part = _drag >= 0 && !_locked[_drag] ? Mathf.InverseLerp(Rest, Lock, _ang[_drag]) * 0.9f : 0f;
            return (_next + part) / N;
        }
    }

    private static Vector2 Pivot(int i) => new((i - 1) * Dx, PivotY);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GbKit.Scene(root, "task_cablebrake_scene.png");
        // Tragseil quer ueber die Tafel (Feinschliff 11.12.: mit Kontur und Litzenstrich)
        GaShapes.Rail(root, new Vector2(-3.2f, CableY + 0.04f), new Vector2(3.2f, CableY - 0.04f), new Color(0.4f, 0.41f, 0.46f), 0.1f, 2);
        var lay = MatchKit.Line(root, new Color(0.6f, 0.62f, 0.68f), 0.025f, 3);
        MatchKit.Set(lay, 0, new Vector2(-3.2f, CableY + 0.06f), 3);
        MatchKit.Set(lay, 1, new Vector2(3.2f, CableY - 0.02f), 3);
        for (int i = 0; i < N; i++) _order.Add(i);
        GaKit.Shuffle(_order);
        for (int i = 0; i < N; i++)
        {
            float x = (i - 1) * Dx;
            _closed[i] = GaKit.Pic(root, "task_cablebrake_caliper.png", new Vector2(x, CableY), 4, new Vector2(1.4f, 1.0f), new Color(0.8f, 0.25f, 0.2f));
            _open[i] = GaKit.Pic(root, "task_cablebrake_open.png", new Vector2(x, CableY), 4, new Vector2(1.4f, 1.0f), new Color(0.45f, 0.75f, 0.4f));
            _open[i].gameObject.SetActive(false);
            _lamp[i] = new GaLamp(root, new Vector2(x, LampY), 0.32f, GaKit.LampOff, 5);
            var p = Pivot(i);
            // Rastbogen: Schiene mit Kontur, gruene Raste als Kapsel mit Kontur
            GaShapes.Track(root, p, Len * 0.86f, 90f + Lock - 3f, 90f + Rest + 3f, new Color(0.38f, 0.4f, 0.46f), 0.13f, 3);
            var nm = (GaKit.LeverTip(p, Len * 0.74f, Lock) + GaKit.LeverTip(p, Len * 0.98f, Lock)) / 2f;
            var notch = WmcShapes.Pill(root, nm, new Vector2(0.14f, Len * 0.26f), new Color(0.4f, 0.92f, 0.45f), 4, 0.07f);
            notch.P.Angle = Lock;
            GaKit.Pic(root, "task_cablebrake_base.png", p + new Vector2(0f, 0.12f), 6, new Vector2(1.5f, 0.9f), new Color(0.35f, 0.38f, 0.42f));
            _lever[i] = GaKit.Pivot(root, "task_cablebrake_lever.png", p, new Vector2(0f, Len * 0.55f - 0.1f), 7, new Vector2(0.42f, Len * 1.12f),
                new Color(0.85f, 0.2f, 0.18f));
            _ang[i] = Rest;
        }
        _msg = GaKit.Head(root, "PULL THE LIT LEVER INTO THE NOTCH");
        Show();
    }

    private void Show()
    {
        bool blink = Mathf.Repeat(_t * 2.5f, 1f) < 0.6f;
        for (int i = 0; i < N; i++)
        {
            float shake = _shake[i] > 0f ? Mathf.Sin(_t * 80f) * 5f * _shake[i] : 0f;
            GaKit.Rotate(_lever[i], _ang[i] + shake);
            bool isNext = !Done && _next < N && _order[_next] == i;
            Color c = _locked[i] ? GaKit.LampGo : isNext ? (blink ? GaKit.LampNext : new Color(0.6f, 0.5f, 0.2f)) : GaKit.LampOff;
            if (_bad[i] > 0f) c = Color.Lerp(c, GaKit.LampBad, _bad[i]);
            _lamp[i].Color = c;
            float s = 1f + Mathf.Sin(Mathf.Clamp01(_pop[i]) * Mathf.PI) * 0.12f;
            _open[i].transform.localScale = new Vector3(s, s, 1f);
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        for (int i = 0; i < N; i++)
        {
            _shake[i] = Mathf.Max(0f, _shake[i] - dt * 3f);
            _bad[i] = Mathf.Max(0f, _bad[i] - dt * 2f);
            if (_pop[i] > 0f && _pop[i] < 1f) _pop[i] = Mathf.Min(1f, _pop[i] + dt / 0.25f);
        }
        if (Done) { Show(); return; }

        if (pressed && _drag < 0)
        {
            for (int i = 0; i < N; i++)
            {
                if (_locked[i]) continue;
                var tip = GaKit.LeverTip(Pivot(i), Len, _ang[i]);
                if (Vector2.Distance(mouse, tip) > 0.55f && Vector2.Distance(mouse, GaKit.LeverTip(Pivot(i), Len * 0.6f, _ang[i])) > 0.35f) continue;
                if (_order[_next] != i)
                {
                    // falscher Hebel: klemmt
                    _shake[i] = 1f;
                    _bad[i] = 1f;
                    Errors++;
                    GaKit.Sfx("spark", 0.45f);
                    GaKit.Say(_msg, "NOT THAT ONE: WATCH THE LAMPS");
                }
                else _drag = i;
                break;
            }
        }
        for (int i = 0; i < N; i++)
        {
            if (_locked[i]) continue;
            if (i == _drag && down)
            {
                float want = Mathf.Clamp(GaKit.LeverAngle(Pivot(i), mouse), Lock, Rest);
                _ang[i] = Mathf.MoveTowards(_ang[i], want, Follow * dt);
                if (_ang[i] <= LockAt)
                {
                    _ang[i] = Lock;
                    _locked[i] = true;
                    _drag = -1;
                    _closed[i].gameObject.SetActive(false);
                    _open[i].gameObject.SetActive(true);
                    _pop[i] = 0.01f;
                    GaKit.Sfx("click", 0.6f);
                    GaKit.Sfx("pop", 0.45f);
                    _next++;
                    if (_next >= N)
                    {
                        Done = true;
                        GaKit.Say(_msg, "BRAKES RELEASED");
                    }
                    else GaKit.Say(_msg, "NEXT ONE");
                }
                continue;
            }
            if (i == _drag) _drag = -1;
            // Feder: zurueck in die Ruhelage
            if (_ang[i] < Rest)
            {
                bool far = _ang[i] < Rest - 15f;
                _ang[i] = Mathf.MoveTowards(_ang[i], Rest, 420f * dt);
                if (far && _ang[i] >= Rest - 0.01f) { GaKit.Sfx("thud", 0.4f); GaKit.Say(_msg, "ALL THE WAY INTO THE NOTCH"); }
            }
        }
        Show();
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            foreach (int i in _order)
                _script.Arc(Pivot(i), Len * 0.95f, 90f + Rest, Lock - Rest - 6f, 0.5f).Wait(Pivot(i), 0.15f);
            _script.Wait(Vector2.zero, 1f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
