// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AUTOMATISCH ERZEUGT von Assets/TaskRework/signature_tasks.py - NICHT VON HAND AENDERN.
//
// Signatur-Tasks (Task-Rework A5): je Karte zwei Aufgaben der Airship als Reiter (AtlasForeignTasks) mit eigenem Platz,
// eigenem Konsolenbild (eigener Konsolen-Atlas "<praefix>_consoles_<n>"), Namen und, wo ein Atlas-Baustein das Minispiel
// stellt, CustomTasks und TaskText. Die Factories in AtlasMapDef reichen ihre Karte durch Apply.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UnknownsAtlas;

internal static class AtlasSignatureTasks
{
    /// <summary>Vesper Museum</summary>
    internal static class Museum
    {
        public static readonly Dictionary<string, Vector2> Consoles = new()
        {
            ["Reactor/PolishRuby/0"] = new(-22.9f, 6.2f),
            ["MedBay/DressMannequin/0"] = new(13.9f, -1.2f),
        };
        public static readonly (string Key, int Atlas, int X, int Y, int W, int H, float PivotX, float PivotY)[] ConsoleSprites =
        {
            ("Reactor/PolishRuby/0", 1, 4, 4, 166, 256, 0.5f, 0f),
            ("MedBay/DressMannequin/0", 1, 174, 4, 176, 282, 0.5f, 0f),
        };
        public static readonly (TaskTypes Type, int ShipId, string ConsoleKey, SystemTypes Room)[] ForeignTasks =
        {
            (TaskTypes.PolishRuby, 4, "Reactor/PolishRuby/0", SystemTypes.Reactor),
            (TaskTypes.DressMannequin, 4, "MedBay/DressMannequin/0", SystemTypes.MedBay),
        };
        public static readonly Dictionary<TaskTypes, string> TaskNames = new()
        {
            { TaskTypes.PolishRuby, "Polish the Crown Jewel" },
            { TaskTypes.DressMannequin, "Dress the Mannequin" },
        };
        public static readonly Dictionary<TaskTypes, string> CustomTasks = new()
        {
        };
        public static readonly Dictionary<string, string> TaskText = new()
        {
        };
    }

    /// <summary>Forest Station</summary>
    internal static class Wald
    {
        public static readonly Dictionary<string, Vector2> Consoles = new()
        {
            ["Cafeteria/CleanToilet/0"] = new(-1.85f, -1.3f),
            ["MedBay/PickUpTowels/0"] = new(-19.1f, 3.4f),
        };
        public static readonly (string Key, int Atlas, int X, int Y, int W, int H, float PivotX, float PivotY)[] ConsoleSprites =
        {
            ("Cafeteria/CleanToilet/0", 1, 4, 4, 240, 198, 0.5f, 0f),
            ("MedBay/PickUpTowels/0", 1, 248, 4, 186, 243, 0.5f, 0f),
        };
        public static readonly (TaskTypes Type, int ShipId, string ConsoleKey, SystemTypes Room)[] ForeignTasks =
        {
            (TaskTypes.CleanToilet, 4, "Cafeteria/CleanToilet/0", SystemTypes.Cafeteria),
            (TaskTypes.PickUpTowels, 4, "MedBay/PickUpTowels/0", SystemTypes.MedBay),
        };
        public static readonly Dictionary<TaskTypes, string> TaskNames = new()
        {
            { TaskTypes.CleanToilet, "Roast Marshmallows" },
            { TaskTypes.PickUpTowels, "Feed the Fish" },
        };
        public static readonly Dictionary<TaskTypes, string> CustomTasks = new()
        {
            { TaskTypes.CleanToilet, "roast" },
            { TaskTypes.PickUpTowels, "feed" },
        };
        public static readonly Dictionary<string, string> TaskText = new()
        {
            { "roast:HOLD ON EACH ONE", "TOAST EACH ONE" },
            { "roast:DONE", "PERFECTLY GOLDEN" },
            { "feed:HOLD ON EACH ONE", "FEED EACH FISH" },
            { "feed:DONE", "ALL FED" },
        };
    }

