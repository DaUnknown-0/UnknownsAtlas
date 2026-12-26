// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Plugin-Einstieg: Config, Anmeldung im Mod Manager, eingeschleuste Minispiel-Klasse, Harmony-Patches und
// Updater. Die drei Karten (Vesper Museum, Forest Station, Moonlight Carnival) baut AtlasMuseumBuilder per
// Relocate-in-Place auf die Skeld (ShipStatus.Start-Postfix); gewaehlt wird in AtlasSelection.
//
// Bewusst KEIN Reactor-API-Aufruf: Reactor 2.3.1 enthaelt keine Karten-/ShipStatus-
// Registrierung (Binaerscan der installierten Reactor.dll: Identifier "ShipStatus",
// "RegisterCustomShipStatus", "MapSelection" = 0 Treffer; Kontrollen "Reactor"=43,
// "RegisterCustomRpc"=1). Das Package bleibt als Stack-Nachweis referenziert.
// Die Config-Sektion heisst aus Kompatibilitaet weiter "PoC" (BuildPocMap): ein neuer Name wuerde die
// Einstellungen bestehender Installationen verwerfen.

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace UnknownsAtlas;

[BepInPlugin(AtlasPlugin.Id, "UNKNOWN'S ATLAS", AtlasPlugin.VersionString)]
[BepInProcess("Among Us.exe")]
public class AtlasPlugin : BasePlugin
{
    public const string Id = "com.daunknown0.atlas";
    public const string PluginName = "Unknown's Atlas";
    public const string VersionString = "1.3.0";
    public static readonly System.Version Version = System.Version.Parse(VersionString);

    public static BepInEx.Logging.ManualLogSource Logger = null!;

    internal static readonly Harmony Harmony = new(Id);

    // BepInEx-Config statt TOR-CustomOptions: der PoC soll ohne TOR-Abhaengigkeit ladbar
    // bleiben (Gate-Frage 3). Option-ID-Block 1720-1739 ist in der ID-Registry reserviert,
    // falls spaeter TOR-CustomOptions noetig werden.
    public static ConfigEntry<bool> CfgEnabled = null!;
    public static ConfigEntry<bool> CfgBuildPocMap = null!;
    public static ConfigEntry<bool> CfgErrorStackTraces = null!;
    public static ConfigEntry<bool> CfgMapFileTest = null!;
    public static ConfigEntry<int> CfgHiveFloorsTest = null!;
    public static ConfigEntry<string> CfgForceMap = null!;
    public static ConfigEntry<bool> CfgMapShot = null!;
    public static ConfigEntry<bool> CfgUiShot = null!;
    public static ConfigEntry<string> CfgUiShotClick = null!;
    public static ConfigEntry<bool> CfgLobbyShot = null!;
    public static ConfigEntry<string> CfgTaskTest = null!;
    public static ConfigEntry<bool> CfgViewTestVanilla = null!;
    public static ConfigEntry<string> CfgAssetSource = null!;
    public static ConfigEntry<bool> CfgConsoleStates = null!;
    public static ConfigEntry<bool> CfgMapIcons = null!;
    public static ConfigEntry<bool> CfgProtoScanner = null!;
    public static ConfigEntry<bool> CfgProtoLanterns = null!;
    public static ConfigEntry<bool> CfgProtoFireworks = null!;
    public static ConfigEntry<bool> CfgProtoBirds = null!;

    /// <summary>Die Karte fuer die naechste Skeld-Runde (Auswahl im Freeplay-/Lobby-Menue).</summary>
    internal static AtlasMapDef SelectedMap() => AtlasSelection.Selected();

    /// <summary>Deckkraft des roten Alarms mit "Reduce Flashes and Shaking": dauerhaft und schwach statt blinkend.</summary>
    internal const float CalmAlarm = 0.15f;

