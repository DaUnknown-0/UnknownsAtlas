// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasMapDef - eine Karte, die per Relocate-in-Place in den Skeld-ShipStatus gebaut wird.
// Alles, was der Builder (AtlasMuseumBuilder) je Karte braucht, steht hier als Daten; die
// Werte kommen aus den generierten Klassen (AtlasMuseumData/Layout, AtlasWaldData/Layout).
// Karte #3 kostet damit nur eine weitere Factory-Methode unten.
//
// Oeffentlich, damit andere Plugins eigene Karten anmelden koennen (AtlasMaps.Register): sie fuellen
// dieselbe Struktur und bringen ihre Grafik als eingebettete Ressourcen der eigenen Assembly mit.

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace UnknownsAtlas;

public sealed class AtlasMapDef
{
    public string Key;                 // AppDomain "UnknownsAtlas.ActiveMap" + Ressourcen-Praefix
    public string DisplayName;
    public string ResourcePrefix;      // museum_floor_{i}.jpg ...
    /// <summary>Assembly mit dem Kartenpaket (Boden, Objekte, Konsolen, Minimap). null = Atlas selbst.</summary>
    public Assembly ResourceAssembly;
    /// <summary>Namensraum der eingebetteten Ressourcen ("&lt;Namensraum&gt;.&lt;Datei&gt;").</summary>
    public string ResourceNamespace = "UnknownsAtlas.Resources";
    /// <summary>Minimap-Datei; null = "&lt;Praefix&gt;_minimap.png". Varianten einer Karte teilen Boden und
    /// Objekte, haben aber eigene Grenzen und damit eine eigene Minimap.</summary>
    public string MinimapFile;
    /// <summary>
    /// false fuer angemeldete Karten anderer Plugins: Raumton, Einzelgeraeusche und die Welt-Effekte
    /// sichtbarer Tasks gehoeren zu Museum, Wald und Park und bleiben dort aus.
    /// </summary>
    public bool BuiltInEffects = true;

    public float MinX, MinY, MaxX, MaxY;
    public Vector2[][] Walls, ShadowWalls, Opaque, Glass, Hallways;
    public bool[] OpaqueCastsShadow;
    public (string Key, string Name, SystemTypes Room, Vector2[] Area)[] Rooms;
    public float FloorPixelsPerMeter;
    public (int Index, float WorldX, float WorldY, int W, int H)[] FloorTiles;
    public float PropPixelsPerMeter;
    public (string Kind, int Atlas, int X, int Y, int W, int H, float WorldX, float WorldY, float BaseY, float FootX0, float FootX1)[] Props;
    public (string Key, int Atlas, int X, int Y, int W, int H, float PivotX, float PivotY)[] ConsoleSprites;
    /// <summary>Props, die nie ausblenden (Schaustuecke).</summary>
    public HashSet<string> NoFadeKinds = new();

