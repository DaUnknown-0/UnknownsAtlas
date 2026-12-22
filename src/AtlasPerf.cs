// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasPerf - Grundlagen fuer billige Takte.
//
// In einem Il2CppInterop-Build ist JEDER Aufruf von UnityEngine.Mathf, jeder Konstruktor, Operator und jede
// Eigenschaft von Vector2/Vector3/Color, Time.time und Unitys "obj != null" ein il2cpp_runtime_invoke; jeder mit
// Rueckgabewert laesst ausserdem ein geboxtes Objekt im Il2Cpp-Heap liegen, und der schrumpft nie.
//
//   Mathf       gleichnamige Klasse in reinem .NET. Ein Typ des eigenen Namensraums gewinnt gegen den aus
//               "using UnityEngine", darum benutzt die ganze Mod sie, ohne dass sich Aufrufe aendern. Formeln und
//               Rundung sind die von Unity.
//   Fast        Vektoren und Farben ueber Felder statt Konstruktor/Operator, Lebend-Pruefung ohne Engine-Aufruf.
//   AtlasFrame  was viele Takte im selben Frame wissen wollen (Zeit, Meeting, eigener Spieler, alle Spieler mit
//               Position), genau einmal je Frame abgefragt.

using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace UnknownsAtlas;

internal static class Mathf
{
    public const float PI = (float)Math.PI;
    public const float Deg2Rad = (float)Math.PI / 180f;
    public const float Rad2Deg = 57.29578f;
    public const float Infinity = float.PositiveInfinity;
    public const float NegativeInfinity = float.NegativeInfinity;
    private const MethodImplOptions Inline = MethodImplOptions.AggressiveInlining;

    public static float Sin(float f) => (float)Math.Sin(f);
    public static float Cos(float f) => (float)Math.Cos(f);
    public static float Tan(float f) => (float)Math.Tan(f);
    public static float Asin(float f) => (float)Math.Asin(f);
    public static float Acos(float f) => (float)Math.Acos(f);
    public static float Atan(float f) => (float)Math.Atan(f);
    public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
    public static float Sqrt(float f) => (float)Math.Sqrt(f);
    public static float Pow(float f, float p) => (float)Math.Pow(f, p);
    public static float Exp(float p) => (float)Math.Exp(p);
    public static float Log(float f) => (float)Math.Log(f);
    public static float Log(float f, float p) => (float)Math.Log(f, p);
    public static float Log10(float f) => (float)Math.Log10(f);
    public static float Ceil(float f) => (float)Math.Ceiling(f);
    public static float Floor(float f) => (float)Math.Floor(f);
    public static float Round(float f) => (float)Math.Round(f);
    public static int CeilToInt(float f) => (int)Math.Ceiling(f);
    public static int FloorToInt(float f) => (int)Math.Floor(f);
    public static int RoundToInt(float f) => (int)Math.Round(f);

    [MethodImpl(Inline)] public static float Abs(float f) => Math.Abs(f);
    [MethodImpl(Inline)] public static int Abs(int v) => Math.Abs(v);
    [MethodImpl(Inline)] public static float Min(float a, float b) => a < b ? a : b;
    [MethodImpl(Inline)] public static int Min(int a, int b) => a < b ? a : b;
    [MethodImpl(Inline)] public static float Max(float a, float b) => a > b ? a : b;
    [MethodImpl(Inline)] public static int Max(int a, int b) => a > b ? a : b;
    [MethodImpl(Inline)] public static float Sign(float f) => f >= 0f ? 1f : -1f;
    [MethodImpl(Inline)] public static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    [MethodImpl(Inline)] public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    [MethodImpl(Inline)] public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

    public static float Min(params float[] v)
    {
        if (v.Length == 0) return 0f;
        float m = v[0];
        for (int i = 1; i < v.Length; i++) if (v[i] < m) m = v[i];
        return m;
    }

    public static float Max(params float[] v)
    {
        if (v.Length == 0) return 0f;
        float m = v[0];
        for (int i = 1; i < v.Length; i++) if (v[i] > m) m = v[i];
        return m;
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
    public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
    public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;

    public static float SmoothStep(float from, float to, float t)
    {
        t = Clamp01(t);
        t = -2f * t * t * t + 3f * t * t;
        return to * t + from * (1f - t);
    }

    public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0f, length);

    public static float PingPong(float t, float length)
    {
        t = Repeat(t, length * 2f);
        return length - Abs(t - length);
    }

    public static float DeltaAngle(float current, float target)
    {
        float d = Repeat(target - current, 360f);
        return d > 180f ? d - 360f : d;
    }

