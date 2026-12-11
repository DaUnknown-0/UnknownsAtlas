// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasFerry - ein Fahrzeug zwischen zwei Anlegern (User 01.10.): Achterbahn-Pendelwagen im Park, Kanu auf
// dem Bach der Forest Station. Herausgeloest aus AtlasParkFun, damit beide dieselbe Mechanik nutzen.
// - Ein Fahrzeug je Strecke. Steht es am eigenen Anleger, faehrt "RIDE" mit einem los; steht es drueben,
//   holt "CALL" es leer heran (schneller). Der Host entscheidet, wer faehrt (exklusiv).
// - Waehrend der Fahrt bewegt der Fahrgast seine echte Position mit (Kollider aus auf allen Clients), die
//   anderen sehen ihn ueber die normale Positionsuebertragung; das Fahrzeug folgt bei fremden Fahrgaesten
//   deren uebertragener Position, nicht der eigenen Uhr (Abweichung sonst bis zu mehreren Metern).
// - Nicht abbrechbar; ein Meeting setzt das Fahrzeug ans Ziel und den Fahrgast an den Zielanleger.
//
// Seit 10.12. oeffentlich fuer Karten anderer Plugins (Glacier-Gondel in Unknown's Cold Case), mit einem optionalen
// Stil je Strecke (Style):
// - Twin: zwei Kabinen im Gegenzug wie bei einer Pendelbahn. An jeder Station steht immer eine, es gibt kein CALL;
//   eine Fahrt bewegt beide (die leere faehrt zur Abfahrtsstation).
// - GapSegment/GapSeconds: ein Abschnitt des Fahrwegs liegt ausserhalb der Karte. Dort ist das Fahrzeug
//   unsichtbar und braucht eine feste Zeit statt Laenge/Tempo; der Fahrgast wartet am Eingang der Luecke und
//   springt zur Haelfte an den Ausgang (der Rest, z. B. Wolken und Blende, ist Sache der Karte).
// - Blocked: liefert einen Text, solange nicht gefahren werden darf (Knopf ausgegraut mit diesem Text; der Host
//   lehnt dann auch ab).
// - Upright, RiderOffset, SpritePpu/SpritePivot, UseRadius, RideLabel: Darstellung haengender Kabinen.
// Der Zustand (Fahrt, Fahrgast, Luecke) ist lesbar, damit die Karte Kamera und Effekte daran haengen kann.
//
// Netz: RPC 237 Op 15 [Unter-Op][Strecke][a][b]: Req (Fahrgast -> Host: Anleger), Start (Host -> alle:
// Fahrgast oder 255 = leer, Abfahrts-Anleger), Sync (Host -> alle: Standort im Leerlauf).

using System;
using System.Collections.Generic;
using Hazel;
using UnityEngine;

namespace UnknownsAtlas;

public sealed class AtlasFerry
{
    private const string LogPrefix = "[Atlas/Ferry]";
    internal const byte OpFerry = 15;
    private const byte SubReq = 0, SubStart = 1, SubSync = 2, None = 255;
    private const float Step = 0.45f;
    // Fahrzeuge liegen HINTER dem Fahrgast (Sortierlinie 0,6 m noerdlich), er steht sichtbar darin
    private const int LayerObjects = 12;

    /// <summary>Darstellung und Sonderregeln einer Strecke (alles optional; ohne Stil gilt das Verhalten von
    /// Kanu und Pendelwagen).</summary>
    public sealed class Style
    {
        /// <summary>Pixel je Meter und Pivot des Fahrzeugbilds.</summary>
        public float SpritePpu = 100f;
        public Vector2 SpritePivot = new(0.5f, 0.5f);
        /// <summary>Fahrzeug nicht in Fahrtrichtung drehen (haengende Kabine).</summary>
        public bool Upright;
        /// <summary>Fuesse des Fahrgasts relativ zum Fahrzeugpunkt.</summary>
        public Vector2 RiderOffset;
        /// <summary>Zwei Kabinen im Gegenzug: an jeder Station steht eine, kein CALL.</summary>
        public bool Twin;
        /// <summary>Abschnitt path[i]..path[i+1] ausserhalb der Karte (-1 = keiner) und seine feste Dauer bei Fahrten
        /// mit Fahrgast (Leerfahrten: im Verhaeltnis der Tempi).</summary>
        public int GapSegment = -1;
        public float GapSeconds = 2f;
        /// <summary>Text = keine Abfahrt (Knopf ausgegraut mit diesem Text), null = frei. Wird auf jedem Client und beim
        /// Host geprueft.</summary>
        public Func<string> Blocked;
        public float UseRadius = 1.3f;
        public string RideLabel = "RIDE";
    }

