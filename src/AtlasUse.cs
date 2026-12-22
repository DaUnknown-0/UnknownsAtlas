// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasUse - der Use-Knopf fuer Dinge in der Welt (Hochsitz, Gondel, Achterbahn, Kostuem, Hau den Lukas).
// Herausgeloest aus AtlasLookout (Muster wie an den Kameras): Jede Mechanik bietet in ihrem Tick per
// Offer() an, was der Knopf gerade tun soll; das erste Angebot eines Frames gewinnt. Commit() am Ende des
// Frames setzt Symbol und Beschriftung oder gibt den Knopf an Vanilla zurueck.
// - Klick ueber einen Listener am PassiveButton plus Taste E; kein DoClick-Detour (Dedup-Risiko, siehe
//   Memory "Il2Cpp-Dedup-Detour")
// - ein Angebot in der Naehe einer Station gilt nur, wenn Vanilla gerade kein eigenes Ziel hat
//   (Konsole, Vent, Leiche); ein Angebot "im Fahrgeschaeft" (Aussteigen) immer
// - Symbole sind 256-px-Bilder (tools/gen_climb_button.py und Nachfolger), so gross wie das Vanilla-Symbol

using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace UnknownsAtlas;

internal static class AtlasUse
{
    private const string LogPrefix = "[Atlas/Use]";

    private static string _label, _icon;
    private static bool _enabled;
    private static Action _act;
    private static bool _owned;
    private static IntPtr _hooked;
    private static readonly Dictionary<string, Sprite> Icons = new();

    public static void Reset()
    {
        _label = null; _icon = null; _act = null;
    }

    /// <summary>Knopf fuer diesen Frame anbieten. always = auch wenn Vanilla ein Ziel hat (im Fahrgeschaeft);
    /// enabled = false zeigt den Knopf ausgegraut (z. B. "WAIT 12").</summary>
    public static void Offer(string label, string iconFile, Action onUse, bool always = false, bool enabled = true)
    {
        if (_label != null) return;
        if (!always)
        {
            var ub = HudManager.InstanceExists ? HudManager.Instance.UseButton : null;
            if (ub == null || ub.currentTarget != null) return;
        }
        _label = label; _icon = iconFile; _act = enabled ? onUse : null; _enabled = enabled;
    }

    // Jede Station, die ihren Use-Punkt hier prueft, landet in dieser Liste (AppDomain "UnknownsAtlas.UseSpots",
    // Vector2[] der aktiven Karte). Andere Plugins koennen so vermeiden, eigene Use-Objekte direkt
    // auf einen dieser Punkte zu stellen (28.10.: ein Schrank am Pendelwagen-Anleger, der Wagen nahm ihm den Use-Knopf weg).
    private static readonly HashSet<(int, int)> SpotKeys = new();
    private static readonly List<Vector2> Spots = new();
    private static string _spotMap;

    private static void NoteSpot(Vector2 spot)
    {
        string map = null;
        try { map = AppDomain.CurrentDomain.GetData("UnknownsAtlas.ActiveMap") as string; } catch { }
        if (map != _spotMap) { _spotMap = map; SpotKeys.Clear(); Spots.Clear(); Publish(); }
        if (map == null || !SpotKeys.Add((Mathf.RoundToInt(spot.x * 10f), Mathf.RoundToInt(spot.y * 10f)))) return;
        Spots.Add(spot);
        Publish();
    }

    private static void Publish()
    {
        try { AppDomain.CurrentDomain.SetData("UnknownsAtlas.UseSpots", Spots.ToArray()); } catch { }
    }

    /// <summary>Host: steht der Absender einer Stationsmeldung plausibel an der Station? Reichweite des Clients plus
    /// Spielraum fuer die Netzverzoegerung (der Host sieht die Position etwas spaeter). Gegen Meldungen aus der Ferne
    /// (Krisen, Sturmholz): sonst loest ein veraenderter Client eine Zwei-Personen-Krise allein und von ueberall.</summary>
    public static bool HostNear(PlayerControl from, Vector2 spot, float radius)
    {
        if (from == null || from.Data == null || from.Data.IsDead || from.inVent) return false;
        return Vector2.Distance(from.GetTruePosition(), spot) < radius + HostSlack;
    }

