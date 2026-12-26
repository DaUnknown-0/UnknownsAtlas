// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasWorld - lebendige Karten: Wetter, Blitze, eigene Sabotagen und Laserschranken.
//
// Host-autoritativ ueber RPC 237 (ID-Registry): [237][Op][Payload]
//   1 Weather   [state]                 Host -> alle: 0 klar, 1 Regen, 2 Nebel, 3 Sturm (nur Wald)
//   2 Strike    [x*100 short][y*100 short]  Host -> alle: Blitzeinschlag (Blitz, Donner)
//   3 SabStart  [kind][count][idx...]  Host -> alle: 1 Sturmholz (Baum-Indizes)
//   4 SabReq    [kind]                  Impostor -> Host: bittet um Sturmholz (Kartenknopf)
//   5 Repair    [kind][arg]             beliebig -> Host: Baum zersaegt
//   6 SabEnd    [kind][arg]             Host -> alle: Sabotage (bzw. ein Baum) beendet
//   7 EjectScene [normal][skip]         Host -> alle: Szenen fuer den naechsten Rauswurf bzw. Skip (AtlasEject)
//   8 Hello [maj][min][build][rev][on]  jeder -> alle, auch in der Lobby: Versions-Abgleich (AtlasHandshake)
//   9 BuildFailed                       Gast -> Host: Atlas-Karte wurde bei mir nicht gebaut (AtlasHandshake)
//  10 ParkEvent [art]                   Host -> alle: Fahrgeschaeft im Park startet (AtlasParkWorld)
//  11 Rex [sub][...]                    Museum-Sabotage "Rex erwacht" (AtlasRex)
//  12 Lookout [spieler][oben]           jeder -> alle: Figur steht auf dem Hochsitz (AtlasLookout, nur Optik)
//  13 Fun [sub][...]                    Park-Attraktionen: Lukas, Kostuem, Riesenrad (AtlasParkFun)
//  14 Show [...]                        Museum: Planetarium-Show (AtlasPlanetarium)
//  15 Ferry [sub][...]                  Faehren/Fahrzeuge auf festen Strecken (AtlasFerry)
//  16 SabWait [a][b] (je ushort)        Host -> alle: Restzeit der Sabotage-Abklingzeiten in Zehntelsekunden
//  17 Ticket [sub][...]                 Zug-Sabotage "Conductor's Round" (AtlasTicket)
//  18 Runaway [sub][...]                Zug-Sabotage "Runaway Train" (AtlasRunaway)
//  19 Smoke [sub][...]                  Zug-Sabotage "Smoke in the Cars" (AtlasSmoke)
//  26 Lantern [sub][...]              Forest Station: Wegelaternen (AtlasLanterns): 0 Req, 1 State
//  25 Fireworks [seed]                Host -> alle: Feuerwerk ueber dem Park (AtlasFireworks)
//  24 Hive [sub][arg]                  Amberhive (AtlasAmberhive): 0 Drehbruecke [phase], 1 Honigflut [zone], Host -> alle
//  20 Crisis [sub][...]                 Krisen auf den Vanilla-Karten (AtlasVanillaCrisis), auch ohne Atlas-Karte
//                                       (a gemeinsam, b Rex). Lag bis 08.10. faelschlich auf 8 und wurde
//                                       dort vom Hello-Handshake abgefangen; Clients ohne Op 16 ignorieren es.
//
// Wald: Regen und Sturm verlangsamen den Waldbrand-Countdown (Reaktor-System) auf die Haelfte. Im
// Sturm kann ein Blitz einen Baum quer ueber einen Weg werfen. Einen Waldbrand legt er seit 04.10.
// nicht mehr (User, Fable-Review): eine toedliche Sabotage ohne Taeter nahm der Crew die Lesart
// "Sabotage = ein Impostor war es" und war jedem Impostor ein Alibi. Das Blitz-Sturmholz ist ein
// Wetter-Ereignis: es haelt die gemeinsame Abklingzeit nicht oben und sperrt keine Sabotage.
// Museum: Laserschranken in den Durchgaengen; jeder Durchgang wird im Kamera-Minispiel protokolliert.
// Jeder Client wertet die Schranken selbst aus (Spielerpositionen sind ohnehin synchron).

using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

[HarmonyPatch]
internal static class AtlasWorld
{
    private const string LogPrefix = "[Atlas/World]";
    public const byte RpcId = 237;
    private const byte OpWeather = 1, OpStrike = 2, OpSabStart = 3, OpSabReq = 4, OpRepair = 5, OpSabEnd = 6, OpEjectScene = 7, OpSabWait = 16;
    public const byte SabTrees = 1;
    public const byte SabRex = 3;          // 2 = AtlasParkWorld.SabRide
    public const byte SabTicket = 5;       // "Conductor's Round" (AtlasTicket), jede Karte mit "ticket" in der Kartendatei
    public const byte SabRunaway = 6;      // "Runaway Train" (AtlasRunaway, Kartendatei "runaway", ersetzt den Reaktor)
    public const byte SabSmoke = 7;        // "Smoke in the Cars" (AtlasSmoke, Kartendatei "smoke", ersetzt O2)

    public enum Weather : byte { Clear, Rain, Fog, Storm }

    private static bool Wald => AtlasMuseumBuilder.D.Key == "wald";
    private static bool Museum => AtlasMuseumBuilder.D.Key == "museum";
    private static bool Park => AtlasMuseumBuilder.D.Key == "park";
    private static bool AmHost
    {
        get { var c = AmongUsClient.Instance; return Fast.Alive(c) && c.AmHost; }
    }

    // ------------------------------------------------------------------ Zustand
    public static Weather CurrentWeather { get; private set; }
    private static float _weatherUntil, _nextStrike, _sabCooldownUntil;
    // Was der Host ueber die Abklingzeiten weiss, fuer die Knoepfe der Gast-Impostoren (Audit 04.10.:
    // dort waren sie immer weiss, ein abgelehnter Klick blieb ohne jede Rueckmeldung).
    private static float _waitUntil, _rexWaitUntil;
    private static bool _treesWere;
    private static bool _treesByImpostor;   // liegendes Sturmholz stammt aus einer Impostor-Sabotage
    private static Transform _root;
    private static readonly List<(Vector2 C, bool Vertical, float Len)> TreeSpots = new();
    private static readonly Dictionary<int, GameObject> Trees = new();
    private static readonly Dictionary<int, float> TreeUntil = new();

    public static void Reset()
    {
        CurrentWeather = Weather.Clear;
        _weatherUntil = 0f; _nextStrike = 0f; _sabCooldownUntil = 0f; _waitUntil = _rexWaitUntil = 0f; _treesWere = false; _treesByImpostor = false;
        Trees.Clear(); TreeUntil.Clear(); TreeSpots.Clear();
        Lasers.Clear(); LaserLog.Clear(); LastPos.Clear();
        _hintShown = false; _survNext = 0f;
        _root = null;
        AtlasWeatherFx.Reset();
        AtlasParkFun.Reset();
        AtlasFerry.ResetAll();
        AtlasPlanetarium.Reset();
        AtlasDusk.Reset();
        AtlasBirds.Reset();                                       
        AtlasGallery.Reset();
        AtlasParkWorld.Reset();
        AtlasFireworks.Reset();                                   
        AtlasRex.Reset();
        AtlasTicket.Reset();
        AtlasRunaway.Reset();
        AtlasSmoke.Reset();
        AtlasLookout.Reset();
        AtlasFigure.Reset();
        AtlasView.Reset();
        AtlasUse.Reset();
        AtlasStairs.Reset();
        AtlasBlockGuard.Reset();
        AtlasScanner.Reset();                                    
        AtlasLanterns.Reset();                                    
    }