    public Dictionary<string, Vector2> Consoles;
    /// <summary>
    /// Feste Grundflaechen einzelner Konsolen statt der aus dem Bild berechneten (Kollisionspruefung 15.11.: Hebelpfosten,
    /// deren unterste Bildzeilen ein Kabel am Boden sind; Altar- und Tischbeine unter dem Pivot). Schluessel = Konsole,
    /// Wert = { x0, y0, x1, y1 } in Metern relativ zur Konsolenlage; ein leeres Feld = gar keine Grundflaeche
    /// (flaches Bodengitter). Kartendatei: "consoleFootprints".
    /// </summary>
    public Dictionary<string, float[]> ConsoleFootprints = new();
    /// <summary>
    /// Aufgaben aus anderen Karten (AtlasForeignTasks): Aufgabenart, Karte (Index in AmongUsClient.ShipPrefabs, 4 =
    /// Airship), Konsolen-Schluessel (Lage in Consoles, Bild in ConsoleSprites) und Raum. Leer = keine.
    /// </summary>
    public (TaskTypes Type, int ShipId, string ConsoleKey, SystemTypes Room)[] ForeignTasks = Array.Empty<(TaskTypes, int, string, SystemTypes)>();
    public Vector2 EmergencyButton, SurveillanceConsole, AdminTable, FreeplayLaptop, Spawn;
    public float SpawnRadius;
    /// <summary>Freeplay-Dummies stehen auf einer Ellipse um den Spawn (Halbachsen in m). Schmale Raeume
    /// (Zugwagen) brauchen eine flache Ellipse, sonst stehen die Dummies in der Wand.</summary>
    public Vector2 DummyRadius = new(3.6f, 3.6f);
    /// <summary>Treppen zwischen Ebenen (AtlasStairs): je Treppe zwei Absaetze und die Knopftexte dort. Der
    /// Use-Knopf an A bringt einen zu B und umgekehrt. Leer = keine.</summary>
    public (Vector2 A, Vector2 B, string LabelA, string LabelB)[] Stairs = Array.Empty<(Vector2, Vector2, string, string)>();
    public Dictionary<int, Vector2> Vents;
    public int[][] VentNetworks;
    /// <summary>Zusaetzliche Verbindung zweier Vents ueber den dritten Nachbarn (Vent.Center), z. B. zwischen
    /// zwei Ringen. Museum und Wald nutzen sie nicht.</summary>
    public int[][] VentBridges = System.Array.Empty<int[]>();
    public AtlasMuseumLayout.DoorSlot[] VerticalDoors, HorizontalDoors;
    public Vector2[] Cameras;
    /// <summary>Eigener Blickpunkt je Kamera-Index (sonst die Mitte des Raums, in dem die Kamera haengt).</summary>
    public Dictionary<int, Vector2> CameraViews = new();
    /// <summary>Bildausschnitt im Kamera-Minispiel: Faktor auf die Kamera-Groesse (1 = Vanilla, groesser = weiter
    /// herausgezoomt).</summary>
    public float CameraZoom = 1f;
    /// <summary>Optional: Prop-Index (in Props) -> Welt-y, ab der das Bild ueber dem Sichtschatten liegt. Fuer hohe Moebel
    /// an Innenwaenden, deren oberes Stueck sonst im Schatten der Wand verschwindet; das Stueck bleibt dann auch hinter
    /// der Wand sichtbar (nur Moebel, keine Spieler).</summary>
    public Dictionary<int, float> PropTops = new();
    public Dictionary<SystemTypes, Vector2> MapButtons;
    /// <summary>Raumnamen auf der Minimap (Weltmeter: Mitte, halbe Breite/Hoehe); Knoepfe weichen ihnen aus.</summary>
    public (float X, float Y, float HalfW, float HalfH)[] MapLabels = System.Array.Empty<(float, float, float, float)>();
    public Color CameraColor;
    public float MinLight = 1f, MaxLight = 5f;
    /// <summary>Sturmholz-Stellen (Wald): Wegmitte, Weg waagerecht?, Stammlaenge. null = keine.</summary>
    public (float X, float Y, bool Horizontal, float Len)[] TreeSpots;
    /// <summary>Diagnose (AtlasMapShot): Teststellen fuer Bildschirmfotos; die letzte oeffnet die Kameras.</summary>
    public Vector2[] ViewSpots = System.Array.Empty<Vector2>();
    /// <summary>Task-Namen der Karte (docs/TASK_KONZEPT.md): jeder Karten-Task reitet auf einem Skeld-TaskType.</summary>
    public Dictionary<TaskTypes, string> TaskNames = new();
    /// <summary>Eigene Minispiele (Stufe B): TaskType -> Baustein-Art (AtlasMinigame).</summary>
    public Dictionary<TaskTypes, string> CustomTasks = new();
    /// <summary>
    /// Minispiel-Grafik dieser Karte: "task_x.png" (in jedem Minispiel) oder "art:task_x.png" (nur im
    /// Minispiel dieser Baustein-Art) -> eigene Datei. So nutzt der Park die Bausteine von Museum und
    /// Wald mit eigener Grafik, ohne dass die Mechaniken die Karte kennen muessen (AtlasTaskKit.Art).
    /// </summary>
    public Dictionary<string, string> TaskArt = new();
    /// <summary>Minispiel-Texte dieser Karte, gleiche Schluesselregel wie TaskArt (AtlasTaskKit.T).</summary>
    public Dictionary<string, string> TaskText = new();
    /// <summary>
    /// Welt-Effekte der sichtbaren Tasks im Stil dieser Karte (AtlasWorldFx, Kartendatei "taskFx"): TaskType -> Effekt.
    /// Ein Eintrag gilt auch ohne BuiltInEffects und ersetzt dort den eingebauten Effekt. Leer = wie bisher.
    /// </summary>
    public Dictionary<TaskTypes, AtlasTaskFx> TaskFx = new();
    /// <summary>Sabotage "Conductor's Round" (AtlasTicket, Kartendatei "ticket"): Fahrkarten-Lochzangen, Kartenknopf und
    /// Sekunden bis zum Rauswurf. Leer = die Karte hat die Sabotage nicht.</summary>
    public Vector2[] TicketStations = Array.Empty<Vector2>();
    public Vector2 TicketButton;
    public float TicketSeconds = 60f;
    /// <summary>Sabotage "Runaway Train" (AtlasRunaway, Kartendatei "runaway", ersetzt den Reaktor): Dampfbremse,
    /// Handbremse, Kartenknopf, Countdown. Sekunden 0 = die Karte hat sie nicht.</summary>
    public Vector2 RunawayButton, RunawayBrake, RunawayHandbrake;
    public float RunawaySeconds;
    /// <summary>Sabotage "Smoke in the Cars" (AtlasSmoke, Kartendatei "smoke", ersetzt O2): Dachluken, Feuerquelle,
    /// Kartenknopf, Countdown. Keine Luken = die Karte hat sie nicht.</summary>
    public Vector2[] SmokeHatches = Array.Empty<Vector2>();
    public Vector2 SmokeButton, SmokeSource;
    public float SmokeSeconds;
    /// <summary>Bewegte Hintergrund-Ebenen (Kartendatei "scroll", Welt-Mechanik train): nahtlos kachelbare Streifen
    /// unter dem Boden, Breite in m, Parallaxe (1 = Fahrgeschwindigkeit).</summary>
    public (string File, float Ppm, float Y0, float Y1, float WidthM, float Parallax)[] Scroll = Array.Empty<(string, float, float, float, float, float)>();
    /// <summary>Welt-Mechaniken der Karte (API 2, seit 15.10.): Atlas ruft OnBuilt/Tick/VisionFactor/OnDestroy
    /// wie fuer seine eigenen Welt-Systeme; null = keine. Die Factory liefert je Bau ein frisches Objekt.</summary>
    public IAtlasMapWorld World;

