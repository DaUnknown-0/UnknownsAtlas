// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "seals" (10.12.2026), Reaktor-Sabotage ("The Ritual Freezes Over" in Hollowmere Winter): an jeder der beiden
// Stationen liegt ein Kreis aus fuenf Siegeln. Eis kriecht ueber die Siegel und muss weggerieben werden (ueber dem Siegel hin
// und her reiben). Die Station gilt als gehalten, solange alle fuenf frei sind und leuchten: dann meldet sie sich wie der
// Baustein "alarm" an (ReactorSystemType.AddUserOp | Konsole), sobald ein Siegel zufriert wieder ab (RemoveUserOp). Die
// Zwei-Personen-Regel bleibt damit die des Spiels; das Minispiel schliesst, sobald der Reaktor repariert ist, egal von wem.
// Im zweiten Kleid kann statt Eis etwas anderes ueber die Siegel kriechen (nur Bilder und Texte).
// Bilder: task_seals_circle, _seal, _ice, _rune0 .. _rune4 (.png); jedes darf fehlen.

using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UnknownsAtlas;

internal sealed class MbSealsMechanic : IAtlasMechanic
{
    public string Name => "seals";
    const int N = 5;
    const float Reach = 0.42f, RubCost = 0.45f, FreeBelow = 0.3f, Creep = 0.3f, Grace = 0.3f;
    static readonly Vector2 Center = new(-0.55f, -0.15f), StatusAt = new(2.45f, 0.1f);
    static readonly Color GlowC = new(1f, 0.72f, 0.3f), RuneDim = new(0.35f, 0.33f, 0.38f), RuneLit = new(1f, 0.9f, 0.6f);
    // Plaetze der Siegel: die fuenf runden Stellen im Kreisbild (task_seals_circle, 4,0 Einheiten breit), gemessen
    static readonly Vector2[] Spots = { new(0f, 1.42f), new(0.95f, 1.0f), new(0.95f, -0.99f), new(-0.95f, -0.99f), new(-0.95f, 1.0f) };
    static Vector2 SealPos(int i) => Center + Spots[i];

    private Transform _root;
    private int _console;
    private bool _engaged, _diag;
    private readonly float[] _ice = new float[N], _grow = new float[N];
    private readonly MbPart[] _iceP = new MbPart[N], _rune = new MbPart[N];
    private readonly SpriteRenderer[] _glow = new SpriteRenderer[N];
    private SpriteRenderer _heart;
    private TextMeshPro _msg, _status;
    private readonly MbBits _bits = new();
    private Vector2 _last;
    private bool _wasDown;
    private float _t, _grace, _nextCreep, _held, _simT;

    public float Progress => Done ? 1f : _engaged ? 0.5f + Mathf.Clamp01(_held / 2.5f) * 0.3f : Free() / (float)N * 0.45f;
    public bool Done { get; private set; }
    /// <summary>Ohne eigenes Halten behoben (anderes Paar): still schliessen, kein Stempel und kein Ton (RV2).</summary>
    public bool Leave { get; private set; }

    private ReactorSystemType Reactor => SabKit.Sys<ReactorSystemType>(SystemTypes.Reactor);

    private int Free()
    {
        int n = 0;
        for (int i = 0; i < N; i++) if (_ice[i] < FreeBelow) n++;
        return n;
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        _console = ctx.ConsoleId;
        _diag = AtlasMinigame.DiagStep >= 0;
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        MbKit.Part(root, "task_seals_circle.png", Center, 1, new Vector2(4.0f, 4.0f), new Color(0.2f, 0.18f, 0.22f), true);
        _heart = MbKit.Glow(root, Center, 2.2f, new Color(1f, 0.72f, 0.3f, 0f), 2);
        for (int i = 0; i < N; i++)
        {
            var p = SealPos(i);
            _glow[i] = MbKit.Glow(root, p, 1.2f, new Color(GlowC.r, GlowC.g, GlowC.b, 0f), 3);
            MbKit.Part(root, "task_seals_seal.png", p, 4, new Vector2(0.64f, 0.64f), new Color(0.55f, 0.52f, 0.5f), true);
            string rune = $"task_seals_rune{i}.png";
            if (MbKit.Has(rune)) { _rune[i] = MbKit.Part(root, rune, p, 5, Vector2.one * 0.5f, Color.white); _rune[i].Scale = 0.4f; }
            else
            {
                var sym = MatchKit.Symbol(root, p, i, 0.32f, RuneDim, 5);
                _rune[i] = new MbPart { T = sym.transform, R = sym, Plain = false };
            }
            _iceP[i] = MbKit.Part(root, "task_seals_ice.png", p, 6, new Vector2(0.74f, 0.74f), new Color(0.75f, 0.9f, 1f, 0.92f), true);
            _ice[i] = 1f;
        }
        _status = MatchKit.Text(root, StatusAt, "", 1.7f, Color.white, 8);
        _status.enableWordWrapping = true;
        _status.rectTransform.sizeDelta = new Vector2(1.5f, 1.2f);
        _msg = MbKit.Msg(root, "RUB OFF THE ICE");
        _nextCreep = 1.4f;
        Show();
    }