    private static readonly List<AtlasFerry> All = new();
    private static bool AmHost => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;

    private readonly byte _id;
    private readonly string _name, _icon, _sound;
    private readonly Vector2[] _path;
    private readonly float[] _virt;                 // Laenge je Abschnitt fuer die Zeitrechnung (Luecke: GapSeconds * Tempo)
    private readonly Vector2 _platA, _platB;
    private readonly float _speed, _callSpeed, _riderScale, _length, _realLength;
    private readonly Style _style;
    private SpriteRenderer _car, _car2;
    private byte _at, _rider = None, _from;
    private float _t0 = -100f, _gapLeft = -100f;
    private bool _local, _wasGap, _remoteJumped;

    private AtlasFerry(byte id, string name, Vector2[] path, Vector2 platA, Vector2 platB, float speed, float callSpeed,
                       float riderScale, string icon, string sound, Style style)
    {
        _id = id; _name = name; _path = path; _platA = platA; _platB = platB;
        _speed = speed; _callSpeed = callSpeed; _riderScale = riderScale; _icon = icon; _sound = sound;
        _style = style ?? new Style();
        _virt = new float[Mathf.Max(0, path.Length - 1)];
        for (int i = 1; i < path.Length; i++)
        {
            float seg = Vector2.Distance(path[i - 1], path[i]);
            bool gap = i - 1 == _style.GapSegment;
            _virt[i - 1] = gap ? Mathf.Max(0.1f, _style.GapSeconds) * speed : seg;
            if (!gap) _realLength += seg;
            _length += _virt[i - 1];
        }
    }

    /// <summary>Strecke anlegen. path[0] liegt am Anleger A (platA = Use-Punkt am Ufer), path[^1] an B.</summary>
    public static AtlasFerry Create(Transform root, string name, string spriteFile, Vector2[] path, Vector2 platA, Vector2 platB,
                                    float speed, float callSpeed, float riderScale, string icon, string sound)
        => Create(root, name, spriteFile, path, platA, platB, speed, callSpeed, riderScale, icon, sound, null);

