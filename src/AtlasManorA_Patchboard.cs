// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "patchboard" (Divert Power, Gruppe A 10.12.). Schritt 0 an der Quelle: eine Stecktafel wie in einer alten
// Vermittlung, acht Buchsen fuer die acht Zielraeume, jede mit einem kleinen Bild und dem Namen des Raums. Das Kabel vom
// Generator kommt in die Buchse des Zielraums (ctx.Target; links zeigt eine Karte das Bild des Ziels). Falsche Buchse: Funke,
// Fehler, der Stecker faellt zurueck. Schritt 1 im Zielraum: den Hebel gegen die Feder hochziehen und oben halten, bis die
// Lampe von Rot ueber Gelb auf Gruen steht; losgelassen schnappt er zurueck und die Lampe verliert Ladung.
// Bilder (TaskArt der Karte): task_patchboard_board.png (Tafel, 540x370), task_patchboard_jack.png (Buchse, 44),
// task_patchboard_plug.png (Stecker, Spitze rechts, 80x34), task_patchboard_card.png (Karte, 110x130),
// task_patchboard_icon_<SystemTypes>.png (Raumbild je Ziel, 56; Weapons, Shields, LifeSupp, Nav, Security, Comms,
// UpperEngine, LowerEngine), task_patchboard_lever.png (Griff, 110x50), task_patchboard_plate.png (Hebelplatte, 120x300).

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class PatchboardMechanic : IAtlasMechanic
{
    public string Name => "patchboard";

    private static readonly SystemTypes[] Targets =
    {
        SystemTypes.Weapons, SystemTypes.Shields, SystemTypes.LifeSupp, SystemTypes.Nav, SystemTypes.Security,
        SystemTypes.Comms, SystemTypes.UpperEngine, SystemTypes.LowerEngine,
    };
    static readonly Color[] PlainIcon =
    {
        new(0.85f, 0.6f, 0.35f), new(0.6f, 0.62f, 0.66f), new(0.95f, 0.85f, 0.6f), new(0.45f, 0.6f, 0.9f),
        new(0.3f, 0.3f, 0.32f), new(0.8f, 0.3f, 0.25f), new(0.5f, 0.55f, 0.5f), new(0.75f, 0.5f, 0.3f),
    };

    // Schritt 0
    static readonly Vector2 BoardAt = new(0.45f, -0.08f), CardAt = new(-2.68f, 0.75f), Anchor = new(-2.9f, -1.85f), PlugHome = new(-2.25f, -0.8f);
    const float JackX0 = -1.35f, JackDx = 1.25f, JackY0 = 0.55f, JackY1 = -1.03f, PlugLen = 0.8f;

    // Schritt 1
    static readonly Vector2 SlotX = new(1.2f, 0f), BigIcon = new(-1.55f, 0.55f), LampAt = new(-1.55f, -1.05f);
    const float RestY = -1.35f, TopY = 1.0f, Charge = 1.4f, Drain = 0.8f, Spring = 3.5f;

    private int _mode;
    private TextMeshPro _msg;
    private InputScript _script;
    private float _t;
    private SystemTypes _target;
    // Ziele dieser Karte: die acht festen, verlegte (AtlasConsoleRooms.DivertMoves) durch ihren neuen Raum ersetzt
    private SystemTypes[] _targets = Targets;

    private readonly List<(Vector2 P, SystemTypes S, SpriteRenderer R, SpriteRenderer L)> _jacks = new();
    private Transform _plug;
    private LineRenderer _cable;
    private bool _drag;
    private float _red, _fall = -1f;
    private int _redIdx = -1;
    private Vector2 _fallFrom;

    private Transform _handle;
    private LineRenderer _rod;
    private SpriteRenderer _lamp, _lampGlow;
    private float _y = RestY, _charge, _shakeX;
    private bool _grab;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress => Done ? 1f : _mode == 0 ? (_drag ? 0.3f : 0f) : Mathf.Clamp01(_charge) * 0.95f;

    public PatchboardMechanic(int step) { _mode = step == 0 ? 0 : 1; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _mode = ctx.Step == 0 ? 0 : 1;
        _targets = (SystemTypes[])Targets.Clone();
        for (int i = 0; i < _targets.Length; i++)
            if (AtlasConsoleRooms.DivertMoves.TryGetValue(_targets[i], out var to) && System.Array.IndexOf(_targets, to) < 0) _targets[i] = to;
        // ein Ziel, das die Tafel sonst nicht kennt, bekommt eine Buchse: die Tafel verlangt immer den Raum der Aufgabe
        if (ctx.Target != default && System.Array.IndexOf(_targets, ctx.Target) < 0) _targets[Random.Range(0, _targets.Length)] = ctx.Target;
        _target = System.Array.IndexOf(_targets, ctx.Target) >= 0 ? ctx.Target : _targets[Random.Range(0, _targets.Length)];
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        if (_mode == 0) BuildBoard(root); else BuildLever(root);
    }

    private SpriteRenderer Icon(Transform parent, SystemTypes s, Vector2 pos, int order, float size)
    {
        string file = $"task_patchboard_icon_{s}.png";
        // verlegtes Ziel ohne eigenes Bild: das Bild der festen Buchse, an deren Stelle es steht (sie zeigt denselben Ort)
        int slot = System.Array.IndexOf(_targets, s);
        if (!ManorKitA.Has(file) && slot >= 0) file = $"task_patchboard_icon_{Targets[slot]}.png";
        if (ManorKitA.Has(file))
        {
            var r = AtlasTaskKit.Sprite(parent, file, 100f, pos, order);
            r.transform.localScale = Vector3.one * (size / 0.56f);
            return r;
        }
        int k = Mathf.Max(0, System.Array.IndexOf(_targets, s));
        return MatchKit.Symbol(parent, pos, k % 5, size * 0.8f, PlainIcon[(k + 8) % 8], order);
    }

    private static string Room(SystemTypes s) => MatchKit.RoomName(s).ToUpperInvariant();

    // ================================================================ Schritt 0: stecken

    private void BuildBoard(Transform root)
    {
        ManorKitA.Pic(root, "task_patchboard_board.png", BoardAt, 1, new Vector2(5.4f, 3.7f), new Color(0.45f, 0.3f, 0.18f));
        var order = new List<SystemTypes>(_targets);
        ManorKitA.Shuffle(order);
        for (int i = 0; i < order.Count; i++)
        {
            var p = new Vector2(JackX0 + (i % 4) * JackDx, i < 4 ? JackY0 : JackY1);
            Icon(root, order[i], p + new Vector2(0f, 0.55f), 3, 0.52f);
            var jack = ManorKitA.Pic(root, "task_patchboard_jack.png", p, 3, new Vector2(0.44f, 0.44f), new Color(0.15f, 0.13f, 0.12f));
            var lamp = ManorKitA.Glow(root, p + new Vector2(0.38f, 0.55f), 0.13f, new Color(0.3f, 0.25f, 0.2f), 4);
            // Schrift ueber Kabel (6) und Stecker (7), damit das Kabel die Namen nicht durchstreicht
            var t = MatchKit.Text(root, p + new Vector2(0f, -0.42f), "", 1.25f, new Color(1f, 0.93f, 0.8f), 8);
            t.text = Room(order[i]);
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.8f;
            t.fontSizeMax = 1.25f;
            t.rectTransform.sizeDelta = new Vector2(1.18f, 0.3f);
            _jacks.Add((p, order[i], jack, lamp));
        }
        // Karte des Ziels: Bild und Name
        // Karte etwas kleiner, Name darf zweizeilig werden (lange Namen wie "FIREPLACE ROOM" stiessen an den Rand)
        ManorKitA.Pic(root, "task_patchboard_card.png", CardAt, 3, new Vector2(1.1f, 1.3f), new Color(0.95f, 0.92f, 0.8f)).transform.localScale = Vector3.one * 0.92f;
        Icon(root, _target, CardAt + new Vector2(0f, 0.2f), 4, 0.56f);
        var ct = MatchKit.Text(root, CardAt + new Vector2(0f, -0.36f), "", 1.05f, new Color(0.25f, 0.18f, 0.12f), 4);
        ct.text = Room(_target);
        ct.enableWordWrapping = true;
        ct.enableAutoSizing = true;
        ct.fontSizeMin = 0.6f;
        ct.fontSizeMax = 1.05f;
        ct.rectTransform.sizeDelta = new Vector2(0.78f, 0.36f);

        ManorKitA.Glow(root, Anchor, 0.32f, new Color(0.12f, 0.1f, 0.1f), 4);
        _cable = MatchKit.Line(root, new Color(0.12f, 0.1f, 0.1f), 0.09f, 6, 16);
        // Stecker: Gruppe mit der Spitze im Ursprung, Bild nach links versetzt
        _plug = ManorKitA.Group(root, "plug", PlugHome);
        MatchKit.SetZ(_plug, 7);
        ManorKitA.Pic(_plug, "task_patchboard_plug.png", new Vector2(-PlugLen / 2f, 0f), 7, new Vector2(PlugLen, 0.34f), new Color(0.75f, 0.6f, 0.3f));
        _msg = ManorKitA.Head(root, "", 2.2f);
        _msg.text = AtlasTaskKit.T("PATCH THE GENERATOR TO") + "  " + Room(_target);
        UpdateCable();
    }

    private void UpdateCable()
    {
        var end = (Vector2)_plug.localPosition + new Vector2(-PlugLen, 0f);
        ManorKitA.Sag(_cable, Anchor, end, 0.25f + 0.1f * Mathf.Abs(end.x - Anchor.x) / 5f, 6);
    }

    private void TickBoard(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _red = Mathf.Max(0f, _red - dt * 2f);
        if (_redIdx >= 0) _jacks[_redIdx].R.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.35f), _red);
        if (_fall >= 0f)
        {
            _fall += dt;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_fall / 0.35f));
            ManorKitA.Move(_plug, Vector2.Lerp(_fallFrom, PlugHome, k) + new Vector2(0f, -Mathf.Sin(k * Mathf.PI) * 0.3f));
            if (k >= 1f) _fall = -1f;
            UpdateCable();
            return;
        }
        if (Done) return;
        if (pressed && Vector2.Distance(mouse, (Vector2)_plug.localPosition + new Vector2(-PlugLen / 2f, 0f)) < 0.6f) _drag = true;
        if (!_drag) return;
        ManorKitA.Move(_plug, mouse + new Vector2(PlugLen / 2f, 0f));
        UpdateCable();
        if (down) return;
        _drag = false;
        var tip = (Vector2)_plug.localPosition;
        int hit = -1;
        for (int i = 0; i < _jacks.Count; i++) if (Vector2.Distance(tip, _jacks[i].P) < 0.45f) hit = i;
        if (hit >= 0 && _jacks[hit].S == _target)
        {
            ManorKitA.Move(_plug, _jacks[hit].P);
            _jacks[hit].L.color = new Color(0.45f, 1f, 0.5f);
            _jacks[hit].R.color = new Color(0.75f, 1f, 0.75f);
            UpdateCable();
            Done = true;
            ManorKitA.Sfx("pop", 0.6f);
            ManorKitA.Say(_msg, "POWER ROUTED");
            return;
        }
        if (hit >= 0)
        {
            _redIdx = hit;
            _red = 1f;
            Errors++;
            ManorKitA.Sfx("spark", 0.5f);
        }
        _fall = 0f;
        _fallFrom = tip;
    }

    // ================================================================ Schritt 1: Hebel halten

    private void BuildLever(Transform root)
    {
        // dieselbe Karte wie an der Stecktafel, nur groesser
        ManorKitA.Pic(root, "task_patchboard_card.png", BigIcon, 2, new Vector2(1.1f, 1.3f), new Color(0.95f, 0.92f, 0.8f)).transform.localScale = Vector3.one * 1.45f;
        Icon(root, _target, BigIcon + new Vector2(0f, 0.2f), 3, 0.95f);
        var t = MatchKit.Text(root, BigIcon + new Vector2(0f, -0.62f), "", 1.5f, new Color(0.25f, 0.18f, 0.12f), 4);
        t.text = Room(_target);
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.8f;
        t.fontSizeMax = 1.5f;
        t.rectTransform.sizeDelta = new Vector2(1.4f, 0.32f);

        _lampGlow = ManorKitA.Glow(root, LampAt, 0.9f, new Color(1f, 0.3f, 0.2f, 0.15f), 3);
        _lamp = ManorKitA.Glow(root, LampAt, 0.45f, new Color(0.7f, 0.15f, 0.1f), 4);

        ManorKitA.Pic(root, "task_patchboard_plate.png", new Vector2(SlotX.x, (RestY + TopY) / 2f), 2, new Vector2(1.2f, 3.0f), new Color(0.3f, 0.26f, 0.22f));
        WmcShapes.Pill(root, new Vector2(SlotX.x, (RestY + TopY) / 2f), new Vector2(0.16f, TopY - RestY + 0.22f), WmfKit.SlotDark, 3, 0.08f);
        // Zielmarke oben: kleine gruene Lampe rechts neben der Platte, frei vom Griff (der Griff ist 1,1 breit)
        WmcShapes.Pill(root, new Vector2(SlotX.x + 0.86f, TopY), new Vector2(0.4f, 0.3f), new Color(0.3f, 0.26f, 0.22f), 3, 0.1f);
        WmcShapes.Icon(root, new Vector2(SlotX.x + 0.86f, TopY), 2, 0.2f, new Color(0.4f, 0.9f, 0.45f), 4);
        _rod = MatchKit.Line(root, new Color(0.7f, 0.7f, 0.72f), 0.08f, 4);
        _handle = ManorKitA.Pic(root, "task_patchboard_lever.png", new Vector2(SlotX.x, RestY), 6, new Vector2(1.1f, 0.5f), new Color(0.2f, 0.2f, 0.22f)).transform;
        _msg = ManorKitA.Head(root, "PULL THE LEVER UP AND HOLD IT");
        SetLever();
    }

    private void SetLever()
    {
        ManorKitA.Move(_handle, new Vector2(SlotX.x + _shakeX, _y));
        MatchKit.Set(_rod, 0, new Vector2(SlotX.x, RestY - 0.02f), 4);
        MatchKit.Set(_rod, 1, new Vector2(SlotX.x, _y), 4);
        var c = _charge < 0.5f ? Color.Lerp(new Color(0.85f, 0.18f, 0.12f), new Color(1f, 0.85f, 0.2f), _charge * 2f)
                               : Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.35f, 1f, 0.4f), (_charge - 0.5f) * 2f);
        _lamp.color = c;
        _lampGlow.color = new Color(c.r, c.g, c.b, 0.15f + 0.35f * _charge);
    }

    private void TickLever(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (Done) { SetLever(); return; }
        if (pressed && MatchKit.In(mouse, (Vector2)_handle.localPosition, new Vector2(0.65f, 0.4f))) _grab = true;
        if (!down) _grab = false;
        if (_grab)
        {
            // gegen die Feder: folgt der Maus, oben etwas zaeh und mit Zittern
            float want = Mathf.Clamp(mouse.y, RestY, TopY);
            _y = Mathf.MoveTowards(_y, want, (want > _y ? 5f : 9f) * dt);
        }
        else _y = Mathf.MoveTowards(_y, RestY, Spring * dt);
        bool top = _y >= TopY - 0.12f;
        _charge = top ? Mathf.Min(1f, _charge + dt / Charge) : Mathf.Max(0f, _charge - dt / Drain);
        _shakeX = top && _grab ? Mathf.Sin(_t * 47f) * 0.02f : 0f;
        SetLever();
        ManorKitA.Say(_msg, top ? "HOLD IT..." : "PULL THE LEVER UP AND HOLD IT");
        if (_charge >= 1f)
        {
            Done = true;
            ManorKitA.Sfx("pop", 0.6f);
            ManorKitA.Say(_msg, "POWER ON");
        }
    }

    // ================================================================

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        if (_mode == 0) TickBoard(dt, mouse, down, pressed); else TickLever(dt, mouse, down, pressed);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            if (_mode == 0)
            {
                var j = _jacks.Find(x => x.S == _target).P;
                _script.Drag(PlugHome + new Vector2(-PlugLen / 2f, 0f), j + new Vector2(-PlugLen / 2f, 0f), 0.55f).Wait(j, 0.5f);
            }
            else
            {
                var a = new Vector2(SlotX.x, RestY);
                var b = new Vector2(SlotX.x, TopY + 0.3f);
                _script.Seg(a, a, 0.06f, false).Seg(a, a, 0.06f, true).Seg(a, b, 0.5f, true).Seg(b, b, Charge + 0.6f, true).Seg(b, b, 0.2f, false);
            }
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
