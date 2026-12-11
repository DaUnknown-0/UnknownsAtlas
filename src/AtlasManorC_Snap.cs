// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Baustein "snap" (10.12.): eine schnappende Pflanze fuettern. Der Kopf oeffnet und schliesst sich im Takt. Ein Stueck vom
// Teller nehmen (die Zange greift es), vor das Maul halten und loslassen, solange das Maul offen ist: ein Happen. Schnappt das
// Maul zu, waehrend die Zange darin steckt, zuckt alles zurueck (Fehler). Drei Happen, jeder Takt etwas schneller.
// Bilder (ueber TaskArt): task_snap_stem.png (Topf mit Stiel und Blaettern), task_snap_head_open.png und
// task_snap_head_shut.png (Kopf, Maul nach links, mit Muetze; wird gespiegelt, damit das Maul zum Teller zeigt), task_snap_tongs.png (Zange, Spitze links unten),
// task_snap_meat.png (ein Stueck), task_snap_plate.png (Teller). Feinschliff 11.12.: task_snap_scene.png (Gewaechshausbank);
// ein Hals (gruene Linie mit Kontur) verbindet die Stielspitze mit dem Kopf und folgt ihm beim Wippen und Zuschnappen.

using TMPro;
using UnityEngine;

namespace UnknownsAtlas;

internal sealed class WmSnapMechanic : IAtlasMechanic
{
    public string Name => "snap";
    const int Bites = 3;
    static readonly Vector2 Head = new(-1.0f, 0.35f), Mouth = new(-0.72f, 0.35f), Plate = new(2.2f, -1.2f);
    // Ruheplatz der Zange ueber dem Teller; so weit links, dass der 1,5 breite Griff noch im Panel endet
    static readonly Vector2 TongRest = new(-0.5f, 0.62f);
    const float MouthR = 0.55f;
    // Takt je Happen: offen, zuschnappen, zu (Sekunden)
    static readonly float[] OpenT = { 1.15f, 0.9f, 0.7f }, ShutT = { 0.7f, 0.6f, 0.5f };
    const float SnapT = 0.12f;
    static readonly Vector2 StemAt = new(-1.0f, -0.85f), StemTip = new(0.01f, 0.06f);     // Stielspitze im Stielbild
    static readonly Vector2 NeckOpen = new(-0.3f, -0.56f), NeckShut = new(-0.3f, -0.38f); // Ansatz am (gespiegelten) Kopf

    private WmcPic _stem, _open, _shut, _tongs, _meat, _plate;
    private readonly WmcPic[] _done = new WmcPic[Bites];
    private TextMeshPro _msg;
    private WmcStream _neck;
    private float _t, _cycle, _jolt, _chew, _hint;
    private int _bites, _errors;
    private bool _holding;
    private Vector2 _tongPos = Plate + TongRest;
    public int Errors => _errors;
    public float Progress => Done ? 1f : _bites / (float)Bites;
    public bool Done { get; private set; }

