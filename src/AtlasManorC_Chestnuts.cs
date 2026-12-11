// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "chestnuts" (10.12.): Maronen in der Lochpfanne ueber dem Feuer. Jede Marone roestet von unten; liegt sie zu lange
// auf derselben Seite, wird sie dort schwarz. Den Pfannenstiel greifen und ruckartig ziehen: alle Maronen springen hoch und
// wenden sich. Aufgeplatzte Maronen herausklicken, bevor sie verkohlen (dann faellt eine neue rohe nach). Fuenf heraus = fertig.
// Bilder (ueber TaskArt): task_chestnuts_fire.png (Feuerstelle), task_chestnuts_pan.png (Lochpfanne, Stiel rechts),
// task_chestnuts_raw.png, task_chestnuts_open.png (aufgeplatzt), task_chestnuts_burnt.png, task_chestnuts_bowl.png.
// Feinschliff 11.12.: task_chestnuts_scene.png (Lichtung im Schnee), weiche Schatten unter Feuer und Schuessel.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmChestnutsMechanic : IAtlasMechanic
{
    public string Name => "chestnuts";
    const int Slots = 6, Need = 5;
    const float SideMax = 3.6f, OpenGrace = 2.6f, JerkDist = 0.55f, JerkTime = 0.22f, HopT = 0.45f;
    static readonly Vector2 PanC = new(-0.75f, -0.15f), Grip = new(1.0f, 0.2f), Bowl = new(2.55f, -1.45f), Fire = new(-0.75f, -1.35f);
    static readonly Vector2[] SlotOff = { new(-0.6f, 0.2f), new(0f, 0.26f), new(0.6f, 0.2f), new(-0.6f, -0.3f), new(0f, -0.25f), new(0.6f, -0.3f) };
    static readonly Color Raw = new(0.62f, 0.38f, 0.22f), Gold = new(0.85f, 0.6f, 0.3f), Char = new(0.15f, 0.12f, 0.1f);

    private sealed class Nut
    {
        public WmcPic Pic, Scorch;
        public float Cook, Rate, Side, Open = -1f, Hop, Spin, Burnt;   // Open >= 0: Zeit seit dem Aufplatzen
        public bool Gone;
    }

    private Transform _pan;
    private WmcPic _fire, _panPic, _bowl;
    private readonly Nut[] _nuts = new Nut[Slots];
    private TextMeshPro _msg;
    private WmcPuffs _smoke, _sparks;
    private Transform _root;
    private Sprite _rawS, _openS, _burntS;
    private float _t, _hint, _panKick, _grabT;
    private Vector2 _grabFrom;
    private bool _grab;
    private int _out, _errors;
    private readonly WmcPic[] _bowlNuts = new WmcPic[Need];
    public int Errors => _errors;
    public float Progress => Done ? 1f : _out / (float)Need;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_chestnuts_scene.png");
        WmcScene.Shadow(root, Fire + new Vector2(0f, -0.42f), 2.3f, 0.3f, 1, 0.3f);
        WmcScene.Shadow(root, Bowl + new Vector2(0.04f, -0.26f), 1.3f, 0.2f, 1, 0.3f);
        _fire = WmcKit.Img(root, "task_chestnuts_fire.png", Fire, 2, new Vector2(2.4f, 1.0f), new Color(1f, 0.5f, 0.15f));
        _smoke = new WmcPuffs(root, 10, new Color(0.25f, 0.22f, 0.2f, 0.55f), 9) { Spread = 0.15f, Rise = 0.8f, Size = 0.3f, Rate = 0f };
        _sparks = new WmcPuffs(root, 10, new Color(1f, 0.75f, 0.3f, 0.95f), 3) { From = Fire + new Vector2(0f, 0.3f), Spread = 0.9f, Rise = 0.7f, Size = 0.08f, Rate = 6f };
        _pan = WmcKit.Group(root, "pan", PanC);
        _panPic = WmcKit.Img(_pan, "task_chestnuts_pan.png", new Vector2(0.65f, 0f), 4, new Vector2(4.4f, 1.6f), new Color(0.2f, 0.2f, 0.22f));
        _bowl = WmcKit.Img(root, "task_chestnuts_bowl.png", Bowl, 4, new Vector2(1.3f, 0.6f), new Color(0.6f, 0.4f, 0.25f));
        string rf = WmcKit.Find("task_chestnuts_raw.png"), of = WmcKit.Find("task_chestnuts_open.png"), bf = WmcKit.Find("task_chestnuts_burnt.png");
        if (rf != null && of != null && bf != null)
        {
            _rawS = AtlasAssets.TaskSprite(rf, 100f, new Vector2(0.5f, 0.5f));
            _openS = AtlasAssets.TaskSprite(of, 100f, new Vector2(0.5f, 0.5f));
            _burntS = AtlasAssets.TaskSprite(bf, 100f, new Vector2(0.5f, 0.5f));
        }
        for (int i = 0; i < Slots; i++) _nuts[i] = NewNut(i, Random.Range(0.05f, 0.45f));
        for (int i = 0; i < Need; i++)
        {
            _bowlNuts[i] = NutPic(root, Bowl + new Vector2(-0.4f + i * 0.2f, 0.12f + (i % 2) * 0.08f), 5);
            _bowlNuts[i].Scale = 0.55f;
            ShowNut(_bowlNuts[i], 1, 0f);
            _bowlNuts[i].On = false;
        }
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "JERK THE PAN, PICK THE OPEN ONES", 2.3f, Color.white, 30);
    }

    private WmcPic NutPic(Transform parent, Vector2 pos, int order)
    {
        if (_rawS != null)
        {
            var pic = new WmcPic { T = WmcKit.Group(parent, "nut", pos) };
            pic.R = AtlasTaskKit.Sprite(pic.T, "task_white.png", 100f, Vector2.zero, order);
            pic.R.sprite = _rawS;
            return pic;
        }
        var p = WmcKit.Flat(parent, pos, new Vector2(0.55f, 0.48f), Raw, order);
        Object.Destroy(p.R.gameObject);
        p.R = MatchKit.Symbol(p.T, Vector2.zero, 2, 0.52f, Raw, order);
        return p;
    }

    /// <summary>state 0 roh, 1 offen, 2 verkohlt; cook 0..1 toent die rohe Marone goldbraun.</summary>
    private void ShowNut(WmcPic p, int state, float cook)
    {
        if (_rawS != null)
        {
            p.R.sprite = state == 0 ? _rawS : state == 1 ? _openS : _burntS;
            p.R.color = state == 0 ? Color.Lerp(Color.white, new Color(1f, 0.85f, 0.7f), cook) : Color.white;
        }
        else p.R.color = state == 0 ? Color.Lerp(Raw, Gold, cook) : state == 1 ? new Color(1f, 0.85f, 0.5f) : Char;
    }

    private Nut NewNut(int slot, float cook)
    {
        var n = new Nut { Cook = cook, Rate = Random.Range(0.17f, 0.26f), Side = Random.Range(0f, 1.2f) };
        n.Pic = NutPic(_pan, SlotOff[slot], 6);
        n.Scorch = WmcKit.Flat(n.Pic.T, new Vector2(0f, -0.1f), new Vector2(0.01f, 0.01f), Char, 7);
        Object.Destroy(n.Scorch.R.gameObject);
        n.Scorch.R = MatchKit.Symbol(n.Scorch.T, Vector2.zero, 2, 0.4f, new Color(0.1f, 0.08f, 0.06f, 0f), 7);
        n.Pic.Angle = Random.Range(0f, 360f);
        ShowNut(n.Pic, 0, cook);
        return n;
    }

    private Vector2 SlotPos(int i) => PanC + SlotOff[i];

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _sparks.Tick(dt);
        _smoke.Tick(dt);
        _panKick = WmcKit.Decay(_panKick, dt, 3.5f);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) _msg.text = AtlasTaskKit.T("JERK THE PAN, PICK THE OPEN ONES"); }
        _fire.T.localScale = new Vector3(1f + 0.03f * Mathf.Sin(_t * 9f), 1f + 0.05f * Mathf.Sin(_t * 13f), 1f);
        // Pfanne: Ruck nach rechts und zurueck
        float kick = Mathf.Sin(_panKick * Mathf.PI) * 0.25f;
        _pan.localPosition = new Vector3(PanC.x + kick, PanC.y + kick * 0.3f, 0f);
        _pan.localEulerAngles = new Vector3(0f, 0f, kick * 12f);

        if (!Done)
        {
            // Stiel greifen; ein schneller Zug (weit genug in kurzer Zeit) wirft die Maronen hoch
            if (pressed && Vector2.Distance(mouse, Grip + new Vector2(kick, 0f)) < 0.7f) { _grab = true; _grabFrom = mouse; _grabT = 0f; }
            if (!down) _grab = false;
            if (_grab)
            {
                _grabT += dt;
                if (Vector2.Distance(mouse, _grabFrom) >= JerkDist)
                {
                    // weit genug, aber zu langsam: weiter halten und neu messen (vorher loeste sich der Griff dann ohne Wurf; RV2)
                    if (_grabT <= JerkTime) { Toss(); _grab = false; }
                    else { _grabFrom = mouse; _grabT = 0f; }
                }
                else if (_grabT > JerkTime) { _grabFrom = mouse; _grabT = 0f; }        // zu langsam: neu messen
            }
        }

        _smoke.Rate = 0f;
        for (int i = 0; i < Slots; i++)
        {
            var n = _nuts[i];
            if (n == null) continue;
            n.Hop = WmcKit.Decay(n.Hop, dt, 1f / HopT);
            float h = Mathf.Sin((1f - n.Hop) * Mathf.PI) * (n.Hop > 0f ? 0.55f : 0f);
            n.Pic.Pos = SlotOff[i] + new Vector2(0f, h);
            if (n.Hop > 0f) n.Pic.Angle = n.Spin + (1f - n.Hop) * 180f;
            if (Done) continue;
            if (n.Burnt > 0f)
            {
                // verkohlt: kurz liegen lassen, dann faellt eine neue rohe nach
                n.Burnt -= dt;
                if (n.Burnt <= 0f) { Object.Destroy(n.Pic.T.gameObject); _nuts[i] = NewNut(i, 0f); _nuts[i].Hop = 1f; }
                continue;
            }
            if (n.Open < 0f)
            {
                n.Cook += n.Rate * dt;
                n.Side += dt;
                var sc = n.Scorch.R.color;
                float s = Mathf.Clamp01((n.Side - SideMax * 0.5f) / (SideMax * 0.5f));
                n.Scorch.R.color = new Color(sc.r, sc.g, sc.b, s * 0.85f);
                if (s > 0.4f) { _smoke.From = SlotPos(i) + new Vector2(0f, 0.2f); _smoke.Rate = 4f; }
                if (n.Side >= SideMax) { Burn(n, "SCORCHED! TOSS MORE OFTEN"); continue; }
                ShowNut(n.Pic, 0, Mathf.Clamp01(n.Cook));
                if (n.Cook >= 1f) { n.Open = 0f; n.Hop = 0.6f; n.Scorch.R.color = new Color(0f, 0f, 0f, 0f); ShowNut(n.Pic, 1, 1f); }
            }
            else
            {
                n.Open += dt;
                // offen: blinkt warm; zu lange liegen gelassen = verkohlt
                float warn = Mathf.Clamp01((n.Open - OpenGrace * 0.5f) / (OpenGrace * 0.5f));
                n.Pic.R.color = Color.Lerp(Color.white, new Color(0.45f, 0.35f, 0.3f), warn);
                if (n.Open >= OpenGrace) { Burn(n, "BURNT! PICK THEM SOONER"); continue; }
                if (pressed && Vector2.Distance(mouse, (Vector2)_pan.localPosition + SlotOff[i]) < 0.38f)
                {
                    Object.Destroy(n.Pic.T.gameObject);
                    _nuts[i] = NewNut(i, 0f);                          // eine neue rohe faellt nach
                    _nuts[i].Hop = 1f;
                    _bowlNuts[_out].On = true;
                    _out++;
                    if (_out >= Need) { Done = true; _msg.text = AtlasTaskKit.T("ROASTED TO PERFECTION"); }
                }
            }
        }
    }

    private void Burn(Nut n, string msg)
    {
        _errors++;
        n.Burnt = 0.8f;
        n.Scorch.R.color = new Color(0f, 0f, 0f, 0f);
        ShowNut(n.Pic, 2, 1f);
        _msg.text = AtlasTaskKit.T(msg); _hint = 1.5f;
    }

    private void Toss()
    {
        _panKick = 1f;
        foreach (var n in _nuts)
        {
            if (n == null || n.Burnt > 0f) continue;
            n.Hop = 1f;
            n.Spin = n.Pic.T.localEulerAngles.z;
            n.Side = 0f;                                               // andere Seite liegt jetzt unten
            var sc = n.Scorch.R.color;
            n.Scorch.R.color = new Color(sc.r, sc.g, sc.b, 0f);
        }
    }

    // Selbstlauf: alle 1,6 s den Stiel rucken, dazwischen aufgeplatzte Maronen anklicken
    private float _st, _nextToss = 0.8f;
    private int _sp;
    private Vector2 _sm;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _st += dt;
        mouse = _sm; down = false;
        if (_sp > 0)
        {
            // laufender Ruck: druecken, dann in 0,1 s nach rechts
            _sp++;
            if (_sp <= 3) { mouse = _sm = Grip; down = _sp > 1; return; }
            mouse = _sm = Grip + new Vector2(0.9f, 0f); down = true;
            if (_sp > 9) { _sp = 0; down = false; }
            return;
        }
        if (_st >= _nextToss) { _nextToss = _st + 1.6f; _sp = 1; mouse = _sm = Grip; return; }
        for (int i = 0; i < Slots; i++)
        {
            var n = _nuts[i];
            if (n == null || n.Open < 0.15f || n.Burnt > 0f || n.Hop > 0f) continue;
            mouse = _sm = (Vector2)_pan.localPosition + SlotOff[i];
            down = Mathf.Repeat(_st, 0.2f) < 0.1f;
            return;
        }
    }

    public void Dispose() { }
}
