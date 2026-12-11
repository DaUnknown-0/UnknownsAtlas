// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Hollowmere, Gruppe D (Auftrag CR, 11.12.2026). Fabrik dieser Gruppe (WinterMechanics fragt sie).
//   crows   Shoo the Crows (ClearAsteroids, Hollowmere Winter): Gartenglocke laeuten, wenn eine Kraehe landet (AtlasManorD_Crows.cs)

namespace UnknownsAtlas;

internal static class ManorMechanicsD
{
    internal static IAtlasMechanic Create(string kind, int step) => kind switch
    {
        "crows" => new WmCrowsMechanic(),
        _ => null,
    };
}