    public static AtlasMapDef Museum() => AtlasSignatureTasks.Apply(new()
    {
        Key = "museum", DisplayName = "Vesper Museum", ResourcePrefix = "museum",
        MinX = AtlasMuseumData.MinX, MinY = AtlasMuseumData.MinY, MaxX = AtlasMuseumData.MaxX, MaxY = AtlasMuseumData.MaxY,
        Walls = AtlasMuseumData.Walls, ShadowWalls = AtlasMuseumData.ShadowWalls,
        Opaque = AtlasMuseumData.Opaque, OpaqueCastsShadow = AtlasMuseumData.OpaqueCastsShadow,
        Glass = AtlasMuseumData.Glass, Rooms = AtlasMuseumData.Rooms, Hallways = AtlasMuseumData.Hallways,
        FloorPixelsPerMeter = AtlasMuseumData.FloorPixelsPerMeter, FloorTiles = AtlasMuseumData.FloorTiles,
        PropPixelsPerMeter = AtlasMuseumData.PropPixelsPerMeter, Props = AtlasMuseumData.Props,
        ConsoleSprites = AtlasMuseumData.ConsoleSprites,
        NoFadeKinds = new() { "dino", "dino_rex", "dino_rex_head", "dino_rex_jaw" },   // Kopf/Kiefer wurden sonst durchsichtig (User 26.10.)
        Consoles = AtlasMuseumLayout.Consoles,
        EmergencyButton = AtlasMuseumLayout.EmergencyButton, SurveillanceConsole = AtlasMuseumLayout.SurveillanceConsole,
        AdminTable = AtlasMuseumLayout.AdminTable, FreeplayLaptop = AtlasMuseumLayout.FreeplayLaptop,
        Spawn = AtlasMuseumLayout.Spawn, SpawnRadius = AtlasMuseumLayout.SpawnRadius,
        Vents = AtlasMuseumLayout.Vents, VentNetworks = AtlasMuseumLayout.VentNetworks,
        VerticalDoors = AtlasMuseumLayout.VerticalDoors, HorizontalDoors = AtlasMuseumLayout.HorizontalDoors,
        Cameras = AtlasMuseumLayout.Cameras, MapButtons = AtlasMuseumLayout.MapButtons, MapLabels = AtlasMuseumData.MapLabels,
        // K1 Rotunde: der T. rex ragt seit 25.09. mit dem Kopf nach Westen ueber den Sockel hinaus
        // (Schaedel etwa x -6..-4, y 6..7,5). Blick auf Kopf, Hals und Vorderbeine samt dem Laufweg darunter.
        CameraViews = new() { [0] = new Vector2(-2.8f, 5.6f) },
        CameraColor = new Color(0x14 / 255f, 0x17 / 255f, 0x1c / 255f),
        ViewSpots = new Vector2[] { new(-6.9f, -7.2f), new(23.5f, -4.6f), new(-2.5f, 4.6f), new(-9f, 7.0f), new(-13.4f, -2.7f) },
        TaskNames = new()
        {
            { TaskTypes.FixWiring, "Repair Showcase Lighting" },
            { TaskTypes.SwipeCard, "Close Out the Till" },
            { TaskTypes.CalibrateDistributor, "Stabilise Climate Control" },
            { TaskTypes.ChartCourse, "Trace a Constellation" },
            { TaskTypes.CleanO2Filter, "Dust the Skeleton" },
            { TaskTypes.DivertPower, "Restore Exhibit Power" },
            { TaskTypes.PrimeShields, "Arm the Vault Showcase" },
            { TaskTypes.StabilizeSteering, "Focus the Dome Projector" },
            { TaskTypes.UnlockManifolds, "Hieroglyph Sequence" },
            { TaskTypes.UploadData, "Sync the Audio Guide" },
            { TaskTypes.AlignEngineOutput, "Align the Flywheel" },
            { TaskTypes.ClearAsteroids, "Chase the Moths" },
            { TaskTypes.EmptyGarbage, "Empty the Bins" },
            { TaskTypes.FuelEngines, "Stoke the Steam Engine" },
            { TaskTypes.InspectSample, "Pigment Analysis" },
            { TaskTypes.StartReactor, "Tomb Lock" },
            { TaskTypes.SubmitScan, "Authenticity X-Ray" },
            { TaskTypes.ResetReactor, "Security Alarm" },
            { TaskTypes.RestoreOxy, "Climate Failure" },
            { TaskTypes.FixLights, "Replace the Fuses" },
            { TaskTypes.FixComms, "Restore the CCTV" },
        },
        CustomTasks = new()
        {
            { TaskTypes.CleanO2Filter, "dust" }, { TaskTypes.SwipeCard, "till" }, { TaskTypes.EmptyGarbage, "bins" },
            { TaskTypes.DivertPower, "fuse" }, { TaskTypes.FixWiring, "light" }, { TaskTypes.StartReactor, "tomb" },
            { TaskTypes.StabilizeSteering, "projector" }, { TaskTypes.UnlockManifolds, "hiero" }, { TaskTypes.PrimeShields, "vault" },
            { TaskTypes.CalibrateDistributor, "climate" }, { TaskTypes.AlignEngineOutput, "flywheel" }, { TaskTypes.FuelEngines, "steam" },
            { TaskTypes.ChartCourse, "constellation" }, { TaskTypes.ClearAsteroids, "moths" }, { TaskTypes.InspectSample, "pigment" },
            { TaskTypes.UploadData, "audio" },
            { TaskTypes.ResetReactor, "alarm" }, { TaskTypes.RestoreOxy, "climatefail" },
            { TaskTypes.FixLights, "fusebox" }, { TaskTypes.FixComms, "cctv" },
        },
        // Titelschild der Minispiele (AtlasTaskUi) in der Kartenvariante
        TaskArt = new() { { "task_ui_plaque.png", "task_ui_plaque_museum.png" } },
    });