    internal static bool ClearLine(PlayerControl player, Vector2 spot) =>
        !PhysicsHelpers.AnythingBetween(player.GetTruePosition(), spot, 1 << AtlasMuseumBuilder.LayerShip, false);

    private const float HostSlack = 2f;

    /// <summary>Gemeinsame Bedingung fuer Stationen in der Welt: lebend, frei beweglich, nichts offen.</summary>
    public static bool CanReach(PlayerControl lp, Vector2 spot, float radius)
    {
        NoteSpot(spot);
        // In den Takten (zig Stationen je Frame, lp ist immer der eigene Spieler) genuegt der Schnappschuss des Frames
        if (AtlasFrame.InTick) return Fast.Within(AtlasFrame.MePos, spot, radius) && AtlasFrame.MeFree;
        return Free(lp) && Fast.Dist(lp.GetTruePosition(), spot) < radius;
    }

    /// <summary>CanReach ohne festen Punkt: lebend, frei beweglich, nichts offen.</summary>
    public static bool Free(PlayerControl lp)
    {
        if (lp == null || lp.Data == null || lp.Data.IsDead || lp.inVent || !lp.CanMove) return false;
        return Minigame.Instance == null && MeetingHud.Instance == null;
    }

    /// <summary>Ende des Frames: Angebot anwenden oder den Knopf zurueckgeben.</summary>
    public static void Commit()
    {
        string label = _label, icon = _icon;
        var act = _act;
        _label = null; _icon = null;
        if (label == null && !_owned && !_petSwapped) { _act = null; return; }      // nichts anzubieten, nichts zurueckzugeben
        var ub = HudManager.InstanceExists ? HudManager.Instance.UseButton : null;
        if (ub == null) return;
        if (label == null)
        {
            _act = null;
            if (_owned) { _owned = false; try { ub.SetTarget(null); } catch { } }
            GivePetBack(ub);
            return;
        }
        try
        {
            TakeFromPet(ub);
            if (_hooked != ub.Pointer)
            {
                var pb = ub.GetComponent<PassiveButton>();
                if (pb != null) pb.OnClick.AddListener((Action)OnClick);
                _hooked = ub.Pointer;
            }
            var sprite = Icon(ub, icon);
            if (sprite != null) ub.graphic.sprite = sprite;
            if (_enabled) ub.SetEnabled(); else ub.SetDisabled();
            var lt = ub.buttonLabelText;
            if (Fast.Alive(lt) && lt.text != label) lt.text = label;
            _owned = true;
            _act = act;
            if (_enabled && Input.GetKeyDown(KeyCode.E) && KeyboardFree()) OnClick();  // Use-Taste auf der Tastatur
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} button: {e.Message}"); }
    }

    // Spieler mit Haustier (User 23.10.: "Train: mit Pet geht's nicht hoch"): ohne Vanilla-Ziel tauscht das Spiel
    // den Use-Knopf gegen den Streichel-Knopf (HudManager.ToggleUseAndPetButton, jeder Physik-Schritt). Unser
    // Angebot lag dann auf einem unsichtbaren Knopf. Solange wir anbieten, kommt der Use-Knopf zurueck und der
    // Streichel-Knopf geht weg; Commit laeuft im HudManager.Update-Postfix, also nach dem Physik-Schritt desselben
    // Frames. Nur wenn das Spiel gerade den Streichel-Knopf zeigt (beide aus = HUD versteckt, nicht anfassen).
    private static bool _petSwapped;

    private static void TakeFromPet(UseButton ub)
    {
        try
        {
            var pet = HudManager.InstanceExists ? HudManager.Instance.PetButton : null;
            if (pet == null || !pet.gameObject.activeSelf) return;
            pet.gameObject.SetActive(false);
            if (!ub.gameObject.activeSelf) ub.gameObject.SetActive(true);
            if (!_petSwapped) AtlasPlugin.Logger.LogInfo($"{LogPrefix} pet button swapped for the use button");
            _petSwapped = true;
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} pet swap: {e.Message}"); }
    }