    private int Beat => Mathf.Min(_bites, Bites - 1);
    private float Period => OpenT[Beat] + SnapT + ShutT[Beat];
    /// <summary>Maul offen (0 = zu, 1 = ganz offen).</summary>
    private float Openness
    {
        get
        {
            float c = _cycle;
            if (c < OpenT[Beat]) return 1f;
            c -= OpenT[Beat];
            if (c < SnapT) return 1f - c / SnapT;
            c -= SnapT;
            return c > ShutT[Beat] - 0.15f ? (c - (ShutT[Beat] - 0.15f)) / 0.15f : 0f;   // geht kurz vor dem Ende wieder auf
        }
    }
    // offen auch in den letzten 0,15 s des Takts, sobald das Maul wieder offen aussieht (vorher verschwand das Stueck dort ohne
    // Happen, und Halten im Maul zaehlte sogar als "zu langsam"; RV2)
    private bool IsOpen => _cycle < OpenT[Beat] || (_cycle >= OpenT[Beat] + SnapT && Openness > 0.35f);

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        WmcScene.Put(root, "task_snap_scene.png");
        WmcScene.Shadow(root, StemAt + new Vector2(0.04f, -0.92f), 1.0f, 0.18f, 2);
        WmcScene.Shadow(root, Plate + new Vector2(0.04f, -0.2f), 1.4f, 0.2f, 1);
        _stem = WmcKit.Img(root, "task_snap_stem.png", StemAt, 2, new Vector2(1.3f, 1.9f), new Color(0.3f, 0.55f, 0.3f));
        _neck = new WmcStream(root, new Color(0.36f, 0.66f, 0.2f), 0.13f, 3, 8);
        _open = WmcKit.Img(root, "task_snap_head_open.png", Head, 5, new Vector2(1.6f, 1.5f), new Color(0.35f, 0.7f, 0.35f));
        _shut = WmcKit.Img(root, "task_snap_head_shut.png", Head, 5, new Vector2(1.6f, 0.9f), new Color(0.25f, 0.5f, 0.25f));
        _shut.On = false;
        if (!_open.Plain) _open.R.flipX = true;                                 // Bild: Maul nach links, hier zum Teller
        if (!_shut.Plain) _shut.R.flipX = true;
        _plate = WmcKit.Img(root, "task_snap_plate.png", Plate, 2, new Vector2(1.5f, 0.5f), new Color(0.9f, 0.9f, 0.92f));
        WmcKit.Img(root, "task_snap_meat.png", Plate + new Vector2(0f, 0.12f), 3, new Vector2(0.55f, 0.35f), new Color(0.8f, 0.3f, 0.3f)).Scale = 0.9f;
        _meat = WmcKit.Img(root, "task_snap_meat.png", _tongPos, 9, new Vector2(0.55f, 0.35f), new Color(0.8f, 0.3f, 0.3f));
        _meat.On = false;
        _tongs = WmcKit.Img(root, "task_snap_tongs.png", _tongPos, 10, new Vector2(1.5f, 0.22f), new Color(0.7f, 0.72f, 0.75f), new Vector2(0.05f, 0.2f));
        // Happen-Anzeige oben rechts: kleine Schale, darin die gefressenen Stuecke
        WmcShapes.Pill(root, new Vector2(2.2f, 1.42f), new Vector2(2.0f, 0.5f), new Color(0.2f, 0.16f, 0.14f, 0.55f), 3, 0.2f, null, true);
        for (int i = 0; i < Bites; i++)
        {
            _done[i] = WmcKit.Img(root, "task_snap_meat.png", new Vector2(1.6f + i * 0.6f, 1.5f), 4, new Vector2(0.55f, 0.35f), new Color(0.8f, 0.3f, 0.3f));
            _done[i].Scale = 0.6f;
            _done[i].Tint(new Color(0.25f, 0.25f, 0.25f, 0.6f));
        }
        _msg = MatchKit.Text(root, new Vector2(0f, 2.08f), "DROP IT IN WHILE IT IS OPEN", 2.3f, Color.white, 30);
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _t += dt;
        _jolt = WmcKit.Decay(_jolt, dt, 2.2f);
        _chew = WmcKit.Decay(_chew, dt, 1.6f);
        if (_hint > 0f) { _hint -= dt; if (_hint <= 0f && !Done) _msg.text = AtlasTaskKit.T("DROP IT IN WHILE IT IS OPEN"); }
        if (_chew <= 0f && !Done) _cycle = (_cycle + dt) % Period;
        float op = Done || _chew > 0f ? 0f : Openness;
        bool showOpen = op > 0.35f;
        _open.On = showOpen; _shut.On = !showOpen;
        // Kopf wippt beim Zuschnappen nach links, beim Kauen auf und ab
        var bob = new Vector2(op < 1f && op > 0f ? -0.12f * (1f - op) : 0f, _chew > 0f ? Mathf.Abs(Mathf.Sin(_t * 14f)) * 0.06f : Mathf.Sin(_t * 2f) * 0.03f);
        _open.Pos = Head + bob; _shut.Pos = Head + bob;
        Neck(Head + bob + (showOpen ? NeckOpen : NeckShut));
        if (Done)
        {
            _holding = false;
            _meat.On = false;
            _tongs.Pos = Vector2.Lerp(_tongs.Pos, Plate + TongRest, dt * 6f);
            return;
        }

