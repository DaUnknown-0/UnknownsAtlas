// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Glacier Lodge, Gruppe B. Fabrik dieser Gruppe (AtlasMechanicsWinter fragt sie); die Bausteine selbst liegen in
// AtlasGlacierB_*.cs. Mehrstufige Aufgaben laufen unter einer Art:
//   "infusion"  (AlignEngineOutput): GbGuestsMechanic waehlt an der Konsole Sauna (infusion) oder Bar (taproom).
//   "chop"      (FuelEngines, wie "refuel"): gerade Schritte am Holzstapel (chop), ungerade am Ofen (stoke).
//   "snowprobe" (UploadData, wie "audio"): Schritt 0 an einem Messpunkt (snowprobe), Schritt 1 an der Tafel (riskboard).

namespace UnknownsAtlas;

internal static class GlacierMechanicsB
{
    internal static IAtlasMechanic Create(string kind, int step) => kind switch
    {
        "infusion" => new GbGuestsMechanic(),
        "taproom" => new GbTaproomMechanic(),
        "chop" => step % 2 == 0 ? new GbChopMechanic() : new GbStokeMechanic(),
        "stoke" => new GbStokeMechanic(),
        "snowprobe" => step >= 1 ? new GbRiskboardMechanic() : new GbSnowprobeMechanic(),
        "riskboard" => new GbRiskboardMechanic(),
        "skiwax" => new GbSkiwaxMechanic(),
        "resurface" => new GbResurfaceMechanic(),
        _ => null,
    };
}
