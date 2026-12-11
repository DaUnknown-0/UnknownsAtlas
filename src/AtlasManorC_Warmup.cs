// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// "warmup" (10.12.): neues Kleid fuer das Scan-Minispiel des Spiels (Submit Scan), ohne es zu ersetzen. Der Scan bleibt der des
// Spiels: Gang zum Pad, Warteschlange, zehn Sekunden stillstehen und vor allem die Scan-Animation an der Figur, die alle anderen
// sehen (PlayerControl.SetScanner, der Beweis im Spiel). Ein eigenes Minispiel ueber AtlasMapDef.CustomTasks haette genau das
// verloren; deshalb haengt sich dieser Teil per Postfix an MedScanMinigame und legt nur Bilder darueber: eine warme Ofenecke,
// Eisblumen auf dem Schirm, die mit dem Scan-Fortschritt schmelzen, Dampf, ein Thermometer. Die Textzeilen des Spiels (Name,
// Groesse, Gewicht) bleiben lesbar obenauf, ebenso der Schliessknopf.
// Eine Karte schaltet das Kleid ein, indem sie in TaskArt "warmup:task_warmup_scene.png" eintraegt; weitere Bilder:
// task_warmup_frost.png (Eisblumen, flaechig). Ohne den Eintrag
// bleibt das Minispiel unveraendert.
// Autotest (nur AtlasMapShot.AutotestRun, 11.12.): der Scan laeuft achtmal so schnell, damit er im Testfenster bis zum Ende kommt;
// Fotos bei Beginn, etwa 50 %, 100 % und 2,5 s nach dem Ende (dann ist das Minispiel zu: zeigt, dass vom Kleid nichts bleibt).

using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

internal sealed class WmWarmupSkin
{
    internal const string Kind = "warmup";
    private const string Key = "warmup:task_warmup_scene.png";

    private static WmWarmupSkin _cur;

    private MedScanMinigame _mg;
    private IntPtr _ptr;
    private Transform _root;
    private WmcPic _frost, _mercury;
    private WmcPuffs _steam;
    private float _t, _w = 7f, _h = 5f, _shotAt = -1f, _mercH = 1f;
    private static Sprite _crop;                                       // zugeschnittene Szene (je Textur einmal)
    private static Texture2D _cropTex;
    private int _shots;
    private Vector2 _c;

    /// <summary>Hat die aktive Karte das Kleid eingeschaltet?</summary>
    internal static bool Enabled()
    {
        var d = AtlasMuseumBuilder.Active ? AtlasMuseumBuilder.D : null;
        return d != null && d.TaskArt != null && d.TaskArt.ContainsKey(Key);
    }

    internal static void Begin(MedScanMinigame mg)
    {
        _cur = null;
        if (mg == null || !Enabled()) return;
        string before = AtlasTaskKit.Kind;
        AtlasTaskKit.Kind = Kind;                                       // "warmup:datei" in TaskArt/TaskText
        try
        {
            var s = new WmWarmupSkin { _mg = mg, _ptr = mg.Pointer };
            s.Build();
            _cur = s;
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/Task] warmup skin failed: {e.Message}"); }
        finally { AtlasTaskKit.Kind = before; }
    }