        if (pressed && !_holding && MatchKit.In(mouse, Plate + new Vector2(0f, 0.1f), new Vector2(0.8f, 0.45f))) _holding = true;
        if (_holding) _tongPos = mouse;
        else _tongPos = Vector2.Lerp(_tongPos, Plate + TongRest, dt * 8f);

        bool inMouth = Vector2.Distance(_tongPos, Mouth) < MouthR;
        if (_holding && inMouth && !IsOpen && op < 0.6f)
        {
            // erwischt: alles zuckt zurueck, das Stueck faellt auf den Teller
            _errors++; _jolt = 1f; _holding = false;
            _tongPos = _tongPos + new Vector2(1.4f, 0.2f);
            _msg.text = AtlasTaskKit.T("TOO SLOW! IT SNAPPED"); _hint = 1.3f;
        }
        if (_holding && !down)
        {
            _holding = false;
            if (inMouth && IsOpen)
            {
                _bites++;
                _done[_bites - 1].Tint(Color.white);
                _done[_bites - 1].Scale = 0.75f;
                _chew = 1f;
                _cycle = OpenT[Beat] + SnapT;                          // nach dem Happen: Maul zu, dann neuer Takt
                if (_bites >= Bites) { Done = true; _msg.text = AtlasTaskKit.T("FED AND HAPPY"); }
                else _msg.text = AtlasTaskKit.T("FASTER NOW");
                _hint = 1.0f;
            }
        }
        _meat.On = _holding;
        var j = WmcKit.Shake(_jolt, _t, 0.12f);
        _tongs.Pos = _tongPos + j;
        _tongs.Angle = _holding ? 8f : 0f;
        _meat.Pos = _tongPos + j + new Vector2(0.02f, -0.06f);
        _stem.Pos = StemAt + j * 0.5f;
    }

    /// <summary>Hals als Bogen von der Stielspitze (wippt mit dem Stiel) zum Kopf.</summary>
    private void Neck(Vector2 to)
    {
        var from = (Vector2)_stem.T.localPosition + StemTip;
        var ctrl = new Vector2(from.x - 0.18f, (from.y + to.y) * 0.5f);
        for (int i = 0; i < _neck.Count; i++)
        {
            float k = i / (float)(_neck.Count - 1);
            var p = (1f - k) * (1f - k) * from + 2f * (1f - k) * k * ctrl + k * k * to;
            _neck.Point(i, p);
        }
    }

    // Selbstlauf: Stueck nehmen, vor dem Maul warten, beim Aufgehen hinein und gleich loslassen
    private int _sp;
    private float _sw = 0.4f;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        mouse = _tongPos; down = false;
        if (_sw > 0f) { _sw -= dt; return; }
        var wait = Mouth + new Vector2(1.2f, 0.1f);
        switch (_sp)
        {
            case 0: mouse = Plate + new Vector2(0f, 0.1f); down = true; if (_holding) _sp = 1; return;
            case 1:
                mouse = Vector2.MoveTowards(_tongPos, wait, dt * 8f); down = true;
                if (Vector2.Distance(_tongPos, wait) < 0.05f && _chew <= 0f && _cycle < 0.08f) _sp = 2;
                return;
            case 2:
                mouse = Vector2.MoveTowards(_tongPos, Mouth, dt * 14f); down = true;
                if (Vector2.Distance(_tongPos, Mouth) < 0.15f) _sp = 3;
                if (!_holding) { _sp = 0; _sw = 0.3f; }
                return;
            case 3: mouse = Mouth; down = false; _sp = 0; _sw = 0.5f; return;
        }
    }

    public void Dispose() { }
}
