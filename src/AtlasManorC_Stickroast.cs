// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "stickroast" (10.12.): Marshmallow am Stock ueber der Flamme. Der Stock folgt der Maus in der Hoehe: je tiefer,
// desto heisser. Es braeunt immer die untere Seite; ein Klick dreht den Marshmallow um. Beide Seiten goldbraun = fertig. Zu
// tief faengt er Feuer: schnell mehrmals klicken pustet ihn aus; brennt er zu lange oder wird eine Seite zu dunkel, ist er
// verkohlt (Fehler) und ein neuer steckt am Stock.
// Bilder (ueber TaskArt; ohne Eintrag sucht der Baustein "task_<praefix>_stickroast_*.png" im Kartenpaket):
// task_stickroast_fire.png (Lagerfeuer), task_stickroast_stick.png (Stock, Spitze links), task_stickroast_top.png und
// task_stickroast_bottom.png (obere und untere Haelfte eines weissen Marshmallows), task_stickroast_flame.png (kleine Flamme).
// Feinschliff 11.12.: Anzeige der beiden Seiten als Schild mit zwei kleinen Marshmallows (aus denselben Bildern, Haken bei
// goldbraun); task_stickroast_scene.png (Lagerfeuerplatz, Szene im Tafelrahmen) ist freiwillig: ohne Bild bleibt die Tapete.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmStickroastMechanic : IAtlasMechanic
{
    public string Name => "stickroast";
    const float Hi = 1.45f, Lo = -0.85f, FireLine = -0.45f;     // Hoehenbereich des Marshmallows; darunter faengt er Feuer
    const float GoldLo = 0.72f, GoldHi = 1.0f, CharAt = 1.3f, FireCatch = 0.45f, FireBurn = 2.0f;
    const float BlowWindow = 0.9f;
    const int BlowClicks = 3;
    static readonly Vector2 FireC = new(-0.6f, -1.45f);
    const float MallowX = -0.6f;
    static readonly Color Raw = new(0.97f, 0.95f, 0.9f), Golden = new(0.9f, 0.62f, 0.28f), Dark = new(0.32f, 0.2f, 0.12f), Black = new(0.1f, 0.08f, 0.07f);

    private WmcPic _fire, _stick, _top, _bottom, _flame;
    private Transform _mallow;
    private TextMeshPro _msg;
    private WmcPuffs _smoke, _embers;
    private readonly WmcPic[] _sideTop = new WmcPic[2], _sideBot = new WmcPic[2];
    private readonly SpriteRenderer[] _sideOk = new SpriteRenderer[2];
    private float _y = 0.8f, _t, _hint, _flip, _onFire, _tooLow, _dead, _doneAt;
    private readonly float[] _side = new float[2];       // Braeune je Seite
    private int _down;                                   // welche Seite unten liegt (0 oder 1)
    private int _errors;
    private readonly float[] _clicks = new float[BlowClicks];
    private int _clickIdx;
    public int Errors => _errors;
    public float Progress => Done ? 1f : (Mathf.Min(_side[0], GoldLo) + Mathf.Min(_side[1], GoldLo)) / (2f * GoldLo) * 0.95f;
    public bool Done { get; private set; }

    /// <summary>Hitze an Hoehe y (0 oben bis 1 ganz unten), schneller als linear zur Flamme hin.</summary>
    private static float Heat(float y)
    {
        float k = Mathf.Clamp01((Hi - y) / (Hi - Lo));
        return 0.03f + k * k * 0.75f;
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        GbKit.Scene(root, "task_stickroast_scene.png");
        _fire = WmcKit.Img(root, "task_stickroast_fire.png", FireC, 2, new Vector2(2.0f, 1.3f), new Color(1f, 0.55f, 0.15f));
        _embers = new WmcPuffs(root, 10, new Color(1f, 0.75f, 0.3f, 0.95f), 3) { From = FireC + new Vector2(0f, 0.4f), Spread = 0.6f, Rise = 1.1f, Size = 0.08f, Rate = 7f };
        _smoke = new WmcPuffs(root, 8, new Color(0.25f, 0.23f, 0.22f, 0.6f), 9) { Spread = 0.1f, Rise = 0.9f, Size = 0.3f, Rate = 0f };
        _mallow = WmcKit.Group(root, "mallow", new Vector2(MallowX, _y));
        _stick = WmcKit.Img(_mallow, "task_stickroast_stick.png", new Vector2(-0.15f, 0f), 5, new Vector2(3.2f, 0.16f),
            new Color(0.5f, 0.35f, 0.2f), new Vector2(0.02f, 0.5f));
        _top = WmcKit.Img(_mallow, "task_stickroast_top.png", Vector2.zero, 6, new Vector2(0.7f, 0.36f), Raw, new Vector2(0.5f, 0f));
        _bottom = WmcKit.Img(_mallow, "task_stickroast_bottom.png", Vector2.zero, 6, new Vector2(0.7f, 0.36f), Raw, new Vector2(0.5f, 1f));
        _flame = WmcKit.Img(_mallow, "task_stickroast_flame.png", new Vector2(0f, 0.25f), 7, new Vector2(0.6f, 0.8f), new Color(1f, 0.5f, 0.1f, 0.9f), new Vector2(0.5f, 0.1f));
        _flame.On = false;
        // Anzeige links: Holzschild mit zwei kleinen Marshmallows, je Seite einer, werden goldbraun (ohne Zahlen); Haken bei goldbraun
        WmcScene.Shadow(root, new Vector2(-2.58f, 0.18f), 1.0f, 2.0f, 2, 0.3f);
        WmcShapes.Pill(root, new Vector2(-2.65f, 0.3f), new Vector2(1.0f, 2.0f), new Color(0.42f, 0.28f, 0.17f), 3, 0.16f);
        WmcShapes.Pill(root, new Vector2(-2.65f, 0.3f), new Vector2(0.78f, 1.78f), new Color(0.3f, 0.2f, 0.13f), 3, 0.12f, null, true);
        for (int i = 0; i < 2; i++)
        {
            var at = new Vector2(-2.65f, 0.75f - i * 0.9f);
            var g = WmcKit.Group(root, "side" + i, at);
            g.localScale = new Vector3(0.8f, 0.8f, 1f);
            _sideTop[i] = WmcKit.Img(g, "task_stickroast_top.png", new Vector2(0f, 0.02f), 4, new Vector2(0.7f, 0.36f), Raw, new Vector2(0.5f, 0f));
            _sideBot[i] = WmcKit.Img(g, "task_stickroast_bottom.png", new Vector2(0f, 0.02f), 4, new Vector2(0.7f, 0.36f), Raw, new Vector2(0.5f, 1f));
            _sideOk[i] = WmcShapes.Icon(root, at + new Vector2(0.3f, -0.3f), 0, 0.32f, new Color(0.45f, 0.95f, 0.45f), 6);
            _sideOk[i].enabled = false;
        }
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "TOAST BOTH SIDES GOLDEN", 2.3f, Color.white, 30);
    }

    private static Color Shade(float v)
    {
        if (v < GoldLo) return Color.Lerp(Raw, Golden, v / GoldLo);
        if (v < CharAt) return Color.Lerp(Golden, Dark, (v - GoldLo) / (CharAt - GoldLo));
        return Black;
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _embers.Tick(dt);
        _smoke.Tick(dt);
        _flip = WmcKit.Decay(_flip, dt, 6f);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) _msg.text = AtlasTaskKit.T("TOAST BOTH SIDES GOLDEN"); }
        _fire.T.localScale = new Vector3(1f + 0.03f * Mathf.Sin(_t * 8f), 1f + 0.06f * Mathf.Sin(_t * 11f), 1f);

        if (Done)
        {
            _y = Mathf.MoveTowards(_y, Hi, dt * 2f);
            Apply();
            return;
        }
        if (_dead > 0f)
        {
            // verkohlt: kurz zeigen, dann steckt ein neuer am Stock
            _dead -= dt;
            if (_dead <= 0f) { _side[0] = _side[1] = 0f; _onFire = 0f; _flame.On = false; _y = Hi; }
            Apply();
            return;
        }

        _y = Mathf.MoveTowards(_y, Mathf.Clamp(mouse.y, Lo, Hi), dt * 7f);
        if (pressed)
        {
            if (_onFire > 0f)
            {
                // pusten: mehrere schnelle Klicks
                _clicks[_clickIdx] = _t; _clickIdx = (_clickIdx + 1) % BlowClicks;
                bool fast = true;
                foreach (var c in _clicks) if (_t - c > BlowWindow) fast = false;
                if (fast) { _onFire = 0f; _flame.On = false; _tooLow = 0f; _msg.text = AtlasTaskKit.T("PHEW"); _hint = 0.8f; }
            }
            else { _down = 1 - _down; _flip = 1f; }
        }

        float heat = Heat(_y);
        if (_onFire > 0f)
        {
            _onFire += dt;
            _side[_down] += 0.5f * dt;
            _side[1 - _down] += 0.25f * dt;
            _smoke.From = new Vector2(MallowX, _y + 0.4f); _smoke.Rate = 6f;
            if (_onFire >= FireBurn) { Char("BURNT! A NEW ONE"); return; }
        }
        else
        {
            _smoke.Rate = 0f;
            _side[_down] += heat * dt;
            if (_y < FireLine) _tooLow += dt; else _tooLow = Mathf.Max(0f, _tooLow - dt);
            if (_tooLow >= FireCatch)
            {
                _onFire = 0.001f; _flame.On = true;
                for (int i = 0; i < BlowClicks; i++) _clicks[i] = -10f;
                _msg.text = AtlasTaskKit.T("ON FIRE! CLICK FAST TO BLOW"); _hint = 2f;
            }
        }
        if (_side[0] >= CharAt || _side[1] >= CharAt) { Char("TOO DARK! A NEW ONE"); return; }
        // Obergrenze ist CharAt (Pruefung 11.12.): eine Seite zwischen GoldHi + 0,1 und CharAt bleibt sonst ohne Ausweg liegen, weil
        // die obere Seite nicht weiter braeunt und keine Seite heller wird
        if (_side[0] >= GoldLo && _side[1] >= GoldLo && _onFire <= 0f)
        {
            Done = true; _doneAt = _t;
            _msg.text = AtlasTaskKit.T("PERFECTLY GOLDEN");
        }
        Apply();
    }

    private void Char(string msg)
    {
        _errors++;
        _side[0] = _side[1] = CharAt;
        _dead = 1.0f;
        _onFire = 0f; _flame.On = false; _tooLow = 0f;
        _msg.text = AtlasTaskKit.T(msg); _hint = 1.6f;
        Apply();
    }

    private void Apply()
    {
        _mallow.localPosition = new Vector3(MallowX, _y, 0f);
        // Drehung: kurz flach zusammendruecken, dann zeigt die obere Haelfte die Seite, die oben liegt
        float s = 1f - Mathf.Sin(_flip * Mathf.PI) * 0.85f;
        _top.T.localScale = new Vector3(1f, s, 1f);
        _bottom.T.localScale = new Vector3(1f, s, 1f);
        _top.Tint(Shade(_side[1 - _down]));
        _bottom.Tint(Shade(_side[_down]));
        for (int i = 0; i < 2; i++)
        {
            var c = Shade(_side[i]);
            _sideTop[i].Tint(c); _sideBot[i].Tint(c);
            _sideOk[i].enabled = _side[i] >= GoldLo && _side[i] <= GoldHi + 0.1f;
        }
        if (_flame.T.gameObject.activeSelf) _flame.T.localScale = new Vector3(0.9f + 0.15f * Mathf.Sin(_t * 17f), 0.9f + 0.2f * Mathf.Sin(_t * 23f), 1f);
        if (Done) _top.T.localScale = _bottom.T.localScale = new Vector3(1f + 0.06f * Mathf.Max(0f, 1f - (_t - _doneAt) * 2f), 1f, 1f);
    }

    // Selbstlauf: mittlere Hoehe, bis die untere Seite golden ist, umdrehen, wieder; ein Feuer wird ausgepustet
    private float _sc;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _sc -= dt;
        float aim = 0.05f;
        mouse = new Vector2(MallowX, aim); down = false;
        if (_onFire > 0f) { mouse.y = Hi; down = Mathf.Repeat(_t, 0.16f) < 0.08f; return; }
        if (_sc > 0f) return;
        if (_side[_down] >= (GoldLo + GoldHi) / 2f && _side[1 - _down] < GoldLo) { down = true; _sc = 0.25f; }
    }

    public void Dispose() { }
}
