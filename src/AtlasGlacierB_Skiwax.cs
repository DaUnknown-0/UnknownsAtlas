// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "skiwax" (11.12.): Ski wachsen im Ski Rental. Den Wachsblock fassen und in drei Zuegen von der Spitze (links) zum Ende
// (rechts) ueber den Belag reiben; jeder Zug faerbt einen Streifen, und Farbe gibt es nur am Rand des schon Gewachsten (also von
// der Spitze her). Danach mit der Klinge in einem langen Zug abziehen: wer mittendrin loslaesst, setzt neu an (Fehler, das Wachs
// liegt wieder voll). Zum Schluss glaenzt der Ski. Traeger ist auf Glacier die geliehene Aufgabe FixShower ("Wax the Skis").
// Bilder (ueber TaskArt): task_skiwax_ski.png (ein Ski von oben, Spitze links aufgebogen), task_skiwax_wax.png (Wachsblock),
// task_skiwax_scraper.png (Abziehklinge), task_skiwax_bench.png (Werkbank mit Platte, Kante und Schraubstoecken). Feinschliff
// 11.12.: task_skiwax_gloss.png (Wachsschicht in Skiform, gleiche Groesse wie der Ski; jede Spur zeigt ihren Streifen davon, der
// mit dem Zug waechst), task_skiwax_scene.png (Werkstattwand), Wandbord fuer den Block und Glanz gezeichnet.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GbSkiwaxMechanic : IAtlasMechanic
{
    public string Name => "skiwax";
    const int Stripes = 3;
    const float SkiY = -0.25f, StartX = -2.35f, EndX = 2.85f, Reach = 0.45f, LaneH = 0.17f, Slack = 0.25f;   // Slack: so nah ans Ende reicht
    static readonly Vector2 WaxHome = new(-2.6f, 1.0f), ScraperHome = new(-2.75f, SkiY + 0.05f), SkiC = new(0.05f, SkiY);
    static readonly Color Wax = new(0.45f, 0.7f, 1f, 0.78f), Shine = new(1f, 1f, 1f, 0.75f);
    // Zeilen der drei Spuren im Skibild (75 px hoch, Ski etwa Zeile 10 bis 65 von unten): oben, Mitte, unten
    static readonly int[] LaneLo = { 46, 29, 0 }, LaneHi = { 75, 46, 29 };

    private WmcPic _ski, _wax, _scraper;
    private WmcPill _shine;
    private readonly GbClip[] _stripe = new GbClip[Stripes];
    private TextMeshPro _msg;
    private WmcPuffs _shavings;
    private int _lane, _errors;
    private float _edge = StartX, _scrape = StartX, _t, _hint, _doneAt = -1f;
    private bool _holdWax, _holdScraper, _scraping;
    private Vector2 _waxPos = WaxHome, _scraperPos = ScraperHome;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _scraping
        ? 0.6f + 0.4f * Mathf.InverseLerp(StartX, EndX, _scrape)
        : 0.6f * (_lane + Mathf.InverseLerp(StartX, EndX, _edge)) / Stripes;
    public bool Done { get; private set; }

    private static float LaneY(int i) => SkiY + (1 - i) * LaneH;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "RUB THE WAX FROM TIP TO TAIL");
        GbKit.Scene(root, "task_skiwax_scene.png");
        WmcKit.Img(root, "task_skiwax_bench.png", new Vector2(0f, -0.78f), 1, new Vector2(6.44f, 2.5f), new Color(0.5f, 0.35f, 0.22f));
        // Wandbord, auf dem der Wachsblock wartet
        WmcScene.Shadow(root, WaxHome + new Vector2(0.05f, -0.34f), 1.0f, 0.12f, 1, 0.3f);
        WmcShapes.Pill(root, WaxHome + new Vector2(0f, -0.25f), new Vector2(1.0f, 0.14f), new Color(0.62f, 0.42f, 0.25f), 2, 0.05f);
        _ski = WmcKit.Img(root, "task_skiwax_ski.png", SkiC, 2, new Vector2(6.4f, 0.75f), new Color(0.2f, 0.22f, 0.28f));
        for (int i = 0; i < Stripes; i++)
            _stripe[i] = GbClip.Make(root, "task_skiwax_gloss.png", SkiC, new Vector2(6.4f, 0.75f), 3, Wax);
        _shine = WmcShapes.Pill(root, new Vector2(StartX, SkiY), new Vector2(0.3f, 0.66f), Shine, 4, 0.15f, null, true);
        _shine.P.Angle = -20f;
        _shine.On = false;
        _wax = WmcKit.Img(root, "task_skiwax_wax.png", WaxHome, 6, new Vector2(0.7f, 0.45f), Wax);
        _scraper = WmcKit.Img(root, "task_skiwax_scraper.png", ScraperHome, 6, new Vector2(0.22f, 0.85f), new Color(0.85f, 0.9f, 0.95f, 0.9f));
        _scraper.On = false;
        _shavings = new WmcPuffs(root, 16, Wax, 5) { Spread = 0.15f, Rise = -0.45f, Size = 0.09f, Rate = 0f };
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _shavings.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) GbKit.Say(_msg, _scraping ? "SCRAPE IN ONE LONG PULL" : "RUB THE WAX FROM TIP TO TAIL"); }
        if (Done)
        {
            float e = _t - _doneAt;
            _shine.On = e < 1.2f;
            _shine.Pos = new Vector2(Mathf.Lerp(StartX - 0.3f, EndX + 0.3f, Mathf.Clamp01(e / 0.8f)), SkiY);
            _ski.Tint(Color.Lerp(Color.white, new Color(1.15f, 1.15f, 1.2f), Mathf.Clamp01(e * 3f)));
            _scraperPos = Vector2.Lerp(_scraperPos, new Vector2(EndX + 0.2f, 1.1f), dt * 4f);
            _scraper.Pos = _scraperPos;
            return;
        }
        if (!_scraping) TickWax(dt, mouse, down, pressed);
        else TickScrape(dt, mouse, down, pressed);
    }

    private void TickWax(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (pressed && Vector2.Distance(mouse, _waxPos) < 0.7f) _holdWax = true;
        if (!down) _holdWax = false;
        if (_holdWax)
        {
            // ueber dem Ski rastet der Block auf der Spur des aktuellen Streifens ein
            var want = mouse;
            bool onSki = Mathf.Abs(mouse.y - SkiY) < 0.6f && mouse.x > StartX - 0.6f && mouse.x < EndX + 0.4f;
            if (onSki) want.y = LaneY(_lane);
            var prev = _waxPos;
            _waxPos = Vector2.Lerp(_waxPos, want, Mathf.Min(1f, dt * 22f));
            // gegen die Lage des Vorframes pruefen: alles Ueberstrichene zaehlt, auch wenn ein schneller Zug das Fenster in einem
            // Frame ueberspringt (Pruefung 11.12.); der Zug muss am Ski beginnen, nicht im Flug vom Wandbord
            if (onSki && Mathf.Abs(prev.y - SkiY) < 0.6f && prev.x <= _edge + Reach && _waxPos.x > _edge)
            {
                float old = _edge;
                _edge = Mathf.Min(EndX, _waxPos.x);
                if (_edge - old > 0.01f && Random.value < 0.3f) { _shavings.From = _waxPos; _shavings.Rate = 30f; _shavings.Tick(0.03f); _shavings.Rate = 0f; }
            }
            _wax.Angle = Mathf.Sin(_t * 30f) * (onSki ? 4f : 0f);
        }
        _wax.Pos = _waxPos;
        ShowLane(_lane, -99f, _edge > StartX + 0.01f ? _edge : -99f);
        if (_edge >= EndX - Slack)
        {
            ShowLane(_lane, -99f, 99f);
            GbKit.Sfx("click", 0.4f);
            _lane++;
            _edge = StartX;
            if (_lane >= Stripes)
            {
                _scraping = true;
                _holdWax = false;
                _wax.On = false;
                _scraper.On = true;
                GbKit.Say(_msg, "SCRAPE IN ONE LONG PULL");
            }
        }
    }

    private void TickScrape(float dt, Vector2 mouse, bool down, bool pressed)
    {
        if (pressed && Vector2.Distance(mouse, _scraperPos) < 0.7f) _holdScraper = true;
        if (_holdScraper && down)
        {
            float x = Mathf.Clamp(mouse.x, StartX - 0.4f, EndX + 0.2f);
            float prevX = _scraperPos.x;
            _scraperPos = Vector2.Lerp(_scraperPos, new Vector2(x, SkiY + 0.05f), Mathf.Min(1f, dt * 22f));
            // gegen die Lage des Vorframes pruefen: ein schneller Zug ueberspringt das Fenster sonst und zaehlt als Fehler (Pruefung 11.12.)
            if (_scraperPos.x > _scrape && prevX <= _scrape + Reach)
            {
                float old = _scrape;
                _scrape = Mathf.Min(EndX, _scraperPos.x);
                if (_scrape - old > 0.01f) { _shavings.From = new Vector2(_scrape, SkiY + Random.Range(-0.25f, 0.25f)); _shavings.Rate = 60f; _shavings.Tick(0.03f); _shavings.Rate = 0f; }
            }
            _scraper.Angle = -12f;
        }
        else if (_holdScraper)
        {
            _holdScraper = false;
            _scraper.Angle = 0f;
            if (_scrape < EndX - Slack && _scrape > StartX + 0.8f)
            {
                // mittendrin abgesetzt: das Wachs liegt wieder voll, neu ansetzen
                _errors++;
                _scrape = StartX;
                GbKit.Sfx("spark", 0.45f);
                GbKit.Say(_msg, "KEEP IT IN ONE PULL");
                _hint = 1.4f;
            }
        }
        if (!_holdScraper) _scraperPos = Vector2.Lerp(_scraperPos, _scrape <= StartX ? ScraperHome : _scraperPos, dt * 6f);
        _scraper.Pos = _scraperPos;
        for (int i = 0; i < Stripes; i++) ShowLane(i, _scrape <= StartX ? -99f : _scrape, 99f);
        if (_scrape >= EndX - Slack)
        {
            for (int i = 0; i < Stripes; i++) _stripe[i].On = false;
            Done = true; _doneAt = _t;
            GbKit.Sfx("pop", 0.5f);
            GbKit.Say(_msg, "READY TO RIDE");
        }
    }

    /// <summary>Spur i der Wachsschicht von x0 bis x1 zeigen (Weltkoordinaten; -99/99 = Start-/Endmarke, Spitze und Ende des
    /// Skis bleiben frei).</summary>
    private void ShowLane(int i, float x0, float x1)
    {
        var c = _stripe[i];
        x0 = x0 <= -98f ? StartX : x0;
        x1 = x1 >= 98f ? EndX : (x1 <= -98f ? StartX : x1);
        c.Show(c.Col(x0), c.Col(x1), LaneLo[i], LaneHi[i]);
    }

    // Selbstlauf: Block fassen, dreimal von der Spitze zum Ende ziehen (gehalten zurueck), dann einmal ganz abziehen
    private InputScript _script;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            // Start am Block (beim Neuversuch liegt er nicht mehr an seinem Platz)
            var at = _waxPos;
            var s = new InputScript().Wait(at, 0.3f).Seg(at, at, 0.06f, true);
            for (int i = 0; i < Stripes; i++)
            {
                var a = new Vector2(StartX - 0.1f, LaneY(i));
                var b = new Vector2(EndX + 0.1f, LaneY(i));
                // zurueck zur Spitze gehalten, dort kurz warten: der Block folgt der Maus verzoegert und muss den Anfang erreichen
                s.Seg(at, a, 0.45f, true).Seg(a, a, 0.3f, true).Seg(a, b, 0.8f, true).Seg(b, b, 0.3f, true);
                at = b;
            }
            s.Seg(at, at, 0.1f, false).Wait(ScraperHome, 0.3f);
            s.Seg(ScraperHome, ScraperHome, 0.08f, true).Seg(ScraperHome, new Vector2(EndX + 0.15f, SkiY), 0.9f, true)
                .Seg(new Vector2(EndX + 0.15f, SkiY), new Vector2(EndX + 0.15f, SkiY), 0.3f, true).Wait(new Vector2(EndX, SkiY), 1.5f);
            _script = s;
        }
        else if (_script.Finished && !Done) _script = null;
        if (_script == null) { mouse = Vector2.zero; down = false; return; }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
