// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasGallery - das Porträt "The Founder" auf der Staffelei der Galerie (User 01.10.): seine Augen folgen
// dem LOKALEN Spieler. Reiner Grusel, keine Information: jeder sieht nur, dass das Bild ihn selbst ansieht.
// Augenweiss liegt im Prop-Bild (museum_art "staffelei"), die Pupillen sind ein eigenes Sprite
// (task_museum_pupil.png) an AtlasMuseumData.PortraitEyes, knapp vor der Standlinie der Staffelei.

using System;
using UnityEngine;

namespace UnknownsAtlas;

internal static class AtlasGallery
{
    private const string LogPrefix = "[Atlas/Gallery]";
    private const int LayerObjects = 12;
    private const float Follow = 7f, Range = 14f;

    private static bool Museum => AtlasMuseumBuilder.Active && AtlasMuseumBuilder.D.Key == "museum";
    private static readonly SpriteRenderer[] Pupils = new SpriteRenderer[2];
    private static SpriteRenderer _easel;
    private static Vector2 _look, _shown;
    private static float _shownA = -1f, _z;

    public static void Reset()
    {
        Pupils[0] = Pupils[1] = null;
        _easel = null;
        _look = _shown = Fast.Zero2;
        _shownA = -1f;
    }

    public static void Build(ShipStatus ship, Transform worldRoot)
    {
        Reset();
        var eyes = AtlasMuseumData.PortraitEyes;
        if (eyes == null || eyes.Length < 2) return;
        var spr = AtlasAssets.TaskSprite("task_museum_pupil.png", AtlasMuseumData.PropPixelsPerMeter, new Vector2(0.5f, 0.5f));
        if (spr == null) return;
        foreach (var sr in ship.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr != null && sr.name.StartsWith("Prop_staffelei_", StringComparison.Ordinal)) { _easel = sr; break; }
        float z = (_easel != null ? _easel.transform.position.z : AtlasMuseumBuilder.SortZ(AtlasMuseumData.PortraitBaseY)) - 0.0001f;
        _z = z;
        var ls = worldRoot.lossyScale;
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject($"Atlas_Gallery_Pupil_{i}") { layer = LayerObjects };
            go.transform.SetParent(worldRoot, false);
            go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f);       // das Ship ist skaliert
            go.transform.position = new Vector3(eyes[i].x, eyes[i].y, z);
            Pupils[i] = go.AddComponent<SpriteRenderer>();
            Pupils[i].sprite = spr;
            AtlasMuseumBuilder.Mask(Pupils[i]);
        }
        AtlasPlugin.Logger.LogInfo($"{LogPrefix} portrait eyes at {eyes[0].x:F2}/{eyes[0].y:F2}, easel {(_easel != null ? "found" : "missing")}");
    }

    public static void Tick(float dt)
    {
        if (!Museum || !Fast.Alive(Pupils[0]) || !Fast.Alive(Pupils[1])) return;
        try
        {
            var eyes = AtlasMuseumData.PortraitEyes;
            float wx = 0f, wy = 0f;
            if (AtlasFrame.Me != null)
            {
                var me = AtlasFrame.MePos;
                float dx = me.x - (eyes[0].x + eyes[1].x) / 2f, dy = me.y + 0.5f - (eyes[0].y + eyes[1].y) / 2f;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len < Range && len > 1e-5f) { float k = Mathf.Clamp01(len / 1.5f) / len; wx = dx * k; wy = dy * k; }
            }
            float follow = Mathf.Clamp01(dt * Follow);
            _look = Fast.V2(_look.x + (wx - _look.x) * follow, _look.y + (wy - _look.y) * follow);
            // Pupille innerhalb des Augenweiss: Halbachse minus Pupillenradius (Pupille = 45 % des Weiss)
            float rx = AtlasMuseumData.PortraitEyeRx * 0.55f, ry = AtlasMuseumData.PortraitEyeRy * 0.55f;
            float a = Fast.Alive(_easel) ? _easel.color.a : 1f;               // Durchsicht-Blende mitmachen
            // Blick und Blende unveraendert (Unterschied unter einem Fuenfzigstel Pixel): nichts zu schreiben
            if (a == _shownA && Mathf.Abs(_look.x - _shown.x) < 0.002f && Mathf.Abs(_look.y - _shown.y) < 0.002f) return;
            _shown = _look; _shownA = a;
            for (int i = 0; i < 2; i++)
            {
                var t = Pupils[i].transform;
                t.position = Fast.V3(eyes[i].x + _look.x * rx, eyes[i].y + _look.y * ry, _z);
                Pupils[i].color = Fast.Rgba(1f, 1f, 1f, a);
            }
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} tick: {e.Message}"); }
    }
}
