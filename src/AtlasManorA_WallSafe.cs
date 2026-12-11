// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "wallsafe" (Unlock Safe, Gruppe A 10.12.). Das Bild zur Seite schieben, dahinter der Tresor. Die Kombination aus
// drei Symbolen steht auf einem Zettel, der je Runde in einem von drei Verstecken steckt (unter der Lampe, im Buch, hinter
// dem Bild: anklicken zum Nachsehen). Dann den Drehknopf links, rechts, links auf die Symbole stellen; jede Raste klickt
// sichtbar. Ausgewertet wird beim Loslassen: Richtung (netto) und Symbol unter dem Zeiger. Falsch: alle Lampen aus, von vorn.
// Bilder (TaskArt der Karte): task_wallsafe_safe.png (Tresortuer, 230x230), task_wallsafe_open.png (offen, 230x230),
// task_wallsafe_painting.png (Bild, 240x225), task_wallsafe_lamp.png (Lampe, 100x160), task_wallsafe_book.png (Buch zu,
// 110x85), task_wallsafe_bookopen.png (Buch auf, 130x85), task_wallsafe_note.png (leerer Zettel, 130x95),
// task_wallsafe_dial.png (Drehknopf ohne Zeichen, 150), task_wallsafe_sym0.png .. sym5.png (Symbole, 0..2 bilden den Code,
// 3..5 sind Blindwerte; im Winter Stern, Glocke, Tanne, dann Schneeflocke, Zuckerstange, Stechpalme; je 60).

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class WallSafeMechanic : IAtlasMechanic
{
    public string Name => "wallsafe";
    const int Syms = 6;
    const float Notch = 60f, SlideTo = 2.15f, SymR = 0.52f;
    static readonly Vector2 SafeAt = new(-0.1f, -0.1f), DialAt = new(-0.1f, 0.0f), PaintHome = new(-0.1f, -0.05f);
    static readonly Vector2 LampAt = new(-2.5f, -0.75f), BookAt = new(-2.5f, 1.0f);
    static readonly Vector2[] NoteAt = { new(-2.2f, -1.5f), new(-2.45f, 1.0f), new(2.05f, -0.35f) };   // Lampe, Buch, Bild
    static readonly int[] Dirs = { 1, -1, 1 };                 // links (gegen den Uhrzeigersinn), rechts, links
    static readonly Color[] PlainSym =
    {
        new(1f, 0.85f, 0.25f), new(0.95f, 0.65f, 0.2f), new(0.25f, 0.65f, 0.3f), new(0.75f, 0.9f, 1f), new(0.9f, 0.25f, 0.25f), new(0.2f, 0.45f, 0.25f),
    };

    private readonly int[] _wheel = new int[Syms];             // Platz am Rad -> Symbol
    private readonly int[] _code = new int[3];                 // Symbole der Kombination
    private int _hide, _phase, _notch, _runStart;
    private float _paint, _accum, _shown, _jerk, _red, _peekLamp = -1f, _peekFrame = -1f, _openT = -1f, _hint;
    private bool _paintGrab, _found, _bookOpen;
    private float _grabX;
    private Rotary _rot;
    private Transform _painting, _dial, _lamp, _noteT, _pointer;
    private SpriteRenderer _book, _door, _open, _pointerR;
    private Sprite _bookOpenSprite;
    private readonly List<SpriteRenderer> _lamps = new();
    private TextMeshPro _msg;
    private InputScript _script;
    private Transform _root;
    private float _t;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress => Done ? 1f : (_paint >= 1f ? 0.15f : 0f) + (_found ? 0.15f : 0f) + _phase * 0.22f;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        var code = new List<int> { 0, 1, 2 };
        ManorKitA.Shuffle(code);
        for (int i = 0; i < 3; i++) _code[i] = code[i];
        // das erste Codesymbol steht nie schon unter dem Zeiger (sonst fuehrte nur eine volle Umdrehung in einem Zug weiter; RV2)
        for (int i = 0; i < Syms; i++) _wheel[i] = i;
        do ManorKitA.Shuffle(_wheel); while (_wheel[0] == _code[0]);
        _hide = Random.Range(0, 3);

        // Tresor mit Drehknopf, Zeiger, drei Lampen
        _door = ManorKitA.Pic(root, "task_wallsafe_safe.png", SafeAt, 2, new Vector2(2.3f, 2.3f), new Color(0.45f, 0.47f, 0.5f));
        _open = ManorKitA.Pic(root, "task_wallsafe_open.png", SafeAt, 2, new Vector2(2.3f, 2.3f), new Color(0.2f, 0.18f, 0.16f));
        _open.gameObject.SetActive(false);
        _dial = ManorKitA.Group(root, "dial", DialAt);
        ManorKitA.Pic(_dial, "task_wallsafe_dial.png", Vector2.zero, 3, new Vector2(1.5f, 1.5f), new Color(0.75f, 0.72f, 0.66f));
        for (int i = 0; i < Syms; i++)
        {
            float a = (90f + i * Notch) * Mathf.Deg2Rad;
            var s = Symbol(_dial, _wheel[i], new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * SymR, 4, 0.36f);
            s.transform.localEulerAngles = new Vector3(0f, 0f, i * Notch);
        }
        _pointerR = MatchKit.Symbol(root, DialAt + new Vector2(0f, 0.9f), 0, 0.22f, new Color(0.95f, 0.85f, 0.4f), 5);
        _pointer = _pointerR.transform;
        _pointer.localEulerAngles = new Vector3(0f, 0f, 180f);
        for (int i = 0; i < 3; i++)
            _lamps.Add(ManorKitA.Glow(root, SafeAt + new Vector2(-0.35f + i * 0.35f, -0.95f), 0.17f, new Color(0.25f, 0.2f, 0.18f), 5));
        _rot = new Rotary(DialAt, 0.2f, 1.05f);

        // Verstecke
        _lamp = ManorKitA.Pic(root, "task_wallsafe_lamp.png", LampAt, 6, new Vector2(1.0f, 1.6f), new Color(0.85f, 0.7f, 0.35f)).transform;
        _book = ManorKitA.Pic(root, "task_wallsafe_book.png", BookAt, 6, new Vector2(1.1f, 0.85f), new Color(0.55f, 0.15f, 0.15f));
        if (ManorKitA.Has("task_wallsafe_bookopen.png")) _bookOpenSprite = AtlasAssets.TaskSprite("task_wallsafe_bookopen.png", 100f, new Vector2(0.5f, 0.5f));
        _painting = ManorKitA.Pic(root, "task_wallsafe_painting.png", PaintHome, 10, new Vector2(2.4f, 2.25f), new Color(0.3f, 0.45f, 0.6f)).transform;

        // Zettel mit der Kombination (erst sichtbar, wenn gefunden)
        _noteT = ManorKitA.Group(root, "note", NoteAt[_hide]);
        MatchKit.SetZ(_noteT, 14);
        ManorKitA.Pic(_noteT, "task_wallsafe_note.png", Vector2.zero, 14, new Vector2(1.3f, 0.95f), new Color(0.97f, 0.94f, 0.82f));
        for (int i = 0; i < 3; i++)
        {
            var x = (i - 1) * 0.4f;
            Symbol(_noteT, _code[i], new Vector2(x, 0.12f), 15, 0.32f);
            var arrow = MatchKit.Symbol(_noteT, new Vector2(x, -0.25f), 0, 0.16f, new Color(0.3f, 0.2f, 0.15f), 15);
            arrow.transform.localEulerAngles = new Vector3(0f, 0f, Dirs[i] > 0 ? 90f : -90f);
        }
        _noteT.gameObject.SetActive(false);
        _msg = ManorKitA.Head(root, "SLIDE THE PAINTING ASIDE");
    }

    /// <summary>Symbol k: Bild der Karte, sonst eine Form in eigener Farbe.</summary>
    private static SpriteRenderer Symbol(Transform parent, int k, Vector2 pos, int order, float size)
    {
        string file = $"task_wallsafe_sym{k}.png";
        if (ManorKitA.Has(file))
        {
            var s = AtlasTaskKit.Sprite(parent, file, 100f, pos, order);
            s.transform.localScale = Vector3.one * (size / 0.6f);
            return s;
        }
        return MatchKit.Symbol(parent, pos, k % 5, size, PlainSym[k], order);
    }

    /// <summary>Symbol unter dem Zeiger: Platz i sitzt bei 90 + i*60 + Drehung.</summary>
    private int UnderPointer => _wheel[((-_notch) % Syms + Syms) % Syms];

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _red = Mathf.Max(0f, _red - dt * 2f);
        _jerk = Mathf.Max(0f, _jerk - dt * 6f);
        _door.color = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.5f), _red);
        _pointerR.color = Color.Lerp(new Color(0.95f, 0.85f, 0.4f), Color.white, _jerk);
        _pointer.localScale = Vector3.one * 0.22f * (1f + _jerk * 0.4f);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f) Hint(); }

        // Nachsehen: Lampe hebt sich, Bild kippt
        if (_peekLamp >= 0f)
        {
            _peekLamp += dt;
            float k = _peekLamp < 0.25f ? _peekLamp / 0.25f : _peekLamp > 1.2f ? Mathf.Max(0f, 1f - (_peekLamp - 1.2f) / 0.25f) : 1f;
            ManorKitA.Move(_lamp, LampAt + new Vector2(0.15f * k, 0.6f * k));
            if (_peekLamp > 1.45f) _peekLamp = -1f;
        }
        if (_peekFrame >= 0f)
        {
            _peekFrame += dt;
            float k = Mathf.Sin(Mathf.Clamp01(_peekFrame / 1.1f) * Mathf.PI);
            _painting.localEulerAngles = new Vector3(0f, 0f, 14f * k);
            if (_peekFrame > 1.1f) _peekFrame = -1f;
        }
        // gezeigter Drehwinkel federt auf die Raste
        _shown = Mathf.Lerp(_shown, _notch * Notch + (_rot.Active ? Mathf.Clamp(_accum - _notch * Notch, -12f, 12f) : 0f), Mathf.Clamp01(dt * 18f));
        _dial.localEulerAngles = new Vector3(0f, 0f, _shown);
        _dial.localScale = Vector3.one * (1f + _jerk * 0.03f);
        if (_openT >= 0f)
        {
            _openT += dt;
            _open.transform.localScale = new Vector3(Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(_openT / 0.25f)), 1f, 1f);
            return;
        }
        if (Done) return;

        // ---- Bild verschieben (nur nach rechts), danach anklicken zum Nachsehen
        if (_paint < 1f)
        {
            if (pressed && MatchKit.In(mouse, (Vector2)_painting.localPosition, new Vector2(1.2f, 1.1f))) { _paintGrab = true; _grabX = mouse.x - _paint * SlideTo; }
            if (_paintGrab)
            {
                float x = Mathf.Clamp(mouse.x - _grabX, 0f, SlideTo);
                _paint = x / SlideTo;
                if (!down)
                {
                    _paintGrab = false;
                    _paint = _paint > 0.5f ? 1f : 0f;
                    if (_paint >= 1f) { ManorKitA.Sfx("thud", 0.4f); Hint(); }
                }
                ManorKitA.Move(_painting, PaintHome + new Vector2(_paint * SlideTo, 0f));
                if (_paint < 1f) return;
            }
        }
        else if (pressed && MatchKit.In(mouse, (Vector2)_painting.localPosition, new Vector2(1.2f, 1.1f)) && _peekFrame < 0f) { _peekFrame = 0f; Look(2); return; }

        if (pressed && MatchKit.In(mouse, LampAt, new Vector2(0.5f, 0.8f)) && _peekLamp < 0f) { _peekLamp = 0f; Look(0); return; }
        if (pressed && MatchKit.In(mouse, BookAt, new Vector2(0.6f, 0.45f)))
        {
            _bookOpen = !_bookOpen;
            if (_bookOpenSprite != null) _book.sprite = _bookOpen ? _bookOpenSprite : AtlasAssets.TaskSprite("task_wallsafe_book.png", 100f, new Vector2(0.5f, 0.5f));
            else _book.transform.localScale = new Vector3(_bookOpen ? 1.25f : 1f, 1f, 1f);
            if (_bookOpen) Look(1);
            return;
        }
        if (_paint < 1f) return;

        // ---- Drehknopf
        bool was = _rot.Active;
        _rot.Tick(mouse, down, pressed);
        if (_rot.Active && !was) { _runStart = _notch; _accum = _notch * Notch; }
        if (_rot.Active)
        {
            _accum += _rot.Delta;
            int n = Mathf.RoundToInt(_accum / Notch);
            if (n != _notch) { _notch = n; _jerk = 1f; ManorKitA.Sfx("click", 0.6f); }
        }
        else if (was) Release();
    }

    private void Release()
    {
        int net = _notch - _runStart;
        if (net == 0) return;
        int dir = net > 0 ? 1 : -1;
        // richtige Richtung, Symbol noch nicht erreicht: Umgreifen, nicht werten (vorher zaehlte jedes Loslassen; RV2)
        if (dir == Dirs[_phase] && UnderPointer != _code[_phase]) return;
        if (dir == Dirs[_phase] && UnderPointer == _code[_phase])
        {
            _lamps[_phase].color = new Color(0.4f, 1f, 0.45f);
            _phase++;
            ManorKitA.Sfx("pop", 0.5f);
            if (_phase >= 3)
            {
                Done = true;
                _openT = 0f;
                _door.gameObject.SetActive(false);
                _dial.gameObject.SetActive(false);
                _pointer.gameObject.SetActive(false);
                foreach (var l in _lamps) l.gameObject.SetActive(false);
                _open.gameObject.SetActive(true);
                ManorKitA.Say(_msg, "THE SAFE IS OPEN");
                return;
            }
            Hint();
        }
        else
        {
            Errors++;
            _red = 1f;
            _phase = 0;
            foreach (var l in _lamps) l.color = new Color(0.25f, 0.2f, 0.18f);
            ManorKitA.Say(_msg, "WRONG, START AGAIN");
            _hint = 1.3f;
        }
    }

    /// <summary>Ein Versteck ansehen: der Zettel taucht auf, wenn er dort liegt.</summary>
    private void Look(int spot)
    {
        if (spot == _hide)
        {
            if (!_found) ManorKitA.Sfx("pop", 0.4f);
            _found = true;
            _noteT.gameObject.SetActive(true);
            Hint();
        }
        else { ManorKitA.Say(_msg, "NOTHING HERE"); _hint = 1f; }
    }

    private void Hint()
    {
        if (_paint < 1f) ManorKitA.Say(_msg, "SLIDE THE PAINTING ASIDE");
        else if (!_found) ManorKitA.Say(_msg, "FIND THE NOTE WITH THE CODE");
        else ManorKitA.Say(_msg, Dirs[_phase] > 0 ? "TURN LEFT TO THE SYMBOL" : "TURN RIGHT TO THE SYMBOL");
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            _script.Drag(PaintHome, PaintHome + new Vector2(SlideTo + 0.1f, 0f), 0.4f).Wait(Vector2.zero, 0.2f);
            var spot = _hide == 0 ? LampAt : _hide == 1 ? BookAt : PaintHome + new Vector2(SlideTo, 0f);
            _script.Tap(spot).Wait(spot, 0.6f);
            int cur = 0;
            for (int i = 0; i < 3; i++)
            {
                int place = System.Array.IndexOf(_wheel, _code[i]);
                int target = ((-place) % Syms + Syms) % Syms;                 // Raste, bei der dieser Platz oben steht
                int d = ((target - cur) % Syms + Syms) % Syms;
                int steps = Dirs[i] > 0 ? (d == 0 ? Syms : d) : -(((cur - target) % Syms + Syms) % Syms == 0 ? Syms : ((cur - target) % Syms + Syms) % Syms);
                _script.Arc(DialAt, 0.6f, -30f, steps * Notch, Mathf.Abs(steps) * 0.18f).Wait(DialAt + new Vector2(0.6f, 0f), 0.15f);
                cur += steps;
            }
            _script.Wait(Vector2.zero, 1f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