    public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);

    public static float MoveTowards(float current, float target, float maxDelta) =>
        Abs(target - current) <= maxDelta ? target : current + Sign(target - current) * maxDelta;

    public static float MoveTowardsAngle(float current, float target, float maxDelta)
    {
        float d = DeltaAngle(current, target);
        return -maxDelta < d && d < maxDelta ? target : MoveTowards(current, current + d, maxDelta);
    }

    public static bool Approximately(float a, float b) =>
        Abs(b - a) < Max(1e-6f * Max(Abs(a), Abs(b)), float.Epsilon * 8f);

    /// <summary>Rauschen lebt in der Engine; Schleifen, die jeden Frame rauschen, nehmen Fast.Noise.</summary>
    public static float PerlinNoise(float x, float y) => UnityEngine.Mathf.PerlinNoise(x, y);
}

internal static class Fast
{
    private const MethodImplOptions Inline = MethodImplOptions.AggressiveInlining;

    /// <summary>Unitys "o != null" ohne Engine-Aufruf: Wrapper da und das native Objekt nicht zerstoert.</summary>
    [MethodImpl(Inline)]
    public static bool Alive(UnityEngine.Object o) => !ReferenceEquals(o, null) && o.m_CachedPtr != IntPtr.Zero;

    [MethodImpl(Inline)] public static Vector2 V2(float x, float y) => new Vector2 { x = x, y = y };
    [MethodImpl(Inline)] public static Vector3 V3(float x, float y, float z) => new Vector3 { x = x, y = y, z = z };
    [MethodImpl(Inline)] public static Vector3 V3(float x, float y) => new Vector3 { x = x, y = y };
    [MethodImpl(Inline)] public static Vector3 V3(Vector2 p, float z) => new Vector3 { x = p.x, y = p.y, z = z };
    [MethodImpl(Inline)] public static Vector2 To2(Vector3 p) => new Vector2 { x = p.x, y = p.y };
    [MethodImpl(Inline)] public static Color Rgba(float r, float g, float b, float a = 1f) => new Color { r = r, g = g, b = b, a = a };
    public static Vector2 Zero2 { [MethodImpl(Inline)] get => default; }
    public static Vector3 Zero3 { [MethodImpl(Inline)] get => default; }
    public static Vector3 One3 { [MethodImpl(Inline)] get => new Vector3 { x = 1f, y = 1f, z = 1f }; }
    public static Color White { [MethodImpl(Inline)] get => new Color { r = 1f, g = 1f, b = 1f, a = 1f }; }
    public static Color Clear { [MethodImpl(Inline)] get => default; }
    [MethodImpl(Inline)] public static Color Fade(Color c, float a) { c.a = a; return c; }
    /// <summary>Wie new Color32(r, g, b, a), ohne den Interop-Aufruf je Pixel.</summary>
    [MethodImpl(Inline)] public static Color32 C32(byte r, byte g, byte b, byte a) => new Color32 { r = r, g = g, b = b, a = a };

    /// <summary>Wie SetPixels32, ohne Kopie des ganzen Bilds auf den Il2Cpp-Heap (der nie schrumpft): die Bytes gehen
    /// direkt in die Textur. Nur fuer RGBA32 ohne Mipmaps, alles andere nimmt den normalen Weg.</summary>
    public static void Pixels(Texture2D tex, Color32[] px)
    {
        if (tex.format != TextureFormat.RGBA32 || tex.mipmapCount != 1 || px.Length != tex.width * tex.height) { tex.SetPixels32(px); return; }
        var pin = System.Runtime.InteropServices.GCHandle.Alloc(px, System.Runtime.InteropServices.GCHandleType.Pinned);
        try { tex.LoadRawTextureData(pin.AddrOfPinnedObject(), px.Length * 4); }
        finally { pin.Free(); }
    }

    [MethodImpl(Inline)]
    public static Quaternion RotZ(float deg)
    {
        // wie Quaternion.Euler(0, 0, deg)
        float h = deg * (MathF.PI / 360f);
        return new Quaternion { z = MathF.Sin(h), w = MathF.Cos(h) };
    }

    public static float Sq(Vector2 a, Vector2 b)
    {
        float x = a.x - b.x, y = a.y - b.y;
        return x * x + y * y;
    }

    [MethodImpl(Inline)] public static float Dist(Vector2 a, Vector2 b) => (float)Math.Sqrt(Sq(a, b));

    /// <summary>Naeher als r (wie Vector2.Distance(a, b) kleiner r)?</summary>
    [MethodImpl(Inline)] public static bool Within(Vector2 a, Vector2 b, float r) => r > 0f && Sq(a, b) < r * r;

