// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "infusion" (11.12.): Aufguss in der Sauna. Die Kelle im Eimer fassen (sie fuellt sich), ueber die heissen Steine ziehen
// und loslassen: es zischt und dampft. Dreimal. Danach mit dem Handtuch wedeln (schnelle Zuege hin und her), bis die Dampfwolke
// die Baenke erreicht; ohne Wedeln sinkt sie langsam zurueck. Wasser, das weder ueber den Steinen noch im Eimer landet, ist
// verschuettet (Fehler, neu eintauchen).
// GbGuestsMechanic (unten) ist die Art "infusion" der Aufgabe "Look After the Guests" (AlignEngineOutput): an der Konsole
// entscheidet die ConsoleId (1 = Sauna, 0 = Bar), ohne Konsole (Vorschau, Autotest) der Schritt (0 = Sauna, 1 = Bar).
// Bilder (ueber TaskArt): task_infusion_bucket.png (Holzeimer mit Wasser), task_infusion_ladle.png (Holzkelle, Schoepfer links,
// Stiel nach rechts), task_infusion_stove.png (Saunaofen mit Steinen oben), task_infusion_bench.png (Saunabaenke),
// task_infusion_towel.png (Handtuch), task_infusion_cloud.png (Dampfwolke). Feinschliff 11.12.: task_infusion_scene.png (Saunaraum,
// Szene im Tafelrahmen), Zaehler als Holzschild mit drei kleinen Kellen, Wasser in der Kelle gerundet.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GbInfusionMechanic : IAtlasMechanic
{
    public string Name => "infusion";
    const int Pours = 3;
    const float StrokeMin = 0.45f, StrokeGain = 0.13f, SteamDecay = 0.05f;
    static readonly Vector2 BucketC = new(-2.35f, -1.45f), BucketZone = new(1.4f, 1.2f);
    static readonly Vector2 StoveC = new(0.75f, -1.2f), StonesC = new(0.75f, -0.55f), StonesZone = new(2.0f, 1.2f);
    static readonly Vector2 BenchC = new(1.75f, 1.05f), CloudFrom = new(0.75f, -0.35f), CloudTo = new(1.75f, 1.25f);
    static readonly Vector2 LadleHome = new(-2.35f, -1.15f), TowelHome = new(-1.1f, 0.4f);
    static readonly Color Water = new(0.45f, 0.75f, 1f, 0.95f);

    private WmcPic _ladle, _towel, _cloud, _bench;
    private WmcPill _drop;
    private readonly WmcPic[] _marks = new WmcPic[Pours];
    private TextMeshPro _msg;
    private WmcPuffs _steam, _splash, _drips;
    private int _poured, _errors;
    private bool _holdLadle, _full, _towelOn, _holdTowel;
    private float _t, _pourT = -1f, _steamLv, _shownLv, _lastX, _dirDist, _strokeT, _shake, _doneAt = -1f, _hint;
    private int _dir;
    private Vector2 _ladlePos = LadleHome;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _poured * 0.15f + Mathf.Clamp01(_steamLv) * 0.55f;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "DIP, POUR ON THE STONES");
        GbKit.Scene(root, "task_infusion_scene.png");
        _bench = WmcKit.Img(root, "task_infusion_bench.png", BenchC, 1, new Vector2(3.0f, 1.2f), new Color(0.72f, 0.5f, 0.3f));
        WmcKit.Img(root, "task_infusion_stove.png", StoveC, 2, new Vector2(2.1f, 1.6f), new Color(0.32f, 0.32f, 0.36f));
        WmcKit.Img(root, "task_infusion_bucket.png", BucketC, 3, new Vector2(1.2f, 1.0f), new Color(0.6f, 0.42f, 0.25f));
        _cloud = WmcKit.Img(root, "task_infusion_cloud.png", CloudFrom, 9, new Vector2(1.6f, 1.0f), new Color(1f, 1f, 1f, 0.75f));
        _cloud.Scale = 0.3f;
        _cloud.Tint(new Color(1f, 1f, 1f, 0f));
        _steam = new WmcPuffs(root, 14, new Color(1f, 1f, 1f, 0.55f), 8) { From = StonesC, Spread = 0.6f, Rise = 1.1f, Size = 0.45f, Rate = 1.5f };
        _splash = new WmcPuffs(root, 10, Water, 6) { Spread = 0.25f, Rise = -0.5f, Size = 0.12f, Rate = 0f };
        _drips = new WmcPuffs(root, 10, Water, 7) { Spread = 0.15f, Rise = -0.7f, Size = 0.1f, Rate = 0f };
        _ladle = WmcKit.Img(root, "task_infusion_ladle.png", LadleHome, 5, new Vector2(1.6f, 0.42f), new Color(0.75f, 0.55f, 0.32f),
            new Vector2(0.14f, 0.5f));
        _drop = WmcShapes.Pill(_ladle.T, Vector2.zero, new Vector2(0.3f, 0.15f), Water, 6, 0.075f);
        _drop.On = false;
        _towel = WmcKit.Img(root, "task_infusion_towel.png", TowelHome, 10, new Vector2(1.3f, 0.95f), new Color(0.92f, 0.92f, 0.95f));
        _towel.On = false;
        // drei Aufguss-Marken links oben (unter der Ueberschrift, rechts vom Schliessknopf)
        var marks = GbKit.Counter(root, new Vector2(-2.05f, 1.55f), Pours, 0.48f, "task_infusion_ladle.png", new Vector2(1.6f, 0.42f),
            new Color(0.75f, 0.55f, 0.32f), 0.27f, 35f);
        for (int i = 0; i < Pours; i++) _marks[i] = marks[i];
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _shake = WmcKit.Decay(_shake, dt, 3f);
        _steam.Tick(dt);
        _splash.Tick(dt);
        _drips.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) GbKit.Say(_msg, _poured < Pours ? "DIP, POUR ON THE STONES" : "WAVE THE TOWEL"); }

        if (_poured < Pours) TickLadle(dt, mouse, down, pressed);
        else TickTowel(dt, mouse, down, pressed);

        // Dampfwolke zwischen Steinen und Baenken, nach Dampfstand
        _shownLv = Mathf.MoveTowards(_shownLv, Mathf.Clamp01(_steamLv), dt * 1.5f);
        float k = _poured < Pours ? _poured / (float)Pours * 0.15f : 0.15f + _shownLv * 0.85f;
        _cloud.Pos = Vector2.Lerp(CloudFrom, CloudTo, k) + new Vector2(Mathf.Sin(_t * 1.7f) * 0.06f, Mathf.Sin(_t * 2.3f) * 0.04f);
        _cloud.Scale = 0.35f + k * 0.75f;
        _cloud.Tint(new Color(1f, 1f, 1f, Mathf.Clamp01(0.15f + k * 1.2f) * (_poured == 0 ? 0f : 1f)));
        _steam.Rate = 1.5f + _poured * 2f;
        if (Done)
        {
            float e = _t - _doneAt;
            _bench.Tint(Color.Lerp(Color.white, new Color(1f, 0.93f, 0.85f), Mathf.Clamp01(e * 2f)));
            _towel.Pos = Vector2.Lerp(_towel.Pos, TowelHome, dt * 4f);
        }
    }

    private void TickLadle(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (_pourT >= 0f)
        {
            // Giessen: Kelle kippt, Tropfen fallen, dann zurueck in den Eimer
            _pourT += dt;
            _ladle.Angle = -Mathf.Min(1f, _pourT / 0.2f) * 70f;
            _drips.From = _ladlePos + new Vector2(0.05f, -0.1f);
            _drips.Rate = _pourT < 0.35f ? 30f : 0f;
            if (_pourT > 0.55f)
            {
                _pourT = -1f;
                _drips.Rate = 0f;
                if (_poured >= Pours) { _towelOn = true; _towel.On = true; GbKit.Say(_msg, "WAVE THE TOWEL"); }
            }
            return;
        }
        if (pressed && (Vector2.Distance(mouse, _ladlePos) < 0.8f || GbKit.InRect(mouse, BucketC, BucketZone)))
        {
            _holdLadle = true;
            if (GbKit.InRect(mouse, BucketC, BucketZone) && !_full) { _full = true; GbKit.Sfx("click", 0.35f); }
        }
        if (_holdLadle && down)
        {
            _ladlePos = Vector2.Lerp(_ladlePos, mouse, Mathf.Min(1f, dt * 18f));
            if (!_full && GbKit.InRect(_ladlePos, BucketC, BucketZone)) { _full = true; GbKit.Sfx("click", 0.35f); }
            _ladle.Angle = 12f;
        }
        else if (_holdLadle)
        {
            _holdLadle = false;
            // Loslassen gilt dort, wo die Hand ist: die Kelle hinkt beim schnellen Zug sonst bis zu 0,9 hinterher (Pruefung 11.12.)
            _ladlePos = mouse;
            if (_full && GbKit.InRect(_ladlePos, StonesC, StonesZone))
            {
                _full = false;
                _poured++;
                _pourT = 0f;
                GbKit.CountOn(_marks[_poured - 1], 0.27f);
                _steam.Rate = 60f; _steam.Tick(0.1f);                       // Stoss Dampf
                GbKit.Sfx("spark", 0.55f);
            }
            else if (_full && !GbKit.InRect(_ladlePos, BucketC, BucketZone))
            {
                _full = false;
                _errors++;
                _splash.From = _ladlePos; _splash.Rate = 80f; _splash.Tick(0.1f); _splash.Rate = 0f;
                GbKit.Say(_msg, "SPILLED! DIP AGAIN");
                _hint = 1.2f;
            }
        }
        if (!_holdLadle && _pourT < 0f)
        {
            _ladlePos = Vector2.Lerp(_ladlePos, LadleHome, Mathf.Min(1f, dt * 6f));
            _ladle.Angle = 35f;                                          // Stiel lehnt am Eimerrand
        }
        _ladle.Pos = _ladlePos;
        _drop.On = _full;
    }

    private void TickTowel(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (!_towelOn) { TickLadle(dt, mouse, down, pressed); return; }
        // die Kelle kehrt in den Eimer zurueck, waehrend gewedelt wird
        _ladlePos = Vector2.Lerp(_ladlePos, LadleHome, Mathf.Min(1f, dt * 6f));
        _ladle.Pos = _ladlePos;
        _ladle.Angle = 35f;
        if (Done) return;
        _steamLv = WmcKit.Decay(_steamLv, dt, _holdTowel ? SteamDecay * 0.4f : SteamDecay);
        if (pressed) { _holdTowel = true; _lastX = mouse.x; _dir = 0; _dirDist = 0f; _strokeT = 0f; }
        if (!down) _holdTowel = false;
        var want = _holdTowel ? new Vector2(Mathf.Clamp(mouse.x, -2.6f, 2.4f), Mathf.Clamp(mouse.y, -0.6f, 1.2f)) : TowelHome;
        var p = Vector2.Lerp(_towel.Pos, want, Mathf.Min(1f, dt * 20f));
        float vx = (p.x - _towel.Pos.x) / Mathf.Max(dt, 1e-4f);
        _towel.Pos = p;
        _towel.Angle = Mathf.Clamp(-vx * 3f, -30f, 30f);
        if (!_holdTowel) return;

        // Zuege zaehlen: Richtungswechsel nach mindestens StrokeMin Weg, kurze Zuege bringen mehr
        float dx = mouse.x - _lastX;
        _lastX = mouse.x;
        _strokeT += dt;
        if (Mathf.Abs(dx) < 1e-4f) return;
        int s = dx > 0f ? 1 : -1;
        if (s != _dir && _dir != 0)
        {
            if (_dirDist >= StrokeMin)
            {
                float speed = _dirDist / Mathf.Max(0.05f, _strokeT);
                _steamLv += StrokeGain * Mathf.Clamp(speed / 4f, 0.35f, 1.2f);
                _steam.Rate = 40f; _steam.Tick(0.05f);
                if (_steamLv >= 1f)
                {
                    _steamLv = 1f; Done = true; _doneAt = _t;
                    GbKit.Say(_msg, "THE GUESTS ARE STEAMING");
                    GbKit.Sfx("pop", 0.5f);
                }
            }
            _dirDist = 0f; _strokeT = 0f;
        }
        _dir = s;
        _dirDist += Mathf.Abs(dx);
    }

    // Selbstlauf: dreimal vom Eimer auf die Steine ziehen, dann das Handtuch schnell hin und her
    private InputScript _script;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript().Wait(LadleHome, 0.3f);
            for (int i = 0; i < Pours; i++)
                _script.Drag(BucketC + new Vector2(0f, 0.2f), StonesC + new Vector2(0f, 0.1f), 0.45f).Wait(StonesC, 0.75f);
            Waves(_script);
        }
        else if (_script.Finished && !Done) { _script = new InputScript(); Waves(_script); }
        _script.Next(dt, out mouse, out down);
    }

    private static void Waves(InputScript s)
    {
        var a = new Vector2(-0.6f, 0.5f);
        var b = new Vector2(1.2f, 0.5f);
        s.Seg(a, a, 0.06f, false).Seg(a, a, 0.06f, true);
        for (int i = 0; i < 16; i++) s.Seg(a, b, 0.16f, true).Seg(b, a, 0.16f, true);
        s.Seg(a, a, 0.1f, false);
    }

    public void Dispose() { }
}

/// <summary>Art "infusion" der Aufgabe "Look After the Guests": an der Sauna-Konsole der Aufguss, an der Bar-Konsole der Zapfhahn.</summary>
internal sealed class GbGuestsMechanic : IAtlasMechanic
{
    private IAtlasMechanic _in = new GbInfusionMechanic();
    public string Name => _in.Name;
    public bool Leave => _in.Leave;
    public int Errors => _in.Errors;
    public float Progress => _in.Progress;
    public bool Done => _in.Done;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        bool bar = ctx != null && (ctx.FromConsole ? ctx.ConsoleId == 0 : ctx.Step % 2 == 1);
        if (bar) _in = new GbTaproomMechanic();
        _in.Build(root, ctx);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed) => _in.Tick(dt, mouse, down, pressed);
    public void Simulate(float dt, out Vector2 mouse, out bool down) => _in.Simulate(dt, out mouse, out down);
    public void Dispose() => _in.Dispose();
}
