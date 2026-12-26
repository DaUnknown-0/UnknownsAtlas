// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasImpVision - sieht dieser Spieler wie ein Impostor? In The Other Roles gilt das je nach Host-Option auch fuer
// Jackal, Sidekick, Spy, Jester und Thief (Helpers.hasImpVision). Ohne TOR zaehlt nur der echte Impostor.

using System;
using System.Reflection;
using BepInEx.Unity.IL2CPP;

namespace UnknownsAtlas;

internal static class AtlasImpVision
{
    private static bool _bound;
    private static Func<NetworkedPlayerInfo, bool> _tor;
    private static int _at = -100;
    private static byte _id = byte.MaxValue;
    private static bool _last;

    /// <summary>Fuer Takte: die letzte Antwort gilt 10 Frames (TOR sucht dafuer mehrere Rollen durch).</summary>
    internal static bool Has(NetworkedPlayerInfo player)
    {
        if (player == null) return false;
        if (player.PlayerId == _id && AtlasFrame.Stamp - _at is >= 0 and < 10) return _last;
        _id = player.PlayerId;
        _at = AtlasFrame.Stamp;
        return _last = Ask(player);
    }

    private static bool Ask(NetworkedPlayerInfo player)
    {
        if (player.Role == null) return false;
        if (player.Role.IsImpostor) return true;
        if (!_bound) Bind();
        if (_tor == null) return false;
        try { return _tor(player); }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogWarning($"[Atlas/Vision] TOR vision check switched off: {e.Message}");
            _tor = null;
            return false;
        }
    }

    private static void Bind()
    {
        _bound = true;
        try
        {
            if (!IL2CPPChainloader.Instance.Plugins.TryGetValue("me.eisbison.theotherroles", out var info) || info.Instance == null) return;
            var m = info.Instance.GetType().Assembly.GetType("TheOtherRoles.Helpers", false)
                ?.GetMethod("hasImpVision", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(NetworkedPlayerInfo) }, null);
            if (m != null) _tor = (Func<NetworkedPlayerInfo, bool>)Delegate.CreateDelegate(typeof(Func<NetworkedPlayerInfo, bool>), m);
            else AtlasPlugin.Logger.LogWarning("[Atlas/Vision] Helpers.hasImpVision not found, only impostors keep their vision in a crisis");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/Vision] {e.Message}"); }
    }
}
