// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "darksearch" (10.12.2026), Licht-Sabotage ("Lights Out" in Hollowmere Winter): das Minispiel ist selbst dunkel,
// nur ein kleiner, leicht flackernder Lichtkreis folgt der Maus (Winterkleid: eine Kerze). Damit die eine verrusste Sicherung
// im Kasten finden und herausziehen, die neue aus dem Fach einsetzen und den Hauptschalter hochdruecken. Der Hauptschalter
// stellt alle Schalter des Systems richtig (SwitchSystem, je falschem Schalter ein RpcUpdateSystem wie bei "fusebox"); das
// Minispiel ist fertig, sobald das System wieder stimmt, egal von wem.
// Bilder: task_darksearch_box, _fuse, _fuse_sooty, _spare_tray, _plate, _lever, _candle, _flame (.png); jedes darf fehlen.

using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class MbDarkSearchMechanic : IAtlasMechanic
{
    public string Name => "darksearch";
    const int Fuses = 6, SwitchCount = 5;
    const float Light = 0.9f, PullDist = 0.45f, LeverReach = 0.85f;
    const int DarkOrder = 18;
    static readonly Rect Area = new(-3.25f, -2.25f, 6.5f, 4.5f);
    static readonly Vector2 BoxAt = new(-0.55f, -0.05f);
    static readonly Vector2 SpareAt = new(-2.6f, -1.45f), PlateAt = new(2.35f, -0.15f);
    static readonly Vector2 CandleOff = new(0.32f, -0.08f);
    static Vector2 SocketPos(int i) => BoxAt + new Vector2(-1.0f + (i % 3) * 1.0f, i < 3 ? 0.6f : -0.65f);

    private Transform _root;
    private bool _live;
    private int _sooty;
    private readonly MbPart[] _fuse = new MbPart[Fuses];
    private MbPart _spare, _lever, _candle, _flame;
    private SpriteRenderer _warm;
    private MbDarkness _dark;
    private TextMeshPro _msg;
    private readonly MbBits _bits = new();
    private InputScript _script;

    private int _stage;                          // 0 suchen und ziehen, 1 neue einsetzen, 2 Hauptschalter, 3 Licht an
    private int _grab = -1;                      // gefasste Sicherung
    private bool _pulled, _dragSpare, _leverHeld, _wrongThisPress;
    private Vector2 _pressAt;
    private float _t, _lever01, _sentT = -1f, _fade, _wiggleT;
    private int _wiggle = -1;
    private int _localActual, _localExpected;
    // Nachsenden (RV2): Stand beim letzten Senden, letzter gesehener Stand, Ruhezeit seit seiner Aenderung, eigene Wartezeit
    private int _sentFrom = -1, _seen = -1;
    private float _stillT, _waitT, _stillNeed, _okT;
    const float OkHold = 0.6f;
    private bool _changed;

    public float Progress => Done ? 1f : _stage == 0 ? (_grab == _sooty ? 0.2f : 0f) : _stage == 1 ? 0.35f : _stage == 2 ? 0.5f + _lever01 * 0.4f : 0.95f;
    public bool Done { get; private set; }
    /// <summary>Ein anderer hat behoben: still schliessen, kein Stempel und kein Ton (RV2).</summary>
    public bool Leave { get; private set; }
    public int Errors { get; private set; }

    private SwitchSystem Sys => SabKit.Sys<SwitchSystem>(SystemTypes.Electrical);
    private int Wrong
    {
        get
        {
            var s = _live ? Sys : null;
            return s == null ? _localActual ^ _localExpected : (s.ActualSwitches ^ s.ExpectedSwitches) & ((1 << SwitchCount) - 1);
        }
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        _live = AtlasMinigame.DiagStep < 0 && Sys != null;
        _localExpected = Random.Range(0, 32);
        do _localActual = Random.Range(0, 32); while (_localActual == _localExpected);
        _sooty = Random.Range(0, Fuses);

        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        _warm = MbKit.Glow(root, BoxAt, 6f, new Color(1f, 0.85f, 0.55f, 0f), 1);
        // Kasten: Bild mit Rueckwand und sechs Porzellansockeln an genau SocketPos (Feinschliff MF); ohne Bild schwarze Sockel
        var box = MbKit.Part(root, "task_darksearch_box.png", BoxAt, 2, new Vector2(3.4f, 2.9f), new Color(0.32f, 0.3f, 0.3f));
        for (int i = 0; i < Fuses; i++)
        {
            if (box.Plain) MatchKit.Box(root, SocketPos(i), new Vector2(0.46f, 0.82f), new Color(0.05f, 0.04f, 0.04f), 3);
            bool bad = i == _sooty;
            string file = bad ? "task_darksearch_fuse_sooty.png" : "task_darksearch_fuse.png";
            _fuse[i] = MbKit.Part(root, file, SocketPos(i), 4, new Vector2(0.4f, 0.75f), bad ? new Color(0.16f, 0.14f, 0.13f) : new Color(0.85f, 0.75f, 0.45f));
            if (bad && _fuse[i].Plain)
                for (int k = 0; k < 3; k++)
                    MbKit.Glow(_fuse[i].T, new Vector2(Random.Range(-0.12f, 0.12f), Random.Range(-0.25f, 0.25f)), 0.35f, new Color(0f, 0f, 0f, 0.7f), 5);
        }
        MbKit.Part(root, "task_darksearch_spare_tray.png", SpareAt + new Vector2(0f, -0.3f), 2, new Vector2(1.1f, 0.35f), new Color(0.4f, 0.28f, 0.18f));
        _spare = MbKit.Part(root, "task_darksearch_fuse.png", SpareAt, 6, new Vector2(0.4f, 0.75f), new Color(0.85f, 0.75f, 0.45f));
        _spare.Rot = 90f;
        MbKit.Part(root, "task_darksearch_plate.png", PlateAt, 2, new Vector2(1.0f, 1.9f), new Color(0.3f, 0.3f, 0.33f));
        _lever = MbKit.Part(root, "task_darksearch_lever.png", PlateAt, 5, new Vector2(0.22f, 0.85f), new Color(0.75f, 0.2f, 0.15f),
            pivot: new Vector2(0.5f, 0.08f));
        ShowLever();

        _dark = new MbDarkness(root, Area, new Color(0.02f, 0.02f, 0.04f, 0.97f), DarkOrder);
        _candle = MbKit.Part(root, "task_darksearch_candle.png", Vector2.zero, 19, new Vector2(0.34f, 0.44f), new Color(0.93f, 0.9f, 0.8f),
            pivot: new Vector2(0.5f, 1f));
        _flame = MbKit.Part(root, "task_darksearch_flame.png", Vector2.zero, 19, new Vector2(0.16f, 0.26f), new Color(1f, 0.7f, 0.2f), true,
            new Vector2(0.5f, 0.05f));
        _msg = MbKit.Msg(root, "FIND THE SOOTY FUSE");
        MoveLight(BoxAt + new Vector2(1.2f, -1.3f));
    }

    private void MoveLight(Vector2 mouse)
    {
        float r = Light * (1f + 0.04f * Mathf.Sin(_t * 11f) + 0.03f * Mathf.Sin(_t * 27f + 1.3f));
        _dark.Set(mouse, r);
        var c = _dark.Center;
        var flameAt = c + CandleOff;
        _flame.Pos = flameAt;
        _flame.Scale2(1f + 0.12f * Mathf.Sin(_t * 19f), 1f + 0.18f * Mathf.Sin(_t * 23f + 0.5f));
        _candle.Pos = flameAt + new Vector2(0f, 0.01f);
    }

    private void ShowLever() => _lever.Rot = Mathf.Lerp(165f, 15f, MbKit.Ease(_lever01));

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt, 6f);
        if (Leave) return;
        if (Done)
        {
            // Licht an: die Dunkelheit weicht, die Kerze verlischt
            _fade = Mathf.Min(1f, _fade + dt / 0.45f);
            _dark.Fade(1f - _fade);
            // Kerze verlischt schneller als das Dunkel weicht und verschwindet dann ganz (sonst blieb sie halb sichtbar stehen)
            float c = Mathf.Clamp01(1f - _fade * 3f);
            _candle.Alpha(c);
            _flame.Alpha(c);
            if (c <= 0f) { _candle.Shown = false; _flame.Shown = false; }
            _warm.color = new Color(1f, 0.85f, 0.55f, 0.35f * _fade);
            return;
        }
        MoveLight(mouse);
        if (_wiggleT > 0f)
        {
            _wiggleT -= dt;
            if (_wiggle >= 0) _fuse[_wiggle].Rot = Mathf.Sin(_t * 60f) * 9f * Mathf.Clamp01(_wiggleT / 0.3f);
        }

        if (_stage == 3)
        {
            // Hauptschalter oben: warten, bis das System stimmt. Nachsenden nur, wenn danach noch etwas falsch ist UND entweder
            // ein neuer Systemstand eingetroffen ist (und 0,4 bis 1,4 s stillsteht, zufaellig, damit nicht mitten in die eigenen
            // Meldungen und nicht im Takt mit einem zweiten Spieler gesendet wird) oder die Wartezeit von 2,0 s plus Zufall
            // 0 bis 1,5 s um ist. Vorher wurde alle 1,2 s blind nachgeschickt: zwei Spieler am selben Kasten oder ein langsamer
            // Host drehten die Schalter so wieder falsch (RV2).
            // Fertig erst, wenn das System 0,6 s lang stimmt: druecken zwei Spieler den Hauptschalter im selben Moment, stimmt
            // es kurz (die eigenen Meldungen), dann kommen die des anderen an und drehen dieselben Schalter zurueck. Vorher
            // schlossen beide Minispiele als fertig und das Licht blieb aus (Zwei-Client-Lauf 12.12.).
            if (Wrong == 0)
            {
                _okT += dt;
                if (_okT >= OkHold) Done = true;
                return;
            }
            if (_okT > 0f) { _okT = 0f; _changed = true; _stillT = 0f; }   // wieder falsch: nach der Zufallsruhe nachsenden
            _sentT += dt;
            var s = Sys;
            int now = s != null ? s.ActualSwitches : _localActual;
            if (now != _seen) { _seen = now; _stillT = 0f; if (now != _sentFrom) _changed = true; }
            else _stillT += dt;
            if ((_changed && _stillT >= _stillNeed) || _sentT >= _waitT) SendFix();
            return;
        }
        if (_live && Wrong == 0) { _stage = 3; Leave = true; return; }   // jemand anderes hat repariert: still schliessen

        switch (_stage)
        {
            case 0: TickPull(mouse, down, pressed); break;
            case 1: TickInsert(mouse, down, pressed); break;
            case 2: TickLever(dt, mouse, down, pressed); break;
        }
        MbKit.Say(_msg, _stage == 0 ? "FIND THE SOOTY FUSE" : _stage == 1 ? "INSERT THE NEW FUSE" : _stage == 2 ? "PUSH THE MAIN SWITCH UP" : "LIGHTS ON");
    }

    private void TickPull(Vector2 mouse, bool down, bool pressed)
    {
        if (pressed)
        {
            _grab = -1;
            _wrongThisPress = false;
            for (int i = 0; i < Fuses; i++)
                if (MatchKit.In(mouse, SocketPos(i), new Vector2(0.28f, 0.45f))) { _grab = i; _pressAt = mouse; }
        }
        if (_grab < 0) return;
        if (!down)
        {
            if (_pulled && _grab == _sooty)
            {
                // die alte Sicherung faellt weg
                var f = _fuse[_sooty];
                f.R.sortingOrder = 16;
                f.R.transform.SetParent(_root, true);
                f.Shown = false;
                _bits.Add(f.R, new Vector2(Random.Range(-0.6f, 0.6f), 0.8f), 0.9f, Random.Range(-200f, 200f));
                _stage = 1;
            }
            _grab = -1;
            _pulled = false;
            return;
        }
        if (_grab != _sooty)
        {
            // eine gute Sicherung sitzt fest: wackelt nur
            if (!_wrongThisPress && Vector2.Distance(mouse, _pressAt) > 0.25f)
            {
                _wrongThisPress = true;
                Errors++;
                _wiggle = _grab;
                _wiggleT = 0.3f;
            }
            return;
        }
        var bad = _fuse[_sooty];
        if (!_pulled && Vector2.Distance(mouse, _pressAt) > PullDist) _pulled = true;
        if (_pulled) { bad.Pos = mouse; bad.R.sortingOrder = 16; }
        else bad.Pos = SocketPos(_sooty) + (mouse - _pressAt) * 0.35f;
    }

    private void TickInsert(Vector2 mouse, bool down, bool pressed)
    {
        if (pressed && Vector2.Distance(mouse, _spare.Pos) < 0.5f) _dragSpare = true;
        if (!_dragSpare) return;
        _spare.Pos = mouse;
        _spare.Rot = 0f;
        _spare.R.sortingOrder = 16;
        if (down) return;
        _dragSpare = false;
        if (MatchKit.In(mouse, SocketPos(_sooty), new Vector2(0.45f, 0.55f)))
        {
            _spare.Pos = SocketPos(_sooty);
            _spare.R.sortingOrder = 4;
            for (int k = 0; k < 5; k++)
            {
                var b = MatchKit.Box(_root, SocketPos(_sooty) + new Vector2(0f, 0.4f), new Vector2(0.04f, 0.04f), new Color(1f, 0.85f, 0.4f), 17);
                _bits.Add(b, new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(0.3f, 1.5f)), 0.35f);
            }
            _stage = 2;
            return;
        }
        _spare.Pos = SpareAt;
        _spare.Rot = 90f;
        _spare.R.sortingOrder = 6;
    }

    private void TickLever(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (pressed && MatchKit.In(mouse, PlateAt + new Vector2(0f, -0.2f), new Vector2(0.6f, 1.05f))) { _leverHeld = true; _pressAt = mouse; }
        if (!down) _leverHeld = false;
        _lever01 = _leverHeld ? Mathf.Clamp01((mouse.y - _pressAt.y) / LeverReach) : Mathf.MoveTowards(_lever01, 0f, dt * 4f);
        ShowLever();
        if (_lever01 < 0.97f) return;
        _lever01 = 1f;
        ShowLever();
        _stage = 3;
        MbKit.Say(_msg, "LIGHTS ON");
        if (!_live) { Done = true; return; }
        SendFix();
    }

    private void SendFix()
    {
        _sentT = 0f;
        _waitT = 2.0f + Random.Range(0f, 1.5f);
        _stillNeed = 0.4f + Random.Range(0f, 1.0f);
        _changed = false;
        _stillT = 0f;
        // immer aus dem gerade gelesenen Systemstand rechnen
        var s = Sys;
        _sentFrom = _seen = s != null ? s.ActualSwitches : _localActual;
        int wrong = Wrong;
        for (int i = 0; i < SwitchCount; i++) if (((wrong >> i) & 1) == 1) SabKit.Send(SystemTypes.Electrical, i);
        if (AtlasMapShot.AutotestRun) AtlasPlugin.Logger.LogInfo($"[Atlas/Task] darksearch: main switch, toggled 0x{wrong:X2}");
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            // suchen: erst zwei andere Fassungen ableuchten, dann die verrusste
            var start = BoxAt + new Vector2(1.2f, -1.3f);
            var a = SocketPos((_sooty + 2) % Fuses);
            var b = SocketPos((_sooty + 4) % Fuses);
            var bad = SocketPos(_sooty);
            var outAt = bad + new Vector2(0.3f, -1.0f);
            var sock = bad;
            var lever = PlateAt + new Vector2(0f, -0.6f);
            _script.Seg(start, a, 0.35f, false).Seg(a, b, 0.35f, false).Seg(b, bad, 0.35f, false)
                   .Seg(bad, bad, 0.1f, false).Seg(bad, bad, 0.06f, true).Seg(bad, outAt, 0.3f, true).Seg(outAt, outAt, 0.1f, false)
                   .Seg(outAt, SpareAt, 0.4f, false).Seg(SpareAt, SpareAt, 0.08f, true).Seg(SpareAt, sock, 0.45f, true)
                   .Seg(sock, sock, 0.06f, true).Seg(sock, sock, 0.12f, false)
                   .Seg(sock, lever, 0.45f, false).Seg(lever, lever, 0.06f, true).Seg(lever, lever + new Vector2(0f, 1.1f), 0.3f, true)
                   .Seg(lever + new Vector2(0f, 1.1f), lever + new Vector2(0f, 1.1f), 0.1f, true).Wait(lever, 1.5f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