    /// <summary>Moonlight Carnival (docs/PARK_KONZEPT.md), Karte aus tools/gen_park.py, Minispiel-Grafik aus
    /// tools/gen_park_tasks.py. Die Minispiele sind Bausteine von Museum und Wald (TaskArt/TaskText).</summary>
    public static AtlasMapDef Park() => AtlasSignatureTasks.Apply(new()
    {
        Key = "park", DisplayName = "Moonlight Carnival", ResourcePrefix = "park",
        MinX = AtlasParkData.MinX, MinY = AtlasParkData.MinY, MaxX = AtlasParkData.MaxX, MaxY = AtlasParkData.MaxY,
        Walls = AtlasParkData.Walls, ShadowWalls = AtlasParkData.ShadowWalls,
        Opaque = AtlasParkData.Opaque, OpaqueCastsShadow = AtlasParkData.OpaqueCastsShadow,
        Glass = AtlasParkData.Glass, Rooms = AtlasParkData.Rooms, Hallways = AtlasParkData.Hallways,
        FloorPixelsPerMeter = AtlasParkData.FloorPixelsPerMeter, FloorTiles = AtlasParkData.FloorTiles,
        PropPixelsPerMeter = AtlasParkData.PropPixelsPerMeter, Props = AtlasParkData.Props,
        ConsoleSprites = AtlasParkData.ConsoleSprites,
        Consoles = AtlasParkLayout.Consoles,
        EmergencyButton = AtlasParkLayout.EmergencyButton, SurveillanceConsole = AtlasParkLayout.SurveillanceConsole,
        AdminTable = AtlasParkLayout.AdminTable, FreeplayLaptop = AtlasParkLayout.FreeplayLaptop,
        Spawn = AtlasParkLayout.Spawn, SpawnRadius = AtlasParkLayout.SpawnRadius,
        Vents = AtlasParkLayout.Vents, VentNetworks = AtlasParkLayout.VentNetworks, VentBridges = AtlasParkLayout.VentBridges,
        VerticalDoors = AtlasParkLayout.VerticalDoors, HorizontalDoors = AtlasParkLayout.HorizontalDoors,
        Cameras = AtlasParkLayout.Cameras, MapButtons = AtlasParkLayout.MapButtons, MapLabels = AtlasParkData.MapLabels,
        CameraColor = new Color(0x12 / 255f, 0x14 / 255f, 0x20 / 255f),
        // Festplatz (Spawn), Karussell, Lichtturm-Hof, Vorplatz der Drehkreuze, Security-Nebenraum mit Kameras
        ViewSpots = new Vector2[] { new(0f, 2.5f), new(-11.8f, -1.8f), new(13.4f, 15.6f), new(0f, -4.8f), new(4.5f, -9.5f) },
        TaskNames = new()
        {
            { TaskTypes.FixWiring, "Fix the Light Strings" },
            { TaskTypes.SwipeCard, "Badge Through the Turnstile" },
            { TaskTypes.CalibrateDistributor, "Balance the Carousel Motors" },
            { TaskTypes.ChartCourse, "Plan the Parade Route" },
            { TaskTypes.CleanO2Filter, "Clean the Cotton Candy Machine" },
            { TaskTypes.DivertPower, "Power a Ride" },
            { TaskTypes.PrimeShields, "Aim the Tower Spotlights" },
            { TaskTypes.StabilizeSteering, "Spot the Runaway Balloon" },
            { TaskTypes.UnlockManifolds, "Unlock the Ride Keys" },
            { TaskTypes.UploadData, "Collect the Ride Photos" },
            // zwei Motive (Karussell, Autoscooter) auf einem TaskType, wie Saege/Aussenborder im Wald
            { TaskTypes.AlignEngineOutput, "Tune the Ride Motors" },
            { TaskTypes.ClearAsteroids, "Shooting Gallery" },
            { TaskTypes.EmptyGarbage, "Clear the Popcorn Bins" },
            { TaskTypes.FuelEngines, "Refuel the Ride Generators" },
            { TaskTypes.InspectSample, "Allergen Test" },
            { TaskTypes.StartReactor, "Pump the Coaster Brakes" },
            { TaskTypes.SubmitScan, "Height Check" },
            { TaskTypes.ResetReactor, "Coaster Brake Failure" },
            { TaskTypes.RestoreOxy, "Ammonia Leak" },
            { TaskTypes.FixLights, "Park Blackout" },
            { TaskTypes.FixComms, "Speaker Feedback" },
        },
        // Swipe Card und Submit Scan bleiben vanilla (Drehkreuz-Ausweis, Messlatte)
        CustomTasks = new()
        {
            { TaskTypes.FixWiring, "lightstring" }, { TaskTypes.CalibrateDistributor, "motors" }, { TaskTypes.ChartCourse, "parade" },
            { TaskTypes.CleanO2Filter, "candy" }, { TaskTypes.DivertPower, "ridepower" }, { TaskTypes.PrimeShields, "spotlights" },
            { TaskTypes.StabilizeSteering, "balloon" }, { TaskTypes.UnlockManifolds, "ridekeys" }, { TaskTypes.UploadData, "photos" },
            { TaskTypes.AlignEngineOutput, "ridemotors" }, { TaskTypes.ClearAsteroids, "gallery" }, { TaskTypes.EmptyGarbage, "popcorn" },
            { TaskTypes.FuelEngines, "ridefuel" }, { TaskTypes.InspectSample, "allergen" }, { TaskTypes.StartReactor, "brakes" },
            { TaskTypes.ResetReactor, "brakefail" }, { TaskTypes.RestoreOxy, "ammonia" },
            { TaskTypes.FixLights, "blackout" }, { TaskTypes.FixComms, "feedback" },
        },
        TaskArt = ParkTaskArt(),
        TaskText = new()
        {
            { "motors:TEMP", "SPEED" }, { "motors:HUMIDITY", "ORGAN" }, { "motors:LIGHT", "LIGHTS" },
            { "parade:PATROL ROUTE", "PARADE ROUTE" },
            { "photos:FIND THE ANIMAL", "FIND THE SCREAMER" }, { "photos:COPYING", "PRINTING" },
            { "photos:INSERT THE SD CARD", "INSERT THE PHOTO CARD" },
            { "brakefail:TRACK THE PRINT", "FOLLOW THE BRAKE" },
            { "blackout:REPLACE THE BLOWN FUSES", "REPLACE THE BLOWN BULBS" },
            { "feedback:AZIMUTH", "AIM" }, { "feedback:FREQ", "GAIN" }, { "feedback:SIGNAL", "SOUND" },
        },
    });

