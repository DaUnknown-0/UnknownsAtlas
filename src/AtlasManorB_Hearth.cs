// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "hearth" (10.12.2026), O2-Sabotage ("Cold Snap" in Hollowmere Winter): an jedem Kamin drei Scheite aus dem Korb
// auf den Rost legen, das Streichholz mit einem schnellen Strich ueber die Reibflaeche der Schachtel ziehen, die Flamme an
// die Scheite halten und mit dem Blasebalg hochpumpen (mehrmals zusammendruecken), bis das Feuer brennt. Danach meldet die
// Station sich fertig (LifeSupp AddUserOp | Konsole); beide Stationen muessen erledigt sein, wie bei "waterworks".
// Bilder: task_hearth_fireplace, _grate, _log, _basket, _matchbox, _match, _bellows, _flame (.png); jedes darf fehlen.

using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class MbHearthMechanic : IAtlasMechanic
{
    public string Name => "hearth";
    const int Logs = 3;
    const float StrikeLen = 0.75f, StrikeSpeed = 2.6f, MatchLife = 7f, Puff = 0.22f, Kindle = 0.15f, Decay = 0.05f;
    static readonly Vector2 Hearth = new(-1.05f, -0.05f), Grate = new(-1.05f, -1.35f), FireAt = new(-1.05f, -0.95f);
    static readonly Vector2[] Slot = { new(-1.45f, -1.2f), new(-0.65f, -1.2f), new(-1.05f, -0.98f) };
    static readonly float[] SlotRot = { 6f, -6f, 0f };
    static readonly Vector2 BasketAt = new(2.25f, -1.45f);
    static readonly Vector2[] Home = { new(1.8f, -1.3f), new(2.7f, -1.3f), new(2.25f, -1.0f) };
    static readonly Vector2 BoxAt = new(2.2f, 1.25f), StripAt = new(2.2f, 0.86f), StripHalf = new(0.7f, 0.15f);
    static readonly Vector2 MatchHome = new(2.2f, 0.42f);
    static readonly Vector2 BellowsAt = new(1.25f, -0.55f), BellowsGrip = new(1.35f, -0.05f), Nozzle = new(0.35f, -0.7f);
    const float MatchLen = 1.2f, Squeeze = 0.45f;

    private int _console;
    private bool _live;
    private Transform _root;
    private readonly MbPart[] _logs = new MbPart[Logs];
    private readonly int[] _slotOf = { -1, -1, -1 };
    private readonly float[] _fly = new float[Logs];
    private readonly Vector2[] _flyFrom = new Vector2[Logs];
    private MbPart _match, _matchFlame, _bellows, _strip;
    private readonly MbPart[] _flames = new MbPart[3];
    private SpriteRenderer _glow, _headGlow;
    private TextMeshPro _msg;
    private readonly MbBits _bits = new();
    private InputScript _script;

    private int _placed, _dragLog = -1, _stage;                // 0 Scheite, 1 Streichholz, 2 Blasebalg, 3 brennt
    private bool _dragMatch, _lit, _inStrip, _armed = true, _bellowsHeld;
    private float _stripX0, _stripT, _matchT, _fire, _squeeze, _pressY, _t, _hint;
    private string _hintKey;

    public float Progress => Done ? 1f : _stage == 0 ? _placed / (float)Logs * 0.3f : _stage == 1 ? (_lit ? 0.42f : 0.32f)
                                       : 0.5f + Mathf.Clamp01((_fire - Kindle) / (1f - Kindle)) * 0.5f;
    public bool Done { get; private set; }
    /// <summary>Ein anderer hat behoben: still schliessen, kein Stempel und kein Ton (RV2).</summary>
    public bool Leave { get; private set; }
    public int Errors { get; private set; }

    private LifeSuppSystemType Sys => SabKit.Sys<LifeSuppSystemType>(SystemTypes.LifeSupp);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        _console = ctx.ConsoleId;
        _live = AtlasMinigame.DiagStep < 0;
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        MbKit.Part(root, "task_hearth_fireplace.png", Hearth, 1, new Vector2(3.6f, 3.7f), new Color(0.45f, 0.4f, 0.38f));
        if (!MbKit.Has("task_hearth_fireplace.png"))
            MatchKit.Box(root, new Vector2(Hearth.x, -0.55f), new Vector2(2.3f, 2.1f), new Color(0.1f, 0.08f, 0.08f), 1);
        _glow = MbKit.Glow(root, FireAt + new Vector2(0f, 0.3f), 3.2f, new Color(1f, 0.55f, 0.15f, 0f), 2);
        MbKit.Part(root, "task_hearth_grate.png", Grate, 3, new Vector2(2.0f, 0.35f), new Color(0.2f, 0.2f, 0.22f));
        MbKit.Part(root, "task_hearth_basket.png", BasketAt, 3, new Vector2(1.8f, 0.8f), new Color(0.5f, 0.36f, 0.2f));
        for (int i = 0; i < 3; i++)
        {
            _flames[i] = MbKit.Part(root, "task_hearth_flame.png", FireAt + new Vector2((i - 1) * 0.42f, 0f), 6,
                new Vector2(0.55f, 0.8f), new Color(1f, 0.6f, 0.15f), true, new Vector2(0.5f, 0.05f));
            _flames[i].Scale = 0f;
        }
        for (int i = 0; i < Logs; i++)
        {
            _logs[i] = MbKit.Part(root, "task_hearth_log.png", Home[i], 4 + (i == 2 ? 1 : 0), new Vector2(1.05f, 0.34f), new Color(0.55f, 0.34f, 0.18f));
            _logs[i].Rot = i == 2 ? 0f : (i == 0 ? 4f : -4f);
            _fly[i] = 1f;
        }
        MbKit.Part(root, "task_hearth_matchbox.png", BoxAt, 3, new Vector2(1.6f, 0.8f), new Color(0.75f, 0.25f, 0.2f));
        // Reibflaeche: genaue Lage, daher im Code
        _strip = MbKit.Part(root, "task_hearth_strip.png", StripAt, 4, StripHalf * 2f, new Color(0.32f, 0.2f, 0.14f));
        _bellows = MbKit.Part(root, "task_hearth_bellows.png", BellowsAt, 5, new Vector2(1.9f, 0.85f), new Color(0.55f, 0.35f, 0.22f),
            pivot: new Vector2(0.5f, 0.1f));
        _match = MbKit.Part(root, "task_hearth_match.png", MatchHome, 12, new Vector2(MatchLen, 0.12f), new Color(0.9f, 0.8f, 0.6f),
            pivot: new Vector2(0.97f, 0.5f));
        _headGlow = MbKit.Glow(root, MatchHome, 0.6f, new Color(1f, 0.7f, 0.3f, 0f), 13);
        _matchFlame = MbKit.Part(root, "task_hearth_flame.png", MatchHome, 14, new Vector2(0.2f, 0.3f), new Color(1f, 0.7f, 0.2f), true,
            new Vector2(0.5f, 0.05f));
        _matchFlame.Scale = 0f;
        PlaceMatch(MatchHome + new Vector2(MatchLen / 2f, 0f), 0f);
        _msg = MbKit.Msg(root, "STACK THE LOGS");
    }

    /// <summary>Streichholz mit dem Kopf bei head, um rot Grad gedreht (Kopf rechts).</summary>
    private void PlaceMatch(Vector2 head, float rot)
    {
        _match.Pos = head;
        _match.Rot = rot;
        MbKit.Place(_headGlow, head);
        _matchFlame.Pos = head + new Vector2(0f, 0.02f);
    }

    private Vector2 Head => _match.Pos;

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt, 1.2f);
        ShowFire(dt);
        var sys = Sys;
        if (!Done && !Leave && _live && sys != null && (!sys.IsActive || sys.GetConsoleComplete(_console))) { Leave = true; return; }
        if (Done || Leave) return;

        // ---- Scheite fliegen auf ihren Platz
        for (int i = 0; i < Logs; i++)
        {
            if (_fly[i] >= 1f) continue;
            _fly[i] = Mathf.Min(1f, _fly[i] + dt / 0.16f);
            var to = _slotOf[i] >= 0 ? Slot[_slotOf[i]] : Home[i];
            _logs[i].Pos = Vector2.Lerp(_flyFrom[i], to, MbKit.Ease(_fly[i]));
        }

        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f) _hintKey = null; }

        switch (_stage)
        {
            case 0: TickLogs(mouse, down, pressed); break;
            case 1: TickMatch(dt, mouse, down, pressed); break;
            case 2: TickBellows(dt, mouse, down, pressed); break;
        }
        if (_stage < 3) MbKit.Say(_msg, _hintKey ?? (_stage == 0 ? "STACK THE LOGS" : _stage == 1 ? (_lit ? "LIGHT THE LOGS" : "STRIKE THE MATCH") : "PUMP THE BELLOWS"));
    }

    private void Hint(string key) { _hintKey = key; _hint = 1.3f; }

    private void TickLogs(Vector2 mouse, bool down, bool pressed)
    {
        if (pressed)
        {
            _dragLog = -1;
            for (int i = Logs - 1; i >= 0; i--)
                if (_slotOf[i] < 0 && _fly[i] >= 1f && Vector2.Distance(mouse, _logs[i].Pos) < 0.5f) { _dragLog = i; break; }
            if (_dragLog < 0 && (Vector2.Distance(mouse, MatchHome) < 0.5f || MatchKit.In(mouse, BellowsAt + new Vector2(0f, 0.35f), new Vector2(0.9f, 0.45f))))
                Hint("STACK THE LOGS FIRST");
        }
        if (_dragLog < 0) return;
        var log = _logs[_dragLog];
        log.Pos = mouse;
        log.R.sortingOrder = 11;
        if (down) return;
        int i2 = _dragLog;
        _dragLog = -1;
        log.R.sortingOrder = 4 + (_placed == 2 ? 1 : 0);
        _flyFrom[i2] = mouse;
        _fly[i2] = 0f;
        if (MatchKit.In(mouse, Grate + new Vector2(0f, 0.4f), new Vector2(1.3f, 0.8f)))
        {
            _slotOf[i2] = _placed;
            log.Rot = SlotRot[_placed];
            log.R.sortingOrder = 4 + (_placed == 2 ? 1 : 0);
            _placed++;
            for (int k = 0; k < 4; k++) Ash(Slot[_slotOf[i2]] + new Vector2(Random.Range(-0.3f, 0.3f), -0.1f));
            if (_placed == Logs) _stage = 1;
        }
    }

    private void Ash(Vector2 p)
    {
        var b = MatchKit.Box(_root, p, new Vector2(0.05f, 0.05f), new Color(0.55f, 0.52f, 0.5f, 0.9f), 9);
        _bits.Add(b, new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.3f, 0.8f)), 0.5f);
    }

    private void TickMatch(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (pressed && !_dragMatch && (Vector2.Distance(mouse, Head) < 0.6f || (!_lit && Vector2.Distance(mouse, MatchHome) < 0.5f)))
        {
            _dragMatch = true;
            _inStrip = false;
        }
        if (_lit)
        {
            _matchT += dt;
            float f = 1f + 0.15f * Mathf.Sin(_t * 31f);
            _matchFlame.Scale2(f, f * (1f + 0.1f * Mathf.Sin(_t * 23f)));
            _headGlow.color = new Color(1f, 0.7f, 0.3f, 0.55f);
            if (_matchT > MatchLife) { Hint("THE MATCH BURNT OUT"); Reset(); return; }
        }
        if (!_dragMatch) return;
        PlaceMatch(mouse, _lit ? 70f : 10f);
        _match.R.sortingOrder = 12;
        if (!_lit)
        {
            // Strich ueber die Reibflaeche: Kopf in der Flaeche, Weg und Tempo messen
            bool inside = MatchKit.In(mouse, StripAt, StripHalf + new Vector2(0.05f, 0.1f));
            if (inside && !_inStrip) { _inStrip = true; _stripX0 = mouse.x; _stripT = 0f; }
            if (_inStrip)
            {
                _stripT += dt;
                float dist = Mathf.Abs(mouse.x - _stripX0);
                if (dist >= StrikeLen)
                {
                    _inStrip = false;
                    if (dist / Mathf.Max(0.01f, _stripT) >= StrikeSpeed) Light();
                    else { Smoke(mouse); Hint("STRIKE FASTER"); _stripX0 = mouse.x; _stripT = 0f; _inStrip = inside; }
                }
                else if (!inside) { _inStrip = false; if (dist > 0.2f) Smoke(mouse); }
            }
        }
        if (down) return;
        _dragMatch = false;
        if (_lit && MatchKit.In(mouse, FireAt + new Vector2(0f, 0.1f), new Vector2(1.2f, 0.75f)))
        {
            _fire = Kindle;
            _stage = 2;
            _lit = false;
            _match.Shown = false;
            _matchFlame.Shown = false;
            _headGlow.enabled = false;
            return;
        }
        if (_lit) Hint("HOLD IT TO THE LOGS");
        if (!_lit) PlaceMatch(MatchHome + new Vector2(MatchLen / 2f, 0f), 0f);
    }

    private void Light()
    {
        _lit = true;
        _matchT = 0f;
        _matchFlame.Scale = 1f;
        for (int k = 0; k < 6; k++)
        {
            var b = MatchKit.Box(_root, Head, new Vector2(0.05f, 0.05f), new Color(1f, 0.8f, 0.3f), 15);
            _bits.Add(b, new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(0.2f, 1.4f)), 0.35f);
        }
    }

    private void Smoke(Vector2 p)
    {
        var g = MbKit.Glow(_root, p, 0.35f, new Color(0.8f, 0.8f, 0.8f, 0.6f), 15);
        _bits.Add(g, new Vector2(Random.Range(-0.1f, 0.1f), 0.6f), 0.6f);
    }

    /// <summary>Streichholz zurueck in die Schachtel (ausgegangen): neu anreissen.</summary>
    private void Reset()
    {
        _lit = false;
        _dragMatch = false;
        _matchFlame.Scale = 0f;
        _headGlow.color = new Color(1f, 0.7f, 0.3f, 0f);
        PlaceMatch(MatchHome + new Vector2(MatchLen / 2f, 0f), 0f);
    }

    private void TickBellows(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (pressed && MatchKit.In(mouse, BellowsAt + new Vector2(0f, 0.35f), new Vector2(1.0f, 0.55f))) { _bellowsHeld = true; _pressY = mouse.y; }
        if (!down) _bellowsHeld = false;
        float want = _bellowsHeld ? Mathf.Clamp01((_pressY - mouse.y) / Squeeze) : 0f;
        _squeeze = _bellowsHeld ? want : Mathf.MoveTowards(_squeeze, 0f, dt * 5f);
        _bellows.Scale2(1f + 0.04f * _squeeze, 1f - 0.45f * _squeeze);
        if (_squeeze <= 0.25f) _armed = true;
        if (_armed && _squeeze >= 0.8f)
        {
            _armed = false;
            _fire = Mathf.Min(1f, _fire + Puff);
            for (int k = 0; k < 3; k++)
            {
                var g = MbKit.Glow(_root, Nozzle, 0.3f, new Color(1f, 1f, 1f, 0.5f), 9);
                _bits.Add(g, new Vector2(-2.2f + Random.Range(-0.3f, 0.3f), Random.Range(-0.2f, 0.4f)), 0.4f);
            }
            if (_fire >= 1f)
            {
                _stage = 3;
                MbKit.Say(_msg, "THE FIRE ROARS");
                if (_live) SabKit.Send(SystemTypes.LifeSupp, LifeSuppSystemType.AddUserOp | (_console & LifeSuppSystemType.ConsoleIdMask));
                Done = true;
                return;
            }
        }
        if (_fire > Kindle) _fire = Mathf.Max(Kindle, _fire - Decay * dt);
    }

    private void ShowFire(float dt)
    {
        float lvl = _stage >= 2 ? _fire : 0f;
        for (int i = 0; i < 3; i++)
        {
            float k = i == 1 ? lvl : Mathf.Clamp01((lvl - 0.3f) / 0.7f);
            float wob = 1f + 0.1f * Mathf.Sin(_t * (17f + i * 5f) + i);
            float s = k <= 0f ? 0f : (0.45f + 1.15f * k) * wob;
            _flames[i].Scale2(s * (0.9f + 0.1f * Mathf.Sin(_t * 13f + i)), s);
        }
        _glow.color = new Color(1f, 0.55f, 0.15f, Mathf.Clamp01(lvl) * (0.55f + 0.05f * Mathf.Sin(_t * 9f)));
        if (lvl > 0.5f && Random.value < dt * 8f * lvl)
        {
            var b = MatchKit.Box(_root, FireAt + new Vector2(Random.Range(-0.5f, 0.5f), 0.4f), new Vector2(0.04f, 0.04f), new Color(1f, 0.75f, 0.3f), 8);
            _bits.Add(b, new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.2f)), 0.7f);
        }
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            for (int i = 0; i < Logs; i++) _script.Drag(Home[i], Grate + new Vector2(0.1f * (i - 1), 0.3f), 0.28f);
            var grab = MatchHome + new Vector2(0.3f, 0f);
            // von rechts ausserhalb der Reibflaeche ansetzen, dann ein schneller Strich nach links
            var side = new Vector2(StripAt.x + StripHalf.x + 0.3f, MatchHome.y);
            var s0 = new Vector2(side.x, StripAt.y);
            var s1 = StripAt - new Vector2(StripHalf.x - 0.05f, 0f);
            _script.Seg(grab, grab, 0.08f, false).Seg(grab, grab, 0.06f, true).Seg(grab, side, 0.15f, true).Seg(side, s0, 0.12f, true)
                   .Seg(s0, s1, 0.18f, true).Seg(s1, FireAt + new Vector2(0f, 0.1f), 0.45f, true)
                   .Seg(FireAt, FireAt, 0.08f, true).Seg(FireAt, FireAt, 0.15f, false);
            for (int k = 0; k < 6; k++)
                _script.Seg(BellowsGrip, BellowsGrip, 0.08f, false).Seg(BellowsGrip, BellowsGrip, 0.05f, true)
                       .Seg(BellowsGrip, BellowsGrip - new Vector2(0f, 0.6f), 0.16f, true).Seg(BellowsGrip - new Vector2(0f, 0.6f), BellowsGrip, 0.1f, false);
            _script.Wait(Vector2.zero, 0.5f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
