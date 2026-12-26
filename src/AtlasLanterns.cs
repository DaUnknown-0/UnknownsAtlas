// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasLanterns - Wegelaternen auf der Forest Station.
//
// An einigen Waldwegen stehen Oellaternen, zu Rundenbeginn aus. Jeder Spieler kann eine Laterne per Use-Knopf
// anzuenden (LIGHT); sie brennt 90 s. Wer naeher als 3 m an einer brennenden Laterne steht, sieht 30 % weiter und
// auch bei Lichtsabotage mindestens einen halben Normalradius (Oel braucht keinen Strom). Der warme Schein einer
// brennenden Laterne ist fuer alle auf dem Bildschirm zu sehen, auch hinter Baeumen.
// Impostor koennen eine brennende Laterne ausblasen (SNUFF): sie erlischt mit einem Zischen. Wer dabei zusieht, weiss
// Bescheid; wer nur den Schein verschwinden sieht, weiss nur, dass dort jemand war.
// Netz: AtlasWorld Op 26, host-autoritativ: Sub 0 Req [idx][anzuenden] (Spieler -> Host), Sub 1 State
// [idx][brennt][Restsekunden] (Host -> alle). Der Host prueft Abstand und Rolle (ausblasen nur Impostor) und zaehlt die
// Brenndauer (im Meeting angehalten).
// Schalter: Host-Option 1732 "Forest Lanterns" (Off/On, Standard Off); ohne TOR Config [MapExtras] ForestLanterns.
// Selbsttest: Umgebungsvariable ATLAS_PROTO_DIAG=lanterns im Freeplay-Autotest (Fotos BepInEx/P13Shots).

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Unity.IL2CPP.Utils;
using HarmonyLib;
using Hazel;
using UnityEngine;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasLanterns
{
    private const string LogPrefix = "[Atlas/Lanterns]";
    internal const int OptionId = 1732;
    public const byte OpLantern = 26;
    private const byte SubReq = 0, SubState = 1;
    private const int LayerObjects = 12, MaxLanterns = 8;
    private const float Reach = 1.0f, LightRange = 3f, VisionBoost = 1.3f, DarkFloor = 2.5f;
    private static float Duration = 90f;

    private static bool Wald => AtlasMuseumBuilder.Active && AtlasMuseumBuilder.D.Key == "wald";
    private static bool AmHost
    {
        get { var c = AmongUsClient.Instance; return Fast.Alive(c) && c.AmHost; }
    }

    // ------------------------------------------------------------------ Option (Host, ueber TOR synchron)

    internal static object Option { get; private set; }
    private static FieldInfo _selection;

    internal static void RegisterOption(Type co, Func<int, string, string[], object, bool, object> make)
    {
        _selection = co.GetField("selection", BindingFlags.Public | BindingFlags.Instance);
        Option = make(OptionId, "Forest Lanterns", new[] { "Off", "On" }, null, true);
    }

    internal static bool Enabled
    {
        get
        {
            if (DiagWanted() && AtlasMapShot.AutotestRun) return true;
            try { if (Option != null && _selection != null) return (int)_selection.GetValue(Option) == 1; }
            catch { }
            return AtlasPlugin.CfgProtoLanterns?.Value == true;
        }
    }

    // ------------------------------------------------------------------ Zustand

    private sealed class Lantern
    {
        public Vector2 Spot;                 // Fusspunkt der Laterne (Use-Punkt)
        public bool Lit;
        public float Until;                  // Host: Ende der Brenndauer; Gaeste: geschaetzt aus den Restsekunden
        public SpriteRenderer Glass, Glow;
        public float Seed;
    }

    private static readonly List<Lantern> Lanterns = new();
    private static Transform _root;
    internal static bool DiagImpostor;       // Selbsttest: lokalen Spieler wie einen Impostor behandeln
    internal static int Count => Lanterns.Count;

    public static void Reset()
    {
        Lanterns.Clear(); _root = null;
    }

    public static void Build(Transform worldRoot)
    {
        Reset();
        // AtlasMuseumBuilder.Active ist beim OnBuilt noch false: auf den Kartenschluessel pruefen
        if (AtlasMuseumBuilder.D?.Key != "wald" || !Enabled) return;
        var spots = AtlasMuseumBuilder.D.TreeSpots;
        if (spots == null) return;
        var go = new GameObject("Atlas_Lanterns") { layer = LayerObjects };
        go.transform.SetParent(worldRoot, false);
        var ls = worldRoot.lossyScale;
        go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);   // Meter sind Meter
        go.transform.position = Vector3.zero;
        _root = go.transform;
        var rnd = new System.Random(2612);
        // ungerade Sturmholz-Stellen (Wegmitten), Laterne an den Wegrand gestellt
        for (int i = 1; i < spots.Length && Lanterns.Count < MaxLanterns; i += 2)
        {
            var s = spots[i];
            var c = new Vector2(s.X, s.Y);
            var side = s.Horizontal ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
            if (rnd.NextDouble() < 0.5) side = -side;
            var p = c + side * Mathf.Max(0.6f, s.Len * 0.5f - 0.7f);
            var l = new Lantern { Spot = p, Seed = (float)rnd.NextDouble() * 10f };
            int k = Lanterns.Count;
            Spr($"Post_{k}", PostSprite, new Vector3(p.x, p.y, p.y / 1000f - 0.01f), true);
            l.Glass = Spr($"Glass_{k}", GlassSprite, new Vector3(p.x + 0.275f, p.y + 1.28f, p.y / 1000f - 0.02f), true);
            // Schein: ohne Sicht-Material, also fuer alle auf dem Bildschirm (wie die aufsteigenden Voegel)
            l.Glow = Spr($"Glow_{k}", GlowSprite, new Vector3(p.x + 0.275f, p.y + 1.28f, -4f), false);
            l.Glow.transform.localScale = Vector3.one * (LightRange * 2f / 1.28f);
            Lanterns.Add(l);
            Show(l);
        }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} ready: {Lanterns.Count} lantern(s)");
    }

    private static SpriteRenderer Spr(string name, Sprite s, Vector3 at, bool masked)
    {
        var go = new GameObject($"Atlas_Lantern_{name}") { layer = LayerObjects };
        go.transform.SetParent(_root, false);
        go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        if (masked) AtlasMuseumBuilder.Mask(sr);
        else sr.sortingOrder = 25;
        return sr;
    }

    private static void Show(Lantern l)
    {
        if (l.Glass != null) l.Glass.color = l.Lit ? Fast.Rgba(1f, 0.85f, 0.45f, 1f) : Fast.Rgba(0.32f, 0.34f, 0.38f, 1f);
        if (l.Glow != null) l.Glow.enabled = l.Lit;
    }

    // ------------------------------------------------------------------ Rollen

    private static bool IsImpostor(PlayerControl pc)
    {
        if (pc == null || pc.Data == null) return false;
        if (DiagImpostor && pc == PlayerControl.LocalPlayer) return true;
        try { return pc.Data.Role != null && pc.Data.Role.IsImpostor; } catch { return false; }
    }

    // ------------------------------------------------------------------ Netz

    /// <summary>Lokaler Spieler will Laterne idx anzuenden (light) oder ausblasen.</summary>
    internal static void Request(int idx, bool light)
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null) return;
        if (AmHost) HostRequest(lp, idx, light);
        else AtlasWorld.Send(OpLantern, w => { w.Write(SubReq); w.Write((byte)idx); w.Write(light); });
    }

    internal static void Receive(PlayerControl sender, bool fromHost, MessageReader r)
    {
        byte sub = r.ReadByte();
        if (sub == SubReq && AmHost) HostRequest(sender, r.ReadByte(), r.ReadBoolean());
        else if (sub == SubState && fromHost)
        {
            int idx = r.ReadByte(); bool lit = r.ReadBoolean(); int secs = r.ReadByte();
            Apply(idx, lit, secs);
        }
    }

    /// <summary>Host: Wunsch pruefen (Abstand, Rolle, Zustand) und Ergebnis an alle.</summary>
    internal static bool HostRequest(PlayerControl from, int idx, bool light)
    {
        if (!Wald || idx < 0 || idx >= Lanterns.Count || MeetingHud.Instance != null) return false;
        var l = Lanterns[idx];
        if (!AtlasUse.HostNear(from, l.Spot, Reach)) return false;
        if (light == l.Lit) return false;
        if (!light && !IsImpostor(from)) return false;                // ausblasen duerfen nur Impostor
        l.Lit = light;
        l.Until = Time.time + Duration;
        Broadcast(idx);
        RoundLog.Info(AtlasPlugin.Logger, $"{LogPrefix} lantern {idx} {(light ? "lit" : "snuffed")} by {from.PlayerId}");   // ausblasen duerfen nur Impostor: geheim bis zum Rundenende
        return true;
    }

    private static void Broadcast(int idx)
    {
        var l = Lanterns[idx];
        int secs = l.Lit ? Mathf.Clamp(Mathf.CeilToInt(l.Until - Time.time), 0, 255) : 0;
        AtlasWorld.Send(OpLantern, w => { w.Write(SubState); w.Write((byte)idx); w.Write(l.Lit); w.Write((byte)secs); });
        Apply(idx, l.Lit, secs);
    }

    private static void Apply(int idx, bool lit, int secs)
    {
        if (idx < 0 || idx >= Lanterns.Count) return;
        var l = Lanterns[idx];
        bool was = l.Lit;
        l.Lit = lit;
        l.Until = Time.time + secs;
        Show(l);
        if (was == lit) return;
        if (Near(l, 12f, out float d))
            AtlasWeatherFx.Sfx(lit ? "pop" : "whoosh", Mathf.Lerp(0.25f, 0.05f, d / 12f));
    }

    private static bool Near(Lantern l, float range, out float d)
    {
        d = 99f;
        var lp = PlayerControl.LocalPlayer;
        if (lp == null) return false;
        d = Fast.Dist(lp.GetTruePosition(), l.Spot);
        return d < range;
    }

    // ------------------------------------------------------------------ Takt

    public static void Tick(float dt)
    {
        if (Lanterns.Count == 0 || !Wald || !Fast.Alive(_root)) return;
        float now = AtlasFrame.Now;
        bool meeting = AtlasFrame.Meeting;
        for (int i = 0; i < Lanterns.Count; i++)
        {
            var l = Lanterns[i];
            if (l.Lit && meeting) l.Until += dt;                        // im Meeting brennt nichts herunter
            if (l.Lit && AmHost && now >= l.Until) { l.Lit = false; Broadcast(i); }
            if (l.Lit && Fast.Alive(l.Glow))
            {
                float left = l.Until - now;
                float flick = 0.85f + 0.1f * Mathf.Sin(now * 9f + l.Seed) + 0.05f * Mathf.Sin(now * 23f + l.Seed * 3f);
                if (left < 10f && Mathf.Repeat(now * 3.1f + l.Seed, 1f) < 0.25f) flick *= 0.45f;   // geht bald aus: stottert
                l.Glow.color = Fast.Rgba(1f, 0.74f, 0.32f, 0.62f * flick);
            }
        }
        OfferUse();
    }

    private static void OfferUse()
    {
        var lp = AtlasFrame.Me;
        if (lp == null) return;
        Lantern best = null; int bi = -1; float bd = float.MaxValue;
        for (int i = 0; i < Lanterns.Count; i++)
        {
            if (!AtlasUse.CanReach(lp, Lanterns[i].Spot, Reach)) continue;
            float d = Fast.Dist(AtlasFrame.MePos, Lanterns[i].Spot);
            if (d < bd) { bd = d; best = Lanterns[i]; bi = i; }
        }
        if (best == null) return;
        int idx = bi;
        var ub = HudManager.InstanceExists ? HudManager.Instance.UseButton : null;
        if (ub == null || ub.currentTarget != null) return;            // Vanilla hat ein Ziel: Knopf bleibt dem Spiel
        if (!best.Lit) AtlasUse.Offer("LIGHT", null, () => Request(idx, true));
        else if (IsImpostor(lp)) AtlasUse.Offer("SNUFF", null, () => Request(idx, false));
        else AtlasUse.Offer($"LIT {Mathf.Max(0, Mathf.CeilToInt(best.Until - Time.time))}", null, null, false, false);
        // eigenes Symbol (prozedural, keine eingebettete Grafik); AtlasUse laesst das Bild bei Symbol null stehen,
        // SetTarget(null) beim Weggehen stellt das Vanilla-Bild wieder her
        try
        {
            if (_icon == null && ub.graphic != null && ub.graphic.sprite != null)
                _icon = Make(128, 128, IconPixel, Fast.V2(0.5f, 0.5f), 128f / Mathf.Max(0.2f, ub.graphic.sprite.bounds.size.x));
            if (_icon != null && ub.graphic != null) ub.graphic.sprite = _icon;
        }
        catch { }
    }

    // ------------------------------------------------------------------ Sicht

    /// <summary>Wer an einer brennenden Laterne steht, sieht weiter, bei Lichtsabotage mindestens DarkFloor.
    /// Niedrige Prioritaet: laeuft nach den Faktoren von AtlasWorld (Wetter, Daemmerung).</summary>
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Low)]
    [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.CalculateLightRadius))]
    internal static void ShipStatus_CalculateLightRadius_Postfix(ref float __result)
    {
        if (Lanterns.Count == 0 || !AnyLit() || !Wald || !Fast.Alive(_root)) return;
        var lp = PlayerControl.LocalPlayer;
        if (lp == null || lp.Data == null || lp.Data.IsDead) return;
        if (!InLanternLight(lp.GetTruePosition())) return;
        __result = Mathf.Max(__result * VisionBoost, DarkFloor);
    }

    private static bool AnyLit()
    {
        foreach (var l in Lanterns) if (l.Lit) return true;
        return false;
    }

    internal static bool InLanternLight(Vector2 p)
    {
        foreach (var l in Lanterns)
            if (l.Lit && Fast.Dist(p, l.Spot) < LightRange) return true;
        return false;
    }

    internal static string DiagState()
    {
        int lit = 0; foreach (var l in Lanterns) if (l.Lit) lit++;
        return $"lanterns {Lanterns.Count}, lit {lit}";
    }

    // ------------------------------------------------------------------ Selbsttest (ATLAS_PROTO_DIAG=lanterns)

    private static bool _diagStarted;

    internal static bool DiagWanted()
    {
        try { return Environment.GetEnvironmentVariable("ATLAS_PROTO_DIAG") == "lanterns"; } catch { return false; }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void HudManager_Update_Postfix(HudManager __instance)
    {
        if (_diagStarted || !Wald || !AtlasMapShot.AutotestRun || !DiagWanted()) return;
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
        if (Lanterns.Count < 2) { log.LogInfo($"{LogPrefix} diag: FAIL no lanterns"); log.LogInfo($"{LogPrefix} protodiag: all done"); yield break; }
        var lp = PlayerControl.LocalPlayer;
        foreach (var pc in PlayerControl.AllPlayerControls)
            if (pc != null && pc != lp) { try { pc.NetTransform.SnapTo(Fast.V2(-200f, -200f)); } catch { } }
        string Label() { try { return HudManager.Instance.UseButton.buttonLabelText.text; } catch { return "?"; } }
        float Radius() { try { return ShipStatus.Instance.CalculateLightRadius(lp.Data); } catch { return -1f; } }
        var L = Lanterns[0];
        var beside = L.Spot + Fast.V2(-0.5f, -0.2f);
        Vector2 away = L.Spot;
        // ein Punkt 6 m weg, der nicht im Licht einer anderen Laterne liegt
        foreach (var dirv in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
        {
            var q = L.Spot + dirv * 6f; bool free = true;
            for (int i = 1; i < Lanterns.Count; i++) if (Fast.Dist(q, Lanterns[i].Spot) < LightRange + 1f) free = false;
            if (free) { away = q; break; }
        }

        // 1: neben der kalten Laterne: Knopf LIGHT
        lp.NetTransform.RpcSnapTo(beside);
        yield return new WaitForSeconds(1.2f);
        float r0 = Radius();
        string lab1 = Label();
        log.LogInfo($"{LogPrefix} diag: {(lab1 == "LIGHT" && !L.Lit ? "OK" : "FAIL")} 1: next to a cold lantern the button says '{lab1}' (radius {r0:F2})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "lanterns_1_cold.png"));
        yield return new WaitForSeconds(0.4f);

        // 2: anzuenden (derselbe Weg wie der Knopf), Sicht waechst
        Request(0, true);
        yield return new WaitForSeconds(1.0f);
        float r1 = Radius();
        string lab2 = Label();
        log.LogInfo($"{LogPrefix} diag: {(L.Lit && r1 > r0 * 1.2f && lab2.StartsWith("LIT") ? "OK" : "FAIL")} 2: lit, radius {r0:F2} -> {r1:F2}, crew button '{lab2}'");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "lanterns_2_lit.png"));
        yield return new WaitForSeconds(0.4f);

        // 3: weiter weg kein Bonus, der Schein bleibt sichtbar
        lp.NetTransform.RpcSnapTo(away);
        yield return new WaitForSeconds(1.0f);
        float r2 = Radius();
        log.LogInfo($"{LogPrefix} diag: {(Mathf.Abs(r2 - r0) < 0.05f ? "OK" : "FAIL")} 3: {Fast.Dist(away, L.Spot):F1} m away no bonus (radius {r2:F2})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "lanterns_3_far.png"));
        yield return new WaitForSeconds(0.4f);

        // 4: Lichtsabotage: an der Laterne mindestens DarkFloor, abseits dunkel
        SwitchSystem sw = null;
        try { sw = ShipStatus.Instance.Systems[SystemTypes.Electrical].TryCast<SwitchSystem>(); sw.ActualSwitches = (byte)(sw.ExpectedSwitches ^ 0x1F); } catch { }
        yield return new WaitForSeconds(4f);
        float rDarkFar = Radius();
        lp.NetTransform.RpcSnapTo(beside);
        yield return new WaitForSeconds(1.0f);
        float rDarkNear = Radius();
        // der Schein ist auch ausserhalb der eigenen Sicht zu sehen: Foto aus gut 4 m im Dunkeln
        lp.NetTransform.RpcSnapTo(L.Spot + (away - L.Spot).normalized * 4.3f);
        yield return new WaitForSeconds(0.8f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "lanterns_4b_dark_far.png"));
        yield return new WaitForSeconds(0.4f);
        lp.NetTransform.RpcSnapTo(beside);
        yield return new WaitForSeconds(0.8f);
        bool ok4 = sw != null && AtlasWorld.LightsOut() && rDarkNear >= DarkFloor - 0.01f && rDarkFar < rDarkNear;
        log.LogInfo($"{LogPrefix} diag: {(ok4 ? "OK" : "FAIL")} 4: lights out: away {rDarkFar:F2}, at the lantern {rDarkNear:F2}");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "lanterns_4_lightsout.png"));
        yield return new WaitForSeconds(0.4f);
        // Aufgabenzeile der Lichtsabotage: "(%N)" muss auf den Atlas-Karten als "(N%)" dastehen
        string taskLine = "";
        try { taskLine = HudManager.Instance.TaskPanel.taskText.text ?? ""; } catch (Exception e) { taskLine = "err " + e.Message; }
        var badPct = System.Text.RegularExpressions.Regex.IsMatch(taskLine, @"\(%\d+\)");
        var goodPct = System.Text.RegularExpressions.Regex.Match(taskLine, @"[^\n>]*\(\d+%\)");
        log.LogInfo($"{LogPrefix} diag: {(!badPct && goodPct.Success ? "OK" : "FAIL")} 4c: lights line '{goodPct.Value.Trim()}', turned {AtlasMuseumBuilder.LightsTextTurned}x");
        try { if (sw != null) sw.ActualSwitches = sw.ExpectedSwitches; } catch { }

        // 5: Crew darf nicht ausblasen
        bool crewSnuff = HostRequest(lp, 0, false);
        log.LogInfo($"{LogPrefix} diag: {(!crewSnuff && L.Lit ? "OK" : "FAIL")} 5: a crewmate cannot snuff it");

        // 6: als Impostor: Knopf SNUFF, ausblasen
        DiagImpostor = true;
        yield return new WaitForSeconds(0.6f);
        string lab6 = Label();
        Request(0, false);
        yield return new WaitForSeconds(0.6f);
        log.LogInfo($"{LogPrefix} diag: {(lab6 == "SNUFF" && !L.Lit ? "OK" : "FAIL")} 6: an impostor sees '{lab6}' and snuffs it ({DiagState()})");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "lanterns_5_snuffed.png"));
        DiagImpostor = false;

        // 7: aus der Ferne geht nichts (Host prueft den Abstand)
        bool remote = HostRequest(lp, 1, true);
        log.LogInfo($"{LogPrefix} diag: {(!remote && !Lanterns[1].Lit ? "OK" : "FAIL")} 7: lighting from afar is refused");

        // 8: Brenndauer laeuft ab (fuer den Test 3 s)
        Duration = 3f;
        lp.NetTransform.RpcSnapTo(Lanterns[1].Spot + Fast.V2(-0.5f, -0.2f));
        yield return new WaitForSeconds(0.8f);
        Request(1, true);
        bool lit8 = Lanterns[1].Lit;
        yield return new WaitForSeconds(1.0f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "lanterns_6_second.png"));
        yield return new WaitForSeconds(3.0f);
        log.LogInfo($"{LogPrefix} diag: {(lit8 && !Lanterns[1].Lit ? "OK" : "FAIL")} 8: a lantern burns out after its time ({DiagState()})");
        Duration = 90f;
        yield return new WaitForSeconds(0.5f);
        log.LogInfo($"{LogPrefix} protodiag: all done");
    }

    // ------------------------------------------------------------------ prozedurale Grafik

    private static Sprite _post, _glass, _glow, _icon;
    private static Sprite PostSprite => _post ??= Make(40, 112, PostPixel, new Vector2(0.3f, 0.03f), 60f);
    private static Sprite GlassSprite => _glass ??= Make(18, 24, GlassPixel, new Vector2(0.5f, 0.5f), 60f);
    private static Sprite GlowSprite => _glow ??= Make(64, 64, GlowPixel, new Vector2(0.5f, 0.5f), 50f);

    // Holzpfahl mit Galgenarm nach rechts, Laternengehaeuse haengt am Arm (Glas wird separat eingefaerbt)
    private static Color32 PostPixel(int x, int y)
    {
        bool pole = x >= 9 && x <= 15 && y >= 2 && y <= 104;
        bool arm = y >= 98 && y <= 103 && x >= 9 && x <= 33;
        bool foot = y < 6 && x >= 5 && x <= 19;
        bool cage = x >= 22 && x <= 35 && y >= 64 && y <= 96 && (x <= 23 || x >= 34 || y <= 66 || y >= 93);
        bool hook = x >= 27 && x <= 29 && y >= 93 && y <= 98;
        bool any = pole || arm || foot || cage || hook;
        if (!any) return Fast.C32(0, 0, 0, 0);
        bool edge = (pole && (x == 9 || x == 15)) || (arm && (y == 98 || y == 103)) || (foot && (y == 0 || x == 5 || x == 19));
        if (cage || hook) return Fast.C32(40, 36, 34, 255);
        if (edge) return Fast.C32(38, 26, 18, 255);
        float grain = 0.85f + 0.15f * Mathf.Sin(y * 0.9f + x * 0.4f);
        return Fast.C32((byte)(118 * grain), (byte)(82 * grain), (byte)(52 * grain), 255);
    }

    // Glasscheibe der Laterne (weiss, wird eingefaerbt), oben ein Dach
    private static Color32 GlassPixel(int x, int y)
    {
        if (y >= 19 && Mathf.Abs(x - 8.5f) <= (24 - y) * 1.8f) return Fast.C32(45, 40, 38, 255);
        if (x >= 2 && x <= 15 && y >= 2 && y <= 18)
        {
            bool frame = x == 2 || x == 15 || y == 2 || y == 18 || x == 8 || x == 9;
            return frame ? Fast.C32(55, 50, 46, 255) : Fast.C32(255, 255, 255, 235);
        }
        return Fast.C32(0, 0, 0, 0);
    }

    // Knopfsymbol: Laterne mit warmem Glas, dunkler Umriss
    private static Color32 IconPixel(int x, int y)
    {
        bool ring = Mathf.Abs(Fast.Dist(Fast.V2(x, y), Fast.V2(64f, 114f)) - 8f) < 3f;
        bool roof = y >= 92 && y <= 106 && Mathf.Abs(x - 64f) <= (106 - y) * 2.2f + 6f;
        bool body = x >= 38 && x <= 90 && y >= 28 && y <= 94;
        bool glass = x >= 46 && x <= 82 && y >= 36 && y <= 86 && Mathf.Abs(x - 64f) > 2.5f;
        bool foot = x >= 32 && x <= 96 && y >= 18 && y <= 28;
        bool any = ring || roof || body || foot;
        if (glass) { float k = 1f - Fast.Dist(Fast.V2(x, y), Fast.V2(64f, 58f)) / 34f; return Fast.C32(255, (byte)(190 + 60 * k), (byte)(80 + 90 * k), 255); }
        if (any) return Fast.C32(52, 44, 40, 255);
        // Umriss: dunkler Rand um die Form
        for (int dy = -4; dy <= 4; dy += 4) for (int dx = -4; dx <= 4; dx += 4)
        {
            int u = x + dx, v = y + dy;
            bool o = (Mathf.Abs(Fast.Dist(Fast.V2(u, v), Fast.V2(64f, 114f)) - 8f) < 3f) || (v >= 92 && v <= 106 && Mathf.Abs(u - 64f) <= (106 - v) * 2.2f + 6f)
                || (u >= 38 && u <= 90 && v >= 28 && v <= 94) || (u >= 32 && u <= 96 && v >= 18 && v <= 28);
            if (o) return Fast.C32(15, 12, 12, 255);
        }
        return Fast.C32(0, 0, 0, 0);
    }

    // weicher radialer Schein (weiss, wird warm eingefaerbt)
    private static Color32 GlowPixel(int x, int y)
    {
        float d = Fast.Dist(Fast.V2(x + 0.5f, y + 0.5f), Fast.V2(32f, 32f)) / 32f;
        if (d >= 1f) return Fast.C32(255, 255, 255, 0);
        float a = Mathf.Pow(1f - d, 1.5f) * 0.8f + (d < 0.12f ? 0.2f * (1f - d / 0.12f) : 0f);
        return Fast.C32(255, 255, 255, (byte)(a * 255f));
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
