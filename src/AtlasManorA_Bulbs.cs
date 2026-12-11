// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "bulbs" (Fix Wiring, Gruppe A 10.12.). Eine Kette mit acht Birnen haengt am Gelaender; der Stecker sitzt je Runde
// links oder rechts, und ab der defekten Birne (vom Stecker aus gezaehlt) ist alles dunkel. Ein Klick testet eine Birne (sie
// flackert kurz, die defekte spruht einen Funken). Die defekte herausziehen und eine Ersatzbirne aus der Schachtel in die
// leere Fassung ziehen; dann leuchtet die Kette bis zur naechsten defekten. Im dritten Schritt sind zwei Birnen defekt.
// Bilder (TaskArt der Karte): task_bulbs_rail.png (Gelaender mit Gruen, 680x124), task_bulbs_bulb.png (Birne hell, zum
// Einfaerben, 30x60), task_bulbs_dead.png (durchgebrannt, 30x60), task_bulbs_cap.png (Fassung, 30x26),
// task_bulbs_box.png (Ersatzschachtel, 150x90), task_bulbs_plug.png (Stecker, 50x40).

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class BulbsMechanic : IAtlasMechanic
{
    public string Name => "bulbs";
    const int Count = 8;
    const float X0 = -2.8f, Dx = 0.8f, Hang = 0.34f, Reach = 0.34f, Pull = 0.75f, Flicker = 0.45f;
    static readonly Vector2 RailAt = new(0f, 0.67f), BoxAt = new(2.25f, -1.5f);
    static readonly Color[] Hue =
    {
        new(1f, 0.3f, 0.25f), new(0.35f, 0.9f, 0.4f), new(1f, 0.8f, 0.25f), new(0.35f, 0.6f, 1f), new(1f, 0.55f, 0.2f),
    };

    private enum State { Good, Dead, Empty }

    private readonly State[] _state = new State[Count];
    private readonly SpriteRenderer[] _bulb = new SpriteRenderer[Count], _glow = new SpriteRenderer[Count];
    private readonly Vector2[] _socket = new Vector2[Count];
    private readonly float[] _flick = new float[Count], _spin = new float[Count];
    private readonly bool[] _tested = new bool[Count];
    private readonly List<int> _order = new();                  // Birnen vom Stecker aus
    private readonly List<int> _defects = new();
    private readonly List<(Transform T, Vector2 V, float Age)> _falling = new();
    private Sprite _good, _dead;
    private SpriteRenderer _box;
    private Transform _root, _held;
    private int _heldFrom = -1, _fixedCount;                    // -1 = Ersatzbirne aus der Schachtel
    private bool _plainBulbs;
    private TextMeshPro _msg;
    private InputScript _script;
    private float _t, _doneT = -1f, _hint;

    public bool Done { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            float p = _fixedCount;
            foreach (int d in _defects) if (_state[d] == State.Empty) p += 0.5f;
            return p / Mathf.Max(1, _defects.Count);
        }
    }

    private static float WireY(float x) => 0.92f - 0.2f * Mathf.Abs(Mathf.Sin(Mathf.PI * (x + 3.2f) / 3.2f));

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        ManorKitA.Pic(root, "task_bulbs_rail.png", RailAt, 1, new Vector2(6.8f, 1.24f), new Color(0.3f, 0.45f, 0.3f));

        // Kabel der Kette
        var wire = MatchKit.Line(root, new Color(0.12f, 0.22f, 0.12f), 0.05f, 3, 33);
        for (int i = 0; i <= 32; i++) { float x = Mathf.Lerp(-3.2f, 3.2f, i / 32f); MatchKit.Set(wire, i, new Vector2(x, WireY(x)), 3); }

        bool fromLeft = Random.value < 0.5f;
        var plug = ManorKitA.Pic(root, "task_bulbs_plug.png", new Vector2(fromLeft ? -3.1f : 3.1f, WireY(fromLeft ? -3.2f : 3.2f) - 0.05f), 4,
            new Vector2(0.5f, 0.4f), new Color(0.25f, 0.25f, 0.28f));
        if (!fromLeft) plug.flipX = true;
        for (int i = 0; i < Count; i++) _order.Add(fromLeft ? i : Count - 1 - i);

        // defekte Birnen (Lage vom Stecker aus): eine, im dritten Schritt zwei; nie die erste, damit man den Anfang leuchten sieht
        if (ctx.Step >= 2)
        {
            int a = Random.Range(1, Count - 2), b = Random.Range(a + 1, Count);
            _defects.Add(_order[a]); _defects.Add(_order[b]);
        }
        else _defects.Add(_order[Random.Range(1, Count)]);

        _plainBulbs = !ManorKitA.Has("task_bulbs_bulb.png");
        if (!_plainBulbs)
        {
            _good = AtlasAssets.TaskSprite("task_bulbs_bulb.png", 100f, new Vector2(0.5f, 0.5f));
            _dead = ManorKitA.Has("task_bulbs_dead.png") ? AtlasAssets.TaskSprite("task_bulbs_dead.png", 100f, new Vector2(0.5f, 0.5f)) : _good;
        }
        for (int i = 0; i < Count; i++)
        {
            float x = X0 + i * Dx;
            _socket[i] = new Vector2(x, WireY(x));
            ManorKitA.Pic(root, "task_bulbs_cap.png", _socket[i] + new Vector2(0f, -0.06f), 6, new Vector2(0.28f, 0.24f), new Color(0.15f, 0.35f, 0.18f));
            _glow[i] = ManorKitA.Glow(root, BulbPos(i), 0.75f, new Color(1f, 1f, 1f, 0f), 4);
            _state[i] = _defects.Contains(i) ? State.Dead : State.Good;
            _bulb[i] = MakeBulb(root, BulbPos(i), _state[i] == State.Dead);
        }
        _box = ManorKitA.Pic(root, "task_bulbs_box.png", BoxAt, 5, new Vector2(1.5f, 0.9f), new Color(0.75f, 0.6f, 0.4f));
        MatchKit.Text(root, BoxAt + new Vector2(-1.45f, 0f), "SPARES", 1.7f, Color.white, 6);
        _msg = ManorKitA.Head(root, "FIND THE BROKEN BULB");
        Paint();
    }

    private Vector2 BulbPos(int i) => _socket[i] + new Vector2(0f, -Hang);

    private SpriteRenderer MakeBulb(Transform parent, Vector2 pos, bool dead)
    {
        SpriteRenderer sr;
        if (_plainBulbs) sr = ManorKitA.Pic(parent, "task_bulbs_bulb.png", pos, 7, new Vector2(0.3f, 0.6f), Color.white);
        else
        {
            sr = AtlasTaskKit.Sprite(parent, "task_bulbs_bulb.png", 100f, pos, 7);
            if (dead) sr.sprite = _dead;
        }
        return sr;
    }

    /// <summary>Leuchtet Birne i? Strom fliesst vom Stecker bis zur ersten defekten oder leeren Fassung.</summary>
    private bool Lit(int i)
    {
        foreach (int k in _order)
        {
            if (_state[k] != State.Good) return false;
            if (k == i) return true;
        }
        return false;
    }

    private void Paint()
    {
        for (int i = 0; i < Count; i++)
        {
            var b = _bulb[i];
            if (b == null) { _glow[i].color = new Color(1f, 1f, 1f, 0f); continue; }
            bool on = Lit(i);
            if (_flick[i] > 0f) on = Mathf.Repeat(_flick[i], 0.12f) < 0.06f ? !on : on;
            if (Done) on = Mathf.Repeat(_t * 3f + i * 0.37f, 1f) < 0.85f;
            var hue = Hue[i % Hue.Length];
            if (_state[i] == State.Dead) b.color = _tested[i] ? new Color(0.45f, 0.38f, 0.33f) : new Color(0.36f, 0.36f, 0.4f);
            else b.color = on ? Color.Lerp(hue, Color.white, 0.25f) : new Color(hue.r * 0.32f, hue.g * 0.32f, hue.b * 0.32f + 0.05f);
            _glow[i].color = on && _state[i] == State.Good ? new Color(hue.r, hue.g, hue.b, 0.35f) : new Color(1f, 1f, 1f, 0f);
            float sp = _spin[i];
            b.transform.localEulerAngles = new Vector3(0f, 0f, sp > 0f ? Mathf.Sin(sp * 40f) * 18f * sp : 0f);
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        for (int i = 0; i < Count; i++)
        {
            _flick[i] = Mathf.Max(0f, _flick[i] - dt);
            _spin[i] = Mathf.Max(0f, _spin[i] - dt * 2.5f);
        }
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var (t, v, age) = _falling[i];
            age += dt;
            v += new Vector2(0f, -9f * dt);
            t.localPosition += new Vector3(v.x * dt, v.y * dt, 0f);
            t.localEulerAngles += new Vector3(0f, 0f, 300f * dt);
            _falling[i] = (t, v, age);
            if (age > 0.9f) { Object.Destroy(t.gameObject); _falling.RemoveAt(i); }
        }
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) ManorKitA.Say(_msg, Empty() >= 0 ? "SCREW IN A SPARE" : "FIND THE BROKEN BULB"); }
        Paint();
        if (Done) return;

        if (pressed && _held == null)
        {
            int hit = -1;
            float best = Reach;
            for (int i = 0; i < Count; i++)
            {
                if (_bulb[i] == null) continue;
                float d = Vector2.Distance(mouse, BulbPos(i));
                if (d < best) { best = d; hit = i; }
            }
            if (hit >= 0)
            {
                if (_state[hit] == State.Good) { _flick[hit] = Flicker; Say("THIS ONE WORKS"); }
                else
                {
                    // die defekte: Funke, dann laesst sie sich herausziehen
                    _tested[hit] = true;
                    _held = _bulb[hit].transform;
                    _heldFrom = hit;
                    _spin[hit] = 1f;
                    var spark = ManorKitA.Glow(_root, BulbPos(hit), 0.6f, new Color(1f, 0.95f, 0.7f, 0.9f), 9);
                    _falling.Add((spark.transform, new Vector2(0f, 3f), 0.5f));
                    ManorKitA.Sfx("spark", 0.4f);
                    Say("BURNT OUT! PULL IT OUT");
                }
            }
            else if (MatchKit.In(mouse, BoxAt, new Vector2(0.8f, 0.5f)) && Empty() >= 0)
            {
                _held = MakeBulb(_root, mouse, false).transform;
                _heldFrom = -1;
                MatchKit.SetZ(_held, 9);
                _held.GetComponent<SpriteRenderer>().sortingOrder = 9;
            }
        }
        if (_held == null) return;

        if (_heldFrom >= 0)
        {
            // herausziehen: folgt der Maus, dreht sich los
            var home = BulbPos(_heldFrom);
            var off = mouse - home;
            ManorKitA.Move(_held, home + off);
            _held.localEulerAngles = new Vector3(0f, 0f, Mathf.Clamp(off.magnitude / Pull, 0f, 1f) * 200f);
            if (down) return;
            if (off.magnitude >= Pull)
            {
                _state[_heldFrom] = State.Empty;
                _falling.Add((_held, new Vector2(off.x * 2f, 1f), 0f));
                _bulb[_heldFrom] = null;
                ManorKitA.Sfx("click", 0.5f);
                Say("SCREW IN A SPARE");
            }
            else { ManorKitA.Move(_held, home); _held.localEulerAngles = Vector3.zero; }
            _held = null;
            _heldFrom = -1;
            return;
        }

        // Ersatzbirne in eine leere Fassung
        _held.GetComponent<SpriteRenderer>().color = Color.white;
        ManorKitA.Move(_held, mouse);
        if (down) return;
        int slot = -1;
        for (int i = 0; i < Count; i++) if (_state[i] == State.Empty && Vector2.Distance(mouse, BulbPos(i)) < 0.5f) slot = i;
        if (slot >= 0)
        {
            ManorKitA.Move(_held, BulbPos(slot));
            MatchKit.SetZ(_held, 7);
            _held.GetComponent<SpriteRenderer>().sortingOrder = 7;
            _bulb[slot] = _held.GetComponent<SpriteRenderer>();
            _state[slot] = State.Good;
            _spin[slot] = 1f;
            _fixedCount++;
            ManorKitA.Sfx("pop", 0.55f);
            bool all = true;
            for (int i = 0; i < Count; i++) if (_state[i] != State.Good) all = false;
            if (all) { Done = true; ManorKitA.Say(_msg, "MERRY AND BRIGHT"); }
            else Say("ANOTHER ONE IS BROKEN");
        }
        else _falling.Add((_held, new Vector2(0f, 0.5f), 0.3f));
        _held = null;
    }

    private void Say(string text) { ManorKitA.Say(_msg, text); _hint = 1.4f; }

    private int Empty()
    {
        for (int i = 0; i < Count; i++) if (_state[i] == State.Empty) return i;
        return -1;
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            // ein Test an einer leuchtenden Birne, dann jede defekte (vom Stecker aus) tauschen
            _script.Tap(BulbPos(_order[0])).Wait(BulbPos(_order[0]), 0.3f);
            foreach (int k in _order)
            {
                if (!_defects.Contains(k)) continue;
                var p = BulbPos(k);
                _script.Drag(p, p + new Vector2(0.35f, -0.9f), 0.3f).Wait(p, 0.15f).Drag(BoxAt, p, 0.4f).Wait(p, 0.2f);
            }
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
