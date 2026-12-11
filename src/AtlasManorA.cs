// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Hollowmere, Gruppe A. Fabrik dieser Gruppe (AtlasMechanicsWinter fragt sie); die Bausteine selbst liegen in
// AtlasManorA_*.cs, gemeinsame Helfer in AtlasManorA_Kit.cs. Grafik und Texte kommen ueber TaskArt/TaskText der Karte, jede
// Mechanik kann also ein zweites Kleid tragen.
//
//   tapedeck    Upload Data           (Schritt 0 aufnehmen, Schritt 1 Band einfaedeln und Hebel)
//   sack        Empty Garbage         (Schritt 0 fuellen und zubinden, Schritt 1 werfen)
//   bulbs       Fix Wiring            (defekte Birne finden und tauschen, im dritten Schritt zwei)
//   signature   Swipe Card            (eintauchen, unterschreiben, abloeschen)
//   wallsafe    Unlock Safe           (Bild schieben, Zettel suchen, Kombination drehen)
//   moodlight   Calibrate Distributor (drei Lichtanteile auf das Zielbild schieben)
//   boilers     Reset Breakers        (drei Manometer gleichzeitig im gruenen Feld halten)
//   patchboard  Divert Power          (Schritt 0 Kabel stecken, Schritt 1 Federhebel halten)

namespace UnknownsAtlas;

internal static class ManorMechanicsA
{
    internal static IAtlasMechanic Create(string kind, int step) => kind switch
    {
        "tapedeck" => new TapeDeckMechanic(step),
        "sack" => new SackMechanic(step),
        "bulbs" => new BulbsMechanic(),
        "signature" => new SignatureMechanic(),
        "wallsafe" => new WallSafeMechanic(),
        "moodlight" => new MoodLightMechanic(),
        "boilers" => new BoilersMechanic(),
        "patchboard" => new PatchboardMechanic(step),
        _ => null,
    };
}