    /// <summary>Nach dem Kartenbau: Baum-Stellen, Nebelmaschine, Laserschranken anlegen.</summary>
    public static void OnBuilt(ShipStatus ship)
    {
        Reset();
        var go = new GameObject("Atlas_World");
        go.transform.SetParent(ship.transform, false);
        _root = go.transform;
        _weatherUntil = Time.time + Random.Range(40f, 70f);   // jede Runde beginnt mit klarem Himmel
        var D = AtlasMuseumBuilder.D;
        if (Wald)
        {
            // Sturmholz: quer ueber die Waldwege. Seit der Kartenverkleinerung liefert der Generator die
            // Stellen als Daten (die 1-m-Hoefe verschmelzen Wege und Hoefe zu wenigen grossen Fluren).
            if (D.TreeSpots != null)
                foreach (var t in D.TreeSpots)
                    TreeSpots.Add((Fast.V2(t.X, t.Y), t.Horizontal, t.Len));
            // alte Ableitung aus schmalen Flurflaechen (Karten ohne eigene Liste)
            else foreach (var h in D.Hallways)
            {
                if (h == null || h.Length < 3) continue;
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var p in h) { x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
                float w = x1 - x0, hh = y1 - y0;
                if (Mathf.Max(w, hh) < 3f || Mathf.Min(w, hh) > 4.5f) continue;
                bool horizontalPath = w > hh;
                TreeSpots.Add((Fast.V2((x0 + x1) / 2f, (y0 + y1) / 2f), horizontalPath, Mathf.Min(w, hh) + 0.8f));
            }
        }
        else if (Museum)
        {
            BuildLasers();
        }
        if (Park) AtlasParkWorld.Build(ship, _root);
        if (Museum) AtlasRex.OnBuilt(ship);
        if (Museum) AtlasPlanetarium.Build(ship, _root);
        if (Museum) AtlasGallery.Build(ship, _root);
        if (Wald) AtlasDusk.Build(ship, _root);
        if (Wald) AtlasBirds.Build(_root);                        // Config [MapExtras] ForestBirds
        // Kanu: Bootssteg (A) <-> Anleger am Wasserwerk (B), langsamer als zu Fuss nicht, aber gut sichtbar
        if (Wald) AtlasFerry.Create(_root, "canoe", "task_wald_canoe.png", AtlasWaldData.CanoePath,
            AtlasWaldData.CanoeA, AtlasWaldData.CanoeB, 3.6f, 6f, 0.85f, "task_btn_canoe.png", "splash");
        if (Museum) AtlasScanner.Build(_root);                     // Host-Option AtlasScanner.OptionId
        if (Wald) AtlasLanterns.Build(_root);                     // Host-Option AtlasLanterns.OptionId
        AtlasStairs.Build(D);                                     // Treppen zwischen Ebenen (Kartenfeld "stairs")
        // Welt-Mechaniken einer Karte aus einem anderen Plugin (IAtlasMapWorld, API 2)
        if (D.World != null)
        {
            try { D.World.OnBuilt(_root); }
            catch (Exception e) { AtlasPlugin.Logger.LogError($"{LogPrefix} map world OnBuilt failed: {e}"); }
        }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} ready: {TreeSpots.Count} tree spot(s), {Lasers.Count} laser(s)");
    }

    // ------------------------------------------------------------------ Netz

    /// <summary>Host: Rauswurf-Szene an alle (AtlasEject.HostPick).</summary>
    internal static void SendEjectScene(byte normal, byte skip) => Send(OpEjectScene, w => { w.Write(normal); w.Write(skip); });

    /// <param name="targetClientId">-1 = an alle, sonst nur an diesen Client.</param>
    internal static void Send(byte op, Action<MessageWriter> body, int targetClientId = -1)
    {
        try
        {
            if (AmongUsClient.Instance == null || AmongUsClient.Instance.NetworkMode == NetworkModes.FreePlay || PlayerControl.LocalPlayer == null) return;
            var w = AmongUsClient.Instance.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, RpcId, SendOption.Reliable, targetClientId);
            w.Write(op);
            body?.Invoke(w);
            AmongUsClient.Instance.FinishRpcImmediately(w);
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} send {op}: {e.Message}"); }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
    internal static void PlayerControl_HandleRpc_Postfix(PlayerControl __instance, byte callId, MessageReader reader)
    {
        if (callId != RpcId) return;
        try
        {
            var client = AmongUsClient.Instance;
            bool fromHost = UnknownsNet.SenderIsHost(__instance);
            byte op = reader.ReadByte();
            // Versions-Abgleich und Bau-Meldung gelten auch in der Lobby bzw. ohne gebaute Karte
            if (op == AtlasHandshake.OpHello || op == AtlasHandshake.OpBuildFailed) { AtlasHandshake.Receive(op, __instance, reader); return; }
            if (op == AtlasTaskDefer.OpTaskRequest || op == AtlasTaskDefer.OpTaskList) { AtlasTaskDefer.Receive(op, __instance, reader); return; }
            // Krisen der Vanilla-Karten laufen ohne gebaute Atlas-Karte
            if (op == AtlasVanillaCrisis.OpCrisis) { AtlasVanillaCrisis.Receive(__instance, fromHost, reader); return; }
            // Vorspann einer Karte: Ansage und Ueberspringen kommen vor dem Kartenbau
            if (op == AtlasCinematic.OpCine) { AtlasCinematic.Receive(__instance, fromHost, reader); return; }
            if (!AtlasMuseumBuilder.Active) return;
            switch (op)
            {
                case OpWeather when fromHost: ApplyWeather((Weather)reader.ReadByte()); break;
                case OpStrike when fromHost: ApplyStrike(Fast.V2(reader.ReadInt16() / 100f, reader.ReadInt16() / 100f)); break;
                case OpSabStart when fromHost:
                {
                    byte kind = reader.ReadByte(); int n = reader.ReadByte();
                    var idx = new List<int>();
                    for (int i = 0; i < n; i++) idx.Add(reader.ReadByte());
                    ApplySabStart(kind, idx);
                    break;
                }
                case OpSabEnd when fromHost: ApplySabEnd(reader.ReadByte(), reader.ReadByte()); break;
                case OpSabReq when AmHost: HostSabRequest(__instance, reader.ReadByte()); break;
                case OpRepair when AmHost: HostRepair(__instance, reader.ReadByte(), reader.ReadByte()); break;
                case OpEjectScene when fromHost: AtlasEject.NextScene = reader.ReadByte(); AtlasEject.NextSkip = reader.ReadByte(); break;
                case OpSabWait when fromHost:
                    _waitUntil = Time.time + reader.ReadUInt16() / 10f;
                    _rexWaitUntil = Time.time + reader.ReadUInt16() / 10f;
                    break;
                case AtlasParkWorld.OpParkEvent when fromHost: AtlasParkWorld.Receive(reader); break;
                case AtlasFireworks.OpFireworks when fromHost: AtlasFireworks.Receive(reader); break;
                case AtlasRex.OpRex: AtlasRex.Receive(__instance, fromHost, reader); break;
                case AtlasTicket.OpTicket: AtlasTicket.Receive(__instance, fromHost, reader); break;
                case AtlasRunaway.OpRunaway: AtlasRunaway.Receive(__instance, fromHost, reader); break;
                case AtlasSmoke.OpSmoke: AtlasSmoke.Receive(__instance, fromHost, reader); break;
                case AtlasLookout.OpLookout: AtlasLookout.Receive(__instance, reader); break;
                case AtlasParkFun.OpFun: AtlasParkFun.Receive(__instance, fromHost, reader); break;
                case AtlasPlanetarium.OpShow when fromHost: AtlasPlanetarium.Start(); break;
                case AtlasFerry.OpFerry: AtlasFerry.Receive(__instance, fromHost, reader); break;
                case AtlasAmberhive.OpHive: AtlasAmberhive.Receive(__instance, fromHost, reader); break;
                case AtlasLanterns.OpLantern: AtlasLanterns.Receive(__instance, fromHost, reader); break;
            }
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} rpc: {e.Message}"); }
    }

    // ------------------------------------------------------------------ Host-Logik

    /// <summary>Lichtsabotage aktiv (Schalter nicht in der Sollstellung)?</summary>
    internal static bool LightsOut()
    {
        try
        {
            var s = SabKit.Sys<SwitchSystem>(SystemTypes.Electrical);
            return s != null && s.ActualSwitches != s.ExpectedSwitches;
        }
        catch { return false; }
    }

    internal static bool CriticalActive()
    {
        var r = SabKit.Sys<ReactorSystemType>(SystemTypes.Reactor);
        var o = SabKit.Sys<LifeSuppSystemType>(SystemTypes.LifeSupp);
        return (r != null && r.IsActive) || (o != null && o.IsActive) || AtlasRex.Active || AtlasTicket.Active || AtlasRunaway.Active || AtlasSmoke.Active;
    }

    /// <summary>Gemeinsame Abklingzeit der Welt-Sabotagen (AtlasRex nach dem Ende).</summary>
    internal static void SetSabCooldown(float seconds)
    {
        _sabCooldownUntil = Mathf.Max(_sabCooldownUntil, Time.time + seconds);
        HostSendWait();
    }

    /// <summary>Host: die eigenen Abklingzeiten an alle (Restsekunden; die Gaeste zaehlen selbst herunter).</summary>
    internal static void HostSendWait()
    {
        if (!AmHost) return;
        ushort a = (ushort)Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(0f, _sabCooldownUntil - Time.time) * 10f), 0, 65535);
        ushort b = (ushort)Mathf.Clamp(Mathf.CeilToInt(AtlasRex.CooldownLeft * 10f), 0, 65535);
        Send(OpSabWait, w => { w.Write(a); w.Write(b); });
    }

    /// <summary>Die gemeinsame Regel fuer jede Atlas-Sabotage (User 04.10., wie beim Rex): keine
    /// waehrend einer Vanilla-Sabotage und keine in der gemeinsamen Vanilla-Abklingzeit.</summary>
    private static bool VanillaSabBlocks()
    {
        var sab = SabKit.Sys<SabotageSystemType>(SystemTypes.Sabotage);
        return sab != null && (sab.AnyActive || sab.Timer > 0f);
    }

    private static void HostTick()
    {
        bool park = Park, museum = Museum, wald = Wald;
        if ((!park && !museum && !wald) || !AtlasFrame.AmHost || AtlasFrame.Meeting) return;
        float now = AtlasFrame.Now;
        if (park) AtlasParkWorld.HostTick(AtlasFrame.Critical);
        if (park) AtlasFireworks.HostTick(AtlasFrame.Critical);    // Config [MapExtras] ParkFireworks
        // Die Planetariums-Show dimmt das Licht zusaetzlich; unter einer Lichtsabotage wartet sie
        // (Audit 04.10.: 0,45 mal Sabotage-Radius, der Schalterkasten liegt am anderen Kartenende).
        if (museum) AtlasPlanetarium.HostTick(AtlasFrame.Critical || AtlasFrame.LightsOut);
        if (wald)
        {
            if (now >= _weatherUntil)
            {
                Weather next;
                if (CurrentWeather != Weather.Clear) { next = Weather.Clear; _weatherUntil = now + Random.Range(45f, 90f); }
                else
                {
                    float r = Random.value;
                    next = r < 0.45f ? Weather.Rain : r < 0.75f ? Weather.Fog : Weather.Storm;
                    _weatherUntil = now + (next == Weather.Storm ? Random.Range(30f, 50f) : Random.Range(35f, 60f));
                }
                ApplyWeather(next);
                Send(OpWeather, w => w.Write((byte)next));
                _nextStrike = now + Random.Range(4f, 8f);
            }
            if (CurrentWeather == Weather.Storm && now >= _nextStrike)
            {
                _nextStrike = now + Random.Range(7f, 13f);
                var D = AtlasMuseumBuilder.D;
                var room = D.Rooms[Random.Range(0, D.Rooms.Length)];
                var c = Fast.Zero2; foreach (var p in room.Area) c += p; c /= room.Area.Length;
                c += Random.insideUnitCircle * 2f;
                ApplyStrike(c);
                Send(OpStrike, w => { w.Write(unchecked((ushort)(short)(c.x * 100f))); w.Write(unchecked((ushort)(short)(c.y * 100f))); });   // Hazel kennt kein Write(short): 2 Bytes als ushort fuer ReadInt16
                // Der Blitz wirft hoechstens einen Baum (kein Waldbrand mehr, s. Dateikopf); nicht
                // waehrend einer kritischen Sabotage, die Crew hat dann genug zu tun.
                if (Random.value < 0.3f && !CriticalActive() && Trees.Count == 0 && TreeSpots.Count > 0)
                {
                    _treesByImpostor = false;
                    HostStartSab(SabTrees, 1);
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} lightning felled a tree");
                }
            }
            if (TreeUntil.Count > 0) foreach (var kv in new List<KeyValuePair<int, float>>(TreeUntil))
                if (now >= kv.Value) { ApplySabEnd(SabTrees, (byte)kv.Key); Send(OpSabEnd, w => { w.Write(SabTrees); w.Write((byte)kv.Key); }); }
            // Sturmholz zaehlt fuer Vanilla nicht als Sabotage: solange es aus einer Impostor-Sabotage
            // liegt, die gemeinsame Abklingzeit oben halten, danach 30 s wie nach jeder Sabotage. Das
            // Blitz-Sturmholz ist Wetter und laesst die Abklingzeit in Ruhe.
            if (Trees.Count > 0) { if (_treesByImpostor) { _treesWere = true; AtlasRex.SetSabotageTimer(10f); } }
            else if (_treesWere) { _treesWere = false; AtlasRex.SetSabotageTimer(30f); }
        }
    }

    private static void HostSabRequest(PlayerControl from, byte kind)
    {
        // Tote Impostoren duerfen wie bei Vanilla sabotieren (User 04.10.).
        if (from == null || from.Data == null || from.Data.Role == null || !from.Data.Role.IsImpostor)
        {
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} sabotage {kind} refused: requester is no impostor");
            return;
        }
        bool own = kind == SabRex || kind == SabTicket || kind == SabRunaway || kind == SabSmoke;   // pruefen selbst
        if (Time.time < _sabCooldownUntil || CriticalActive() || (!own && VanillaSabBlocks()))
        {
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} sabotage {kind} refused: cooldown {Mathf.Max(0f, _sabCooldownUntil - Time.time):F0} s, critical {CriticalActive()}, vanilla {VanillaSabBlocks()}");
            HostSendWait();
            return;
        }
        if (kind == AtlasParkWorld.SabRide)
        {
            if (Park && AtlasParkWorld.HostRide()) { _sabCooldownUntil = Time.time + 30f; AtlasRex.SetSabotageTimer(30f); }
            HostSendWait();
            return;
        }
        if (kind == SabRex)
        {
            if (Museum && AtlasRex.HostTryStart()) _sabCooldownUntil = Time.time + 30f;
            HostSendWait();
            return;
        }
        if (kind == SabTicket)
        {
            if (AtlasTicket.HostTryStart()) _sabCooldownUntil = Time.time + 30f;
            HostSendWait();
            return;
        }
        if (kind == SabRunaway)
        {
            if (AtlasRunaway.HostTryStart()) _sabCooldownUntil = Time.time + 30f;
            HostSendWait();
            return;
        }
        if (kind == SabSmoke)
        {
            if (AtlasSmoke.HostTryStart()) _sabCooldownUntil = Time.time + 30f;
            HostSendWait();
            return;
        }
        if (kind != SabTrees || !Wald || Trees.Count > 0) { HostSendWait(); return; }
        _treesByImpostor = true;
        HostStartSab(kind, Mathf.Min(3, TreeSpots.Count));
        _sabCooldownUntil = Time.time + 30f;
        HostSendWait();
    }

    private static void HostStartSab(byte kind, int trees)
    {
        var idx = new List<int>();
        if (kind == SabTrees)
        {
            var pool = new List<int>();
            for (int i = 0; i < TreeSpots.Count; i++) if (!Trees.ContainsKey(i)) pool.Add(i);
            // Keep one path to the lookout open even when adding trees to an existing fall.
            if (Trees.ContainsKey(8)) pool.Remove(9);
            if (Trees.ContainsKey(9)) pool.Remove(8);
            for (int i = 0; i < trees && pool.Count > 0; i++)
            {
                int j = Random.Range(0, pool.Count);
                int tree = pool[j];
                idx.Add(tree);
                pool.RemoveAt(j);
                if (tree == 8) pool.Remove(9);
                if (tree == 9) pool.Remove(8);
            }
            foreach (var i in idx) TreeUntil[i] = Time.time + 45f;
        }
        ApplySabStart(kind, idx);
        Send(OpSabStart, w => { w.Write(kind); w.Write((byte)idx.Count); foreach (var i in idx) w.Write((byte)i); });
    }

    // Absenderpruefung: nur Sturmholz (keine andere Art weiterreichen), nur lebend, nicht im Vent und
    // in Reichweite des Stamms (Client: 1,9 um die Mitte, AtlasUse.HostNear gibt Spielraum fuer die Netzverzoegerung).
    private static void HostRepair(PlayerControl from, byte kind, byte arg)
    {
        if (kind != SabTrees || !Trees.TryGetValue(arg, out var tree) || tree == null) return;
        if (MeetingHud.Instance != null) return;
        if (!AtlasUse.HostNear(from, tree.transform.position, 1.9f))
        {
            AtlasPlugin.Logger.LogWarning($"{LogPrefix} repair from {(from != null ? from.PlayerId.ToString() : "?")} rejected: not at tree {arg}");
            return;
        }
        ApplySabEnd(kind, arg);
        Send(OpSabEnd, w => { w.Write(kind); w.Write(arg); });
    }

    /// <summary>Impostor-Knopf auf der Sabotage-Karte.</summary>
    public static void RequestSab(byte kind)
    {
        if (AmHost) HostSabRequest(PlayerControl.LocalPlayer, kind);
        else Send(OpSabReq, w => w.Write(kind));
    }

    // ------------------------------------------------------------------ Anwenden (alle Clients)

    private static void ApplyWeather(Weather w)
    {
        CurrentWeather = w;
        AtlasWeatherFx.SetWeather(w);
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} weather -> {w}");
    }

    private static void ApplyStrike(Vector2 p) => AtlasWeatherFx.Strike(p);

    private static void ApplySabStart(byte kind, List<int> idx)
    {
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} sabotage {kind} started ({idx.Count})");
        if (kind == SabTrees) foreach (var i in idx) SpawnTree(i);
    }

    private static void ApplySabEnd(byte kind, byte arg)
    {
        if (kind == SabTrees)
        {
            if (Trees.TryGetValue(arg, out var go) && go != null) Object.Destroy(go);
            Trees.Remove(arg); TreeUntil.Remove(arg);
        }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} sabotage {kind} ended ({arg})");
    }

    // ------------------------------------------------------------------ Sturmholz

    private static void SpawnTree(int i)
    {
        if (i < 0 || i >= TreeSpots.Count || Trees.ContainsKey(i) || _root == null) return;
        var s = TreeSpots[i];
        var go = new GameObject($"Atlas_Tree_{i}") { layer = 9 };
        go.transform.SetParent(_root, false);
        go.transform.position = new Vector3(s.C.x, s.C.y, (s.C.y + 0.36f) / 1000f - 0.001f);
        // Weg waagerecht -> Baum liegt senkrecht quer darueber
        go.transform.localEulerAngles = new Vector3(0, 0, s.Vertical ? 90f : 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AtlasAssets.TaskSprite("task_fallen_tree.png", 100f, new Vector2(0.5f, 0.5f));
        go.transform.localScale = new Vector3(s.Len / 4.2f, 1f, 1f);
        var col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(4.0f, 0.5f);
        // Steht jemand auf dem Weg, wo der Stamm faellt: erst auf seine Seite, dann der Kollider (AtlasBlockGuard)
        col.enabled = false;
        AtlasBlockGuard.ClearLocal(col, $"fallen tree {i}");
        col.enabled = true;
        Trees[i] = go;
    }

    /// <summary>Sichtfaktor fuer die Lichtberechnung (Wald-Nebel, Sturm).</summary>
    public static float VisionFactor(Vector2 pos)
    {
        float f = 1f;
        if (Wald)
        {
            f *= CurrentWeather == Weather.Fog ? 0.65f : CurrentWeather == Weather.Storm ? 0.85f : 1f;
            f *= AtlasLookout.VisionFactor;                       // Hochsitz: oben sieht man weiter
            f *= AtlasDusk.VisionFactor;                          // Daemmerung: nachts etwas weniger
        }
        if (Park) f *= AtlasParkWorld.VisionFactor(pos) * AtlasParkFun.VisionFactor;   // Riesenrad: oben weiter
        if (Museum) f *= AtlasPlanetarium.VisionFactor(pos);                          // Show: dunkle Kuppel
        var world = AtlasMuseumBuilder.D?.World;                                       // Karten anderer Plugins (API 2)
        if (world != null) { try { f *= world.VisionFactor(pos); } catch { } }
        return f;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.CalculateLightRadius))]
    internal static void ShipStatus_CalculateLightRadius_Postfix(ref float __result)
    {
        if (!AtlasMuseumBuilder.Active) return;
        var lp = PlayerControl.LocalPlayer;
        if (!Fast.Alive(lp)) return;
        __result *= VisionFactor(lp.GetTruePosition());
    }

    /// <summary>Regen und Sturm geben der Crew mehr Zeit gegen den Waldbrand (Countdown laeuft halb so schnell).</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(ReactorSystemType), nameof(ReactorSystemType.Deteriorate))]
    internal static void ReactorSystemType_Deteriorate_Prefix(ref float __0)
    {
        if (AtlasMuseumBuilder.Active && Wald && (CurrentWeather == Weather.Rain || CurrentWeather == Weather.Storm)) __0 *= 0.5f;
    }

    // ------------------------------------------------------------------ Welt-Reparaturen (Klick in der Welt)

    private static byte _pendingArg;
    public static bool IsWorldRepair(string name) => name == "sawlog";

    public static void RepairDone(string name)
    {
        byte kind = SabTrees, arg = _pendingArg;
        if (AmHost) HostRepair(PlayerControl.LocalPlayer, kind, arg);
        else Send(OpRepair, w => { w.Write(kind); w.Write(arg); });
    }

    private static void OpenRepair(string kind, byte arg)
    {
        if (Minigame.Instance != null || Camera.main == null) return;
        _pendingArg = arg;
        var go = new GameObject($"AtlasTask_{kind}") { layer = 5 };
        go.transform.SetParent(Camera.main.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, -50f);
        var mg = go.AddComponent<AtlasMinigame>();
        mg.TransType = TransitionType.SlideBottom;
        PlayerTask any = null;
        foreach (var t in PlayerControl.LocalPlayer.myTasks) if (t != null) { any = t; break; }
        mg.Begin(any);
    }

    private static TextMeshPro _hint;

    private static void ClickTick()
    {
        // Ohne Sturmholz nichts zu tun. Die Pruefung lief frueher ueber CanReach mit der EIGENEN Position als Station:
        // jeder Meter, den man ging, landete dadurch in der Liste der Use-Punkte (AtlasUse.NoteSpot, wird veroeffentlicht).
        if (Trees.Count == 0 || AtlasFrame.Me == null || !AtlasFrame.MeFree) { ShowHint(null, default); return; }
        var me = AtlasFrame.MePos;
        // naechstes reparierbares Objekt in Reichweite
        string kind = null; byte arg = 0; Vector2 at = default; float best = 1.9f;
        foreach (var kv in Trees)
        {
            if (!Fast.Alive(kv.Value)) continue;
            var tp = Fast.To2(kv.Value.transform.position);
            float d = Fast.Dist(me, tp);
            if (d < best) { best = d; kind = "sawlog"; arg = (byte)kv.Key; at = tp; }
        }
        ShowHint(kind, at);
        if (kind == null) return;
        byte a = arg;
        AtlasUse.Offer("SAW", "task_saw.png", () => OpenRepair("sawlog", a));
        if (!Input.GetMouseButtonDown(0) || Camera.main == null) return;
        Vector2 click = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        if (Fast.Dist(click, at) < 1.6f) OpenRepair(kind, arg);
    }

    private static bool _hintShown;

    private static void ShowHint(string kind, Vector2 at)
    {
        if (kind == null)
        {
            if (_hintShown && Fast.Alive(_hint)) _hint.gameObject.SetActive(false);
            _hintShown = false;
            return;
        }
        if (!Fast.Alive(_hint) && _root != null)
        {
            _hintShown = false;
            var go = new GameObject("Atlas_Hint") { layer = 11 };
            go.transform.SetParent(_root, false);
            _hint = go.AddComponent<TextMeshPro>();
            var src = HudManager.Instance != null ? HudManager.Instance.GetComponentInChildren<TextMeshPro>(true) : null;
            if (src != null) { _hint.font = src.font; _hint.fontSharedMaterial = src.fontSharedMaterial; }
            _hint.fontSize = 2.2f; _hint.alignment = TextAlignmentOptions.Center; _hint.enableWordWrapping = false;
            _hint.color = Fast.Rgba(1f, 0.9f, 0.4f);
            _hint.rectTransform.sizeDelta = Fast.V2(5f, 1f);
            var hmr = go.GetComponent<MeshRenderer>(); if (hmr != null) hmr.sortingOrder = 200;   // ueber Nebel/Wetter
        }
        if (!Fast.Alive(_hint)) return;
        if (!_hintShown) { _hintShown = true; _hint.gameObject.SetActive(true); _hint.text = "USE TO SAW"; }
        _hint.transform.position = Fast.V3(at.x, at.y + 1.1f, -2f);
    }

    // ------------------------------------------------------------------ Laserschranken (Museum)

    // Laserstrahl = gestrecktes weisses Sprite mit dem Sicht-Material der Karte (AtlasMuseumBuilder.Mask):
    // ausserhalb des eigenen Lichtkegels dunkelt es ab wie Boden und Moebel. Der LineRenderer von frueher
    // trug Sprites-Default und war ueberall sichtbar; sein Aufblitzen beim Durchlaufen verriet Bewegungen
    // hinter Waenden (Review 09.10.). Das Aufblitzen zeigt jeder Client zusaetzlich nur, wenn die Schranke
    // in seiner Sicht liegt.
    private sealed class Laser
    {
        public Vector2 A, B;
        public string Label;
        public SpriteRenderer R;
        public float Flash;
        public Color Shown;
    }
    private static readonly List<Laser> Lasers = new();
    private static readonly List<(float T, string Label)> LaserLog = new();
    private static readonly Dictionary<byte, Vector2> LastPos = new();

    private static void BuildLasers()
    {
        var D = AtlasMuseumBuilder.D;
        var slots = new List<(AtlasMuseumLayout.DoorSlot S, bool V)>();
        foreach (var s in D.VerticalDoors) slots.Add((s, true));
        foreach (var s in D.HorizontalDoors) slots.Add((s, false));
        var white = AtlasAssets.TaskSprite("task_white.png", 100f, new Vector2(0.5f, 0.5f));
        if (white == null) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} lasers: no sprite"); return; }
        float unit = white.bounds.size.x;
        // Der Welt-Knoten haengt am Schiff (1,2-fach skaliert): eigener Knoten mit Gegenmassstab, damit Meter Meter sind
        var holder = new GameObject("Atlas_Lasers") { layer = 11 };
        holder.transform.SetParent(_root, false);
        var ls = _root.lossyScale;
        holder.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
        holder.transform.position = Vector3.zero;
        // jede zweite Tuer bekommt eine Schranke (sonst waere das Museum ein Lasergitter)
        for (int i = 0; i < slots.Count; i += 2)
        {
            var (s, v) = slots[i];
            var half = v ? new Vector2(0f, s.Length / 2f) : new Vector2(s.Length / 2f, 0f);
            var a = s.Center - half; var b = s.Center + half;
            var go = new GameObject($"Atlas_Laser_{i}") { layer = 11 };
            go.transform.SetParent(holder.transform, false);
            // knapp ueber dem Boden (z 9), hinter Spielern und Moebeln: der Strahl liegt in Kniehoehe im Durchgang
            go.transform.position = new Vector3(s.Center.x, s.Center.y, 8.4f);
            go.transform.localScale = v ? new Vector3(0.05f / unit, s.Length / unit, 1f) : new Vector3(s.Length / unit, 0.05f / unit, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = white;
            AtlasMuseumBuilder.Mask(sr);
            sr.color = new Color(1f, 0.1f, 0.1f, 0.35f);
            Lasers.Add(new Laser { A = a, B = b, Label = RoomName(s.Center), R = sr });
        }
    }

    /// <summary>Liegt die Schranke in der Sicht des lokalen Spielers? Gleiche Regel wie die Sichtbarkeit von
    /// Spielern: im Lichtradius und keine Schattenkante dazwischen. Geister sehen alles.</summary>
    private static bool LaserVisible(Vector2 a, Vector2 b)
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null || lp.Data == null) return false;
        if (lp.Data.IsDead) return true;
        var me = lp.GetTruePosition();
        float r;
        try { r = ShipStatus.Instance != null ? ShipStatus.Instance.CalculateLightRadius(lp.Data) : 3f; } catch { r = 3f; }
        for (int k = 0; k < 3; k++)
        {
            var p = Fast.V2(a.x + (b.x - a.x) * k * 0.5f, a.y + (b.y - a.y) * k * 0.5f);
            if (Fast.Dist(me, p) > r) continue;
            if (!PhysicsHelpers.AnythingBetween(me, p, Constants.ShadowMask, false)) return true;
        }
        return false;
    }

    private static string RoomName(Vector2 p)
    {
        string best = "Hall"; float bd = float.MaxValue;
        foreach (var r in AtlasMuseumBuilder.D.Rooms)
        {
            var c = Vector2.zero; foreach (var q in r.Area) c += q; c /= r.Area.Length;
            float d = Vector2.Distance(c, p);
            if (d < bd) { bd = d; best = r.Name; }
        }
        return best;
    }

    private static void LaserTick(float dt)
    {
        if (Lasers.Count == 0) return;
        float now = AtlasFrame.Now;
        var players = AtlasFrame.Players;
        int n = AtlasFrame.PlayerCount;
        for (int k = 0; k < n; k++)
        {
            ref var pl = ref players[k];
            if (pl.Dead || pl.InVent) continue;
            var p = pl.Pos;
            if (LastPos.TryGetValue(pl.Id, out var prev))
            {
                if (prev.x == p.x && prev.y == p.y) continue;             // steht: kreuzt nichts
                if (Fast.Within(prev, p, 3f))
                    for (int i = 0; i < Lasers.Count; i++)
                    {
                        var l = Lasers[i];
                        if (!Fast.Cross(prev, p, l.A, l.B)) continue;
                        l.Flash = 1f;
                        LaserLog.Add((now, l.Label));
                        if (LaserLog.Count > 20) LaserLog.RemoveAt(0);
                    }
            }
            LastPos[pl.Id] = p;
        }
        for (int i = 0; i < Lasers.Count; i++)
        {
            var l = Lasers[i];
            float f = l.Flash = Mathf.Max(0f, l.Flash - dt);
            // Aufblitzen nur, wenn ich die Schranke sehe; ausser Sicht verfaellt der Blitz ungesehen
            float shown = f > 0f && LaserVisible(l.A, l.B) ? f : 0f;
            float a = 0.25f + 0.1f * Mathf.Sin(now * 3f + i) + shown * 0.7f;
            // das ruhige Atmen erst schreiben, wenn es eine 8-Bit-Stufe ausmacht
            float g = 0.1f + shown * 0.4f;
            if (Mathf.Abs(a - l.Shown.a) < 0.004f && Mathf.Abs(g - l.Shown.g) < 0.002f) continue;
            l.Shown = Fast.Rgba(1f, g, 0.1f, a);
            if (Fast.Alive(l.R)) l.R.color = l.Shown;
        }
    }

    // ------------------------------------------------------------------ Kamera-Minispiel: Bildausschnitt

    /// <summary>AtlasMapDef.CameraZoom: die Kameras des Minispiels rendern in dessen RenderTextures; ihre Groesse
    /// einmal beim Oeffnen mit dem Faktor der Karte multiplizieren (jede Oeffnung legt neue Kameras an).</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(SurveillanceMinigame), nameof(SurveillanceMinigame.Begin))]
    internal static void SurveillanceMinigame_Begin_Postfix(SurveillanceMinigame __instance)
    {
        try
        {
            float zoom = AtlasMuseumBuilder.D != null ? AtlasMuseumBuilder.D.CameraZoom : 1f;
            if (!AtlasMuseumBuilder.Active || __instance == null || __instance.textures == null || Mathf.Approximately(zoom, 1f)) return;
            var targets = new HashSet<IntPtr>();
            foreach (var t in __instance.textures) if (t != null) targets.Add(t.Pointer);
            int n = 0;
            foreach (var cam in Camera.allCameras)
            {
                if (cam == null || cam.targetTexture == null || !targets.Contains(cam.targetTexture.Pointer)) continue;
                cam.orthographicSize *= zoom;
                n++;
            }
            AtlasPlugin.Logger.LogInfo($"[Atlas/World] surveillance: {n} camera(s) zoomed x{zoom:F2}");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/World] surveillance zoom: {e.Message}"); }
    }

    // ------------------------------------------------------------------ Kamera-Minispiel: Laserprotokoll

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SurveillanceMinigame), nameof(SurveillanceMinigame.Update))]
    internal static void SurveillanceMinigame_Update_Postfix(SurveillanceMinigame __instance)
    {
        if (!AtlasMuseumBuilder.Active || __instance == null || Lasers.Count == 0) return;
        try
        {
            // am Minispiel selbst suchen statt cachen: jede Oeffnung ist eine neue Instanz
            // unter "Viewables" wie TORs Nachtsicht-Overlays
            var parent = __instance.Viewables != null ? __instance.Viewables.transform : __instance.transform;
            // Viewables ist beim ersten Frame noch inaktiv; TextMeshPro wirft dort beim Setzen der Schrift
            // (Autotest 09.10.). Erst anlegen, wenn das Minispiel steht.
            if (!parent.gameObject.activeInHierarchy) return;
            var holder = parent.Find("Atlas_SurvLog");
            TextMeshPro text;
            if (holder == null)
            {
                var go = new GameObject("Atlas_SurvLog") { layer = __instance.gameObject.layer };
                go.transform.SetParent(parent, false);
                // Das Minispiel hat einen bildschirmgrossen Verlauf "FillQuad" (z -60, fast durchsichtig), der in den
                // Tiefenpuffer schreibt. Was mit hoeherer Order danach gezeichnet wird und dahinter liegt, faellt im
                // Tiefentest weg: so war das Protokoll seit 0.3.0.3 nie zu sehen (Diagnose 09.10.). Also knapp davor.
                float z = __instance.transform.position.z - 10.5f;
                foreach (var r in __instance.GetComponentsInChildren<MeshRenderer>(true))
                    if (r != null && r.name == "FillQuad") { z = Mathf.Min(z, r.transform.position.z - 0.5f); break; }
                var basePos = __instance.transform.position;
                go.transform.position = Fast.V3(basePos.x, basePos.y - 1.72f, z);
                // dunkler Streifen unter dem Monitor: die Tastatur darunter ist fast weiss
                // Das Minispiel zeichnet auf eigener Sortierebene: Ebene + hoechste Order uebernehmen,
                // sonst liegt das Protokoll hinter Monitor und Tisch (Autotest 23.09.)
                int layerId = 0, top = 0;
                foreach (var r in __instance.GetComponentsInChildren<SpriteRenderer>(true))
                    if (r != null && r.sortingOrder >= top) { top = r.sortingOrder; layerId = r.sortingLayerID; }
                var bar = MatchKit.Box(go.transform, Fast.Zero2, Fast.V2(7.6f, 0.34f), Fast.Rgba(0.04f, 0.06f, 0.05f, 0.92f), 0);
                bar.sortingLayerID = layerId; bar.sortingOrder = top + 1;
                var tgo = new GameObject("text") { layer = go.layer };
                tgo.transform.SetParent(go.transform, false);
                tgo.transform.localPosition = Fast.V3(0f, 0f, -0.05f);
                text = tgo.AddComponent<TextMeshPro>();
                var src = HudManager.Instance != null ? HudManager.Instance.GetComponentInChildren<TextMeshPro>(true) : null;
                if (src != null) { text.font = src.font; text.fontSharedMaterial = src.fontSharedMaterial; }
                text.fontSize = 1.5f; text.alignment = TextAlignmentOptions.Center; text.enableWordWrapping = false;
                text.color = Fast.Rgba(0.55f, 1f, 0.6f);
                text.rectTransform.sizeDelta = Fast.V2(7.4f, 0.4f);
                var mr = tgo.GetComponent<MeshRenderer>(); if (mr != null) { mr.sortingLayerID = layerId; mr.sortingOrder = top + 2; }
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} laser log on sorting layer {layerId}, order {top + 1}");
            }
            else text = holder.GetComponentInChildren<TextMeshPro>();
            if (text == null) return;
            // Der Text zeigt ganze Sekunden: viermal in der Sekunde neu zusammensetzen reicht (Bildstoerung sofort)
            if (holder != null && Time.time < _survNext && __instance.isStatic == _survStatic) return;
            _survNext = Time.time + 0.25f; _survStatic = __instance.isStatic;
            // Comms down: the cameras show static, so does the log (audit 04.10.: it stayed readable)
            bool noSignal = __instance.isStatic;
            try { var c = SabKit.Sys<HudOverrideSystemType>(SystemTypes.Comms); noSignal |= c != null && c.IsActive; } catch { }
            if (noSignal) { text.text = "LASER LOG:  NO SIGNAL"; return; }
            var parts = new List<string>();
            for (int i = LaserLog.Count - 1; i >= 0 && parts.Count < 4; i--)
            {
                float ago = Time.time - LaserLog[i].T;
                if (ago > 90f) break;
                parts.Add($"{LaserLog[i].Label} {Mathf.FloorToInt(ago)}s");
            }
            text.text = parts.Count > 0 ? "LASER LOG:  " + string.Join("  |  ", parts) : "LASER LOG:  no trips";
        }
        catch (Exception e)
        {
            // frueher ein leeres catch: ein Fehler hier liess das Protokoll still verschwinden
            if (Time.time >= _survWarnAt) { _survWarnAt = Time.time + 10f; AtlasPlugin.Logger.LogWarning($"{LogPrefix} laser log: {e}"); }
        }
    }

    private static float _survWarnAt, _survNext;
    private static bool _survStatic;

    // ------------------------------------------------------------------ Sabotage-Karte: neue Knoepfe

    private static readonly List<(ButtonBehavior B, SpriteRenderer R, byte Kind)> MapButtons = new();

    public static void AddMapButtons(MapBehaviour copy, Func<Vector2, Vector3> mapWorld)
    {
        MapButtons.Clear();
        int made = 0;
        try
        {
            var ov = copy != null ? copy.infectedOverlay : null;
            if (ov == null || ov.rooms == null) return;
            SpriteRenderer template = null;
            foreach (var r in ov.rooms) if (r != null && r.special != null) { template = r.special; break; }
            if (template == null) return;
            var D = AtlasMuseumBuilder.D;
            var list = new List<(byte Kind, Vector2 W, string Icon, float Scale)>();
            if (Wald && TreeSpots.Count > 0) list.Add((SabTrees, TreeSpots[0].C, "task_fallen_tree.png", 0.16f));
            if (Park) list.Add((AtlasParkWorld.SabRide, AtlasParkWorld.RideButtonSpot(), "task_button.png", 0.45f));
            if (Museum) list.Add((SabRex, AtlasMuseumLayout.RexMapButton, "task_museum_dino.png", 0.2f));
            if (AtlasTicket.Available) list.Add((SabTicket, D.TicketButton, AtlasTicket.Icon, 0.2f));
            if (AtlasRunaway.Available) list.Add((SabRunaway, D.RunawayButton, AtlasAssets.TaskArtExists(AtlasRunaway.Icon) ? AtlasRunaway.Icon : "task_button.png", 0.2f));
            if (AtlasSmoke.Available) list.Add((SabSmoke, D.SmokeButton, AtlasAssets.TaskArtExists(AtlasSmoke.Icon) ? AtlasSmoke.Icon : "task_button.png", 0.2f));
            foreach (var (kind, w, icon, scale) in list)
            {
                var go = Object.Instantiate(template.gameObject, ov.transform);
                go.name = $"Atlas_Sab_{kind}";
                var p = mapWorld(w);
                go.transform.position = new Vector3(p.x, p.y, template.transform.position.z);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = AtlasAssets.TaskSprite(icon, 100f, new Vector2(0.5f, 0.5f));
                go.transform.localScale = Vector3.one * scale / Mathf.Max(0.01f, ov.transform.lossyScale.x);
                var bb = go.GetComponent<ButtonBehavior>();
                if (bb == null) continue;
                FitClickArea(go, bb, sr, kind);
                // die Vanilla-Aktion (persistenter Aufruf der Vorlage) loeschen; der eigene Klick kommt erst
                // beim Oeffnen dazu (BindMapButtons), siehe dort
                bb.OnClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                made++;
            }
            AtlasPlugin.Logger.LogInfo($"{LogPrefix} {made} sabotage map button(s)");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} map buttons: {e.Message}"); }
    }

    /// <summary>
    /// `copy` in AddMapButtons ist nur die VORLAGE (ShipStatus.MapPrefab); die sichtbare Karte ist ein
    /// Instantiate davon. Per AddListener gesetzte Laufzeit-Listener kopiert Unity dabei nicht mit, der
    /// sichtbare Knopf hatte also ein leeres OnClick (Playtest 25.09.: T. rex nicht ausloesbar, im Log
    /// kein Klick; der Autotest "sabtap" rief den Vorlagen-Knopf direkt auf und war deshalb gruen).
    /// Deshalb bei jedem Oeffnen die Knoepfe der angezeigten Karte verdrahten.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(MapBehaviour), nameof(MapBehaviour.Show))]
    internal static void MapBehaviour_Show_Postfix(MapBehaviour __instance)
    {
        if (!AtlasMuseumBuilder.Active || __instance == null) return;
        try { BindMapButtons(__instance); }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} bind map buttons: {e.Message}"); }
    }

    private static void BindMapButtons(MapBehaviour map)
    {
        MapButtons.Clear();
        var ov = map.infectedOverlay;
        if (ov == null) return;
        for (int i = 0; i < ov.transform.childCount; i++)
        {
            var t = ov.transform.GetChild(i);
            if (!t.name.StartsWith("Atlas_Sab_", StringComparison.Ordinal)) continue;
            if (!byte.TryParse(t.name.Substring("Atlas_Sab_".Length), out byte kind)) continue;
            var bb = t.GetComponent<ButtonBehavior>();
            var sr = t.GetComponent<SpriteRenderer>();
            if (bb == null) continue;
            var box = t.GetComponent<BoxCollider2D>();
            if (box != null) bb.colliders = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Collider2D>(new Collider2D[] { box });
            bb.OnClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            byte k = kind;
            bb.OnClick.AddListener((Action)(() =>
            {
                AtlasPlugin.Logger.LogInfo($"{LogPrefix} map button {k} clicked");
                RequestSab(k);
            }));
            MapButtons.Add((bb, sr, kind));
        }
    }

    /// <summary>
    /// Der Klon behaelt den Collider des Vanilla-Knopfs (0,6er-Kreis/Box) und schrumpft mit der Klon-Skalierung,
    /// das eigene Bild ist aber mehrere Einheiten breit: der T. rex war nur auf einem Punkt in den Rippen
    /// anklickbar (Playtest 25.09., im Log kein einziger Klick). Klickflaeche deshalb auf das Bild ziehen.
    /// </summary>
    private static void FitClickArea(GameObject go, ButtonBehavior bb, SpriteRenderer sr, byte kind)
    {
        if (sr == null || sr.sprite == null) return;
        var b = sr.sprite.bounds;   // lokale Einheiten des Knopfs
        var old = go.GetComponents<Collider2D>();
        string before = "";
        foreach (var c in old)
        {
            var wb = c.bounds;
            before += $"{c.GetIl2CppType().Name} {wb.size.x:F2}x{wb.size.y:F2} ";
            c.enabled = false;
        }
        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(b.size.x * 0.9f, b.size.y * 0.9f);
        box.offset = b.center;
        box.isTrigger = old.Length > 0 && old[0].isTrigger;
        bb.colliders = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Collider2D>(new Collider2D[] { box });
        var ab = box.bounds;
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} map button {kind}: click area {before.Trim()} -> box {ab.size.x:F2}x{ab.size.y:F2} " +
            $"(image {sr.bounds.size.x:F2}x{sr.bounds.size.y:F2})");
    }

    private static void MapButtonTick()
    {
        // Die Knoepfe sieht nur, wer die Sabotage-Karte offen hat
        if (MapButtons.Count == 0) return;
        var map = MapBehaviour.Instance;
        if (!Fast.Alive(map) || !map.IsOpen) return;
        bool host = AtlasFrame.AmHost;
        float now = AtlasFrame.Now;
        bool cooling = now < (host ? _sabCooldownUntil : _waitUntil) || AtlasFrame.Critical || VanillaSabBlocks();
        float rexLeft = host ? AtlasRex.CooldownLeft : _rexWaitUntil - now;
        bool active = Trees.Count > 0 || AtlasParkWorld.EventActive || AtlasRex.Active || AtlasTicket.Active || AtlasRunaway.Active || AtlasSmoke.Active;
        foreach (var (b, r, kind) in MapButtons)
        {
            if (!Fast.Alive(r)) continue;
            bool wait = cooling || (kind == SabRex && rexLeft > 0f);
            r.color = active ? Fast.Rgba(1f, 0.4f, 0.4f) : wait ? Fast.Rgba(0.5f, 0.5f, 0.5f) : Fast.White;
        }
    }

    // ------------------------------------------------------------------ Diagnose (AtlasTasks, "world:<was>")

    public static string DiagState() =>
        $"weather {CurrentWeather}, trees {Trees.Count}, lasers {Lasers.Count}, log {LaserLog.Count}; {AtlasStairs.DiagState()}" +
        (Park ? "; " + AtlasParkWorld.DiagState() + "; " + AtlasParkFun.DiagState() : "") + (Museum ? "; " + AtlasRex.DiagState() + "; " + AtlasPlanetarium.DiagState() : "") + (Wald ? "; " + AtlasDusk.DiagState() + "; " + AtlasFerry.Find("canoe")?.DiagState() : "") + (AtlasTicket.Available ? "; " + AtlasTicket.DiagState() : "") + (AtlasRunaway.Available ? "; " + AtlasRunaway.DiagState() + "; " + AtlasTrainWorld.DiagState() : "") + (AtlasSmoke.Available ? "; " + AtlasSmoke.DiagState() : "");

    private static void Snap(Vector2 p)
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp != null) lp.NetTransform.RpcSnapTo(p);
    }

    public static void Diag(string what)
    {
        var D = AtlasMuseumBuilder.D;
        void Weather(Weather w) { _weatherUntil = Time.time + 120f; ApplyWeather(w); Send(OpWeather, x => x.Write((byte)w)); }
        switch (what)
        {
            case "clear": Weather(AtlasWorld.Weather.Clear); break;
            case "rain": Weather(AtlasWorld.Weather.Rain); break;
            case "fog": Weather(AtlasWorld.Weather.Fog); break;
            case "storm": Weather(AtlasWorld.Weather.Storm); _nextStrike = Time.time + 1f; break;
            case "strike":
                ApplyStrike(PlayerControl.LocalPlayer.GetTruePosition() + new Vector2(2f, 1f));
                break;
            case "fire":
                ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Sabotage, (byte)SystemTypes.Reactor);
                foreach (var r in D.Rooms)
                    if (r.Room == SystemTypes.Reactor) { var c = Vector2.zero; foreach (var q in r.Area) c += q; Snap(c / r.Area.Length); }
                break;
            case "firestorm":
                // Waldbrand + Licht gleichzeitig (seit 04.10. legt der Blitz keinen Brand mehr; die
                // Diagnose prueft nur noch, dass beide Sabotagen nebeneinander funktionieren)
                ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Sabotage, (byte)SystemTypes.Electrical);
                Weather(AtlasWorld.Weather.Storm);
                ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Reactor, ReactorSystemType.StartCountdown);
                break;
            // Park (AtlasParkWorld): Fahrgeschaefte sofort, Spieler an eine Stelle mit Blick darauf
            case "coaster": Snap(new Vector2(12.1f, 5.2f)); AtlasParkWorld.DiagStart(AtlasParkWorld.Ev.Coaster); break;
            case "carousel": Snap(new Vector2(-15.25f, 7.2f)); AtlasParkWorld.DiagStart(AtlasParkWorld.Ev.Carousel); break;
            case "ghost":
                Snap(new Vector2(-14.5f, -13.4f));   // Werkstatt: Tunnelausgang + Foto-Monitor
                AtlasParkWorld.DiagDummyInGhost();
                AtlasParkWorld.DiagStart(AtlasParkWorld.Ev.GhostFlash);
                break;
            case "flume": Snap(new Vector2(18.0f, -6.2f)); AtlasParkWorld.DiagStart(AtlasParkWorld.Ev.Flume); break;
            case "jam": Snap(new Vector2(0f, -4.8f)); AtlasParkWorld.DiagStart(AtlasParkWorld.Ev.TurnstileJam); break;
            case "oneway": AtlasParkWorld.DiagOneWay(); break;
            case "guard": AtlasParkWorld.DiagGuard(); break;
            // Lichtebene: bei einer Laterne stehen (an), dann Park Blackout ausloesen (aus, Neon bleibt)
            case "lamps": Snap(AtlasParkWorldData.Lamps[2] + new Vector2(0f, -1.2f)); break;
            case "blackout":
                Snap(AtlasParkWorldData.Lamps[2] + new Vector2(0f, -1.2f));
                ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Sabotage, (byte)SystemTypes.Electrical);
                break;
            case "trees":
                HostStartSab(SabTrees, 3);
                if (Trees.Count > 0) foreach (var kv in Trees) { Snap((Vector2)kv.Value.transform.position + new Vector2(0f, -1.2f)); break; }
                break;
            case "saw":
                foreach (var kv in Trees) { AtlasMinigame.DiagAuto = true; OpenRepair("sawlog", (byte)kv.Key); break; }
                break;
            case "sabmap":
                // Testspieler zum Impostor machen und die Sabotage-Karte oeffnen (Kartenknoepfe sehen)
                RoleManager.Instance.SetRole(PlayerControl.LocalPlayer, AmongUs.GameOptions.RoleTypes.Impostor);
                HudManager.Instance.ToggleMapVisible(new MapOptions { Mode = MapOptions.Modes.Sabotage });
                break;
            case "sabtap":
                // Knopf der ANGEZEIGTEN Karte (MapButtons wird beim Oeffnen neu verdrahtet): erst pruefen, ob
                // Punkte auf dem Bild seinen Collider treffen, dann wie ein Klick ausloesen, dann Karte zu
                foreach (var (b, r, kind) in MapButtons)
                {
                    if (b == null || r == null) continue;
                    var bo = r.bounds;
                    int hits = 0, tried = 0;
                    foreach (var f in new[] { new Vector2(0f, 0f), new Vector2(-0.35f, 0f), new Vector2(0.35f, 0f), new Vector2(0f, -0.3f), new Vector2(0f, 0.3f) })
                    {
                        var pt = (Vector2)bo.center + new Vector2(bo.size.x * f.x, bo.size.y * f.y);
                        tried++;
                        foreach (var c in Physics2D.OverlapPointAll(pt))
                            if (c != null && c.gameObject == b.gameObject) { hits++; break; }
                    }
                    bool live = MapBehaviour.Instance != null && b.transform.IsChildOf(MapBehaviour.Instance.transform);
                    AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag sabtap: button {kind} on shown map {live}, image hits {hits}/{tried}");
                    b.OnClick.Invoke();
                    break;
                }
                if (MapBehaviour.Instance != null) MapBehaviour.Instance.Close();
                break;
            case "laser":
                if (Lasers.Count > 0)
                {
                    var l = Lasers[0];
                    var mid = (l.A + l.B) / 2f;
                    var n = new Vector2(-(l.B - l.A).y, (l.B - l.A).x).normalized;
                    LastPos[PlayerControl.LocalPlayer.PlayerId] = mid - n * 0.6f;
                    Snap(mid + n * 0.6f);
                }
                break;
            case "cams": AtlasMapShot.OpenCamerasForDiag(); break;
            // Raketen wie von einem anderen Mod aus (AtlasFireworkShow), Foto nach 1,5 s
            case "rockets":
                var at = PlayerControl.LocalPlayer.GetTruePosition();
                AtlasFireworkShow.Rocket(at + new Vector2(-2.2f, 1.2f), 1.6f, null, 0.12f, 0f);
                AtlasFireworkShow.Rocket(at + new Vector2(2.2f, 1.6f), 1.2f, Color.cyan, 0.12f, 3f);
                AtlasFireworkShow.Rocket(at + new Vector2(0.2f, 1.9f), 1.8f, null, 0.12f, 1.5f);
                break;
            // Museum-Sabotage "Rex erwacht": rex, rexmusic, rexlight, rexboth, rexlose (AtlasRex.Diag)
            case var r when r.StartsWith("rex", StringComparison.Ordinal) || r == "arrowinfo": AtlasRex.Diag(r, Snap); break;
            // Zug-Sabotage "Conductor's Round": ticket, ticketstamp, ticketlose (AtlasTicket.Diag)
            case var tk when tk.StartsWith("ticket", StringComparison.Ordinal): AtlasTicket.Diag(tk, Snap); break;
            // Zug-Sabotagen: runaway, runawaybrake, runawaywheel, runawayboth, runawaylose; smoke, smokehatch, smokeall, smokelose
            case var ra when ra.StartsWith("runaway", StringComparison.Ordinal): AtlasRunaway.Diag(ra, Snap); break;
            case var sm when sm.StartsWith("smoke", StringComparison.Ordinal): AtlasSmoke.Diag(sm, Snap); break;
            // Forest-Hochsitz: lookoutbase, lookout1..3 (Sichtstufen), lookoutdown, lookoutdummy (AtlasLookout.Diag)
            case var l when l.StartsWith("lookout", StringComparison.Ordinal): AtlasLookout.Diag(l, Snap); break;
            // Park-Attraktionen: funlukas, funlukasmap, funcostume, funcostumedummy, funwheel, funwheeldummy,
            // funshuttle, funshuttleback (AtlasParkFun.Diag)
            case var f when f.StartsWith("fun", StringComparison.Ordinal): AtlasParkFun.Diag(f, Snap); break;
            case "canoe": AtlasFerry.Find("canoe")?.Diag(0, Snap); break;
            // Treppen: stairs, stairsback, stairs:2, stairsback:2 (AtlasStairs.Diag)
            case var st when st.StartsWith("stairs", StringComparison.Ordinal): AtlasStairs.Diag(st, Snap); break;
            case "canoeback": AtlasFerry.Find("canoe")?.Diag(1, Snap); break;
            case "dusk":
                AtlasDusk.DiagAdvance(400f);
                if (AtlasMuseumBuilder.RoomCenters.TryGetValue(SystemTypes.Weapons, out var hs)) Snap(hs + new Vector2(-2f, -1.5f));
                break;
            case "gallery":
                Snap(AtlasMuseumData.PortraitEyes[0] + new Vector2(-2.5f, -2.2f));
                break;
            case "gallery2":
                Snap(AtlasMuseumData.PortraitEyes[0] + new Vector2(1.2f, -1.6f));
                break;
            case "planetarium":
                if (AtlasMuseumBuilder.RoomCenters.TryGetValue(SystemTypes.Nav, out var pc)) Snap(pc + new Vector2(1.5f, -1.5f));
                AtlasPlanetarium.Start();
                break;
        }
        _sabCooldownUntil = 0f;
        // Diagnose: auch die gemeinsame Vanilla-Abklingzeit freigeben, die jetzt jede Atlas-Sabotage achtet
        try { var sab = SabKit.Sys<SabotageSystemType>(SystemTypes.Sabotage); if (sab != null && AmHost && !sab.AnyActive) { sab.Timer = 0f; sab.IsDirty = true; } } catch { }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} diag {what}: {DiagState()}");
    }

    // ------------------------------------------------------------------ Takt

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void HudManager_Update_Postfix()
    {
        if (!AtlasMuseumBuilder.Active || !Fast.Alive(_root)) return;
        AtlasFrame.InTick = true;
        try { Ticks(); } finally { AtlasFrame.InTick = false; }
    }

    private static void Ticks()
    {
        // Je Takt ein eigenes try: wirft ein frueher Takt, laufen die spaeteren (bis AtlasUse.Commit) trotzdem.
        // Lambdas ohne Capture (dt liegt im Feld _dt), damit pro Frame nichts allokiert wird.
        _dt = AtlasFrame.Dt;
        Run("guard", () => AtlasBlockGuard.Track());
        Run("host", () => HostTick());
        Run("laser", () => LaserTick(_dt));
        Run("p13", () => AtlasScanner.Tick(_dt));
        Run("p13", () => AtlasLanterns.Tick(_dt));
        Run("click", () => ClickTick());
        Run("mapbutton", () => MapButtonTick());
        Run("weather", () => AtlasWeatherFx.Tick(_dt, Wald));
        Run("park", () => AtlasParkWorld.Tick(_dt));
        Run("parkfun", () => { if (Park) AtlasParkFun.Tick(_dt); });
        Run("fireworks", () => AtlasFireworks.Tick(_dt));
        Run("planetarium", () => AtlasPlanetarium.Tick(_dt));
        Run("dusk", () => AtlasDusk.Tick(_dt));
        Run("birds", () => AtlasBirds.Tick(_dt));
        Run("gallery", () => AtlasGallery.Tick(_dt));
        Run("ferry", () => AtlasFerry.TickAll(_dt));               // Pendelwagen (Park), Kanu (Wald)
        Run("rex", () => AtlasRex.Tick(_dt));
        Run("ticket", () => AtlasTicket.Tick(_dt));
        Run("runaway", () => AtlasRunaway.Tick(_dt));
        Run("smoke", () => AtlasSmoke.Tick(_dt));
        Run("lookout", () => AtlasLookout.Tick(_dt));
        Run("stairs", () => AtlasStairs.Tick(_dt));
        var world = AtlasMuseumBuilder.D?.World;                   // Karten anderer Plugins (API 2)
        if (world != null)
        {
            try { world.Tick(_dt); }
            catch (Exception e) { if (_worldErrors++ < 5) AtlasPlugin.Logger.LogWarning($"{LogPrefix} map world tick: {e}"); }
        }
        Run("use", () => AtlasUse.Commit());                       // nach allen Mechaniken, die den Knopf anbieten
    }

    private static int _worldErrors;
    private static float _dt;
    // Warnung je Takt hoechstens alle 5 s (vorher jeden Frame ungedrosselt).
    private static readonly Dictionary<string, float> _tickWarnAt = new();

    private static void Run(string name, Action tick)
    {
        try { tick(); }
        catch (Exception e)
        {
            float now = Time.realtimeSinceStartup;
            if (_tickWarnAt.TryGetValue(name, out float last) && now - last < 5f) return;
            _tickWarnAt[name] = now;
            AtlasPlugin.Logger.LogWarning($"{LogPrefix} tick {name}: {e}");
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.OnDestroy))]
    internal static void ShipStatus_OnDestroy_Postfix()
    {
        var world = AtlasMuseumBuilder.D?.World;
        if (world != null) { try { world.OnDestroy(); } catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} map world OnDestroy: {e.Message}"); } }
        _worldErrors = 0;
        Reset();
        MapButtons.Clear();
        AtlasFrame.Reset();
    }
}
