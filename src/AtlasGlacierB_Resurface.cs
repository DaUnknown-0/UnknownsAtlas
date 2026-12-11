// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "resurface" (11.12.): die Eisbahn glaetten. Draufsicht auf die zerkratzte Eisflaeche; die Eismaschine faehrt der Maus
// hinterher (traege: sie beschleunigt und lenkt langsam) und zieht eine Wasserspur. Wo sie faehrt, verschwinden Reif und Kratzer,
// darunter glaenzt das Eis. Fertig bei 90 Prozent der Flaeche. Traeger ist auf Glacier die geliehene Aufgabe PickUpTowels
// ("Resurface the Ice").
// Bilder (ueber TaskArt): task_resurface_rink.png (glatte Eisbahn von oben mit Bande, 630 x 405 px, Eisflaeche 580 x 360 px mit
// 90 px Eckradius), task_resurface_machine.png (Eismaschine von oben, Fahrtrichtung rechts). Reif und Kratzer zeichnet der
// Baustein selbst (je Runde neu), ebenso die Wasserspur. Feinschliff 11.12.: Maschine groesser (150 x 95 px, neue Draufsicht) mit
// weichem Schatten darunter.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class GbResurfaceMechanic : IAtlasMechanic
{
    public string Name => "resurface";
    const int W = 232, H = 144;                 // Reifschicht in Pixeln (40 je Einheit: 5,8 x 3,6)
    const float PPU = 40f, Corner = 0.9f, Radius = 0.5f, MaxSpeed = 3.4f, Goal = 0.9f;
    static readonly Vector2 RinkC = new(0f, -0.15f);
    const int Trail = 28;

    private Texture2D _tex;
    // Il2Cpp-Array (wie Thaw): SetPixels32 mit einem verwalteten Color32[] kopiert je Aufruf ein neues Il2Cpp-Array (Pruefung 11.12.)
    private Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> _pix;
    private Sprite _sprite;
    private int _total, _left;
    private bool _dirty;
    private WmcPic _machine;
    private LineRenderer _trail;
    private readonly Vector2[] _trailP = new Vector2[Trail];
    private float _trailAcc, _t, _heading, _doneAt;
    private Vector2 _pos, _vel;
    private TextMeshPro _msg;
    private WmcPuffs _sparkle;
    public float Progress => Done ? 1f : Mathf.Clamp01((_total - _left) / (float)Mathf.Max(1, _total) / Goal);
    public bool Done { get; private set; }

    private static bool InIce(float x, float y)
    {
        // x, y in Einheiten relativ zur Mitte der Eisflaeche; abgerundete Ecken
        float hx = W / PPU / 2f, hy = H / PPU / 2f;
        float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
        if (ax > hx || ay > hy) return false;
        float cx = ax - (hx - Corner), cy = ay - (hy - Corner);
        return cx <= 0f || cy <= 0f || cx * cx + cy * cy <= Corner * Corner;
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        _msg = GbKit.Panel(root, "DRIVE OVER THE SCRATCHED ICE");
        WmcKit.Img(root, "task_resurface_rink.png", RinkC, 1, new Vector2(6.3f, 4.05f), new Color(0.78f, 0.9f, 0.98f));

        // Reif und Kratzer: matter Schleier mit hellen Strichen, nur innerhalb der Eisflaeche
        _tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        _pix = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32>(W * H);
        var rnd = new System.Random(Random.Range(0, int.MaxValue));
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                bool inside = InIce((x + 0.5f) / PPU - W / PPU / 2f, (y + 0.5f) / PPU - H / PPU / 2f);
                byte g = (byte)(214 + rnd.Next(22));
                _pix[y * W + x] = inside ? new Color32(g, (byte)Mathf.Min(255, g + 8), 255, (byte)(150 + rnd.Next(30))) : new Color32(0, 0, 0, 0);
            }
        for (int s = 0; s < 70; s++)
        {
            // Kratzer: leicht gebogene helle Linien
            float x0 = rnd.Next(W), y0 = rnd.Next(H), a = (float)(rnd.NextDouble() * Mathf.PI * 2.0), len = 12 + rnd.Next(40);
            float bend = (float)(rnd.NextDouble() - 0.5) * 0.04f;
            for (int k = 0; k < len; k++)
            {
                a += bend;
                int px = (int)(x0 + Mathf.Cos(a) * k), py = (int)(y0 + Mathf.Sin(a) * k);
                if (px < 0 || py < 0 || px >= W || py >= H) break;
                int i = py * W + px;
                if (_pix[i].a == 0) continue;
                _pix[i] = new Color32(250, 252, 255, 235);
            }
        }
        for (int i = 0; i < _pix.Length; i++) if (_pix[i].a > 40) _total++;
        _left = _total;
        _tex.SetPixels32(_pix);
        _tex.Apply(false);
        var go = new GameObject("frost") { layer = 5 };
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(RinkC.x, RinkC.y, -0.02f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _sprite = Sprite.Create(_tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), PPU);
        sr.sortingOrder = 2;

        _trail = MatchKit.Line(root, new Color(0.55f, 0.8f, 1f, 0.45f), 0.7f, 3, Trail);
        _trail.endColor = new Color(0.55f, 0.8f, 1f, 0f);
        _trail.endWidth = 0.4f;
        _pos = RinkC + new Vector2(-2.2f, 1.2f);
        for (int i = 0; i < Trail; i++) _trailP[i] = _pos;
        _machine = WmcKit.Img(root, "task_resurface_machine.png", _pos, 5, new Vector2(1.5f, 0.95f), new Color(0.25f, 0.45f, 0.75f));
        WmcScene.Shadow(_machine.T, new Vector2(0.06f, -0.08f), 1.5f, 0.9f, 4, 0.3f);
        _sparkle = new WmcPuffs(root, 16, new Color(1f, 1f, 1f, 0.9f), 6) { Spread = 2.6f, Rise = 0.2f, Size = 0.12f, Rate = 0f };
        Stamp(_pos);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _sparkle.Tick(dt);
        if (Done)
        {
            _vel = Vector2.Lerp(_vel, Vector2.zero, dt * 3f);
            Move(dt);
            if (_t - _doneAt < 0.8f) { _sparkle.From = RinkC + new Vector2(0f, Random.Range(-1.4f, 1.4f)); _sparkle.Rate = 25f; }
            else _sparkle.Rate = 0f;
            return;
        }
        // traege: gewuenschte Geschwindigkeit zur Maus, die echte folgt langsam
        var d = mouse - _pos;
        var want = d.magnitude > 0.05f ? d.normalized * Mathf.Min(MaxSpeed, d.magnitude * 2.8f) : Vector2.zero;
        _vel = Vector2.Lerp(_vel, want, Mathf.Min(1f, dt * 2.4f));
        var before = _pos;
        Move(dt);
        // Strecke stempeln (Mitte und Heck), damit schnelle Fahrten keine Luecken lassen
        var rear = -new Vector2(Mathf.Cos(_heading * Mathf.Deg2Rad), Mathf.Sin(_heading * Mathf.Deg2Rad)) * 0.25f;
        float len = Vector2.Distance(before, _pos);
        int n = Mathf.Max(1, Mathf.CeilToInt(len / (Radius * 0.4f)));
        for (int i = 1; i <= n; i++)
        {
            var p = Vector2.Lerp(before, _pos, i / (float)n);
            Stamp(p);
            Stamp(p + rear);
        }
        if (_dirty) { _tex.SetPixels32(_pix); _tex.Apply(false); _dirty = false; }
        if (_total - _left >= _total * Goal)
        {
            Done = true; _doneAt = _t;
            GbKit.Sfx("pop", 0.5f);
            GbKit.Say(_msg, "SMOOTH AS GLASS");
            Clear();
            _tex.SetPixels32(_pix);
            _tex.Apply(false);
        }
    }

    private void Clear()
    {
        // Schlussbild: der Rest des Reifs taut weg (Wert lesen, Alpha aendern, zurueckschreiben)
        for (int i = 0; i < _pix.Length; i++)
        {
            var c = _pix[i];
            c.a = (byte)(c.a / 4);
            _pix[i] = c;
        }
    }

    private void Move(float dt)
    {
        _pos += _vel * dt;
        float hx = W / PPU / 2f - 0.25f, hy = H / PPU / 2f - 0.25f;
        var r = _pos - RinkC;
        if (Mathf.Abs(r.x) > hx) { r.x = Mathf.Sign(r.x) * hx; _vel.x = 0f; }
        if (Mathf.Abs(r.y) > hy) { r.y = Mathf.Sign(r.y) * hy; _vel.y = 0f; }
        _pos = RinkC + r;
        if (_vel.sqrMagnitude > 0.04f)
        {
            float want = Mathf.Atan2(_vel.y, _vel.x) * Mathf.Rad2Deg;
            _heading = Mathf.MoveTowardsAngle(_heading, want, dt * 240f);
        }
        // Nur die Anzeige (Feinschliff 11.12.): die groessere Maschine bleibt mit ihrem ganzen Umriss auf dem Eis. Fahrgrenze und
        // Raeumflaeche folgen weiter _pos bis an die Bande; der geraeumte Kreis liegt dabei unter der Maschine.
        float ha = _heading * Mathf.Deg2Rad, ca = Mathf.Abs(Mathf.Cos(ha)), sa = Mathf.Abs(Mathf.Sin(ha));
        float ex = W / PPU / 2f - 0.08f - (ca * 0.72f + sa * 0.42f), ey = H / PPU / 2f - 0.08f - (sa * 0.72f + ca * 0.42f);
        var shown = _pos - RinkC;
        shown.x = Mathf.Clamp(shown.x, -ex, ex);
        shown.y = Mathf.Clamp(shown.y, -ey, ey);
        // abgerundete Ecken der Bande: im Eckbereich naeher an den Eckmittelpunkt ruecken
        float rcx = W / PPU / 2f - Corner, rcy = H / PPU / 2f - Corner;
        var q = new Vector2(Mathf.Abs(shown.x) - rcx, Mathf.Abs(shown.y) - rcy);
        if (q.x > 0f && q.y > 0f && q.magnitude > Corner - 0.6f)
        {
            q = q.normalized * (Corner - 0.6f);
            shown = new Vector2(Mathf.Sign(shown.x) * (rcx + q.x), Mathf.Sign(shown.y) * (rcy + q.y));
        }
        _machine.Pos = RinkC + shown;
        _machine.Angle = _heading;
        // Wasserspur: alte Punkte hinter dem Heck
        _trailAcc += dt;
        if (_trailAcc >= 0.05f)
        {
            _trailAcc = 0f;
            for (int i = Trail - 1; i > 0; i--) _trailP[i] = _trailP[i - 1];
        }
        var rear = RinkC + shown - new Vector2(Mathf.Cos(ha), Mathf.Sin(ha)) * 0.68f;
        _trailP[0] = rear;
        for (int i = 0; i < Trail; i++) MatchKit.Set(_trail, i, _trailP[i], 3);
    }

    private void Stamp(Vector2 world)
    {
        var c = new Vector2((world.x - RinkC.x) * PPU + W / 2f, (world.y - RinkC.y) * PPU + H / 2f);
        float r = Radius * PPU;
        int x0 = Mathf.Max(0, (int)(c.x - r)), x1 = Mathf.Min(W - 1, (int)(c.x + r));
        int y0 = Mathf.Max(0, (int)(c.y - r)), y1 = Mathf.Min(H - 1, (int)(c.y + r));
        float r2 = r * r;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - c.x, dy = y - c.y;
                if (dx * dx + dy * dy > r2) continue;
                int i = y * W + x;
                var px = _pix[i];
                if (px.a == 0) continue;
                if (px.a > 40) _left--;
                px.a = 0;
                _pix[i] = px;
                _dirty = true;
            }
    }

    // Selbstlauf: Bahnen hin und her, danach gezielt zu Resten fahren
    private static readonly float[] Lanes = { 1.25f, 0.4f, -0.45f, -1.3f, -1.72f };
    private int _wp;
    private Vector2 _target;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        down = false;
        float hx = W / PPU / 2f - 0.25f;
        int plan = Lanes.Length * 2;
        if (_wp == 0 && _target == Vector2.zero) _target = RinkC + new Vector2(-hx, Lanes[0]);
        if (Vector2.Distance(_pos, _target) < 0.35f)
        {
            _wp++;
            if (_wp < plan)
            {
                int lane = _wp / 2;
                bool right = (lane % 2 == 0) == (_wp % 2 == 1);
                _target = RinkC + new Vector2(right ? hx : -hx, Lanes[lane]);
            }
            else _target = Rest();
        }
        // ein Stueck ueber das Ziel hinaus zielen, damit die Maschine nicht vorher abbremst
        var d = _target - _pos;
        mouse = _target + (d.sqrMagnitude > 0.01f ? d.normalized * 0.8f : Vector2.zero);
    }

    private Vector2 Rest()
    {
        for (int i = 0; i < _pix.Length; i += 3)
            if (_pix[i].a > 40) return RinkC + new Vector2((i % W + 0.5f) / PPU - W / PPU / 2f, (i / W + 0.5f) / PPU - H / PPU / 2f);
        return _pos;
    }

    public void Dispose()
    {
        // Sprite mit freigeben (Pruefung 11.12.: blieb sonst bis zum Szenenwechsel liegen)
        if (_sprite != null) Object.Destroy(_sprite);
        if (_tex != null) Object.Destroy(_tex);
    }
}
