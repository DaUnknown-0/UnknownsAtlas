// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "pullstart" (10.12.): Generator anwerfen und einstellen. Erst den Choke-Knopf herausziehen, dann den Griff des
// Seilzugs fassen und mit einem schnellen Zug nach rechts reissen; erst beim zweiten oder dritten guten Zug springt der Motor
// an (ohne Choke stottert er nur). Danach den Gashebel so fuehren, dass die Nadel zwei Sekunden am Stueck im gruenen Feld steht.
// Bilder (ueber TaskArt): task_pullstart_engine.png (Motor, Seilzug-Austritt rechts an der Seilrolle), task_pullstart_grip.png (T-Griff),
// task_pullstart_choke.png (Zugknopf), task_pullstart_gauge.png (Drehzahlmesser, leeres Zifferblatt),
// task_pullstart_lever.png (Gashebel-Knauf). Feinschliff 11.12.: task_pullstart_scene.png (Generatorraum), task_pullstart_dial.png
// (neue Skala mit grauem Band, gruenem Feld GreenLo..GreenHi und rotem Ende, mit Pillow passend zu Needle gezeichnet),
// task_pullstart_needle.png (Nadel, Drehpunkt 14 von 84 px ueber der Unterkante). Choke und Gashebel laufen in einer Kulisse mit
// Schlitz (im Code gezeichnete Formen), das Seil hat eine Kontur.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmPullstartMechanic : IAtlasMechanic
{
    public string Name => "pullstart";
    const float PullDist = 1.7f, PullTime = 0.4f, HoldNeed = 2f, GreenLo = 0.58f, GreenHi = 0.76f;
    static readonly Vector2 Engine = new(-1.35f, -0.45f), CordOut = new(-0.83f, -0.74f), GripHome = new(-0.35f, -0.74f);
    static readonly Vector2 ChokeHome = new(-2.25f, 0.85f);
    const float ChokeOut = 0.55f;
    static readonly Vector2 GaugeC = new(2.15f, 0.75f), LeverC = new(2.15f, -1.0f);
    const float LeverH = 1.3f, GaugeR = 0.7f;

    private WmcPic _engine, _grip, _choke, _gauge, _lever, _green, _needle;
    private WmcStream _cord;
    private TextMeshPro _msg;
    private WmcPuffs _smoke;
    private float _t, _hint, _chokeK, _pullT, _pullX0, _throttle, _rpm, _hold, _shake;
    private bool _dragChoke, _dragGrip, _dragLever, _running;
    private int _pulls, _need, _errors;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _running ? 0.5f + 0.5f * Mathf.Clamp01(_hold / HoldNeed) : 0.45f * _pulls / Mathf.Max(1, _need) + (_chokeK > 0.9f ? 0.05f : 0f);
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_pullstart_scene.png");
        WmcScene.Shadow(root, Engine + new Vector2(0.06f, -0.88f), 2.1f, 0.26f, 1);
        _engine = WmcKit.Img(root, "task_pullstart_engine.png", Engine, 2, new Vector2(2.2f, 1.8f), new Color(0.7f, 0.2f, 0.15f));
        // Choke: Kulisse (Blech mit Schlitz) und Knopf (nach links herausziehen)
        Slot(root, ChokeHome + new Vector2(-ChokeOut / 2f, 0f), new Vector2(ChokeOut + 0.5f, 0.34f), false);
        _choke = WmcKit.Img(root, "task_pullstart_choke.png", ChokeHome, 4, new Vector2(0.4f, 0.4f), new Color(0.9f, 0.75f, 0.2f));
        _cord = new WmcStream(root, new Color(0.86f, 0.8f, 0.62f), 0.045f, 3, 2);
        _grip = WmcKit.Img(root, "task_pullstart_grip.png", GripHome, 5, new Vector2(0.25f, 0.6f), new Color(0.2f, 0.2f, 0.22f));
        if (!_grip.Plain) _grip.Angle = -90f;                                     // Bild: T-Griff, Stiel unten; hier zeigt der Stiel zum Seil
        // Drehzahlmesser: Zifferblatt, gruenes Feld als Bogen aus Flaechen, Nadel
        _gauge = WmcKit.Img(root, "task_pullstart_gauge.png", GaugeC, 2, new Vector2(1.7f, 1.7f), new Color(0.92f, 0.9f, 0.85f));
        bool dial = WmcKit.Find("task_pullstart_dial.png") != null;
        if (dial) WmcKit.Img(root, "task_pullstart_dial.png", GaugeC, 3, new Vector2(1.7f, 1.7f), Color.white);
        for (int i = 0; i < 6 && !dial; i++)
        {
            float k = Mathf.Lerp(GreenLo, GreenHi, (i + 0.5f) / 6f);
            float a = (200f - k * 220f) * Mathf.Deg2Rad;
            var seg = WmcKit.Flat(root, GaugeC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (GaugeR - 0.12f), new Vector2(0.17f, 0.13f), new Color(0.3f, 0.82f, 0.38f), 3);
            seg.Angle = a * Mathf.Rad2Deg - 90f;
        }
        _needle = WmcKit.Find("task_pullstart_needle.png") != null
            ? WmcKit.Img(root, "task_pullstart_needle.png", GaugeC, 4, new Vector2(0.18f, 0.84f), new Color(0.85f, 0.12f, 0.1f), new Vector2(0.5f, 14f / 84f))
            : WmcKit.Flat(root, GaugeC, new Vector2(0.06f, GaugeR - 0.08f), new Color(0.85f, 0.12f, 0.1f), 4, new Vector2(0.5f, 0f));
        WmcShapes.Icon(root, GaugeC, 2, 0.2f, new Color(0.35f, 0.35f, 0.38f), 5);
        // Gashebel: senkrechte Kulisse
        Slot(root, LeverC, new Vector2(0.38f, LeverH + 0.42f), true);
        _lever = WmcKit.Img(root, "task_pullstart_lever.png", LeverPos(0f), 4, new Vector2(0.55f, 0.3f), new Color(0.85f, 0.2f, 0.15f));
        _smoke = new WmcPuffs(root, 10, new Color(0.45f, 0.45f, 0.48f, 0.6f), 6) { From = Engine + new Vector2(0.7f, 0.85f), Spread = 0.1f, Rise = 0.8f, Size = 0.28f, Rate = 0f };
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "PULL THE CHOKE", 2.3f, Color.white, 30);
        _need = Random.Range(2, 4);
    }

    /// <summary>Kulisse: Blechplatte mit Kontur und Schattenstufe, darin ein dunkler Schlitz.</summary>
    private static void Slot(Transform root, Vector2 c, Vector2 size, bool vertical)
    {
        WmcShapes.Pill(root, c, size, new Color(0.55f, 0.56f, 0.6f), 2, 0.1f);
        var slot = vertical ? new Vector2(0.11f, size.y - 0.22f) : new Vector2(size.x - 0.22f, 0.11f);
        WmcShapes.Pill(root, c, slot, new Color(0.14f, 0.13f, 0.14f), 3, 0.055f);
    }

    private static Vector2 LeverPos(float k) => LeverC + new Vector2(0f, (k - 0.5f) * LeverH);
    private Vector2 ChokePos => ChokeHome + new Vector2(-_chokeK * ChokeOut, 0f);

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _shake = WmcKit.Decay(_shake, dt, 2.5f);
        _smoke.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) _msg.text = AtlasTaskKit.T(_running ? "HOLD THE NEEDLE IN THE GREEN" : _chokeK < 0.9f ? "PULL THE CHOKE" : "YANK THE CORD TO THE RIGHT"); }
        if (!down) { _dragChoke = false; _dragLever = false; if (_dragGrip) { _dragGrip = false; } }

        if (!_running && !Done)
        {
            if (pressed && Vector2.Distance(mouse, ChokePos) < 0.4f) _dragChoke = true;
            else if (pressed && Vector2.Distance(mouse, _grip.Pos) < 0.5f) { _dragGrip = true; _pullT = 0f; _pullX0 = mouse.x; }
            if (_dragChoke)
            {
                _chokeK = Mathf.Clamp01((ChokeHome.x - mouse.x) / ChokeOut);
                if (_chokeK > 0.9f && _hint <= 0f) _msg.text = AtlasTaskKit.T("YANK THE CORD TO THE RIGHT");
            }
            var gp = GripHome;
            if (_dragGrip)
            {
                float x = Mathf.Clamp(mouse.x, GripHome.x, GripHome.x + PullDist + 0.3f);
                // Uhr erst, wenn der Griff sich vom Ruhepunkt loest: wer fasst, kurz zielt und dann reisst, bekam sonst immer
                // "FASTER" (RV2)
                if (x - GripHome.x > 0.1f) _pullT += dt;
                gp = new Vector2(x, GripHome.y + (mouse.y - GripHome.y) * 0.2f);
                if (x - GripHome.x >= PullDist)
                {
                    _dragGrip = false;
                    Pull(_pullT <= PullTime);
                }
            }
            _grip.Pos = Vector2.Lerp(_grip.Pos, gp, _dragGrip ? 1f : Mathf.Clamp01(dt * 12f));     // Seil zieht den Griff zurueck
        }
        else if (!Done)
        {
            // Gashebel: hoch = mehr Gas; die Nadel folgt traege und zittert
            if (pressed && Vector2.Distance(mouse, LeverPos(_throttle)) < 0.45f) _dragLever = true;
            if (_dragLever) _throttle = Mathf.Clamp01((mouse.y - LeverC.y) / LeverH + 0.5f);
            float wobble = 0.035f * Mathf.Sin(_t * 7.3f) + 0.02f * Mathf.Sin(_t * 15.1f);
            _rpm = Mathf.MoveTowards(_rpm, Mathf.Clamp01(_throttle * 0.95f + 0.05f + wobble), dt * 0.9f);
            bool green = _rpm >= GreenLo && _rpm <= GreenHi;
            // ausserhalb langsam abbauen statt nullen: das Zittern der Nadel warf sonst bei jedem kurzen Ausreisser alles weg (RV2)
            _hold = green ? _hold + dt : Mathf.Max(0f, _hold - dt * 2f);
            if (_hold >= HoldNeed) { Done = true; _msg.text = AtlasTaskKit.T("PURRING NICELY"); }
        }
        // Anzeige
        _choke.Pos = ChokePos;
        _lever.Pos = LeverPos(_throttle);
        _needle.Angle = 200f - _rpm * 220f - 90f;
        _cord.Arc(CordOut, _grip.Pos, 0f);
        var s = _running || Done ? new Vector2(Mathf.Sin(_t * 47f), Mathf.Cos(_t * 39f)) * 0.025f * (0.4f + _rpm) : WmcKit.Shake(_shake, _t, 0.07f);
        _engine.Pos = Engine + s;
        _smoke.Rate = _running ? 3f + _rpm * 5f : 0f;
    }

    private void Pull(bool fast)
    {
        _grip.Pos = GripHome + new Vector2(PullDist, 0f);
        _shake = 1f;
        _smoke.From = Engine + new Vector2(0.7f, 0.85f);
        if (!fast) { _msg.text = AtlasTaskKit.T("FASTER! YANK IT"); _hint = 1.2f; return; }
        if (_chokeK < 0.9f)
        {
            _errors++;
            _msg.text = AtlasTaskKit.T("IT SPUTTERS. CHOKE FIRST"); _hint = 1.4f;
            return;
        }
        _pulls++;
        _smoke.Rate = 30f; _smoke.Tick(0.1f); _smoke.Rate = 0f;
        if (_pulls >= _need)
        {
            _running = true;
            _chokeK = 0f;                                          // Choke springt beim Anspringen zurueck
            _msg.text = AtlasTaskKit.T("HOLD THE NEEDLE IN THE GREEN"); _hint = 0f;
        }
        else { _msg.text = AtlasTaskKit.T("ALMOST, AGAIN"); _hint = 1.0f; }
    }

    // Selbstlauf: Choke ziehen, Seil reissen bis er laeuft, dann den Hebel auf die Mitte des gruenen Felds
    private InputScript _script;
    private bool _simLever;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_running)
        {
            if (!_simLever) { _simLever = true; _script = new InputScript().Wait(LeverPos(_throttle), 0.2f); float k = ((GreenLo + GreenHi) / 2f - 0.05f) / 0.95f; _script.Drag(LeverPos(_throttle), LeverPos(k), 0.4f); }
            _script.Next(dt, out mouse, out down);
            if (_script.Finished) { mouse = LeverPos(_throttle); down = false; }
            return;
        }
        if (_script == null)
        {
            _script = new InputScript().Wait(ChokeHome, 0.3f).Drag(ChokeHome, ChokeHome + new Vector2(-ChokeOut - 0.2f, 0f), 0.3f);
            for (int i = 0; i < 4; i++) _script.Wait(GripHome, 0.35f).Drag(GripHome, GripHome + new Vector2(PullDist + 0.4f, 0f), 0.18f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