    /// <summary>Kreuzen sich die Strecken p1-p2 und a-b?</summary>
    public static bool Cross(Vector2 p1, Vector2 p2, Vector2 a, Vector2 b) =>
        Side(a, b, p1) * Side(a, b, p2) < 0f && Side(p1, p2, a) * Side(p1, p2, b) < 0f;

    [MethodImpl(Inline)]
    private static float Side(Vector2 u, Vector2 v, Vector2 w) => (v.x - u.x) * (w.y - u.y) - (v.y - u.y) * (w.x - u.x);

    // ------------------------------------------------------------------ Rauschen (Perlin, verbesserte Fassung)

    private static readonly byte[] Perm = BuildPerm();

    private static byte[] BuildPerm()
    {
        byte[] p =
        {
            151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,8,99,37,240,21,10,23,190,6,148,
            247,120,234,75,0,26,197,62,94,252,219,203,117,35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,171,168,68,175,
            74,165,71,134,139,48,27,166,77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,55,46,245,40,244,102,143,54,
            65,25,63,161,1,216,80,73,209,76,132,187,208,89,18,169,200,196,135,130,116,188,159,86,164,100,109,198,173,186,3,64,
            52,217,226,250,124,123,5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,189,28,42,223,183,170,213,
            119,248,152,2,44,154,163,70,221,153,101,155,167,43,172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,
            218,246,97,228,251,34,242,193,238,210,144,12,191,179,162,241,81,51,145,235,249,14,239,107,49,192,214,31,181,199,106,157,
            184,84,204,176,115,121,50,45,127,4,150,254,138,236,205,93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180,
        };
        var d = new byte[514];
        for (int i = 0; i < d.Length; i++) d[i] = p[i & 255];
        return d;
    }

    private static float Grad(int hash, float x, float y)
    {
        int h = hash & 15;
        float u = h < 8 ? x : y, v = h < 4 ? y : h == 12 || h == 14 ? x : 0f;
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }

    /// <summary>Perlin-Rauschen 0..1 wie Mathf.PerlinNoise, ohne den Weg in die Engine (fuer Schwebe-Bewegungen).</summary>
    public static float Noise(float x, float y)
    {
        x = Math.Abs(x); y = Math.Abs(y);
        int xi = (int)x, yi = (int)y;
        x -= xi; y -= yi; xi &= 255; yi &= 255;
        float u = x * x * x * (x * (x * 6f - 15f) + 10f), v = y * y * y * (y * (y * 6f - 15f) + 10f);
        int a = Perm[xi] + yi, b = Perm[xi + 1] + yi;
        int aa = Perm[a & 255], ab = Perm[(a + 1) & 255], ba = Perm[b & 255], bb = Perm[(b + 1) & 255];
        float g0 = Grad(Perm[aa], x, y), g1 = Grad(Perm[ba], x - 1f, y);
        float g2 = Grad(Perm[ab], x, y - 1f), g3 = Grad(Perm[bb], x - 1f, y - 1f);
        float l0 = g0 + u * (g1 - g0), l1 = g2 + u * (g3 - g2);
        return (l0 + v * (l1 - l0) + 0.69f) / 1.483f;
    }
}

/// <summary>Schnappschuss eines Frames fuer alle Takte, die an HudManager.Update haengen. Begin laeuft als erster
/// Postfix; alles ausser der Zeit wird erst bei der ersten Frage im Frame geholt.</summary>
[HarmonyPatch]
internal static class AtlasFrame
{
    internal struct Pl
    {
        public PlayerControl Pc;
        public byte Id;
        public Vector2 Pos;              // GetTruePosition
        public bool Dead, InVent, Me;    // Dead auch, solange Data fehlt
    }

    private static int _stamp;
    internal static int Stamp => _stamp;
    private static int _meetingAt = -1, _meAt = -1, _playersAt = -1, _criticalAt = -1, _lightsAt = -1;
    private static bool _meeting, _critical, _lights;

    /// <summary>Time.time und Time.deltaTime dieses Frames.</summary>
    internal static float Now { get; private set; }
    internal static float Dt { get; private set; }

