// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "thaw" (Fix Wiring, drei Schritte, Glacier Gruppe A 11.12.). Der Verteilerkasten ist vereist. Mit dem
// Heissluftfoehn (Maus halten) ueber das Eis fahren, es schmilzt unter dem Strahl. Bleibt der Foehn zu lange auf einer
// Stelle, laeuft die Hitzeanzeige voll und er setzt kurz aus (Fehler). Ist das Eis weg, den ausgeloesten Schalter
// hochdruecken. Je Kasten (Konsole) und Schritt liegt das Eis anders, dazu ein Zufallsanteil je Runde; der Schalter liegt
// immer unter Eis.
// Bilder (TaskArt der Karte): task_thaw_box.png (offener Kasten, 380x300), task_thaw_switch.png (Kippschalter senkrecht,
// Drehpunkt unten, 36x80), task_thaw_gun.png (Heissluftfoehn, Duese links, 140x90), task_thaw_ice.png (Eisflaeche, gibt
// gestreckt die Farbe der Eisschicht; darf fehlen). Die Eisform rechnet der Baustein. Feinschliff 11.12.: das Eis deckt (klare
// Kante in Dunkelblau, schraege Glanzstreifen), Hitzeanzeige gerundet mit Teilstrichen (GaBar), Lampe mit Fassung, Achskappe.

using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

internal sealed class GaThawMechanic : IAtlasMechanic
{
    public string Name => "thaw";
    const int W = 190, H = 150;
    const float PPU = 50f, MeltR = 28f, Rate = 4.2f, IcyAt = 0.15f, Goal = 0.95f, CutOut = 1.3f;
    static readonly Vector2 BoxAt = new(-0.6f, -0.15f), SwitchAt = new(-0.45f, -0.35f), HeatAt = new(2.45f, -0.15f);

    private Transform _root, _gun, _switch;
    private SpriteRenderer _air;
    private GaLamp _lamp;
    private float _ph;
    private Texture2D _tex;
    private Sprite _sprite;
    private Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> _pix;
    private float[] _ice;
    private Color32[] _col;
    private int _total, _icy;
    private bool _dirty, _free, _flip;
    private GaBar _heatBar;
    private TextMeshPro _msg;
    private readonly GaBits _bits = new();
    private float _heat, _over, _t, _sw = 180f, _speed, _fade = -1f;
    private Vector2 _last;
    private int _console, _step;

