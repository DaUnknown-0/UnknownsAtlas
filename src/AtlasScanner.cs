// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasScanner - Spurenscanner im Vesper Museum.
//
// Ein Sicherheits-Torbogen steht in einem Durchgang nahe dem Foyer (eine Tuer ohne Laserschranke). Geht ein Spieler
// hindurch, prueft der Bogen "frische Spuren": hat dieser Spieler in den letzten 30 s jemanden getoetet, blinkt der
// Bogen 3 s rot und schrillt; sonst leuchtet er kurz gruen. Sehen kann das nur, wer den Bogen im Blick hat (Sicht-
// Material der Karte wie Laser und Moebel). Bei Lichtsabotage hat der Bogen keinen Strom und prueft nichts.
// Crew: Verdaechtige durch den Bogen schicken, Fluchtwege nach einem Kill beobachten. Impostor: den Bogen nach einem
// Kill meiden oder vorher das Licht sabotieren. Jeder Toetende zaehlt (auch Sheriff und neutrale Killer).
// Kein Netzcode: Toetungen (PlayerControl.MurderPlayer) und Positionen sind auf allen Clients gleich, jeder Client
// wertet selbst aus (wie die Laserschranken).
// Schalter: Host-Option 1731 "Museum Security Scanner" (Off/On, Standard Off); ohne TOR Config [MapExtras]
// MuseumScanner. Selbsttest: Umgebungsvariable ATLAS_PROTO_DIAG=scanner im Freeplay-Autotest (Fotos BepInEx/P13Shots).

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Unity.IL2CPP.Utils;
using HarmonyLib;
using UnityEngine;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasScanner
{
    private const string LogPrefix = "[Atlas/Scanner]";
    internal const int OptionId = 1731;
    private const int LayerObjects = 12;
    private static float Window = 30f;                                // so lange nach einem Kill gilt man als "frisch"
    private const float RedTime = 3f, GreenTime = 0.9f;

    private static bool Museum => AtlasMuseumBuilder.Active && AtlasMuseumBuilder.D.Key == "museum";

    // ------------------------------------------------------------------ Option (Host, ueber TOR synchron)

    internal static object Option { get; private set; }
    private static FieldInfo _selection;

    internal static void RegisterOption(Type co, Func<int, string, string[], object, bool, object> make)
    {
        _selection = co.GetField("selection", BindingFlags.Public | BindingFlags.Instance);
        Option = make(OptionId, "Museum Security Scanner", new[] { "Off", "On" }, null, true);
    }

    internal static bool Enabled
    {
        get
        {
            if (DiagWanted() && AtlasMapShot.AutotestRun) return true;
            try { if (Option != null && _selection != null) return (int)_selection.GetValue(Option) == 1; }
            catch { }
            return AtlasPlugin.CfgProtoScanner?.Value == true;
        }
    }

    // ------------------------------------------------------------------ Zustand

    private static readonly Dictionary<byte, float> KillAt = new();   // Spieler -> Zeitpunkt seines letzten Kills
    private static readonly Dictionary<byte, Vector2> LastPos = new();
    private static Transform _root;
    private static Vector2 _a, _b, _mid;
    private static string _label;
    private static SpriteRenderer _beam, _field, _lampA, _lampB;
    private static Color _shown;
    private static float _redUntil, _greenUntil, _nextBeep;
    internal static int Scans { get; private set; }
    internal static int Alarms { get; private set; }
    internal static string LastResult { get; private set; } = "none";
    internal static bool Built => _root != null;
    internal static Vector2 Mid => _mid;
    internal static Vector2 Normal { get { var t = (_b - _a).normalized; return new Vector2(-t.y, t.x); } }

    public static void Reset()
    {
        KillAt.Clear(); LastPos.Clear();
        _shown = default;
        _root = null; _beam = _field = _lampA = _lampB = null;
        _redUntil = _greenUntil = _nextBeep = 0f;
        Scans = Alarms = 0; LastResult = "none";
    }

    /// <summary>Nach dem Kartenbau (AtlasWorld.OnBuilt): Bogen an der laserfreien Tuer bauen, die dem Foyer am naechsten liegt.</summary>
    public static void Build(Transform worldRoot)
    {
        Reset();
        // AtlasMuseumBuilder.Active ist beim OnBuilt noch false: auf den Kartenschluessel pruefen
        if (AtlasMuseumBuilder.D?.Key != "museum" || !Enabled) return;
        var D = AtlasMuseumBuilder.D;
        var slots = new List<(AtlasMuseumLayout.DoorSlot S, bool V)>();
        foreach (var s in D.VerticalDoors) slots.Add((s, true));
        foreach (var s in D.HorizontalDoors) slots.Add((s, false));
        if (!AtlasMuseumBuilder.RoomCenters.TryGetValue(SystemTypes.Cafeteria, out var foyer)) foyer = Vector2.zero;
        int best = -1; float bd = float.MaxValue;
        for (int i = 1; i < slots.Count; i += 2)                         // gerade Indizes tragen Laserschranken
        {
            float d = Vector2.Distance(slots[i].S.Center, foyer);
            if (d < bd) { bd = d; best = i; }
        }
        if (best < 0) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} no door slot"); return; }
        var (slot, v) = slots[best];
        var half = v ? new Vector2(0f, slot.Length / 2f) : new Vector2(slot.Length / 2f, 0f);
        _a = slot.Center - half; _b = slot.Center + half; _mid = slot.Center;
        _label = slot.Label;

        var go = new GameObject("Atlas_Scanner") { layer = LayerObjects };
        go.transform.SetParent(worldRoot, false);
        var ls = worldRoot.lossyScale;
        go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);   // Meter sind Meter
        go.transform.position = Vector3.zero;
        _root = go.transform;

        // Strahl: duenne Lichtflaeche quer durch den Durchgang, knapp ueber dem Boden (wie die Laserschranken)
        _beam = Spr("Beam", White, new Vector3(_mid.x, _mid.y, 8.4f));
        float len = Vector2.Distance(_a, _b);
        _beam.transform.localScale = v ? new Vector3(0.22f, len, 1f) : new Vector3(len, 0.22f, 1f);
        // Scanfeld: schwach leuchtende Bodenflaeche beidseits des Strahls, damit man den Bogen auch aus der Seitenansicht erkennt
        _field = Spr("Field", White, new Vector3(_mid.x, _mid.y, 8.45f));
        _field.transform.localScale = v ? new Vector3(1.1f, len, 1f) : new Vector3(len, 1.1f, 1f);
        // Pfosten an beiden Enden, Fuss auf dem Boden; Tiefe nach Standlinie wie Spieler
        Spr("PostA", PostSprite, new Vector3(_a.x, _a.y, _a.y / 1000f - 0.01f));
        Spr("PostB", PostSprite, new Vector3(_b.x, _b.y, _b.y / 1000f - 0.01f));
        _lampA = Spr("LampA", LampSprite, new Vector3(_a.x, _a.y + 1.25f, _a.y / 1000f - 0.02f));
        _lampB = Spr("LampB", LampSprite, new Vector3(_b.x, _b.y + 1.25f, _b.y / 1000f - 0.02f));
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} ready at door '{_label}' ({_mid.x:F1}|{_mid.y:F1}), {(v ? "vertical" : "horizontal")}, {len:F1} m, {bd:F1} m from the foyer");
    }

    private static SpriteRenderer Spr(string name, Sprite s, Vector3 at)
    {
        var go = new GameObject($"Atlas_Scanner_{name}") { layer = LayerObjects };
        go.transform.SetParent(_root, false);
        go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        AtlasMuseumBuilder.Mask(sr);                                      // nur in Sichtweite
        return sr;
    }

    // ------------------------------------------------------------------ Toetungen mitschreiben (alle Clients)

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
    internal static void PlayerControl_MurderPlayer_Postfix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        try
        {
            if (__instance == null || target == null || __instance == target || target.Data == null || !target.Data.IsDead) return;
            RecordKill(__instance.PlayerId);
        }
        catch { }
    }

    internal static void RecordKill(byte killer) => KillAt[killer] = Time.time;

    internal static bool Fresh(byte id) => KillAt.TryGetValue(id, out var t) && Time.time - t < Window;

    // ------------------------------------------------------------------ Takt

    public static void Tick(float dt)
    {
        if (!Museum || !Fast.Alive(_root)) return;
        float now = AtlasFrame.Now;
        bool power = !AtlasFrame.LightsOut;
        bool meeting = AtlasFrame.Meeting;
        var players = AtlasFrame.Players;
        int n = AtlasFrame.PlayerCount;
        for (int i = 0; i < n; i++)
        {
            ref var pl = ref players[i];
            if (pl.Dead || pl.InVent) { LastPos.Remove(pl.Id); continue; }
            var p = pl.Pos;
            if (LastPos.TryGetValue(pl.Id, out var prev))
            {
                if (prev.x == p.x && prev.y == p.y) continue;
                if (!meeting && power && Fast.Within(prev, p, 3f) && Fast.Cross(prev, p, _a, _b)) Scan(pl.Pc, now);
            }
            LastPos[pl.Id] = p;
        }
        // Anzeige: aus (kein Strom), Ruhe (blau), gruen, rot blinkend
        Color c;
        if (!power) { c = Fast.Rgba(0.1f, 0.1f, 0.12f, 0.35f); _redUntil = _greenUntil = 0f; }
        else if (now < _redUntil)
        {
            bool on = CalmEffects.On || Mathf.Repeat(now * 6f, 1f) < 0.55f;
            c = on ? Fast.Rgba(1f, 0.12f, 0.1f, 0.95f) : Fast.Rgba(0.45f, 0.05f, 0.05f, 0.6f);
            if (now >= _nextBeep && Visible()) { AtlasWeatherFx.Sfx("zap", 0.3f); _nextBeep = now + 0.5f; }
        }
        else if (now < _greenUntil) c = Fast.Rgba(0.25f, 1f, 0.35f, 0.9f);
        else c = Fast.Rgba(0.35f, 0.75f, 1f, 0.35f + 0.08f * Mathf.Sin(now * 2.5f));
        if (Mathf.Abs(c.a - _shown.a) < 0.004f && c.r == _shown.r && c.g == _shown.g && c.b == _shown.b) return;   // nichts Sichtbares neu
        _shown = c;
        if (_beam != null) _beam.color = c;
        if (_field != null) _field.color = Fast.Rgba(c.r, c.g, c.b, c.a * 0.3f);
        var lamp = Fast.Rgba(c.r, c.g, c.b, 1f);
        if (_lampA != null) _lampA.color = lamp;
        if (_lampB != null) _lampB.color = lamp;
    }

    private static void Scan(PlayerControl pc, float now)
    {
        Scans++;
        bool fresh = Fresh(pc.PlayerId);
        LastResult = fresh ? "red" : "green";
        if (fresh) { Alarms++; _redUntil = now + RedTime; _nextBeep = now; }
        else if (now >= _redUntil)
        {
            _greenUntil = now + GreenTime;
            if (Visible()) AtlasWeatherFx.Sfx("ding", 0.12f);
        }
        RoundLog.Info(AtlasPlugin.Logger, $"{LogPrefix} scan {pc.PlayerId}: {LastResult}");   // geheim bis zum Rundenende
    }

    /// <summary>Bogen in der Sicht des lokalen Spielers (gleiche Regel wie die Laserschranken)?</summary>
    private static bool Visible()
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null || lp.Data == null) return false;
        if (lp.Data.IsDead) return true;
        var me = lp.GetTruePosition();
        float r;
        try { r = ShipStatus.Instance != null ? ShipStatus.Instance.CalculateLightRadius(lp.Data) : 3f; } catch { r = 3f; }
        foreach (var p in new[] { _a, _mid, _b })
        {
            if (Fast.Dist(me, p) > r) continue;
            if (!PhysicsHelpers.AnythingBetween(me, p, Constants.ShadowMask, false)) return true;
        }
        return false;
    }

    internal static string DiagState() =>
        $"scanner built {Built}, scans {Scans}, alarms {Alarms}, last {LastResult}, power {!AtlasWorld.LightsOut()}";

    // ------------------------------------------------------------------ Selbsttest (ATLAS_PROTO_DIAG=scanner)

    private static bool _diagStarted;

    internal static bool DiagWanted()
    {
        try { return Environment.GetEnvironmentVariable("ATLAS_PROTO_DIAG") == "scanner"; } catch { return false; }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void HudManager_Update_Postfix(HudManager __instance)
    {
        if (_diagStarted || !Museum || !AtlasMapShot.AutotestRun || !DiagWanted()) return;
        _diagStarted = true;
        __instance.StartCoroutine(Diag());
    }

    private static IEnumerator Diag()
    {
        var log = AtlasPlugin.Logger;
        string dir = Path.Combine(BepInEx.Paths.BepInExRootPath, "P13Shots");
        try { Directory.CreateDirectory(dir); } catch { }
        yield return new WaitForSeconds(10f);
        try { if (Minigame.Instance != null) Minigame.Instance.ForceClose(); } catch { }
        log.LogInfo($"{LogPrefix} diag: start, {DiagState()}");
        if (!Built) { log.LogInfo($"{LogPrefix} diag: FAIL scanner not built"); log.LogInfo($"{LogPrefix} protodiag: all done"); yield break; }
        var lp = PlayerControl.LocalPlayer;
        PlayerControl dummy = null;
        foreach (var pc in PlayerControl.AllPlayerControls)
        {
            if (pc == null || pc == lp) continue;
            if (dummy == null && pc.Data != null && !pc.Data.IsDead) dummy = pc;
            try { pc.NetTransform.SnapTo(Fast.V2(-200f, -200f)); } catch { }
        }
        var n = Normal;
        Vector2 sideA = _mid - n * 1.2f, sideB = _mid + n * 1.2f;
        IEnumerator Walk(Vector2 from, Vector2 to)
        {
            lp.NetTransform.RpcSnapTo(from);
            yield return new WaitForSeconds(0.4f);
            lp.NetTransform.RpcSnapTo(to);
            yield return new WaitForSeconds(0.25f);
        }

        // 1: Ruhe, Bogen blau
        lp.NetTransform.RpcSnapTo(_mid - n * 2.2f);
        yield return new WaitForSeconds(1.5f);
        log.LogInfo($"{LogPrefix} diag: {(Scans == 0 ? "OK" : "FAIL")} 1: idle arch, nobody scanned ({DiagState()})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "scanner_1_idle.png"));
        yield return new WaitForSeconds(0.4f);

        // 2: sauber hindurch: gruen
        yield return Walk(sideA, sideB);
        bool ok2 = Scans == 1 && LastResult == "green" && Alarms == 0;
        log.LogInfo($"{LogPrefix} diag: {(ok2 ? "OK" : "FAIL")} 2: a clean walk-through shows green ({DiagState()})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "scanner_2_green.png"));
        yield return new WaitForSeconds(1.2f);

        // 3: echter Kill (MurderPlayer auf einem Freeplay-Dummy neben dem Bogen), dann hindurch: rot
        bool killed = false;
        if (dummy != null)
        {
            try
            {
                dummy.NetTransform.SnapTo(sideB + Fast.V2(0.9f, 0.3f));
                lp.MurderPlayer(dummy, MurderResultFlags.Succeeded);
                killed = dummy.Data != null && dummy.Data.IsDead;
            }
            catch (Exception e) { log.LogInfo($"{LogPrefix} diag: murder threw {e.Message}"); }
        }
        yield return new WaitForSeconds(1.5f);
        bool recorded = Fresh(lp.PlayerId);
        log.LogInfo($"{LogPrefix} diag: {(killed && recorded ? "OK" : "FAIL")} 3a: the kill was noticed (dummy dead {killed}, fresh {recorded})");
        if (!recorded) RecordKill(lp.PlayerId);                          // Rest des Tests trotzdem laufen lassen
        try { if (Minigame.Instance != null) Minigame.Instance.ForceClose(); } catch { }
        yield return Walk(sideB, sideA);
        bool ok3 = LastResult == "red" && Alarms == 1;
        log.LogInfo($"{LogPrefix} diag: {(ok3 ? "OK" : "FAIL")} 3b: walking through right after a kill shows red ({DiagState()})");
        yield return new WaitForSeconds(0.1f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "scanner_3_red.png"));
        yield return new WaitForSeconds(RedTime);

        // 4: Lichtsabotage: kein Strom, keine Pruefung
        SwitchSystem sw = null;
        byte saved = 0;
        try { sw = ShipStatus.Instance.Systems[SystemTypes.Electrical].TryCast<SwitchSystem>(); saved = sw.ActualSwitches; sw.ActualSwitches = (byte)(sw.ExpectedSwitches ^ 0x1F); } catch { }
        yield return new WaitForSeconds(1.5f);
        int alarms4 = Alarms, scans4 = Scans;
        yield return Walk(sideA, sideB);
        bool ok4 = sw != null && AtlasWorld.LightsOut() && Scans == scans4 && Alarms == alarms4;
        log.LogInfo($"{LogPrefix} diag: {(ok4 ? "OK" : "FAIL")} 4: during a lights sabotage the arch is dead ({DiagState()})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "scanner_4_lightsout.png"));
        yield return new WaitForSeconds(0.4f);
        try { if (sw != null) sw.ActualSwitches = sw.ExpectedSwitches; } catch { }
        yield return new WaitForSeconds(2.5f);

        // 5: nach Ablauf des Fensters wieder gruen (Fenster fuer den Test verkuerzt)
        Window = 0.5f;
        yield return new WaitForSeconds(0.6f);
        yield return Walk(sideB, sideA);
        bool ok5 = LastResult == "green";
        log.LogInfo($"{LogPrefix} diag: {(ok5 ? "OK" : "FAIL")} 5: after the window the same player is clean again ({DiagState()})");
        Window = 30f;
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "scanner_5_green_again.png"));
        yield return new WaitForSeconds(0.5f);

        // 6: Geister und Spieler im Vent loesen nichts aus
        int scans6 = Scans;
        lp.Data.IsDead = true;
        yield return Walk(sideA, sideB);
        lp.Data.IsDead = false;
        log.LogInfo($"{LogPrefix} diag: {(Scans == scans6 ? "OK" : "FAIL")} 6: a ghost passes unscanned ({DiagState()})");
        yield return new WaitForSeconds(0.5f);
        log.LogInfo($"{LogPrefix} protodiag: all done");
    }

    // ------------------------------------------------------------------ prozedurale Grafik

    private static Sprite _white, _post, _lamp;
    private static Sprite White => _white ??= Make(4, 4, (x, y) => new Color32(255, 255, 255, 255), new Vector2(0.5f, 0.5f), 4f);
    private static Sprite PostSprite => _post ??= Make(24, 120, PostPixel, new Vector2(0.5f, 0.04f), 80f);
    private static Sprite LampSprite => _lamp ??= Make(20, 20, LampPixel, new Vector2(0.5f, 0.5f), 80f);

    // Pfosten: gebuerstetes Metall mit dunklem Umriss, Fussplatte, Kopfstueck (Lampe sitzt darauf)
    private static Color32 PostPixel(int x, int y)
    {
        bool foot = y < 8 && x >= 1 && x <= 22;
        bool pole = x >= 6 && x <= 17 && y >= 6 && y <= 108;
        bool head = x >= 3 && x <= 20 && y >= 96 && y <= 112;
        bool inner = (foot && x >= 2 && x <= 21 && y >= 1 && y <= 6) || (pole && x >= 7 && x <= 16) || (head && x >= 4 && x <= 19 && y >= 97 && y <= 111);
        if (!(foot || pole || head)) return Fast.C32(0, 0, 0, 0);
        if (!inner) return Fast.C32(28, 30, 38, 255);
        float shade = 0.55f + 0.45f * Mathf.Sin((x - 4) / 16f * Mathf.PI);
        if (head) return Fast.C32((byte)(70 * shade + 40), (byte)(78 * shade + 40), (byte)(96 * shade + 45), 255);
        return Fast.C32((byte)(120 * shade + 60), (byte)(128 * shade + 60), (byte)(140 * shade + 65), 255);
    }

    // Lampe: weisser Kreis mit weichem Rand (wird eingefaerbt)
    private static Color32 LampPixel(int x, int y)
    {
        float d = Fast.Dist(Fast.V2(x + 0.5f, y + 0.5f), Fast.V2(10f, 10f));
        if (d > 9.5f) return Fast.C32(0, 0, 0, 0);
        if (d > 7.5f) return Fast.C32(30, 30, 36, 255);
        byte v = (byte)Mathf.Lerp(255f, 190f, d / 7.5f);
        return Fast.C32(v, v, v, 255);
    }

    private static Sprite Make(int w, int h, Func<int, int, Color32> f, Vector2 pivot, float ppu)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f(x, y);
        Fast.Pixels(tex, px);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu);
        s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        return s;
    }
}
