// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele der Winterkarten (Hollowmere Winter, Glacier Lodge; Cold Case), 10.12.2026. Die Bausteine liegen in
// AtlasManorA*.cs, AtlasManorB*.cs, AtlasManorC*.cs, AtlasGlacierA*.cs und AtlasGlacierB*.cs; jede Gruppe hat ihre eigene
// Fabrik, hier werden sie nur der Reihe nach gefragt. Grafik und Texte kommen wie bei allen Bausteinen ueber
// AtlasMapDef.TaskArt/TaskText der Karte.

namespace UnknownsAtlas;

internal static class WinterMechanics
{
    internal static IAtlasMechanic Create(string kind, int step) =>
        ManorMechanicsA.Create(kind, step) ?? ManorMechanicsB.Create(kind, step) ?? ManorMechanicsC.Create(kind, step)
        ?? GlacierMechanicsA.Create(kind, step) ?? GlacierMechanicsB.Create(kind, step)
        ?? ManorMechanicsD.Create(kind, step) ?? ChuteMechanics.Create(kind, step);
}