    /// <summary>Moonlight Carnival</summary>
    internal static class Park
    {
        public static readonly Dictionary<string, Vector2> Consoles = new()
        {
            ["LifeSupp/MakeBurger/0"] = new(14f, -20.2f),
            ["Cafeteria/PolishRuby/0"] = new(1.8f, 5.2f),
        };
        public static readonly (string Key, int Atlas, int X, int Y, int W, int H, float PivotX, float PivotY)[] ConsoleSprites =
        {
            ("LifeSupp/MakeBurger/0", 1, 4, 4, 250, 275, 0.5f, 0f),
            ("Cafeteria/PolishRuby/0", 1, 258, 4, 211, 243, 0.5f, 0f),
        };
        public static readonly (TaskTypes Type, int ShipId, string ConsoleKey, SystemTypes Room)[] ForeignTasks =
        {
            (TaskTypes.MakeBurger, 4, "LifeSupp/MakeBurger/0", SystemTypes.LifeSupp),
            (TaskTypes.PolishRuby, 4, "Cafeteria/PolishRuby/0", SystemTypes.Cafeteria),
        };
        public static readonly Dictionary<TaskTypes, string> TaskNames = new()
        {
            { TaskTypes.MakeBurger, "Grill the Burgers" },
            { TaskTypes.PolishRuby, "Ring Up the Drinks" },
        };
        public static readonly Dictionary<TaskTypes, string> CustomTasks = new()
        {
            { TaskTypes.PolishRuby, "till" },
        };
        public static readonly Dictionary<string, string> TaskText = new()
        {
            { "till:TOTAL", "DRINKS DUE" },
        };
    }

    /// <summary>Haengt die Signatur-Tasks der Karte an. Arbeitet auf Kopien: die statischen Tabellen der Karte
    /// (AtlasMuseumLayout.Consoles usw.) bleiben unberuehrt, jeder Aufruf liefert dasselbe Ergebnis.</summary>
    internal static AtlasMapDef Apply(AtlasMapDef d)
    {
        switch (d?.Key)
        {
            case "museum": return Add(d, Museum.Consoles, Museum.ConsoleSprites, Museum.ForeignTasks, Museum.TaskNames, Museum.CustomTasks, Museum.TaskText);
            case "wald": return Add(d, Wald.Consoles, Wald.ConsoleSprites, Wald.ForeignTasks, Wald.TaskNames, Wald.CustomTasks, Wald.TaskText);
            case "park": return Add(d, Park.Consoles, Park.ConsoleSprites, Park.ForeignTasks, Park.TaskNames, Park.CustomTasks, Park.TaskText);
            default: return d;
        }
    }

    private static AtlasMapDef Add(AtlasMapDef d, Dictionary<string, Vector2> consoles,
        (string Key, int Atlas, int X, int Y, int W, int H, float PivotX, float PivotY)[] sprites,
        (TaskTypes Type, int ShipId, string ConsoleKey, SystemTypes Room)[] foreign,
        Dictionary<TaskTypes, string> names, Dictionary<TaskTypes, string> custom, Dictionary<string, string> text)
    {
        var con = d.Consoles != null ? new Dictionary<string, Vector2>(d.Consoles) : new Dictionary<string, Vector2>();
        foreach (var kv in consoles) con[kv.Key] = kv.Value;
        d.Consoles = con;
        var spr = (d.ConsoleSprites ?? Array.Empty<(string, int, int, int, int, int, float, float)>()).Where(s => !consoles.ContainsKey(s.Key));
        d.ConsoleSprites = spr.Concat(sprites).ToArray();
        var keys = new HashSet<string>(foreign.Select(f => f.ConsoleKey));
        d.ForeignTasks = (d.ForeignTasks ?? Array.Empty<(TaskTypes, int, string, SystemTypes)>()).Where(f => !keys.Contains(f.ConsoleKey)).Concat(foreign).ToArray();
        d.TaskNames = Merge(d.TaskNames, names);
        d.CustomTasks = Merge(d.CustomTasks, custom);
        d.TaskText = Merge(d.TaskText, text);
        return d;
    }

    private static Dictionary<TK, string> Merge<TK>(Dictionary<TK, string> a, Dictionary<TK, string> b)
    {
        var r = a != null ? new Dictionary<TK, string>(a) : new Dictionary<TK, string>();
        foreach (var kv in b) r[kv.Key] = kv.Value;
        return r;
    }
}