    public int Errors { get; private set; }
    public bool Done { get; private set; }
    public float Progress => Done ? 1f : _free ? 0.85f + 0.15f * Mathf.InverseLerp(180f, 0f, _sw) : Melted * 0.85f;
    private float Melted => _total == 0 ? 1f : 1f - _icy / (float)_total;

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _root = root;
        _console = ctx.ConsoleId;
        _step = ctx.Step;
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        GaKit.Pic(root, "task_thaw_box.png", BoxAt, 1, new Vector2(3.8f, 3.0f), new Color(0.55f, 0.6f, 0.65f));
        _lamp = new GaLamp(root, SwitchAt + new Vector2(0.75f, 0.55f), 0.3f, GaKit.LampBad, 3);
        _switch = GaKit.Pivot(root, "task_thaw_switch.png", SwitchAt, new Vector2(0f, 0.3f), 3, new Vector2(0.36f, 0.8f), new Color(0.9f, 0.85f, 0.3f));
        GaShapes.Cap(root, SwitchAt, 0.24f, new Color(0.45f, 0.47f, 0.52f), 4);
        BuildIce(root);
        _heatBar = new GaBar(root, HeatAt, new Vector2(0.34f, 2.8f), true, 6);
        _heatBar.Zone(0.8f, 1f, new Color(1f, 0.3f, 0.2f, 0.45f), 6);
        _air = GaKit.Glow(root, Vector2.zero, 0.7f, new Color(1f, 0.6f, 0.25f, 0f), 8);
        _gun = GaKit.Group(root, "gun", new Vector2(2.2f, 1.4f));
        MatchKit.SetZ(_gun, 12);
        GaKit.Pic(_gun, "task_thaw_gun.png", new Vector2(0.95f, -0.33f), 12, new Vector2(1.4f, 0.9f), new Color(0.85f, 0.4f, 0.2f));
        _msg = GaKit.Head(root, "HOLD THE HEAT GUN OVER THE ICE");
        Show();
    }

    // ---- Eisschicht: weiche Flecken, einer immer ueber dem Schalter

    private void BuildIce(Transform root)
    {
        var rnd = new System.Random(_console * 7919 + _step * 131 + Random.Range(0, 1000));
        _ice = new float[W * H];
        _col = new Color32[W * H];
        int n = 5 + rnd.Next(3);
        var cx = new float[n + 1]; var cy = new float[n + 1]; var rx = new float[n + 1]; var ry = new float[n + 1];
        // erster Fleck ueber dem Schalter
        cx[0] = (SwitchAt.x - BoxAt.x) * PPU + W / 2f + (float)(rnd.NextDouble() - 0.5) * 16f;
        cy[0] = (SwitchAt.y - BoxAt.y) * PPU + H / 2f + (float)(rnd.NextDouble() - 0.5) * 16f;
        rx[0] = 34f + rnd.Next(14); ry[0] = 30f + rnd.Next(14);
        for (int i = 1; i <= n; i++)
        {
            cx[i] = 18f + (float)rnd.NextDouble() * (W - 36f);
            cy[i] = 16f + (float)rnd.NextDouble() * (H - 32f);
            rx[i] = 20f + rnd.Next(30); ry[i] = 16f + rnd.Next(26);
        }
        Texture2D look = AtlasAssets.TaskArtExists("task_thaw_ice.png") ? AtlasAssets.TaskTextureCopy("task_thaw_ice.png") : null;
        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> lp = null;
        int lw = 0, lh = 0;
        if (look != null) { try { lp = look.GetPixels32(); lw = look.width; lh = look.height; } catch { lp = null; } }
        float ph = (float)rnd.NextDouble() * 10f;
        _ph = ph * 4f;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float t = 0f;
                for (int i = 0; i <= n; i++)
                {
                    float dx = (x - cx[i]) / rx[i], dy = (y - cy[i]) / ry[i];
                    t = Mathf.Max(t, Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 2.4f));
                }
                // ausgefranster Rand
                t *= 0.85f + 0.15f * Mathf.Sin(x * 0.31f + ph) * Mathf.Sin(y * 0.27f - ph);
                // nur auf dem Kasten (Kastenbild deckt hier x 22..168, y 4..145): zum Rand hin ausblenden, damit kein Eis
                // daneben haengt (Feinschliff 11.12.)
                t *= Mathf.Clamp01(Mathf.Min(Mathf.Min(x - 25f, 165f - x), Mathf.Min(y - 7f, 142f - y)) / 6f);
                int k = y * W + x;
                _ice[k] = t > 0.08f ? Mathf.Clamp01(0.45f + t) : 0f;
                Color32 c;
                if (lp != null) c = lp[(y * lh / H) % lh * lw + (x * lw / W) % lw];
                else
                {
                    float s = 0.5f + 0.5f * Mathf.Sin((x + y) * 0.12f + ph);
                    c = new Color32((byte)(200 + 30 * s), (byte)(228 + 20 * s), 255, 255);
                }
                _col[k] = c;
                if (_ice[k] > IcyAt) _total++;
            }
        if (look != null) Object.Destroy(look);
        _icy = _total;
        _tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        _pix = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32>(W * H);
        for (int k = 0; k < W * H; k++) _pix[k] = Paint(k);
        _tex.SetPixels32(_pix);
        _tex.Apply(false);
        var go = new GameObject("ice") { layer = 5 };
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(BoxAt.x, BoxAt.y, -0.05f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _sprite = Sprite.Create(_tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), PPU);
        sr.sortingOrder = 5;
    }

    // Eis zeichnen: deckend ab der Schwelle, dunkelblaue Kante (2 px), schraege Glanzstreifen, unten eine Schattenstufe
    private Color32 Paint(int k)
    {
        float a = _ice[k];
        if (a <= IcyAt * 0.5f) return new Color32(0, 0, 0, 0);
        int x = k % W, y = k / W;
        if (Edge(x, y)) return new Color32(58, 104, 158, 255);
        var c = _col[k];
        float g = Mathf.Repeat(x + y * 0.7f + _ph, 46f);
        if (g < 3.5f || (g > 7f && g < 8.5f)) c = Color32.Lerp(c, new Color32(255, 255, 255, 255), 0.75f);
        else if (Thin(x, y)) c = Color32.Lerp(c, new Color32(120, 170, 215, 255), 0.35f);
        c.a = (byte)(Mathf.Clamp01((a - IcyAt * 0.5f) / 0.12f) * 245f);
        return c;
    }

    private bool Icy(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && _ice[y * W + x] > IcyAt * 0.5f;
    private bool Edge(int x, int y) => !Icy(x - 2, y) || !Icy(x + 2, y) || !Icy(x, y - 2) || !Icy(x, y + 2);
    // Schattenstufe: nahe der unteren Kante eines Flecks
    private bool Thin(int x, int y) => !Icy(x, y - 6);

    private void Melt(Vector2 at, float dt)
    {
        var c = new Vector2((at.x - BoxAt.x) * PPU + W / 2f, (at.y - BoxAt.y) * PPU + H / 2f);
        int x0 = Mathf.Max(0, (int)(c.x - MeltR)), x1 = Mathf.Min(W - 1, (int)(c.x + MeltR));
        int y0 = Mathf.Max(0, (int)(c.y - MeltR)), y1 = Mathf.Min(H - 1, (int)(c.y + MeltR));
        float r2 = MeltR * MeltR;
        bool any = false;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - c.x, dy = y - c.y, d2 = dx * dx + dy * dy;
                if (d2 > r2) continue;
                int k = y * W + x;
                float v = _ice[k];
                if (v <= 0f) continue;
                float nv = Mathf.Max(0f, v - Rate * dt * Mathf.Sqrt(1f - d2 / r2));
                if (v > IcyAt && nv <= IcyAt) _icy--;
                _ice[k] = nv;
                _dirty = true;
                any = true;
            }
        // neu zeichnen, mit Rand (Kante und Schattenstufe der Nachbarn aendern sich mit)
        if (any)
            for (int y = Mathf.Max(0, y0 - 7); y <= Mathf.Min(H - 1, y1 + 7); y++)
                for (int x = Mathf.Max(0, x0 - 3); x <= Mathf.Min(W - 1, x1 + 3); x++)
                    _pix[y * W + x] = Paint(y * W + x);
        // Tropfen und Dampf, wo es schmilzt
        if (any && Random.value < dt * 14f)
        {
            var b = MatchKit.Box(_root, at + new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(-0.2f, 0.2f)), new Vector2(0.06f, 0.09f),
                new Color(0.6f, 0.85f, 1f, 0.9f), 9);
            _bits.Add(b, new Vector2(0f, -0.4f), 0.5f, 6f);
        }
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _bits.Tick(dt);
        if (dt > 0f) _speed = Mathf.Lerp(_speed, Vector2.Distance(mouse, _last) / dt, Mathf.Clamp01(dt * 8f));
        _last = mouse;
        GaKit.Move(_gun, mouse);
        if (_fade >= 0f)
        {
            // Resteis faellt ab
            _fade += dt / 0.35f;
            for (int k = 0; k < _ice.Length; k++) if (_ice[k] > 0f) { _ice[k] = Mathf.Max(0f, _ice[k] - dt / 0.35f); _pix[k] = Paint(k); }
            _dirty = true;
            if (_fade >= 1f) _fade = -1f;
        }
        if (Done) { Flush(); Show(); return; }

        bool blowing = false;
        if (!_free)
        {
            if (_over > 0f)
            {
                _over -= dt;
                _heat = Mathf.MoveTowards(_heat, 0.35f, dt * 0.6f);
                if (Random.value < dt * 10f) _bits.Burst(_root, mouse + new Vector2(0.4f, 0f), 1, new Color(0.4f, 0.4f, 0.42f, 0.8f), 0.6f, 13, 0.1f, -1.5f);
                if (_over <= 0f) GaKit.Say(_msg, "HOLD THE HEAT GUN OVER THE ICE");
            }
            else if (down)
            {
                blowing = true;
                Melt(mouse, dt);
                _heat += dt * (_speed < 0.9f ? 0.85f : 0.05f);
                if (_heat >= 1f)
                {
                    _heat = 1f;
                    _over = CutOut;
                    Errors++;
                    GaKit.Sfx("spark", 0.45f);
                    GaKit.Say(_msg, "TOO HOT! KEEP IT MOVING");
                }
            }
            else _heat = Mathf.Max(0f, _heat - dt * 0.5f);
            if (Melted >= Goal)
            {
                _free = true;
                _fade = 0f;
                GaKit.Sfx("pop", 0.45f);
                GaKit.Say(_msg, "PUSH THE SWITCH BACK UP");
            }
        }
        else
        {
            _heat = Mathf.Max(0f, _heat - dt * 0.6f);
            var tip = GaKit.LeverTip(SwitchAt, 0.5f, _sw);
            if (pressed && (Vector2.Distance(mouse, tip) < 0.5f || Vector2.Distance(mouse, SwitchAt) < 0.45f)) _flip = true;
            if (_flip && down)
            {
                _sw = Mathf.Lerp(180f, 0f, Mathf.InverseLerp(SwitchAt.y - 0.45f, SwitchAt.y + 0.35f, mouse.y));
                if (_sw <= 20f)
                {
                    _sw = 0f;
                    _flip = false;
                    Done = true;
                    GaKit.Sfx("click", 0.6f);
                    GaKit.Sfx("pop", 0.4f);
                    GaKit.Say(_msg, "POWER IS BACK");
                }
            }
            else { _flip = false; _sw = Mathf.MoveTowards(_sw, 180f, dt * 500f); }
        }
        _air.color = new Color(1f, 0.6f, 0.25f, blowing ? 0.35f + 0.15f * Mathf.Sin(_t * 30f) : 0f);
        GaKit.Move(_air.transform, mouse);
        Flush();
        Show();
    }

    private void Flush()
    {
        if (!_dirty) return;
        _tex.SetPixels32(_pix);
        _tex.Apply(false);
        _dirty = false;
    }

    private void Show()
    {
        GaKit.Rotate(_switch, _sw);
        _lamp.Color = Done ? GaKit.LampGo : GaKit.LampBad;
        _heatBar.Set(_heat, _over > 0f ? GaKit.LampBad : Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.35f, 0.2f), _heat));
        GaKit.Rotate(_gun, _over > 0f ? Mathf.Sin(_t * 50f) * 4f : 0f);
    }

    // Autotest: zum naechsten Eisfleck fahren und dort in kleinen Kreisen foehnen (immer in Bewegung), dann den Schalter
    private Vector2 _simAt = new(1.2f, 1.0f), _simGoal;
    private float _simPick, _simA;
    private InputScript _simFlip;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        if (_free)
        {
            if (_fade >= 0f) { mouse = SwitchAt + new Vector2(0f, -0.4f); down = false; return; }
            _simFlip ??= new InputScript().Seg(SwitchAt + new Vector2(0f, -0.4f), SwitchAt + new Vector2(0f, -0.4f), 0.08f, true)
                .Seg(SwitchAt + new Vector2(0f, -0.4f), SwitchAt + new Vector2(0f, 0.5f), 0.3f, true).Wait(SwitchAt, 1f);
            _simFlip.Next(dt, out mouse, out down);
            return;
        }
        _simPick -= dt;
        if (_simPick <= 0f)
        {
            _simPick = 0.35f;
            float best = float.MaxValue;
            for (int y = 4; y < H; y += 8)
                for (int x = 4; x < W; x += 8)
                {
                    if (_ice[y * W + x] <= IcyAt * 0.5f) continue;
                    var p = new Vector2((x - W / 2f) / PPU + BoxAt.x, (y - H / 2f) / PPU + BoxAt.y);
                    float d = Vector2.Distance(p, _simAt);
                    if (d < best) { best = d; _simGoal = p; }
                }
        }
        _simAt = Vector2.MoveTowards(_simAt, _simGoal, 5f * dt);
        _simA += 9f * dt;
        mouse = _simAt + new Vector2(Mathf.Cos(_simA), Mathf.Sin(_simA)) * 0.22f;
        down = _over <= 0f;
    }

    public void Dispose()
    {
        // Sprite mit freigeben (Pruefung 11.12.: blieb sonst bis zum Szenenwechsel liegen)
        if (_sprite != null) Object.Destroy(_sprite);
        if (_tex != null) Object.Destroy(_tex);
    }
}