    public override void Load()
    {
        Logger = Log;

        CfgEnabled = Config.Bind("General", "Enabled", true,
            "Master switch of Unknown's Atlas.");
        CfgBuildPocMap = Config.Bind("PoC", "BuildPocMap", true,
            "Replace the loaded vanilla ship with the selected custom map on round start.");
        CfgForceMap = Config.Bind("Diagnostics", "ForceMap", "",
            "Diagnostics only: always build this map on the Skeld (museum), ignoring the " +
            "in-game map selection. Leave empty for normal play.");
        CfgUiShot = Config.Bind("Diagnostics", "UiShot", false,
            "Diagnostics only: open the Freeplay map menu once in the main menu and take a screenshot.");
        CfgUiShotClick = Config.Bind("Diagnostics", "UiShotClick", "",
            "Diagnostics only: after the UiShot screenshot, press this Atlas map button (museum, wald).");
        CfgLobbyShot = Config.Bind("Diagnostics", "LobbyShot", false,
            "Diagnostics only: host a local lobby from the main menu, open the game settings and photograph " +
            "the map picker (before and after pressing the Carnival button) into AtlasShots.");
        CfgTaskTest = Config.Bind("Diagnostics", "TaskTest", "",
            "Diagnostics only: shortly after the round starts, open this custom minigame (dust, pump), " +
            "let it play itself and write screenshots to AtlasShots.");
        CfgMapShot = Config.Bind("Diagnostics", "MapShot", false,
            "Diagnostics only: F11 renders the whole Atlas map to <game>/AtlasShots/*.png. The automatic " +
            "shots and view spots after the round start only run in autotests (freeplay with ForceMap or TaskTest).");
        CfgViewTestVanilla = Config.Bind("Diagnostics", "ViewTestVanilla", false,
            "Diagnostics only: on an UNMODIFIED map, snap the local player to a test spot and take a screen shot + vision log once per round.");
        CfgHiveFloorsTest = Config.Bind("Diagnostics", "AmberhiveFloorsTest", -1,
            "Diagnostics only: build Amberhive with 0 = one floor or 1 = two floors, ignoring the host option. -1 = off.");
        CfgMapFileTest = Config.Bind("Diagnostics", "MapFileTest", false,
            "Diagnostics only: export the built-in maps as map.json to <game>/AtlasShots/maps, check the round trip " +
            "and register the museum a second time from its file as 'museum_file'.");
        AtlasVanillaOptions.Bind(Config);
        AtlasCinematic.Bind(Config);
        AtlasAmberhiveSound.Bind(Config); // Amberhive sound: lokale Client-Einstellungen
        AtlasCinematic.RegisterBuiltIn();
        // Alarm-Rot bei ruhiger Darstellung: steht still statt zu blinken (CalmAlarm)
        CalmEffects.Register(Config.Bind("Accessibility", "ReduceFlashes", false,
            "Damp all screen flashes and switch camera shaking and tilting off (sabotage alarms, lightning, meteors, turbulence, fireworks). " +
            "One switch for all of these mods. Only affects you."));
        CfgAssetSource = Config.Bind("Assets", "Download source", "",
            "Where the map images are downloaded from. Empty = the UnknownsAtlas-Assets repository at the tag of " +
            "this build. Only that repository or a local test server (http://127.0.0.1:...) is accepted.");
        // Welt-Konsolen mit Zustand (AtlasConsoleState): nur lokal, kein Netzcode, andere Spieler sehen nichts
        CfgConsoleStates = Config.Bind("Tasks", "ConsoleStates", true,
            "On Atlas maps, show the state of your own task consoles in the world: a soft sparkle where your next " +
            "step waits, a yellow badge while a task still needs the console, a green check once it is done. " +
            "Only you see it.");
        // Kartensymbole je Task-Art (AtlasMapIcons): nur lokal, kein Netzcode
        CfgMapIcons = Config.Bind("Tasks", "MapIcons", true,
            "On Atlas maps, mark your own tasks on the overview map with a small symbol for the kind of task instead " +
            "of the plain yellow marker. Tasks with several steps also show the number of the next step. Only you see it.");
        // Ohne TOR gilt diese Zeile, sonst die Host-Option
        CfgProtoScanner = Config.Bind("MapExtras", "MuseumScanner", false,
            "Without The Other Roles only: a security arch in the Vesper Museum flashes red when someone walks through it shortly after a kill. With The Other Roles the host option 1731 decides.");
        CfgProtoLanterns = Config.Bind("MapExtras", "ForestLanterns", false,
            "Without The Other Roles only: oil lanterns along the Forest Station paths. Anyone can light one, impostors can snuff it out; standing in its light lets you see further. With The Other Roles the host option 1732 decides.");
        // Feuerwerk ueber dem Moonlight Carnival (AtlasFireworks), entscheidet der Host
        CfgProtoFireworks = Config.Bind("MapExtras", "ParkFireworks", true,
            "Host only: fireworks over Moonlight Carnival every 70 to 110 s. Each burst lights up the night and briefly " +
            "widens everyone's vision.");
        // Aufgescheuchte Voegel auf der Forest Station (AtlasBirds), je Client
        CfgProtoBirds = Config.Bind("MapExtras", "ForestBirds", true,
            "On Forest Station, small flocks of birds sit along the forest paths and fly up above the trees when someone " +
            "walks past. Flying birds can be seen from anywhere on your screen, even in the dark.");
        CfgErrorStackTraces = Config.Bind("Diagnostics", "ErrorStackTraces", true,
            "Ask Unity for script stack traces on errors. Answers WHERE the NullReferenceExceptions " +
            "after the map wipe come from - Unity logs them without a trace by default.");

        if (CfgErrorStackTraces.Value)
        {
            // Messbefund 25.08.2026, 19:13: 0 NullReferenceExceptions vor dem Bau, 3793 danach,
            // mehrere pro Frame - aber Unity loggt sie ohne Stack, also ohne Verursacher.
            // ScriptOnly kostet nichts, solange nichts wirft, und benennt im Fehlerfall die Quelle.
            Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.ScriptOnly);
            Application.SetStackTraceLogType(LogType.Exception, StackTraceLogType.ScriptOnly);
            Logger.LogInfo("[Atlas] error stack traces enabled (Diagnostics.ErrorStackTraces)");
        }

