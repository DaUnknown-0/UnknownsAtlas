// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "tuner" (10.12.2026), Comms-Sabotage ("Snowed-In Radio" in Hollowmere Winter): erst drei vereiste Stellen an der
// Antenne freiklopfen (je zwei Klicks, das Eis splittert), dann zwei Raeder am Funkgeraet. Mit dem groben sucht man, bis im
// Rauschen eine Stimme auftaucht (die Wellenlinie wird ruhiger), mit dem feinen glaettet man sie. Die Frequenz ist je Runde
// eine andere. Fertig: HudOverride repariert (RpcUpdateSystem Comms 0, wie "cctv"/"antenna").
// Ohne Eis (zweites Kleid): Kartentext "tuner:ICE" -> "OFF" laesst den Vorschritt weg.
// Bilder: task_tuner_antenna, _ice, _radio, _knob (.png); jedes darf fehlen. Wellenlinie, Skala und Marke zeichnet der Code.

using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class MbTunerMechanic : IAtlasMechanic
{
    public string Name => "tuner";
    const int Chunks = 3, WavePts = 56;
    const float CoarseTol = 0.035f, FineTol = 0.07f, HoldNeed = 0.6f, VoiceWin = 0.15f;
    static readonly Vector2 MastAt = new(-2.35f, -0.05f);
    static readonly Vector2[] ChunkAt = { new(-2.3f, 1.2f), new(-2.05f, 0.2f), new(-2.55f, -0.8f) };
    // Lage passend zum Radiobild (Fenster oben, Stoffbespannung unten): Wellenbild im Fenster, Skala dazwischen, Raeder unten
    static readonly Vector2 RadioAt = new(0.85f, -0.15f), ScreenAt = new(0.85f, 0.32f), ScreenSize = new(2.9f, 1.15f);
    static readonly Vector2 BandAt = new(0.85f, -0.52f);
    const float BandW = 2.8f;
    static readonly Vector2 KC = new(0.05f, -1.27f), KF = new(1.75f, -1.27f);

    private Transform _root;
    private bool _live, _iceStep;
    private readonly MbPart[] _chunk = new MbPart[Chunks];
    private readonly int[] _hits = new int[Chunks];
    private readonly float[] _shake = new float[Chunks];
    private MbPart _knobC, _knobF;
    private SpriteRenderer _marker, _screen;
    private MbPart _radio;
    private float _dimA;
    private LineRenderer _wave;
    private Rotary _rc, _rf;
    private TextMeshPro _msg;
    private readonly MbBits _bits = new();
    private InputScript _script;

    private float _c, _f, _tc, _tf, _hold, _t, _hint;
    private int _broken;

    public float Progress => Done ? 1f : !Tuning ? _broken / (float)Chunks * 0.3f
        : (_iceStep ? 0.3f : 0f) + (_iceStep ? 0.7f : 1f) * Quality * 0.95f;
    public bool Done { get; private set; }
    /// <summary>Ein anderer hat behoben: still schliessen, kein Stempel und kein Ton (RV2).</summary>
    public bool Leave { get; private set; }

    private bool Tuning => !_iceStep || _broken >= Chunks;
    private float Voice => Mathf.Clamp01(1f - Mathf.Abs(_c - _tc) / VoiceWin);
    private float Fine => Mathf.Clamp01(1f - Mathf.Abs(_f - _tf) / 0.6f);
    private float Quality => Voice * (0.55f + 0.45f * Fine);
    private HudOverrideSystemType Sys => SabKit.Sys<HudOverrideSystemType>(SystemTypes.Comms);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        _live = AtlasMinigame.DiagStep < 0 && Sys != null;
        _iceStep = AtlasTaskKit.T("ICE") != "OFF";
        var rnd = MbKit.RoundRandom(4242);
        _tc = 0.15f + (float)rnd.NextDouble() * 0.7f;
        _tf = ((float)rnd.NextDouble() < 0.5f ? -1f : 1f) * (0.35f + (float)rnd.NextDouble() * 0.45f);
        do _c = Random.Range(0.05f, 0.95f); while (Mathf.Abs(_c - _tc) < 0.3f);
        _f = 0f;

        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        MbKit.Part(root, "task_tuner_antenna.png", MastAt, 1, new Vector2(0.25f, 4.0f), new Color(0.45f, 0.45f, 0.5f));
        for (int i = 0; i < Chunks; i++)
        {
            _chunk[i] = MbKit.Part(root, "task_tuner_ice.png", ChunkAt[i], 3, new Vector2(0.7f, 0.6f), new Color(0.75f, 0.9f, 1f), true);
            _chunk[i].Rot = i * 37f;
            if (!_iceStep) _chunk[i].Shown = false;
        }
        if (!_iceStep) _broken = Chunks;

        _radio = MbKit.Part(root, "task_tuner_radio.png", RadioAt, 1, new Vector2(4.5f, 3.7f), new Color(0.45f, 0.3f, 0.2f));
        // Anzeige folgt dem abgerundeten Fenster im Radiobild (Fenster 303 x 129 px, Ecken etwa 40 px, Mitte 1 px links und
        // 42 px ueber der Bildmitte); ohne Bild die alte Flaeche
        _screen = _radio.Plain
            ? MatchKit.Box(root, ScreenAt, ScreenSize, new Color(0.06f, 0.14f, 0.1f), 3)
            : WmcShapes.Pill(root, RadioAt + new Vector2(-0.015f, 0.425f), new Vector2(3.0f, 1.27f), new Color(0.06f, 0.14f, 0.1f), 3, 0.4f).P.R;
        _wave = MatchKit.Line(root, new Color(0.55f, 1f, 0.6f), 0.045f, 5, WavePts);
        MatchKit.Box(root, BandAt, new Vector2(BandW + 0.1f, 0.12f), new Color(0.12f, 0.09f, 0.07f), 3);
        for (int k = 0; k <= 10; k++)
            MatchKit.Box(root, BandAt + new Vector2(-BandW / 2f + BandW * k / 10f, 0.11f), new Vector2(0.03f, k % 5 == 0 ? 0.16f : 0.09f),
                new Color(0.95f, 0.88f, 0.7f, 0.85f), 4);
        _marker = MatchKit.Box(root, BandAt, new Vector2(0.06f, 0.3f), new Color(1f, 0.35f, 0.2f), 5);
        _knobC = MbKit.Part(root, "task_tuner_knob.png", KC, 4, new Vector2(1.05f, 1.05f), new Color(0.3f, 0.22f, 0.16f), true);
        _knobF = MbKit.Part(root, "task_tuner_knob.png", KF, 4, new Vector2(1.05f, 1.05f), new Color(0.3f, 0.22f, 0.16f), true);
        _knobF.Scale = 0.68f;
        if (_knobC.Plain)
        {
            // Strich auf den schlichten Knoepfen, damit man das Drehen sieht
            MatchKit.Box(_knobC.T, new Vector2(0f, 0.3f), new Vector2(0.08f, 0.35f), new Color(0.95f, 0.88f, 0.7f), 5);
            MatchKit.Box(_knobF.T, new Vector2(0f, 0.3f), new Vector2(0.08f, 0.35f), new Color(0.95f, 0.88f, 0.7f), 5);
        }
        MatchKit.Text(root, KC + new Vector2(-0.85f, 0f), "COARSE", 1.4f, Color.white, 6);
        MatchKit.Text(root, KF + new Vector2(0.75f, 0f), "FINE", 1.4f, Color.white, 6);
        // Eingefroren: das Radio selbst abdunkeln (Bildfarbe), kein Rechteck darueber
        _dimA = _iceStep ? 0.5f : 0f;
        Dim();
        _rc = new Rotary(KC, 0.12f, 0.62f);
        _rf = new Rotary(KF, 0.08f, 0.48f);
        _msg = MbKit.Msg(root, _iceStep ? "KNOCK THE ICE OFF" : "FIND THE VOICE");
        ShowWave();
    }

    /// <summary>Radio, Knoepfe und Anzeige je nach _dimA abdunkeln.</summary>
    private void Dim()
    {
        float k = 1f - _dimA;
        var c = new Color(k, k, k * 1.05f, 1f);
        _radio.Tint(c);
        _knobC.Tint(c);
        _knobF.Tint(c);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt, 7f);
        for (int i = 0; i < Chunks; i++)
            if (_shake[i] > 0f)
            {
                _shake[i] -= dt;
                _chunk[i].Pos = ChunkAt[i] + new Vector2(Mathf.Sin(_t * 70f) * 0.05f * Mathf.Clamp01(_shake[i] / 0.2f), 0f);
            }
        var sys = Sys;
        if (!Done && !Leave && _live && sys != null && !sys.IsActive) Leave = true;
        if (Done || Leave) { if (_dimA > 0f) { _dimA = 0f; Dim(); } ShowWave(); return; }
        if (_hint > 0f) _hint -= dt;

        if (!Tuning)
        {
            if (pressed)
            {
                for (int i = 0; i < Chunks; i++)
                    if (_hits[i] < 2 && Vector2.Distance(mouse, ChunkAt[i]) < 0.42f) { Hit(i); break; }
                if (Vector2.Distance(mouse, KC) < 0.65f || Vector2.Distance(mouse, KF) < 0.5f) _hint = 1.2f;
            }
            MbKit.Say(_msg, _hint > 0f ? "FREE THE ANTENNA FIRST" : "KNOCK THE ICE OFF");
            ShowWave();
            return;
        }
        if (_dimA > 0f) { _dimA = Mathf.MoveTowards(_dimA, 0f, dt * 2f); Dim(); }

        _rc.Tick(mouse, down, pressed);
        _rf.Tick(mouse, down, pressed);
        _c = Mathf.Clamp01(_c - _rc.Delta / 720f);                       // im Uhrzeigersinn hoeher; eine Umdrehung = halbes Band
        _f = Mathf.Clamp(_f - _rf.Delta / 360f, -1f, 1f);
        _knobC.Rot = -_c * 720f;
        _knobF.Rot = -_f * 360f;
        MbKit.Place(_marker, BandAt + new Vector2(-BandW / 2f + BandW * _c, 0f));
        ShowWave();

        bool clear = Mathf.Abs(_c - _tc) < CoarseTol && Mathf.Abs(_f - _tf) < FineTol;
        _hold = clear ? _hold + dt : 0f;
        // "glatt ziehen" erst, wenn der Grobregler wirklich nah genug ist (vorher kam die Meldung schon bei leiser Stimme,
        // und wer dann nur noch fein drehte, kam nie zu CLEAR; RV2)
        MbKit.Say(_msg, clear ? "CLEAR!" : Mathf.Abs(_c - _tc) < CoarseTol ? "NOW SMOOTH IT OUT" : "FIND THE VOICE");
        if (_hold >= HoldNeed)
        {
            if (_live) SabKit.Send(SystemTypes.Comms, 0);
            Done = true;
            MbKit.Say(_msg, "WE HEAR YOU");
        }
    }

    private void Hit(int i)
    {
        _hits[i]++;
        _shake[i] = 0.2f;
        int n = _hits[i] == 1 ? 3 : 9;
        if (n == 9) AtlasTasks.DiagShotIn(0.18f, "tuner", "bits");     // die Splitter fliegen nur 0,6 s
        for (int k = 0; k < n; k++)
        {
            var b = MatchKit.Box(_root, ChunkAt[i], new Vector2(0.07f, 0.07f), AtlasTaskKit.Tint("#bits", new Color(0.8f, 0.93f, 1f)), 8);
            b.transform.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 90f));
            _bits.Add(b, new Vector2(Random.Range(-1.6f, 1.6f), Random.Range(0.4f, 2.2f)), 0.6f, Random.Range(-300f, 300f));
        }
        if (_hits[i] == 1)
        {
            // Sprung im Eis: heller, etwas kleiner
            _chunk[i].Tint(AtlasTaskKit.Tint("#crack", new Color(0.85f, 0.95f, 1f, 0.8f)));
            _chunk[i].Scale = 0.85f;
            return;
        }
        _chunk[i].Shown = false;
        _broken++;
    }

    private void ShowWave()
    {
        float voice = Tuning ? Voice : 0f, fine = Fine;
        float noise = Done ? 0f : Tuning ? Mathf.Clamp01(1f - voice * 0.6f - voice * fine * 0.4f) : 0.25f;
        float amp = Done ? 0.32f : 0.3f * voice;
        for (int k = 0; k < WavePts; k++)
        {
            float u = k / (float)(WavePts - 1);
            float x = -ScreenSize.x / 2f + 0.1f + (ScreenSize.x - 0.2f) * u;
            float y = amp * Mathf.Sin(x * 5f + _t * 7f) * (0.65f + 0.35f * Mathf.Sin(x * 1.3f + _t * 2.1f));
            y += noise * 0.42f * (Mathf.PerlinNoise(x * 7f + 3f, _t * 13f) * 2f - 1f);
            if (noise > 0.3f) y += noise * 0.12f * Random.Range(-1f, 1f);
            y = Mathf.Clamp(y, -ScreenSize.y / 2f + 0.07f, ScreenSize.y / 2f - 0.07f);
            MatchKit.Set(_wave, k, ScreenAt + new Vector2(x, y), 5);
        }
        var col = Color.Lerp(new Color(0.55f, 0.85f, 0.6f), new Color(0.65f, 1f, 0.7f), voice);
        _wave.startColor = _wave.endColor = Tuning ? col : new Color(0.4f, 0.55f, 0.45f, 0.6f);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            if (_iceStep)
                for (int i = 0; i < Chunks; i++) { _script.Tap(ChunkAt[i]); _script.Tap(ChunkAt[i]); }
            _script.Wait(KC, 0.2f);
            _script.Arc(KC, 0.4f, 90f, -(_tc - _c) * 720f, 0.9f);
            _script.Arc(KF, 0.3f, 90f, -(_tf - _f) * 360f, 0.6f);
            _script.Wait(Vector2.zero, 1.5f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
