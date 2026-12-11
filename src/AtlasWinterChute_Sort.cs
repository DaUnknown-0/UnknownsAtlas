// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "chute", Schritt 1 (unten, 11.12.): der Schacht kommt von oben, an seinem Ende sitzt eine Weichenklappe, darunter links
// und rechts je ein Behaelter mit einem Schild, auf dem abgebildet ist, was hinein gehoert. Sechs Stuecke (zwei Sorten, Folge und
// Seiten je Runde neu) rutschen einzeln herunter. Ein Klick irgendwo stellt die Klappe um; wohin sie zeigt, wenn ein Stueck unten
// ankommt, dorthin faellt es. Im richtigen Behaelter bleibt es, im falschen springt es wieder heraus und kommt am Ende der Reihe
// noch einmal (Fehler, kostet Zeit). Alle sechs richtig = fertig.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class ChuteSortMechanic : IAtlasMechanic
{
    public string Name => "chute";
    const int Total = 6;
    const float TopY = 1.38f, DecideY = 0.32f, Speed = 2.1f, WaitT = 0.25f, Gap = 0.3f;
    const float FlapLen = 1.25f, FlapAngle = 48f, FlapTurn = 700f;
    const float AlongT = 0.26f, FlyT = 0.32f, SinkT = 0.16f, BackT = 0.65f;
    static readonly Vector2 Pivot = new(0f, 0.14f);
    const float BinX = 1.95f, BinY = -1.3f, MouthY = -0.62f;
    static readonly Vector2 BinPlain = new(1.5f, 1.35f), ItemPlain = new(0.62f, 0.55f);
    static readonly Color Steel = new(0.55f, 0.58f, 0.62f), Shaft = new(0.40f, 0.37f, 0.35f);   // hell genug, dass Kohle und dunkle Stuecke im Rohr zu sehen sind
    static readonly Color[] ItemC = { new(0.18f, 0.18f, 0.2f), new(0.55f, 0.36f, 0.2f) };
    static readonly Color[] BinC = { new(0.25f, 0.25f, 0.28f), new(0.7f, 0.55f, 0.32f) };

    private enum St { Queued, Wait, Slide, Along, Fly, Sink, Back, Stored }

    private sealed class Item
    {
        public int Cls, Side;
        public WmcPic Pic;
        public St S;
        public float T, Base, Scale;
        public Vector2 From, Pos;
    }

    private readonly List<Item> _items = new();
    private readonly Queue<Item> _queue = new();
    private readonly WmcPic[] _bins = new WmcPic[2];
    private readonly float[] _bump = new float[2], _shake = new float[2];
    private readonly int[] _sideOf = new int[2];
    private WmcPill _flap;
    private TextMeshPro _msg;
    private WmcPuffs _dust;
    private int _sorted, _errors, _flapSide;
    private float _t, _flapA, _flapFlash, _hint, _sinceDecide = 9f;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _sorted / (float)Total;
    public bool Done { get; private set; }

    private static float BinXOf(int side) => side * BinX;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "CLICK TO FLIP THE FLAP");
        GbKit.Scene(root, "task_chute_scene1.png");

        // Seiten der beiden Sorten je Runde
        _sideOf[0] = Random.value < 0.5f ? -1 : 1;
        _sideOf[1] = -_sideOf[0];

        // Schacht von oben bis zur Klappe: Blechrinne mit dunklem Inneren (im Code gezeichnet, damit die Klappe genau sitzt)
        WmcShapes.Pill(root, new Vector2(0f, 1.02f), new Vector2(1.04f, 1.9f), Steel, 3, 0.14f);
        WmcShapes.Pill(root, new Vector2(0f, 1.08f), new Vector2(0.74f, 1.7f), Shaft, 4, 0.1f);
        WmcShapes.Pill(root, Pivot, new Vector2(1.2f, 0.22f), Steel, 7, 0.1f);                  // Lippe am Schachtende
        _flap = WmcShapes.Pill(root, Pivot, new Vector2(0.2f, FlapLen), Steel, 8, 0.09f, new Vector2(0.5f, 1f));
        WmcShapes.Icon(root, Pivot, 2, 0.16f, new Color(0.35f, 0.36f, 0.4f), 9);                  // Achse
        _flapSide = Random.value < 0.5f ? -1 : 1;
        _flapA = _flapSide * FlapAngle;
        _flap.P.Angle = _flapA;

        for (int c = 0; c < 2; c++)
        {
            int side = _sideOf[c];
            var at = new Vector2(BinXOf(side), BinY);
            WmcScene.Shadow(root, at + new Vector2(0f, -0.68f), 1.5f, 0.18f, 5);
            _bins[c] = WmcKit.Img(root, $"task_chute_bin{c}.png", at, 10, BinPlain, BinC[c]);
            // Schild auf dem Behaelter mit dem Bild der Sorte
            var plate = WmcShapes.Pill(_bins[c].T, new Vector2(0f, -0.08f), new Vector2(0.86f, 0.58f), new Color(0.93f, 0.88f, 0.76f), 11, 0.1f);
            var icon = WmcKit.Img(plate.P.T, $"task_chute_item{c}.png", Vector2.zero, 12, ItemPlain, ItemC[c]);
            var s = ChuteKit.Size(icon, ItemPlain);
            icon.Scale = Mathf.Min(0.66f / Mathf.Max(0.1f, s.x), 0.4f / Mathf.Max(0.1f, s.y));
        }

        var cls = new List<int> { 0, 0, 1, 1, Random.Range(0, 2), Random.Range(0, 2) };
        foreach (int i in WmcKit.Shuffled(Total))
        {
            int c = cls[i];
            var pic = WmcKit.Img(root, $"task_chute_item{c}.png", new Vector2(0f, TopY), 6, ItemPlain, ItemC[c]);
            var s = ChuteKit.Size(pic, ItemPlain);
            bool lying = s.x > s.y * 1.6f;                                  // lange Stuecke rutschen senkrecht
            float lng = lying ? s.x : s.y, shrt = lying ? s.y : s.x;
            var it = new Item { Cls = c, Pic = pic, Base = lying ? 90f : 0f, Scale = Mathf.Min(0.85f / Mathf.Max(0.1f, lng), 0.55f / Mathf.Max(0.1f, shrt)) };
            pic.Scale = it.Scale;
            pic.Angle = it.Base;
            pic.On = false;
            _items.Add(it);
            _queue.Enqueue(it);
        }
        _dust = new WmcPuffs(root, 12, new Color(0.8f, 0.8f, 0.82f, 0.7f), 13) { Spread = 0.4f, Rise = 0.5f, Size = 0.3f, Rate = 0f };
    }

    private Vector2 FlapEnd(int side) => Pivot + new Vector2(side * Mathf.Sin(FlapAngle * Mathf.Deg2Rad), -Mathf.Cos(FlapAngle * Mathf.Deg2Rad)) * (FlapLen - 0.1f);

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _sinceDecide += dt;
        _dust.Tick(dt);
        _flapFlash = WmcKit.Decay(_flapFlash, dt, 4f);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) GbKit.Say(_msg, "CLICK TO FLIP THE FLAP"); }

        if (pressed && !Done)
        {
            _flapSide = -_flapSide;
            _flapFlash = 1f;
            GbKit.Sfx("click", 0.45f);
        }
        _flapA = Mathf.MoveTowards(_flapA, _flapSide * FlapAngle, FlapTurn * dt);
        _flap.P.Angle = _flapA;
        _flap.P.T.localScale = new Vector3(1f + _flapFlash * 0.4f, 1f, 1f);           // kurzer Ruck beim Umstellen

        for (int c = 0; c < 2; c++)
        {
            _bump[c] = WmcKit.Decay(_bump[c], dt, 4f);
            _shake[c] = WmcKit.Decay(_shake[c], dt, 2.2f);
            var at = new Vector2(BinXOf(_sideOf[c]), BinY);
            _bins[c].Pos = at + WmcKit.Shake(_shake[c], _t, 0.1f);
            _bins[c].T.localScale = new Vector3(1f + _bump[c] * 0.12f, 1f - _bump[c] * 0.06f, 1f);
        }

        // naechstes Stueck oben einlassen, wenn keines mehr im Schacht unterwegs ist
        bool busy = false;
        foreach (var it in _items) if (it.S == St.Wait || it.S == St.Slide) { busy = true; break; }
        if (!busy && !Done && _sinceDecide >= Gap && _queue.Count > 0)
        {
            var it = _queue.Dequeue();
            it.S = St.Wait; it.T = 0f; it.Pos = new Vector2(0f, TopY);
            it.Pic.On = true;
            it.Pic.Angle = it.Base;
            ChuteKit.Order(it.Pic, 6);
        }

        foreach (var it in _items) Move(it, dt);
    }

    private void Move(Item it, float dt)
    {
        if (it.S == St.Queued || it.S == St.Stored) return;
        it.T += dt;
        switch (it.S)
        {
            case St.Wait:
                it.Pic.Tint(new Color(1f, 1f, 1f, Mathf.Clamp01(it.T / 0.15f)));
                it.Pic.Pos = it.Pos + new Vector2(Mathf.Sin(it.T * 40f) * 0.015f, 0f);
                if (it.T >= WaitT) { it.S = St.Slide; it.T = 0f; }
                return;
            case St.Slide:
                it.Pos.y -= Speed * dt;
                it.Pic.Pos = it.Pos;
                if (it.Pos.y <= DecideY)
                {
                    it.Side = _flapSide;                                       // die Klappe entscheidet in diesem Moment
                    it.S = St.Along; it.T = 0f; it.From = new Vector2(0f, DecideY);
                    _sinceDecide = 0f;
                    ChuteKit.Order(it.Pic, 9);
                }
                return;
            case St.Along:
            {
                float k = Mathf.Clamp01(it.T / AlongT);
                it.Pos = Vector2.Lerp(it.From, FlapEnd(it.Side), k * k);
                it.Pic.Pos = it.Pos;
                it.Pic.Angle = it.Base + it.Side * FlapAngle * k;
                if (k >= 1f) { it.S = St.Fly; it.T = 0f; it.From = it.Pos; }
                return;
            }
            case St.Fly:
            {
                float k = Mathf.Clamp01(it.T / FlyT);
                var to = new Vector2(BinXOf(it.Side), MouthY);
                it.Pos = Vector2.Lerp(it.From, to, k) + new Vector2(0f, 0.3f * 4f * k * (1f - k));
                it.Pic.Pos = it.Pos;
                it.Pic.Angle = it.Base + it.Side * (FlapAngle + 70f * k);
                if (k >= 1f) { it.S = St.Sink; it.T = 0f; it.From = it.Pos; ChuteKit.Order(it.Pic, 6); }
                return;
            }
            case St.Sink:
            {
                float k = Mathf.Clamp01(it.T / SinkT);
                it.Pos = Vector2.Lerp(it.From, new Vector2(it.From.x, BinY + 0.05f), k);
                it.Pic.Pos = it.Pos;
                if (k >= 1f) Land(it);
                return;
            }
            case St.Back:
            {
                // aus dem falschen Behaelter zurueck nach oben in den Schacht (ueber allem sichtbar)
                float k = Mathf.Clamp01(it.T / BackT);
                it.Pos = Vector2.Lerp(it.From, new Vector2(0f, TopY + 0.3f), k) + new Vector2(0f, 1.0f * 4f * k * (1f - k));
                it.Pic.Pos = it.Pos;
                it.Pic.Angle = it.Base + 360f * k * -it.Side;
                it.Pic.Tint(new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((k - 0.75f) * 4f)));
                if (k >= 1f) { it.S = St.Queued; it.Pic.On = false; _queue.Enqueue(it); }
                return;
            }
        }
    }

    private void Land(Item it)
    {
        int bin = it.Side == _sideOf[0] ? 0 : 1;
        _dust.From = new Vector2(BinXOf(it.Side), MouthY + 0.05f);
        if (bin == it.Cls)
        {
            it.S = St.Stored;
            it.Pic.On = false;
            _sorted++;
            _bump[bin] = 1f;
            _dust.Rate = 50f; _dust.Tick(0.08f); _dust.Rate = 0f;
            GbKit.Sfx("thud", 0.4f);
            if (_sorted >= Total)
            {
                Done = true;
                _bump[0] = _bump[1] = 1f;
                GbKit.Say(_msg, "ALL SORTED");
                GbKit.Sfx("pop", 0.55f);
            }
            return;
        }
        // falscher Behaelter: springt wieder heraus, kommt noch einmal
        it.S = St.Back; it.T = 0f; it.From = new Vector2(it.Pos.x, MouthY);
        ChuteKit.Order(it.Pic, 25);
        _shake[bin] = 1f;
        _errors++;
        GbKit.Say(_msg, "WRONG BIN!");
        _hint = 1.3f;
        GbKit.Sfx("spark", 0.45f);
    }

    // Selbstlauf: die Klappe immer rechtzeitig auf die Seite des Stuecks stellen, das gerade im Schacht ist
    private float _simHold, _simWait;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = new Vector2(0f, -1.0f);
        if (_simHold > 0f) { _simHold -= dt; down = true; return; }
        down = false;
        if (_simWait > 0f) { _simWait -= dt; return; }
        foreach (var it in _items)
        {
            if (it.S != St.Wait && it.S != St.Slide) continue;
            if (it.S == St.Slide && it.Pos.y < 0.9f && _flapSide != _sideOf[it.Cls]) { _simHold = 0.08f; _simWait = 0.3f; }
            break;
        }
    }

    public void Dispose() { }
}
