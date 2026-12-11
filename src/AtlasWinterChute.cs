// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "chute" (Empty Chute der Winterkarten, Auftrag EC 11.12.2026). Zwei Schritte an zwei Stationen:
//   Schritt 0 (oben, ChuteJamMechanic in AtlasWinterChute_Jam.cs): in der offenen Schachtklappe stecken fuenf lange Stuecke
//   kreuz und quer verkeilt. Nur ein Stueck, auf dem keines mehr liegt, laesst sich herausziehen; wer an einem verdeckten
//   zieht, ruettelt nur (Fehler, die Stuecke darueber blinken rot).
//   Schritt 1 (unten, ChuteSortMechanic in AtlasWinterChute_Sort.cs): unten kommt der Inhalt einzeln aus dem Schacht. Ein
//   Klick stellt die Weichenklappe um; jedes Stueck muss in den Behaelter, auf dessen Schild es abgebildet ist. Landet es im
//   falschen, springt es wieder heraus und kommt noch einmal (Fehler).
// Bilder (ueber TaskArt der Karte, fehlt eins, steht eine schlichte Flaeche): task_chute_piece0..2.png (lange Stuecke, waagerecht),
// task_chute_hatch.png (Klappenrahmen mit dunklem Schacht), task_chute_item0/1.png (Sortiergut der Klassen 0 und 1),
// task_chute_bin0/1.png (Behaelter der Klassen), task_chute_scene0/1.png (Hintergrund oben/unten).
// Hier: die Fabrik dieser Gruppe (WinterMechanics fragt sie) und gemeinsame Helfer.

using UnityEngine;

namespace UnknownsAtlas;

internal static class ChuteMechanics
{
    internal static IAtlasMechanic Create(string kind, int step) => kind switch
    {
        "chute" => step % 2 == 0 ? new ChuteJamMechanic() : new ChuteSortMechanic(),
        _ => null,
    };
}

internal static class ChuteKit
{
    /// <summary>Groesse eines Bildes in Einheiten (Bild: aus dem Sprite, Ersatzflaeche: deren Groesse).</summary>
    internal static Vector2 Size(WmcPic p, Vector2 plain)
    {
        if (p == null || p.Plain || p.R == null || p.R.sprite == null) return plain;
        var b = p.R.sprite.bounds.size;
        return new Vector2(b.x, b.y);
    }

    internal static void Order(WmcPic p, int order)
    {
        if (p?.R == null) return;
        p.R.sortingOrder = order;
        var t = p.R.transform;
        t.localPosition = new Vector3(t.localPosition.x, t.localPosition.y, -order * 0.01f);
    }

    /// <summary>Gedrehtes Rechteck (Mitte, Laengsachse, halbe Laenge und halbe Dicke).</summary>
    internal struct Box
    {
        public Vector2 C, U;
        public float L, H;

        public Box(Vector2 c, float angleDeg, float halfLen, float halfThick)
        {
            C = c; L = halfLen; H = halfThick;
            float a = angleDeg * Mathf.Deg2Rad;
            U = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        public Vector2 N => new(-U.y, U.x);

        public bool Contains(Vector2 p)
        {
            var d = p - C;
            return Mathf.Abs(Vector2.Dot(d, U)) <= L && Mathf.Abs(Vector2.Dot(d, N)) <= H;
        }

        private float Radius(Vector2 axis) => Mathf.Abs(Vector2.Dot(U, axis)) * L + Mathf.Abs(Vector2.Dot(N, axis)) * H;

        /// <summary>Ueberschneiden sich zwei gedrehte Rechtecke? (Trennachsen: die vier Kantenrichtungen.)</summary>
        public static bool Overlap(Box a, Box b)
        {
            var d = b.C - a.C;
            foreach (var axis in new[] { a.U, a.N, b.U, b.N })
                if (Mathf.Abs(Vector2.Dot(d, axis)) > a.Radius(axis) + b.Radius(axis)) return false;
            return true;
        }
    }
}
