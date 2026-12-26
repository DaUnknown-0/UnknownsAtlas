// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasMapHint - Name und ein Satz zu jeder Karte im Lobby-Kartenwaehler, sobald die Maus ueber dem Symbol steht. Mit allen
// Mods stehen dort rund 15 kleine runde Symbole; bisher sah man erst nach dem Klick (der die Karte fuer alle umstellt),
// welche Karte es ist. Eine Tafel fuer alle Knoepfe, rein lokal.

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

internal static class AtlasMapHint
{
    private const string LogPrefix = "[Atlas/MapHint]";
    private const string Atlas = "Unknown's Atlas", Halloween = "Unknown's Halloween", ColdCase = "Unknown's Cold Case";

    private static readonly Dictionary<string, (string Name, string Line, string Mod)> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["museum"] = ("Vesper Museum", "Night shift among the exhibits. Better not wake the T. rex.", Atlas),
        ["wald"] = ("Forest Station", "A ranger station in the pines, with storms, falling trees and a lookout.", Atlas),
        ["park"] = ("Moonlight Carnival", "A funfair at night: Ferris wheel, coaster shuttle and fireworks.", Atlas),
        ["train"] = ("Polaris Express", "A night train at full speed, with ticket checks and a jammed regulator.", Atlas),
        ["amberhive"] = ("Amberhive", "A honey works with a turning bridge and honey floods.", Atlas),
        ["villa"] = ("Hollowmere Manor", "A haunted manor. Keep an eye on the statues.", Halloween),
        ["graveyard"] = ("Ravenhollow", "An old graveyard in the fog.", Halloween),
        ["wmanor"] = ("Hollowmere Manor: Winter", "The haunted manor under deep snow.", ColdCase),
        ["glacier"] = ("Glacier Lodge", "A mountain lodge with an ice rink and a cable car.", ColdCase),
        ["krampusmarket"] = ("Krampus Market", "A Christmas market after closing time.", ColdCase),
        ["polarwinter"] = ("Christmas Eve Express", "The night train on Christmas Eve.", ColdCase),
    };

    /// <summary>AtlasMaps.Describe: Text eines anderen Plugins fuer seine Karte.</summary>
    internal static void Describe(string key, string name, string line, string mod)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(name)) return;
        Known[key] = (name, line ?? "", mod ?? "");
    }

    private static readonly List<(Transform At, string Text)> Entries = new();
    private static GameObject _board;
    private static TextMeshPro _text;
    private static SpriteRenderer _back, _edge;
    private static float _minX, _maxX;

    internal static int Count => Entries.Count;

    /// <summary>Beim Aufbau des Kartenwaehlers, bevor die Knoepfe eingetragen werden.</summary>
    internal static void Begin(GameOptionsMapPicker picker)
    {
        Entries.Clear();
        if (_board != null) Object.Destroy(_board);
        _board = null;
        _minX = float.NegativeInfinity; _maxX = float.PositiveInfinity;
        var mask = picker.ButtonClickMask;
        if (mask != null) { var b = mask.bounds; _minX = b.min.x; _maxX = b.max.x; }
    }

    internal static void AddMap(PassiveButton button, string key, string label)
    {
        if (Known.TryGetValue(key, out var k)) Add(button, k.Name, k.Line, k.Mod);
        else Add(button, label, "", "");
    }

    internal static void AddVanilla(PassiveButton button, MapNames map) => Add(button, map switch
    {
        MapNames.Skeld => "The Skeld",
        MapNames.Mira => "MIRA HQ",
        MapNames.Polus => "Polus",
        MapNames.Airship => "The Airship",
        MapNames.Fungle => "The Fungle",
        MapNames.Dleks => "dlekS ehT",
        _ => map.ToString(),
    }, "", "");

    private static void Add(PassiveButton button, string name, string line, string mod)
    {
        if (button == null || string.IsNullOrEmpty(name)) return;
        string text = $"<b>{name}</b>";
        if (line.Length > 0) text += $"\n<size=78%>{line}</size>";
        if (mod.Length > 0) text += $"\n<size=66%><color=#E3B64F>{mod}</color></size>";
        int i = Entries.Count;
        Entries.Add((button.transform, text));
        button.OnMouseOver ??= new UnityEngine.Events.UnityEvent();
        button.OnMouseOut ??= new UnityEngine.Events.UnityEvent();
        button.OnMouseOver.AddListener((Action)(() => Show(i)));
        button.OnMouseOut.AddListener((Action)Hide);
    }

    private static void Hide()
    {
        if (Fast.Alive(_board)) _board.SetActive(false);
    }

    internal static void Show(int i)
    {
        try
        {
            if (i < 0 || i >= Entries.Count || !Fast.Alive(Entries[i].At)) return;
            var (at, text) = Entries[i];
            if (!Fast.Alive(_board)) Build(at);
            _text.text = text;
            var size = _text.GetPreferredValues(text, 3.4f, 0f);
            float w = Mathf.Min(size.x, 3.4f) + 0.3f, h = size.y + 0.2f;
            _text.rectTransform.sizeDelta = new Vector2(w - 0.24f, h);
            _back.transform.localScale = new Vector3(w, h, 1f);
            _edge.transform.localScale = new Vector3(w + 0.04f, h + 0.04f, 1f);
            var p = at.position;
            float x = Mathf.Clamp(p.x, _minX + w / 2f, Mathf.Max(_minX + w / 2f, _maxX - w / 2f));
            float half = 0.3f * Mathf.Abs(at.lossyScale.y);
            _board.transform.position = new Vector3(x, p.y - half - h / 2f - 0.08f, p.z - 5f);
            _board.SetActive(true);
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"{LogPrefix} {e.Message}"); }
    }

    private static void Build(Transform at)
    {
        int layer = at.gameObject.layer;
        _board = new GameObject("Atlas_MapHint") { layer = layer };
        _board.transform.SetParent(at.parent, false);
        var ls = at.parent.lossyScale;
        if (ls.x != 0f && ls.y != 0f) _board.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f);
        var near = at.GetComponentInChildren<SpriteRenderer>(true);
        int sortLayer = near != null ? near.sortingLayerID : 0, order = (near != null ? near.sortingOrder : 0) + 40;
        _edge = Quad("edge", new Color(0.89f, 0.71f, 0.31f, 0.9f), 0.02f, order);
        _back = Quad("back", new Color(0.07f, 0.08f, 0.11f, 0.97f), 0.01f, order + 1);
        var go = new GameObject("text") { layer = layer };
        go.transform.SetParent(_board.transform, false);
        _text = go.AddComponent<TextMeshPro>();
        var src = HudManager.InstanceExists ? HudManager.Instance.GetComponentInChildren<TextMeshPro>(true) : null;
        if (src != null) { _text.font = src.font; _text.fontSharedMaterial = src.fontSharedMaterial; }
        _text.fontSize = 1.7f;
        _text.enableWordWrapping = true;
        _text.alignment = TextAlignmentOptions.Center;
        _text.color = Color.white;
        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null) { mr.sortingLayerID = sortLayer; mr.sortingOrder = order + 2; }

        SpriteRenderer Quad(string name, Color c, float z, int o)
        {
            var q = new GameObject(name) { layer = layer };
            q.transform.SetParent(_board.transform, false);
            q.transform.localPosition = new Vector3(0f, 0f, z);
            var sr = q.AddComponent<SpriteRenderer>();
            sr.sprite = Px;
            sr.color = c;
            sr.sortingLayerID = sortLayer;
            sr.sortingOrder = o;
            return sr;
        }
    }

    private static Sprite _px;
    private static Sprite Px
    {
        get
        {
            if (_px != null) return _px;
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _px = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            _px.hideFlags |= HideFlags.HideAndDontSave;
            return _px;
        }
    }
}
