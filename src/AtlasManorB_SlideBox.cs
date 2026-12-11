// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "slidebox" (10.12.2026), "Open the Puzzle Box" (Unlock Manifolds in Hollowmere Winter): vier Riegel an der
// Vorderseite einer Raetselkiste, immer nur einer ist frei, seine Gravur glimmt. Den freien Riegel zur Seite schieben, er
// rastet ein und gibt den naechsten frei. Wer an einem anderen zieht, laesst alles zurueckschnappen. Die Reihenfolge ist je
// Runde neu. Am Ende springt der Deckel auf, darin dreht sich eine Spieluhr-Figur.
// Bilder: task_slidebox_box, _lid, _bolt, _figure, _rune0 .. _rune3 (.png); jedes darf fehlen.

using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class MbSlideBoxMechanic : IAtlasMechanic
{
    public string Name => "slidebox";
    const int N = 4;
    const float Travel = 0.55f, WrongPull = 0.16f, OpenTime = 0.3f;
    static readonly Vector2 BoxAt = new(-0.3f, -0.4f), LidAt = new(-0.3f, 1.12f), FigureAt = new(-0.3f, 0.75f);
    static readonly Vector2[] Home = { new(-1.0f, 0.15f), new(0.4f, 0.15f), new(-1.0f, -0.85f), new(0.4f, -0.85f) };
    static readonly Vector2[] Dir = { Vector2.left, Vector2.right, Vector2.left, Vector2.right };
    static readonly Vector2 BoltSize = new(1.2f, 0.38f);
    static readonly Color RuneOff = new(0.42f, 0.3f, 0.2f), RuneOn = new(1f, 0.85f, 0.45f);
    // Feinschliff MF: Rune dunkel auf hellem Siegel (vorher duenne dunkle Linien auf Gold), leuchtend: Glutrot auf hellem Gelb
    static readonly Color SealOff = new(0.95f, 0.9f, 0.76f), SealOn = new(1f, 0.95f, 0.6f), InkOff = new(0.3f, 0.17f, 0.1f), InkOn = new(0.9f, 0.3f, 0.08f);

    private Transform _root;
    private readonly int[] _order = new int[N];
    private readonly MbPart[] _bolt = new MbPart[N];
    private readonly SpriteRenderer[] _rune = new SpriteRenderer[N], _glow = new SpriteRenderer[N], _seal = new SpriteRenderer[N];
    private readonly float[] _pos = new float[N], _rattle = new float[N];
    private MbPart _lid, _figure;
    private SpriteRenderer _shine;
    private TextMeshPro _msg;
    private readonly MbBits _bits = new();
    private InputScript _script;

    private int _next, _grab = -1;
    private bool _wrongThisPress;
    private Vector2 _pressAt;
    private float _t, _open = -1f, _snap;

    public float Progress => Done ? 1f : _next / (float)N;
    public bool Done { get; private set; }
    public int Errors { get; private set; }

    private int Free => _next < N ? _order[_next] : -1;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        var rnd = MbKit.RoundRandom(5150);
        for (int i = 0; i < N; i++) _order[i] = i;
        for (int i = N - 1; i > 0; i--) { int j = rnd.Next(i + 1); (_order[i], _order[j]) = (_order[j], _order[i]); }

        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        _shine = MbKit.Glow(root, FigureAt + new Vector2(0f, 0.2f), 2.6f, new Color(1f, 0.9f, 0.6f, 0f), 1);
        _figure = MbKit.Part(root, "task_slidebox_figure.png", FigureAt + new Vector2(0f, -0.9f), 2, new Vector2(0.6f, 1.0f), new Color(0.85f, 0.9f, 1f),
            pivot: new Vector2(0.5f, 0f));
        _figure.Shown = false;
        MbKit.Part(root, "task_slidebox_box.png", BoxAt, 3, new Vector2(4.2f, 2.7f), new Color(0.45f, 0.28f, 0.16f));
        _lid = MbKit.Part(root, "task_slidebox_lid.png", LidAt, 4, new Vector2(4.4f, 0.55f), new Color(0.55f, 0.35f, 0.2f), pivot: new Vector2(0.06f, 0.3f));
        _lid.Pos = LidAt + new Vector2(-2.2f + 0.06f * 4.4f, -0.2f * 0.55f);
        for (int i = 0; i < N; i++)
        {
            // Nut: zeigt, wohin der Riegel geht
            var groove = Home[i] + Dir[i] * (Travel / 2f);
            WmcShapes.Pill(root, groove, new Vector2(BoltSize.x + Travel + 0.1f, BoltSize.y + 0.1f), new Color(0.22f, 0.13f, 0.08f), 5, 0.14f);
            _glow[i] = MbKit.Glow(root, Home[i], 1.0f, new Color(RuneOn.r, RuneOn.g, RuneOn.b, 0f), 6);
            _bolt[i] = MbKit.Part(root, "task_slidebox_bolt.png", Home[i], 7, BoltSize, new Color(0.7f, 0.55f, 0.3f));
            string rune = $"task_slidebox_rune{i}.png";
            bool art = MbKit.Has(rune);
            if (art) _seal[i] = WmcShapes.Pill(_bolt[i].T, Vector2.zero, new Vector2(0.5f, 0.32f), SealOff, 8, 0.12f).P.R;
            _rune[i] = art ? AtlasTaskKit.Sprite(_bolt[i].T, rune, 100f, Vector2.zero, 9)
                           : MatchKit.Symbol(_bolt[i].T, Vector2.zero, i, 0.26f, RuneOff, 8);
            if (art) _rune[i].transform.localScale = Vector3.one * 0.36f;
        }
        _msg = MbKit.Msg(root, "SLIDE THE GLOWING BOLT");
        Show();
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt, 3f);
        if (_open >= 0f) Open(dt);
        if (Done) { Show(); return; }
        _snap = Mathf.Max(0f, _snap - dt);
        for (int i = 0; i < N; i++) _rattle[i] = Mathf.Max(0f, _rattle[i] - dt);

        if (pressed)
        {
            _grab = -1;
            _wrongThisPress = false;
            for (int i = 0; i < N; i++)
                if (MatchKit.In(mouse, Home[i] + Dir[i] * _pos[i], BoltSize / 2f + new Vector2(0.05f, 0.08f))) { _grab = i; _pressAt = mouse; }
        }
        if (!down) _grab = -1;

        for (int i = 0; i < N; i++)
        {
            bool locked = IndexOf(i) < _next;
            if (locked) { _pos[i] = Mathf.MoveTowards(_pos[i], Travel, dt * 6f); continue; }
            if (i == _grab && i == Free)
            {
                float d = Vector2.Dot(mouse - _pressAt, Dir[i]);
                _pos[i] = Mathf.Clamp(d, 0f, Travel);
                if (_pos[i] >= Travel * 0.9f) Unlock(i);
            }
            else _pos[i] = Mathf.MoveTowards(_pos[i], 0f, dt * (_snap > 0f ? 9f : 4f));
        }
        if (_grab >= 0 && _grab != Free && IndexOf(_grab) >= _next && !_wrongThisPress && Vector2.Dot(mouse - _pressAt, Dir[_grab]) > WrongPull)
        {
            // falscher Riegel: er klemmt, alle offenen schnappen zurueck
            _wrongThisPress = true;
            Errors++;
            _rattle[_grab] = 0.3f;
            _next = 0;
            _snap = 0.3f;
            _grab = -1;
        }
        if (!Done) MbKit.Say(_msg, _snap > 0f ? "SNAP! START AGAIN" : "SLIDE THE GLOWING BOLT");
        Show();
    }

    private int IndexOf(int bolt) => System.Array.IndexOf(_order, bolt);

    private void Unlock(int i)
    {
        _pos[i] = Travel;
        _grab = -1;
        _next++;
        for (int k = 0; k < 4; k++)
        {
            var b = MatchKit.Box(_root, Home[i] + Dir[i] * (Travel + BoltSize.x / 2f), new Vector2(0.04f, 0.04f), new Color(1f, 0.85f, 0.45f), 12);
            _bits.Add(b, new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(0.3f, 1.2f)), 0.35f);
        }
        if (_next < N) return;
        Done = true;
        _open = 0f;
        _figure.Shown = true;
        MbKit.Say(_msg, "IT OPENS!");
    }

    /// <summary>Deckel springt auf, die Figur faehrt hoch und dreht sich.</summary>
    private void Open(float dt)
    {
        _open = Mathf.Min(1f, _open + dt / OpenTime);
        float e = MbKit.Ease(_open);
        _lid.Rot = Mathf.Lerp(0f, 12f, e) + Mathf.Sin(_open * 14f) * 3f * (1f - _open);
        // Figur steigt aus der Kiste; sobald sie ueber dem Kistenrand steht, vor den (nur leicht offenen) Deckel
        _figure.Pos = Vector2.Lerp(FigureAt + new Vector2(0f, -0.9f), FigureAt + new Vector2(0f, 0.2f), e);
        if (_figure.R != null) _figure.R.sortingOrder = _figure.Pos.y >= 0.85f ? 5 : 2;
        _shine.color = new Color(1f, 0.9f, 0.6f, 0.4f * e);
        if (_open >= 1f && _bits != null && Random.value < dt * 6f)
        {
            var g = MbKit.Glow(_root, FigureAt + new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(0.2f, 1.0f)), 0.18f, new Color(1f, 0.95f, 0.7f, 0.9f), 12);
            _bits.Add(g, new Vector2(0f, 0.3f), 0.6f);
        }
    }

    private void Show()
    {
        int free = Free;
        float pulse = 0.75f + 0.25f * Mathf.Sin(_t * 5f);
        for (int i = 0; i < N; i++)
        {
            var p = Home[i] + Dir[i] * _pos[i];
            if (_rattle[i] > 0f) p += new Vector2(Mathf.Sin(_t * 70f) * 0.05f, 0f);
            _bolt[i].Pos = p;
            bool on = i == free && !Done;
            bool opened = IndexOf(i) < _next;
            if (_seal[i] != null)
            {
                _seal[i].color = on ? Color.Lerp(SealOff, SealOn, pulse) : opened ? new Color(0.8f, 0.74f, 0.6f) : SealOff;
                _rune[i].color = on ? Color.Lerp(InkOff, InkOn, pulse) : opened ? new Color(0.5f, 0.4f, 0.3f) : InkOff;
            }
            else _rune[i].color = on ? Color.Lerp(RuneOff, RuneOn, pulse) : opened ? new Color(0.75f, 0.6f, 0.35f) : RuneOff;
            _glow[i].color = new Color(RuneOn.r, RuneOn.g, RuneOn.b, on ? 0.55f * pulse : 0f);
            MbKit.Place(_glow[i], p);
        }
        if (_figure.Shown) _figure.Scale2(Mathf.Cos(_t * 5f) * 0.9f + (Mathf.Cos(_t * 5f) >= 0f ? 0.1f : -0.1f), 1f);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            foreach (int i in _order) _script.Drag(Home[i], Home[i] + Dir[i] * (Travel + 0.2f), 0.25f);
            _script.Wait(Vector2.zero, 1.2f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