    // 06.11. (User: E an Kerze/Beschwoerungskreis streichelte das Haustier): das Spiel schaltet den Streichel-Knopf nach
    // JEDEM Physik-Schritt wieder ein (PlayerControl.FixedUpdate -> HudManager.ToggleUseAndPetButton, ohne Vanilla-Ziel),
    // also noch vor der Tasten- und Klickverarbeitung des Frames; Commit nimmt ihn erst am Frame-Ende weg. Streicheln
    // laeuft nur ueber PetButton.DoClick -> PlayerControl.TryPet, und DoClick bricht bei inaktivem Knopf ab (im
    // GameAssembly nachgelesen). Solange wir anbieten, darum gleich nach dem Physik-Schritt wieder wegnehmen.
    // PlayerControl.FixedUpdate patcht TOR selbst, also kein Dedup-Risiko (Memory "Il2Cpp-Dedup-Detour").
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.FixedUpdate))]
    private static class KeepPetAway
    {
        private static void Postfix(PlayerControl __instance)
        {
            if (!AtlasFrame.IsMe(__instance)) return;                       // laeuft fuer jeden Spieler in jedem Physik-Schritt
            var ub = HudManager.InstanceExists ? HudManager.Instance.UseButton : null;
            if (!Fast.Alive(ub)) return;
            // 06.11. (User: "man muss erst den Pet-Knopf druecken, um etwas aufzuheben"): im Streichel-Zweig ruft
            // ToggleUseAndPetButton UseButton.SetTarget nie auf, der Use-Knopf behielt sein letztes Ziel (Konsole von
            // vorhin, Lobby-Laptop). Jedes Angebot sah "Vanilla hat ein Ziel" und schwieg, bis ein Streicheln den Tausch
            // einmal umdrehte. Hier zuruecksetzen, wie es das Spiel fuer Spieler ohne Haustier jeden Schritt selbst tut.
            if (ub.currentTarget != null && __instance.closest == null && __instance.CanMove) ub.SetTarget(null);
            if (_owned) TakeFromPet(ub);
        }
    }

    // zurueck in den Zustand, den das Spiel ohne uns haette (falls es nur bei Aenderungen umschaltet)
    private static void GivePetBack(UseButton ub)
    {
        if (!_petSwapped) return;
        _petSwapped = false;
        try
        {
            var pet = HudManager.InstanceExists ? HudManager.Instance.PetButton : null;
            if (pet == null || ub.currentTarget != null) return;     // Vanilla hat inzwischen ein Ziel: Use-Knopf bleibt
            ub.gameObject.SetActive(false);
            pet.gameObject.SetActive(true);
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} pet give back: {e.Message}"); }
    }

    /// <summary>E gehoert dem Spiel nur, wenn kein Chat, keine Karte und kein Minispiel offen ist. Ein
    /// "always"-Angebot (CLIMB DOWN oben auf dem Hochsitz) fragte sonst nichts ab: ein "e" beim Tippen
    /// oder bei offener Karte holte den Spieler herunter.</summary>
    private static bool KeyboardFree()
    {
        try
        {
            var chat = HudManager.InstanceExists ? HudManager.Instance.Chat : null;
            if (chat != null && chat.IsOpenOrOpening) return false;
            if (MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen) return false;
            if (Minigame.Instance != null) return false;
        }
        catch { }
        return true;
    }

    private static Sprite Icon(UseButton ub, string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        if (Icons.TryGetValue(file, out var s) && s != null) return s;
        float w = ub.graphic != null && ub.graphic.sprite != null ? ub.graphic.sprite.bounds.size.x : 1f;
        // nur beim ersten Mal messen: danach liegt schon unser Symbol auf dem Knopf
        if (Icons.Count > 0) foreach (var o in Icons.Values) if (o != null) { w = o.bounds.size.x; break; }
        s = AtlasAssets.TaskSprite(file, 256f / Mathf.Max(0.2f, w), Fast.V2(0.5f, 0.5f));
        if (s == null) s = AtlasAssets.TaskSprite("task_climb_button.png", 256f / Mathf.Max(0.2f, w), Fast.V2(0.5f, 0.5f));
        Icons[file] = s;
        return s;
    }

    private static void OnClick()
    {
        if (!_owned) return;
        var act = _act;
        _act = null;                                                       // ein Klick, eine Aktion
        try { act?.Invoke(); }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} action: {e.Message}"); }
    }
}