        Logger.LogInfo($"[Atlas] v{VersionString} loaded ({Id})");

        Logger.LogInfo("[Atlas] Maps: museum (Vesper Museum), forest, park (Moonlight Carnival) - chosen in the Freeplay/Lobby map picker");

        // Register in the Mod Manager (hosted by Forgotten Fixes / UsefulTORStuff), same as this
        // project family's other released mods: via AppDomain, no compile-time reference, so it
        // works whether or not Forgotten Fixes is installed. Before the Enabled gate, so a disabled
        // Atlas still shows up there and can be switched back on.
        try
        {
            var modData = new System.Collections.Generic.Dictionary<string, object>
            {
                { "Guid", Id },
                { "Name", PluginName },
                { "Version", Version },
                { "RepositoryOwner", AtlasUpdater.RepositoryOwner },
                { "RepositoryName", AtlasUpdater.RepositoryName },
                { "ButtonColor", new Color(0.89f, 0.71f, 0.31f) },
                { "Enabled", CfgEnabled },
                { "RuntimeEnabled", CfgEnabled.Value },
            };
            System.AppDomain.CurrentDomain.SetData($"ModManager.RegisteredMod.{Id}", modData);
            Logger.LogInfo($"[Atlas] Registered in Mod Manager registry (runtime={CfgEnabled.Value}).");
        }
        catch (System.Exception ex)
        {
            Logger.LogError($"[Atlas] Failed to register in Mod Manager: {ex}");
        }

        if (!CfgEnabled.Value)
        {
            Logger.LogInfo("[Atlas] Enabled=false - patches NOT applied.");
            return;
        }

        // eigene Minispiele: die Il2Cpp-Klasse muss vor dem ersten AddComponent registriert sein
        try { Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<AtlasMinigame>(); }
        catch (System.Exception e) { Logger.LogError($"[Atlas] AtlasMinigame registration failed: {e}"); }

        AtlasLive.Init(Config);
        AtlasAutoFreeplay.ReadChain();
        Harmony.PatchAll(typeof(AtlasPlugin).Assembly);
        Logger.LogInfo("[Atlas] Patches applied (map build, map selection, diagnostics)");
        AtlasMuseumBuilder.PatchTaskNames(Harmony);

        // Karten als Datei (map.json): eingebettet und unter plugins/AtlasMaps
        try { if (CfgMapFileTest.Value) AtlasMapFile.DiagTest(); } catch (System.Exception e) { Logger.LogError($"[Atlas] map file test: {e}"); }
        AtlasMapFile.Worlds["train"] = () => new AtlasTrainWorld();            // Polaris Express: Fahrt, Rauch, Funken
        try { AtlasMapFile.RegisterAll(); } catch (System.Exception e) { Logger.LogError($"[Atlas] map files: {e}"); }
        try { AtlasAmberhive.Register(); } catch (System.Exception e) { Logger.LogError($"[Atlas] Amberhive: {e}"); }

        // Self-updater: checks the GitHub releases and offers an in-game update (main menu and
        // Mod Manager), like the family's other mods.
        var updater = AddComponent<AtlasUpdater>();

        // Kartenbilder aus dem Asset-Repo (nicht mehr in der DLL): bei jedem Start pruefen, Fehlendes laden,
        // Ordner auf Aenderungen ueberwachen (AtlasAssetStore).
        try { AtlasAssetStore.Start(updater, CfgAssetSource.Value); }
        catch (System.Exception e) { Logger.LogError($"[Atlas] asset store: {e}"); }
    }
}

// Version line in the top-corner PingTracker readout, folded into the shared "Unknown's
// Collective" line alongside this project family's other mods (see UnknownsCollective.cs).
[HarmonyPatch(typeof(PingTracker), nameof(PingTracker.Update))]
internal static class AtlasVersionDisplayPatch
{
    private static string cachedLine;

    [HarmonyPriority(Priority.Low)]
    public static void Postfix(PingTracker __instance)
    {
        if (ReferenceEquals(__instance, null) || ReferenceEquals(__instance.text, null) || __instance.text.m_CachedPtr == System.IntPtr.Zero) return;   // no Unity ==: it boxes a bool per call (il2cpp heap), every frame in every mod
        string before = __instance.text.text, text = before;
        if (string.IsNullOrEmpty(text)) return;

        cachedLine ??= $"<color=#E3B64F>{AtlasPlugin.PluginName}</color> v{VersionDisplay.Format(AtlasPlugin.Version)}";
        UnknownsCollective.Contribute(AtlasPlugin.Id, cachedLine);
        text = UnknownsCollective.Render(__instance.text, text);
        // TMP rebuilds its mesh on every assignment, even with an identical string
        if (!string.Equals(before, text, System.StringComparison.Ordinal))
            __instance.text.text = text;
    }
}