    internal static void Tick(MedScanMinigame mg)
    {
        var s = _cur;
        if (s == null || mg == null || s._root == null || mg.Pointer != s._ptr) return;
        try { s.Update(Time.fixedDeltaTime); }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/Task] warmup skin tick: {e.Message}"); _cur = null; return; }
        // Minispiel schliesst: Verweis loesen, sonst hielt das statische Feld Kleid und Minispiel bis zum naechsten Scan fest (RV2)
        try { if (mg.amClosing != Minigame.CloseState.None) _cur = null; } catch { _cur = null; }
    }

    private void Build()
    {
        var mt = _mg.transform;
        // Groesse der Tafel aus dem groessten Bild des Minispiels (die Grundflaeche), Reihenfolge ueber allem, was dort liegt
        int maxOrder = 0;
        float bestArea = 0f;
        Bounds panel = new Bounds(mt.position, new Vector3(7f, 5f, 0f));
        foreach (var r in _mg.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r == null) continue;
            maxOrder = Mathf.Max(maxOrder, r.sortingOrder);
            var b = r.bounds;
            float area = b.size.x * b.size.y;
            if (r.gameObject.activeInHierarchy && area > bestArea) { bestArea = area; panel = b; }
        }
        if (AtlasMapShot.AutotestRun) DumpLayout(maxOrder, panel);
        var go = new GameObject("WarmupSkin") { layer = mt.gameObject.layer };
        go.transform.SetParent(mt, false);
        _root = go.transform;
        var lc = mt.InverseTransformPoint(panel.center);
        var ls = mt.InverseTransformVector(panel.size);
        _c = new Vector2(lc.x, lc.y);
        _w = Mathf.Abs(ls.x) > 1f ? Mathf.Abs(ls.x) : 7f;
        _h = Mathf.Abs(ls.y) > 1f ? Mathf.Abs(ls.y) : 5f;
        _root.localPosition = new Vector3(_c.x, _c.y, -0.5f);
        int o = maxOrder + 1;

        // Ofenecke als Szenenbild: fuellt die obere Tafel ganz (oben und unten zugeschnitten, der Ofen bleibt im Bild)
        float sw = _w * 0.96f, sh = _h * 0.9f;
        var scene = WmcKit.Img(_root, "task_warmup_scene.png", Vector2.zero, o, new Vector2(sw, sh), new Color(0.35f, 0.2f, 0.15f));
        Cover(scene, sw, sh, 0.42f);
        _steam = new WmcPuffs(_root, 12, new Color(1f, 1f, 1f, 0.5f), o + 2) { From = new Vector2(sw * 0.2f, sh * 0.1f), Spread = sw * 0.1f, Rise = sh * 0.35f, Size = 0.4f, Rate = 0f };
        // Thermometer rechts: Rahmen, Quecksilber waechst mit dem Scan
        var th = new Vector2(sw * 0.44f, 0f);
        WmcKit.Flat(_root, th, new Vector2(0.3f, sh * 0.74f), new Color(0.1f, 0.08f, 0.08f, 0.85f), o + 3);
        WmcKit.Dot(_root, th + new Vector2(0f, -sh * 0.37f), 0.42f, new Color(0.85f, 0.15f, 0.12f), o + 4);
        _mercury = WmcKit.Flat(_root, th + new Vector2(0f, -sh * 0.36f), new Vector2(0.14f, 1f), new Color(0.85f, 0.15f, 0.12f), o + 4, new Vector2(0.5f, 0f));
        WmcKit.SetHeight(_mercury, 0.05f);
        _mercH = sh * 0.68f;
        // Eisblumen ueber allem (flaechig gestreckt); sie schmelzen mit dem Fortschritt
        _frost = WmcKit.Img(_root, "task_warmup_frost.png", Vector2.zero, o + 6, new Vector2(sw, sh), new Color(0.85f, 0.95f, 1f, 0.55f));
        Stretch(_frost, sw, sh);

        // Textzeilen des Spiels (charStats) bleiben obenauf: dunkler Streifen links, darueber der Text; Schliessknopf ebenso
        var text = _mg.charStats;
        if (text != null)
        {
            var mr = text.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = o + 10;
        }
        WmcKit.Flat(_root, new Vector2(-sw * 0.5f + sw * 0.22f, 0f), new Vector2(sw * 0.44f, sh), new Color(0.1f, 0.07f, 0.06f, 0.72f), o + 8);
        foreach (var r in _mg.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r == null || r.transform.IsChildOf(_root)) continue;
            string n = r.gameObject.name.ToLowerInvariant();
            if (n.Contains("close") || r.GetComponentInParent<PassiveButton>() != null) r.sortingOrder = o + 12;
        }
        foreach (var t in _mg.GetComponentsInChildren<TextMeshPro>(true))
        {
            if (t == null || t == text) continue;
            var mr = t.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = o + 10;
        }
        // Titelschild wie bei den eigenen Minispielen
        string title = Title();
        if (!string.IsNullOrEmpty(title))
        {
            var top = WmcKit.Group(_root, "plaque", new Vector2(0f, _h * 0.5f + 0.1f));
            top.localScale = new Vector3(0.75f, 0.75f, 1f);
            AtlasTaskKit.Sprite(top, "task_ui_plaque.png", 100f, Vector2.zero, o + 14);
            var tt = MatchKit.Text(top, Vector2.zero, title, 3f, new Color(0.16f, 0.12f, 0.09f), o + 15);
            tt.text = title;
            tt.enableAutoSizing = true; tt.fontSizeMin = 1.2f; tt.fontSizeMax = 3f;
            tt.rectTransform.sizeDelta = new Vector2(3.7f, 0.44f);
        }
        if (AtlasMapShot.AutotestRun) { _shotAt = 1.0f; AtlasPlugin.Logger.LogInfo($"[Atlas/Task] warmup skin on, panel {_w:F2}x{_h:F2} at ({_c.x:F2},{_c.y:F2}), order {o}"); }
    }

    private static string Title()
    {
        var d = AtlasMuseumBuilder.D;
        string own = AtlasTaskKit.T("TITLE");
        if (own != "TITLE" && !string.IsNullOrEmpty(own)) return own.ToUpperInvariant();
        return d != null && d.TaskNames.TryGetValue(TaskTypes.SubmitScan, out var n) && !string.IsNullOrEmpty(n) ? n.ToUpperInvariant() : "";
    }

    /// <summary>Bild fuellt w x h ganz: oben und unten zugeschnitten (Mitte des Ausschnitts bei "mid" von unten gezaehlt).</summary>
    private static void Cover(WmcPic p, float w, float h, float mid)
    {
        if (p.Plain || p.R == null || p.R.sprite == null) return;
        var sp = p.R.sprite;
        var tr = sp.textureRect;
        float want = tr.width * h / w;                                   // Ausschnitthoehe in Pixeln bei voller Breite
        if (want < tr.height - 1f)
        {
            if (_crop == null || _cropTex != sp.texture)
            {
                float y0 = Mathf.Clamp(tr.y + tr.height * mid - want * 0.5f, tr.y, tr.y + tr.height - want);
                if (_crop != null) Object.Destroy(_crop);
                _crop = Sprite.Create(sp.texture, new Rect(tr.x, y0, tr.width, want), new Vector2(0.5f, 0.5f), 100f);
                _crop.hideFlags = HideFlags.DontUnloadUnusedAsset;
                _cropTex = sp.texture;
            }
            p.R.sprite = _crop;
        }
        Fit(p, w, h);
    }

    /// <summary>Bild auf genau w x h strecken (fuer flaechige Muster wie die Eisblumen).</summary>
    private static void Stretch(WmcPic p, float w, float h)
    {
        if (p.Plain || p.R == null || p.R.sprite == null) return;
        var s = p.R.sprite.bounds.size;
        if (s.x <= 0.01f || s.y <= 0.01f) return;
        p.T.localScale = new Vector3(w / s.x, h / s.y, 1f);
    }

    /// <summary>Bild auf w x h einpassen (Seitenverhaeltnis bleibt, ganz sichtbar).</summary>
    private static void Fit(WmcPic p, float w, float h)
    {
        if (p.Plain || p.R == null || p.R.sprite == null) return;
        var s = p.R.sprite.bounds.size;
        if (s.x <= 0.01f || s.y <= 0.01f) return;
        float k = Mathf.Min(w / s.x, h / s.y);
        p.T.localScale = new Vector3(k, k, 1f);
    }

    private void Update(float dt)
    {
        _t += dt;
        float k = 0f;
        try { k = _mg.ScanDuration > 0f ? Mathf.Clamp01(_mg.ScanTimer / _mg.ScanDuration) : 0f; } catch { }
        // Eisblumen tauen ab, das Thermometer steigt, der Dampf wird dichter
        if (_frost != null) _frost.Tint(new Color(1f, 1f, 1f, Mathf.Clamp01(1f - k * 1.15f)));
        WmcKit.SetHeight(_mercury, 0.05f + k * _mercH);
        _steam.Rate = k > 0.02f ? 2f + 6f * k : 0f;
        _steam.Tick(dt);
        if (_shotAt > 0f)
        {
            // schneller Scan nur im Autotest (erst, wenn der Scan des Spiels laeuft)
            try { if (_mg.ScanTimer > 0f && k < 1f) _mg.ScanTimer = Mathf.Min(_mg.ScanDuration, _mg.ScanTimer + dt * 7f); } catch { }
            string label = _shots == 0 && _t >= _shotAt ? "start" : _shots == 1 && k >= 0.5f ? "half" : _shots == 2 && k >= 0.99f ? "full" : null;
            if (label != null)
            {
                _shots++;
                try { AtlasTasks.Shot("warmup", label); } catch { }
                AtlasPlugin.Logger.LogInfo($"[Atlas/Task] warmup scan {k:P0} ({label})");
                if (label == "full")
                {
                    try { BepInEx.Unity.IL2CPP.Utils.MonoBehaviourExtensions.StartCoroutine(HudManager.Instance, ShotAfterClose()); } catch { }
                }
            }
        }
    }

    /// <summary>Autotest: Foto 2,5 s nach dem Ende des Scans (Minispiel zu, das Kleid muss weg sein).</summary>
    private static System.Collections.IEnumerator ShotAfterClose()
    {
        float until = Time.realtimeSinceStartup + 2.5f;
        while (Time.realtimeSinceStartup < until) yield return null;
        bool open = Minigame.Instance != null && Minigame.Instance.TryCast<MedScanMinigame>() != null;
        int left = 0;
        foreach (var go in Object.FindObjectsOfType<Transform>()) if (go != null && go.name == "WarmupSkin") left++;
        AtlasPlugin.Logger.LogInfo($"[Atlas/Task] warmup after close: minigame open {open}, skin objects left {left}");
        try { AtlasTasks.Shot("warmup", "closed"); } catch { }
    }

    /// <summary>Autotest: Aufbau des Minispiels ins Log (Namen, Lage, Ordnung), zum Abgleich der Bilder.</summary>
    private void DumpLayout(int maxOrder, Bounds panel)
    {
        var mt = _mg.transform;
        var lines = new List<string>();
        foreach (var r in _mg.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var lp = mt.InverseTransformPoint(r.bounds.center);
            lines.Add($"{r.gameObject.name} ({(r.TryCast<SpriteRenderer>() != null ? "sprite" : "mesh")}) at ({lp.x:F2},{lp.y:F2}) size ({r.bounds.size.x:F2},{r.bounds.size.y:F2}) order {r.sortingOrder} active {r.gameObject.activeInHierarchy}");
        }
        AtlasPlugin.Logger.LogInfo($"[Atlas/Task] warmup layout: max order {maxOrder}, panel {panel.size.x:F2}x{panel.size.y:F2}; " + string.Join(" | ", lines));
    }
}

[HarmonyPatch]
internal static class WmWarmupPatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(MedScanMinigame), nameof(MedScanMinigame.Begin))]
    private static void Begin_Postfix(MedScanMinigame __instance)
    {
        try { WmWarmupSkin.Begin(__instance); }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/Task] warmup begin: {e.Message}"); }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MedScanMinigame), nameof(MedScanMinigame.FixedUpdate))]
    private static void FixedUpdate_Postfix(MedScanMinigame __instance) => WmWarmupSkin.Tick(__instance);
}