    /// <summary>Strecke mit Stil anlegen (Karten anderer Plugins: im IAtlasMapWorld.OnBuilt aufrufen, Atlas raeumt
    /// sie mit der Runde ab). Die Reihenfolge der Aufrufe muss auf allen Clients gleich sein (Nummer = Netz-ID).</summary>
    public static AtlasFerry Create(Transform root, string name, string spriteFile, Vector2[] path, Vector2 platA, Vector2 platB,
                                    float speed, float callSpeed, float riderScale, string icon, string sound, Style style)
    {
        if (path == null || path.Length < 2) throw new ArgumentException("ferry path needs two points", nameof(path));
        var f = new AtlasFerry((byte)All.Count, name, path, platA, platB, speed, callSpeed, riderScale, icon, sound, style);
        f._car = f.MakeCar(root, spriteFile, "");
        if (f._style.Twin) f._car2 = f.MakeCar(root, spriteFile, "_2");
        f.PlaceIdle();
        All.Add(f);
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} {name}: {f._realLength:F1} m, {f.RideSeconds:F1} s per ride" +
                                   (f._style.GapSegment >= 0 ? $" (incl. {f._style.GapSeconds:F1} s off the map)" : "") +
                                   (f._style.Twin ? ", two cabins" : ""));
        return f;
    }

    private SpriteRenderer MakeCar(Transform root, string spriteFile, string suffix)
    {
        var spr = AtlasAssets.TaskSprite(spriteFile, _style.SpritePpu, _style.SpritePivot);
        if (spr == null) return null;
        var go = new GameObject($"Atlas_Ferry_{_name}{suffix}") { layer = LayerObjects };
        go.transform.SetParent(root, false);
        var ls = root.lossyScale;                                       // das Ship ist skaliert: Meter sind Meter
        go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spr;
        AtlasMuseumBuilder.Mask(sr);
        return sr;
    }

    /// <summary>Host: where every vehicle stands, for a client who does not know it (a player who
    /// joined, audit 04.10.: a newcomer assumed every vehicle at landing A).</summary>
    public static void HostSyncAll()
    {
        if (!AmHost) return;
        foreach (var f in All)
        {
            if (f._t0 > 0f || f._style.Twin) continue;                  // Zwillinge stehen im Leerlauf immer gleich
            byte id = f._id, at = f._at;
            AtlasWorld.Send(OpFerry, w => { w.Write(SubSync); w.Write(id); w.Write(at); w.Write((byte)0); });
        }
    }

    public static void ResetAll()
    {
        foreach (var f in All) f.EndLocal(true, true);
        All.Clear();
    }

    public static bool IsRiding(byte pid)
    {
        foreach (var f in All) if (f._rider == pid && f._t0 > 0f) return true;
        return false;
    }

    public static AtlasFerry Find(string name) => All.Find(f => f._name == name);

    // ------------------------------------------------------------------ Zustand fuer Karten-Plugins

    public string Name => _name;
    /// <summary>Eine Fahrt laeuft (mit oder ohne Fahrgast).</summary>
    public bool Running => _t0 > 0f;
    /// <summary>Spieler-ID des Fahrgasts, 255 = keiner.</summary>
    public byte Rider => _t0 > 0f ? _rider : None;
    /// <summary>Abfahrts-Anleger der laufenden Fahrt (0 = A, 1 = B).</summary>
    public byte From => _from;
    /// <summary>Der lokale Spieler faehrt gerade mit.</summary>
    public bool LocalRiding => _local;
    /// <summary>Sekunden seit der Abfahrt (0 im Leerlauf) und Dauer einer Fahrt mit Fahrgast.</summary>
    public float Elapsed => _t0 > 0f ? Time.time - _t0 : 0f;
    public float RideSeconds => _length / _speed + 2f * Step;
    /// <summary>Fahrtanteil in Fahrtrichtung waehrend des Abschnitts ausserhalb der Karte (0..1), sonst -1.</summary>
    public float GapProgress { get; private set; } = -1f;
    /// <summary>Kabine mit dem Fahrgast (im Leerlauf die an Anleger A) und die zweite (nur Twin).</summary>
    public SpriteRenderer Car => _t0 > 0f ? CarFor(_from) : _car;
    public SpriteRenderer OtherCar => _style.Twin ? (Car == _car ? _car2 : _car) : null;
    public Vector2 PlatformA => _platA;
    public Vector2 PlatformB => _platB;

    // ------------------------------------------------------------------ Netz

    internal static void Receive(PlayerControl from, bool fromHost, MessageReader r)
    {
        byte sub = r.ReadByte(), id = r.ReadByte(), a = r.ReadByte(), b = r.ReadByte();
        if (id >= All.Count) return;
        var f = All[id];
        if (sub == SubReq && AmHost && from != null) f.HostRequest(from.PlayerId, a);
        else if (sub == SubStart && fromHost) f.Apply(a, b);
        else if (sub == SubSync && fromHost && f._t0 <= 0f && a <= 1) { f._at = a; f.PlaceIdle(); }
    }

    private void Request(byte station)
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null) return;
        if (AmHost) HostRequest(lp.PlayerId, station);
        else
        {
            byte id = _id;
            AtlasWorld.Send(OpFerry, w => { w.Write(SubReq); w.Write(id); w.Write(station); w.Write((byte)0); });
        }
    }

    private void HostRequest(byte pid, byte station)
    {
        PlayerControl pc = Player(pid);
        if (pc == null || pc.Data == null || pc.Data.IsDead || pc.Data.Disconnected || station > 1) return;
        if (_t0 > 0f || IsRiding(pid) || AtlasParkFun.IsBusy(pid)) return;
        // The host checks what the asking client only checked for itself (audit 04.10.): no ride in
        // a meeting or exile, from a vent, from the lookout, or from farther than the landing.
        if (MeetingHud.Instance != null || ExileController.Instance != null) return;
        if (pc.inVent || AtlasLookout.IsUp(pid)) return;
        if (Vector2.Distance(pc.GetTruePosition(), station == 0 ? _platA : _platB) > 2.5f) return;
        if (BlockedText() != null) return;
        bool board = _style.Twin || _at == station;
        byte rider = board ? pid : None, from = board ? station : (byte)(1 - station);
        Apply(rider, from);
        byte id = _id;
        AtlasWorld.Send(OpFerry, w => { w.Write(SubStart); w.Write(id); w.Write(rider); w.Write(from); });
    }

    private string BlockedText()
    {
        try { return _style.Blocked?.Invoke(); }
        catch { return null; }
    }

    private void Apply(byte rider, byte from)
    {
        if (_t0 > 0f) Finish();
        _rider = rider; _from = from; _t0 = Time.time; _remoteJumped = false;
        var lp = PlayerControl.LocalPlayer;
        float d = lp != null ? Vector2.Distance(lp.GetTruePosition(), from == 0 ? _platA : _platB) : 20f;
        AtlasWeatherFx.Sfx(_sound, Mathf.Lerp(0.45f, 0.05f, Mathf.Clamp01(d / 18f)));
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} {_name} {(rider == None ? "called (empty)" : $"ride for {rider}")} from {(from == 0 ? "A" : "B")}");
    }

    // ------------------------------------------------------------------ Ablauf

    private float Duration => _rider == None ? _length / _callSpeed : _length / _speed + 2f * Step;

    public static void TickAll(float dt)
    {
        bool meeting = MeetingHud.Instance != null || ExileController.Instance != null;
        foreach (var f in All)
        {
            try { f.Tick(meeting); }
            catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} {f._name} tick: {e.Message}"); }
        }
    }

    private static PlayerControl Player(byte pid)
    {
        if (pid == None) return null;
        foreach (var p in PlayerControl.AllPlayerControls) if (p != null && p.PlayerId == pid) return p;
        return null;
    }

    /// <summary>Kabine, die an diesem Anleger abfaehrt (Twin: A = erste, B = zweite; sonst die einzige).</summary>
    private SpriteRenderer CarFor(byte from) => _style.Twin && from == 1 ? _car2 : _car;

    private void Tick(bool meeting)
    {
        if (meeting && _t0 > 0f) { EndLocal(true); return; }
        float el = Time.time - _t0;
        if (_t0 > 0f && el > Duration) Finish();
        var lp = PlayerControl.LocalPlayer;
        if (_t0 > 0f)
        {
            float trackT = _length / (_rider == None ? _callSpeed : _speed);
            float k = _rider == None ? el / trackT : Mathf.Clamp01((el - Step) / trackT);
            float u = _from == 0 ? k : 1f - k;
            var car = CarFor(_from);
            var carPos = PlaceCar(car, u, out int seg, out float segT);
            if (_style.Twin) PlaceCar(car == _car ? _car2 : _car, 1f - u, out _, out _);
            GapProgress = seg == _style.GapSegment && k > 0f && k < 1f ? (_from == 0 ? segT : 1f - segT) : -1f;
            bool inGap = GapProgress >= 0f;
            if (_wasGap && !inGap) _gapLeft = Time.time;
            _wasGap = inGap;
            var pc = _rider != None ? Player(_rider) : null;
            if (pc != null && pc.Data != null && !pc.Data.IsDead)
            {
                AtlasFigure.SetCollide(pc, false);
                AtlasFigure.Pose(pc, Vector2.zero, _riderScale);
                if (pc == lp)
                {
                    _local = true;
                    lp.moveable = false;
                    var plat = _from == 0 ? _platA : _platB;
                    var dest = _from == 0 ? _platB : _platA;
                    Vector2 seat = carPos + _style.RiderOffset;
                    if (GapProgress >= 0f)
                    {
                        // ausserhalb der Karte: erst am Eingang der Luecke warten, ab der Haelfte am Ausgang
                        bool first = GapProgress < 0.5f;
                        var entry = _path[_from == 0 ? seg : seg + 1];
                        var exit = _path[_from == 0 ? seg + 1 : seg];
                        seat = (first ? entry : exit) + _style.RiderOffset;
                    }
                    Vector2 feet;
                    if (el < Step) feet = Vector2.Lerp(plat, seat, AtlasFigure.Smooth(el / Step));
                    else if (k < 1f) feet = seat;
                    else feet = Vector2.Lerp(seat, dest, AtlasFigure.Smooth(Mathf.Clamp01((el - Step - trackT) / Step)));
                    AtlasFigure.SetPos(lp, feet + new Vector2(0f, AtlasMuseumBuilder.FeetOffset()));
                }
                else if (inGap)
                {
                    // Fremder Fahrgast in der Luecke: sein Sprung zum Ausgang kommt als Uebertragung an und wuerde
                    // sonst ueber 30 m interpoliert (gut 1 s Rutschen, danach hinkt er der Kabine bis 1 m hinterher,
                    // Zwei-Client-Test 11.12.). Kurz nach dem Sprung des Fahrgasts (bei der Haelfte) hier lokal
                    // ans Ziel setzen; spaetere Pakete kommen schon vom Ausgang und passen dazu.
                    if (!_remoteJumped && GapProgress >= 0.7f)
                    {
                        _remoteJumped = true;
                        var exit = _path[_from == 0 ? seg + 1 : seg];
                        try { pc.NetTransform.SnapTo(exit + _style.RiderOffset + new Vector2(0f, AtlasMuseumBuilder.FeetOffset())); } catch { }
                    }
                }
                else if (el > Step && k < 1f && car != null && Time.time - _gapLeft > 0.8f)
                {
                    // Fremder Fahrgast: Kabine an seine uebertragene Position (nach dem Sprung ueber die Luecke haengt
                    // die Uebertragung kurz hinterher, dann gilt noch 0,8 s die eigene Uhr).
                    var f = pc.GetTruePosition() - _style.RiderOffset;
                    car.transform.position = new Vector3(f.x, f.y, AtlasMuseumBuilder.SortZ(f.y + 0.6f));
                }
            }
            else if (pc != null)
            {
                // Fahrgast unterwegs gestorben: Figur und Kollider zurueck, das Fahrzeug faehrt leer zu Ende.
                // Wie beim Riesenrad: ohne das blieb der eigene Geist bis zum naechsten Meeting eingefroren,
                // weil EndLocal die Bewegung nur Lebenden zurueckgibt.
                AtlasFigure.Pose(pc, Vector2.zero, 1f);
                AtlasFigure.SetCollide(pc, true);
                if (pc == lp && _local)
                {
                    _local = false;
                    if (MeetingHud.Instance == null) lp.moveable = true;
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} {_name}: rider died on the way, movement given back");
                }
            }
            // Zwillinge: am Bahnsteig sieht man, dass die Kabine unterwegs ist
            if (_style.Twin && lp != null && !_local)
                for (byte s = 0; s < 2; s++)
                    if (AtlasUse.CanReach(lp, s == 0 ? _platA : _platB, _style.UseRadius))
                    {
                        AtlasUse.Offer("WAIT", _icon, null, enabled: false);
                        break;
                    }
            return;
        }
        GapProgress = -1f;
        if (lp == null) return;
        for (byte s = 0; s < 2; s++)
        {
            if (!AtlasUse.CanReach(lp, s == 0 ? _platA : _platB, _style.UseRadius)) continue;
            byte station = s;
            string block = BlockedText();
            if (block != null) AtlasUse.Offer(block, _icon, null, enabled: false);
            else AtlasUse.Offer(_style.Twin || _at == s ? _style.RideLabel : "CALL", _icon, () => Request(station));
            break;
        }
    }

    private void PlaceIdle()
    {
        if (_style.Twin) { PlaceCar(_car, 0f, out _, out _); PlaceCar(_car2, 1f, out _, out _); }
        else PlaceCar(_car, _at, out _, out _);
    }

    /// <summary>Fahrzeug auf den Fahrweg setzen; u = 0 Anleger A, 1 Anleger B (Zeitachse: die Luecke zaehlt mit
    /// ihrer festen Dauer). Liefert den Punkt, den Abschnitt und den Anteil darin.</summary>
    private Vector2 PlaceCar(SpriteRenderer car, float u, out int seg, out float segT)
    {
        float want = Mathf.Clamp01(u) * _length;
        var p = _path[0];
        var d = _path[1] - _path[0];
        seg = 0; segT = 0f;
        for (int i = 1; i < _path.Length; i++)
        {
            float len = _virt[i - 1];
            if (want <= len || i == _path.Length - 1)
            {
                segT = len > 0f ? Mathf.Clamp01(want / len) : 0f;
                p = Vector2.Lerp(_path[i - 1], _path[i], segT);
                d = _path[i] - _path[i - 1];
                seg = i - 1;
                break;
            }
            want -= len;
        }
        if (car != null)
        {
            car.transform.position = new Vector3(p.x, p.y, AtlasMuseumBuilder.SortZ(p.y + 0.6f));
            if (!_style.Upright) car.transform.eulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            bool hidden = seg == _style.GapSegment && segT > 0f && segT < 1f;
            if (car.enabled == hidden) car.enabled = !hidden;
        }
        return p;
    }

    private void Finish()
    {
        _at = (byte)(1 - _from);
        EndLocal(false);
        PlaceIdle();
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} {_name} arrived at {(_at == 0 ? "A" : "B")}");
    }

    /// <summary>Fahrt beenden. abort = Meeting oder Rundenende (Fahrzeug sofort ans Ziel); teardown = Rundenende
    /// (keine Netznachricht mehr, nur die eigene Figur freigeben).</summary>
    private void EndLocal(bool abort, bool teardown = false)
    {
        var pc = _rider != None ? Player(_rider) : null;
        if (pc != null)
        {
            AtlasFigure.Pose(pc, Vector2.zero, 1f);
            AtlasFigure.SetCollide(pc, true);
            // Transform-driven travel must release both physics and the riding animation.
            AtlasFigure.StopBody(pc);
            if (pc.MyPhysics != null) pc.MyPhysics.ResetAnimState();
        }
        var lp = PlayerControl.LocalPlayer;
        if (_local && lp != null)
        {
            _local = false;
            if (!teardown)
            {
                // Auch beim Meeting an den Zielanleger: der Fahrgast stand sonst ueber dem Fels oder ausserhalb der Karte
                var dest = _from == 0 ? _platB : _platA;
                try { lp.NetTransform.RpcSnapTo(dest + new Vector2(0f, AtlasMuseumBuilder.FeetOffset())); } catch { }
                if (abort) AtlasPlugin.Logger.LogInfo($"{LogPrefix} {_name}: ride cut short, rider put on landing {(_from == 0 ? "B" : "A")}");
            }
            if (lp.Data != null && !lp.Data.IsDead && MeetingHud.Instance == null) lp.moveable = true;
        }
        if (abort && _t0 > 0f) { _at = (byte)(1 - _from); PlaceIdle(); }
        _rider = None;
        _t0 = -100f;
        GapProgress = -1f;
        _wasGap = false;
        _remoteJumped = false;
        _gapLeft = -100f;
    }

    // ------------------------------------------------------------------ Diagnose

    public void Diag(byte station, Action<Vector2> snap)
    {
        snap((station == 0 ? _platA : _platB) + new Vector2(0f, AtlasMuseumBuilder.FeetOffset()));
        Request(station);
    }

    public string DiagState() => $"{_name} {(_t0 > 0f ? "running" : "idle")} at {(_at == 0 ? "A" : "B")}";
}
