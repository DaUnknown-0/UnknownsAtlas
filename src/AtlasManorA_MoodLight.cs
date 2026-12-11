// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "moodlight" (Calibrate Distributor, Gruppe A 10.12.). Links das Zielbild einer Szene, rechts das Live-Bild. Drei
// Schieber (Key, Fill, Back) aendern das Live-Bild sofort; stimmen beide Bilder ueberein, rastet es ein. Nichts ablesen: jedes
// Bild ist ein dunkles Grundbild mit drei Lichtebenen darueber (Staerke = Schieber), Ziel und Live entstehen aus denselben
// Bildern. Die Lichtebenen werden additiv gemischt, wenn das Spiel einen Additiv-Shader hat, sonst normal ueberblendet.
// Neben jedem Schieber glimmt ein Laempchen, sobald dieser Anteil passt.
// Bilder (TaskArt der Karte): task_moodlight_base.png (dunkle Szene, 300x200), task_moodlight_key.png,
// task_moodlight_fill.png, task_moodlight_back.png (Lichtebenen, gleiche Groesse, Farbe = Licht, Alpha = Reichweite),
// task_moodlight_knob.png (Schieberkappe, 42x56).

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class MoodLightMechanic : IAtlasMechanic
{
    public string Name => "moodlight";
    const int N = 3;
    const float Tol = 0.09f, X0 = -1.15f, X1 = 2.75f;
    static readonly Vector2 TargetAt = new(-1.72f, 0.72f), LiveAt = new(1.72f, 0.72f), FrameSize = new(3.0f, 2.0f);
    static readonly float[] RowY = { -0.85f, -1.33f, -1.81f };
    static readonly string[] Layer = { "task_moodlight_key.png", "task_moodlight_fill.png", "task_moodlight_back.png" };
    static readonly string[] Label = { "KEY", "FILL", "BACK" };
    static readonly Color[] LightCol = { new(1f, 0.72f, 0.35f), new(0.45f, 0.65f, 1f), new(0.55f, 1f, 0.55f) };

    private readonly float[] _target = new float[N], _live = new float[N];
    private readonly Color[] _tint = new Color[N];
    private readonly SpriteRenderer[] _liveLayer = new SpriteRenderer[N], _lamp = new SpriteRenderer[N];
    private readonly Transform[] _knob = new Transform[N];
    private SpriteRenderer _flashL, _flashR;
    private Material _add;
    private int _grab = -1;
    private float _snap = -1f, _t;
    private TextMeshPro _msg;
    private InputScript _script;

    public bool Done { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            float p = 0f;
            for (int i = 0; i < N; i++) p += 1f - Mathf.Clamp01((Mathf.Abs(_live[i] - _target[i]) - Tol) / 0.6f);
            return p / N * 0.9f;
        }
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        // additiver Shader, falls im Spiel vorhanden (sonst normale Ueberblendung)
        try
        {
            var sh = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Particles/Additive");
            if (sh != null) _add = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }
        catch { _add = null; }
        if (AtlasMapShot.AutotestRun) AtlasPlugin.Logger.LogInfo($"[Atlas/Task] moodlight: {(_add != null ? "additive" : "alpha")} light layers");

        for (int i = 0; i < N; i++) _tint[i] = ManorKitA.Has(Layer[i]) ? Color.white : LightCol[i];
        // Werte: Ziel zufaellig, Live deutlich daneben
        for (int i = 0; i < N; i++)
        {
            _target[i] = Random.Range(0.12f, 0.95f);
            do _live[i] = Random.Range(0f, 1f); while (Mathf.Abs(_live[i] - _target[i]) < 0.3f);
        }

        Scene(root, TargetAt, _target, null, out _flashL);
        Scene(root, LiveAt, _live, _liveLayer, out _flashR);
        MatchKit.Text(root, TargetAt + new Vector2(0f, -1.17f), "TARGET", 1.4f, new Color(1f, 0.92f, 0.75f), 6);
        MatchKit.Text(root, LiveAt + new Vector2(0f, -1.17f), "LIVE", 1.4f, new Color(1f, 0.92f, 0.75f), 6);

        for (int i = 0; i < N; i++)
        {
            float y = RowY[i];
            MatchKit.Text(root, new Vector2(-2.15f, y), Label[i], 1.7f, Color.white, 6);
            ManorKitA.Glow(root, new Vector2(-2.85f, y), 0.2f, LightCol[i], 6);
            // Kulisse mit Schlitz statt schwarzem Balken (Feinschliff MF)
            WmfKit.Slot(root, new Vector2((X0 + X1) / 2f, y), new Vector2(X1 - X0 + 0.5f, 0.34f), false, 5);
            _lamp[i] = ManorKitA.Glow(root, new Vector2(3.08f, y), 0.2f, new Color(0.2f, 0.18f, 0.16f), 6);
            _knob[i] = ManorKitA.Pic(root, "task_moodlight_knob.png", new Vector2(KnobX(_live[i]), y), 8, new Vector2(0.4f, 0.48f),
                new Color(0.85f, 0.82f, 0.75f)).transform;
        }
        _msg = ManorKitA.Head(root, "MATCH THE LIVE PICTURE TO THE TARGET");
        Apply();
    }

    private static float KnobX(float v) => Mathf.Lerp(X0, X1, v);

    /// <summary>Ein Bild: Rahmen, dunkles Grundbild, drei Lichtebenen (ohne Bilder farbige Flaechen), Blitz zum Einrasten.</summary>
    private void Scene(Transform root, Vector2 at, float[] vals, SpriteRenderer[] keep, out SpriteRenderer flash)
    {
        WmcShapes.Pill(root, at, FrameSize + new Vector2(0.18f, 0.18f), new Color(0.3f, 0.2f, 0.13f), 2, 0.09f);
        ManorKitA.Pic(root, "task_moodlight_base.png", at, 3, FrameSize, new Color(0.12f, 0.12f, 0.18f));
        for (int i = 0; i < N; i++)
        {
            SpriteRenderer sr;
            if (ManorKitA.Has(Layer[i])) sr = AtlasTaskKit.Sprite(root, Layer[i], 100f, at, 4 + i);
            else
            {
                // Ersatz: Kerzen unten links (Key), ganze Flaeche blau (Fill), Baum in der Mitte (Back)
                var off = i == 0 ? new Vector2(-0.8f, -0.4f) : i == 2 ? new Vector2(0.4f, 0.1f) : Vector2.zero;
                var size = i == 0 ? new Vector2(1.2f, 1.0f) : i == 2 ? new Vector2(1.0f, 1.6f) : FrameSize;
                sr = MatchKit.Box(root, at + off, size, LightCol[i], 4 + i);
            }
            if (_add != null) sr.sharedMaterial = _add;
            if (keep != null) keep[i] = sr;
            SetLayer(sr, i, vals[i]);
        }
        flash = MatchKit.Box(root, at, FrameSize, new Color(1f, 1f, 1f, 0f), 9);
    }

    private void SetLayer(SpriteRenderer sr, int i, float v)
    {
        // additiv: Farbe skaliert (Partikel-Shader: 2 x Tint 0,5 x Farbe), sonst Deckkraft
        var c = _tint[i];
        sr.color = _add != null ? new Color(c.r * v * 0.75f, c.g * v * 0.75f, c.b * v * 0.75f, 1f) : new Color(c.r, c.g, c.b, v * 0.9f);
    }

    private void Apply()
    {
        for (int i = 0; i < N; i++)
        {
            SetLayer(_liveLayer[i], i, _live[i]);
            ManorKitA.Move(_knob[i], new Vector2(KnobX(_live[i]), RowY[i]));
            bool ok = Mathf.Abs(_live[i] - _target[i]) <= Tol;
            _lamp[i].color = ok ? new Color(0.4f, 1f, 0.45f) : new Color(0.2f, 0.18f, 0.16f);
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        if (_snap >= 0f)
        {
            _snap += dt;
            float a = Mathf.Clamp01(1f - _snap / 0.5f) * 0.55f;
            _flashL.color = _flashR.color = new Color(1f, 1f, 0.9f, a);
            return;
        }
        if (Done) return;
        if (pressed)
        {
            _grab = -1;
            for (int i = 0; i < N; i++)
                if (ManorKitA.Dist(mouse, _knob[i]) < 0.38f || MatchKit.In(mouse, new Vector2((X0 + X1) / 2f, RowY[i]), new Vector2((X1 - X0) / 2f + 0.1f, 0.18f)))
                    _grab = i;
        }
        if (!down) _grab = -1;
        if (_grab >= 0)
        {
            _live[_grab] = Mathf.Clamp01(Mathf.InverseLerp(X0, X1, mouse.x));
            _knob[_grab].localScale = Vector3.one * 1.08f;
        }
        for (int i = 0; i < N; i++) if (i != _grab) _knob[i].localScale = Vector3.one;
        Apply();

        bool all = true;
        for (int i = 0; i < N; i++) if (Mathf.Abs(_live[i] - _target[i]) > Tol) all = false;
        if (all)
        {
            for (int i = 0; i < N; i++) _live[i] = _target[i];
            Apply();
            Done = true;
            _snap = 0f;
            ManorKitA.Sfx("pop", 0.6f);
            ManorKitA.Say(_msg, "PERFECT LIGHT");
        }
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            for (int i = 0; i < N; i++)
            {
                var a = new Vector2(KnobX(_live[i]), RowY[i]);
                _script.Drag(a, new Vector2(KnobX(_target[i]), RowY[i]), 0.45f).Wait(a, 0.15f);
            }
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose()
    {
        if (_add != null) Object.Destroy(_add);
    }
}