    private static Dictionary<string, string> ParkTaskArt()
    {
        var a = new Dictionary<string, string>
        {
            // Tafeln: gestreifte Budenwand statt Holz/Museum, dunkles Fahrgeschaeft-Blech statt Stahl
            { "task_museum_panel.png", "task_park_panel.png" }, { "task_wald_panel.png", "task_park_panel.png" },
            { "task_shop_panel.png", "task_park_panel.png" }, { "task_steel_panel.png", "task_park_machine.png" },
            { "candy:task_museum_dino.png", "task_park_candy.png" }, { "candy:task_museum_dust.png", "task_park_sugar.png" },
            { "parade:task_trailmap.png", "task_park_parademap.png" }, { "parade:task_flag.png", "task_park_pennant.png" },
            { "parade:task_marker.png", "task_park_float.png" },
            { "spotlights:task_emitter.png", "task_park_spotlight.png" },
            { "balloon:task_panorama.png", "task_park_panorama.png" }, { "balloon:task_deer.png", "task_park_balloon.png" },
            { "ridekeys:task_cartouche.png", "task_park_keytag.png" },
            { "photos:task_photo.png", "task_park_photo.png" }, { "photos:task_deer.png", "task_park_rider.png" },
            { "photos:task_pc.png", "task_park_kiosk.png" },
            { "gallery:task_clearing.png", "task_park_booth.png" }, { "gallery:task_deer.png", "task_park_duck.png" },
            { "gallery:task_boar.png", "task_park_duck2.png" }, { "gallery:task_owl.png", "task_park_clown.png" },
            { "popcorn:task_container.png", "task_park_container.png" },
            { "ridefuel:task_boiler.png", "task_park_tank.png" },
            { "brakes:task_pump_body.png", "task_park_pump.png" }, { "brakes:task_water.png", "task_park_oil.png" },
            // Sabotagen
            { "brakefail:task_scanner.png", "task_park_brakepad.png" }, { "brakefail:task_marker.png", "task_park_brakeknob.png" },
            { "blackout:task_fuse_ok.png", "task_park_bulb_ok.png" }, { "blackout:task_fuse_dead.png", "task_park_bulb_dead.png" },
            { "blackout:task_fuse_new.png", "task_park_bulb_new.png" },
            { "feedback:task_dish.png", "task_park_speaker.png" },
            // Titelschild der Minispiele (AtlasTaskUi)
            { "task_ui_plaque.png", "task_ui_plaque_park.png" },
        };
        for (int k = 0; k < 10; k++) a[$"ridekeys:task_glyph{k}.png"] = $"task_park_glyph{k}.png";
        return a;
    }

