// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasAutoFreeplay - nur fuer Autotests: sind Diagnostics.TaskTest UND Diagnostics.ForceMap gesetzt,
// startet Atlas nach dem EOS-Login selbst einen Freeplay (Skeld, die ForceMap baut daraus die Karte).
// Vorher hing das am Nightfall Survey Tool (AutoStartMap); ist das deaktiviert, blieb der Test im
// Hauptmenue stehen (23.09.). Verfahren wie dort: Login abwarten, Popover samt Vorfahren aktivieren,
// FreeplayPopover.PlayMap. Einmal pro Prozess; ohne beide Einstellungen passiert nichts.

using System;
using System.Collections;
using BepInEx.Unity.IL2CPP.Utils;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

[HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
internal static class AtlasAutoFreeplay
{
    private static bool _fired;

    // Mehrere Autotests gleichzeitig (11.12.): Freeplay bindet seinen lokalen Server fest an UDP 22023, ein zweites Spiel
    // bleibt deshalb vor dem Kartenbau stehen. Setzt der Testlaeufer ATLAS_TEST_PORT, ziehen Server und Client dieses
    // Laufs auf den Port um. Ohne die Variable wird nichts gepatcht.
    private static readonly int TestPort = ReadTestPort();

    private static int ReadTestPort()
    {
        try { return int.TryParse(Environment.GetEnvironmentVariable("ATLAS_TEST_PORT"), out int p) && p > 1024 && p < 65536 ? p : 0; }
        catch { return 0; }
    }

    private static void ServerPortPrefix(InnerNet.InnerNetServer __instance) => __instance.Port = TestPort;

    private static void EndpointPrefix([HarmonyArgument(0)] string addr, [HarmonyArgument(1)] ref ushort port)
    {
        if (addr == "127.0.0.1" || addr == "localhost") port = (ushort)TestPort;
    }

    private static bool _portMoved;

    internal static void MoveTestPort()
    {
        if (TestPort <= 0 || _portMoved) return;
        _portMoved = true;
        try
        {
            var h = new Harmony("unknowns.atlas.testport");
            h.Patch(AccessTools.Method(typeof(InnerNet.InnerNetServer), nameof(InnerNet.InnerNetServer.StartAsLocalServer)),
                    prefix: new HarmonyMethod(typeof(AtlasAutoFreeplay), nameof(ServerPortPrefix)));
            h.Patch(AccessTools.Method(typeof(InnerNet.InnerNetClient), nameof(InnerNet.InnerNetClient.SetEndpoint)),
                    prefix: new HarmonyMethod(typeof(AtlasAutoFreeplay), nameof(EndpointPrefix)));
            AtlasPlugin.Logger.LogInfo($"[Atlas/Diag] auto freeplay: local port moved to {TestPort} (ATLAS_TEST_PORT)");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogError($"[Atlas/Diag] auto freeplay: moving the local port failed: {e}"); }
    }

    internal static bool Wanted => !string.IsNullOrWhiteSpace(AtlasPlugin.CfgTaskTest?.Value) && !string.IsNullOrWhiteSpace(AtlasPlugin.CfgForceMap?.Value);

    /// <summary>Zweiter Durchgang im selben Spiel: TaskTest = "&lt;erster Test&gt;;&lt;Karte&gt;;&lt;ATLAS_CINE_DIAG oder leer&gt;;&lt;Tests&gt;".</summary>
    internal static bool Chained => (AtlasPlugin.CfgTaskTest?.Value ?? "").Split(';').Length == 4;

    /// <summary>Vor dem Patchen: die Vorspann-Diagnose liest ihre Vorgabe aus der Umgebung.</summary>
    internal static void ReadChain()
    {
        if (Chained && AtlasPlugin.CfgTaskTest.Value.Split(';')[2] is { Length: > 0 } cine) Environment.SetEnvironmentVariable("ATLAS_CINE_DIAG", cine);
    }

    internal static void NextInChain()
    {
        if (!Chained) return;
        var part = AtlasPlugin.CfgTaskTest.Value.Split(';');
        AtlasPlugin.CfgForceMap.Value = part[1];
        AtlasPlugin.CfgTaskTest.Value = part[3];
        _fired = false;
        AtlasPlugin.Logger.LogInfo($"[Atlas/Diag] next: map {part[1]}, tests {part[3]}");
        AmongUsClient.Instance.ExitGame(DisconnectReasons.ExitGame);
    }

    internal static void Postfix(MainMenuManager __instance)
    {
        if (_fired || !Wanted || !AtlasLobbyShot.Done) return;       // Lobbyfotos zuerst, danach kommt das Hauptmenue noch einmal
        _fired = true;
        __instance.StartCoroutine(Run());
    }

    private static IEnumerator Run()
    {
        AtlasPlugin.Logger.LogInfo("[Atlas/Diag] auto freeplay: waiting for EOS login ...");
        float t0 = Time.time;
        while (true)
        {
            bool ok = false;
            try { ok = EOSManager.Instance != null && EOSManager.Instance.HasFinishedLoginFlow(); } catch { }
            if (ok) break;
            // Freeplay braucht keine Online-Dienste: haengt der Login-Ablauf (20.10.: Freundescode-Abfrage kam leer zurueck,
            // das Spiel zeigte sein Timeout-Fenster), das Fenster schliessen und trotzdem starten
            if (Time.time - t0 > 45f)
            {
                AtlasPlugin.Logger.LogWarning("[Atlas/Diag] auto freeplay: EOS login flow not finished after 45 s, starting freeplay anyway");
                try { foreach (var popup in Object.FindObjectsOfType<TimeOutPopupHandler>()) popup.gameObject.SetActive(false); } catch { }
                break;
            }
            yield return null;
        }
        try
        {
            var popover = Object.FindObjectOfType<FreeplayPopover>(true);
            if (popover == null) { AtlasPlugin.Logger.LogError("[Atlas/Diag] auto freeplay: no FreeplayPopover"); yield break; }
            for (var t = popover.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            popover.Show();
            // "vanilla:<map>" (z.B. vanilla:polus) startet eine Vanilla-Karte ohne Atlas-Bau (Autotests
            // anderer Mods, z.B. der UTS-Rueckblick); alles andere bleibt die Skeld, auf der Atlas baut.
            var map = MapNames.Skeld;
            var force = AtlasPlugin.CfgForceMap?.Value ?? "";
            if (force.StartsWith("vanilla:", StringComparison.OrdinalIgnoreCase)) {
                string arg = force.Substring(8);
                if (int.TryParse(arg, out int id)) map = (MapNames)id;                      // 1 = Mira, 2 = Polus, ...
                else if (Enum.TryParse(arg, true, out MapNames parsed)) map = parsed;
            }
            MoveTestPort();
            popover.PlayMap(map);
            AtlasPlugin.Logger.LogInfo("[Atlas/Diag] auto freeplay: started (Skeld, ForceMap builds the Atlas map)");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogError($"[Atlas/Diag] auto freeplay failed: {e}"); }
    }
}
