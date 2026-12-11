// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Glacier Lodge, Gruppe A. Fabrik dieser Gruppe (AtlasMechanicsWinter fragt sie); die Bausteine selbst liegen in
// AtlasGlacierA_*.cs, gemeinsame Helfer in AtlasGlacierA_Kit.cs. Grafik und Texte kommen ueber TaskArt/TaskText der Karte, jede
// Mechanik kann also ein zweites Kleid tragen.
//
//   skipass     Swipe Card          (Pass im Lichtfenster vom Leser nehmen, Drehkreuz durchdruecken)
//   cablebrake  Unlock Manifolds    (drei Federhebel in der Reihenfolge der Lampen in die Raste ziehen)
//   geartrain   Start Reactor       (drei Zahnraeder auf die passenden Achsen, Start)
//   swing       Stabilize Steering  (pendelnde Kabine drei Sekunden im ruhigen Bereich halten)
//   snowcannon  Clear Asteroids     (Wurfbogen zielen, vier apere Flecken zuschneien)
//   shovel      Clean O2 Filter     (Schnee schaufeln und mit schnellem Zug wegschleudern)
//   brakewheel  Reset Reactor       (Sabotage: Handrad kurbeln, Bremsdruck im Haltefeld)
//   siren       Restore Oxy         (Sabotage: Sirene hochkurbeln, Warnflaggen-Hebel umlegen)
//   thaw        Fix Wiring          (Eis wegfoehnen ohne Ueberhitzen, Schalter hoch)
//   windgauge   Polish Ruby         (Eis von den Schalen klopfen, Rad anwerfen, Fahne richtet sich aus)

namespace UnknownsAtlas;

internal static class GlacierMechanicsA
{
    internal static IAtlasMechanic Create(string kind, int step) => kind switch
    {
        "skipass" => new GaSkiPassMechanic(),
        "cablebrake" => new GaCableBrakeMechanic(),
        "geartrain" => new GaGearTrainMechanic(),
        "swing" => new GaSwingMechanic(),
        "snowcannon" => new GaSnowCannonMechanic(),
        "shovel" => new GaShovelMechanic(),
        "brakewheel" => new GaBrakeWheelMechanic(),
        "siren" => new GaSirenMechanic(),
        "thaw" => new GaThawMechanic(),
        "windgauge" => new GaWindGaugeMechanic(),
        _ => null,
    };
}
