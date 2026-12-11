// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "sweep" (10.12.2026), "Sweep the Chimney" (Clean O2 Filter in Hollowmere Winter): Blick von unten in den Schacht.
// Die Buerste sitzt auf einer Stange und wird in drei kraeftigen Zuegen nach oben geschoben (Stange fassen, von unten nach
// oben ziehen, bis die Buerste oben anstoesst). Jeder Zug raeumt ein Drittel des Russes, er rieselt herunter; beim letzten Zug
// fallen ein alter Stiefel und ein Wunschzettel in die Asche. Ein halber Zug bringt nichts, kostet aber nichts.
// Clean O2 Filter zaehlt intern versteckte Unterschritte; AtlasMinigame.CompleteStep schliesst sie alle ab (ShowTaskStep aus).
// Bilder: task_sweep_shaft, _soot, _brush, _ash, _boot, _wishlist (.png); jedes darf fehlen.

using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class MbSweepMechanic : IAtlasMechanic
{
    public string Name => "sweep";
    const int Strokes = 3;
    const float PoleX = -0.5f, Rest = -1.5f, Top = -0.1f, Gain = 1.0f, PoleBottom = -2.25f, FallTime = 0.7f;
    static readonly Vector2 ShaftAt = new(-0.5f, -0.05f), AshAt = new(-0.5f, -1.8f);
    // Blick von unten: der Schacht laeuft zur Bildmitte (Oeffnung) zusammen, der Russ sitzt als Ringe darum, je tiefer, desto kleiner
    static readonly float[] SootScale = { 1.0f, 0.66f, 0.4f };
    static readonly Vector2 BootTo = new(-1.35f, -1.72f), ListTo = new(0.5f, -1.8f);

    private Transform _root;
    private readonly MbPart[] _soot = new MbPart[Strokes];
    private readonly float[] _sootA = { 1f, 1f, 1f };
    private MbPart _brush, _boot, _list;
    private SpriteRenderer _pole;
    private TextMeshPro _msg;
    private readonly MbBits _bits = new();
    private InputScript _script;

    private int _done;
    private bool _grab, _counted;
    private float _y = Rest, _pressY, _pressBrush, _t, _fall = -1f, _bump;

    public float Progress => Done ? 1f : _done / (float)Strokes;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        var shaft = MbKit.Part(root, "task_sweep_shaft.png", ShaftAt, 1, new Vector2(3.7f, 4.2f), new Color(0.36f, 0.24f, 0.2f));
        if (shaft.Plain)
            MbKit.Glow(root, ShaftAt, 0.9f, new Color(0.85f, 0.9f, 1f, 0.9f), 2);     // Himmel oben im Schacht
        for (int i = 0; i < Strokes; i++)
        {
            _soot[i] = MbKit.Part(root, "task_sweep_soot.png", ShaftAt, 3 + (Strokes - i), new Vector2(3.4f, 3.4f),
                new Color(0.08f, 0.07f, 0.07f, 0.45f), true);
            _soot[i].Scale = SootScale[i];
        }
        _pole = MatchKit.Box(root, new Vector2(PoleX, (PoleBottom + Rest) / 2f), new Vector2(0.13f, Rest - PoleBottom), new Color(0.5f, 0.34f, 0.18f), 8);
        _brush = MbKit.Part(root, "task_sweep_brush.png", new Vector2(PoleX, Rest), 9, new Vector2(1.2f, 0.9f), new Color(0.15f, 0.13f, 0.12f), true,
            new Vector2(0.5f, 0.35f));
        _boot = MbKit.Part(root, "task_sweep_boot.png", new Vector2(-1.1f, 2.6f), 11, new Vector2(0.75f, 0.75f), new Color(0.35f, 0.22f, 0.15f));
        _list = MbKit.Part(root, "task_sweep_wishlist.png", new Vector2(0.3f, 2.6f), 11, new Vector2(0.6f, 0.75f), new Color(0.95f, 0.92f, 0.82f));
        _boot.Shown = _list.Shown = false;
        MbKit.Part(root, "task_sweep_ash.png", AshAt, 10, new Vector2(3.0f, 0.55f), new Color(0.45f, 0.43f, 0.42f));
        _msg = MbKit.Msg(root, "PUSH THE BRUSH UP");
        ShowBrush();
    }

    private void ShowBrush()
    {
        _brush.Pos = new Vector2(PoleX + Mathf.Sin(_t * 40f) * 0.03f * _bump, _y);
        // Die Buerste wird zur Oeffnung hin kleiner (Blick von unten)
        float k = Mathf.InverseLerp(Rest, Top, _y);
        _brush.Scale = Mathf.Lerp(1f, 0.4f, k);
        MbKit.Fit(_pole, new Vector2(PoleX, (PoleBottom + _y) / 2f), new Vector2(Mathf.Lerp(0.13f, 0.09f, k), _y - PoleBottom));
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt, 3.2f);
        _bump = Mathf.Max(0f, _bump - dt * 3f);
        for (int i = 0; i < Strokes; i++)
            if (i < _done && _sootA[i] > 0f) { _sootA[i] = Mathf.Max(0f, _sootA[i] - dt * 2.5f); _soot[i].Alpha(_sootA[i]); }
        if (_fall >= 0f) Fall(dt);
        if (Done) { _y = Mathf.MoveTowards(_y, Rest, dt * 6f); ShowBrush(); return; }

        if (pressed && Mathf.Abs(mouse.x - PoleX) < 0.5f && mouse.y > PoleBottom - 0.1f && mouse.y < _y + 0.45f)
        {
            _grab = true;
            _counted = false;
            _pressY = mouse.y;
            _pressBrush = _y;
        }
        if (!down) _grab = false;
        if (_grab)
        {
            _y = Mathf.Clamp(_pressBrush + (mouse.y - _pressY) * Gain, Rest, Top);
            if (Random.value < dt * 10f && _y > Rest + 0.3f) Soot(new Vector2(PoleX + Random.Range(-0.4f, 0.4f), _y + 0.2f), 0.6f);
            // gehalten wieder unten: der naechste Stoss zaehlt auch ohne Loslassen ("PULL IT BACK DOWN" lud genau dazu ein; RV2)
            if (_counted && _y <= Rest + 0.3f) _counted = false;
            if (!_counted && _y >= Top - 0.02f)
            {
                _counted = true;
                _bump = 1f;
                Stroke();
                if (Done) return;
            }
        }
        else _y = Mathf.MoveTowards(_y, Rest, dt * 6f);
        ShowBrush();
        MbKit.Say(_msg, _grab && _counted ? "PULL IT BACK DOWN" : _done == 0 ? "PUSH THE BRUSH UP" : "AGAIN, HARD");
    }

    private void Soot(Vector2 p, float life)
    {
        var b = MatchKit.Box(_root, p, Vector2.one * Random.Range(0.04f, 0.09f), new Color(0.07f, 0.06f, 0.06f, 0.9f), 12);
        _bits.Add(b, new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(-0.6f, 0.1f)), life + Random.Range(0f, 0.4f));
    }

    private void Stroke()
    {
        _done++;
        float r = 1.5f * SootScale[_done - 1];
        for (int k = 0; k < 22; k++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Soot(ShaftAt + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * Random.Range(0.8f, 1.05f), 0.9f);
        }
        if (_done < Strokes) return;
        Done = true;
        _fall = 0f;
        _boot.Shown = _list.Shown = true;
        MbKit.Say(_msg, "WHAT FELL OUT?");
    }

    /// <summary>Stiefel und Wunschzettel fallen in die Asche (Zettel schaukelt).</summary>
    private void Fall(float dt)
    {
        _fall = Mathf.Min(1f, _fall + dt / FallTime);
        float k = _fall * _fall;
        // aus der Oeffnung auf den Betrachter zu: wachsen beim Fallen
        _boot.Pos = Vector2.Lerp(ShaftAt + new Vector2(-0.1f, 0.05f), BootTo, k);
        _boot.Scale = Mathf.Lerp(0.3f, 1f, k);
        _boot.Rot = Mathf.Lerp(-30f, 12f, _fall);
        float kl = Mathf.Clamp01(_fall * 0.95f);
        _list.Pos = Vector2.Lerp(ShaftAt + new Vector2(0.1f, 0.05f), ListTo, kl * kl) + new Vector2(Mathf.Sin(_fall * 9f) * 0.25f * (1f - _fall), 0f);
        _list.Scale = Mathf.Lerp(0.3f, 1f, kl);
        _list.Rot = Mathf.Sin(_fall * 9f) * 25f * (1f - _fall) - 8f;
        if (_fall >= 1f)
        {
            for (int k2 = 0; k2 < 8; k2++)
            {
                var g = MbKit.Glow(_root, BootTo + new Vector2(Random.Range(-0.3f, 0.3f), 0f), 0.3f, new Color(0.6f, 0.58f, 0.56f, 0.6f), 12);
                _bits.Add(g, new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(0.2f, 0.6f)), 0.45f);
            }
            _fall = -1f;
        }
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            var a = new Vector2(PoleX, -1.7f);
            var b = a + new Vector2(0f, (Top - Rest) / Gain + 0.25f);
            for (int i = 0; i < Strokes; i++) _script.Drag(a, b, 0.32f).Wait(a, 0.45f);
            _script.Wait(a, 1f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