    [HarmonyPostfix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void Begin()
    {
        _stamp++;
        Now = Time.time;
        Dt = Time.deltaTime;
    }

    /// <summary>Meeting oder Rauswurf-Bildschirm offen.</summary>
    internal static bool Meeting
    {
        get
        {
            if (_meetingAt != _stamp)
            {
                _meetingAt = _stamp;
                _meeting = Fast.Alive(MeetingHud.Instance) || Fast.Alive(ExileController.Instance);
            }
            return _meeting;
        }
    }

    // ------------------------------------------------------------------ eigener Spieler

    private static PlayerControl _me;
    private static Vector2 _mePos;
    private static bool _meDead;

    private static void ReadMe()
    {
        if (_meAt == _stamp) return;
        _meAt = _stamp;
        var lp = PlayerControl.LocalPlayer;
        _me = Fast.Alive(lp) ? lp : null;
        if (_me == null) { _meDead = true; return; }
        _mePos = _me.GetTruePosition();
        var d = _me.Data;
        _meDead = d == null || d.IsDead;
    }

    /// <summary>Lokaler Spieler oder echtes null.</summary>
    internal static PlayerControl Me { get { ReadMe(); return _me; } }
    /// <summary>Ist das der eigene Spieler? Nur ein Zeigervergleich, fuer Patches auf FixedUpdate.</summary>
    internal static bool IsMe(PlayerControl pc)
    {
        ReadMe();
        return !ReferenceEquals(_me, null) && !ReferenceEquals(pc, null) && pc.Pointer == _me.Pointer;
    }
    internal static Vector2 MePos { get { ReadMe(); return _mePos; } }
    /// <summary>Tot, oder noch keine Spielerdaten.</summary>
    internal static bool MeDead { get { ReadMe(); return _meDead; } }

    // ------------------------------------------------------------------ alle Spieler

    private static Pl[] _players = new Pl[16];
    private static int _count;

    /// <summary>Alle lebenden Wrapper aus AllPlayerControls; gueltig sind die ersten PlayerCount Eintraege.</summary>
    internal static Pl[] Players { get { ReadPlayers(); return _players; } }
    internal static int PlayerCount { get { ReadPlayers(); return _count; } }

    private static void ReadPlayers()
    {
        if (_playersAt == _stamp) return;
        _playersAt = _stamp;
        _count = 0;
        var me = Me;
        foreach (var pc in PlayerControl.AllPlayerControls)
        {
            if (!Fast.Alive(pc)) continue;
            if (_count == _players.Length) Array.Resize(ref _players, _count * 2);
            var d = pc.Data;
            ref var p = ref _players[_count++];
            p.Pc = pc;
            p.Id = pc.PlayerId;
            p.Me = !ReferenceEquals(me, null) && pc.Pointer == me.Pointer;
            p.Pos = p.Me ? _mePos : pc.GetTruePosition();
            p.Dead = d == null || d.IsDead;
            p.InVent = pc.inVent;
        }
        for (int i = _count; i < _players.Length && !ReferenceEquals(_players[i].Pc, null); i++) _players[i] = default;
    }

    // ------------------------------------------------------------------ Station erreichbar?

    private static int _freeAt = -1, _hostAt = -1;
    private static bool _free, _host;

    /// <summary>true nur waehrend der Atlas-Takte (AtlasWorld): dann ist der Schnappschuss von diesem Frame. Klicks und
    /// Koroutinen laufen zu anderen Zeiten und fragen das Spiel direkt.</summary>
    internal static bool InTick;

    /// <summary>Eigener Spieler lebt, ist frei beweglich, nichts offen (AtlasUse.CanReach ohne den Abstand).</summary>
    internal static bool MeFree
    {
        get
        {
            if (_freeAt != _stamp)
            {
                _freeAt = _stamp;
                _free = !Meeting && !MeDead && !_me.inVent && _me.CanMove && !Fast.Alive(Minigame.Instance);
            }
            return _free;
        }
    }

    internal static bool AmHost
    {
        get
        {
            if (_hostAt != _stamp)
            {
                _hostAt = _stamp;
                var c = AmongUsClient.Instance;
                _host = Fast.Alive(c) && c.AmHost;
            }
            return _host;
        }
    }

    // ------------------------------------------------------------------ Sabotagen

    /// <summary>AtlasWorld.CriticalActive, einmal je Frame.</summary>
    internal static bool Critical
    {
        get
        {
            if (_criticalAt != _stamp) { _criticalAt = _stamp; _critical = AtlasWorld.CriticalActive(); }
            return _critical;
        }
    }

    /// <summary>AtlasWorld.LightsOut, einmal je Frame.</summary>
    internal static bool LightsOut
    {
        get
        {
            if (_lightsAt != _stamp) { _lightsAt = _stamp; _lights = AtlasWorld.LightsOut(); }
            return _lights;
        }
    }

    /// <summary>Rundenende: keine Spieler der alten Szene festhalten.</summary>
    internal static void Reset()
    {
        _me = null; _count = 0;
        Array.Clear(_players, 0, _players.Length);
        _meetingAt = _meAt = _playersAt = _criticalAt = _lightsAt = _freeAt = _hostAt = -1;
        InTick = false;
        SabKit.Forget();
    }
}
