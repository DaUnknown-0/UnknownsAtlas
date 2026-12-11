// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Hollowmere, Gruppe C. Fabrik dieser Gruppe (AtlasMechanicsWinter fragt sie); die Bausteine selbst liegen in
// AtlasManorC_*.cs. "warmup" ist kein Baustein: es kleidet das Scan-Minispiel des Spiels um (AtlasManorC_Warmup.cs), damit der
// fuer andere sichtbare Scan bleibt; deshalb steht es hier nicht.

namespace UnknownsAtlas;

internal static class ManorMechanicsC
{
    internal static IAtlasMechanic Create(string kind, int step) => kind switch
    {
        "recipe" => new WmRecipeMechanic(),
        // wie "refuel": gerade Schritte am Kanister, ungerade am Generator
        "handpump" => step % 2 == 0 ? new WmHandpumpMechanic() : new WmFunnelMechanic(),
        "funnel" => new WmFunnelMechanic(),
        "measure" => new WmMeasureMechanic(),
        "snap" => new WmSnapMechanic(),
        "chestnuts" => new WmChestnutsMechanic(),
        "stickroast" => new WmStickroastMechanic(),
        "pullstart" => new WmPullstartMechanic(),
        "orders" => new WmOrdersMechanic(),
        "matchlight" => new WmMatchlightMechanic(),
        _ => null,
    };
}
