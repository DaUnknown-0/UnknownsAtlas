// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "shovel" (Clean O2 Filter, Glacier Gruppe A 11.12.). Drei Schneehaufen liegen auf einem Lueftungsgitter (Lage
// leicht zufaellig). Die Schaufel folgt der Maus; in einen Haufen druecken laedt eine Schaufel voll, ein schneller Zug zur
// Seite schleudert sie weg. Wer langsam zieht, verliert den Schnee unterwegs (er rutscht zurueck auf den Haufen, Fehler).
// Jeder Haufen braucht zwei Schaufeln. Am Ende liegt das Gitter frei und dampft.
// Clean O2 Filter hat versteckte Unterschritte; AtlasMinigame.CompleteStep schliesst sie ohne sichtbaren Zaehler alle ab.
// Bilder (TaskArt der Karte): task_shovel_grate.png (Gitter, 440x260), task_shovel_pile.png (Schneehaufen, 130x95),
// task_shovel_shovel.png (Schaufel schraeg, Blatt links unten, 150x150), task_shovel_steam.png (Dampfwolke, 80).

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GaShovelMechanic : IAtlasMechanic
{
    public string Name => "shovel";
    const int N = 3, Scoops = 2;
    const float GrabR = 0.6f, Away = 1.0f, Fast = 5.5f;
    static readonly Vector2 GrateAt = new(0f, -0.4f);
    static readonly Vector2[] Spots = { new(-1.4f, -0.2f), new(0f, -0.6f), new(1.4f, -0.15f) };
    // Mitte des Schaufelblatts relativ zur Bildmitte (Bild 1,5 x 1,5, Blatt links unten, Stiel nach rechts oben)
    static readonly Vector2 Blade = new(-0.38f, -0.36f);

    private Transform _root, _shovel;
    private readonly SpriteRenderer[] _pile = new SpriteRenderer[N];
    private readonly Vector2[] _at = new Vector2[N];
    private readonly int[] _left = new int[N];
    private SpriteRenderer _load;
    private readonly GaBits _bits = new();
    private TextMeshPro _msg;
    private InputScript _script;
    private int _from = -1, _cleared;
    private Vector2 _grab, _last, _vel;
    private float _t, _steamIn, _end = -1f;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress
    {
        get
        {
            if (Done) return 1f;
            int left = 0;
            for (int i = 0; i < N; i++) left += _left[i];
            return 1f - left / (float)(N * Scoops);
        }
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GaKit.Pic(root, "task_shovel_grate.png", GrateAt, 1, new Vector2(4.4f, 2.6f), new Color(0.3f, 0.33f, 0.37f));
        for (int i = 0; i < N; i++)
        {
            _at[i] = Spots[i] + new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(-0.15f, 0.15f));
            _pile[i] = GaKit.Pic(root, "task_shovel_pile.png", _at[i], 3 + i, new Vector2(1.3f, 0.95f), GaKit.Ice);
            _left[i] = Scoops;
            ShowPile(i);
        }
        _shovel = GaKit.Group(root, "shovel", new Vector2(2.4f, 1.1f));
        MatchKit.SetZ(_shovel, 10);
        GaKit.Pic(_shovel, "task_shovel_shovel.png", -Blade, 10, new Vector2(1.5f, 1.5f), new Color(0.75f, 0.35f, 0.2f));
        _load = GaKit.Pic(_shovel, "task_shovel_pile.png", new Vector2(0.05f, 0.08f), 11, new Vector2(1.3f, 0.95f), GaKit.Ice);
        _load.transform.localScale = Vector3.one * 0.45f;
        _load.gameObject.SetActive(false);
        _msg = GaKit.Head(root, "SCOOP THE SNOW AND FLICK IT AWAY FAST");
        _last = _shovel.localPosition;
    }

    private void ShowPile(int i)
    {
        float k = _left[i] / (float)Scoops;
        _pile[i].gameObject.SetActive(_left[i] > 0);
        _pile[i].transform.localScale = UnknownsAtlas.Fast.V3(Mathf.Lerp(0.5f, 1f, k), Mathf.Lerp(0.45f, 1f, k), 1f);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt);
        if (dt > 0f) _vel = Vector2.Lerp(_vel, (mouse - _last) / dt, 0.5f);
        _last = mouse;
        GaKit.Move(_shovel, mouse);
        GaKit.Rotate(_shovel, _from >= 0 ? Mathf.Clamp(-_vel.x * 2.5f, -30f, 30f) : (down ? -10f : 0f));
        if (Done)
        {
            // das freie Gitter dampft
            if (_end >= 0f && _end < 1.2f)
            {
                _end += dt;
                _steamIn -= dt;
                if (_steamIn <= 0f)
                {
                    _steamIn = 0.12f;
                    var p = GrateAt + UnknownsAtlas.Fast.V2(Random.Range(-1.8f, 1.8f), Random.Range(-0.6f, 0.5f));
                    var s = GaKit.Pic(_root, "task_shovel_steam.png", p, 12, UnknownsAtlas.Fast.V2(0.8f, 0.8f), UnknownsAtlas.Fast.Rgba(1f, 1f, 1f, 0.7f));
                    s.transform.localScale = UnknownsAtlas.Fast.One3 * 0.6f;
                    _bits.Add(s, UnknownsAtlas.Fast.V2(Random.Range(-0.2f, 0.2f), 0.9f), 0.9f, 0f, 0f, 0.6f);
                }
            }
            return;
        }
        if (pressed && _from < 0)
        {
            for (int i = 0; i < N; i++)
            {
                if (_left[i] <= 0 || UnknownsAtlas.Fast.Dist(mouse, _at[i]) > GrabR) continue;
                _from = i;
                _grab = mouse;
                _load.gameObject.SetActive(true);
                GaKit.Sfx("thud", 0.3f);
                _pile[i].transform.localScale *= 0.94f;
                break;
            }
        }
        if (_from < 0) return;
        if (!down)
        {
            // losgelassen, bevor der Schnee flog: er faellt zurueck
            Drop(false);
            return;
        }
        if (UnknownsAtlas.Fast.Dist(mouse, _grab) < Away) return;
        if (_vel.magnitude >= Fast) Fling();
        else Drop(true);
    }

    private void Fling()
    {
        int i = _from;
        _from = -1;
        _load.gameObject.SetActive(false);
        var chunk = GaKit.Pic(_root, "task_shovel_pile.png", _shovel.localPosition, 12, UnknownsAtlas.Fast.V2(1.3f, 0.95f), GaKit.Ice);
        chunk.transform.localScale = UnknownsAtlas.Fast.One3 * 0.45f;
        _bits.Add(chunk, _vel * 0.6f + UnknownsAtlas.Fast.V2(0f, 2.2f), 0.7f, 7f, _vel.x > 0f ? -500f : 500f);
        _bits.Burst(_root, _shovel.localPosition, 6, UnknownsAtlas.Fast.White, 1.8f, 12, 0.07f, 4f);
        _left[i]--;
        ShowPile(i);
        GaKit.Sfx("pop", 0.45f);
        if (_left[i] == 0) _cleared++;
        if (_cleared >= N)
        {
            Done = true;
            _end = 0f;
            GaKit.Sfx("thud", 0.4f);
            GaKit.Say(_msg, "THE GRATE IS CLEAR");
        }
        else GaKit.Say(_msg, "NICE THROW");
    }

    private void Drop(bool slow)
    {
        int i = _from;
        _from = -1;
        _load.gameObject.SetActive(false);
        ShowPile(i);
        _bits.Burst(_root, _shovel.localPosition, 5, GaKit.Ice, 1.0f, 12, 0.07f, 5f);
        if (!slow) return;
        Errors++;
        GaKit.Sfx("spark", 0.35f);
        GaKit.Say(_msg, "TOO SLOW: THE SNOW SLID OFF");
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_script == null)
        {
            _script = new InputScript();
            for (int i = 0; i < N; i++)
                for (int k = 0; k < Scoops; k++)
                {
                    float side = _at[i].x >= 0f ? 1f : -1f;
                    var p = _at[i];
                    _script.Seg(p + new Vector2(0f, 0.6f), p, 0.15f, false).Seg(p, p, 0.08f, true)
                           .Seg(p, p + new Vector2(side * 2.2f, 0.5f), 0.16f, true).Seg(p + new Vector2(side * 2.2f, 0.5f), p, 0.2f, false);
                }
            _script.Wait(Vector2.zero, 1.5f);
        }
        _script.Next(dt, out mouse, out down);
    }

    public void Dispose() { }
}