    private void SetEngaged(bool on)
    {
        if (on == _engaged) return;
        _engaged = on;
        if (_diag) return;                                             // Autotest ohne Sabotage: kein Netz
        SabKit.Send(SystemTypes.Reactor, (on ? ReactorSystemType.AddUserOp : ReactorSystemType.RemoveUserOp) | (_console & ReactorSystemType.ConsoleIdMask));
        if (AtlasMapShot.AutotestRun)
        {
            var r = Reactor;
            AtlasPlugin.Logger.LogInfo($"[Atlas/Task] seals: {(on ? "holding" : "released")} console {_console}, reactor users {(r != null ? r.UserCount : -1)}, active {(r != null && r.IsActive)}");
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt, 2.5f);
        var r = Reactor;
        if (!Done && !Leave && !_diag && r != null && !r.IsActive)
        {
            // wer gerade mitgehalten hat, hat mit behoben (Stempel); sonst war es ein anderes Paar
            bool mine = _engaged;
            SetEngaged(false);
            if (mine) Done = true; else Leave = true;
        }
        if (Done || Leave) { Show(); return; }

        // Eis kriecht: in Abstaenden beginnt ein freies Siegel wieder zuzufrieren
        _nextCreep -= dt;
        if (_nextCreep <= 0f)
        {
            _nextCreep = Random.Range(1.6f, 2.6f);
            int start = Random.Range(0, N);
            for (int k = 0; k < N; k++)
            {
                int i = (start + k) % N;
                if (_ice[i] < 0.05f && _grow[i] <= 0f) { _grow[i] = Creep; break; }
            }
        }
        float moved = down && _wasDown ? Mathf.Min(0.25f, Vector2.Distance(mouse, _last)) : 0f;
        for (int i = 0; i < N; i++)
        {
            if (_grow[i] > 0f) { _ice[i] = Mathf.Min(1f, _ice[i] + _grow[i] * dt); if (_ice[i] >= 1f) _grow[i] = 0f; }
            if (moved > 0f && _ice[i] > 0f && Vector2.Distance(mouse, SealPos(i)) < Reach)
            {
                _ice[i] = Mathf.Max(0f, _ice[i] - moved / (RubCost * 2.2f));
                _grow[i] = 0f;
                if (Random.value < moved * 6f)
                {
                    var b = MatchKit.Box(_root, mouse, new Vector2(0.05f, 0.05f), AtlasTaskKit.Tint("#bits", new Color(0.85f, 0.95f, 1f, 0.9f)), 9);
                    _bits.Add(b, new Vector2(Random.Range(-1f, 1f), Random.Range(0.2f, 1.1f)), 0.45f);
                }
            }
        }
        _last = mouse;
        _wasDown = down;

        bool allFree = Free() == N;
        _grace = allFree ? Grace : _grace - dt;
        SetEngaged(_grace > 0f);
        _held = _engaged ? _held + dt : 0f;
        if (_diag && _held > 2.5f) { Done = true; Show(); return; }
        int users = r != null ? r.UserCount : 0;
        _status.text = _engaged ? AtlasTaskKit.T(users >= 2 || _diag ? "HOLDING..." : "WAITING FOR PARTNER") : "";
        MbKit.Say(_msg, _engaged ? "KEEP THE SEALS FREE" : "RUB OFF THE ICE");
        Show();
    }

    private void Show()
    {
        float pulse = 0.85f + 0.15f * Mathf.Sin(_t * 6f);
        for (int i = 0; i < N; i++)
        {
            float ice = _ice[i];
            bool free = ice < FreeBelow;
            _iceP[i].Alpha(Mathf.Clamp01(ice * 1.25f));
            _iceP[i].Scale = 0.55f + 0.45f * Mathf.Clamp01(ice);
            _glow[i].color = new Color(GlowC.r, GlowC.g, GlowC.b, free ? 0.75f * pulse : 0f);
            _rune[i].R.color = free ? RuneLit : RuneDim;
        }
        _heart.color = new Color(1f, 0.72f, 0.3f, _engaged || Done ? 0.45f * pulse : 0f);
    }

    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _simT += dt;
        int best = -1;
        for (int i = 0; i < N; i++) if (_ice[i] > 0.02f && (best < 0 || _ice[i] > _ice[best])) best = i;
        var at = best >= 0 ? SealPos(best) : Center + new Vector2(0f, -0.2f);
        mouse = at + (best >= 0 ? new Vector2(Mathf.Sin(_simT * 22f) * 0.22f, Mathf.Cos(_simT * 15f) * 0.08f) : Vector2.zero);
        down = _simT > 0.1f;
    }

    public void Dispose() => SetEngaged(false);
}
