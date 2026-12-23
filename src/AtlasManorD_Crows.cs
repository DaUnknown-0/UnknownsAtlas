// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "crows" (11.12., Auftrag CR): Kraehen im verschneiten Garten verscheuchen. Sie gleiten nacheinander heran und
// setzen sich auf Vogelscheuche, Futterhaus oder Mauer. Erschrecken lassen sie sich nur im Moment der Landung (Fluegel hoch,
// Beine vor, der Landeplatz leuchtet gelb): dann an der Schnur der Gartenglocke ziehen. Jede Kraehe, die gerade landet, fliegt
// davon. Zu frueh gelaeutet = Fehler und die Glocke pendelt kurz nach (Schnur gesperrt); zu spaet = sie sitzt, pickt, fliegt
// nach einer Weile selbst auf und kommt wieder (kostet Zeit). Sechs verscheucht = fertig. Zufall je Runde: Landeplaetze,
// Abstaende, Fluggeschwindigkeit, Seite, von der sie kommen.
// Bilder (ueber TaskArt, Kartenpaket task_wm_crows_*): task_crows_scene.png (Garten mit Mauer, 644 x 400),
// task_crows_glide.png, _flare.png (Landung), _sit.png, _flap.png (Auffliegen), alle 120 x 120 und nach rechts schauend,
// gemeinsamer Massstab, _sit und _flare auf der Unterkante; task_crows_scarecrow.png, _feeder.png, _post.png (Pfosten mit Arm), _bell.png.
// Schnur, Griff, Landemarken und Schallringe zeichnet der Baustein selbst.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmCrowsMechanic : IAtlasMechanic
{
    public string Name => "crows";
    const int Need = 6;
    const float Win = 0.5f, Grace = 0.12f;          // Landefenster vor dem Aufsetzen, Nachsicht danach (Sekunden)
    const float SitDur = 1.7f, LockT = 0.7f, Pull = 0.55f, CrowScale = 0.85f;
    const float CrowH = 1.2f;                       // Leinwandhoehe der Kraehenbilder (Einheiten)

    // Lagen (Tafelraum; Szenenbild y -2,03 bis 1,97). Fuesse der Bilder auf Boden y Ground.
    const float Ground = -1.95f;
    // Pfosten: Schaft 0,58 rechts der Bildmitte, damit er bei x 3,0 in der Szene steht; Arm unten bei 2,24 ueber dem Boden
    static readonly Vector2 ScarecrowAt = new(-1.85f, Ground), FeederAt = new(0.45f, Ground), PostAt = new(2.42f, Ground);
    static readonly Vector2 BellHang = new(2.02f, 0.29f);               // Aufhaengepunkt am Arm des Pfostens
    const float BellH = 0.56f;                                          // Glocke von der Oese bis zum Rand
    static readonly Vector2 HandleRest = new(2.02f, -0.92f);
    // Landeplaetze (Fuesse): Hut, linker und rechter Arm, Futterhausdach, Mauer zweimal
    static readonly Vector2[] Perches =
    {
        new(-1.91f, 0.52f), new(-2.65f, -0.15f), new(-1.05f, -0.1f), new(0.45f, 0.33f), new(-0.2f, -0.52f), new(1.42f, -0.52f),
    };
    static readonly Color Wood = new(0.55f, 0.36f, 0.2f), Rope = new(0.86f, 0.76f, 0.55f), Glow = new(1f, 0.86f, 0.3f);

    private sealed class Crow
    {
        public WmcPic Pic;
        public int State;               // 0 wartet, 1 fliegt an, 2 sitzt, 3 verscheucht, 4 fliegt selbst auf (kommt wieder), 5 weg
        public float T, Dur, Next, Fade;
        public int Perch = -1;
        public Vector2 From, Ctrl, Vel;
        public bool Flip;
    }

    private Transform _root;
    private readonly List<Crow> _crows = new();
    private readonly WmcPill[] _marks = new WmcPill[6];
    private Sprite _glide, _flare, _sit, _flap;
    private WmcPic _bell;
    private WmcPill _handle;
    private LineRenderer _cordOut, _cordIn;
    private readonly LineRenderer[] _waves = new LineRenderer[2];
    private readonly float[] _waveT = { 9f, 9f };
    private WmcPuffs _snow;
    private TextMeshPro _msg;
    private float _t, _hint, _swing, _swingClock, _lock, _puffT, _grabDy, _handleY;
    private bool _grab, _armed = true;
    private int _shooed, _errors;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _shooed / (float)Need;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_crows_scene.png");
        WmcScene.Shadow(root, ScarecrowAt + new Vector2(0f, 0.02f), 0.9f, 0.18f, 2, 0.3f);
        WmcScene.Shadow(root, FeederAt + new Vector2(0f, 0.02f), 0.6f, 0.14f, 2, 0.3f);
        WmcScene.Shadow(root, PostAt + new Vector2(0.58f, 0.02f), 0.6f, 0.14f, 2, 0.3f);
        WmcKit.Img(root, "task_crows_scarecrow.png", ScarecrowAt, 3, new Vector2(2.0f, 2.7f), new Color(0.6f, 0.45f, 0.25f), new Vector2(0.5f, 0f));
        WmcKit.Img(root, "task_crows_feeder.png", FeederAt, 3, new Vector2(0.9f, 2.3f), new Color(0.5f, 0.33f, 0.2f), new Vector2(0.5f, 0f));
        WmcKit.Img(root, "task_crows_post.png", PostAt, 3, new Vector2(0.25f, 2.45f), Wood, new Vector2(0.5f, 0f));

        for (int i = 0; i < Perches.Length; i++)
        {
            _marks[i] = WmcShapes.Pill(root, Perches[i] + new Vector2(0f, 0.02f), new Vector2(0.7f, 0.16f), new Color(Glow.r, Glow.g, Glow.b, 0f), 4, 0.08f, null, true);
        }

        // Glocke: Oese oben, pendelt um den Aufhaengepunkt; Schnur und Griff im Code
        _bell = WmcKit.Img(root, "task_crows_bell.png", BellHang, 6, new Vector2(0.5f, BellH), new Color(0.85f, 0.65f, 0.2f), new Vector2(0.5f, 1f));
        _cordOut = MatchKit.Line(root, WmcShapes.Ink, 0.085f, 5);
        _cordIn = MatchKit.Line(root, Rope, 0.045f, 6);
        _handle = WmcShapes.Pill(root, HandleRest, new Vector2(0.17f, 0.38f), Wood, 7, 0.08f);
        _handleY = HandleRest.y;
        for (int i = 0; i < _waves.Length; i++)
        {
            _waves[i] = MatchKit.Line(root, new Color(1f, 1f, 1f, 0f), 0.05f, 8, 33);
            _waves[i].enabled = false;
        }
        _snow = new WmcPuffs(root, 14, new Color(1f, 1f, 1f, 0.85f), 9) { Spread = 0.25f, Rise = 0.35f, Size = 0.16f, Rate = 0f };

        _glide = Load("task_crows_glide.png", new Vector2(0.5f, 0.5f));
        _flare = Load("task_crows_flare.png", new Vector2(0.5f, 0.5f));
        _sit = Load("task_crows_sit.png", new Vector2(0.5f, 0.5f));
        _flap = Load("task_crows_flap.png", new Vector2(0.5f, 0.5f));

        // Zwei sitzen schon da und fliegen gleich auf, die anderen kommen gestaffelt
        var order = WmcKit.Shuffled(Perches.Length);
        float next = 0.5f;
        for (int i = 0; i < Need; i++)
        {
            var c = new Crow { Pic = CrowPic(), Next = next };
            next += Random.Range(0.85f, 1.25f);
            if (i < 2)
            {
                c.State = 2; c.Perch = order[i]; c.T = SitDur - (1.3f + i * 0.5f);          // sichtbar beim Oeffnen, dann auf
                c.Flip = Perches[c.Perch].x > 0.5f;
                c.Pic.Pos = Perches[c.Perch] + new Vector2(0f, CrowH * 0.5f * CrowScale);
                Show(c, _sit);
            }
            else c.Pic.On = false;
            _crows.Add(c);
        }
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "RING THE BELL AS THEY LAND", 2.3f, Color.white, 30);
        Cord();
    }

    private static Sprite Load(string file, Vector2 pivot)
    {
        string f = WmcKit.Find(file);
        return f != null ? AtlasAssets.TaskSprite(f, 100f, pivot) : null;
    }

    private WmcPic CrowPic()
    {
        var pic = new WmcPic { T = WmcKit.Group(_root, "crow", Vector2.zero) };
        if (_glide != null)
        {
            pic.R = AtlasTaskKit.Sprite(pic.T, "task_white.png", 100f, Vector2.zero, 10);
            pic.R.sprite = _glide;
        }
        else
        {
            pic.Plain = true;
            pic.Base = new Color(0.12f, 0.12f, 0.15f);
            pic.R = MatchKit.Symbol(pic.T, Vector2.zero, 0, 0.7f, pic.Base, 10);
        }
        pic.Scale = CrowScale;
        return pic;
    }

    private static void Show(Crow c, Sprite s)
    {
        if (c.Pic.R == null) return;
        if (!c.Pic.Plain && s != null) c.Pic.R.sprite = s;
        c.Pic.R.flipX = c.Flip;
    }

    private bool Free(int perch)
    {
        foreach (var c in _crows) if (c.Perch == perch && (c.State == 1 || c.State == 2)) return false;
        return true;
    }

    private void Launch(Crow c)
    {
        int n = Perches.Length, start = Random.Range(0, n), pick = -1;
        for (int k = 0; k < n; k++) { int p = (start + k) % n; if (Free(p)) { pick = p; break; } }
        if (pick < 0) { c.Next = _t + 0.3f; return; }
        var to = Perches[pick];
        bool fromLeft = to.x > 1.2f ? Random.value < 0.75f : to.x < -1.2f ? Random.value < 0.25f : Random.value < 0.5f;
        c.Perch = pick;
        c.From = Fast.V2(fromLeft ? -2.9f : 2.9f, Random.Range(1.45f, 1.8f));
        c.Ctrl = Fast.V2(Mathf.Lerp(c.From.x, to.x, 0.55f), Mathf.Max(c.From.y, to.y + 0.5f) + 0.35f);
        c.Dur = Random.Range(1.45f, 1.85f);
        c.T = 0f;
        c.State = 1;
        c.Flip = !fromLeft;                                             // die Bilder schauen nach rechts
        c.Pic.On = true;
        Show(c, _glide);
    }

    private Vector2 Foot(Crow c, float k)
    {
        float u = 1f - (1f - k) * (1f - k);                             // bremst zum Aufsetzen hin
        var to = Perches[c.Perch];
        return (1f - u) * (1f - u) * c.From + 2f * (1f - u) * u * c.Ctrl + u * u * to;
    }

    /// <summary>Restzeit bis zum Aufsetzen (negativ = sitzt schon so lange).</summary>
    private static float Left(Crow c) => c.State == 1 ? c.Dur - c.T : c.State == 2 ? -c.T : 99f;

    private static bool Landing(Crow c) => (c.State == 1 && c.Dur - c.T <= Win) || (c.State == 2 && c.T <= Grace && c.Fade < 0f);

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _swingClock += dt;
        _swing = WmcKit.Decay(_swing, dt, 1.1f);
        _lock = WmcKit.Decay(_lock, dt, 1f);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) _msg.text = AtlasTaskKit.T("RING THE BELL AS THEY LAND"); }
        _puffT = WmcKit.Decay(_puffT, dt, 1f);
        _snow.Rate = _puffT > 0f ? 40f : 0f;
        _snow.Tick(dt);

        // Glockenschnur: Griff fassen und nach unten ziehen; unten laeutet sie einmal, oben ist sie wieder bereit
        if (!Done)
        {
            var h = Fast.V2(HandleRest.x, _handleY);
            if (pressed)
            {
                if (_lock <= 0f && (Fast.Dist(mouse, h) < 0.45f || OnCord(mouse))) { _grab = true; _grabDy = _handleY - mouse.y; }
                else if (_lock > 0f && Fast.Dist(mouse, h) < 0.45f) Hint("THE BELL IS STILL SWINGING", 0.8f);
                else Hint("PULL THE BELL CORD", 1.0f);
            }
            if (!down) _grab = false;
        }
        else _grab = false;
        float target = _grab ? Mathf.Clamp(mouse.y + _grabDy, HandleRest.y - Pull, HandleRest.y) : HandleRest.y;
        _handleY = Mathf.MoveTowards(_handleY, target, (_grab ? 14f : 4.5f) * dt);
        if (_armed && _handleY <= HandleRest.y - Pull * 0.8f) { _armed = false; Ring(); }
        if (!_armed && _handleY >= HandleRest.y - Pull * 0.3f) _armed = true;

        // Glocke pendelt, Griff grau, solange gesperrt
        float ang = Mathf.Sin(_swingClock * 13f) * 26f * _swing + (HandleRest.y - _handleY) * 10f;
        _bell.Angle = ang;
        _handle.Pos = Fast.V2(HandleRest.x + Mathf.Sin(_swingClock * 9f) * 0.04f * _swing, _handleY);
        _handle.Tint(_lock > 0f ? Fast.Rgba(0.6f, 0.6f, 0.62f) : Wood);
        Cord();
        TickWaves(dt);

        for (int i = 0; i < _marks.Length; i++) _marks[i].Tint(Fast.Rgba(Glow.r, Glow.g, Glow.b, 0f));
        foreach (var c in _crows) TickCrow(c, dt);
    }

    private void TickCrow(Crow c, float dt)
    {
        switch (c.State)
        {
            case 0:
                if (!Done && _t >= c.Next) Launch(c);
                break;
            case 1:
            {
                c.T += dt;
                float k = Mathf.Clamp01(c.T / c.Dur), left = c.Dur - c.T;
                c.Pic.Pos = Foot(c, k) + Fast.V2(0f, CrowH * 0.5f * CrowScale);
                c.Pic.Tint(Fast.Rgba(1f, 1f, 1f, Mathf.Clamp01(c.T / 0.25f)));
                Show(c, left <= Win + 0.05f ? _flare : _glide);
                // Landeplatz: wird mit dem Anflug deutlicher, im Fenster gelb und pulsierend
                var m = _marks[c.Perch];
                float a = left <= Win ? 0.55f + 0.3f * Mathf.Sin(_t * 22f) : Mathf.Clamp01(k * 1.4f) * 0.28f;
                m.Tint(Fast.Rgba(Glow.r, Glow.g, Glow.b, a));
                m.P.Scale = left <= Win ? 1.15f : 0.8f + 0.2f * k;
                if (c.T >= c.Dur)
                {
                    c.State = 2; c.T = 0f; c.Fade = -1f;
                    c.Pic.Pos = Perches[c.Perch] + Fast.V2(0f, CrowH * 0.5f * CrowScale);
                    Puff(Perches[c.Perch]);
                }
                break;
            }
            case 2:
            {
                c.T += dt;
                if (c.T > Grace) Show(c, _sit);
                else _marks[c.Perch].Tint(Fast.Rgba(Glow.r, Glow.g, Glow.b, 0.5f));
                if (c.T > Grace && c.T - dt <= Grace && c.Fade < 0f && !Done) Hint("TOO LATE! IT LANDED", 1.1f);
                // pickt: kurzes Nicken
                float peck = Mathf.Repeat(c.T, 0.7f) < 0.12f ? -4f : 0f;
                c.Pic.Angle = c.Flip ? -peck : peck;
                if (c.T >= SitDur)
                {
                    // fliegt von selbst auf und kommt spaeter wieder
                    c.State = 4; c.T = 0f; c.Pic.Angle = 0f;
                    c.Vel = Fast.V2(c.Pic.Pos.x < 0.5f ? -1.6f : 1.6f, 2.2f);
                    c.Flip = c.Vel.x < 0f;
                    Puff(Perches[c.Perch]);
                    c.Perch = -1;
                }
                break;
            }
            case 3:
            case 4:
            {
                c.T += dt;
                c.Vel += Fast.V2(Mathf.Sign(c.Vel.x) * 1.5f, 2.5f) * dt;
                c.Pic.Pos += c.Vel * dt;
                Show(c, Mathf.Repeat(c.T, 0.16f) < 0.08f ? _flap : _glide);
                // ausblenden, spaetestens am Rand des Szenenbilds (nicht ueber den Tafelrahmen fliegen)
                var at = c.Pic.Pos;
                float edge = Mathf.Clamp01(Mathf.Min(2.95f - Mathf.Abs(at.x), 1.75f - at.y) / 0.35f);
                float fade = Mathf.Max(Mathf.Clamp01((c.T - 0.35f) / 0.4f), 1f - edge);
                c.Pic.Tint(Fast.Rgba(1f, 1f, 1f, 1f - fade));
                if (fade >= 1f)
                {
                    c.Pic.On = false;
                    if (c.State == 3) c.State = 5;
                    else { c.State = 0; c.Next = Mathf.Max(c.Next, _t + Random.Range(0.5f, 0.9f)); }
                }
                break;
            }
        }
    }

    private void Ring()
    {
        _swing = 1f; _swingClock = 0f;
        CrowsSfx.Bell(0.55f);
        for (int i = 0; i < _waveT.Length; i++) _waveT[i] = -i * 0.12f;
        if (Done) return;
        int hit = 0;
        foreach (var c in _crows)
        {
            if (!Landing(c)) continue;
            hit++;
            Puff(Perches[c.Perch]);
            c.State = 3; c.T = 0f; c.Pic.Angle = 0f;
            var from = (Vector2)c.Pic.Pos;
            c.Vel = Fast.V2(from.x < BellHang.x - 0.3f ? -2.2f : 2.2f, 2.6f);
            c.Flip = c.Vel.x < 0f;
            c.Perch = -1;
            _shooed++;
        }
        if (hit > 0)
        {
            if (_shooed >= Need) { Done = true; _msg.text = AtlasTaskKit.T("ALL CLEAR!"); _hint = 0f; }
            else Hint(hit > 1 ? "TWO AT ONCE!" : "SHOO!", 0.6f);
            return;
        }
        // nichts landete gerade: Fehler, die Glocke pendelt nach und die Schnur ist kurz gesperrt
        _errors++;
        _lock = LockT;
        bool coming = false;
        foreach (var c in _crows) if (c.State == 1) coming = true;
        Hint(coming ? "TOO EARLY! WAIT FOR THE LANDING" : "NO CROW IS LANDING", 1.2f);
        // sitzende Kraehen zucken nur kurz
        foreach (var c in _crows) if (c.State == 2) c.Pic.Pos += Fast.V2(0f, 0.08f);
    }

    private void Hint(string text, float secs)
    {
        if (Done) return;
        _msg.text = AtlasTaskKit.T(text);
        _hint = secs;
    }

    private void Puff(Vector2 at)
    {
        _snow.From = at + Fast.V2(0f, 0.05f);
        _puffT = 0.12f;
    }

    private Vector2 BellRim()
    {
        float a = _bell.T.localEulerAngles.z * Mathf.Deg2Rad;
        return BellHang + Fast.V2(Mathf.Sin(a), -Mathf.Cos(a)) * (BellH - 0.04f);
    }

    private bool OnCord(Vector2 m) => WmcKit.DistToSegment(m, BellRim(), Fast.V2(HandleRest.x, _handleY)) < 0.2f && m.y < BellHang.y - BellH;

    private void Cord()
    {
        var a = BellRim();
        var b = (Vector2)_handle.Pos + Fast.V2(0f, 0.17f);
        MatchKit.Set(_cordOut, 0, a, 5); MatchKit.Set(_cordOut, 1, b, 5);
        MatchKit.Set(_cordIn, 0, a, 6); MatchKit.Set(_cordIn, 1, b, 6);
    }

    // Schallringe um die Glocke
    private void TickWaves(float dt)
    {
        var c = BellHang + Fast.V2(0f, -BellH * 0.55f);
        for (int i = 0; i < _waves.Length; i++)
        {
            _waveT[i] += dt;
            float k = _waveT[i] / 0.55f;
            var w = _waves[i];
            if (k < 0f || k > 1f) { w.enabled = false; continue; }
            w.enabled = true;
            float r = 0.35f + 1.5f * k;
            var col = Fast.Rgba(1f, 0.95f, 0.75f, (1f - k) * 0.85f);
            w.startColor = w.endColor = col;
            int n = w.positionCount;
            for (int j = 0; j < n; j++)
            {
                float t = j / (float)(n - 1) * Mathf.PI * 2f;
                MatchKit.Set(w, j, c + Fast.V2(Mathf.Cos(t), Mathf.Sin(t) * 0.8f) * r, 8);
            }
        }
    }

    // Selbstlauf: wartet, bis eine Kraehe im Landefenster ist, und zieht dann die Schnur in einem Zug nach unten
    private InputScript _script;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script != null && !_script.Finished) { _script.Next(dt, out mouse, out down); return; }
        _script = null;
        mouse = HandleRest + new Vector2(0.6f, 0f); down = false;
        if (Done || _lock > 0f || !_armed) return;
        foreach (var c in _crows)
        {
            if (c.State != 1) continue;
            float left = Left(c);
            if (left > 0.34f || left < 0.08f) continue;
            var h = HandleRest;
            var low = h - new Vector2(0f, Pull + 0.15f);
            _script = new InputScript().Seg(h, h, 0.02f, false).Seg(h, h, 0.03f, true).Seg(h, low, 0.07f, true)
                .Seg(low, low, 0.05f, true).Seg(low, low, 0.05f, false);
            _script.Next(dt, out mouse, out down);
            return;
        }
    }

    public void Dispose() { }
}

