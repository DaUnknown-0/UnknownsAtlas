// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "chute", Schritt 0 (oben, 11.12.): die offene Schachtklappe ist verstopft. Fuenf lange Stuecke (Scheite, Ski, Stoecke)
// stecken kreuz und quer im Schacht, Lage, Winkel und Stapelfolge je Runde neu. Ein Stueck fassen und aus der Klappe ziehen: weiter
// als PullOut gezogen fliegt es heraus, vorher losgelassen rutscht es zurueck. Liegt noch ein anderes darauf (es ist teilweise
// verdeckt), ruckelt es nur, die Stuecke darueber blinken rot (Fehler, sperrt nichts). Ist das letzte draussen, rutscht der Stau
// mit einer Staubwolke nach unten.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class ChuteJamMechanic : IAtlasMechanic
{
    public string Name => "chute";
    const int Count = 5, Kinds = 3;
    const float PullOut = 1.05f, FlyTime = 0.35f, Len = 2.45f;            // Laenge eines Stuecks im Schacht
    static readonly Vector2 HatchC = new(0f, -0.15f), HatchPlain = new(3.8f, 3.3f);
    static readonly Vector2 PiecePlain = new(Len, 0.4f);
    static readonly Color[] PlainC = { new(0.45f, 0.3f, 0.18f), new(0.85f, 0.82f, 0.74f), new(0.62f, 0.42f, 0.24f) };
    static readonly Color Blocked = new(1f, 0.5f, 0.45f);

    private sealed class Piece
    {
        public WmcPic Pic;
        public Vector2 Rest, Pos, Fly;
        public float Angle, HalfLen, HalfThick, Flash, Wobble, FlyT = -1f, Scale = 1f;
        public int Order;
        public bool Out;
        public ChuteKit.Box Box(Vector2 at, float grow = 0f) => new(at, Angle, HalfLen + grow, HalfThick + grow);
    }

    private readonly Piece[] _p = new Piece[Count];
    private WmcPic _hatch;
    private TextMeshPro _msg;
    private WmcPuffs _dust;
    private Piece _held;
    private Vector2 _grab;
    private int _out, _errors;
    private float _t, _hint, _rumble, _doneAt = -1f;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _out / (float)Count;
    public bool Done { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "PULL OUT THE TOP ONE FIRST");
        GbKit.Scene(root, "task_chute_scene0.png");
        WmcScene.Shadow(root, HatchC + new Vector2(0f, -1.62f), 3.4f, 0.22f, 2, 0.3f);
        _hatch = WmcKit.Img(root, "task_chute_hatch.png", HatchC, 3, HatchPlain, new Color(0.3f, 0.3f, 0.33f));
        if (_hatch.Plain) WmcShapes.Pill(_hatch.T, Vector2.zero, HatchPlain - new Vector2(0.9f, 0.9f), new Color(0.08f, 0.07f, 0.07f), 4, 0.1f);
        _dust = new WmcPuffs(root, 18, new Color(0.78f, 0.78f, 0.8f, 0.7f), 30) { From = HatchC + new Vector2(0f, 0.6f), Spread = 1.0f, Rise = -1.3f, Size = 0.5f, Rate = 0f };

        // Lage: fuenf Reihen von unten nach oben, Winkel im Wechsel steigend und fallend, damit sich Nachbarn kreuzen; Stapelfolge
        // gemischt. Mindestens drei Stuecke sollen anfangs verdeckt sein, sonst ist die Reihenfolge egal.
        var rest = new Vector2[Count];
        var ang = new float[Count];
        int[] order = null;
        for (int tries = 0; tries < 40; tries++)
        {
            int[] rows = WmcKit.Shuffled(Count);
            float sign = Random.value < 0.5f ? 1f : -1f;
            for (int i = 0; i < Count; i++)
            {
                rest[i] = HatchC + new Vector2(Random.Range(-0.3f, 0.3f), Mathf.Lerp(-0.85f, 0.85f, rows[i] / (Count - 1f)) + Random.Range(-0.1f, 0.1f));
                ang[i] = (rows[i] % 2 == 0 ? sign : -sign) * Random.Range(12f, 32f);
            }
            order = WmcKit.Shuffled(Count);
            if (CoveredAtStart(rest, ang, order) >= 3) break;
        }

        for (int i = 0; i < Count; i++)
        {
            int kind = i % Kinds;
            var pic = WmcKit.Img(root, $"task_chute_piece{kind}.png", rest[i], 10 + order[i], PiecePlain, PlainC[kind]);
            var size = ChuteKit.Size(pic, PiecePlain);
            // Bild auf Len bringen (Ersatzflaeche hat sie schon)
            float scale = pic.Plain ? 1f : Mathf.Clamp(Len / Mathf.Max(0.5f, size.x), 0.5f, 2f);
            float flip = Random.value < 0.5f ? 0f : 180f;                       // Spitze mal links, mal rechts
            _p[i] = new Piece
            {
                Pic = pic, Rest = rest[i], Pos = rest[i], Angle = ang[i] + flip, Order = 10 + order[i], Scale = scale,
                HalfLen = size.x * scale * 0.45f, HalfThick = Mathf.Max(0.12f, size.y * scale * 0.4f),
            };
            pic.Scale = scale;
            pic.Angle = _p[i].Angle;
            ChuteKit.Order(pic, _p[i].Order);
        }
    }

    private static int CoveredAtStart(Vector2[] rest, float[] ang, int[] order)
    {
        int n = 0;
        for (int i = 0; i < Count; i++)
        {
            var bi = new ChuteKit.Box(rest[i], ang[i], PiecePlain.x * 0.45f, PiecePlain.y * 0.4f);
            for (int j = 0; j < Count; j++)
                if (j != i && order[j] > order[i] && ChuteKit.Box.Overlap(bi, new ChuteKit.Box(rest[j], ang[j], PiecePlain.x * 0.45f, PiecePlain.y * 0.4f)))
                { n++; break; }
        }
        return n;
    }

    /// <summary>Stuecke, die noch im Schacht stecken und auf p liegen (hoehere Stapelfolge und Ueberschneidung).</summary>
    private bool Covered(Piece p, bool flash)
    {
        bool any = false;
        var bp = p.Box(p.Rest);
        foreach (var q in _p)
        {
            if (q == p || q.Out || q.Order <= p.Order || !ChuteKit.Box.Overlap(bp, q.Box(q.Rest))) continue;
            any = true;
            if (flash) { q.Flash = 0.45f; q.Wobble = 0.3f; } else return true;
        }
        return any;
    }

    /// <summary>Oberstes Stueck unter der Maus (die Dicke etwas grosszuegiger, duenne Stoecke trifft man sonst kaum).</summary>
    private Piece At(Vector2 m)
    {
        Piece best = null;
        foreach (var q in _p)
            if (!q.Out && q.Box(q.Pos, 0.08f).Contains(m) && (best == null || q.Order > best.Order)) best = q;
        return best;
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _dust.Tick(dt);
        _rumble = WmcKit.Decay(_rumble, dt, 1.6f);
        _hatch.Pos = HatchC + WmcKit.Shake(_rumble, _t, 0.06f);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) GbKit.Say(_msg, "PULL OUT THE TOP ONE FIRST"); }

        if (!Done)
        {
            if (pressed)
            {
                var hit = At(mouse);
                if (hit != null && !Covered(hit, false))
                {
                    _held = hit; _grab = mouse;
                    ChuteKit.Order(hit.Pic, 28);
                    GbKit.Sfx("click", 0.35f);
                }
                else if (hit != null)
                {
                    Covered(hit, true);
                    hit.Wobble = 0.35f;
                    _errors++;
                    GbKit.Say(_msg, "STUCK! ANOTHER ONE LIES ON TOP");
                    _hint = 1.3f;
                    GbKit.Sfx("thud", 0.45f);
                }
            }
            if (_held != null)
            {
                if (down)
                {
                    var off = mouse - _grab;
                    _held.Pos = _held.Rest + off;
                    if (off.magnitude >= PullOut) PullFree(_held, off.normalized);
                }
                else
                {
                    ChuteKit.Order(_held.Pic, _held.Order);
                    _held = null;                                               // rutscht unten zurueck
                }
            }
        }

        var hover = !Done && _held == null ? At(mouse) : null;
        foreach (var q in _p)
        {
            if (q.FlyT >= 0f)
            {
                // herausgezogen: weiter in Zugrichtung, kleiner und blasser werdend
                q.FlyT += dt;
                float k = Mathf.Clamp01(q.FlyT / FlyTime);
                q.Pos += q.Fly * dt * (1f - k * 0.5f);
                q.Pic.Scale = q.Pic.T.localScale.x * (1f - dt * 1.5f);
                q.Pic.Tint(new Color(1f, 1f, 1f, 1f - k));
                q.Pic.Pos = q.Pos;
                if (k >= 1f) { q.Pic.On = false; q.FlyT = -2f; }
                continue;
            }
            if (q.Out) continue;
            if (q != _held) q.Pos = Vector2.Lerp(q.Pos, q.Rest, Mathf.Min(1f, dt * 14f));
            q.Flash = WmcKit.Decay(q.Flash, dt, 1f);
            q.Wobble = WmcKit.Decay(q.Wobble, dt, 1f);
            float wob = q.Wobble > 0f ? Mathf.Sin(_t * 60f) * 4f * q.Wobble / 0.35f : 0f;
            q.Pic.Angle = q.Angle + wob;
            q.Pic.Pos = q.Pos + (q.Wobble > 0f ? new Vector2(Mathf.Sin(_t * 47f), 0f) * 0.04f : Vector2.zero);
            q.Pic.Tint(q.Flash > 0f && Mathf.Sin(_t * 30f) > -0.3f ? Blocked : Color.white);
            q.Pic.Scale = q.Scale * (q == hover || q == _held ? 1.04f : 1f);
        }
    }

    private void PullFree(Piece p, Vector2 dir)
    {
        p.Out = true;
        p.FlyT = 0f;
        p.Fly = dir * 6f;
        _held = null;
        _out++;
        GbKit.Sfx("pop", 0.5f);
        _rumble = 0.25f;
        if (_out >= Count)
        {
            Done = true; _doneAt = _t;
            _dust.Rate = 70f; _dust.Tick(0.15f); _dust.Rate = 0f;
            _rumble = 0.6f;
            GbKit.Say(_msg, "THE CHUTE IS CLEAR");
            GbKit.Sfx("thud", 0.6f);
        }
    }

    // Selbstlauf: immer ein freies Stueck an seiner Mitte fassen und in Laengsrichtung herausziehen
    private InputScript _script;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null || (_script.Finished && !Done))
        {
            _script = new InputScript();
            Piece free = null;
            foreach (var q in _p)
                if (!q.Out && !Covered(q, false) && (free == null || q.Order > free.Order)) free = q;
            if (free == null) _script.Wait(new Vector2(0f, -1.9f), 0.3f);
            else
            {
                float a = free.Angle * Mathf.Deg2Rad;
                var axis = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (Vector2.Dot(axis, free.Rest - HatchC) < 0f) axis = -axis;      // zum naeheren Ende hin
                _script.Wait(free.Rest, 0.25f).Drag(free.Rest, free.Rest + axis * (PullOut + 0.5f), 0.4f);
            }
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
