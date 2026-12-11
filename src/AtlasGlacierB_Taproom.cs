// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "taproom" (11.12.): drei Kruege am Zapfhahn fuellen. Maustaste halten oeffnet den Hahn (der Griff kippt nach vorn),
// der Krug fuellt sich, oben die Schaumkrone. Am Eichstrich loslassen: der Krug rutscht nach rechts, der naechste kommt. Zu frueh
// losgelassen ist zu wenig drin (weiter zapfen); zu spaet schaeumt es ueber (Fehler, der Krug wird ausgekippt, ein neuer kommt).
// Jeder Krug fuellt sich etwas schneller. Laeuft an der Bar-Konsole von "Look After the Guests" (GbGuestsMechanic).
// Bilder (ueber TaskArt): task_taproom_tower.png (Zapfsaeule, Auslauf oben rechts am Kopf), task_taproom_handle.png (Zapfhahngriff, Drehpunkt
// unten), task_taproom_mug.png (leerer Glaskrug, Henkel rechts), task_taproom_counter.png (Tresen mit Platte und Front),
// task_taproom_fill.png (Innenform des Krugs, weiss: Bier und Schaum folgen ihr), task_taproom_back.png (Rueckwand der Bar,
// Szene im Tafelrahmen). Strahl, Glanz und Eichstrich gezeichnet (WmcStream, WmcShapes).

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GbTaproomMechanic : IAtlasMechanic
{
    public string Name => "taproom";
    const int Mugs = 3;
    const float LineK = 0.82f, GoodLo = 0.74f, GoodHi = 0.9f;
    static readonly float[] Rate = { 0.38f, 0.46f, 0.54f };
    // Zapfsaeule steht links hinter dem Krug auf dem Tresen, ihr Auslauf (oben rechts am Kopf) haengt ueber der Krugoeffnung
    // Feinschliff 11.12.: alles 0,08 hoeher, damit die Kruege auf der Tresenplatte stehen (Platte y -1,47 bis -1,71)
    static readonly Vector2 TowerC = new(-0.57f, -0.27f), TowerSize = new(2.05f, 2.8f), HandlePivot = new(-0.85f, 1.0f), Spout = new(-0.12f, 0.01f);
    static readonly Vector2 MugC = new(0f, -0.97f), MugSize = new(1.15f, 1.3f);
    // Innenraum relativ zur Krugmitte (Bild 115 x 130: Glas innen x 6..73, Boden 18 px ueber der Unterkante, Rand bei 120 px)
    static readonly Vector2 InC = new(-0.18f, -0.47f), InSize = new(0.66f, 1.0f);
    static readonly Vector2 QueueA = new(-1.9f, -1.1f), QueueB = new(-2.75f, -1.1f), DoneA = new(1.9f, -1.1f), DoneB = new(2.75f, -1.1f);
    static readonly Color Beer = new(0.95f, 0.66f, 0.12f, 0.92f), Foam = new(1f, 0.98f, 0.92f, 0.97f), Stream = new(0.98f, 0.72f, 0.2f);
    const int FillLo = 18, FillHi = 118;
    const float FoamH = 0.1f;

    private sealed class Mug { public WmcPic Body; public WmcFill Fill, Head; public float Level; }

    private readonly Mug[] _mug = new Mug[Mugs];
    private WmcStream _stream;
    private WmcPill _line;
    private Transform _handle;
    private TextMeshPro _msg;
    private WmcPuffs _over;
    private int _cur, _errors, _state;           // 0 rein, 1 zapfen, 2 raus (gut), 3 ausgekippt
    private float _t, _stateT, _tilt, _hint, _shake;
    private bool _open;
    public int Errors => _errors;
    public float Progress => Done ? 1f : (_cur + Mathf.Clamp01(_mug[Mathf.Min(_cur, Mugs - 1)].Level / LineK) * 0.9f) / Mugs;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "HOLD TO TAP, STOP AT THE LINE");
        GbKit.Scene(root, "task_taproom_back.png");
        WmcKit.Img(root, "task_taproom_counter.png", new Vector2(0f, -1.75f), 2, new Vector2(6.44f, 0.56f), new Color(0.45f, 0.28f, 0.16f));
        var hp = WmcKit.Img(root, "task_taproom_handle.png", HandlePivot, 2, new Vector2(0.3f, 0.95f), new Color(0.2f, 0.15f, 0.12f),
            new Vector2(0.5f, 0.05f));
        _handle = hp.T;
        WmcKit.Img(root, "task_taproom_tower.png", TowerC, 3, TowerSize, new Color(0.72f, 0.72f, 0.76f));
        _stream = new WmcStream(root, Stream, 0.09f, 4, 8) { On = false };
        for (int i = 0; i < Mugs; i++)
        {
            var m = new Mug { Body = WmcKit.Img(root, "task_taproom_mug.png", i == 0 ? QueueA : QueueB, 5, MugSize, new Color(0.8f, 0.9f, 0.95f, 0.8f)) };
            // Fuellung und Schaum liegen ueber dem Glas, folgen aber seiner Innenform (Fuellbild, am Krug befestigt); darueber ein
            // Glanzstreifen, damit es Glas bleibt
            var bottom = new Vector2(0f, -MugSize.y / 2f);
            m.Fill = WmcFill.Make(m.Body.T, "task_taproom_fill.png", bottom, 6, FillLo, FillHi, InSize.x, Beer);
            m.Head = WmcFill.Make(m.Body.T, "task_taproom_fill.png", bottom, 7, FillLo, FillHi, InSize.x, Foam);
            WmcShapes.Pill(m.Body.T, new Vector2(InC.x - 0.22f, InC.y + 0.5f), new Vector2(0.07f, 0.78f), new Color(1f, 1f, 1f, 0.35f), 8, 0.035f, null, true);
            if (i > 0) m.Body.Scale = 0.8f;
            _mug[i] = m;
        }
        // Warteschlange: der erste Krug links neben dem Hahn, der zweite dahinter, der dritte kommt erst spaeter dazu
        _mug[0].Body.Pos = QueueA;
        _mug[1].Body.Pos = QueueB;
        _mug[2].Body.Pos = QueueB;
        _mug[2].Body.On = false;
        // Eichstrich: am Krug in der Mitte, ueber Glas und Fuellung (rote Kapsel mit Kontur)
        _line = WmcShapes.Pill(root, Vector2.zero, new Vector2(InSize.x + 0.2f, 0.075f), new Color(0.95f, 0.22f, 0.2f), 9, 0.037f);
        _line.On = false;
        _over = new WmcPuffs(root, 14, Foam, 9) { Spread = 0.4f, Rise = -0.55f, Size = 0.2f, Rate = 0f };
        _state = 0; _stateT = 0f;
    }

    private Vector2 MugWorld(Mug m, float y) => m.Body.Pos + new Vector2(InC.x, InC.y + y);

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _stateT += dt;
        _shake = WmcKit.Decay(_shake, dt, 3f);
        _over.Tick(dt);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) GbKit.Say(_msg, "HOLD TO TAP, STOP AT THE LINE"); }

        var cur = _mug[Mathf.Min(_cur, Mugs - 1)];
        _open = false;
        switch (_state)
        {
            case 0:
            {
                // naechster Krug rutscht unter den Hahn, die uebrigen ruecken nach
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stateT / 0.35f));
                cur.Body.Pos = Vector2.Lerp(QueueA, MugC, k);
                cur.Body.Scale = Mathf.Lerp(0.8f, 1f, k);
                if (_cur + 1 < Mugs) _mug[_cur + 1].Body.Pos = Vector2.Lerp(QueueB, QueueA, k);
                if (_cur + 2 < Mugs) _mug[_cur + 2].Body.On = true;
                if (k >= 1f) { _state = 1; _stateT = 0f; }
                break;
            }
            case 1:
            {
                if (Done) break;
                _open = down;
                if (_open)
                {
                    cur.Level += Rate[_cur] * dt;
                    if (cur.Level >= 1f) { Overflow(cur); break; }
                }
                else if (_wasOpen)
                {
                    // losgelassen: am Strich gut, darueber Ueberlauf, darunter zu wenig
                    if (cur.Level > GoodHi) Overflow(cur);
                    else if (cur.Level >= GoodLo)
                    {
                        GbKit.Sfx("pop", 0.45f);
                        _cur++;
                        _state = 2; _stateT = 0f;
                        if (_cur >= Mugs) { Done = true; GbKit.Say(_msg, "CHEERS!"); }
                    }
                    else if (cur.Level > 0.02f) { GbKit.Say(_msg, "NOT FULL YET"); _hint = 1.0f; }
                }
                break;
            }
            case 2:
            {
                // fertiger Krug rutscht nach rechts (der letzte bleibt als Schlussbild unter dem Hahn)
                if (_cur >= Mugs) break;
                var m = _mug[_cur - 1];
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stateT / 0.35f));
                var to = _cur - 1 == 0 ? DoneB : DoneA;
                m.Body.Pos = Vector2.Lerp(MugC, to, k);
                m.Body.Scale = Mathf.Lerp(1f, 0.8f, k);
                if (k >= 1f && _cur < Mugs) { _state = 0; _stateT = 0f; }
                break;
            }
            case 3:
            {
                // uebergelaufener Krug kippt nach links weg und kommt leer zurueck
                float k = Mathf.Clamp01(_stateT / 0.6f);
                cur.Body.Angle = Mathf.Sin(k * Mathf.PI) * 40f;
                cur.Body.Pos = MugC + new Vector2(-Mathf.Sin(k * Mathf.PI) * 0.6f, Mathf.Sin(k * Mathf.PI) * 0.15f);
                if (k > 0.5f) cur.Level = 0f;
                if (k >= 1f) { cur.Body.Angle = 0f; cur.Body.Pos = MugC; _state = 1; _stateT = 0f; }
                break;
            }
        }
        _wasOpen = _open;

        // Griff, Strahl, Fuellung, Strich
        _tilt = Mathf.MoveTowards(_tilt, _open ? -38f : 0f, dt * 260f);
        _handle.localEulerAngles = new Vector3(0f, 0f, _tilt);
        var s = WmcKit.Shake(_shake, _t, 0.07f);
        foreach (var m in _mug)
        {
            float lv = Mathf.Clamp01(m.Level);
            float foam = lv > 0.04f ? Mathf.Min(FoamH, lv * 0.5f) : 0f;
            m.Fill.Range(0f, lv - foam);
            m.Head.Range(lv - foam, lv);
        }
        if (_state == 1 || _state == 3) cur.Body.Pos = (_state == 1 ? MugC : cur.Body.Pos) + (_state == 1 ? s : Vector2.zero);
        _stream.On = _open;
        if (_open)
        {
            float top = MugWorld(cur, cur.Level * InSize.y).y;
            var a = Spout + new Vector2(0f, -0.02f);
            _stream.Arc(a, new Vector2(a.x + 0.01f, Mathf.Min(a.y - 0.05f, top)), 0f, 0.012f, _t);
            _stream.Width(0.085f + Mathf.Sin(_t * 40f) * 0.01f);
        }
        _line.On = !Done && (_state == 1 || _state == 3);
        if (_line.P.T.gameObject.activeSelf) _line.Pos = MugWorld(cur, LineK * InSize.y);
    }

    private bool _wasOpen;

    private void Overflow(Mug m)
    {
        _errors++;
        _shake = 1f;
        _over.From = MugWorld(m, InSize.y + 0.05f);
        _over.Rate = 90f; _over.Tick(0.15f); _over.Rate = 0f;
        GbKit.Sfx("spark", 0.5f);
        GbKit.Say(_msg, "IT FOAMED OVER!");
        _hint = 1.3f;
        _state = 3; _stateT = 0f;
        _open = false;
    }

    // Selbstlauf: halten, bis der Pegel knapp ueber dem Strich steht, loslassen, auf den naechsten Krug warten
    private float _simWait;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = new Vector2(0.6f, 0.4f);
        _simWait -= dt;
        var cur = _mug[Mathf.Min(_cur, Mugs - 1)];
        down = !Done && _state == 1 && _simWait <= 0f && cur.Level < LineK;
        if (_state == 1 && cur.Level >= LineK) _simWait = 0.3f;
    }

    public void Dispose() { }
}