/// <summary>Glockenton (einmal erzeugt): Grundton mit den unharmonischen Teiltoenen einer Glocke, lang ausklingend.</summary>
internal static class CrowsSfx
{
    private const int Rate = 22050;
    private static AudioClip _bell;

    public static void Bell(float vol)
    {
        try
        {
            if (SoundManager.Instance == null) return;
            if (_bell == null) _bell = AtlasSfx.Clip("task_crowbell");
            if (_bell == null)
            {
                int n = (int)(Rate * 0.9f);
                var s = new float[n];
                float[] ratio = { 1f, 2.0f, 2.76f, 5.4f }, amp = { 0.32f, 0.2f, 0.14f, 0.06f }, decay = { 4f, 6f, 8f, 14f };
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / Rate, v = 0f;
                    for (int p = 0; p < ratio.Length; p++) v += Mathf.Sin(2f * Mathf.PI * 880f * ratio[p] * t) * amp[p] * Mathf.Exp(-t * decay[p]);
                    s[i] = v * Mathf.Min(1f, t * 800f);
                }
                _bell = AudioClip.Create("atlas_crows_bell", n, 1, Rate, false);
                _bell.hideFlags |= HideFlags.HideAndDontSave;
                ClipFill.SetData(_bell, s, 1);
            }
            SoundManager.Instance.PlaySound(_bell, false, vol);
        }
        catch { }
    }
}
