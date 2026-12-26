// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
// Erzeugt von tools/gen_cine_texts.py aus den Vorspann-Paketen, nicht von Hand aendern.

using System.Collections.Generic;

namespace UnknownsAtlas;

internal static class AtlasCinematicTexts
{
    internal static readonly Dictionary<string, (string Speaker, string SpeakerDe, string En, string De, float SEn, float EEn, float SDe, float EDe)[]> Lines = new()
    {
        ["train"] = new[]
        {
            ("Conductor", "Schaffner", "Evening! Ticket, please. ... No ticket? Splendid. Nobody has one.", "Guten Abend! Fahrkarte, bitte. ... Keine Fahrkarte? Prima. Hat keiner.", 1.21f, 6.39f, 1.21f, 6.53f),
            ("Conductor", "Schaffner", "All aboard the Polaris Express!", "Alles einsteigen in den Polaris Express!", 6.26f, 8.58f, 6.4f, 9.335f),
            ("Conductor", "Schaffner", "Conductor Fenwick. Mind the step, mind the gap, mind... well, everything.", "Schaffner Fenwick. Vorsicht Stufe, Vorsicht Lücke, Vorsicht... na ja, überall.", 13.365f, 18.385f, 13.365f, 18.785f),
            ("Conductor", "Schaffner", "The Dining Car. Supper at eight. The cook is new.", "Der Speisewagen. Abendessen um acht. Der Koch ist neu.", 20.097f, 23.297f, 20.097f, 23.887f),
            ("Cook", "Koch", "Nobody touches the stew before the tunnel!", "Keiner fasst den Eintopf an vor dem Tunnel!", 23.112f, 26.025f, 23.702f, 26.406f),
            ("Conductor", "Schaffner", "The Sleeper Car. Eight bunks, seven passengers.", "Der Schlafwagen. Acht Betten, sieben Fahrgäste.", 27.667f, 31.317f, 27.667f, 31.057f),
            ("Conductor", "Schaffner", "Do not ask about the eighth.", "Fragen Sie nicht nach dem achten.", 31.627f, 33.352f, 31.367f, 33.177f),
            ("Conductor", "Schaffner", "The Vista Dome. Finest view of the mountains...", "Die Aussichtskuppel. Der schönste Blick auf die Berge...", 34.732f, 38.272f, 34.732f, 38.822f),
            ("Conductor", "Schaffner", "... and of whoever stands behind you.", "... und auf den, der hinter Ihnen steht.", 38.362f, 40.989f, 38.551f, 41.299f),
            ("Conductor", "Schaffner", "The cab. Driver, how is the pressure?", "Das Führerhaus. Lokführer, wie steht der Druck?", 42.049f, 45.449f, 42.049f, 44.969f),
            ("Driver", "Lokführer", "High. Like my nerves.", "Hoch. Wie meine Nerven.", 45.264f, 47.824f, 44.784f, 47.634f),
            ("Conductor", "Schaffner", "One rule on this train. Nobody gets off before the tunnel.", "Eine Regel in diesem Zug. Niemand steigt vor dem Tunnel aus.", 48.576f, 52.596f, 48.576f, 53.386f),
            ("Conductor", "Schaffner", "... Nobody.", "... Niemand.", 52.686f, 53.766f, 53.359f, 54.469f),
        },
        ["amberhive"] = new[]
        {
            ("Keeper", "Keeper", "Welcome to Amberhive. Mind the bees, they were here first.", "Willkommen in Amberhive. Achtet auf die Bienen, die waren zuerst da.", 1.2f, 5.56f, 1.2f, 6.35f),
            ("Keeper", "Keeper", "Drone Dock. Arrivals land here. Departures buzz off.", "Das Drone Dock. Hier wird gelandet. Und abgeschwirrt.", 8.6f, 13.85f, 8.6f, 13.85f),
            ("Keeper", "Keeper", "Mead Hall. Supper at six. The bell is for emergencies only.", "Die Mead Hall. Essen um sechs. Die Glocke nur im Notfall.", 14f, 19.63f, 14f, 19.36f),
            ("Keeper", "Keeper", "The Honey Well. The bridge turns by itself, so wait for the click.", "Der Honigbrunnen. Die Brücke dreht sich von selbst, also wartet auf das Klicken.", 20.2f, 25.13f, 20.2f, 26.1f),
            ("Keeper", "Keeper", "Shortcut from the Crown! Keep your visor shut.", "Abkürzung von der Krone! Visier zu lassen.", 27.4f, 30.57f, 27.4f, 31.24f),
            ("Keeper", "Keeper", "Honey flood. If you hear a gurgle, get up on the ledge.", "Honigflut. Wenn es gluckert: rauf auf den Steg.", 31.9f, 36.51f, 31.9f, 35.84f),
            ("Keeper", "Keeper", "Presses, cellar... every drop is counted. Mostly.", "Pressen, Keller ... jeder Tropfen wird gezählt. Meistens.", 36.9f, 42.87f, 36.9f, 43.1f),
            ("Keeper", "Keeper", "And Her Majesty. Bow low, and never touch the crown.", "Und Ihre Majestät. Tief verbeugen, und die Krone niemals anfassen.", 43.6f, 48.73f, 43.6f, 50.49f),
        },
    };
}
