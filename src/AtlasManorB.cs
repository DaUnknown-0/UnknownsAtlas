// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Hollowmere, Gruppe B. Fabrik dieser Gruppe (AtlasMechanicsWinter fragt sie); die Bausteine selbst liegen in
// AtlasManorB_*.cs (gemeinsame Helfer: AtlasManorB_Kit.cs).
//
//   hearth      O2-Sabotage: Scheite, Streichholz, Blasebalg (zwei Stationen)
//   darksearch  Licht-Sabotage: im Kerzenschein die verrusste Sicherung tauschen, Hauptschalter hoch
//   seals       Reaktor-Sabotage: Eis von fuenf Siegeln reiben, halten wie "alarm"
//   tuner       Comms-Sabotage: Eis von der Antenne klopfen, dann grob und fein abstimmen
//   dome        Chart Course: Himmel hinter dem Kuppelspalt verschieben, drei Hauptsterne antippen
//   scope       Stabilize Steering: scharf stellen, dann das Objekt im Fadenkreuz halten
//   sweep       Clean O2 Filter: Buerste in drei Zuegen den Schacht hoch
//   slidebox    Unlock Manifolds: vier Riegel in der richtigen Reihenfolge, Deckel springt auf

namespace UnknownsAtlas;

internal static class ManorMechanicsB
{
    internal static IAtlasMechanic Create(string kind, int step) => kind switch
    {
        "hearth" => new MbHearthMechanic(),
        "darksearch" => new MbDarkSearchMechanic(),
        "seals" => new MbSealsMechanic(),
        "tuner" => new MbTunerMechanic(),
        "dome" => new MbDomeMechanic(),
        "scope" => new MbScopeMechanic(),
        "sweep" => new MbSweepMechanic(),
        "slidebox" => new MbSlideBoxMechanic(),
        _ => null,
    };
}