    public static AtlasMapDef Wald() => AtlasSignatureTasks.Apply(new()
    {
        Key = "wald", DisplayName = "Forest Station", ResourcePrefix = "wald",
        MinX = AtlasWaldData.MinX, MinY = AtlasWaldData.MinY, MaxX = AtlasWaldData.MaxX, MaxY = AtlasWaldData.MaxY,
        Walls = AtlasWaldData.Walls, ShadowWalls = AtlasWaldData.ShadowWalls,
        Opaque = AtlasWaldData.Opaque, OpaqueCastsShadow = AtlasWaldData.OpaqueCastsShadow,
        Glass = AtlasWaldData.Glass, Rooms = AtlasWaldData.Rooms, Hallways = AtlasWaldData.Hallways,
        TreeSpots = AtlasWaldData.TreeSpots,
        FloorPixelsPerMeter = AtlasWaldData.FloorPixelsPerMeter, FloorTiles = AtlasWaldData.FloorTiles,
        PropPixelsPerMeter = AtlasWaldData.PropPixelsPerMeter, Props = AtlasWaldData.Props,
        ConsoleSprites = AtlasWaldData.ConsoleSprites,
        Consoles = AtlasWaldLayout.Consoles,
        EmergencyButton = AtlasWaldLayout.EmergencyButton, SurveillanceConsole = AtlasWaldLayout.SurveillanceConsole,
        AdminTable = AtlasWaldLayout.AdminTable, FreeplayLaptop = AtlasWaldLayout.FreeplayLaptop,
        Spawn = AtlasWaldLayout.Spawn, SpawnRadius = AtlasWaldLayout.SpawnRadius,
        Vents = AtlasWaldLayout.Vents, VentNetworks = AtlasWaldLayout.VentNetworks,
        VerticalDoors = AtlasWaldLayout.VerticalDoors, HorizontalDoors = AtlasWaldLayout.HorizontalDoors,
        Cameras = AtlasWaldLayout.Cameras, MapButtons = AtlasWaldLayout.MapButtons, MapLabels = AtlasWaldData.MapLabels,
        // Hochsitz: die Teile blendet AtlasLookout selbst (Dach aus, solange jemand oben steht)
        NoFadeKinds = new() { "hochsitz", "hochsitz_front", "hochsitz_roof" },
        CameraColor = new Color(0x16 / 255f, 0x30 / 255f, 0x1f / 255f),
        // Messe (Spawn), Funkmast-Vent, Generator-Vent, Steg, Wachstube mit Kameras
        ViewSpots = new Vector2[] { new(0f, 1f), new(3.0f, 12.0f), new(-10.5f, -7.5f), new(18.5f, -10.0f), new(-24.5f, -9.0f) },
        TaskNames = new()
        {
            { TaskTypes.FixWiring, "Splice Field Cable" },
            { TaskTypes.SwipeCard, "Punch the Time Card" },
            { TaskTypes.CalibrateDistributor, "Tune the Generator" },
            { TaskTypes.ChartCourse, "Plot the Patrol Route" },
            { TaskTypes.CleanO2Filter, "Clear the Intake Grate" },
            { TaskTypes.DivertPower, "Route Generator Power" },
            { TaskTypes.PrimeShields, "Light the Dock Lanterns" },
            { TaskTypes.StabilizeSteering, "Focus the Binoculars" },
            { TaskTypes.UnlockManifolds, "Open the Valves" },
            { TaskTypes.UploadData, "Collect Trail Cam Footage" },
            // zwei Motive (Saegewerk, Bootshaus) auf einem TaskType; GetString kennt den Schritt nicht
            { TaskTypes.AlignEngineOutput, "Align Saw and Outboard" },
            { TaskTypes.ClearAsteroids, "Wildlife Census" },
            { TaskTypes.EmptyGarbage, "Haul the Compost" },
            { TaskTypes.FuelEngines, "Refuel the Machines" },
            { TaskTypes.InspectSample, "Water Sample Analysis" },
            { TaskTypes.StartReactor, "Prime the Pump" },
            { TaskTypes.SubmitScan, "Tick Check" },
            { TaskTypes.ResetReactor, "Forest Fire" },
            { TaskTypes.RestoreOxy, "Water Supply Failure" },
            { TaskTypes.FixLights, "Reset the Breakers" },
            { TaskTypes.FixComms, "Realign the Radio Mast" },
        },
        CustomTasks = new()
        {
            { TaskTypes.StartReactor, "pump" }, { TaskTypes.EmptyGarbage, "compost" }, { TaskTypes.DivertPower, "route" },
            { TaskTypes.FixWiring, "splice" }, { TaskTypes.SwipeCard, "timecard" }, { TaskTypes.CalibrateDistributor, "generator" },
            { TaskTypes.ChartCourse, "patrol" }, { TaskTypes.CleanO2Filter, "grate" }, { TaskTypes.StabilizeSteering, "binoculars" },
            { TaskTypes.UnlockManifolds, "valves" }, { TaskTypes.UploadData, "trailcam" }, { TaskTypes.AlignEngineOutput, "saw" },
            { TaskTypes.ClearAsteroids, "census" }, { TaskTypes.FuelEngines, "refuel" }, { TaskTypes.InspectSample, "water" },
            { TaskTypes.PrimeShields, "lanterns" },
            { TaskTypes.ResetReactor, "fire" }, { TaskTypes.RestoreOxy, "waterworks" },
            { TaskTypes.FixLights, "breakers" }, { TaskTypes.FixComms, "antenna" },
        },
        // Titelschild der Minispiele (AtlasTaskUi) in der Kartenvariante
        TaskArt = new() { { "task_ui_plaque.png", "task_ui_plaque_wald.png" } },
    });
}

/// <summary>
/// Ein Welt-Effekt eines sichtbaren Tasks (AtlasMapDef.TaskFx, Kartendatei "taskFx"). Ort = die Konsole des Tasks
/// plus (Dx, Dy). Arten:
///   flash  ein Sprite, blendet in Time aus;
///   puff   Count Sprites steigen wackelnd auf und blenden aus (leicht versetzt, je 0,15 s spaeter);
///   burst  Count Sprites fliegen im Faecher nach oben aussen (Reichweite Spread), flattern, blenden im letzten Drittel aus;
///   lamps  Count Sprites in einer Reihe (Abstand Spread), blenden nacheinander ein, flackern, bleiben Time Sekunden.
/// Art = Grafikdatei aus dem Kartenpaket (wie die Minispiel-Grafik, AtlasAssets.TaskSprite).
/// </summary>
public sealed class AtlasTaskFx
{
    public static readonly string[] Kinds = { "flash", "puff", "burst", "lamps" };

    public string Kind = "flash";
    public string Art;
    public int Count = 1;
    public float Scale = 1f;
    public float Time = 1.2f;
    public float Spread = 1f;
    public float Dx;
    public float Dy = 0.8f;
    public Color Color = Color.white;
}
