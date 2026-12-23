"""Unknown's Atlas - Regie der Rauswurf-Szenen -> assets/eject_scenes.json.

Eine Szene ist reine Daten: Objekte mit Keyframes, Partikel-Emitter, Kamera und Ereignisse. Das Spiel
(src/AtlasEject.cs) und das Vorschau-Kino (tools/eject_theater/index.html) spielen dieselbe Datei ab.

Einheiten: Szenen-Einheiten (1 = 180 px der Grafik), Ursprung Mitte des Hintergrunds, y nach oben.
Sichtbar sind bei Zoom 1 genau 11 x 6,2 Einheiten; die Kamera wird auf "bounds" begrenzt.

Keyframe:   [t, {x, y, rot, sx, sy, s, a, b, flip, arc}, ease]
            Jede Eigenschaft wird fuer sich zwischen ihren Keys interpoliert; ease gilt fuer das
            Stueck, das AN diesem Key endet. arc = Wurfbogen-Hoehe fuer y auf diesem Stueck.
            b = Helligkeit (multipliziert die Tint-Farbe), s = Gesamtgroesse (nur Spieler).
Ease:       lin, in, out, io, back (Ueberschwinger), inback (Ausholen), hold (springt am Key)
Objekt:     id, sprite, z (<0 hinter dem Spieler), pivot, depth (Parallax, 1 = Welt), parent
            ("player" = folgt dem Spieler samt Spiegelung), screen (Bildschirmebene), tint,
            keys, wobble [{p, amp, f, t0, t1, ph}], flicker {amp, f, t0, t1}
Emitter:    sprite, z, t0/t1 + rate ODER burst (Zeitpunkt) + n, area [x0,y0,x1,y1],
            vel [vx0,vy0,vx1,vy1], acc [ax,ay], drag, life, size, grow, spin, rot, tint, a,
            fade [ein, aus] (Anteile der Lebenszeit), stretch (entlang der Bewegung)
Objekt-Zusatz: screen = Bildschirmebene (ohne Kamera, Einheiten des Bildschirms 11 x 6,2).
Szene-Zusatz: textStyle "void" = violetter Glitch-Text (UC).
Ereignis:   {t, sound, vol} | {t, shake: [dauer, staerke]} | {t, flash: [farbe, alpha, dauer]}
Frequenzen (wobble.f, flicker.f) in Hz. skip: Szene fuer Skip/Gleichstand (niemand fliegt, kein Spieler).
FX (unten): zentrale Daempfung von Wackeln, Blitzen, Flackern, Leuchten, Partikeln, Vignette und Lautstaerke.

    python tools/eject_scenes.py

Seit 23.12.2026 sind alle Szenen ausser den vier hive-Szenen und Void neu gezeichnet (Blender, eigener Stil). Ihre Daten stehen hier ausgeschrieben;
pivot, s und die Lage der Teile stammen aus dem Render (_rework/neuzeichnung-20261223/rauswurf, je Szene mass.json) und passen nur zu diesen Bildern.
Alte Hintergrund-Generatoren (gen_eject_park.py und andere) erzeugen diese Bilder nicht mehr.
"""

import json
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / "assets" / "eject_scenes.json"


def key(t, ease="io", **p):
    return [t, p, ease]


def em(sprite, z, **kw):
    e = {"sprite": sprite, "z": z}
    e.update(kw)
    return e


def burst(sprite, z, t, n, **kw):
    return em(sprite, z, burst=t, n=n, **kw)


def ev(t, **kw):
    e = {"t": t}
    e.update(kw)
    return e


SCENES = []

# ============================================================================ Museum: Sarkophag
# Aufbau: Grabkammer, Fackeln flackern, Staub im Licht, der Spieler treibt kreiselnd herein.
# Spannung: der Deckel rattelt, gleitet auf, gruenes Leuchten, Sog zieht den Spieler hinein.
# Pointe: Deckel knallt zu (Ueberschwinger), Staubexplosion, Fackeln flammen auf.
# Nachklang: Sand rieselt, ein Lichtschein laeuft ueber das Hieroglyphenband.
SCENES.append({
    "id": "tomb", "map": "museum", "title": "Sarkophag", "length": 6.8, "text": [1.2, 2.8], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.04, x=-0.3, y=0), key(3.8, z=1.14, x=0.4, y=-0.35), key(4.15, "out", z=1.2, x=0.5, y=-0.5),
               key(6.8, z=1.1, x=0.3, y=-0.3)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_grab_bg.jpg", "z": -100},
        {"id": "glowL", "sprite": "task_eject_glow_s.png", "z": -52, "x": -4, "y": 1.7, "sx": 3.2, "sy": 3.2, "tint": "#ff9a3c", "flicker": {"amp": 0.22, "f": 4.9}, "s": 1.7969,
         "keys": [key(0, a=0.236), key(4.13, "hold", a=0.236), key(4.25, "out", a=0.465), key(4.9, a=0.093), key(6.2, a=0.224)]},
        {"id": "glowR", "sprite": "task_eject_glow_s.png", "z": -52, "x": 4, "y": 1.7, "sx": 3.2, "sy": 3.2, "tint": "#ff9a3c", "flicker": {"amp": 0.22, "f": 4.27}, "s": 1.7969,
         "keys": [key(0, a=0.236), key(4.13, "hold", a=0.236), key(4.25, "out", a=0.465), key(4.9, a=0.093), key(6.2, a=0.224)]},
        {"id": "band", "sprite": "task_eject_glow_s.png", "z": -40, "y": 0.19, "sx": 2.4, "sy": 0.45, "tint": "#ffd27a", "s": 1.7969,
         "keys": [key(0, "hold", x=-7, a=0), key(4.55, "hold", x=-7, a=0), key(4.7, a=0.6), key(5.9, "lin", x=7), key(5.6, a=0.6), key(5.95, a=0)]},
        {"id": "sargSh", "sprite": "task_eject_glow_s.png", "z": -3, "sx": 5.6, "sy": 0.55, "tint": "#0c0518", "x": 0.6, "y": -2.38, "a": 0.6, "s": 1.7969},
        {"id": "sargBack", "z": -2, "sprite": "task_eject_sarg_hinten.png", "pivot": [0.48977, 0.1659], "s": 1.25046, "x": 0.6, "y": -1.55},
        {"id": "tief", "sprite": "task_eject_glow_s.png", "z": -1, "sx": 4, "sy": 0.8, "tint": "#7dffb0", "x": 0.6, "y": -0.72, "flicker": {"amp": 0.2, "f": 6}, "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(2.35, "hold", a=0), key(2.8, "out", a=0.8), key(3.98, a=0.85), key(4.12, "in", a=0)]},
        {"id": "auge0", "sprite": "task_eject_glow_s.png", "z": -1, "sx": 0.2, "sy": 0.13, "tint": "#f4ffd0", "x": 0.42, "y": -0.66, "s": 1.7969,
         "keys": [key(0, "hold", a=0, sy=0.13), key(2.95, "hold", a=0, sy=0.02), key(3.1, "out", a=1, sy=0.15), key(3.42, "hold", a=1, sy=0.13),
                  key(3.47, sy=0.02), key(3.54, sy=0.15), key(4.05, "hold", a=1), key(4.12, "hold", a=0)]},
        {"id": "auge1", "sprite": "task_eject_glow_s.png", "z": -1, "sx": 0.2, "sy": 0.13, "tint": "#f4ffd0", "x": 0.78, "y": -0.66, "s": 1.7969,
         "keys": [key(0, "hold", a=0, sy=0.13), key(2.95, "hold", a=0, sy=0.02), key(3.1, "out", a=1, sy=0.15), key(3.42, "hold", a=1, sy=0.13),
                  key(3.47, sy=0.02), key(3.54, sy=0.15), key(4.05, "hold", a=1), key(4.12, "hold", a=0)]},
        {"id": "sargFront", "z": 10, "sprite": "task_eject_sarg_vorn.png", "pivot": [0.48975, 0.69967], "s": 1.05203, "x": 0.6, "y": -1.55},
        {"id": "spirit", "sprite": "task_eject_glow_s.png", "z": 11, "x": 0.6, "y": -0.85, "sx": 4.6, "sy": 1.8, "tint": "#6dff9a", "flicker": {"amp": 0.25, "f": 5}, "a": 1, "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(2.35, "hold", a=0), key(2.95, "out", a=0.75), key(3.95, a=0.75), key(4.2, "in", a=0)]},
        {"id": "flameL0", "sprite": "task_eject_fire0.png", "z": -50, "x": -4, "y": 1.5, "pivot": [0.5, 0.05], "s": 1.012, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.3, "ph": 0}, {"p": "sy", "amp": 0.1, "f": 5.3, "ph": 0}, {"p": "sx", "amp": 0.07, "f": 4.1, "ph": 0}, {"p": "rot", "amp": 3.5, "f": 1.7, "ph": 0}]},
        {"id": "flameL1", "sprite": "task_eject_fire1.png", "z": -49, "x": -4, "y": 1.5, "pivot": [0.5, 0.05], "s": 1.012, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.45, "ph": 2.09}, {"p": "sy", "amp": 0.1, "f": 6.3, "ph": 1}, {"p": "sx", "amp": 0.07, "f": 5.1, "ph": 2}, {"p": "rot", "amp": 3.5, "f": 2.1, "ph": 1}]},
        {"id": "flameL2", "sprite": "task_eject_fire2.png", "z": -48, "x": -4, "y": 1.5, "pivot": [0.5, 0.05], "s": 1.012, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.6, "ph": 4.18}, {"p": "sy", "amp": 0.1, "f": 7.3, "ph": 2}, {"p": "sx", "amp": 0.07, "f": 6.1, "ph": 4}, {"p": "rot", "amp": 3.5, "f": 2.5, "ph": 2}]},
        {"id": "flameR0", "sprite": "task_eject_fire0.png", "z": -50, "x": 4, "y": 1.5, "pivot": [0.5, 0.05], "s": 1.012, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.3, "ph": 0}, {"p": "sy", "amp": 0.1, "f": 5.3, "ph": 0}, {"p": "sx", "amp": 0.07, "f": 4.1, "ph": 0}, {"p": "rot", "amp": 3.5, "f": 1.7, "ph": 0}]},
        {"id": "flameR1", "sprite": "task_eject_fire1.png", "z": -49, "x": 4, "y": 1.5, "pivot": [0.5, 0.05], "s": 1.012, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.45, "ph": 2.09}, {"p": "sy", "amp": 0.1, "f": 6.3, "ph": 1}, {"p": "sx", "amp": 0.07, "f": 5.1, "ph": 2}, {"p": "rot", "amp": 3.5, "f": 2.1, "ph": 1}]},
        {"id": "flameR2", "sprite": "task_eject_fire2.png", "z": -48, "x": 4, "y": 1.5, "pivot": [0.5, 0.05], "s": 1.012, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.6, "ph": 4.18}, {"p": "sy", "amp": 0.1, "f": 7.3, "ph": 2}, {"p": "sx", "amp": 0.07, "f": 6.1, "ph": 4}, {"p": "rot", "amp": 3.5, "f": 2.5, "ph": 2}]},
        {"id": "lid", "z": 12, "sprite": "task_eject_sarg_deckel.png", "pivot": [0.50277, 0.56261], "s": 1.05248, "wobble": [{"p": "rot", "amp": 2.5, "f": 13, "t0": 1.6, "t1": 2.35}, {"p": "x", "amp": 0.03, "f": 11, "t0": 1.6, "t1": 2.35}, {"p": "rot", "amp": 1.2, "f": 1.3, "t0": 2.95, "t1": 3.95}],
         "keys": [key(0, x=0.6, y=-0.72, rot=0), key(2.4, "hold", x=0.6, y=-0.72, rot=0), key(2.95, "out", x=1.95, y=0.98, rot=19),
                  key(3.95, "lin", x=2, y=1.02, rot=20), key(4.12, "in", x=0.6, y=-0.72, rot=0), key(4.22, "out", y=-0.6, rot=-2),
                  key(4.32, "in", y=-0.72, rot=0)]},
        {"id": "pillarL", "z": 40, "sprite": "task_eject_grab_saeule.png", "pivot": [0.5, 0.45588], "s": 1.61321, "x": -5.37, "y": -0.3, "sx": 1, "depth": 1.35},
        {"id": "pillarR", "z": 40, "sprite": "task_eject_grab_saeule.png", "pivot": [0.5, 0.45588], "s": 1.61321, "x": 5.37, "y": -0.3, "sx": -1, "depth": 1.35},
    ],
    "player": {"hide": 3.92, "wobble": [{"p": "y", "amp": 0.12, "f": 0.8, "t0": 0, "t1": 2.4}, {"p": "rot", "amp": 8, "f": 0.55, "t0": 0, "t1": 2.4}],
               "keys": [key(0, "lin", x=-7.4, y=1.2, rot=35, s=0.9, sx=1, sy=1), key(2.2, "out", x=-2.4, y=0.55, rot=-20),
                        key(3, x=-1.6, y=0.45, rot=-5, s=0.9, sx=1, sy=1), key(3.55, "in", x=-0.2, y=0.1, rot=45, sx=0.78, sy=1.22),
                        key(3.9, "in", x=0.6, y=-0.55, rot=90, s=0.75, sx=1.1, sy=0.85)]},
    "emitters": [
        em("task_eject_mote.png", -45, t0=0, t1=6.8, rate=7, area=[-4.8, 0.8, -3.2, 2.6], vel=[-0.08, 0.05, 0.08, 0.22], life=[2.5, 4.5], size=[0.05, 0.12], tint="#ffd9a0", a=0.8),
        em("task_eject_mote.png", -45, t0=0, t1=6.8, rate=7, area=[3.2, 0.8, 4.8, 2.6], vel=[-0.08, 0.05, 0.08, 0.22], life=[2.5, 4.5], size=[0.05, 0.12], tint="#ffd9a0", a=0.8),
        em("task_eject_mote.png", 13, t0=2.5, t1=3.95, rate=26, area=[-0.9, -1, 2.1, -0.7], vel=[-0.3, 0.4, 0.3, 1.1], drag=0.6, life=[0.6, 1.2], size=[0.08, 0.2], grow=0.5, tint="#8bffb0", a=0.9),
        em("task_eject_streak.png", 5, t0=3, t1=3.9, rate=40, area=[-6, -1.2, -2, 1.8], vel=[3.5, -0.8, 5.5, -0.2], life=[0.4, 0.7], size=[0.25, 0.45], tint="#b8ffd0", a=0.5, stretch=True),
        burst("task_eject_cloud.png", 14, 4.13, 28, area=[-1.4, -0.9, 2.6, -0.6], vel=[-1.6, 0.1, 1.6, 0.9], drag=1.6, life=[1.2, 2.2], size=[0.5, 1], grow=0.5, tint="#b89870", a=0.6, spin=[-40, 40]),
        em("task_eject_mote.png", -20, t0=4.3, t1=6.3, rate=30, area=[-1.5, 3.4, 2.5, 3.5], vel=[-0.05, -1.5, 0.05, -0.8], acc=[0, -2], life=[1.2, 2], size=[0.04, 0.08], tint="#d8b888", a=0.8),
        burst("task_eject_mote.png", 13, 1.62, 13, area=[-1, -0.85, 2.2, -0.7], vel=[-0.5, 0, 0.5, 0.5], acc=[0, -1.6], life=[0.5, 1], size=[0.05, 0.11], tint="#e8c890", a=0.9),
        burst("task_eject_mote.png", 13, 1.95, 13, area=[-1, -0.85, 2.2, -0.7], vel=[-0.5, 0, 0.5, 0.5], acc=[0, -1.6], life=[0.5, 1], size=[0.05, 0.11], tint="#e8c890", a=0.9),
        burst("task_eject_mote.png", 13, 2.3, 13, area=[-1, -0.85, 2.2, -0.7], vel=[-0.5, 0, 0.5, 0.5], acc=[0, -1.6], life=[0.5, 1], size=[0.05, 0.11], tint="#e8c890", a=0.9),
        em("task_eject_mote.png", -44, t0=0, t1=6.8, rate=9, area=[-1.6, -1.4, 1.4, 2.4], vel=[0.02, -0.12, 0.14, 0.04], life=[2.5, 4.5], size=[0.03, 0.08], tint="#c8dcff", a=0.7),
    ],
    "events": [ev(1.6, sound="grind", vol=0.35), ev(2.4, sound="grind", vol=0.7), ev(2.9, sound="whoosh", vol=0.4), ev(3.2, sound="whoosh", vol=0.7),
               ev(4.13, sound="thud", vol=0.95), ev(4.13, sound="slam", vol=0.5), ev(4.13, shake=[0.4, 0.1]), ev(5, sound="grind", vol=0.15)],
})

# ============================================================================ Museum: Falltuer ins Depot
# Aufsicht. Ein Suchscheinwerfer streift, der Spieler bleibt auf der Luke stehen. Klick, Warnlampen,
# Rumpeln, Staub aus der Fuge. Die Klappen fallen, der Spieler haengt einen Moment in der Luft
# (Cartoon-Blick nach unten), dann der Sturz ins Dunkel. Ein dumpfer Aufprall weit unten, Staub
# steigt auf, die Klappen schlagen wieder zu.
SCENES.append({
    "id": "trapdoor", "map": "museum", "title": "Falltür ins Depot", "length": 6.6, "text": [1.1, 2.6], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.05, x=-0.6, y=0.1), key(2.4, z=1.12, x=0, y=0.1), key(3.3, "out", z=1.25, x=0, y=0.05), key(4.6, z=1.3, x=0, y=0),
               key(6.6, z=1.12, x=0, y=0.1)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_depot_bg.jpg", "z": -100},
        {"id": "spot", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 4.5, "sy": 4.5, "tint": "#fff3d6", "s": 1.7969,
         "keys": [key(0, "lin", x=-3.6, y=1.6, a=0.22), key(2.3, x=2.6, y=-1.2), key(2.75, "out", x=0, y=0.1, a=0.22), key(2.9, a=0.4),
                  key(3.27, "hold", a=0.4), key(3.36, a=0.08), key(5.3, "hold", a=0.08), key(5.5, a=0.36), key(5.7, "hold", a=0.36), key(6.4, a=0.15)]},
        {"id": "lamp0", "sprite": "task_eject_glow_s.png", "z": -55, "x": -2.688, "y": 1.828, "sx": 1.5, "sy": 1.5, "tint": "#ff3030", "flicker": {"amp": 0.95, "f": 3.2}, "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(2.7, "hold", a=0.75), key(5.4, "hold", a=0.75), key(5.55, a=0)]},
        {"id": "lamp1", "sprite": "task_eject_glow_s.png", "z": -55, "x": 2.688, "y": 1.828, "sx": 1.5, "sy": 1.5, "tint": "#ff3030", "flicker": {"amp": 0.95, "f": 3.25}, "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(2.7, "hold", a=0.75), key(5.4, "hold", a=0.75), key(5.55, a=0)]},
        {"id": "lamp2", "sprite": "task_eject_glow_s.png", "z": -55, "x": -2.688, "y": -1.828, "sx": 1.5, "sy": 1.5, "tint": "#ff3030", "flicker": {"amp": 0.95, "f": 3.3}, "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(2.7, "hold", a=0.75), key(5.4, "hold", a=0.75), key(5.55, a=0)]},
        {"id": "lamp3", "sprite": "task_eject_glow_s.png", "z": -55, "x": 2.688, "y": -1.828, "sx": 1.5, "sy": 1.5, "tint": "#ff3030", "flicker": {"amp": 0.95, "f": 3.35}, "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(2.7, "hold", a=0.75), key(5.4, "hold", a=0.75), key(5.55, a=0)]},
        {"id": "shade", "sprite": "task_eject_glow_s.png", "z": 5, "x": 0, "y": 0.1, "sx": 2.2, "sy": 2.2, "tint": "#000000", "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(3.4, "hold", a=0), key(4.3, "in", a=0.85), key(4.6, a=0)]},
        {"id": "leafL90", "z": -10, "sprite": "task_eject_trap_leaf90.png", "pivot": [0.18367, 0.49864], "s": 1.32432, "x": -1.4, "y": 0, "sx": 1,
         "keys": [key(0, "hold", a=0), key(0, "hold", sx=1), key(3.35, "hold", a=1), key(5.31, "hold", a=0), key(3.35, "hold", sx=1.5),
                  key(3.42, "out", sx=0.8), key(3.52, sx=1.15), key(3.64, sx=1)]},
        {"id": "leafL70", "z": -10, "sprite": "task_eject_trap_leaf70.png", "pivot": [0.05882, 0.49864], "s": 1.33708, "x": -1.4, "y": 0, "sx": 1,
         "keys": [key(0, "hold", a=0), key(3.31, "hold", a=1), key(3.35, "hold", a=0), key(5.31, "hold", a=1), key(5.36, "hold", a=0)]},
        {"id": "leafL40", "z": -10, "sprite": "task_eject_trap_leaf40.png", "pivot": [0.01914, 0.5], "s": 1.33121, "x": -1.4, "y": 0, "sx": 1,
         "keys": [key(0, "hold", a=0), key(3.275, "hold", a=1), key(3.31, "hold", a=0), key(5.36, "hold", a=1), key(5.42, "hold", a=0)]},
        {"id": "leafL0", "z": -10, "sprite": "task_eject_trap_leaf.png", "pivot": [0.01544, 0.5], "s": 1.08824, "x": -1.4, "y": 0, "sx": 1, "wobble": [{"p": "x", "amp": 0.02, "f": 15, "ph": 1, "t0": 2.75, "t1": 3.24}, {"p": "y", "amp": 0.012, "f": 12, "ph": 1, "t0": 2.75, "t1": 3.24}],
         "keys": [key(0, "hold", a=1, sx=1), key(3.275, "hold", a=0), key(5.42, "hold", a=1), key(5.42, "hold", sx=0.93), key(5.5, "in", sx=1),
                  key(5.54, "out", sx=0.975), key(5.6, "in", sx=1)]},
        {"id": "leafR90", "z": -10, "sprite": "task_eject_trap_leaf90.png", "pivot": [0.18367, 0.49864], "s": 1.32432, "x": 1.4, "y": 0, "sx": -1,
         "keys": [key(0, "hold", a=0), key(0, "hold", sx=-1), key(3.35, "hold", a=1), key(5.31, "hold", a=0), key(3.35, "hold", sx=-1.5),
                  key(3.42, "out", sx=-0.8), key(3.52, sx=-1.15), key(3.64, sx=-1)]},
        {"id": "leafR70", "z": -10, "sprite": "task_eject_trap_leaf70.png", "pivot": [0.05882, 0.49864], "s": 1.33708, "x": 1.4, "y": 0, "sx": -1,
         "keys": [key(0, "hold", a=0), key(3.31, "hold", a=1), key(3.35, "hold", a=0), key(5.31, "hold", a=1), key(5.36, "hold", a=0)]},
        {"id": "leafR40", "z": -10, "sprite": "task_eject_trap_leaf40.png", "pivot": [0.01914, 0.5], "s": 1.33121, "x": 1.4, "y": 0, "sx": -1,
         "keys": [key(0, "hold", a=0), key(3.275, "hold", a=1), key(3.31, "hold", a=0), key(5.36, "hold", a=1), key(5.42, "hold", a=0)]},
        {"id": "leafR0", "z": -10, "sprite": "task_eject_trap_leaf.png", "pivot": [0.01544, 0.5], "s": 1.08824, "x": 1.4, "y": 0, "sx": -1, "wobble": [{"p": "x", "amp": 0.02, "f": 15, "ph": -1, "t0": 2.75, "t1": 3.24}, {"p": "y", "amp": 0.012, "f": 12, "ph": -1, "t0": 2.75, "t1": 3.24}],
         "keys": [key(0, "hold", a=1, sx=-1), key(3.275, "hold", a=0), key(5.42, "hold", a=1), key(5.42, "hold", sx=-0.93), key(5.5, "in", sx=-1),
                  key(5.54, "out", sx=-0.975), key(5.6, "in", sx=-1)]},
    ],
    "player": {"hide": 4.45, "wobble": [{"p": "y", "amp": 0.06, "f": 2.2, "t0": 0, "t1": 2.3}, {"p": "x", "amp": 0.025, "f": 14, "t0": 3, "t1": 3.25}],
               "keys": [key(0, "lin", x=-7.2, y=0.45, rot=0, s=1, sx=1, sy=1, flip=1), key(2.3, "lin", x=-0.4, y=0.3), key(2.55, "out", x=0, y=0.15),
                        key(2.7, "hold", flip=-1), key(2.95, "hold", flip=1), key(3.25, sx=1, sy=1), key(3.42, "out", sx=0.9, sy=1.12),
                        key(3.55, "out", x=0, y=0.15, rot=0, s=1, sx=1.05, sy=0.95), key(4.4, "in", x=0, y=-0.1, rot=720, s=0.1, sx=1, sy=1)]},
    "emitters": [
        em("task_eject_mote.png", -9, t0=2.75, t1=3.25, rate=60, area=[-0.05, -1, 0.05, 1], vel=[-0.1, -0.1, 0.1, 0.1], life=[0.4, 0.8], size=[0.05, 0.12], grow=-0.6, tint="#d8c8a8", a=0.8),
        burst("task_eject_cloud.png", -8, 3.28, 16, area=[-1.3, -1, 1.3, 1], vel=[-0.8, -0.8, 0.8, 0.8], drag=2, life=[0.6, 1.2], size=[0.4, 0.8], grow=0.8, tint="#a08c70", a=0.45),
        burst("task_eject_cloud.png", -8, 4.7, 12, area=[-0.5, -0.5, 0.5, 0.5], vel=[-0.3, -0.3, 0.3, 0.3], life=[1.2, 2], size=[0.3, 0.6], grow=1.2, tint="#6a5a48", a=0.5),
        burst("task_eject_cloud.png", -8, 5.5, 18, area=[-1.5, -1.2, 1.5, 1.2], vel=[-1, -1, 1, 1], drag=2, life=[0.8, 1.4], size=[0.4, 0.8], tint="#b0a080", a=0.45),
        em("task_eject_mote.png", -7, t0=0, t1=6.6, rate=9, area=[-5.5, -2.4, 2.5, 2.2], vel=[-0.08, -0.1, 0.1, 0.02], life=[2.5, 4.5], size=[0.04, 0.1], tint="#ffe6b0", a=0.8),
    ],
    "events": [ev(2.65, sound="click", vol=0.7), ev(2.75, shake=[0.45, 0.03]), ev(2.8, sound="grind", vol=0.3), ev(3.25, sound="slam", vol=0.5),
               ev(3.5, sound="whoosh", vol=0.6), ev(4.7, sound="thud", vol=0.3), ev(5.5, sound="slam", vol=0.8), ev(5.5, shake=[0.25, 0.06])],
})

# ============================================================================ Museum: T-Rex
# Halle bei Nacht, Mondstrahlen mit Staub. Der Spieler kommt mit Taschenlampe. Der Boden bebt, Brocken
# fallen, der Schatten eines Schaedels zieht ueber die Fenster. Der Spieler dreht sich um, die Lampe
# flackert - der Schaedel schnellt herein und schnappt zu. Die Taschenlampe faellt, rollt und erlischt.
SCENES.append({
    "id": "trex", "map": "museum", "title": "T-Rex", "length": 7, "text": [1.2, 2.6], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.12, x=-1, y=-0.35), key(2.3, z=1.14, x=-0.5, y=-0.4), key(3, "out", z=1.04, x=0.3, y=-0.2),
               key(3.48, "out", z=1.2, x=0.1, y=-0.45), key(4.6, z=1.1, x=0, y=-0.3), key(7, z=1.08, x=0.1, y=-0.3)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_halle_bg.jpg", "z": -100},
        {"id": "beam0", "sprite": "task_eject_strahl.png", "z": -60, "x": -4.05, "y": 0.6, "pivot": [0.5, 1], "rot": 14, "tint": "#a8c6ff", "flicker": {"amp": 0.08, "f": 0.4}, "s": 4,
         "keys": [key(0, a=0.31), key(2.4, a=0.31), key(2.7, a=0.093), key(3.05, a=0.31)]},
        {"id": "beam1", "sprite": "task_eject_strahl.png", "z": -60, "x": -1.35, "y": 0.6, "pivot": [0.5, 1], "rot": 14, "tint": "#a8c6ff", "flicker": {"amp": 0.08, "f": 0.5}, "s": 4,
         "keys": [key(0, a=0.31), key(2.4, a=0.31), key(2.7, a=0.093), key(3.05, a=0.31)]},
        {"id": "beam2", "sprite": "task_eject_strahl.png", "z": -60, "x": 1.35, "y": 0.6, "pivot": [0.5, 1], "rot": 14, "tint": "#a8c6ff", "flicker": {"amp": 0.08, "f": 0.6}, "s": 4,
         "keys": [key(0, a=0.31), key(2.4, a=0.31), key(2.7, a=0.093), key(3.05, a=0.31)]},
        {"id": "beam3", "sprite": "task_eject_strahl.png", "z": -60, "x": 4.05, "y": 0.6, "pivot": [0.5, 1], "rot": 14, "tint": "#a8c6ff", "flicker": {"amp": 0.08, "f": 0.7}, "s": 4,
         "keys": [key(0, a=0.31), key(2.4, a=0.31), key(2.7, a=0.093), key(3.05, a=0.31)]},
        {"id": "shadow", "sprite": "task_eject_rex_kopf.png", "z": -55, "y": 1, "s": 2, "tint": "#000000", "pivot": [0.87033, 0.21307],
         "keys": [key(0, "hold", x=9, a=0), key(2.35, "hold", x=9, a=0), key(2.5, a=0.5), key(3, "lin", x=-5), key(2.85, a=0.5), key(3, a=0)]},
        {"id": "rex", "wobble": [{"p": "y", "amp": 0.03, "f": 12, "t0": 3.3, "t1": 3.95}],
         "keys": [key(0, "hold", x=10.5, y=-0.2, s=1), key(2.95, "hold", x=10.5), key(3.28, "out", x=2.15), key(3.38, "hold", x=2.15),
                  key(3.48, "in", x=1.62), key(3.62, "out", x=1.8), key(3.95, "hold", x=1.8), key(4.8, "in", x=11)]},
        {"id": "neck", "z": 6, "sprite": "task_eject_rex_hals.png", "pivot": [0.03987, 1.01675], "s": 1.42955, "x": 0.8949, "y": 0.7415, "parent": "rex",
         "keys": [key(0, rot=0), key(2.95, "hold", rot=-4), key(3.3, "out", rot=3), key(3.5, "in", rot=-3), key(3.75, rot=0), key(4.8, rot=3)]},
        {"id": "jaw", "z": 7, "sprite": "task_eject_rex_kiefer.png", "pivot": [0.89729, 0.9134], "s": 1.08642, "x": 0.593, "y": -0.0998, "parent": "rex",
         "keys": [key(0, rot=-7), key(2.95, "hold", rot=-7), key(3.22, "out", rot=17), key(3.38, "hold", rot=18), key(3.48, "in", rot=-3),
                  key(3.58, "out", rot=1), key(3.7, rot=-8), key(3.82, rot=-3), key(3.94, rot=-9), key(4.8, rot=-10)]},
        {"id": "skull", "parent": "rex", "x": 0.593, "y": -0.0998,
         "keys": [key(0, rot=0), key(2.95, "hold", rot=0), key(3.22, "out", rot=-7), key(3.38, "hold", rot=-8), key(3.48, "in", rot=5),
                  key(3.62, "out", rot=-1), key(3.74, rot=2.5), key(3.88, rot=0), key(4.8, rot=-3)]},
        {"id": "head", "z": 8, "sprite": "task_eject_rex_kopf.png", "pivot": [0.87033, 0.21307], "s": 1.04155, "x": 0, "y": 0, "parent": "skull"},
        {"id": "eye", "sprite": "task_eject_glow_s.png", "parent": "skull", "z": 9, "x": -0.997, "y": 1.081, "s": 0.9883, "tint": "#ff4a2a", "flicker": {"amp": 0.3, "f": 6},
         "keys": [key(0, "hold", a=0), key(2.9, "hold", a=0), key(3.1, a=0.9), key(3.9, a=0.9), key(4.5, a=0.4)]},
        {"id": "torch", "sprite": "task_eject_lampe.png", "parent": "player", "z": 2, "x": 0.34, "y": -0.14, "s": 1.25455, "pivot": [0.39855, 0.5],
         "keys": [key(0, "hold", a=1), key(3.48, "hold", a=0)]},
        {"id": "cone", "sprite": "task_eject_kegel.png", "parent": "player", "z": 1, "x": 0.56, "y": -0.1, "pivot": [0, 0.5], "s": 3.6, "tint": "#fff4d0", "flicker": {"amp": 0.7, "f": 9, "t0": 2.4, "t1": 3.45},
         "keys": [key(0, "hold", a=0.62), key(3.48, "hold", a=0)]},
        {"id": "dropTorch", "sprite": "task_eject_lampe.png", "z": 3, "s": 1.25455, "pivot": [0.39855, 0.5],
         "keys": [key(0, "hold", a=0, x=-0.2, y=-0.75, rot=40), key(3.48, "hold", a=1, x=-0.2, y=-0.75, rot=40),
                  key(3.9, "in", x=-0.35, y=-1.12, rot=250), key(4.1, "out", x=-0.25, y=-1.05, rot=300), key(4.3, "in", x=-0.15, y=-1.12, rot=330),
                  key(5.2, "out", x=0.55, rot=540)]},
        {"id": "dropCone", "sprite": "task_eject_kegel.png", "parent": "dropTorch", "z": 2, "x": 0.263, "y": 0, "pivot": [0, 0.5], "s": 3.826, "tint": "#fff4d0", "flicker": {"amp": 0.9, "f": 10, "t0": 4.6, "t1": 5.8},
         "keys": [key(0, "hold", a=0), key(3.48, "hold", a=0.62), key(5.8, "hold", a=0.62), key(5.9, "hold", a=0)]},
        {"id": "pshadow", "sprite": "task_eject_glow_s.png", "parent": "player", "z": -1, "x": 0, "y": -0.5, "sx": 1.1, "sy": 0.22, "tint": "#000000", "a": 0.55, "s": 1.7969},
        {"id": "post0", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": -7.1, "y": -3.62, "depth": 1.3},
        {"id": "rope0", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": -5.68, "y": -2.27, "depth": 1.3},
        {"id": "post1", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": -4.26, "y": -3.62, "depth": 1.3},
        {"id": "rope1", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": -2.84, "y": -2.27, "depth": 1.3},
        {"id": "post2", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": -1.42, "y": -3.62, "depth": 1.3},
        {"id": "rope2", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": 0, "y": -2.27, "depth": 1.3},
        {"id": "post3", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": 1.42, "y": -3.62, "depth": 1.3},
        {"id": "rope3", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": 2.84, "y": -2.27, "depth": 1.3},
        {"id": "post4", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": 4.26, "y": -3.62, "depth": 1.3},
        {"id": "rope4", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": 5.68, "y": -2.27, "depth": 1.3},
        {"id": "post5", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": 7.1, "y": -3.62, "depth": 1.3},
    ],
    "player": {"hide": 3.48, "wobble": [{"p": "y", "amp": 0.05, "f": 2.2, "t0": 0, "t1": 2.2}, {"p": "x", "amp": 0.03, "f": 14, "t0": 2.5, "t1": 3.45}],
               "keys": [key(0, "lin", x=-7, y=-0.7, s=1, sx=1, sy=1, flip=1), key(2.2, "out", x=-0.5), key(2.55, "hold", flip=-1),
                        key(3.1, "hold", flip=1), key(3.1, sx=1, sy=1), key(3.2, "out", sx=1.12, sy=0.88), key(3.35, sx=0.95, sy=1.06)]},
    "emitters": [
        em("task_eject_mote.png", -58, t0=0, t1=7, rate=10, area=[-5, -1.2, 5, 0.8], vel=[-0.05, -0.08, 0.08, 0.05], life=[3, 5], size=[0.04, 0.09], tint="#cfe0ff", a=0.6),
        em("task_eject_brocken.png", -30, t0=2.45, t1=3.4, rate=16, area=[-5, 3.5, 5, 3.6], vel=[-0.3, -1, 0.3, -0.4], acc=[0, -9], life=[0.8, 1.2], size=[0.08, 0.18], spin=[-300, 300], tint="#ffffff", a=1),
        em("task_eject_cloud.png", -30, t0=2.45, t1=3.4, rate=6, area=[-5, 3.2, 5, 3.4], vel=[-0.1, -0.5, 0.1, -0.2], life=[1, 1.6], size=[0.3, 0.6], grow=0.5, tint="#7a7680", a=0.3),
        burst("task_eject_cloud.png", 10, 3.48, 16, area=[-1, -1.2, 0.6, -0.4], vel=[-1.5, -0.2, 1, 1], drag=2, life=[0.8, 1.4], size=[0.3, 0.7], grow=0.6, tint="#d8d0bc", a=0.5),
        em("task_eject_mote.png", 11, t0=3.48, t1=3.62, rate=120, area=[-0.9, -1.1, 0.7, -0.3], vel=[-2.2, 0.2, 1.8, 2.4], acc=[0, -5], life=[0.4, 0.8], size=[0.05, 0.11], tint="#fff2d8", a=0.9),
        burst("task_eject_brocken.png", 12, 3.48, 9, area=[-0.8, -1, 0.6, -0.4], vel=[-2, 0.8, 1.6, 2.8], acc=[0, -9], life=[0.7, 1], size=[0.06, 0.12], spin=[-500, 500], tint="#fff4dc", a=1),
    ],
    "events": [ev(2.4, sound="growl", vol=0.6), ev(2.4, shake=[0.9, 0.025]), ev(2.95, sound="roar", vol=0.9), ev(3, shake=[0.5, 0.07]),
               ev(3.48, sound="slam", vol=0.9), ev(3.48, shake=[0.35, 0.12]), ev(4.1, sound="click", vol=0.4), ev(4.3, sound="click", vol=0.25),
               ev(5.9, sound="click", vol=0.3)],
})

# ============================================================================ Museum: Hinausgeworfen
# Regennacht vor dem Museum. Zwei Waechter tragen den Spieler heraus, holen aus und werfen ihn im
# hohen Bogen in die Pfuetze (Stauchen beim Aufprall, Tropfen, Ringe). Sie klopfen sich die Haende ab,
# gehen hinein, die Tuer knallt, das warme Licht ist weg. Ein Blitz, Donner, ein letztes Zucken.
SCENES.append({
    "id": "thrown", "map": "museum", "title": "Hinausgeworfen", "length": 7.4, "text": [1.6, 2.6], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.14, x=-1.2, y=-0.3), key(1.3, z=1.14, x=-1.1, y=-0.35), key(2.4, z=1.1, x=0.1, y=-0.5),
               key(2.6, "out", z=1.16, x=0.3, y=-0.6), key(4.3, z=1.08, x=-0.5, y=-0.4), key(7.4, z=1.1, x=0, y=-0.45)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_nacht_bg.jpg", "z": -100},
        {"id": "spill", "sprite": "task_eject_glow_s.png", "z": -33, "x": -3.1, "y": -1.95, "sx": 4.6, "sy": 1.9, "tint": "#ffb050", "s": 1.7969,
         "keys": [key(0, a=0.5), key(3.95, "hold", a=0.5), key(4.2, "in", a=0)]},
        {"id": "lampGlow", "sprite": "task_eject_glow_s.png", "z": -50, "x": 4.1, "y": 1.78, "s": 5.75, "tint": "#ffd9a0", "a": 0.34, "flicker": {"amp": 0.2, "f": 5}},
        {"id": "door", "z": -30, "sprite": "task_eject_museumstuer.png", "pivot": [0.02765, 0.01092], "s": 1.085, "x": -3.9, "y": -1.12,
         "keys": [key(0, "hold", sx=0.1, sy=1.04), key(3.8, "hold", sx=0.1, sy=1.04), key(3.95, "out", sx=0.07, sy=1.05),
                  key(4.2, "in", sx=1.04, sy=1), key(4.28, "out", sx=0.965), key(4.38, sx=1)]},
        {"id": "flur", "sprite": "task_eject_glow_s.png", "z": -32, "sx": 2.6, "sy": 3.4, "tint": "#ffc468", "x": -3.33, "y": -0.1, "s": 1.7969,
         "keys": [key(0, a=0.3), key(3.95, "hold", a=0.3), key(4.2, "in", a=0)]},
        {"id": "teich", "sprite": "task_eject_glow_s.png", "z": -31, "sx": 2.2, "sy": 0.55, "tint": "#ffb050", "x": -3.33, "y": -2.62, "s": 1.7969,
         "keys": [key(0, a=0.34), key(3.95, "hold", a=0.34), key(4.2, "in", a=0)]},
        {"id": "guard1", "z": -2, "s": 0.84,
         "keys": [key(0, "hold", x=-3.95, a=1), key(0, "hold", rot=0), key(0, y=-1.13), key(0.2, "hold", x=-3.95), key(0.2, "in", y=-1.13),
                  key(0.315, "out", y=-1.08), key(0.43, "in", y=-1.13), key(0.545, "out", y=-1.08), key(0.66, "in", y=-1.13),
                  key(0.775, "out", y=-1.08), key(0.89, "in", y=-1.13), key(0.9, x=-3.82), key(0.9, "hold", rot=0), key(1.2, "out", x=-4.02, rot=5),
                  key(1.45, "out", x=-3.66, rot=-9), key(1.75, x=-3.82, rot=0), key(2.45, sy=1), key(2.52, "out", sy=0.965), key(2.59, sy=1),
                  key(2.61, sy=1), key(2.68, "out", sy=0.965), key(2.75, sy=1), key(2.77, sy=1), key(2.84, "out", sy=0.965), key(2.91, sy=1),
                  key(2.95, x=-3.82), key(2.95, y=-1.13), key(3.12, "out", y=-1.08), key(3.29, "in", y=-1.13), key(3.45, "out", y=-1.08),
                  key(3.5, "hold", a=1), key(3.62, "in", x=-3.45), key(3.62, "in", y=-1.13), key(3.72, a=0)]},
        {"id": "guard1k_a", "z": -2, "sprite": "task_eject_waechter_k_a.png", "pivot": [0.54941, 0.02134], "s": 1.78169, "x": 0, "y": 0, "parent": "guard1",
         "keys": [key(0, "hold", a=0), key(0.2, "hold", a=1), key(0.43, "hold", a=0), key(0.66, "hold", a=1), key(0.89, "hold", a=0),
                  key(2.95, "hold", a=1), key(3.12, "hold", a=0), key(3.29, "hold", a=1), key(3.45, "hold", a=0)]},
        {"id": "guard1k_wurf", "z": -2, "sprite": "task_eject_waechter_k_wurf.png", "pivot": [0.5073, 0.02134], "s": 1.79085, "x": 0, "y": 0, "parent": "guard1",
         "keys": [key(0, "hold", a=0), key(1.02, "hold", a=1), key(1.86, "hold", a=0), key(2.45, "hold", a=1), key(2.53, "hold", a=0),
                  key(2.61, "hold", a=1), key(2.69, "hold", a=0), key(2.77, "hold", a=1), key(2.85, "hold", a=0)]},
        {"id": "guard1k_steh", "z": -2, "sprite": "task_eject_waechter_k_steh.png", "pivot": [0.54941, 0.02134], "s": 1.78169, "x": 0, "y": 0, "parent": "guard1",
         "keys": [key(0, "hold", a=1), key(0.2, "hold", a=0), key(0.43, "hold", a=1), key(0.66, "hold", a=0), key(0.89, "hold", a=1),
                  key(1.02, "hold", a=0), key(1.86, "hold", a=1), key(2.45, "hold", a=0), key(2.53, "hold", a=1), key(2.61, "hold", a=0),
                  key(2.69, "hold", a=1), key(2.77, "hold", a=0), key(2.85, "hold", a=1), key(2.95, "hold", a=0), key(3.12, "hold", a=1),
                  key(3.29, "hold", a=0), key(3.45, "hold", a=1)]},
        {"id": "guard2", "z": 2, "s": 0.84,
         "keys": [key(0, "hold", x=-2.8, a=1), key(0, "hold", rot=0), key(0, y=-1.22), key(0.2, "hold", x=-2.8), key(0.2, "in", y=-1.22),
                  key(0.315, "out", y=-1.17), key(0.43, "in", y=-1.22), key(0.545, "out", y=-1.17), key(0.66, "in", y=-1.22),
                  key(0.775, "out", y=-1.17), key(0.89, "in", y=-1.22), key(0.9, x=-2.42), key(0.9, "hold", rot=0), key(1.2, "out", x=-2.62, rot=5),
                  key(1.45, "out", x=-2.22, rot=-9), key(1.75, x=-2.42, rot=0), key(2.52, sy=1), key(2.59, "out", sy=0.965), key(2.66, sy=1),
                  key(2.68, sy=1), key(2.75, "out", sy=0.965), key(2.82, sy=1), key(2.84, sy=1), key(2.91, "out", sy=0.965), key(2.98, sy=1),
                  key(3.02, x=-2.42), key(3.02, y=-1.22), key(3.19, "out", y=-1.17), key(3.36, "in", y=-1.22), key(3.52, "out", y=-1.17),
                  key(3.57, "hold", a=1), key(3.69, "in", x=-3.25), key(3.69, "in", y=-1.22), key(3.79, a=0)]},
        {"id": "guard2k_a", "z": 2, "sprite": "task_eject_waechter_k_a.png", "pivot": [0.54941, 0.02134], "s": 1.78169, "x": 0, "y": 0, "parent": "guard2", "sx": -1,
         "keys": [key(0, "hold", a=0), key(0.2, "hold", a=1), key(0.43, "hold", a=0), key(0.66, "hold", a=1), key(0.89, "hold", a=0),
                  key(3.02, "hold", a=1), key(3.19, "hold", a=0), key(3.36, "hold", a=1), key(3.52, "hold", a=0)]},
        {"id": "guard2k_wurf", "z": 2, "sprite": "task_eject_waechter_k_wurf.png", "pivot": [0.5073, 0.02134], "s": 1.79085, "x": 0, "y": 0, "parent": "guard2", "sx": -1,
         "keys": [key(0, "hold", a=0), key(1.02, "hold", a=1), key(1.86, "hold", a=0), key(2.52, "hold", a=1), key(2.6, "hold", a=0),
                  key(2.68, "hold", a=1), key(2.76, "hold", a=0), key(2.84, "hold", a=1), key(2.92, "hold", a=0)]},
        {"id": "guard2k_steh", "z": 2, "sprite": "task_eject_waechter_k_steh.png", "pivot": [0.54941, 0.02134], "s": 1.78169, "x": 0, "y": 0, "parent": "guard2", "sx": -1,
         "keys": [key(0, "hold", a=1), key(0.2, "hold", a=0), key(0.43, "hold", a=1), key(0.66, "hold", a=0), key(0.89, "hold", a=1),
                  key(1.02, "hold", a=0), key(1.86, "hold", a=1), key(2.52, "hold", a=0), key(2.6, "hold", a=1), key(2.68, "hold", a=0),
                  key(2.76, "hold", a=1), key(2.84, "hold", a=0), key(2.92, "hold", a=1), key(3.02, "hold", a=0), key(3.19, "hold", a=1),
                  key(3.36, "hold", a=0), key(3.52, "hold", a=1)]},
        {"id": "pfuetzschatten", "sprite": "task_eject_glow_s.png", "z": -10, "sx": 1.2, "sy": 0.22, "tint": "#0c0518", "x": 1.2, "y": -2.62, "a": 0, "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(2.2, a=0), key(2.5, a=0.5)]},
    ],
    "player": {"keys": [key(0, "lin", x=-3.38, y=-0.42, rot=0, s=0.8, sx=1, sy=1, flip=1), key(0.9, x=-3.12, y=-0.28, rot=8),
                        key(1.2, "out", x=-3.34, y=-0.1, rot=25, sx=0.94, sy=1.06), key(1.45, "in", x=-2.7, y=0.25, rot=-40, sx=0.85, sy=1.15),
                        key(2.45, "lin", x=0.95, y=-1.95, rot=-630, sx=0.9, sy=1.1, arc=2), key(2.55, "out", x=1.05, y=-2.2, sx=1.35, sy=0.7),
                        key(2.76, "out", x=1.2, y=-2.12, sx=0.94, sy=1.07), key(2.94, x=1.25, y=-2.25, sx=1.04, sy=0.96), key(3.1, sx=1, sy=1),
                        key(6, "hold", rot=-630), key(6.1, "out", rot=-615), key(6.25, "in", rot=-630)]},
    "emitters": [
        em("task_eject_regen.png", 30, t0=0, t1=7.4, rate=62, area=[-7, 3.8, 8, 4.2], vel=[-1.6, -11.5, -1.2, -10], life=[0.6, 0.75], size=[0.62, 0.95], tint="#cfe0ff", a=0.5, stretch=True, fade=[0.05, 0.1]),
        em("task_eject_regen.png", -60, t0=0, t1=7.4, rate=60, area=[-7, 3.8, 8, 4.2], vel=[-1.6, -11.5, -1.2, -10], life=[0.6, 0.75], size=[0.34, 0.5], tint="#cfe0ff", a=0.3, stretch=True, fade=[0.05, 0.1]),
        em("task_eject_ring.png", -20, t0=0, t1=7.4, rate=7, area=[-1.2, -2.9, 3.9, -2.45], life=[0.7, 1.1], size=[0.1, 0.18], grow=1.8, tint="#a9c4f4", a=0.7),
        em("task_eject_ring.png", -20, t0=0, t1=7.4, rate=3, area=[-5.2, -2.95, -1.6, -2.75], life=[0.7, 1], size=[0.08, 0.14], grow=1.6, tint="#e8c8a0", a=0.5),
        em("task_eject_droplet.png", -19, t0=0, t1=7.4, rate=12, area=[-5, -2.95, 5, -2.4], vel=[-0.4, 0.7, 0.4, 1.3], acc=[0, -9], life=[0.14, 0.24], size=[0.03, 0.055], tint="#dbe8ff", a=0.7),
        burst("task_eject_droplet.png", 20, 2.5, 34, area=[0.6, -2.55, 1.4, -2.35], vel=[-3, 1.6, 3, 4.8], acc=[0, -12], life=[0.5, 0.95], size=[0.05, 0.15], tint="#dcebff", a=0.95, stretch=True),
        burst("task_eject_ring.png", -19, 2.5, 2, area=[0.95, -2.66, 1.2, -2.6], life=[0.8, 1.5], size=[0.42, 0.62], grow=2.2, tint="#dcebff", a=0.8),
        burst("task_eject_cloud.png", 19, 2.5, 5, area=[0.6, -2.5, 1.4, -2.35], vel=[-0.6, 0.2, 0.6, 0.8], drag=2, life=[0.5, 0.9], size=[0.25, 0.5], grow=0.8, tint="#c4d8ff", a=0.35),
    ],
    "events": [ev(0.2, sound="rush", vol=0.35), ev(1.45, sound="whoosh", vol=0.8), ev(2.5, sound="splash", vol=0.9), ev(2.5, shake=[0.2, 0.05]),
               ev(4.2, sound="slam", vol=0.8), ev(4.2, shake=[0.2, 0.04]), ev(5.2, flash=["#dfe8ff", 0.55, 0.45]),
               ev(5.45, flash=["#dfe8ff", 0.3, 0.25]), ev(5.7, sound="thunder", vol=0.7)],
})

# ============================================================================ Wald: Wildwasser
# Nacht am Fluss, Mondspiegelung, Gluehwuermchen. Der Spieler paddelt, die Stroemung wird schneller,
# das Paddel fliegt davon. Das Kanu kippt an der Kante, haengt einen Moment - der Spieler hebt vom
# Sitz ab - und stuerzt in die Tiefe. Gischtexplosion, Nebel, das Paddel treibt hinterher.
SCENES.append({
    "id": "rapids", "map": "wald", "title": "Wildwasser", "length": 7.2, "text": [1.4, 2.6], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.1, x=-0.8, y=-0.2), key(3, z=1.12, x=0.6, y=-0.3), key(4.1, z=1.2, x=1.2, y=-0.5),
               key(4.6, "out", z=1.14, x=1.15, y=-0.6), key(5.2, z=1.1, x=1, y=-0.55), key(7.2, z=1.08, x=0.7, y=-0.4)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_river_bg.jpg", "z": -100},
        {"id": "glitter0", "sprite": "task_eject_river_glitter.png", "z": -60, "x": 0.95, "y": -0.52, "s": 1.66667, "flip": 1, "a": 0.3, "wobble": [{"p": "a", "amp": 0.28, "f": 0.62, "ph": 0}, {"p": "x", "amp": 0.05, "f": 0.372, "ph": 0}]},
        {"id": "glitter1", "sprite": "task_eject_river_glitter.png", "z": -59, "x": 0.97, "y": -0.52, "s": 1.66667, "flip": -1, "a": 0.3, "wobble": [{"p": "a", "amp": 0.28, "f": 0.83, "ph": 2.4}, {"p": "x", "amp": 0.05, "f": 0.498, "ph": 2.4}]},
        {"id": "mist0", "sprite": "task_eject_mist.png", "z": -50, "x": -3.6, "y": 0.05, "s": 1.3, "a": 0.3, "tint": "#a8d8f0", "wobble": [{"p": "x", "amp": 0.4, "f": 0.06, "ph": 0}]},
        {"id": "boat", "wobble": [{"p": "y", "amp": 0.05, "f": 1.5, "t0": 0, "t1": 3.8}, {"p": "rot", "amp": 3, "f": 1.15, "t0": 0, "t1": 3.8}],
         "keys": [key(0, "lin", x=-7, y=-0.55, rot=0), key(2.2, "lin", x=-2.6), key(3.7, "in", x=2.3, y=-0.55, rot=0),
                  key(4.05, "out", x=3.25, rot=-12), key(4.35, x=3.35, y=-0.55, rot=-24), key(5.05, "in", x=4.3, y=-4.6, rot=-75)]},
        {"id": "canoeBack", "sprite": "task_eject_canoe_back.png", "parent": "boat", "z": -3, "pivot": [0.5, 0.39865], "s": 1.4821},
        {"id": "paddle", "sprite": "task_eject_paddle.png", "parent": "boat", "z": 5, "x": 0.45, "y": 0.35, "pivot": [0.24982, 0.4898], "s": 0.8, "rot": -120, "wobble": [{"p": "rot", "amp": 25, "f": 0.6, "t0": 0, "t1": 3.2}],
         "keys": [key(0, "hold", a=1), key(3.2, "hold", a=0)]},
        {"id": "canoe", "sprite": "task_eject_canoe.png", "parent": "boat", "z": 6, "s": 0.92, "pivot": [0.5, 0.40237]},
        {"id": "flyPaddle", "sprite": "task_eject_paddle.png", "z": 5, "s": 0.8, "pivot": [0.24982, 0.4898],
         "keys": [key(0, "hold", a=0, x=0.03, y=-0.2, rot=-120), key(3.2, "hold", a=1, x=0.03, y=-0.2, rot=-120),
                  key(3.6, "out", x=1.6, y=1.2, rot=200), key(4.1, "in", x=2.6, y=-0.5, rot=520), key(6.4, "lin", x=3.6, y=-0.8, rot=545),
                  key(6.5, "hold", a=0)]},
        {"id": "canoeShadow", "sprite": "task_eject_glow.png", "z": -7, "sx": 2.5, "sy": 0.26, "tint": "#030b14",
         "keys": [key(0, "lin", x=-7, y=-0.86, a=0.941), key(2.2, "lin", x=-2.6), key(3.7, "in", x=2.3, a=0.941), key(4, x=3.1, a=0)]},
        {"id": "mist1", "sprite": "task_eject_mist.png", "z": -50, "x": 0.2, "y": 0.12, "s": 1.2, "a": 0.26, "tint": "#a8d8f0", "wobble": [{"p": "x", "amp": 0.4, "f": 0.08, "ph": 1}]},
        {"id": "reedsL", "sprite": "task_eject_river_reeds.png", "z": 40, "x": -5.65, "y": -3.05, "pivot": [0.5, 0.06], "s": 1.63636, "depth": 1.3, "wobble": [{"p": "rot", "amp": 1.1, "f": 0.24}]},
    ],
    "player": {"parent": "boat", "hide": 5.05, "wobble": [{"p": "rot", "amp": 5, "f": 0.6, "t0": 0, "t1": 3.2}],
               "keys": [key(0, "lin", x=0.1, y=0.42, rot=0, s=0.62, sx=1, sy=1, flip=1), key(3.3, sx=1, sy=1), key(3.45, "out", sx=1.12, sy=0.9),
                        key(3.6, sx=1, sy=1), key(4.05, y=0.45, rot=0), key(4.35, "out", y=0.95, rot=25, sx=0.9, sy=1.12),
                        key(4.7, "in", y=0.6, rot=40)]},
    "emitters": [
        em("task_eject_streak.png", -30, t0=0, t1=7.2, rate=16, area=[-6.5, -0.85, 1.2, 0], vel=[1, 0, 1.7, 0], life=[1, 1.6], size=[0.18, 0.34], tint="#a8d4ee", a=0.34, stretch=True),
        em("task_eject_streak.png", -29, t0=0, t1=7.2, rate=13, area=[2.1, -1.75, 2.9, -1.35], vel=[0.1, -1.6, 0.3, -1], acc=[0, -3.2], life=[0.45, 0.85], size=[0.2, 0.42], tint="#e4f6ff", a=0.24, stretch=True),
        em("task_eject_streak.png", -29, t0=0, t1=7.2, rate=13, area=[2.8, -1.45, 3.6, -0.95], vel=[0.1, -1.5, 0.3, -0.9], acc=[0, -3.2], life=[0.45, 0.85], size=[0.2, 0.42], tint="#e4f6ff", a=0.24, stretch=True),
        em("task_eject_streak.png", -29, t0=0, t1=7.2, rate=11, area=[3.6, -0.95, 4.7, -0.45], vel=[0.05, -1.3, 0.2, -0.8], acc=[0, -3.2], life=[0.45, 0.85], size=[0.2, 0.42], tint="#e4f6ff", a=0.24, stretch=True),
        em("task_eject_puff.png", 21, t0=0, t1=7.2, rate=6.5, area=[2.7, -2.95, 4.6, -2.45], vel=[-0.1, 0.35, 0.4, 0.95], drag=0.5, life=[1.5, 2.5], size=[0.7, 1.3], grow=0.3, tint="#cfe6f2", a=0.26),
        em("task_eject_streak.png", -30, t0=2.5, t1=7.2, rate=25, area=[0, -0.95, 2, -0.1], vel=[3, 0, 4.2, 0], life=[0.3, 0.5], size=[0.25, 0.45], tint="#cfe6f6", a=0.5, stretch=True),
        em("task_eject_leuchtkaefer.png", -20, t0=0, t1=7.2, rate=3, area=[-6, -0.2, 3, 1.3], vel=[-0.2, -0.1, 0.2, 0.15], life=[2, 4], size=[0.15, 0.25], a=1),
        burst("task_eject_droplet.png", 7, 4.1, 12, area=[2.5, -0.55, 2.7, -0.45], vel=[-1, 1, 1, 3], life=[0.4, 0.7], size=[0.05, 0.1], a=0.9, acc=[0, -9], tint="#e8f6ff", stretch=True),
        burst("task_eject_puff.png", 22, 5, 29, area=[3.4, -2.9, 5, -2.5], vel=[-1.2, 1.2, 1.2, 4.4], drag=1.2, life=[1.2, 2.2], size=[0.6, 1.4], grow=0.6, tint="#e8f0f6", a=0.6),
        burst("task_eject_droplet.png", 23, 5, 29, area=[3.6, -2.8, 4.8, -2.5], vel=[-2, 3, 2, 7.5], life=[0.6, 1.1], size=[0.05, 0.12], a=0.9, acc=[0, -9], tint="#e8f6ff", stretch=True),
    ],
    "events": [ev(0, sound="rush", vol=0.45), ev(2.6, sound="rush", vol=0.5), ev(3.2, sound="whoosh", vol=0.5), ev(4.1, sound="splash", vol=0.5),
               ev(4.35, sound="creak", vol=0.5), ev(4.45, sound="whoosh", vol=0.7), ev(5, sound="splash", vol=1), ev(5, shake=[0.5, 0.1])],
})

# ============================================================================ Wald: In den Wald gezerrt
# Dunkler Wald, Nebelschwaden, Gluehwuermchen. Der Spieler mit Laterne auf dem Pfad. Ein Zweig knackt,
# die Gluehwuermchen fliehen, Augen oeffnen sich eins nach dem anderen, die Laterne flackert, Knurren.
# Ruck: der Spieler wird ins Gebuesch gerissen, Blaetter explodieren, die Laterne faellt und erlischt.
SCENES.append({
    "id": "dragged", "map": "wald", "title": "In den Wald gezerrt", "length": 7.2, "text": [1.2, 2.6], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.12, x=-1.05, y=-0.5), key(2.3, z=1.14, x=-0.8, y=-0.5), key(3.9, z=1.24, x=-0.6, y=-0.55),
               key(4.2, "out", z=1.14, x=0.9, y=-0.5), key(7.2, z=1.1, x=0.6, y=-0.4)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_forest_bg.jpg", "z": -100},
        {"id": "light", "sprite": "task_eject_forest_light.png", "z": -90, "x": -1, "y": -1.5, "s": 1.21951, "flicker": {"amp": 0.18, "f": 6},
         "keys": [key(0, "hold", a=0), key(0.9, "hold", a=0), key(2.25, "in", a=1), key(2.6, "hold", a=1), key(2.62, "hold", a=0.3),
                  key(2.7, "hold", a=1), key(2.92, "hold", a=0.3), key(2.97, "hold", a=1), key(3.16, "hold", a=0.3), key(3.28, "hold", a=1),
                  key(3.44, "hold", a=0.3), key(3.49, "hold", a=1), key(3.62, "hold", a=0.3), key(3.74, "hold", a=1), key(4.25, a=0.72),
                  key(4.4, "hold", a=0.72), key(4.46, "hold", a=0.22), key(4.52, "hold", a=0.72), key(4.78, "hold", a=0.22), key(4.9, "hold", a=0.72),
                  key(5.1, "hold", a=0.22), key(5.16, "hold", a=0.72), key(5.38, "hold", a=0.72), key(5.5, a=0)]},
        {"id": "mist0", "sprite": "task_eject_mist.png", "z": -40, "x": -3.2, "y": -1.05, "s": 1.5, "a": 0.3, "depth": 0.92, "wobble": [{"p": "x", "amp": 0.45, "f": 0.07, "ph": 0}]},
        {"id": "mist1", "sprite": "task_eject_mist.png", "z": -40, "x": 1.6, "y": -0.85, "s": 1.6, "a": 0.34, "depth": 0.92, "wobble": [{"p": "x", "amp": 0.45, "f": 0.09, "ph": 1}]},
        {"id": "mist2", "sprite": "task_eject_mist.png", "z": -40, "x": 4.2, "y": -1.1, "s": 1.5, "a": 0.3, "depth": 0.92, "wobble": [{"p": "x", "amp": 0.45, "f": 0.11, "ph": 2}]},
        {"id": "eye0", "sprite": "task_eject_eyes.png", "z": -30, "x": 2.15, "y": 0.42, "s": 0.95, "wobble": [{"p": "y", "amp": 0.018, "f": 0.6, "ph": 0}],
         "keys": [key(0, "hold", a=0, sy=0.1), key(2.6, "hold", a=0, sy=0.1), key(2.65, "lin", a=1), key(2.82, "back", sy=1), key(3.5, "hold", sy=1),
                  key(3.56, "in", sy=0.08), key(3.66, "out", sy=1), key(3.72, "hold", sy=1), key(3.8, "out", sy=1.25), key(4.05, sy=1),
                  key(5.3, "hold", a=1, sy=1), key(5.4, "in", sy=0.08), key(5.44, "lin", a=0)]},
        {"id": "eye1", "sprite": "task_eject_eyes.png", "z": -30, "x": 3.55, "y": 0.92, "s": 0.8, "wobble": [{"p": "y", "amp": 0.018, "f": 0.73, "ph": 1}],
         "keys": [key(0, "hold", a=0, sy=0.1), key(2.85, "hold", a=0, sy=0.1), key(2.9, "lin", a=1), key(3.07, "back", sy=1), key(3.85, "hold", sy=1),
                  key(3.91, "in", sy=0.08), key(4.01, "out", sy=1), key(3.72, "hold", sy=1), key(3.8, "out", sy=1.25), key(4.05, sy=1),
                  key(5.15, "hold", a=1, sy=1), key(5.25, "in", sy=0.08), key(5.29, "lin", a=0)]},
        {"id": "eye2", "sprite": "task_eject_eyes.png", "z": -30, "x": 5.05, "y": 0.62, "s": 1, "wobble": [{"p": "y", "amp": 0.018, "f": 0.86, "ph": 2}],
         "keys": [key(0, "hold", a=0, sy=0.1), key(3.05, "hold", a=0, sy=0.1), key(3.1, "lin", a=1), key(3.27, "back", sy=1), key(4.15, "hold", sy=1),
                  key(4.21, "in", sy=0.08), key(4.31, "out", sy=1), key(3.72, "hold", sy=1), key(3.8, "out", sy=1.25), key(4.05, sy=1),
                  key(5, "hold", a=1, sy=1), key(5.1, "in", sy=0.08), key(5.14, "lin", a=0)]},
        {"id": "eye3", "sprite": "task_eject_eyes.png", "z": -30, "x": 1.25, "y": 0.95, "s": 0.62, "wobble": [{"p": "y", "amp": 0.018, "f": 0.99, "ph": 3}],
         "keys": [key(0, "hold", a=0, sy=0.1), key(3.25, "hold", a=0, sy=0.1), key(3.3, "lin", a=1), key(3.47, "back", sy=1), key(4.45, "hold", sy=1),
                  key(4.51, "in", sy=0.08), key(4.61, "out", sy=1), key(3.72, "hold", sy=1), key(3.8, "out", sy=1.25), key(4.05, sy=1),
                  key(4.85, "hold", a=1, sy=1), key(4.95, "in", sy=0.08), key(4.99, "lin", a=0)]},
        {"id": "eye4", "sprite": "task_eject_eyes.png", "z": -30, "x": 4.35, "y": 1.42, "s": 0.68, "wobble": [{"p": "y", "amp": 0.018, "f": 1.12, "ph": 4}],
         "keys": [key(0, "hold", a=0, sy=0.1), key(3.45, "hold", a=0, sy=0.1), key(3.5, "lin", a=1), key(3.67, "back", sy=1), key(4.75, "hold", sy=1),
                  key(4.81, "in", sy=0.08), key(4.91, "out", sy=1), key(3.72, "hold", sy=1), key(3.8, "out", sy=1.25), key(4.05, sy=1),
                  key(4.7, "hold", a=1, sy=1), key(4.8, "in", sy=0.08), key(4.84, "lin", a=0)]},
        {"id": "bush", "sprite": "task_eject_bushes.png", "z": 20, "x": 3.6, "y": -2.6, "pivot": [0.56364, 0.11842],
         "keys": [key(0, "hold", rot=0, sx=1, sy=1), key(2.92, "hold", rot=0, sx=1), key(3, "out", rot=-1.2), key(3.1, rot=0.9), key(3.2, rot=0),
                  key(3.52, "hold", rot=0, sx=1), key(3.6, "out", rot=1.5, sx=1.015), key(3.72, rot=-1.2, sx=1), key(3.84, rot=0),
                  key(4.1, "hold", rot=0, sx=1, sy=1), key(4.18, "out", rot=3.2, sx=1.05, sy=0.95), key(4.3, rot=-2.6, sx=0.985, sy=1.03),
                  key(4.42, rot=1.7, sx=1.01, sy=0.99), key(4.54, rot=-0.9, sx=1, sy=1), key(4.68, rot=0)]},
        {"id": "arm", "sprite": "task_eject_forest_arm.png", "z": 10, "pivot": [0.22059, 0.53571],
         "keys": [key(0, "hold", x=4.6, y=-1.35, rot=0, a=0, sx=1, sy=1), key(3.55, "hold", x=4.6, y=-1.35, rot=0, a=1),
                  key(3.7, "out", x=1.35, y=-1.18, rot=-4), key(3.8, x=1.55, y=-1.2, rot=-2), key(3.9, "in", x=-1.02, y=-1.38, rot=3, sx=1.06),
                  key(3.95, "out", x=-1, y=-1.42, rot=1, sx=0.97), key(4, "hold", x=-1, y=-1.42, rot=1, sx=1),
                  key(4.22, "in", x=4.6, y=-1.25, rot=-9, sx=1.12), key(4.24, "hold", a=0)]},
        {"id": "lantern", "sprite": "task_eject_lantern.png", "parent": "player", "z": 3, "x": 0.42, "y": -0.15, "s": 0.62, "wobble": [{"p": "rot", "amp": 9, "f": 1.1, "t0": 0, "t1": 2.4}, {"p": "rot", "amp": 5, "f": 9, "t0": 2.9, "t1": 3.9}],
         "keys": [key(0, "hold", a=1), key(3.95, "hold", a=0)]},
        {"id": "lanternGlow", "sprite": "task_eject_glow.png", "parent": "player", "z": -5, "x": 0.42, "y": -0.12, "s": 2.6, "tint": "#ffb860", "flicker": {"amp": 0.18, "f": 9},
         "keys": [key(0, "hold", a=0.55), key(2.62, "hold", a=0.12), key(2.7, "hold", a=0.55), key(2.92, "hold", a=0.12), key(2.97, "hold", a=0.55),
                  key(3.16, "hold", a=0.12), key(3.28, "hold", a=0.55), key(3.44, "hold", a=0.12), key(3.49, "hold", a=0.55),
                  key(3.62, "hold", a=0.12), key(3.74, "hold", a=0.55), key(3.95, "hold", a=0)]},
        {"id": "lanternOff", "sprite": "task_eject_lantern_off.png", "parent": "player", "z": 4, "x": 0.42, "y": -0.15, "s": 0.62, "wobble": [{"p": "rot", "amp": 5, "f": 9, "t0": 2.9, "t1": 3.9}],
         "keys": [key(0, "hold", a=0), key(2.62, "hold", a=1), key(2.7, "hold", a=0), key(2.92, "hold", a=1), key(2.97, "hold", a=0),
                  key(3.16, "hold", a=1), key(3.28, "hold", a=0), key(3.44, "hold", a=1), key(3.49, "hold", a=0), key(3.62, "hold", a=1),
                  key(3.74, "hold", a=0), key(3.95, "hold", a=0)]},
        {"id": "lanternCore", "sprite": "task_eject_glow.png", "parent": "player", "z": 5, "x": 0.42, "y": -0.19, "s": 0.62, "tint": "#ffe0a0", "flicker": {"amp": 0.35, "f": 9},
         "keys": [key(0, "hold", a=0.55), key(2.62, "hold", a=0), key(2.7, "hold", a=0.55), key(2.92, "hold", a=0), key(2.97, "hold", a=0.55),
                  key(3.16, "hold", a=0), key(3.28, "hold", a=0.55), key(3.44, "hold", a=0), key(3.49, "hold", a=0.55), key(3.62, "hold", a=0),
                  key(3.74, "hold", a=0.55), key(3.95, "hold", a=0)]},
        {"id": "dropOff", "sprite": "task_eject_lantern_off.png", "z": 3, "s": 0.62, "tint": "#ffffff",
         "keys": [key(0, "hold", a=0, x=-0.8, y=-1.55, rot=0), key(3.95, "hold", a=1, x=-0.88, y=-1.6, rot=0),
                  key(4.3, "in", x=-0.6, y=-1.97, rot=70), key(4.45, "out", x=-0.45, y=-1.86, rot=85), key(4.6, "in", x=-0.35, y=-1.97, rot=90)]},
        {"id": "dropLantern", "sprite": "task_eject_lantern.png", "z": 3, "s": 0.62, "tint": "#ffffff",
         "keys": [key(0, "hold", a=0, x=-0.8, y=-1.55, rot=0), key(3.95, "hold", a=1, x=-0.88, y=-1.6, rot=0),
                  key(4.3, "in", x=-0.6, y=-1.97, rot=70), key(4.45, "out", x=-0.45, y=-1.86, rot=85), key(4.6, "in", x=-0.35, y=-1.97, rot=90),
                  key(4, "hold", a=1), key(4.46, "hold", a=0), key(4.52, "hold", a=1), key(4.78, "hold", a=0), key(4.9, "hold", a=1),
                  key(5.1, "hold", a=0), key(5.16, "hold", a=1), key(5.38, "hold", a=1), key(5.5, a=0)]},
        {"id": "dropGlow", "sprite": "task_eject_glow.png", "parent": "dropOff", "z": 4, "y": -0.05, "s": 1.9, "tint": "#ffb860", "flicker": {"amp": 0.2, "f": 8},
         "keys": [key(0, "hold", a=0), key(3.95, "hold", a=0.55), key(4.46, "hold", a=0.08), key(4.52, "hold", a=0.55), key(4.78, "hold", a=0.08),
                  key(4.9, "hold", a=0.55), key(5.1, "hold", a=0.08), key(5.16, "hold", a=0.55), key(5.38, "hold", a=0.55), key(5.5, a=0)]},
        {"id": "pshadow", "sprite": "task_eject_glow.png", "parent": "player", "z": -1, "x": -0.04, "y": -0.5, "sx": 1.15, "sy": 0.2, "tint": "#02060a", "a": 0.8},
        {"id": "fernL", "sprite": "task_eject_forest_fern_l.png", "z": 40, "x": -4.75, "y": -2.45, "s": 1.33333, "depth": 1.3, "wobble": [{"p": "rot", "amp": 0.8, "f": 0.22}]},
    ],
    "player": {"hide": 4.22, "wobble": [{"p": "y", "amp": 0.05, "f": 2.2, "t0": 0, "t1": 2.3}, {"p": "rot", "amp": 2.2, "f": 2.2, "t0": 0, "t1": 2.3}, {"p": "x", "amp": 0.03, "f": 14, "t0": 2.9, "t1": 3.9}],
               "keys": [key(0, "lin", x=-7.3, y=-1.45, s=1, sx=1, sy=1, flip=1, rot=0), key(2.3, "out", x=-1.3), key(2.4, "hold", flip=-1),
                        key(2.9, "hold", flip=1), key(3.55, sx=1, sy=1), key(3.65, "out", sx=1.12, sy=0.88), key(3.8, sx=0.97, sy=1.03),
                        key(3.9, "hold", sx=0.97, sy=1.03), key(3.945, "out", sx=1.1, sy=0.92), key(3.95, "hold", x=-1.3, y=-1.45, rot=0),
                        key(4, "hold", x=-1.3, y=-1.45, rot=0, sx=1, sy=1), key(4.22, "in", x=4.3, y=-1.3, rot=-40, sx=1.35, sy=0.8)]},
    "emitters": [
        em("task_eject_leuchtkaefer.png", -25, t0=0, t1=2.4, rate=4, area=[-6, -1.5, 5, 1.2], vel=[-0.25, -0.15, 0.25, 0.2], life=[2, 4], size=[0.12, 0.22], a=1),
        burst("task_eject_leuchtkaefer.png", -25, 2.4, 13, area=[-3, -1.4, 3, 0.8], vel=[-1.5, 0.6, 1.5, 2.2], drag=0.3, life=[1.2, 2], size=[0.12, 0.2], a=1),
        burst("task_eject_leaf.png", 25, 3.02, 5, area=[1.6, -0.6, 2.8, 0.2], vel=[-0.8, 0.3, 0.2, 1.2], acc=[0, -2.2], drag=0.8, life=[1, 1.6], size=[0.16, 0.26], spin=[-300, 300], rot=[0, 360], tint="#5fa862", a=1),
        burst("task_eject_leaf.png", 25, 3.62, 9, area=[1, -1.6, 2, -0.6], vel=[-1.8, 0.4, 0.2, 1.8], acc=[0, -2.6], drag=0.8, life=[1, 1.8], size=[0.16, 0.28], spin=[-400, 400], rot=[0, 360], tint="#4f9a5a", a=1),
        burst("task_eject_leaf.png", 25, 4.18, 24, area=[1.4, -1.8, 3.4, -0.2], vel=[-1.6, 0.8, 2.6, 4.2], acc=[0, -3], drag=0.8, life=[1.2, 2.2], size=[0.18, 0.32], spin=[-400, 400], rot=[0, 360], tint="#4b9156", a=1),
        burst("task_eject_leaf.png", 26, 4.18, 13, area=[1.4, -1.8, 3.4, -0.2], vel=[-1.6, 0.8, 2.6, 4.2], acc=[0, -3], drag=0.8, life=[1.2, 2.2], size=[0.16, 0.26], spin=[-400, 400], rot=[0, 360], tint="#8fc873", a=1),
        burst("task_eject_puff.png", 19, 4.02, 7, area=[-1.6, -2, 1.4, -1.85], vel=[-0.4, 0.1, 0.9, 0.5], drag=1.2, life=[0.6, 1.1], size=[0.35, 0.7], grow=0.8, tint="#8a7a68", a=0.4),
        em("task_eject_leaf.png", 25, t0=4.3, t1=5.5, rate=6, area=[2, 0.4, 4.6, 1.2], vel=[-0.3, -0.6, 0.3, -0.3], acc=[0, -0.6], spin=[-120, 120], rot=[0, 360], life=[2, 3], size=[0.15, 0.25], tint="#3f7d4c", a=1),
    ],
    "events": [ev(0.8, sound="owl", vol=0.25), ev(2.35, sound="twig", vol=0.8), ev(2.9, sound="growl", vol=0.45), ev(3.5, sound="growl", vol=0.8),
               ev(3.95, sound="whoosh", vol=0.9), ev(4, shake=[0.3, 0.06]), ev(4.1, sound="twig", vol=0.6), ev(4.3, sound="click", vol=0.35),
               ev(5.45, sound="click", vol=0.2), ev(6.3, sound="owl", vol=0.35)],
})

# ============================================================================ Wald: Vom Hochsitz
# Das Bild ist hoeher als der Bildschirm (12 x 10): oben der Hochsitz auf der Felsnase, unten das
# Nebeltal. Der Spieler schaut sich um, der Stand knarzt und schwankt, das Gelaenderbrett bricht, der
# Spieler faellt - und die Kamera faehrt mit ins Tal. Der Nebel schluckt ihn, spaeter fliegt eine Eule.
SCENES.append({
    "id": "stand", "map": "wald", "title": "Vom Hochsitz", "length": 7.8, "text": [1.2, 2.6], "bounds": [12, 10],
    "camera": [key(0, "lin", z=1.3, x=-1.7, y=2.3), key(2.1, z=1.3, x=-1.6, y=2.25), key(2.4, "lin", z=1.26, x=-1.5, y=2.2),
               key(4.7, z=1.05, x=0.4, y=-1.8), key(5, "out", z=1.08, x=0.45, y=-1.85), key(7.8, z=1.05, x=0.5, y=-1.6)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_tal_bg.jpg", "z": -100},
        {"id": "turm", "x": -4, "y": 0.6, "wobble": [{"p": "rot", "amp": 1.6, "f": 1.6, "t0": 1.4, "t1": 2.4}],
         "keys": [key(0, rot=0), key(1.4, "hold", rot=0), key(2.05, "in", rot=-1.2), key(2.22, "out", rot=1.5), key(2.5, rot=-0.8), key(2.8, rot=0.3),
                  key(3.1, rot=0)]},
        {"id": "standBack", "z": -4, "sprite": "task_eject_hochsitz.png", "pivot": [0.53364, 0.05636], "s": 1, "x": 0, "y": 0, "parent": "turm"},
        {"id": "standFront", "z": 3, "sprite": "task_eject_hochsitz_vorn.png", "pivot": [0.56347, -1.03385], "s": 1, "x": 0, "y": 0, "parent": "turm",
         "keys": [key(0, "hold", a=1), key(2.05, "hold", a=0)]},
        {"id": "standFront2", "z": -3, "sprite": "task_eject_hochsitz_vorn.png", "pivot": [0.56347, -1.03385], "s": 1, "x": 0, "y": 0, "parent": "turm",
         "keys": [key(0, "hold", a=0), key(2.05, "hold", a=1)]},
        {"id": "plankA", "z": 4, "sprite": "task_eject_brett.png", "pivot": [0.54878, -0.38462], "s": 1, "x": 0.335, "y": 2.1416, "parent": "turm",
         "keys": [key(0, "hold", a=1), key(2.05, "hold", a=0)]},
        {"id": "lampe", "sprite": "task_eject_glow_s.png", "z": 6, "sx": 1.5, "sy": 1.5, "tint": "#ffb050", "x": -0.64, "y": 2.54, "parent": "turm", "a": 0.42, "flicker": {"amp": 0.22, "f": 4}, "s": 1.7969},
        {"id": "plank", "z": 3, "sprite": "task_eject_brett.png", "pivot": [0.54878, -0.38462], "s": 1,
         "keys": [key(0, "hold", x=-3.6652, y=2.7416, rot=0), key(2.05, "hold", x=-3.6652, y=2.7416, rot=0),
                  key(2.3, "out", x=-3.2152, y=2.8616, rot=-40), key(4.5, "in", x=0.2, y=-2.6, rot=-700), key(4.55, "hold"), key(0, "hold", a=0),
                  key(2.05, "hold", a=1), key(4.55, "hold", a=0)]},
        {"id": "fogBack", "sprite": "task_eject_nebel0.png", "z": -20, "x": 0.3, "y": -2.75, "s": 2.25, "a": 0.62, "depth": 0.85, "wobble": [{"p": "x", "amp": 0.35, "f": 0.08}]},
        {"id": "fogMid", "sprite": "task_eject_nebel1.png", "z": -15, "x": -0.2, "y": -3.25, "s": 2.25, "sx": -1, "a": 0.74, "wobble": [{"p": "x", "amp": 0.3, "f": 0.11, "ph": 2}]},
        {"id": "fogFront", "sprite": "task_eject_nebel1.png", "z": 30, "y": -3.62, "s": 2.4, "a": 0.95, "depth": 1.15, "wobble": [{"p": "x", "amp": 0.5, "f": 0.1}],
         "keys": [key(0, sy=1), key(4.55, "hold", sy=1), key(4.85, "out", sy=1.16), key(5.4, sy=0.97), key(6, sy=1)]},
        {"id": "owl", "wobble": [{"p": "y", "amp": 0.05, "f": 3.6}],
         "keys": [key(0, "hold", x=7, y=-0.05, rot=0), key(5.6, "hold", x=7, y=-0.05, rot=4), key(6.5, "lin", x=1.4, y=0.1, rot=2),
                  key(7, x=-1.75, y=-0.12, rot=8), key(7.8, "lin", x=-7, y=-0.3, rot=0)]},
        {"id": "fly0", "z": -10, "sprite": "task_eject_owl_up.png", "pivot": [0.5, 0.20447], "s": 1.035, "x": 0, "y": 0, "parent": "owl", "sx": -1,
         "keys": [key(0, "hold", a=0), key(5.6, "hold", a=1), key(5.669, "hold", a=0), key(5.878, "hold", a=1), key(5.947, "hold", a=0),
                  key(6.156, "hold", a=1), key(6.225, "hold", a=0), key(6.433, "hold", a=1), key(6.5, "hold", a=0), key(7, "hold", a=1),
                  key(7.069, "hold", a=0), key(7.278, "hold", a=1), key(7.347, "hold", a=0), key(7.556, "hold", a=1), key(7.625, "hold", a=0)]},
        {"id": "fly1", "z": -10, "sprite": "task_eject_owl_mid.png", "pivot": [0.59827, 0.4129], "s": 1.038, "x": 0, "y": 0, "parent": "owl", "sx": -1,
         "keys": [key(0, "hold", a=0), key(5.669, "hold", a=1), key(5.739, "hold", a=0), key(5.808, "hold", a=1), key(5.878, "hold", a=0),
                  key(5.947, "hold", a=1), key(6.017, "hold", a=0), key(6.086, "hold", a=1), key(6.156, "hold", a=0), key(6.225, "hold", a=1),
                  key(6.294, "hold", a=0), key(6.364, "hold", a=1), key(6.433, "hold", a=0), key(7.069, "hold", a=1), key(7.139, "hold", a=0),
                  key(7.208, "hold", a=1), key(7.278, "hold", a=0), key(7.347, "hold", a=1), key(7.417, "hold", a=0), key(7.486, "hold", a=1),
                  key(7.556, "hold", a=0), key(7.625, "hold", a=1), key(7.694, "hold", a=0), key(7.764, "hold", a=1), key(7.8, "hold", a=0)]},
        {"id": "fly2", "z": -10, "sprite": "task_eject_owl_down.png", "pivot": [0.49451, 0.69463], "s": 1.0382, "x": 0, "y": 0, "parent": "owl", "sx": -1,
         "keys": [key(0, "hold", a=0), key(5.739, "hold", a=1), key(5.808, "hold", a=0), key(6.017, "hold", a=1), key(6.086, "hold", a=0),
                  key(6.294, "hold", a=1), key(6.364, "hold", a=0), key(7.139, "hold", a=1), key(7.208, "hold", a=0), key(7.417, "hold", a=1),
                  key(7.486, "hold", a=0), key(7.694, "hold", a=1), key(7.764, "hold", a=0)]},
        {"id": "flyG", "z": -10, "sprite": "task_eject_owl_mid.png", "pivot": [0.59827, 0.4129], "s": 1.038, "x": 0, "y": 0, "parent": "owl", "sx": -1,
         "keys": [key(0, "hold", a=0), key(6.5, "hold", a=1), key(7, "hold", a=0)]},
    ],
    "player": {"hide": 4.62,
               "keys": [key(0, "lin", x=-4.35, y=2.8816, rot=0, s=0.62, sx=1, sy=1, flip=1), key(0.9, "hold", flip=-1), key(1.4, "hold", flip=1),
                        key(1.9, x=-4.3, y=2.8816, rot=0, sx=1, sy=1), key(2.1, "out", x=-4, y=2.9016, rot=-12, sx=0.95, sy=1.05),
                        key(2.28, "out", x=-3.55, y=3.0016, rot=-35, s=0.62), key(4.6, "in", x=0.6, y=-2.6, rot=-620, s=0.45, sx=0.9, sy=1.1, arc=0.6)]},
    "emitters": [
        em("task_eject_mote.png", -90, t0=0, t1=7.8, rate=3, area=[-6, 0.8, 6, 5], life=[1, 2], size=[0.05, 0.1], tint="#e8eeff", a=0.6, fade=[0.4, 0.5]),
        burst("task_eject_span.png", -2, 2.05, 12, area=[-3.9652, 2.8316, -3.4652, 2.9316], vel=[-1, 0.5, 2, 2.5], acc=[0, -8], spin=[-500, 500], rot=[0, 360], life=[0.8, 1.4], size=[0.22, 0.42], a=1),
        burst("task_eject_cloud.png", 29, 4.62, 13, area=[-0.1, -3, 1.3, -2.6], vel=[-0.8, 0.2, 0.8, 0.9], drag=1.2, life=[0.9, 1.6], size=[0.5, 0.95], grow=0.5, tint="#c4dcec", a=0.42),
        burst("task_eject_mote.png", -2, 2.05, 13, area=[-4.065, 2.6416, -3.365, 2.8416], vel=[-0.8, 0.2, 1.4, 1.6], acc=[0, -3], life=[0.4, 0.9], size=[0.03, 0.06], tint="#e8c090", a=0.8),
        em("task_eject_leaf.png", 12, t0=2.3, t1=4.3, rate=7, area=[-3.4, 1.2, 0.8, 3.2], vel=[-0.5, -3.4, 0.5, -2.2], life=[0.9, 1.5], size=[0.07, 0.12], spin=[-300, 300], rot=[0, 360], tint="#8fbf8a", a=0.9, fade=[0.15, 0.3]),
    ],
    "events": [ev(1.35, sound="creak", vol=0.5), ev(1.9, sound="creak", vol=0.7), ev(2.05, sound="slam", vol=0.4), ev(2.05, shake=[0.2, 0.03]),
               ev(2.2, sound="whoosh", vol=0.8), ev(3.3, sound="whoosh", vol=0.4), ev(4.62, sound="thud", vol=0.25), ev(6, sound="owl", vol=0.3)],
})


# ============================================================================ SKIP: Museum - Leere Vitrine
# Niemand fliegt. Ein Scheinwerfer auf einer leeren Vitrine mit eingedruecktem Samtkissen, Schild
# "EXHIBIT: VACANT". Eine Motte umkreist das Licht, eine Waechter-Taschenlampe streift die Wand, die
# Kamera faehrt langsam heran. Am Ende flackert der Scheinwerfer und klickt aus.
SCENES.append({
    "id": "skip_case", "map": "museum", "skip": True, "title": "Leere Vitrine", "length": 6.4, "text": [1, 2.8], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.02, x=0, y=0), key(5, z=1.16, x=0, y=-0.2), key(6.4, z=1.17, x=0, y=-0.2)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_galerie_bg.jpg", "z": -100},
        {"id": "sweep", "sprite": "task_eject_kegel.png", "z": -60, "x": 6.2, "y": -0.2, "pivot": [0, 0.5], "s": 8.8, "tint": "#fff6dc", "a": 1,
         "keys": [key(0, "hold", rot=165, a=0), key(1, "hold", rot=165, a=0), key(1.2, a=0.42), key(2.2, rot=192), key(2.5, a=0.42),
                  key(2.8, rot=176), key(2.9, a=0)]},
        {"id": "beam", "sprite": "task_eject_spot.png", "z": -40, "x": 0, "y": 3.45, "pivot": [0.5, 1], "sx": 1.06, "tint": "#fff1d0", "flicker": {"amp": 0.8, "f": 7, "t0": 4.85, "t1": 5.2}, "s": 4, "sy": 0.98,
         "keys": [key(0, a=0.4), key(5.2, "hold", a=0.4), key(5.25, "in", a=0.03)]},
        {"id": "pool", "sprite": "task_eject_glow_s.png", "z": -38, "x": 0, "y": -1.86, "sx": 3.6, "sy": 0.7, "tint": "#ffe2b0", "flicker": {"amp": 0.8, "f": 7, "t0": 4.85, "t1": 5.2}, "s": 1.7969,
         "keys": [key(0, a=0.38), key(5.2, "hold", a=0.38), key(5.25, "in", a=0)]},
        {"id": "caseShadow", "sprite": "task_eject_glow_s.png", "z": -21, "sx": 2.3, "sy": 0.42, "tint": "#0c0518", "x": 0, "y": -1.95, "a": 0.62, "s": 1.7969},
        {"id": "case", "z": -20, "sprite": "task_eject_vitrine.png", "pivot": [0.5, 0.04488], "s": 1.25, "x": 0, "y": -1.9},
        {"id": "glass", "sprite": "task_eject_vitrinenglas.png", "z": -18, "x": 0, "y": 0.17, "s": 1.72, "sy": 0.985, "a": 0.9},
        {"id": "glint", "sprite": "task_eject_glow_s.png", "z": -17, "sx": 0.5, "sy": 1.5, "tint": "#ffffff", "rot": -28, "s": 1.7969,
         "keys": [key(0, "hold", x=-0.55, y=0.45, a=0), key(1.5, "hold", x=-0.55, y=0.45, a=0), key(1.7, a=0.55), key(2.15, "lin", x=0.5, y=-0.02),
                  key(2.3, a=0), key(2.31, "hold", x=0.5, y=0.4, a=0), key(2.45, a=0.4), key(2.75, "lin", x=-0.3, y=0.1), key(2.88, a=0)]},
        {"id": "signShadow", "sprite": "task_eject_glow_s.png", "z": -7, "sx": 0.75, "sy": 0.16, "tint": "#0c0518", "x": 1.25, "y": -2.22, "a": 0.5, "s": 1.7969},
        {"id": "placard", "z": -4, "sprite": "task_eject_vitrinenschild.png", "pivot": [0.49785, 0.04839], "s": 1.17677, "x": 1.25, "y": -2.2},
        {"id": "postShadow1", "sprite": "task_eject_glow_s.png", "z": -8, "sx": 0.7, "sy": 0.16, "tint": "#0c0518", "x": -1.92, "y": -2.3, "a": 0.5, "s": 1.7969},
        {"id": "postShadow2", "sprite": "task_eject_glow_s.png", "z": -8, "sx": 0.7, "sy": 0.16, "tint": "#0c0518", "x": 2.32, "y": -2.3, "a": 0.5, "s": 1.7969},
        {"id": "rope", "z": -6, "sprite": "task_eject_absperrung.png", "pivot": [0.5, 0.0362], "s": 1.25073, "x": 0.2, "y": -2.3},
        {"id": "moth", "wobble": [{"p": "x", "amp": 0.62, "f": 0.55, "t0": 0, "t1": 5.5}, {"p": "y", "amp": 0.26, "f": 1.1, "ph": 1, "t0": 0, "t1": 5.5}, {"p": "rot", "amp": 32, "f": 0.55, "ph": 1.6}],
         "keys": [key(0, x=0.3, y=1.35), key(5.15, "hold", x=0.3, y=1.35), key(5.32, "out", x=0.55, y=1.05), key(6.4, "in", x=5.8, y=2.4)]},
        {"id": "mothL", "z": -10, "sprite": "task_eject_motte_l.png", "pivot": [0.97326, 0.48035], "s": 1.2467, "x": 0, "y": 0, "parent": "moth", "sy": 1, "wobble": [{"p": "sx", "amp": 0.42, "f": 7.5}]},
        {"id": "mothR", "z": -10, "sprite": "task_eject_motte_r.png", "pivot": [0.02674, 0.48035], "s": 1.2467, "x": 0, "y": 0, "parent": "moth", "sy": 1, "wobble": [{"p": "sx", "amp": 0.42, "f": 7.5}]},
        {"id": "mothB", "z": -9, "sprite": "task_eject_motte.png", "pivot": [0.5, 0.4566], "s": 1.2414, "x": 0, "y": 0, "parent": "moth", "sy": 1, "wobble": []},
        {"id": "dark", "sprite": "task_eject_px.png", "z": 30, "s": 100, "tint": "#000000",
         "keys": [key(0, "hold", a=0), key(5.2, "hold", a=0), key(5.3, "in", a=0.45)]},
    ],
    "player": {"keys": [key(0, "lin", x=0, y=0, s=1)]},
    "emitters": [
        em("task_eject_mote.png", -30, t0=0, t1=5.2, rate=12, area=[-0.7, -0.4, 0.7, 3], vel=[-0.06, -0.06, 0.06, 0.06], life=[2.5, 4], size=[0.03, 0.07], tint="#fff1d0", a=0.7),
    ],
    "events": [ev(1, sound="step", vol=0.2), ev(1.45, sound="step", vol=0.22), ev(1.9, sound="step", vol=0.22), ev(2.35, sound="step", vol=0.2),
               ev(2.8, sound="step", vol=0.16), ev(5.2, sound="click", vol=0.6)],
})

# ============================================================================ SKIP: Museum - Nachtschicht
# Ein Waechter laeuft Streife durch die Saurierhalle und leuchtet herum. Immer wenn er wegschaut, lugt
# der T-Rex-Schaedel herein - dreht er sich um, ist der Schaedel weg. Schulterzucken, weiter geht's.
SCENES.append({
    "id": "skip_patrol", "map": "museum", "skip": True, "title": "Nachtschicht", "length": 6.9, "text": [1, 2.8], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.1, x=-1, y=-0.35), key(2.3, z=1.1, x=-0.6, y=-0.35), key(3.6, z=1.06, x=0.2, y=-0.3), key(4.3, z=1.08, x=0, y=-0.3),
               key(6.9, z=1.1, x=0.6, y=-0.3)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_halle_bg.jpg", "z": -100},
        {"id": "beam0", "sprite": "task_eject_strahl.png", "z": -60, "x": -4.05, "y": 0.6, "pivot": [0.5, 1], "rot": 14, "tint": "#a8c6ff", "a": 0.31, "flicker": {"amp": 0.08, "f": 0.4}, "s": 4},
        {"id": "beam1", "sprite": "task_eject_strahl.png", "z": -60, "x": -1.35, "y": 0.6, "pivot": [0.5, 1], "rot": 14, "tint": "#a8c6ff", "a": 0.31, "flicker": {"amp": 0.08, "f": 0.5}, "s": 4},
        {"id": "beam2", "sprite": "task_eject_strahl.png", "z": -60, "x": 1.35, "y": 0.6, "pivot": [0.5, 1], "rot": 14, "tint": "#a8c6ff", "a": 0.31, "flicker": {"amp": 0.08, "f": 0.6}, "s": 4},
        {"id": "beam3", "sprite": "task_eject_strahl.png", "z": -60, "x": 4.05, "y": 0.6, "pivot": [0.5, 1], "rot": 14, "tint": "#a8c6ff", "a": 0.31, "flicker": {"amp": 0.08, "f": 0.7}, "s": 4},
        {"id": "rex", "wobble": [{"p": "y", "amp": 0.04, "f": 1.5, "t0": 3.9, "t1": 4.2}],
         "keys": [key(0, "hold", x=11, y=-0.05, s=1), key(3.5, "hold", x=11), key(3.9, "out", x=6.55), key(4.2, "hold", x=6.55), key(4.35, "in", x=11)]},
        {"id": "neck", "z": 6, "sprite": "task_eject_rex_hals.png", "pivot": [0.03987, 1.01675], "s": 1.42955, "x": 0.8949, "y": 0.7415, "parent": "rex",
         "keys": [key(0, rot=0)]},
        {"id": "jaw", "z": 7, "sprite": "task_eject_rex_kiefer.png", "pivot": [0.89729, 0.9134], "s": 1.08642, "x": 0.593, "y": -0.0998, "parent": "rex",
         "keys": [key(0, rot=-8), key(3.9, "hold", rot=-8), key(4.02, "out", rot=6), key(4.18, rot=-8)]},
        {"id": "skull", "parent": "rex", "x": 0.593, "y": -0.0998,
         "keys": [key(0, rot=0), key(3.9, "hold", rot=0), key(4.02, "out", rot=-6), key(4.18, rot=-2), key(4.35, rot=0)]},
        {"id": "head", "z": 8, "sprite": "task_eject_rex_kopf.png", "pivot": [0.87033, 0.21307], "s": 1.04155, "x": 0, "y": 0, "parent": "skull"},
        {"id": "eye", "sprite": "task_eject_glow_s.png", "z": 9, "sx": 0.55, "sy": 0.55, "tint": "#ff4a2a", "x": -0.997, "y": 1.081, "parent": "skull", "a": 0.85, "s": 1.7969},
        {"id": "guard", "z": 2,
         "keys": [key(0, "lin", x=-7, sx=1, sy=1), key(2.3, "out", x=-1), key(3.4, "hold", sx=-1), key(4.2, "hold", sx=1),
                  key(4.35, "hold", sx=1, sy=1), key(4.45, "out", sy=0.92), key(4.6, "out", sy=1.05), key(4.72, sy=1), key(4.8, "hold", x=-1),
                  key(6.9, "in", x=7.5), key(0, y=-1.22), key(0.3, "in", y=-1.22), key(0.55, "out", y=-1.165), key(0.8, "in", y=-1.22),
                  key(1.05, "out", y=-1.165), key(1.3, "in", y=-1.22), key(1.55, "out", y=-1.165), key(1.8, "in", y=-1.22),
                  key(2.025, "out", y=-1.165), key(2.25, "in", y=-1.22), key(4.95, "in", y=-1.22), key(4.95, "in", y=-1.22),
                  key(5.2, "out", y=-1.165), key(5.45, "in", y=-1.22), key(5.7, "out", y=-1.165), key(5.95, "in", y=-1.22), key(6.2, "out", y=-1.165),
                  key(6.45, "in", y=-1.22), key(6.7, "out", y=-1.17)]},
        {"id": "guardA", "z": 2, "sprite": "task_eject_waechter_a.png", "pivot": [0.54941, 0.02134], "s": 1.08584, "x": 0, "y": 0, "parent": "guard",
         "keys": [key(0, "hold", a=0), key(0.17, "hold", a=1), key(0.43, "hold", a=0), key(1.17, "hold", a=1), key(1.43, "hold", a=0),
                  key(2.12, "hold", a=1), key(2.35, "hold", a=0), key(5.32, "hold", a=1), key(5.58, "hold", a=0), key(6.32, "hold", a=1),
                  key(6.58, "hold", a=0)]},
        {"id": "guardB", "z": 2, "sprite": "task_eject_waechter_b.png", "pivot": [0.54941, 0.01231], "s": 1.08584, "x": 0, "y": 0, "parent": "guard",
         "keys": [key(0, "hold", a=0), key(0.67, "hold", a=1), key(0.93, "hold", a=0), key(1.67, "hold", a=1), key(1.93, "hold", a=0),
                  key(4.82, "hold", a=1), key(5.08, "hold", a=0), key(5.82, "hold", a=1), key(6.08, "hold", a=0)]},
        {"id": "guardS", "z": 2, "sprite": "task_eject_waechter_steh.png", "pivot": [0.54941, 0.02134], "s": 1.08584, "x": 0, "y": 0, "parent": "guard",
         "keys": [key(0, "hold", a=1), key(0.17, "hold", a=0), key(0.43, "hold", a=1), key(0.67, "hold", a=0), key(0.93, "hold", a=1),
                  key(1.17, "hold", a=0), key(1.43, "hold", a=1), key(1.67, "hold", a=0), key(1.93, "hold", a=1), key(2.12, "hold", a=0),
                  key(2.35, "hold", a=1), key(4.82, "hold", a=0), key(5.08, "hold", a=1), key(5.32, "hold", a=0), key(5.58, "hold", a=1),
                  key(5.82, "hold", a=0), key(6.08, "hold", a=1), key(6.32, "hold", a=0), key(6.58, "hold", a=1)]},
        {"id": "glamp", "z": 3, "sprite": "task_eject_lampe.png", "pivot": [0.39855, 0.5], "s": 1.25455, "x": 0.56, "y": 0.72, "parent": "guard",
         "keys": [key(0, rot=-5), key(2.3, rot=-5), key(2.6, rot=20), key(3, rot=-15), key(3.25, rot=0), key(3.6, rot=15), key(4, rot=-10),
                  key(4.2, rot=0)]},
        {"id": "gshadow", "sprite": "task_eject_glow_s.png", "parent": "guard", "z": 1, "x": 0, "y": 0.03, "sx": 1.25, "sy": 0.28, "tint": "#000000", "a": 0.5, "s": 1.7969},
        {"id": "gcone", "sprite": "task_eject_kegel.png", "parent": "guard", "z": 4, "x": 0.8, "y": 0.72, "pivot": [0, 0.5], "s": 6, "tint": "#fff4d0", "a": 0.55, "flicker": {"amp": 0.12, "f": 2},
         "keys": [key(0, rot=-5), key(2.3, rot=-5), key(2.6, rot=20), key(3, rot=-15), key(3.25, rot=0), key(3.6, rot=15), key(4, rot=-10),
                  key(4.2, rot=0)]},
        {"id": "post0", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": -7.1, "y": -3.62, "depth": 1.3},
        {"id": "rope0", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": -5.68, "y": -2.27, "depth": 1.3},
        {"id": "post1", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": -4.26, "y": -3.62, "depth": 1.3},
        {"id": "rope1", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": -2.84, "y": -2.27, "depth": 1.3},
        {"id": "post2", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": -1.42, "y": -3.62, "depth": 1.3},
        {"id": "rope2", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": 0, "y": -2.27, "depth": 1.3},
        {"id": "post3", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": 1.42, "y": -3.62, "depth": 1.3},
        {"id": "rope3", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": 2.84, "y": -2.27, "depth": 1.3},
        {"id": "post4", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": 4.26, "y": -3.62, "depth": 1.3},
        {"id": "rope4", "z": 40, "sprite": "task_eject_kordel.png", "pivot": [0.5, 0.89362], "s": 1.66767, "x": 5.68, "y": -2.27, "depth": 1.3},
        {"id": "post5", "z": 41, "sprite": "task_eject_pfosten.png", "pivot": [0.5, 0.08308], "s": 1.39726, "x": 7.1, "y": -3.62, "depth": 1.3},
    ],
    "player": {"keys": [key(0, "lin", x=0, y=0, s=1)]},
    "emitters": [
        em("task_eject_mote.png", -58, t0=0, t1=6.9, rate=10, area=[-5, -1.2, 5, 0.8], vel=[-0.05, -0.08, 0.08, 0.05], life=[3, 5], size=[0.04, 0.09], tint="#cfe0ff", a=0.6),
    ],
    "events": [ev(0.3, sound="step", vol=0.35), ev(0.8, sound="step", vol=0.35), ev(1.3, sound="step", vol=0.35), ev(1.8, sound="step", vol=0.35),
               ev(2.25, sound="step", vol=0.35), ev(4.95, sound="step", vol=0.35), ev(5.45, sound="step", vol=0.35), ev(5.95, sound="step", vol=0.35),
               ev(6.45, sound="step", vol=0.35), ev(3.6, sound="growl", vol=0.25), ev(4.2, sound="whoosh", vol=0.3)],
})

# ============================================================================ SKIP: Wald - Stilles Lagerfeuer
# Das Feuer knistert, Funken steigen, Rauch zieht. Eine Eule landet auf dem Baumstamm, schaut sich um,
# blinzelt, ruft einmal und fliegt wieder los.
SCENES.append({
    "id": "skip_camp", "map": "wald", "skip": True, "title": "Stilles Lagerfeuer", "length": 6.8, "text": [1, 2.8], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.06, x=0, y=-0.3), key(2.2, z=1.12, x=-1.2, y=-0.5), key(4.5, z=1.16, x=-0.9, y=-0.5), key(6.8, z=1.08, x=0, y=-0.4)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_camp_bg.jpg", "z": -100},
        {"id": "fireGlow", "sprite": "task_eject_glow_s.png", "z": -30, "sx": 4.6, "sy": 4.6, "tint": "#ff9a3c", "x": 0, "y": -1.9, "a": 0.42, "flicker": {"amp": 0.3, "f": 4}, "s": 1.7969},
        {"id": "firePool", "sprite": "task_eject_glow_s.png", "z": -31, "sx": 6.5, "sy": 1.5, "tint": "#ff8a30", "x": 0, "y": -2.45, "a": 0.3, "flicker": {"amp": 0.35, "f": 3.1}, "s": 1.7969},
        {"id": "tentGlow", "sprite": "task_eject_glow_s.png", "z": -32, "sx": 1.8, "sy": 2, "tint": "#ffc060", "x": 4.95, "y": -1.25, "a": 0.28, "flicker": {"amp": 0.25, "f": 1.7}, "s": 1.7969},
        {"id": "flame0", "sprite": "task_eject_fire0.png", "z": -28, "x": 0, "y": -2.36, "pivot": [0.5, 0.05], "s": 1.485, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.3, "ph": 0}, {"p": "sy", "amp": 0.1, "f": 5.3, "ph": 0}, {"p": "sx", "amp": 0.07, "f": 4.1, "ph": 0}, {"p": "rot", "amp": 3.5, "f": 1.7, "ph": 0}]},
        {"id": "flame1", "sprite": "task_eject_fire1.png", "z": -27, "x": 0, "y": -2.36, "pivot": [0.5, 0.05], "s": 1.485, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.45, "ph": 2.09}, {"p": "sy", "amp": 0.1, "f": 6.3, "ph": 1}, {"p": "sx", "amp": 0.07, "f": 5.1, "ph": 2}, {"p": "rot", "amp": 3.5, "f": 2.1, "ph": 1}]},
        {"id": "flame2", "sprite": "task_eject_fire2.png", "z": -26, "x": 0, "y": -2.36, "pivot": [0.5, 0.05], "s": 1.485, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.6, "ph": 4.18}, {"p": "sy", "amp": 0.1, "f": 7.3, "ph": 2}, {"p": "sx", "amp": 0.07, "f": 6.1, "ph": 4}, {"p": "rot", "amp": 3.5, "f": 2.5, "ph": 2}]},
        {"id": "flameL0", "sprite": "task_eject_fire0.png", "z": -25, "x": -0.22, "y": -2.38, "pivot": [0.5, 0.05], "s": 0.792, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.3, "ph": 0}, {"p": "sy", "amp": 0.1, "f": 5.3, "ph": 0}, {"p": "sx", "amp": 0.07, "f": 4.1, "ph": 0}, {"p": "rot", "amp": 3.5, "f": 1.7, "ph": 0}]},
        {"id": "flameL1", "sprite": "task_eject_fire1.png", "z": -24, "x": -0.22, "y": -2.38, "pivot": [0.5, 0.05], "s": 0.792, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.45, "ph": 2.09}, {"p": "sy", "amp": 0.1, "f": 6.3, "ph": 1}, {"p": "sx", "amp": 0.07, "f": 5.1, "ph": 2}, {"p": "rot", "amp": 3.5, "f": 2.1, "ph": 1}]},
        {"id": "flameL2", "sprite": "task_eject_fire2.png", "z": -23, "x": -0.22, "y": -2.38, "pivot": [0.5, 0.05], "s": 0.792, "a": 0.62, "wobble": [{"p": "a", "amp": 0.4, "f": 2.6, "ph": 4.18}, {"p": "sy", "amp": 0.1, "f": 7.3, "ph": 2}, {"p": "sx", "amp": 0.07, "f": 6.1, "ph": 4}, {"p": "rot", "amp": 3.5, "f": 2.5, "ph": 2}]},
        {"id": "owlFly",
         "keys": [key(0, "hold", x=-7, y=2, rot=-14), key(1, "hold", x=-7, y=2, rot=-14), key(2, "out", x=-3.3, y=-0.52, rot=-4),
                  key(2.22, x=-3.05, y=-0.68, rot=16), key(5.2, "hold", x=-3.05, y=-0.62, rot=10), key(5.5, "out", x=-2.75, y=-0.3, rot=18),
                  key(6.8, "in", x=3.5, y=2.8, rot=10)]},
        {"id": "fly0", "z": -12, "sprite": "task_eject_owl_up.png", "pivot": [0.5, 0.20447], "s": 1.91667, "x": 0, "y": 0, "parent": "owlFly",
         "keys": [key(0, "hold", a=0), key(1, "hold", a=1), key(1.069, "hold", a=0), key(1.278, "hold", a=1), key(1.347, "hold", a=0),
                  key(1.556, "hold", a=1), key(1.625, "hold", a=0), key(1.833, "hold", a=1), key(1.903, "hold", a=0), key(2.111, "hold", a=1),
                  key(2.181, "hold", a=0), key(5.2, "hold", a=1), key(5.269, "hold", a=0), key(5.478, "hold", a=1), key(5.547, "hold", a=0),
                  key(5.756, "hold", a=1), key(5.825, "hold", a=0), key(6.033, "hold", a=1), key(6.103, "hold", a=0), key(6.311, "hold", a=1),
                  key(6.381, "hold", a=0), key(6.589, "hold", a=1), key(6.658, "hold", a=0)]},
        {"id": "fly1", "z": -12, "sprite": "task_eject_owl_mid.png", "pivot": [0.59827, 0.4129], "s": 1.92222, "x": 0, "y": 0, "parent": "owlFly",
         "keys": [key(0, "hold", a=0), key(1.069, "hold", a=1), key(1.139, "hold", a=0), key(1.208, "hold", a=1), key(1.278, "hold", a=0),
                  key(1.347, "hold", a=1), key(1.417, "hold", a=0), key(1.486, "hold", a=1), key(1.556, "hold", a=0), key(1.625, "hold", a=1),
                  key(1.694, "hold", a=0), key(1.764, "hold", a=1), key(1.833, "hold", a=0), key(1.903, "hold", a=1), key(1.972, "hold", a=0),
                  key(2.042, "hold", a=1), key(2.111, "hold", a=0), key(2.181, "hold", a=1), key(2.25, "hold", a=0), key(5.269, "hold", a=1),
                  key(5.339, "hold", a=0), key(5.408, "hold", a=1), key(5.478, "hold", a=0), key(5.547, "hold", a=1), key(5.617, "hold", a=0),
                  key(5.686, "hold", a=1), key(5.756, "hold", a=0), key(5.825, "hold", a=1), key(5.894, "hold", a=0), key(5.964, "hold", a=1),
                  key(6.033, "hold", a=0), key(6.103, "hold", a=1), key(6.172, "hold", a=0), key(6.242, "hold", a=1), key(6.311, "hold", a=0),
                  key(6.381, "hold", a=1), key(6.45, "hold", a=0), key(6.519, "hold", a=1), key(6.589, "hold", a=0), key(6.658, "hold", a=1),
                  key(6.728, "hold", a=0)]},
        {"id": "fly2", "z": -12, "sprite": "task_eject_owl_down.png", "pivot": [0.49451, 0.69463], "s": 1.92254, "x": 0, "y": 0, "parent": "owlFly",
         "keys": [key(0, "hold", a=0), key(1.139, "hold", a=1), key(1.208, "hold", a=0), key(1.417, "hold", a=1), key(1.486, "hold", a=0),
                  key(1.694, "hold", a=1), key(1.764, "hold", a=0), key(1.972, "hold", a=1), key(2.042, "hold", a=0), key(5.339, "hold", a=1),
                  key(5.408, "hold", a=0), key(5.617, "hold", a=1), key(5.686, "hold", a=0), key(5.894, "hold", a=1), key(5.964, "hold", a=0),
                  key(6.172, "hold", a=1), key(6.242, "hold", a=0), key(6.45, "hold", a=1), key(6.519, "hold", a=0), key(6.728, "hold", a=1),
                  key(6.797, "hold", a=0)]},
        {"id": "owl", "x": -3.05, "y": -1.3,
         "keys": [key(0, "hold", a=0), key(2.25, "hold", a=1), key(5.2, "hold", a=0), key(2.25, "hold", sy=1.05, sx=0.97),
                  key(2.33, "out", sy=0.86, sx=1.06), key(2.5, sy=1.03, sx=0.99), key(2.62, sy=1, sx=1), key(2.98, "hold", sx=1, sy=1),
                  key(3.08, "out", sx=1.05, sy=1.03), key(3.42, sx=1, sy=1), key(4.92, "hold", sx=1, sy=1), key(5.1, "out", sx=1.06, sy=0.86),
                  key(5.2, sx=0.97, sy=1.05)]},
        {"id": "owlBody", "z": -11, "sprite": "task_eject_owl_body.png", "pivot": [0.51366, 0.09231], "s": 1.25342, "x": 0, "y": 0, "parent": "owl", "wobble": [{"p": "sx", "amp": 0.008, "f": 0.7}]},
        {"id": "owl_kopf", "z": -10, "sprite": "task_eject_owl_head.png", "pivot": [0.51095, 0.14894], "s": 1.38384, "x": 0, "y": 0.75, "parent": "owl",
         "keys": [key(0, "hold", a=1), key(2.62, "hold", a=0), key(3, "hold", a=1), key(3.45, "hold", a=0), key(4.05, "hold", a=1),
                  key(4.45, "hold", a=0), key(4.54, "hold", a=1), key(4.8, "hold", a=0), key(4.89, "hold", a=1), key(0, "hold", rot=0),
                  key(2.62, "hold", rot=-6), key(2.72, "out", rot=0), key(3, "hold", rot=0), key(3.1, "out", rot=9), key(3.42, rot=5),
                  key(3.45, "hold", rot=6), key(3.6, "out", rot=-12), key(4, rot=-9), key(4.05, "hold", rot=-6), key(4.18, "back", rot=0)]},
        {"id": "owl_kopf_l", "z": -10, "sprite": "task_eject_owl_head_l.png", "pivot": [0.56028, 0.14184], "s": 1.38235, "x": 0, "y": 0.75, "parent": "owl",
         "keys": [key(0, "hold", a=0), key(2.62, "hold", a=1), key(3, "hold", a=0), key(0, "hold", rot=0), key(2.62, "hold", rot=-6),
                  key(2.72, "out", rot=0), key(3, "hold", rot=0), key(3.1, "out", rot=9), key(3.42, rot=5), key(3.45, "hold", rot=6),
                  key(3.6, "out", rot=-12), key(4, rot=-9), key(4.05, "hold", rot=-6), key(4.18, "back", rot=0)]},
        {"id": "owl_kopf_r", "z": -10, "sprite": "task_eject_owl_head_r.png", "pivot": [0.46429, 0.14789], "s": 1.38614, "x": 0, "y": 0.75, "parent": "owl",
         "keys": [key(0, "hold", a=0), key(3.45, "hold", a=1), key(4.05, "hold", a=0), key(0, "hold", rot=0), key(2.62, "hold", rot=-6),
                  key(2.72, "out", rot=0), key(3, "hold", rot=0), key(3.1, "out", rot=9), key(3.42, rot=5), key(3.45, "hold", rot=6),
                  key(3.6, "out", rot=-12), key(4, rot=-9), key(4.05, "hold", rot=-6), key(4.18, "back", rot=0)]},
        {"id": "owl_kopf_zu", "z": -10, "sprite": "task_eject_owl_head_zu.png", "pivot": [0.51095, 0.14894], "s": 1.38384, "x": 0, "y": 0.75, "parent": "owl",
         "keys": [key(0, "hold", a=0), key(4.45, "hold", a=1), key(4.54, "hold", a=0), key(4.8, "hold", a=1), key(4.89, "hold", a=0),
                  key(0, "hold", rot=0), key(2.62, "hold", rot=-6), key(2.72, "out", rot=0), key(3, "hold", rot=0), key(3.1, "out", rot=9),
                  key(3.42, rot=5), key(3.45, "hold", rot=6), key(3.6, "out", rot=-12), key(4, rot=-9), key(4.05, "hold", rot=-6),
                  key(4.18, "back", rot=0)]},
    ],
    "player": {"keys": [key(0, "lin", x=0, y=0, s=1)]},
    "emitters": [
        em("task_eject_mote.png", -25, t0=0, t1=6.8, rate=17, area=[-0.28, -2, 0.28, -1.7], vel=[-0.3, 0.6, 0.3, 1.4], drag=0.3, life=[1, 2], size=[0.04, 0.08], tint="#ffc060", a=1),
        em("task_eject_cloud.png", -29, t0=0, t1=6.8, rate=3, area=[-0.15, -1.35, 0.15, -1.1], vel=[-0.1, 0.4, 0.2, 0.7], life=[2, 3], size=[0.3, 0.6], grow=0.5, tint="#6a6a78", a=0.22),
        em("task_eject_leuchtkaefer.png", -35, t0=0, t1=6.8, rate=2.5, area=[-6, -1, 6, 1], vel=[-0.2, -0.1, 0.2, 0.15], life=[2, 4], size=[0.12, 0.2], a=1),
        burst("task_eject_leaf.png", -9, 2.25, 5, area=[-3.4, -1.25, -2.7, -1.1], vel=[-0.8, 0.4, 0.9, 1.3], acc=[0, -2.2], drag=0.8, life=[1, 1.6], size=[0.08, 0.13], spin=[-300, 300], rot=[0, 360], tint="#c8a070", a=1),
        burst("task_eject_leaf.png", -9, 5.2, 5, area=[-3.4, -1.25, -2.7, -1.1], vel=[-0.8, 0.4, 0.9, 1.3], acc=[0, -2.2], drag=0.8, life=[1, 1.6], size=[0.08, 0.13], spin=[-300, 300], rot=[0, 360], tint="#c8a070", a=1),
    ],
    "events": [ev(0, sound="fire", vol=0.5), ev(1, sound="whoosh", vol=0.25), ev(3, sound="owl", vol=0.45), ev(5.2, sound="whoosh", vol=0.3)],
})

# ============================================================================ SKIP: Wald - Am Fluss
# Ein Reh trinkt am Ufer, ein Fisch springt. Das Reh hebt den Kopf, lauscht - ein Zweig knackt, und es
# springt davon. Der Fluss laeuft ruhig weiter.
SCENES.append({
    "id": "skip_river", "map": "wald", "skip": True, "title": "Am Fluss", "length": 6.6, "text": [1, 2.8], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.1, x=-1, y=-0.4), key(3, z=1.16, x=-0.6, y=-0.5), key(4.3, z=1.16, x=-0.8, y=-0.5), key(6.6, z=1.08, x=-1.1, y=-0.4)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_river_bg.jpg", "z": -100},
        {"id": "glitter0", "sprite": "task_eject_river_glitter.png", "z": -60, "x": 0.95, "y": -0.52, "s": 1.66667, "flip": 1, "a": 0.3, "wobble": [{"p": "a", "amp": 0.28, "f": 0.62, "ph": 0}, {"p": "x", "amp": 0.05, "f": 0.372, "ph": 0}]},
        {"id": "glitter1", "sprite": "task_eject_river_glitter.png", "z": -59, "x": 0.97, "y": -0.52, "s": 1.66667, "flip": -1, "a": 0.3, "wobble": [{"p": "a", "amp": 0.28, "f": 0.83, "ph": 2.4}, {"p": "x", "amp": 0.05, "f": 0.498, "ph": 2.4}]},
        {"id": "mist0", "sprite": "task_eject_mist.png", "z": -50, "x": -3.6, "y": 0.05, "s": 1.3, "a": 0.3, "tint": "#a8d8f0", "wobble": [{"p": "x", "amp": 0.4, "f": 0.06, "ph": 0}]},
        {"id": "mist1", "sprite": "task_eject_mist.png", "z": -50, "x": 0.2, "y": 0.12, "s": 1.2, "a": 0.26, "tint": "#a8d8f0", "wobble": [{"p": "x", "amp": 0.4, "f": 0.08, "ph": 1}]},
        {"id": "reedsL", "sprite": "task_eject_river_reeds.png", "z": 40, "x": -5.65, "y": -3.05, "pivot": [0.5, 0.06], "s": 1.63636, "depth": 1.3, "wobble": [{"p": "rot", "amp": 1.1, "f": 0.24}]},
        {"id": "fish", "sprite": "task_eject_fish.png", "z": -40, "s": 0.85, "wobble": [{"p": "sx", "amp": 0.1, "f": 7, "t0": 2.55, "t1": 3.25}],
         "keys": [key(0, "hold", x=1.6, y=-0.72, rot=-50, a=0), key(2.6, "hold", x=1.6, y=-0.72, rot=-50, a=1),
                  key(3.2, "lin", x=0.65, y=-0.72, rot=52, arc=0.95), key(3.21, "hold", a=0)]},
        {"id": "deer",
         "keys": [key(0, "hold", x=-2.2, y=-1.86, sx=1, sy=1), key(4.38, "hold", x=-2.2, y=-1.86, sx=1, sy=1), key(4.5, "out", sx=1.03, sy=0.95),
                  key(4.62, x=-2.2, sx=1, sy=1), key(5.2, "lin", x=-5.2, y=-1.86, arc=0.9), key(5.8, "lin", x=-8.2, y=-1.86, arc=0.8)]},
        {"id": "dshadow", "sprite": "task_eject_glow.png", "z": -6, "sx": 1.95, "sy": 0.24, "tint": "#020608",
         "keys": [key(0, "hold", x=-2.18, y=-1.87, a=0.8, s=1), key(4.62, "hold", x=-2.18, a=0.8, s=1), key(4.91, "lin", x=-3.7, a=0.35, s=0.8),
                  key(5.2, "lin", x=-5.2, a=0.8, s=1), key(5.5, "lin", x=-6.7, a=0.35, s=0.8), key(5.8, "lin", x=-8.2, a=0.8, s=1)]},
        {"id": "deer_body", "parent": "deer", "z": -5, "sprite": "task_eject_deer_body.png", "pivot": [0.40758, 0.0171], "x": 0, "y": 0, "s": 1, "wobble": [{"p": "sy", "amp": 0.006, "f": 0.55}],
         "keys": [key(0, "hold", a=1), key(4.38, "hold", a=0)]},
        {"id": "deer_head0", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head0.png", "pivot": [0.88598, 0.76339], "x": -0.315, "y": 0.765, "s": 1, "wobble": [{"p": "rot", "amp": 1.6, "f": 0.85, "t0": 0, "t1": 3.2}, {"p": "rot", "amp": 0.7, "f": 2.3, "t0": 0, "t1": 3.2}],
         "keys": [key(0, "hold", a=1), key(3.25, "hold", a=0), key(0, "hold", rot=0), key(3.25, "lin", rot=0)]},
        {"id": "deer_head1", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head1.png", "pivot": [0.90508, 0.71351], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.25, "hold", a=1), key(3.285, "hold", a=0), key(3.25, "hold", rot=3.5), key(3.285, "lin", rot=-3.5)]},
        {"id": "deer_head2", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head2.png", "pivot": [0.90548, 0.62676], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.285, "hold", a=1), key(3.315, "hold", a=0), key(3.285, "hold", rot=3.5), key(3.315, "lin", rot=-3.5)]},
        {"id": "deer_head3", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head3.png", "pivot": [0.90921, 0.35455], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.315, "hold", a=1), key(3.345, "hold", a=0), key(3.315, "hold", rot=3.5), key(3.345, "lin", rot=-3.5)]},
        {"id": "deer_head4", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head4.png", "pivot": [0.8942, 0.24667], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.345, "hold", a=1), key(3.375, "hold", a=0), key(3.345, "hold", rot=3.5), key(3.375, "lin", rot=-3.5)]},
        {"id": "deer_head5", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head5.png", "pivot": [0.88495, 0.2], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.375, "hold", a=1), key(3.405, "hold", a=0), key(3.375, "hold", rot=3.5), key(3.405, "lin", rot=-3.5)]},
        {"id": "deer_head6", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head6.png", "pivot": [0.85801, 0.17619], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.405, "hold", a=1), key(3.435, "hold", a=0), key(3.405, "hold", rot=3.5), key(3.435, "lin", rot=-3.5)]},
        {"id": "deer_head7", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head7.png", "pivot": [0.82318, 0.16667], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.435, "hold", a=1), key(3.47, "hold", a=0), key(3.435, "hold", rot=3.5), key(3.47, "lin", rot=-3.5)]},
        {"id": "deer_head8", "parent": "deer", "z": -4, "sprite": "task_eject_deer_head8.png", "pivot": [0.75656, 0.16592], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.47, "hold", a=1), key(3.92, "hold", a=0), key(4.29, "hold", a=1), key(4.38, "hold", a=0),
                  key(3.47, "hold", rot=4), key(3.57, "out", rot=-5), key(3.71, rot=1.2), key(3.92, rot=0), key(4.29, "hold", rot=0),
                  key(4.38, "out", rot=-6)]},
        {"id": "deer_look", "parent": "deer", "z": -4, "sprite": "task_eject_deer_look.png", "pivot": [0.72752, 0.16667], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(3.92, "hold", a=1), key(4.29, "hold", a=0), key(3.92, "hold", rot=2), key(4, "out", rot=-1.2),
                  key(4.12, rot=0), key(4.29, "hold", rot=0)]},
        {"id": "deer_lid", "parent": "deer", "z": -3, "sprite": "task_eject_deer_lid.png", "pivot": [1.31923, -3.76667], "x": -0.315, "y": 0.765, "s": 1,
         "keys": [key(0, "hold", a=0), key(4.1, "hold", a=1), key(4.18, "hold", a=0), key(3.92, "hold", rot=2), key(4, "out", rot=-1.2),
                  key(4.12, rot=0), key(4.29, "hold", rot=0)]},
        {"id": "deer_duck", "parent": "deer", "z": -4, "sprite": "task_eject_deer_duck.png", "pivot": [0.59167, 0.01289], "x": 0, "y": 0, "s": 1,
         "keys": [key(0, "hold", a=0), key(4.38, "hold", a=1), key(4.6, "hold", a=0)]},
        {"id": "deer_leap1", "parent": "deer", "z": -4, "sprite": "task_eject_deer_leap1.png", "pivot": [0.52992, -0.07041], "x": 0, "y": 0, "s": 1.25,
         "keys": [key(0, "hold", a=0), key(4.6, "hold", a=1), key(4.7, "hold", a=0), key(5.27, "hold", a=1), key(5.35, "hold", a=0)]},
        {"id": "deer_leap2", "parent": "deer", "z": -4, "sprite": "task_eject_deer_leap2.png", "pivot": [0.51517, -0.28884], "x": 0, "y": 0, "s": 1.25,
         "keys": [key(0, "hold", a=0), key(4.7, "hold", a=1), key(4.79, "hold", a=0), key(5.35, "hold", a=1), key(5.42, "hold", a=0)]},
        {"id": "deer_leap3", "parent": "deer", "z": -4, "sprite": "task_eject_deer_leap3.png", "pivot": [0.50511, -0.59701], "x": 0, "y": 0, "s": 1.25,
         "keys": [key(0, "hold", a=0), key(4.79, "hold", a=1), key(4.98, "hold", a=0), key(5.42, "hold", a=1), key(5.6, "hold", a=0)]},
        {"id": "deer_leap4", "parent": "deer", "z": -4, "sprite": "task_eject_deer_leap4.png", "pivot": [0.59196, -0.28086], "x": 0, "y": 0, "s": 1.25,
         "keys": [key(0, "hold", a=0), key(4.98, "hold", a=1), key(5.08, "hold", a=0), key(5.6, "hold", a=1), key(5.7, "hold", a=0)]},
        {"id": "deer_leap5", "parent": "deer", "z": -4, "sprite": "task_eject_deer_leap5.png", "pivot": [0.63739, 0.00112], "x": 0, "y": 0, "s": 1.25,
         "keys": [key(0, "hold", a=0), key(5.08, "hold", a=1), key(5.27, "hold", a=0), key(5.7, "hold", a=1)]},
    ],
    "player": {"keys": [key(0, "lin", x=0, y=0, s=1)]},
    "emitters": [
        em("task_eject_streak.png", -30, t0=0, t1=6.6, rate=16, area=[-6.5, -0.85, 1.2, 0], vel=[1, 0, 1.7, 0], life=[1, 1.6], size=[0.18, 0.34], tint="#a8d4ee", a=0.34, stretch=True),
        em("task_eject_streak.png", -29, t0=0, t1=6.6, rate=13, area=[2.1, -1.75, 2.9, -1.35], vel=[0.1, -1.6, 0.3, -1], acc=[0, -3.2], life=[0.45, 0.85], size=[0.2, 0.42], tint="#e4f6ff", a=0.24, stretch=True),
        em("task_eject_streak.png", -29, t0=0, t1=6.6, rate=13, area=[2.8, -1.45, 3.6, -0.95], vel=[0.1, -1.5, 0.3, -0.9], acc=[0, -3.2], life=[0.45, 0.85], size=[0.2, 0.42], tint="#e4f6ff", a=0.24, stretch=True),
        em("task_eject_streak.png", -29, t0=0, t1=6.6, rate=11, area=[3.6, -0.95, 4.7, -0.45], vel=[0.05, -1.3, 0.2, -0.8], acc=[0, -3.2], life=[0.45, 0.85], size=[0.2, 0.42], tint="#e4f6ff", a=0.24, stretch=True),
        em("task_eject_puff.png", 21, t0=0, t1=6.6, rate=6.5, area=[2.7, -2.95, 4.6, -2.45], vel=[-0.1, 0.35, 0.4, 0.95], drag=0.5, life=[1.5, 2.5], size=[0.7, 1.3], grow=0.3, tint="#cfe6f2", a=0.26),
        em("task_eject_leuchtkaefer.png", -20, t0=0, t1=6.6, rate=2.2, area=[-6, -0.2, 3, 1.1], vel=[-0.2, -0.1, 0.2, 0.15], life=[2, 4], size=[0.15, 0.25], a=1),
        em("task_eject_leuchtkaefer.png", 15, t0=0, t1=6.6, rate=1.3, area=[-5.5, -2.3, 1.2, -1], vel=[-0.15, -0.05, 0.15, 0.2], life=[2, 4], size=[0.12, 0.2], a=1),
        em("task_eject_river_ring.png", -41, t0=0, t1=3.2, rate=1.7, area=[-3.34, -2.03, -3.26, -2], size=[0.16, 0.24], grow=1.3, life=[0.9, 1.3], tint="#d6ecfa", a=0.75),
        burst("task_eject_river_ring.png", -41, 3.35, 2, area=[-3.36, -2.03, -3.2, -2], size=[0.12, 0.2], grow=1.5, life=[0.9, 1.3], tint="#d6ecfa", a=0.75),
        burst("task_eject_droplet.png", -3, 3.33, 5, area=[-3.35, -1.9, -3.2, -1.7], vel=[-0.5, 0.1, 0.1, 0.8], acc=[0, -8], life=[0.4, 0.7], size=[0.05, 0.1], tint="#dff2ff", a=1, stretch=True),
        burst("task_eject_droplet.png", -39, 2.6, 12, area=[1.5, -0.76, 1.7, -0.68], vel=[-0.9, 0.9, 0.7, 2.4], acc=[0, -8], life=[0.4, 0.7], size=[0.05, 0.1], tint="#dff2ff", a=1, stretch=True),
        burst("task_eject_river_ring.png", -41, 2.6, 2, area=[1.56, -0.75, 1.64, -0.7], size=[0.25, 0.35], grow=1.4, life=[0.9, 1.3], tint="#d6ecfa", a=0.75),
        burst("task_eject_droplet.png", -39, 3.2, 13, area=[0.55, -0.76, 0.75, -0.68], vel=[-0.9, 0.9, 0.9, 2.6], acc=[0, -8], life=[0.4, 0.7], size=[0.05, 0.1], tint="#dff2ff", a=1, stretch=True),
        burst("task_eject_river_ring.png", -41, 3.2, 2, area=[0.6, -0.75, 0.7, -0.7], size=[0.25, 0.4], grow=1.5, life=[0.9, 1.3], tint="#d6ecfa", a=0.75),
        burst("task_eject_leaf.png", -3, 4.62, 7, area=[-2.5, -1.85, -1.7, -1.75], vel=[0.2, 0.6, 1.4, 1.8], acc=[0, -5], drag=0.6, life=[0.5, 0.9], size=[0.07, 0.12], spin=[-400, 400], rot=[0, 360], tint="#7fb060", a=1),
        burst("task_eject_leaf.png", -3, 5.2, 7, area=[-5.6, -1.85, -4.9, -1.75], vel=[-0.6, 0.5, 0.9, 1.5], acc=[0, -5], drag=0.6, life=[0.5, 0.9], size=[0.07, 0.12], spin=[-400, 400], rot=[0, 360], tint="#7fb060", a=1),
    ],
    "events": [ev(0, sound="rush", vol=0.25), ev(2.6, sound="splash", vol=0.35), ev(3.2, sound="splash", vol=0.3), ev(4.3, sound="twig", vol=0.5),
               ev(4.45, sound="whoosh", vol=0.3)],
})


# ============================================================================ Park (Moonlight Carnival)
import math as _m


def _rot(x, y, deg):
    a = _m.radians(deg)
    return x * _m.cos(a) - y * _m.sin(a), x * _m.sin(a) + y * _m.cos(a)


# ---------------------------------------------------------------------------- Park: Menschenkanone
# Der Spieler steckt schon im Rohr, nur der Kopf schaut heraus und zappelt. Ein Streichholz, die
# Zuendschnur brennt knisternd herunter, die Kanone zittert - BUMM: Blitz, Rauch, Konfetti, das Rohr
# springt zurueck, der Spieler fliegt in hohem Bogen zum Mond und wird ein Punkt davor. Ein Funkeln.
SCENES.append({
    "id": "cannon", "map": "park", "title": "Menschenkanone", "length": 7, "text": [1.2, 2.5], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.2, x=1.2, y=-0.1), key(2.5, z=1.24, x=1.1, y=0), key(2.7, "hold", z=1.24, x=1.1, y=0),
               key(4.3, z=1.25, x=-2.3, y=1.1), key(7, z=1.22, x=-2.1, y=1)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_pk_fair_bg.jpg", "z": -100},
        {"id": "moonGlow", "sprite": "task_eject_glow_s.png", "z": -90, "x": -4.05, "y": 1.86, "tint": "#fff4c8",
         "keys": [key(0, "hold", a=0, s=0.8984), key(4.3, "hold", a=0, s=0.8984), key(4.42, "out", a=0.95, s=2.875), key(5.4, a=0, s=1.7969)]},
        {"id": "cartSh", "sprite": "task_eject_glow_s.png", "z": 1, "sx": 3.4, "sy": 0.55, "tint": "#0c0518", "x": 2.45, "y": -1.3, "a": 0.55, "s": 1.7969},
        {"id": "barrel", "z": 5, "x": 2.3, "y": -0.05, "rot": -27, "wobble": [{"p": "rot", "amp": 1.4, "f": 14, "t0": 2.1, "t1": 2.7}],
         "keys": [key(0, x=2.3, y=-0.05), key(2.7, "hold", x=2.3, y=-0.05), key(2.8, "out", x=2.62, y=-0.21), key(3.05, x=2.3, y=-0.05, e="out")]},
        {"id": "tube", "z": 5, "sprite": "task_eject_pk_rohr.png", "pivot": [0.64286, 0.47111], "s": 1.13653, "x": 0, "y": 0, "parent": "barrel"},
        {"id": "mouth", "z": -1, "sprite": "task_eject_pk_rohr_mund.png", "pivot": [5.9, 0.5], "s": 1.12903, "x": 0, "y": 0, "parent": "barrel"},
        {"id": "spark", "sprite": "task_eject_glow_s.png", "parent": "barrel", "z": 7, "s": 1.4375, "tint": "#ffb040", "flicker": {"amp": 0.6, "f": 11},
         "keys": [key(0, "hold", a=0, x=1.01, y=0.25), key(1.05, "hold", a=1), key(1.4375, "lin", x=0.91, y=0.47), key(1.825, "lin", x=0.73, y=0.59),
                  key(2.2125, "lin", x=0.51, y=0.57), key(2.6, "lin", x=0.31, y=0.43), key(2.68, "hold", a=0)]},
        {"id": "cart", "z": 6, "sprite": "task_eject_pk_lafette.png", "pivot": [0.37888, 0.85765], "s": 1.16386, "x": 2.3, "y": -0.05, "wobble": [{"p": "x", "amp": 0.02, "f": 13, "t0": 2.1, "t1": 2.7}, {"p": "rot", "amp": 2, "f": 9, "t0": 2.7, "t1": 3.3}]},
        {"id": "shot",
         "keys": [key(0, x=0.3487, y=0.94424, rot=-27, s=1), key(2.7, "hold", x=0.3487, y=0.94424, rot=-27, s=1),
                  key(4.3, "out", x=-4.05, y=1.86, rot=1053, s=0.07, arc=0.9)]},
        {"id": "sparkCore", "sprite": "task_eject_glow_s.png", "z": 8, "sx": 0.26, "sy": 0.26, "tint": "#fff6d0", "x": 0, "y": 0, "parent": "barrel", "s": 1.7969,
         "keys": [key(0, "hold", a=0, x=1.01, y=0.25), key(1.05, "hold", a=1), key(1.4375, "lin", x=0.91, y=0.47), key(1.825, "lin", x=0.73, y=0.59),
                  key(2.2125, "lin", x=0.51, y=0.57), key(2.6, "lin", x=0.31, y=0.43), key(2.68, "hold", a=0)]},
        {"id": "fuseLight", "sprite": "task_eject_glow_s.png", "z": 7, "sx": 2.2, "sy": 2.2, "tint": "#ff9a40", "x": 2.9, "y": 0.45, "flicker": {"amp": 0.6, "f": 11}, "s": 1.7969,
         "keys": [key(0, "hold", a=0), key(1.05, "hold", a=0), key(1.2, a=0.3), key(2.68, "hold", a=0.36), key(2.7, "hold", a=0)]},
        {"id": "ring", "sprite": "task_eject_ring.png", "z": 9, "x": 0.35, "y": 0.95, "tint": "#ffe0a8",
         "keys": [key(0, "hold", a=0, s=0.3), key(2.7, "hold", a=0.8, s=0.3), key(3.15, "out", a=0, s=3.4)]},
        {"id": "moonStar", "sprite": "task_eject_glow_s.png", "z": -89, "sx": 0.5, "sy": 0.5, "tint": "#ffffff", "x": -4.05, "y": 1.86, "s": 1.7969,
         "keys": [key(0, "hold", a=0, rot=0), key(4.36, "hold", a=1), key(4.95, a=0)]},
    ],
    "player": {"parent": "shot", "hide": 4.32, "wobble": [{"p": "rot", "amp": 7, "f": 1.3, "t0": 0, "t1": 2}, {"p": "x", "amp": 0.04, "f": 2.1, "t0": 0, "t1": 2}, {"p": "rot", "amp": 4, "f": 11, "t0": 2, "t1": 2.7}],
               "keys": [key(0, "lin", x=0.02, y=0, rot=90, s=0.78, sx=1, sy=1, flip=1), key(2.7, "hold", sx=1, sy=1),
                        key(2.78, "out", sx=0.75, sy=1.35), key(3.2, sx=1, sy=1)]},
    "emitters": [
        em("task_eject_mote.png", 8, t0=1.05, t1=2.65, rate=38, area=[3.0453, -0.20304, 3.4953, 0.24696], vel=[-0.8, 0.2, 0.8, 1.4], acc=[0, -3], life=[0.2, 0.45], size=[0.04, 0.09], tint="#ffcc60", a=1),
        burst("task_eject_cloud.png", 9, 2.7, 26, area=[0.0487, 0.64424, 0.6487, 1.24424], vel=[-2.2, -0.2, -0.3, 1.6], drag=1.4, life=[1.2, 2.4], size=[0.6, 1.3], grow=0.6, tint="#cfc6d0", a=0.7, spin=[-30, 30]),
        burst("task_eject_glow_s.png", 9, 2.7, 5, area=[0.1487, 0.74424, 0.5487, 1.14424], vel=[-1, -0.3, 0, 0.8], life=[0.2, 0.35], size=[1, 1.6], tint="#ffb050", a=0.9),
        burst("task_eject_pk_konfetti.png", 10, 2.72, 21, area=[0.1487, 0.74424, 0.5487, 1.14424], vel=[-3.4, 0.4, -0.4, 3.6], acc=[0, -2.2], drag=0.9, life=[2.2, 3.4], size=[0.09, 0.16], spin=[-500, 500], rot=[0, 360], tint="#e8404a", a=1),
        burst("task_eject_pk_konfetti.png", 10, 2.72, 21, area=[0.1487, 0.74424, 0.5487, 1.14424], vel=[-3.4, 0.4, -0.4, 3.6], acc=[0, -2.2], drag=0.9, life=[2.2, 3.4], size=[0.09, 0.16], spin=[-500, 500], rot=[0, 360], tint="#f0c040", a=1),
        burst("task_eject_pk_konfetti.png", 10, 2.72, 21, area=[0.1487, 0.74424, 0.5487, 1.14424], vel=[-3.4, 0.4, -0.4, 3.6], acc=[0, -2.2], drag=0.9, life=[2.2, 3.4], size=[0.09, 0.16], spin=[-500, 500], rot=[0, 360], tint="#40c0c0", a=1),
        burst("task_eject_pk_konfetti.png", 10, 2.72, 21, area=[0.1487, 0.74424, 0.5487, 1.14424], vel=[-3.4, 0.4, -0.4, 3.6], acc=[0, -2.2], drag=0.9, life=[2.2, 3.4], size=[0.09, 0.16], spin=[-500, 500], rot=[0, 360], tint="#f0f0e8", a=1),
        em("task_eject_cloud.png", 8, t0=1.05, t1=2.65, rate=7, area=[3.2, 0.75, 3.5, 1], vel=[-0.1, 0.3, 0.15, 0.6], life=[0.7, 1.2], size=[0.16, 0.28], grow=0.9, tint="#b8b0c8", a=0.35),
        em("task_eject_cloud.png", 9, t0=2.8, t1=4.6, rate=9, area=[0.25, 0.85, 0.5, 1.1], vel=[-0.4, 0.3, -0.1, 0.7], life=[1, 1.8], size=[0.25, 0.45], grow=0.9, tint="#c8c0d0", a=0.35),
    ],
    "events": [ev(1, sound="click", vol=0.5), ev(1.05, sound="sizzle", vol=0.45), ev(2.1, sound="creak", vol=0.3), ev(2.7, sound="boom", vol=1),
               ev(2.7, shake=[0.5, 0.13]), ev(2.7, flash=["#fff0c0", 0.6, 0.3]), ev(2.85, sound="whoosh", vol=0.7), ev(4.35, sound="chime", vol=0.6)],
})

# ---------------------------------------------------------------------------- Park: Riesenrad
# Ganz oben, das Rad steht. Die Gondel schaukelt sanft im Wind. Ein Knarzen, ein Bolzen springt mit
# Funken ab, die Gondel sackt schief - der Spieler schaut nach unten. Der zweite Bolzen: die Gondel
# stuerzt aus dem Bild, die Kamera faehrt zurueck, unten staubt es. Oben baumelt nichts mehr.
SCENES.append({
    "id": "ferris", "map": "park", "title": "Riesenrad", "length": 7.2, "text": [1, 2.4], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.55, x=-0.6, y=0.95), key(2.3, z=1.6, x=-0.6, y=0.95), key(3.3, "hold", z=1.6, x=-0.6, y=0.95),
               key(4.3, z=1.1, x=-0.4, y=-0.2), key(7.2, z=1.08, x=-0.3, y=-0.2)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_pk_rad_bg.jpg", "z": -100},
        {"id": "gon", "wobble": [{"p": "rot", "amp": 5, "f": 0.55, "t0": 0, "t1": 2.3}, {"p": "rot", "amp": 3, "f": 1.6, "t0": 2.45, "t1": 3.3}],
         "keys": [key(0, x=-0.6, y=1.6, rot=0), key(2.3, "hold", x=-0.6, y=1.6, rot=0), key(2.45, "out", y=1.5, rot=-15), key(2.9, rot=-8),
                  key(3.3, "hold", x=-0.6, y=1.5, rot=-8), key(4.2, "in", x=-0.1, y=-5.4, rot=-40)]},
        {"id": "gback", "z": -3, "sprite": "task_eject_pk_gondel_h.png", "pivot": [0.50235, 1.20134], "s": 1.25294, "x": 0, "y": 0, "parent": "gon"},
        {"id": "gfront", "z": 4, "sprite": "task_eject_pk_gondel_v.png", "pivot": [0.5, 0.90583], "s": 1.16098, "x": 0, "y": 0, "parent": "gon"},
        {"id": "pin", "sprite": "task_eject_glow_s.png", "z": 5, "x": -0.6, "y": 1.6, "s": 0.8984, "tint": "#ffd080",
         "keys": [key(0, "hold", a=0), key(2.35, "hold", a=0.9), key(2.6, a=0), key(3.25, "hold", a=0.9), key(3.5, a=0)]},
        {"id": "lamp0", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.85, "sy": 0.85, "tint": "#ffd890", "x": -1.687, "y": 1.457, "a": 0.34, "flicker": {"amp": 0.55, "f": 3.1}, "s": 1.7969},
        {"id": "lamp1", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.85, "sy": 0.85, "tint": "#ffb860", "x": -0.052, "y": 1.564, "a": 0.34, "flicker": {"amp": 0.55, "f": 2.3}, "s": 1.7969},
        {"id": "lamp2", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.85, "sy": 0.85, "tint": "#ffe0a0", "x": 1.5, "y": 1.037, "a": 0.34, "flicker": {"amp": 0.55, "f": 3.7}, "s": 1.7969},
        {"id": "lamp3", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.85, "sy": 0.85, "tint": "#ffb860", "x": -3.157, "y": 0.732, "a": 0.34, "flicker": {"amp": 0.55, "f": 2.7}, "s": 1.7969},
        {"id": "lamp4", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.85, "sy": 0.85, "tint": "#ffd890", "x": 2.732, "y": -0.043, "a": 0.34, "flicker": {"amp": 0.55, "f": 2.1}, "s": 1.7969},
        {"id": "lamp5", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.85, "sy": 0.85, "tint": "#ffe0a0", "x": -4.237, "y": -0.5, "a": 0.34, "flicker": {"amp": 0.55, "f": 3.3}, "s": 1.7969},
        {"id": "lamp6", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.85, "sy": 0.85, "tint": "#ffb860", "x": 3.457, "y": -1.513, "a": 0.34, "flicker": {"amp": 0.55, "f": 2.9}, "s": 1.7969},
        {"id": "lamp7", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.85, "sy": 0.85, "tint": "#ffd890", "x": -4.657, "y": -1.513, "a": 0.34, "flicker": {"amp": 0.55, "f": 2.4}, "s": 1.7969},
        {"id": "jahrmarkt", "sprite": "task_eject_glow_s.png", "z": -70, "sx": 9, "sy": 1.3, "tint": "#ff9a58", "x": -0.4, "y": -2.3, "a": 0.16, "flicker": {"amp": 0.25, "f": 1.3}, "s": 1.7969},
    ],
    "player": {"parent": "gon", "hide": 4.15, "wobble": [{"p": "x", "amp": 0.02, "f": 13, "t0": 2.9, "t1": 3.3}, {"p": "x", "amp": 0.03, "f": 14, "t0": 3.3, "t1": 4.15}],
               "keys": [key(0, "lin", x=0, y=-0.56, rot=0, s=0.55, sx=1, sy=1, flip=1), key(1.2, "hold", flip=-1), key(1.9, "hold", flip=1),
                        key(2.45, "hold", sx=1, sy=1), key(2.55, "out", sx=1.1, sy=0.9), key(2.7, sx=1, sy=1), key(3.3, "hold", y=-0.56),
                        key(3.6, "out", y=-0.53, sx=1.05, sy=1)]},
    "emitters": [
        burst("task_eject_mote.png", 6, 2.35, 16, area=[-0.7, 1.5, -0.5, 1.7], vel=[-1.6, -0.5, 1.6, 1.8], acc=[0, -6], life=[0.4, 0.8], size=[0.05, 0.1], tint="#ffd080", a=1),
        burst("task_eject_mote.png", 6, 3.25, 20, area=[-0.7, 1.5, -0.5, 1.7], vel=[-1.8, -0.5, 1.8, 2], acc=[0, -6], life=[0.4, 0.8], size=[0.05, 0.1], tint="#ffd080", a=1),
        burst("task_eject_cloud.png", 10, 4.25, 18, area=[-1.3, -3.6, 0.9, -3.3], vel=[-1, 0.4, 1, 1.6], drag=1.2, life=[1.2, 2], size=[0.6, 1.2], grow=0.6, tint="#a890c0", a=0.5),
        burst("task_eject_brocken.png", 6, 2.35, 1, area=[-0.6, 1.55, -0.6, 1.55], vel=[1.1, 1.8, 1.1, 1.8], acc=[0, -8], life=[1.4, 1.4], size=[0.1, 0.1], spin=[600, 600], tint="#ffe0a0", a=1),
        burst("task_eject_brocken.png", 6, 3.25, 1, area=[-0.6, 1.55, -0.6, 1.55], vel=[-1, 2, -1, 2], acc=[0, -8], life=[1.4, 1.4], size=[0.1, 0.1], spin=[-600, -600], tint="#ffe0a0", a=1),
        em("task_eject_cloud.png", -65, t0=0, t1=7.2, rate=1.1, area=[-6, -3, 5, -2.5], vel=[0.05, 0.1, 0.16, 0.22], life=[3, 4.5], size=[0.5, 1], grow=0.25, tint="#8a6aa8", a=0.16, fade=[0.3, 0.4]),
    ],
    "events": [ev(0, sound="rush", vol=0.2), ev(1.5, sound="creak", vol=0.5), ev(2.35, sound="click", vol=0.8), ev(2.35, sound="slam", vol=0.35),
               ev(2.4, shake=[0.3, 0.05]), ev(2.9, sound="creak", vol=0.7), ev(3.25, sound="click", vol=0.9), ev(3.3, sound="whoosh", vol=0.8),
               ev(4.25, sound="thud", vol=0.6), ev(4.25, shake=[0.35, 0.08]), ev(5.6, sound="creak", vol=0.25)],
})

# ---------------------------------------------------------------------------- Park: Wildwasserbahn
# Das Baumstammboot gleitet die Rinne entlang, das Wasser rauscht. An der Kante kippt es, haengt einen
# Moment - der Spieler hebt vom Sitz ab - und rauscht die Rutsche hinab. Riesige Gischt. Das Boot taucht
# wieder auf und schaukelt - leer.
SCENES.append({
    "id": "flume", "map": "park", "title": "Wildwasserbahn", "length": 7.2, "text": [1.2, 2.5], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.15, x=-1.2, y=0), key(2.7, z=1.18, x=0.6, y=-0.15), key(3.7, "out", z=1.14, x=2.1, y=-0.9),
               key(7.2, z=1.12, x=2.3, y=-0.9)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_pk_wasserbahn_bg.jpg", "z": -100},
        {"id": "boat", "wobble": [{"p": "y", "amp": 0.04, "f": 1.5, "t0": 0, "t1": 2.7}, {"p": "rot", "amp": 2.5, "f": 1.1, "t0": 0, "t1": 2.7}, {"p": "y", "amp": 0.05, "f": 0.8, "t0": 5.4, "t1": 7.2}, {"p": "rot", "amp": 4, "f": 0.6, "t0": 5.4, "t1": 7.2}],
         "keys": [key(0, "lin", x=-7, y=0.44, rot=0), key(2.7, "lin", x=1.2, y=0.44, rot=0), key(3, "out", x=1.55, y=0.44, rot=-14),
                  key(3.3, "hold", x=1.55, y=0.44, rot=-14), key(3.45, "in", x=2.05, y=-0.15, rot=-40), key(3.62, "lin", x=2.75, y=-1.3, rot=-58),
                  key(3.8, "lin", x=3.35, y=-2.15, rot=-28), key(4, "out", x=3.7, y=-3, rot=-12), key(4.9, "hold", x=3.9, y=-3, rot=0),
                  key(5.4, "out", x=3.95, y=-2.08, rot=6)]},
        {"id": "logBack", "z": -3, "sprite": "task_eject_pk_boot_h.png", "pivot": [0.5, 0.71569], "s": 1.42601, "x": 0, "y": 0, "parent": "boat"},
        {"id": "log", "z": 6, "sprite": "task_eject_pk_boot_v.png", "pivot": [0.50125, 0.46629], "s": 1.17699, "x": 0, "y": 0, "parent": "boat"},
        {"id": "rinne", "z": 8, "sprite": "task_eject_pk_rinne.png", "pivot": [0.5054, 0.48553], "s": 1.92382, "x": -2.3, "y": 0,
         "keys": [key(0, "hold", a=1)]},
        {"id": "poolFg", "z": 20, "sprite": "task_eject_pk_becken.png", "pivot": [0.54859, 0.51667], "s": 1.38998, "x": 4.4, "y": -2.6},
        {"id": "krone", "sprite": "task_eject_gischt.png", "z": 19, "x": 3.72, "y": -2.62, "pivot": [0.5, 0.05], "s": 1.6,
         "keys": [key(0, "hold", a=0, sx=0.6, sy=0.15), key(3.8, "hold", a=0.95, sx=0.6, sy=0.15), key(3.98, "out", sx=1, sy=1.12),
                  key(4.16, sx=1.1, sy=0.94), key(4.44, "in", sx=1.24, sy=0.3, a=0.8), key(4.56, a=0)]},
        {"id": "krone2", "sprite": "task_eject_gischt.png", "z": 18, "x": 3.9, "y": -2.46, "pivot": [0.5, 0.05], "s": 1,
         "keys": [key(0, "hold", a=0, sx=1, sy=0.1), key(5.05, "hold", a=0.85, sx=1.2, sy=0.1), key(5.25, "out", sx=1.5, sy=0.42),
                  key(5.55, "in", sx=1.75, sy=0.08), key(5.62, a=0)]},
        {"id": "zeltglut", "sprite": "task_eject_glow_s.png", "z": -90, "sx": 5.5, "sy": 2.6, "tint": "#ff9a50", "x": -1.75, "y": -1.3, "a": 0.16, "flicker": {"amp": 0.3, "f": 1.7}, "s": 1.7969},
        {"id": "schild", "sprite": "task_eject_glow_s.png", "z": -89, "sx": 3, "sy": 1.3, "tint": "#ffd080", "x": -2.3, "y": 1.48, "a": 0.22, "flicker": {"amp": 0.35, "f": 3.1}, "s": 1.7969},
    ],
    "player": {"parent": "boat", "hide": 3.82, "wobble": [{"p": "rot", "amp": 4, "f": 0.8, "t0": 0, "t1": 2.7}],
               "keys": [key(0, "lin", x=-0.15, y=0.3, rot=0, s=0.6, sx=1, sy=1, flip=1), key(3, "hold", flip=-1), key(3.25, "hold", flip=1),
                        key(3.3, "hold", y=0.3, rot=0, sx=1, sy=1), key(3.5, "out", y=0.8, rot=20, sx=0.88, sy=1.15)]},
    "emitters": [
        em("task_eject_regen.png", -30, t0=0, t1=7.2, rate=22, area=[-6.5, 0.26, 1, 0.46], vel=[2, 0, 3, 0], life=[0.6, 1.1], size=[0.22, 0.42], tint="#e4f6ff", a=0.65, stretch=True, fade=[0.2, 0.3]),
        em("task_eject_regen.png", -29, t0=0, t1=7.2, rate=26, area=[1.75, 0.1, 2.05, 0.24], vel=[1.55, -3, 1.75, -2.7], acc=[0.1, -0.9], life=[0.62, 0.74], size=[0.22, 0.42], tint="#e4f6ff", a=0.75, stretch=True, fade=[0.12, 0.15]),
        em("task_eject_cloud.png", -28, t0=0, t1=7.2, rate=9, area=[3.25, -2.25, 3.65, -2.05], vel=[-0.2, 0.1, 0.5, 0.5], life=[0.5, 0.9], size=[0.18, 0.36], grow=0.5, tint="#eaf8ff", a=0.5, fade=[0.1, 0.4]),
        em("task_eject_ring.png", -27, t0=0, t1=7.2, rate=3, area=[3.9, -2.2, 5.8, -1.8], life=[0.9, 1.4], size=[0.1, 0.2], grow=1.5, tint="#d8f0ff", a=0.5),
        em("task_eject_droplet.png", 9, t0=0, t1=3.4, rate=10, area=[-6, 0.3, 1.2, 0.4], vel=[0.6, 0.5, 1.4, 1.2], acc=[0, -7], life=[0.22, 0.36], size=[0.03, 0.06], tint="#e4f6ff", a=0.8),
        burst("task_eject_droplet.png", 22, 3.82, 44, area=[2.9, -2.4, 3.9, -2.2], vel=[-3, 2.6, 3, 7], acc=[0, -10], life=[0.6, 1.1], size=[0.05, 0.14], tint="#eaf8ff", a=0.95, stretch=True),
        burst("task_eject_cloud.png", 21, 3.82, 18, area=[2.7, -2.4, 4.1, -2], vel=[-1.5, 0.6, 1.5, 2.6], drag=1.3, life=[1, 1.9], size=[0.5, 1], grow=0.6, tint="#eaf6ff", a=0.45),
        burst("task_eject_ring.png", 17, 3.92, 2, area=[3.9, -2.16, 4.4, -2.02], life=[0.9, 1.6], size=[0.4, 0.6], grow=1.5, tint="#e4f6ff", a=0.8),
        burst("task_eject_droplet.png", 22, 5.12, 16, area=[3.2, -2.4, 4.6, -2.3], vel=[-1.6, 1.2, 1.6, 3.2], acc=[0, -10], life=[0.4, 0.7], size=[0.04, 0.1], tint="#eaf8ff", a=0.9, stretch=True),
        burst("task_eject_ring.png", -4, 5.4, 2, area=[3.9, -2.06, 4.2, -1.98], life=[0.9, 1.4], size=[0.9, 1.2], grow=0.9, tint="#e4f6ff", a=0.7),
    ],
    "events": [ev(0, sound="rush", vol=0.4), ev(2.9, sound="creak", vol=0.6), ev(3.3, sound="whoosh", vol=0.8), ev(3.82, sound="splash", vol=1),
               ev(3.82, shake=[0.45, 0.1]), ev(5.4, sound="splash", vol=0.3)],
})

# ---------------------------------------------------------------------------- Park: Geisterbahn
# Der Wagen rattert zum Tunnelende. Das Pappmache-Maul steht halb offen. Die Augen gluehen auf, das Maul
# reisst weit auf, Fledermaeuse flattern heraus - der Wagen ruckt hinein, das Maul klappt zu. Kauen.
# Ein Ruelpser - und der leere Wagen rollt rueckwaerts wieder heraus.
SCENES.append({
    "id": "ghosttrain", "map": "park", "title": "Geisterbahn", "length": 7, "text": [1, 2.4], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.12, x=-1.5, y=-0.4), key(2.4, z=1.15, x=0.6, y=-0.34), key(2.95, "out", z=1.17, x=1.3, y=-0.02),
               key(3.6, "lin", z=1.2, x=1.42, y=0.02), key(3.85, "out", z=1.25, x=1.5, y=-0.3), key(4.95, z=1.2, x=1.4, y=-0.3),
               key(5.2, "out", z=1.18, x=1.35, y=-0.05), key(6.2, z=1.17, x=1.2, y=-0.05), key(7, z=1.15, x=1, y=-0.34)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_pk_ghost_bg.jpg", "z": -100},
        {"id": "sign", "sprite": "task_eject_glow.png", "z": -70, "x": -2.72, "y": 1.19, "sx": 3.4, "sy": 1.1, "tint": "#5dff62", "a": 0.2, "flicker": {"amp": 0.9, "f": 3.1}},
        {"id": "flame0", "sprite": "task_eject_glow.png", "z": -70, "x": -5.35, "y": 0.76, "s": 1.1, "tint": "#6dff6a", "a": 0.42, "flicker": {"amp": 0.55, "f": 5}},
        {"id": "flame1", "sprite": "task_eject_glow.png", "z": -70, "x": 0.55, "y": 0.76, "s": 1.1, "tint": "#6dff6a", "a": 0.42, "flicker": {"amp": 0.55, "f": 5.7}},
        {"id": "throat", "sprite": "task_eject_glow.png", "z": -60, "x": 4.2, "y": -0.75, "sx": 4, "sy": 2.2, "tint": "#ff2a3a", "flicker": {"amp": 0.4, "f": 3},
         "keys": [key(0, a=0.12), key(2.6, "hold", a=0.12), key(2.8, a=0.45), key(3.75, "hold", a=0.45), key(3.8, a=0.06), key(4.95, "hold", a=0.06),
                  key(5.15, a=0.22)]},
        {"id": "car", "wobble": [{"p": "y", "amp": 0.03, "f": 7, "t0": 0, "t1": 2.4}, {"p": "y", "amp": 0.03, "f": 8, "t0": 5.2, "t1": 6.3}, {"p": "rot", "amp": 1, "f": 3.4, "t0": 0, "t1": 2.4}, {"p": "rot", "amp": 1.2, "f": 11, "t0": 2.75, "t1": 3.12}],
         "keys": [key(0, "lin", x=-7, y=-1.1, a=1), key(2.4, "out", x=-0.2), key(3.1, "hold", x=-0.2), key(3.65, "in", x=3.2), key(3.76, "hold", a=1),
                  key(3.77, "hold", a=0), key(5.15, "hold", a=0, x=3), key(5.16, "hold", a=1), key(6.3, "out", x=-0.6)]},
        {"id": "carShadow", "sprite": "task_eject_glow.png", "parent": "car", "z": -7, "x": 0, "y": -0.58, "sx": 1.5, "sy": 0.22, "tint": "#05030a", "a": 0.95},
        {"id": "mawBack", "z": -5, "sprite": "task_eject_pk_maw_back.png", "pivot": [1.12363, 0.12451], "s": 1.53846, "x": 6.5, "y": -1.12, "wobble": [{"p": "rot", "amp": 1.6, "f": 3.2, "t0": 4, "t1": 4.9}],
         "keys": [key(0, rot=-9), key(2.55, "hold", rot=-9), key(2.62, "out", rot=-7.5), key(2.75, "hold", rot=-7.5), key(2.95, "back", rot=-13.5),
                  key(3.5, "hold", rot=-13.5), key(3.6, "out", rot=-14.6), key(3.75, "in", rot=0), key(3.85, "out", rot=-1.5), key(3.95, rot=0),
                  key(4.95, "hold", rot=0), key(5.15, "out", rot=-13), key(6.2, "hold", rot=-13), key(6.45, "in", rot=-6)]},
        {"id": "gcarBack", "z": -3, "sprite": "task_eject_pk_ghostcar_back.png", "pivot": [0.53586, 0.35366], "s": 1.17647, "parent": "car"},
        {"id": "gcar", "z": 6, "sprite": "task_eject_pk_ghostcar.png", "pivot": [0.47588, 0.5914], "s": 1, "parent": "car"},
        {"id": "jaw", "z": 10, "sprite": "task_eject_pk_maw_jaw.png", "pivot": [0.58704, 0.48485], "s": 1, "x": 4.3, "y": -1.55, "wobble": [{"p": "y", "amp": 0.022, "f": 3.2, "ph": 3.1, "t0": 4, "t1": 4.9}]},
        {"id": "maw", "z": 12, "sprite": "task_eject_pk_maw_top.png", "pivot": [1.11984, 0.0477], "s": 1, "x": 6.5, "y": -1.12, "wobble": [{"p": "rot", "amp": 1.6, "f": 3.2, "t0": 4, "t1": 4.9}, {"p": "rot", "amp": 0.5, "f": 0.4, "t0": 0, "t1": 2.5}],
         "keys": [key(0, rot=-9), key(2.55, "hold", rot=-9), key(2.62, "out", rot=-7.5), key(2.75, "hold", rot=-7.5), key(2.95, "back", rot=-13.5),
                  key(3.5, "hold", rot=-13.5), key(3.6, "out", rot=-14.6), key(3.75, "in", rot=0), key(3.85, "out", rot=-1.5), key(3.95, rot=0),
                  key(4.95, "hold", rot=0), key(5.15, "out", rot=-13), key(6.2, "hold", rot=-13), key(6.45, "in", rot=-6)]},
        {"id": "eye0", "sprite": "task_eject_glow.png", "parent": "maw", "z": 13, "x": -3.62, "y": 1.655, "s": 0.8, "tint": "#ff3030", "flicker": {"amp": 0.3, "f": 5},
         "keys": [key(0, "hold", a=0), key(2.55, "hold", a=0), key(2.75, a=0.75), key(6.4, a=0.75), key(7, a=0.25)]},
        {"id": "eye1", "sprite": "task_eject_glow.png", "parent": "maw", "z": 13, "x": -2.9, "y": 1.585, "s": 1, "tint": "#ff3030", "flicker": {"amp": 0.3, "f": 6},
         "keys": [key(0, "hold", a=0), key(2.55, "hold", a=0), key(2.75, a=0.75), key(6.4, a=0.75), key(7, a=0.25)]},
        {"id": "pupil0", "sprite": "task_eject_pk_maw_pupil.png", "parent": "maw", "z": 14, "s": 0.92,
         "keys": [key(0, x=-3.7, y=1.679), key(1.6, x=-3.7, y=1.639), key(2.4, x=-3.692, y=1.607), key(2.62, x=-3.636, y=1.671),
                  key(2.95, x=-3.692, y=1.599), key(3.15, x=-3.692, y=1.591), key(3.62, x=-3.62, y=1.559), key(4.95, x=-3.604, y=1.623),
                  key(5.3, x=-3.66, y=1.567), key(6.2, x=-3.7, y=1.615), key(6.7, x=-3.62, y=1.655)]},
        {"id": "pupil1", "sprite": "task_eject_pk_maw_pupil.png", "parent": "maw", "z": 14, "s": 1.18,
         "keys": [key(0, x=-3, y=1.615), key(1.6, x=-3, y=1.565), key(2.4, x=-2.99, y=1.525), key(2.62, x=-2.92, y=1.605),
                  key(2.95, x=-2.99, y=1.515), key(3.15, x=-2.99, y=1.505), key(3.62, x=-2.9, y=1.465), key(4.95, x=-2.88, y=1.545),
                  key(5.3, x=-2.95, y=1.475), key(6.2, x=-3, y=1.535), key(6.7, x=-2.9, y=1.585)]},
        {"id": "lid0", "z": 14, "sprite": "task_eject_pk_maw_lid.png", "pivot": [0.47263, 0.96075], "s": 0.95, "parent": "maw", "x": -3.7, "y": 1.995,
         "keys": [key(0, "hold", sy=1.05), key(1.28, "hold", sy=1.05), key(1.36, "in", sy=1.85), key(1.5, "out", sy=1.05), key(2.55, "hold", sy=1.05),
                  key(2.7, "back", sy=0.42), key(3.6, "hold", sy=0.42), key(3.75, "in", sy=1.55), key(4, sy=1.25), key(4.95, "hold", sy=1.25),
                  key(5.12, "out", sy=0.55), key(6.2, "hold", sy=0.55), key(6.5, sy=1.15), key(6.72, "hold", sy=1.15), key(6.8, "in", sy=1.85),
                  key(6.94, "out", sy=1.15)]},
        {"id": "lid1", "z": 15, "sprite": "task_eject_pk_maw_lid.png", "pivot": [0.47263, 0.96075], "s": 1.25, "parent": "maw", "x": -2.98, "y": 2.03,
         "keys": [key(0, "hold", sy=1.05), key(1.28, "hold", sy=1.05), key(1.36, "in", sy=1.85), key(1.5, "out", sy=1.05), key(2.55, "hold", sy=1.05),
                  key(2.7, "back", sy=0.42), key(3.6, "hold", sy=0.42), key(3.75, "in", sy=1.55), key(4, sy=1.25), key(4.95, "hold", sy=1.25),
                  key(5.12, "out", sy=0.55), key(6.2, "hold", sy=0.55), key(6.5, sy=1.15), key(6.72, "hold", sy=1.15), key(6.8, "in", sy=1.85),
                  key(6.94, "out", sy=1.15)]},
        {"id": "bat0", "sprite": "task_eject_pk_bat.png", "z": 15, "wobble": [{"p": "sy", "amp": 0.48, "f": 5.2, "t0": 2.8, "t1": 4.2}, {"p": "y", "amp": 0.06, "f": 5.2, "ph": 1.6, "t0": 2.8, "t1": 4.2}],
         "keys": [key(0, "hold", a=0, x=3.1, y=-0.55, s=0.45, rot=0), key(2.86, "hold", a=1, x=3.1, y=-0.55, s=0.45, rot=0),
                  key(3.2, "out", x=0.6, y=0.75, s=0.93, rot=8), key(3.95, "in", x=-4.2, y=1.7, s=2.14285, rot=-6), key(3.97, "hold", a=0)]},
        {"id": "bat1", "sprite": "task_eject_pk_bat.png", "z": 16, "wobble": [{"p": "sy", "amp": 0.48, "f": 4.6, "t0": 2.8, "t1": 4.2}, {"p": "y", "amp": 0.06, "f": 4.6, "ph": 1.6, "t0": 2.8, "t1": 4.2}],
         "keys": [key(0, "hold", a=0, x=3.1, y=-0.55, s=0.45, rot=0), key(2.91, "hold", a=1, x=3.1, y=-0.55, s=0.45, rot=0),
                  key(3.25, "out", x=0.9, y=-0.2, s=1.178, rot=3), key(4, "in", x=-4.8, y=-0.1, s=2.71428, rot=-2), key(4.02, "hold", a=0)]},
        {"id": "bat2", "sprite": "task_eject_pk_bat.png", "z": 17, "wobble": [{"p": "sy", "amp": 0.48, "f": 6, "t0": 2.8, "t1": 4.2}, {"p": "y", "amp": 0.06, "f": 6, "ph": 1.6, "t0": 2.8, "t1": 4.2}],
         "keys": [key(0, "hold", a=0, x=3.1, y=-0.55, s=0.45, rot=0), key(2.96, "hold", a=1, x=3.1, y=-0.55, s=0.45, rot=0),
                  key(3.3, "out", x=1.3, y=0.35, s=0.744, rot=-2), key(4.05, "in", x=-2.6, y=2.4, s=1.71428, rot=2), key(4.07, "hold", a=0)]},
        {"id": "bat3", "sprite": "task_eject_pk_bat.png", "z": 18, "wobble": [{"p": "sy", "amp": 0.48, "f": 4.2, "t0": 2.8, "t1": 4.2}, {"p": "y", "amp": 0.06, "f": 4.2, "ph": 1.6, "t0": 2.8, "t1": 4.2}],
         "keys": [key(0, "hold", a=0, x=3.1, y=-0.55, s=0.45, rot=0), key(2.88, "hold", a=1, x=3.1, y=-0.55, s=0.45, rot=0),
                  key(3.22, "out", x=0.3, y=-0.75, s=1.488, rot=-7), key(3.97, "in", x=-5.6, y=-1.3, s=3.42857, rot=6), key(3.99, "hold", a=0)]},
    ],
    "player": {"parent": "car", "hide": 3.77, "wobble": [{"p": "y", "amp": 0.03, "f": 7, "t0": 0, "t1": 2.4}, {"p": "x", "amp": 0.025, "f": 14, "t0": 2.75, "t1": 3.1}],
               "keys": [key(0, "lin", x=-0.2, y=0.3, s=0.62, sx=1, sy=1, flip=1), key(2.6, "hold", flip=-1), key(2.95, "hold", flip=1),
                        key(3.05, sx=1, sy=1), key(3.15, "out", sx=1.12, sy=0.88), key(3.3, sx=1, sy=1)]},
    "emitters": [
        burst("task_eject_pk_bat.png", 14, 2.85, 7, area=[2.6, -1, 3.6, 0], vel=[-4.2, 0.4, -2, 2.6], life=[1.2, 1.9], size=[0.3, 0.5], spin=[-60, 60], a=1),
        burst("task_eject_puff.png", 16, 2.62, 5, area=[2, 0.72, 2.35, 0.95], vel=[-1.3, 0.1, -0.3, 0.6], drag=1.2, life=[0.7, 1.2], size=[0.25, 0.45], grow=0.8, tint="#c4d6b4", a=0.55),
        burst("task_eject_puff.png", 11, 3.76, 12, area=[2.2, -1.25, 5, -1], vel=[-1, 0.2, 0.6, 1], drag=1.4, life=[0.6, 1.1], size=[0.3, 0.6], grow=0.8, tint="#d8c8b8", a=0.45),
        burst("task_eject_puff.png", 16, 4.25, 4, area=[2.05, 0.1, 2.25, 0.25], vel=[-0.9, 0.1, -0.2, 0.4], drag=1.2, life=[0.6, 1], size=[0.18, 0.32], grow=0.8, tint="#c4d6b4", a=0.45),
        burst("task_eject_puff.png", 14, 5.1, 13, area=[2.2, -1.2, 2.8, -0.6], vel=[-1.9, -0.2, -0.4, 0.8], drag=1.4, life=[1, 1.8], size=[0.5, 1], grow=0.7, tint="#8fc86e", a=0.5),
        em("task_eject_puff.png", 20, t0=0, t1=7, rate=2.4, area=[-6, -2.5, 5.5, -2.2], vel=[-0.2, 0.02, 0.2, 0.12], life=[2.5, 4], size=[1.2, 2.2], tint="#7a58b8", a=0.16),
    ],
    "events": [ev(0.2, sound="clack", vol=0.35), ev(0.6, sound="clack", vol=0.35), ev(1, sound="clack", vol=0.35), ev(1.4, sound="clack", vol=0.35),
               ev(1.8, sound="clack", vol=0.35), ev(2.2, sound="clack", vol=0.35), ev(5.3, sound="clack", vol=0.35), ev(5.7, sound="clack", vol=0.35),
               ev(6.1, sound="clack", vol=0.35), ev(2.6, sound="growl", vol=0.5), ev(2.85, sound="whoosh", vol=0.4), ev(3.1, sound="roar", vol=0.7),
               ev(3.75, sound="slam", vol=1), ev(3.75, shake=[0.4, 0.12]), ev(4, sound="grind", vol=0.5), ev(5.05, sound="growl", vol=0.35),
               ev(6.45, sound="slam", vol=0.4)],
})

# ---------------------------------------------------------------------------- Park: Looping
# Die Kette klackert, der Wagen schiesst in den Looping - und hebt oben ab: kopfueber verlaesst er die
# Schiene, trudelt ueber den Park davon und wird ein funkelnder Punkt am Himmel.
SCENES.append({
    "id": "loop", "map": "park", "title": "Looping", "length": 7, "text": [1, 2.4], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.1, x=-1.5, y=-0.4), key(2, z=1.1, x=0.2, y=0), key(3, z=1.1, x=0.2, y=0.3), key(4.6, z=1.08, x=-2.3, y=1.1),
               key(7, z=1.06, x=-2.2, y=1)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_pk_looping_bg.jpg", "z": -100},
        {"id": "car",
         "keys": [key(0, "lin", x=-7, y=-1.2, rot=0, s=1, a=1), key(2, "in", x=0.3, y=-1.2, rot=0), key(2.125, "lin", x=0.874, y=-1.086, rot=22.5),
                  key(2.25, "lin", x=1.361, y=-0.761, rot=45), key(2.375, "lin", x=1.686, y=-0.274, rot=67.5), key(2.5, "lin", x=1.8, y=0.3, rot=90),
                  key(2.625, "lin", x=1.686, y=0.874, rot=112.5), key(2.75, "lin", x=1.361, y=1.361, rot=135),
                  key(2.875, "lin", x=0.874, y=1.686, rot=157.5), key(3, "lin", x=0.3, y=1.8, rot=180, s=1),
                  key(4.6, "out", x=-4.2, y=1.7, rot=900, s=0.1, a=1), key(4.68, a=0)]},
        {"id": "coaster_b", "z": -3, "sprite": "task_eject_pk_wagen_h.png", "pivot": [0.62983, 0.17083], "s": 1.4252, "x": 0, "y": 0.07, "parent": "car"},
        {"id": "coaster", "z": 6, "sprite": "task_eject_pk_wagen_v.png", "pivot": [0.48639, 0.51519], "s": 1.28384, "x": 0, "y": 0.07, "parent": "car"},
        {"id": "scheinwerfer", "sprite": "task_eject_glow_s.png", "z": 7, "sx": 0.75, "sy": 0.75, "tint": "#ffe8a8", "x": 0.8, "y": -0.01, "parent": "car", "a": 0.55, "flicker": {"amp": 0.15, "f": 9}, "s": 1.7969},
        {"id": "twinkle", "sprite": "task_eject_glow_s.png", "z": -50, "sx": 1, "sy": 1, "tint": "#fff4c8", "x": -4.2, "y": 1.7,
         "keys": [key(0, "hold", a=0, s=0.7188), key(4.6, "hold", a=0, s=0.7188), key(4.72, "out", a=0.95, s=1.7969), key(5.5, a=0, s=1.2578)]},
        {"id": "strahl_w", "sprite": "task_eject_glow_s.png", "z": -49, "sx": 1, "sy": 1, "tint": "#fffbe8", "x": -4.2, "y": 1.7, "s": 1.7969,
         "keys": [key(0, "hold", a=0, sx=0.2, sy=0.1), key(4.58, "hold", a=0, sx=0.2, sy=0.1), key(4.74, "out", a=1, sx=2.4, sy=0.13),
                  key(5.35, "in", a=0, sx=0.5, sy=0.05)]},
        {"id": "strahl_s", "sprite": "task_eject_glow_s.png", "z": -49, "sx": 1, "sy": 1, "tint": "#fffbe8", "x": -4.2, "y": 1.7, "s": 1.7969,
         "keys": [key(0, "hold", a=0, sx=0.1, sy=0.2), key(4.6, "hold", a=0, sx=0.1, sy=0.2), key(4.76, "out", a=1, sx=0.13, sy=2),
                  key(5.3, "in", a=0, sx=0.05, sy=0.4)]},
        {"id": "leuchtturm", "sprite": "task_eject_glow_s.png", "z": -88, "sx": 0.9, "sy": 0.9, "tint": "#ffe0a0", "x": 1.05, "y": -0.34, "a": 0.4, "flicker": {"amp": 0.2, "f": 1.1}, "s": 1.7969},
        {"id": "leuchtstrahl", "sprite": "task_eject_glow_s.png", "z": -89, "tint": "#fff0c0", "x": 1.05, "y": -0.34, "s": 1.7969,
         "keys": [key(0, a=0.1, sx=0.5, sy=0.16), key(0.75, a=0.42, sx=5, sy=0.24), key(1.2, a=0.1, sx=0.5, sy=0.16),
                  key(1.7, "hold", a=0.1, sx=0.5, sy=0.16), key(3.15, a=0.42, sx=5, sy=0.24), key(3.6, a=0.1, sx=0.5, sy=0.16),
                  key(4.1, "hold", a=0.1, sx=0.5, sy=0.16), key(5.55, a=0.42, sx=5, sy=0.24), key(6, a=0.1, sx=0.5, sy=0.16)]},
        {"id": "lampe0", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.62, "sy": 0.62, "tint": "#ffd890", "x": 2.518, "y": 0.612, "a": 0.42, "flicker": {"amp": 0.6, "f": 2.1}, "s": 1.7969},
        {"id": "lampe1", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.62, "sy": 0.62, "tint": "#ffb860", "x": 2.016, "y": 1.74, "a": 0.42, "flicker": {"amp": 0.6, "f": 2.47}, "s": 1.7969},
        {"id": "lampe2", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.62, "sy": 0.62, "tint": "#ffd890", "x": 0.992, "y": 2.43, "a": 0.42, "flicker": {"amp": 0.6, "f": 2.84}, "s": 1.7969},
        {"id": "lampe3", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.62, "sy": 0.62, "tint": "#ffb860", "x": -0.242, "y": 2.473, "a": 0.42, "flicker": {"amp": 0.6, "f": 3.21}, "s": 1.7969},
        {"id": "lampe4", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.62, "sy": 0.62, "tint": "#ffd890", "x": -1.311, "y": 1.856, "a": 0.42, "flicker": {"amp": 0.6, "f": 3.58}, "s": 1.7969},
        {"id": "lampe5", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.62, "sy": 0.62, "tint": "#ffb860", "x": -1.891, "y": 0.766, "a": 0.42, "flicker": {"amp": 0.6, "f": 3.95}, "s": 1.7969},
        {"id": "lampe6", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.62, "sy": 0.62, "tint": "#ffd890", "x": -1.805, "y": -0.466, "a": 0.42, "flicker": {"amp": 0.6, "f": 4.32}, "s": 1.7969},
        {"id": "lampe7", "sprite": "task_eject_glow_s.png", "z": -60, "sx": 0.62, "sy": 0.62, "tint": "#ffb860", "x": 2.405, "y": -0.466, "a": 0.42, "flicker": {"amp": 0.6, "f": 4.69}, "s": 1.7969},
        {"id": "zeltglut", "sprite": "task_eject_glow_s.png", "z": -90, "sx": 5, "sy": 2.2, "tint": "#ff9a50", "x": -4.75, "y": -1.3, "a": 0.16, "flicker": {"amp": 0.3, "f": 1.6}, "s": 1.7969},
    ],
    "player": {"parent": "car", "hide": 4.6, "wobble": [{"p": "y", "amp": 0.02, "f": 6, "t0": 0, "t1": 2}],
               "keys": [key(0, "lin", x=-0.25, y=0.37, s=0.6, sx=1, sy=1, flip=1), key(2, sx=1, sy=1), key(2.5, "out", sx=0.9, sy=1.1),
                        key(3, y=0.37, sx=1, sy=1), key(3.2, "out", y=0.5, sx=0.85, sy=1.2)]},
    "emitters": [
        burst("task_eject_mote.png", 7, 3, 18, area=[0, 1.7, 0.6, 2], vel=[-1.8, -0.4, 0.8, 1.6], acc=[0, -5], life=[0.5, 0.9], size=[0.05, 0.1], tint="#ffd080", a=1),
        burst("task_eject_mote.png", 7, 2, 4, area=[0.18, -1.66, 0.42, -1.46], vel=[-2.2, -0.5, -0.8, 0.9], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 2.02, 2, area=[0, -1.25, 0.6, -0.65], vel=[-1.65, -0.05, -1.55, 0.05], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", 7, 2.125, 4, area=[0.892, -1.518, 1.132, -1.318], vel=[-2.09, -1.07, -0.69, 0.33], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 2.145, 2, area=[0.478, -1.155, 1.078, -0.555], vel=[-1.53, -0.66, -1.43, -0.56], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", 7, 2.25, 4, area=[1.495, -1.115, 1.735, -0.915], vel=[-1.76, -1.56, -0.36, -0.16], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 2.27, 2, area=[0.884, -0.884, 1.484, -0.284], vel=[-1.18, -1.18, -1.08, -1.08], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", 7, 2.375, 4, area=[1.898, -0.512, 2.138, -0.312], vel=[-1.27, -1.89, 0.13, -0.49], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 2.395, 2, area=[1.155, -0.478, 1.755, 0.122], vel=[-0.66, -1.53, -0.56, -1.43], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", 7, 2.5, 4, area=[2.04, 0.2, 2.28, 0.4], vel=[-0.7, -2, 0.7, -0.6], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 2.52, 2, area=[1.25, 0, 1.85, 0.6], vel=[-0.05, -1.65, 0.05, -1.55], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", 7, 2.625, 4, area=[1.898, 0.912, 2.138, 1.112], vel=[-0.13, -1.89, 1.27, -0.49], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 2.645, 2, area=[1.155, 0.478, 1.755, 1.078], vel=[0.56, -1.53, 0.66, -1.43], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", 7, 2.75, 4, area=[1.495, 1.515, 1.735, 1.715], vel=[0.36, -1.56, 1.76, -0.16], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 2.77, 2, area=[0.884, 0.884, 1.484, 1.484], vel=[1.08, -1.18, 1.18, -1.08], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", 7, 2.875, 4, area=[0.892, 1.918, 1.132, 2.118], vel=[0.69, -1.07, 2.09, 0.33], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 2.895, 2, area=[0.478, 1.155, 1.078, 1.755], vel=[1.43, -0.66, 1.53, -0.56], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", 7, 3, 4, area=[0.18, 2.06, 0.42, 2.26], vel=[0.8, -0.5, 2.2, 0.9], acc=[0, -4], life=[0.35, 0.65], size=[0.04, 0.08], tint="#ffc868", a=1),
        burst("task_eject_streak.png", 4, 3.02, 2, area=[0, 1.25, 0.6, 1.85], vel=[1.55, -0.05, 1.65, 0.05], life=[0.18, 0.3], size=[0.18, 0.32], tint="#dfe4ff", a=0.45, stretch=True),
        burst("task_eject_mote.png", -5, 3.091, 5, area=[-0.165, 1.555, 0.315, 2.035], vel=[-0.5, -0.2, 0.2, 0.4], acc=[0, -0.8], life=[0.7, 1.3], size=[0.086, 0.144], tint="#ffe6a0", a=0.9),
        burst("task_eject_mote.png", -5, 3.237, 4, area=[-0.896, 1.572, -0.484, 1.984], vel=[-0.5, -0.2, 0.2, 0.4], acc=[0, -0.8], life=[0.7, 1.3], size=[0.074, 0.124], tint="#ffe6a0", a=0.9),
        burst("task_eject_mote.png", -5, 3.411, 4, area=[-1.67, 1.59, -1.33, 1.93], vel=[-0.5, -0.2, 0.2, 0.4], acc=[0, -0.8], life=[0.7, 1.3], size=[0.061, 0.102], tint="#ffe6a0", a=0.9),
        burst("task_eject_mote.png", -5, 3.589, 2, area=[-2.358, 1.606, -2.082, 1.882], vel=[-0.5, -0.2, 0.2, 0.4], acc=[0, -0.8], life=[0.7, 1.3], size=[0.05, 0.083], tint="#ffe6a0", a=0.9),
        burst("task_eject_mote.png", -5, 3.774, 2, area=[-2.96, 1.62, -2.74, 1.84], vel=[-0.5, -0.2, 0.2, 0.4], acc=[0, -0.8], life=[0.7, 1.3], size=[0.04, 0.066], tint="#ffe6a0", a=0.9),
        burst("task_eject_mote.png", -5, 3.971, 2, area=[-3.476, 1.632, -3.304, 1.804], vel=[-0.5, -0.2, 0.2, 0.4], acc=[0, -0.8], life=[0.7, 1.3], size=[0.031, 0.052], tint="#ffe6a0", a=0.9),
        burst("task_eject_mote.png", -5, 4.197, 2, area=[-3.906, 1.642, -3.774, 1.774], vel=[-0.5, -0.2, 0.2, 0.4], acc=[0, -0.8], life=[0.7, 1.3], size=[0.024, 0.04], tint="#ffe6a0", a=0.9),
        em("task_eject_mote.png", -70, t0=0, t1=7, rate=5, area=[3.05, -2, 4.1, -1.05], vel=[-0.02, 0, 0.02, 0], life=[0.5, 1.1], size=[0.03, 0.07], tint="#fff4d8", a=0.75, fade=[0.4, 0.5]),
    ],
    "events": [ev(0.2, sound="clack", vol=0.3), ev(0.5, sound="clack", vol=0.3), ev(0.8, sound="clack", vol=0.3), ev(1.1, sound="clack", vol=0.3),
               ev(1.4, sound="clack", vol=0.3), ev(1.7, sound="clack", vol=0.3), ev(2, sound="rush", vol=0.6), ev(3, sound="click", vol=0.8),
               ev(3.05, sound="whoosh", vol=0.9), ev(4.65, sound="chime", vol=0.55)],
})


# ---------------------------------------------------------------------------- SKIP: Park - Leeres Karussell
# Niemand fliegt. Das Karussell dreht sich allein, die Orgel spielt, die Pferde heben und senken sich.
# Kein Mensch weit und breit. Am Ende verstummt die Orgel, die Lichter gehen aus.
def _passes(z, x0, x1, dur, gap, length, extra):
    out = []
    t0 = -dur
    i = 0
    while t0 < length:
        keys = []
        def at(t):
            return x0 + (x1 - x0) * (t - t0) / dur
        ts = max(0.0, t0)
        te = min(length, t0 + dur)
        if te <= 0:
            t0 += gap
            continue
        fade = 0.45
        a0 = min(1.0, (ts - t0) / fade)
        keys.append(key(round(ts, 3), "lin", x=round(at(ts), 3), a=round(a0, 3)))
        if t0 + fade > ts:
            keys.append(key(round(t0 + fade, 3), "lin", x=round(at(t0 + fade), 3), a=1))
        if t0 + dur - fade < te:
            keys.append(key(round(t0 + dur - fade, 3), "lin", x=round(at(t0 + dur - fade), 3), a=1))
        keys.append(key(round(te, 3), "lin", x=round(at(te), 3), a=round(min(1.0, (t0 + dur - te) / fade), 3)))
        o = {"id": f"horse{z}_{i}", "sprite": "task_eject_pk_horse.png", "z": z, "pivot": [0.5, 0.15], "keys": keys,
             "wobble": [{"p": "y", "amp": 0.13, "f": 0.9, "ph": i * 1.7}]}
        o.update(extra)
        out.append(o)
        t0 += gap
        i += 1
    return out


SCENES.append({
    "id": "skip_carousel", "map": "park", "skip": True, "title": "Leeres Karussell", "length": 6.6, "text": [1, 2.8], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.02, x=0, y=0.15), key(6.6, z=1.12, x=0, y=0.15)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_pk_fair_bg.jpg", "z": -100, "y": -0.1},
        {"id": "baseSh", "sprite": "task_eject_glow_s.png", "z": -14, "sx": 8, "sy": 0.85, "tint": "#0c0518", "x": 0, "y": -1.86, "a": 0.6, "s": 1.7969},
        {"id": "glow", "sprite": "task_eject_glow_s.png", "z": -20, "x": 0, "y": 0.2, "sx": 7, "sy": 4, "tint": "#ffc880", "flicker": {"amp": 0.8, "f": 7, "t0": 5.4, "t1": 5.8}, "s": 1.7969,
         "keys": [key(0, a=0.3), key(5.8, "hold", a=0.3), key(5.85, a=0)]},
        {"id": "dark", "sprite": "task_eject_px.png", "z": 40, "s": 100, "tint": "#000000",
         "keys": [key(0, "hold", a=0), key(5.8, "hold", a=0), key(5.9, "in", a=0.5)]},
        {"id": "floor", "sprite": "task_eject_glow_s.png", "z": -13, "sx": 7, "sy": 1.1, "tint": "#ffb060", "x": 0, "y": -2, "s": 1.7969,
         "keys": [key(0, a=0.32), key(5.85, "hold", a=0.32), key(5.89, a=0)]},
        {"id": "base", "z": -12, "sprite": "task_eject_pk_kar_podest.png", "pivot": [0.5, 0.48472], "s": 1.42823, "x": 0, "y": -1.25},
        {"id": "core", "z": -4, "sprite": "task_eject_pk_kar_saeule.png", "pivot": [0.50177, 0.36034], "s": 1.35407, "x": 0, "y": -0.1},
        {"id": "top", "z": 30, "sprite": "task_eject_pk_kar_dach.png", "pivot": [0.50042, 0.55], "s": 1.42874, "x": 0, "y": 1.95},
        {"id": "roofLight", "sprite": "task_eject_glow_s.png", "z": 24, "sx": 4.6, "sy": 1.4, "tint": "#ffcf80", "x": 0, "y": 0.95, "s": 1.7969,
         "keys": [key(0, a=0.26), key(5.85, "hold", a=0.26), key(5.89, a=0)]},
        {"id": "bulbs_dach0", "z": 31, "sprite": "task_eject_pk_kar_licht_dach0.png", "pivot": [0.5, 0.5], "s": 2, "x": 0, "y": 1.5839,
         "keys": [key(0, "hold", a=1), key(0.3, "hold", a=0.22), key(0.6, "hold", a=1), key(0.9, "hold", a=0.22), key(1.2, "hold", a=1),
                  key(1.5, "hold", a=0.22), key(1.8, "hold", a=1), key(2.1, "hold", a=0.22), key(2.4, "hold", a=1), key(2.7, "hold", a=0.22),
                  key(3, "hold", a=1), key(3.3, "hold", a=0.22), key(3.6, "hold", a=1), key(3.9, "hold", a=0.22), key(4.2, "hold", a=1),
                  key(4.5, "hold", a=0.22), key(4.8, "hold", a=1), key(5.1, "hold", a=0.22), key(5.4, "hold", a=1), key(5.7, "hold", a=0.22),
                  key(5.85, "hold", a=0)]},
        {"id": "bulbs_dach1", "z": 31, "sprite": "task_eject_pk_kar_licht_dach1.png", "pivot": [0.5, 0.5], "s": 2, "x": 0, "y": 1.5839,
         "keys": [key(0, "hold", a=0.22), key(0.3, "hold", a=1), key(0.6, "hold", a=0.22), key(0.9, "hold", a=1), key(1.2, "hold", a=0.22),
                  key(1.5, "hold", a=1), key(1.8, "hold", a=0.22), key(2.1, "hold", a=1), key(2.4, "hold", a=0.22), key(2.7, "hold", a=1),
                  key(3, "hold", a=0.22), key(3.3, "hold", a=1), key(3.6, "hold", a=0.22), key(3.9, "hold", a=1), key(4.2, "hold", a=0.22),
                  key(4.5, "hold", a=1), key(4.8, "hold", a=0.22), key(5.1, "hold", a=1), key(5.4, "hold", a=0.22), key(5.7, "hold", a=1),
                  key(5.85, "hold", a=0)]},
        {"id": "bulbs_podest0", "z": -11, "sprite": "task_eject_pk_kar_licht_podest0.png", "pivot": [0.5, 0.5], "s": 2, "x": 0, "y": -1.2568,
         "keys": [key(0, "hold", a=1), key(0.3, "hold", a=0.22), key(0.6, "hold", a=1), key(0.9, "hold", a=0.22), key(1.2, "hold", a=1),
                  key(1.5, "hold", a=0.22), key(1.8, "hold", a=1), key(2.1, "hold", a=0.22), key(2.4, "hold", a=1), key(2.7, "hold", a=0.22),
                  key(3, "hold", a=1), key(3.3, "hold", a=0.22), key(3.6, "hold", a=1), key(3.9, "hold", a=0.22), key(4.2, "hold", a=1),
                  key(4.5, "hold", a=0.22), key(4.8, "hold", a=1), key(5.1, "hold", a=0.22), key(5.4, "hold", a=1), key(5.7, "hold", a=0.22),
                  key(5.85, "hold", a=0)]},
        {"id": "bulbs_podest1", "z": -11, "sprite": "task_eject_pk_kar_licht_podest1.png", "pivot": [0.5, 0.5], "s": 2, "x": 0, "y": -1.2568,
         "keys": [key(0, "hold", a=0.22), key(0.3, "hold", a=1), key(0.6, "hold", a=0.22), key(0.9, "hold", a=1), key(1.2, "hold", a=0.22),
                  key(1.5, "hold", a=1), key(1.8, "hold", a=0.22), key(2.1, "hold", a=1), key(2.4, "hold", a=0.22), key(2.7, "hold", a=1),
                  key(3, "hold", a=0.22), key(3.3, "hold", a=1), key(3.6, "hold", a=0.22), key(3.9, "hold", a=1), key(4.2, "hold", a=0.22),
                  key(4.5, "hold", a=1), key(4.8, "hold", a=0.22), key(5.1, "hold", a=1), key(5.4, "hold", a=0.22), key(5.7, "hold", a=1),
                  key(5.85, "hold", a=0)]},
        {"id": "horse0",
         "keys": [key(0, "lin", x=-2.32, y=-0.92, s=1), key(0.15, "lin", x=-2.347, y=-0.948, s=1.017), key(0.3, "lin", x=-2.351, y=-0.976, s=1.034),
                  key(0.45, "lin", x=-2.331, y=-1.005, s=1.051), key(0.6, "lin", x=-2.287, y=-1.034, s=1.068),
                  key(0.75, "lin", x=-2.216, y=-1.063, s=1.085), key(0.9, "lin", x=-2.119, y=-1.091, s=1.102),
                  key(1.05, "lin", x=-1.996, y=-1.118, s=1.118), key(1.2, "lin", x=-1.848, y=-1.143, s=1.134),
                  key(1.35, "lin", x=-1.674, y=-1.167, s=1.148), key(1.5, "lin", x=-1.478, y=-1.189, s=1.161),
                  key(1.65, "lin", x=-1.26, y=-1.207, s=1.172), key(1.8, "lin", x=-1.024, y=-1.223, s=1.182),
                  key(1.95, "lin", x=-0.772, y=-1.236, s=1.189), key(2.1, "lin", x=-0.509, y=-1.245, s=1.195),
                  key(2.25, "lin", x=-0.238, y=-1.25, s=1.198), key(2.4, "lin", x=0.037, y=-1.252, s=1.199),
                  key(2.55, "lin", x=0.311, y=-1.249, s=1.197), key(2.7, "lin", x=0.58, y=-1.243, s=1.193),
                  key(2.85, "lin", x=0.841, y=-1.233, s=1.187), key(3, "lin", x=1.089, y=-1.219, s=1.179),
                  key(3.15, "lin", x=1.32, y=-1.203, s=1.169), key(3.3, "lin", x=1.532, y=-1.183, s=1.158),
                  key(3.45, "lin", x=1.723, y=-1.161, s=1.144), key(3.6, "lin", x=1.89, y=-1.137, s=1.13),
                  key(3.75, "lin", x=2.032, y=-1.111, s=1.114), key(3.9, "lin", x=2.148, y=-1.083, s=1.098),
                  key(4.05, "lin", x=2.237, y=-1.055, s=1.081), key(4.2, "lin", x=2.301, y=-1.026, s=1.064),
                  key(4.35, "lin", x=2.339, y=-0.997, s=1.046), key(4.5, "lin", x=2.352, y=-0.969, s=1.029),
                  key(4.65, "lin", x=2.342, y=-0.94, s=1.012), key(4.8, "lin", x=2.309, y=-0.913, s=0.996),
                  key(4.95, "lin", x=2.255, y=-0.886, s=0.98), key(5.1, "lin", x=2.181, y=-0.861, s=0.964),
                  key(5.25, "lin", x=2.09, y=-0.836, s=0.95), key(5.4, "lin", x=1.981, y=-0.814, s=0.936),
                  key(5.55, "lin", x=1.858, y=-0.793, s=0.924), key(5.7, "lin", x=1.722, y=-0.773, s=0.912),
                  key(5.85, "lin", x=1.573, y=-0.756, s=0.902), key(6, "lin", x=1.432, y=-0.741, s=0.893),
                  key(6.15, "lin", x=1.321, y=-0.732, s=0.887), key(6.3, "lin", x=1.245, y=-0.726, s=0.884),
                  key(6.45, "lin", x=1.205, y=-0.723, s=0.882), key(6.6, "lin", x=1.203, y=-0.723, s=0.882)]},
        {"id": "horse0_-4", "z": 8, "sprite": "task_eject_pk_kar_pferdz90.png", "pivot": [0.49623, -0.05828], "s": 1.47222, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.8, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=1), key(0.397, "hold", a=0), key(0, "lin", sx=1), key(0.15, "lin", sx=1.265), key(0.3, "lin", sx=1.5)]},
        {"id": "horse0_-3", "z": 11, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.88, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(0.297, "lin", a=0), key(0.397, "hold", a=1), key(0.992, "hold", a=0), key(0.297, "lin", sx=0.761),
                  key(0.447, "lin", sx=0.881), key(0.597, "lin", sx=0.992), key(0.747, "lin", sx=1.093), key(0.897, "lin", sx=1.184)]},
        {"id": "horse0_-2", "z": 14, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.94, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(0.892, "lin", a=0), key(0.992, "hold", a=1), key(1.587, "hold", a=0), key(0.892, "lin", sx=0.89),
                  key(1.042, "lin", sx=0.95), key(1.192, "lin", sx=1.001), key(1.342, "lin", sx=1.041), key(1.492, "lin", sx=1.072)]},
        {"id": "horse0_-1", "z": 17, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.98, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(1.487, "lin", a=0), key(1.587, "hold", a=1), key(2.182, "hold", a=0), key(1.487, "lin", sx=0.972),
                  key(1.637, "lin", sx=0.991), key(1.787, "lin", sx=1), key(1.937, "lin", sx=0.999), key(2.087, "lin", sx=0.988)]},
        {"id": "horse0_0", "z": 20, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse0", "b": 1, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(2.082, "lin", a=0), key(2.182, "hold", a=1), key(2.677, "lin", a=1), key(2.777, "hold", a=0),
                  key(2.082, "lin", sx=1.052), key(2.232, "lin", sx=1.031), key(2.382, "lin", sx=1), key(2.532, "lin", sx=1.032),
                  key(2.682, "lin", sx=1.053)]},
        {"id": "horse0_1", "z": 17, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.98, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(2.677, "hold", a=1), key(3.272, "lin", a=1), key(3.372, "hold", a=0), key(2.677, "lin", sx=0.988),
                  key(2.827, "lin", sx=0.999), key(2.977, "lin", sx=1), key(3.127, "lin", sx=0.991), key(3.277, "lin", sx=0.972)]},
        {"id": "horse0_2", "z": 14, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.94, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(3.272, "hold", a=1), key(3.867, "lin", a=1), key(3.967, "hold", a=0), key(3.272, "lin", sx=1.071),
                  key(3.422, "lin", sx=1.04), key(3.572, "lin", sx=0.999), key(3.722, "lin", sx=0.949), key(3.872, "lin", sx=0.888)]},
        {"id": "horse0_3", "z": 11, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.88, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(3.867, "hold", a=1), key(4.462, "lin", a=1), key(4.562, "hold", a=0), key(3.867, "lin", sx=1.182),
                  key(4.017, "lin", sx=1.091), key(4.167, "lin", sx=0.989), key(4.317, "lin", sx=0.878), key(4.467, "lin", sx=0.758)]},
        {"id": "horse0_4", "z": 8, "sprite": "task_eject_pk_kar_pferda90.png", "pivot": [0.5009, 0.00437], "s": 1.48, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.8, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(4.462, "hold", a=1), key(5.057, "lin", a=1), key(5.157, "hold", a=0), key(4.462, "lin", sx=1.5),
                  key(4.612, "lin", sx=1.261), key(4.762, "lin", sx=1.004), key(4.912, "lin", sx=1.268), key(5.062, "lin", sx=1.5)]},
        {"id": "horse0_5", "z": -6, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.72, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(5.057, "hold", a=1), key(5.652, "lin", a=1), key(5.752, "hold", a=0), key(5.057, "lin", sx=-0.761),
                  key(5.207, "lin", sx=-0.881), key(5.357, "lin", sx=-0.992), key(5.507, "lin", sx=-1.093), key(5.657, "lin", sx=-1.184)]},
        {"id": "horse0_6", "z": -7, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse0", "b": 0.66, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 0}],
         "keys": [key(0, "hold", a=0), key(5.652, "hold", a=1), key(5.652, "lin", sx=-0.89), key(5.802, "lin", sx=-0.95),
                  key(5.952, "lin", sx=-0.998), key(6.102, "lin", sx=-1.03), key(6.252, "lin", sx=-1.049), key(6.402, "lin", sx=-1.058),
                  key(6.552, "lin", sx=-1.061)]},
        {"id": "horse0_p16", "z": 16, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse0", "b": 1,
         "keys": [key(0, "hold", a=0), key(1.487, "hold", a=1), key(3.272, "hold", a=0)]},
        {"id": "horse0_p10", "z": 10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse0", "b": 1,
         "keys": [key(0, "hold", a=0), key(0.297, "hold", a=1), key(1.487, "hold", a=0), key(3.272, "hold", a=1), key(4.462, "hold", a=0)]},
        {"id": "horse0_p7", "z": 7, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse0", "b": 1,
         "keys": [key(0, "hold", a=1), key(0.297, "hold", a=0), key(4.462, "hold", a=1), key(5.057, "hold", a=0)]},
        {"id": "horse0_p-10", "z": -10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse0", "b": 0.68,
         "keys": [key(0, "hold", a=0), key(5.057, "hold", a=1)]},
        {"id": "horse1",
         "keys": [key(0, "lin", x=-1.858, y=-1.142, s=1.133), key(0.15, "lin", x=-1.686, y=-1.166, s=1.147),
                  key(0.3, "lin", x=-1.491, y=-1.187, s=1.16), key(0.45, "lin", x=-1.275, y=-1.206, s=1.171),
                  key(0.6, "lin", x=-1.04, y=-1.222, s=1.181), key(0.75, "lin", x=-0.79, y=-1.235, s=1.189),
                  key(0.9, "lin", x=-0.527, y=-1.244, s=1.194), key(1.05, "lin", x=-0.256, y=-1.25, s=1.198),
                  key(1.2, "lin", x=0.018, y=-1.252, s=1.199), key(1.35, "lin", x=0.293, y=-1.249, s=1.197),
                  key(1.5, "lin", x=0.563, y=-1.243, s=1.194), key(1.65, "lin", x=0.824, y=-1.234, s=1.188),
                  key(1.8, "lin", x=1.073, y=-1.22, s=1.18), key(1.95, "lin", x=1.305, y=-1.204, s=1.17), key(2.1, "lin", x=1.519, y=-1.184, s=1.158),
                  key(2.25, "lin", x=1.711, y=-1.162, s=1.145), key(2.4, "lin", x=1.879, y=-1.138, s=1.131),
                  key(2.55, "lin", x=2.023, y=-1.112, s=1.115), key(2.7, "lin", x=2.141, y=-1.085, s=1.099),
                  key(2.85, "lin", x=2.232, y=-1.057, s=1.082), key(3, "lin", x=2.298, y=-1.028, s=1.065),
                  key(3.15, "lin", x=2.337, y=-0.999, s=1.048), key(3.3, "lin", x=2.352, y=-0.971, s=1.03),
                  key(3.45, "lin", x=2.343, y=-0.942, s=1.013), key(3.6, "lin", x=2.312, y=-0.915, s=0.997),
                  key(3.75, "lin", x=2.259, y=-0.888, s=0.981), key(3.9, "lin", x=2.187, y=-0.862, s=0.965),
                  key(4.05, "lin", x=2.096, y=-0.838, s=0.951), key(4.2, "lin", x=1.989, y=-0.815, s=0.937),
                  key(4.35, "lin", x=1.867, y=-0.794, s=0.925), key(4.5, "lin", x=1.731, y=-0.774, s=0.913),
                  key(4.65, "lin", x=1.584, y=-0.757, s=0.902), key(4.8, "lin", x=1.425, y=-0.741, s=0.893),
                  key(4.95, "lin", x=1.258, y=-0.727, s=0.884), key(5.1, "lin", x=1.082, y=-0.715, s=0.877),
                  key(5.25, "lin", x=0.901, y=-0.704, s=0.871), key(5.4, "lin", x=0.713, y=-0.696, s=0.866),
                  key(5.55, "lin", x=0.522, y=-0.69, s=0.862), key(5.7, "lin", x=0.328, y=-0.685, s=0.86),
                  key(5.85, "lin", x=0.131, y=-0.683, s=0.858), key(6, "lin", x=-0.044, y=-0.683, s=0.858),
                  key(6.15, "lin", x=-0.176, y=-0.683, s=0.858), key(6.3, "lin", x=-0.264, y=-0.684, s=0.859),
                  key(6.45, "lin", x=-0.309, y=-0.685, s=0.859), key(6.6, "lin", x=-0.311, y=-0.685, s=0.859)]},
        {"id": "horse1_-2", "z": 14, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.94, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=1), key(0.397, "hold", a=0), key(0, "lin", sx=1), key(0.15, "lin", sx=1.041), key(0.3, "lin", sx=1.072)]},
        {"id": "horse1_-1", "z": 17, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.98, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(0.297, "lin", a=0), key(0.397, "hold", a=1), key(0.992, "hold", a=0), key(0.297, "lin", sx=0.972),
                  key(0.447, "lin", sx=0.991), key(0.597, "lin", sx=1), key(0.747, "lin", sx=0.999), key(0.897, "lin", sx=0.988)]},
        {"id": "horse1_0", "z": 20, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse1", "b": 1, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(0.892, "lin", a=0), key(0.992, "hold", a=1), key(1.487, "lin", a=1), key(1.587, "hold", a=0),
                  key(0.892, "lin", sx=1.052), key(1.042, "lin", sx=1.031), key(1.192, "lin", sx=1), key(1.342, "lin", sx=1.032),
                  key(1.492, "lin", sx=1.053)]},
        {"id": "horse1_1", "z": 17, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.98, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(1.487, "hold", a=1), key(2.082, "lin", a=1), key(2.182, "hold", a=0), key(1.487, "lin", sx=0.988),
                  key(1.637, "lin", sx=0.999), key(1.787, "lin", sx=1), key(1.937, "lin", sx=0.991), key(2.087, "lin", sx=0.972)]},
        {"id": "horse1_2", "z": 14, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.94, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(2.082, "hold", a=1), key(2.677, "lin", a=1), key(2.777, "hold", a=0), key(2.082, "lin", sx=1.071),
                  key(2.232, "lin", sx=1.04), key(2.382, "lin", sx=0.999), key(2.532, "lin", sx=0.949), key(2.682, "lin", sx=0.888)]},
        {"id": "horse1_3", "z": 11, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.88, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(2.677, "hold", a=1), key(3.272, "lin", a=1), key(3.372, "hold", a=0), key(2.677, "lin", sx=1.182),
                  key(2.827, "lin", sx=1.091), key(2.977, "lin", sx=0.989), key(3.127, "lin", sx=0.878), key(3.277, "lin", sx=0.758)]},
        {"id": "horse1_4", "z": 8, "sprite": "task_eject_pk_kar_pferda90.png", "pivot": [0.5009, 0.00437], "s": 1.48, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.8, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(3.272, "hold", a=1), key(3.867, "lin", a=1), key(3.967, "hold", a=0), key(3.272, "lin", sx=1.5),
                  key(3.422, "lin", sx=1.261), key(3.572, "lin", sx=1.004), key(3.722, "lin", sx=1.268), key(3.872, "lin", sx=1.5)]},
        {"id": "horse1_5", "z": -6, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.72, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(3.867, "hold", a=1), key(4.462, "lin", a=1), key(4.562, "hold", a=0), key(3.867, "lin", sx=-0.761),
                  key(4.017, "lin", sx=-0.881), key(4.167, "lin", sx=-0.992), key(4.317, "lin", sx=-1.093), key(4.467, "lin", sx=-1.184)]},
        {"id": "horse1_6", "z": -7, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.66, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(4.462, "hold", a=1), key(5.057, "lin", a=1), key(5.157, "hold", a=0), key(4.462, "lin", sx=-0.89),
                  key(4.612, "lin", sx=-0.95), key(4.762, "lin", sx=-1.001), key(4.912, "lin", sx=-1.041), key(5.062, "lin", sx=-1.072)]},
        {"id": "horse1_7", "z": -8, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.62, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(5.057, "hold", a=1), key(5.652, "lin", a=1), key(5.752, "hold", a=0), key(5.057, "lin", sx=-0.972),
                  key(5.207, "lin", sx=-0.991), key(5.357, "lin", sx=-1), key(5.507, "lin", sx=-0.999), key(5.657, "lin", sx=-0.988)]},
        {"id": "horse1_8", "z": -9, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse1", "b": 0.6, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 2.36}],
         "keys": [key(0, "hold", a=0), key(5.652, "hold", a=1), key(5.652, "lin", sx=-1.052), key(5.802, "lin", sx=-1.031),
                  key(5.952, "lin", sx=-1.001), key(6.102, "lin", sx=-1.023), key(6.252, "lin", sx=-1.037), key(6.402, "lin", sx=-1.044),
                  key(6.552, "lin", sx=-1.045)]},
        {"id": "horse1_p16", "z": 16, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse1", "b": 1,
         "keys": [key(0, "hold", a=0), key(0.297, "hold", a=1), key(2.082, "hold", a=0)]},
        {"id": "horse1_p10", "z": 10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse1", "b": 1,
         "keys": [key(0, "hold", a=1), key(0.297, "hold", a=0), key(2.082, "hold", a=1), key(3.272, "hold", a=0)]},
        {"id": "horse1_p7", "z": 7, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse1", "b": 1,
         "keys": [key(0, "hold", a=0), key(3.272, "hold", a=1), key(3.867, "hold", a=0)]},
        {"id": "horse1_p-10", "z": -10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse1", "b": 0.68,
         "keys": [key(0, "hold", a=0), key(3.867, "hold", a=1)]},
        {"id": "horse2",
         "keys": [key(0, "lin", x=0, y=-1.252, s=1.199), key(0.15, "lin", x=0.275, y=-1.25, s=1.197), key(0.3, "lin", x=0.545, y=-1.244, s=1.194),
                  key(0.45, "lin", x=0.807, y=-1.234, s=1.188), key(0.6, "lin", x=1.056, y=-1.221, s=1.18),
                  key(0.75, "lin", x=1.29, y=-1.205, s=1.171), key(0.9, "lin", x=1.505, y=-1.186, s=1.159),
                  key(1.05, "lin", x=1.699, y=-1.164, s=1.146), key(1.2, "lin", x=1.869, y=-1.14, s=1.132),
                  key(1.35, "lin", x=2.014, y=-1.114, s=1.116), key(1.5, "lin", x=2.134, y=-1.087, s=1.1),
                  key(1.65, "lin", x=2.227, y=-1.059, s=1.083), key(1.8, "lin", x=2.294, y=-1.03, s=1.066),
                  key(1.95, "lin", x=2.336, y=-1.001, s=1.049), key(2.1, "lin", x=2.352, y=-0.972, s=1.031),
                  key(2.25, "lin", x=2.345, y=-0.944, s=1.014), key(2.4, "lin", x=2.315, y=-0.916, s=0.998),
                  key(2.55, "lin", x=2.263, y=-0.89, s=0.982), key(2.7, "lin", x=2.192, y=-0.864, s=0.966),
                  key(2.85, "lin", x=2.103, y=-0.84, s=0.952), key(3, "lin", x=1.997, y=-0.817, s=0.938),
                  key(3.15, "lin", x=1.876, y=-0.795, s=0.925), key(3.3, "lin", x=1.741, y=-0.776, s=0.914),
                  key(3.45, "lin", x=1.594, y=-0.758, s=0.903), key(3.6, "lin", x=1.436, y=-0.742, s=0.893),
                  key(3.75, "lin", x=1.269, y=-0.728, s=0.885), key(3.9, "lin", x=1.094, y=-0.715, s=0.877),
                  key(4.05, "lin", x=0.913, y=-0.705, s=0.871), key(4.2, "lin", x=0.726, y=-0.696, s=0.866),
                  key(4.35, "lin", x=0.535, y=-0.69, s=0.862), key(4.5, "lin", x=0.341, y=-0.686, s=0.86),
                  key(4.65, "lin", x=0.144, y=-0.683, s=0.858), key(4.8, "lin", x=-0.053, y=-0.683, s=0.858),
                  key(4.95, "lin", x=-0.249, y=-0.684, s=0.859), key(5.1, "lin", x=-0.444, y=-0.688, s=0.861),
                  key(5.25, "lin", x=-0.637, y=-0.693, s=0.864), key(5.4, "lin", x=-0.826, y=-0.701, s=0.869),
                  key(5.55, "lin", x=-1.01, y=-0.71, s=0.874), key(5.7, "lin", x=-1.189, y=-0.722, s=0.881),
                  key(5.85, "lin", x=-1.359, y=-0.735, s=0.889), key(6, "lin", x=-1.504, y=-0.748, s=0.897),
                  key(6.15, "lin", x=-1.608, y=-0.759, s=0.904), key(6.3, "lin", x=-1.675, y=-0.767, s=0.909),
                  key(6.45, "lin", x=-1.708, y=-0.772, s=0.911), key(6.6, "lin", x=-1.71, y=-0.772, s=0.911)]},
        {"id": "horse2_0", "z": 20, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse2", "b": 1, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=1), key(0.297, "lin", a=1), key(0.397, "hold", a=0), key(0, "lin", sx=1), key(0.15, "lin", sx=1.031),
                  key(0.3, "lin", sx=1.053)]},
        {"id": "horse2_1", "z": 17, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.98, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(0.297, "hold", a=1), key(0.892, "lin", a=1), key(0.992, "hold", a=0), key(0.297, "lin", sx=0.988),
                  key(0.447, "lin", sx=0.999), key(0.597, "lin", sx=1), key(0.747, "lin", sx=0.991), key(0.897, "lin", sx=0.972)]},
        {"id": "horse2_2", "z": 14, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.94, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(0.892, "hold", a=1), key(1.487, "lin", a=1), key(1.587, "hold", a=0), key(0.892, "lin", sx=1.071),
                  key(1.042, "lin", sx=1.04), key(1.192, "lin", sx=0.999), key(1.342, "lin", sx=0.949), key(1.492, "lin", sx=0.888)]},
        {"id": "horse2_3", "z": 11, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.88, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(1.487, "hold", a=1), key(2.082, "lin", a=1), key(2.182, "hold", a=0), key(1.487, "lin", sx=1.182),
                  key(1.637, "lin", sx=1.091), key(1.787, "lin", sx=0.989), key(1.937, "lin", sx=0.878), key(2.087, "lin", sx=0.758)]},
        {"id": "horse2_4", "z": 8, "sprite": "task_eject_pk_kar_pferda90.png", "pivot": [0.5009, 0.00437], "s": 1.48, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.8, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(2.082, "hold", a=1), key(2.677, "lin", a=1), key(2.777, "hold", a=0), key(2.082, "lin", sx=1.5),
                  key(2.232, "lin", sx=1.261), key(2.382, "lin", sx=1.004), key(2.532, "lin", sx=1.268), key(2.682, "lin", sx=1.5)]},
        {"id": "horse2_5", "z": -6, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.72, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(2.677, "hold", a=1), key(3.272, "lin", a=1), key(3.372, "hold", a=0), key(2.677, "lin", sx=-0.761),
                  key(2.827, "lin", sx=-0.881), key(2.977, "lin", sx=-0.992), key(3.127, "lin", sx=-1.093), key(3.277, "lin", sx=-1.184)]},
        {"id": "horse2_6", "z": -7, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.66, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(3.272, "hold", a=1), key(3.867, "lin", a=1), key(3.967, "hold", a=0), key(3.272, "lin", sx=-0.89),
                  key(3.422, "lin", sx=-0.95), key(3.572, "lin", sx=-1.001), key(3.722, "lin", sx=-1.041), key(3.872, "lin", sx=-1.072)]},
        {"id": "horse2_7", "z": -8, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.62, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(3.867, "hold", a=1), key(4.462, "lin", a=1), key(4.562, "hold", a=0), key(3.867, "lin", sx=-0.972),
                  key(4.017, "lin", sx=-0.991), key(4.167, "lin", sx=-1), key(4.317, "lin", sx=-0.999), key(4.467, "lin", sx=-0.988)]},
        {"id": "horse2_8", "z": -9, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.6, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(4.462, "hold", a=1), key(5.157, "hold", a=0), key(4.462, "lin", sx=-1.052), key(4.612, "lin", sx=-1.031),
                  key(4.762, "lin", sx=-1), key(4.912, "lin", sx=-1.032), key(5.062, "lin", sx=-1.053)]},
        {"id": "horse2_9", "z": -8, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.62, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(5.057, "lin", a=0), key(5.157, "hold", a=1), key(5.752, "hold", a=0), key(5.057, "lin", sx=-0.988),
                  key(5.207, "lin", sx=-0.999), key(5.357, "lin", sx=-1), key(5.507, "lin", sx=-0.991), key(5.657, "lin", sx=-0.972)]},
        {"id": "horse2_10", "z": -7, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse2", "b": 0.66, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 4.72}],
         "keys": [key(0, "hold", a=0), key(5.652, "lin", a=0), key(5.752, "hold", a=1), key(5.652, "lin", sx=-1.071), key(5.802, "lin", sx=-1.04),
                  key(5.952, "lin", sx=-1.002), key(6.102, "lin", sx=-0.965), key(6.252, "lin", sx=-0.937), key(6.402, "lin", sx=-0.919),
                  key(6.552, "lin", sx=-0.914)]},
        {"id": "horse2_p16", "z": 16, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse2", "b": 1,
         "keys": [key(0, "hold", a=1), key(0.892, "hold", a=0)]},
        {"id": "horse2_p10", "z": 10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse2", "b": 1,
         "keys": [key(0, "hold", a=0), key(0.892, "hold", a=1), key(2.082, "hold", a=0)]},
        {"id": "horse2_p7", "z": 7, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse2", "b": 1,
         "keys": [key(0, "hold", a=0), key(2.082, "hold", a=1), key(2.677, "hold", a=0)]},
        {"id": "horse2_p-10", "z": -10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse2", "b": 0.68,
         "keys": [key(0, "hold", a=0), key(2.677, "hold", a=1)]},
        {"id": "horse3",
         "keys": [key(0, "lin", x=1.858, y=-1.142, s=1.133), key(0.15, "lin", x=2.005, y=-1.116, s=1.117),
                  key(0.3, "lin", x=2.126, y=-1.089, s=1.101), key(0.45, "lin", x=2.221, y=-1.061, s=1.084),
                  key(0.6, "lin", x=2.29, y=-1.032, s=1.067), key(0.75, "lin", x=2.334, y=-1.003, s=1.05),
                  key(0.9, "lin", x=2.352, y=-0.974, s=1.033), key(1.05, "lin", x=2.346, y=-0.946, s=1.016),
                  key(1.2, "lin", x=2.317, y=-0.918, s=0.999), key(1.35, "lin", x=2.267, y=-0.891, s=0.983),
                  key(1.5, "lin", x=2.198, y=-0.866, s=0.967), key(1.65, "lin", x=2.109, y=-0.841, s=0.953),
                  key(1.8, "lin", x=2.004, y=-0.818, s=0.939), key(1.95, "lin", x=1.884, y=-0.797, s=0.926),
                  key(2.1, "lin", x=1.75, y=-0.777, s=0.914), key(2.25, "lin", x=1.604, y=-0.759, s=0.904),
                  key(2.4, "lin", x=1.447, y=-0.743, s=0.894), key(2.55, "lin", x=1.281, y=-0.728, s=0.885),
                  key(2.7, "lin", x=1.106, y=-0.716, s=0.878), key(2.85, "lin", x=0.925, y=-0.706, s=0.872),
                  key(3, "lin", x=0.739, y=-0.697, s=0.866), key(3.15, "lin", x=0.548, y=-0.69, s=0.863), key(3.3, "lin", x=0.354, y=-0.686, s=0.86),
                  key(3.45, "lin", x=0.158, y=-0.683, s=0.858), key(3.6, "lin", x=-0.039, y=-0.683, s=0.858),
                  key(3.75, "lin", x=-0.236, y=-0.684, s=0.859), key(3.9, "lin", x=-0.432, y=-0.687, s=0.861),
                  key(4.05, "lin", x=-0.624, y=-0.693, s=0.864), key(4.2, "lin", x=-0.814, y=-0.7, s=0.868),
                  key(4.35, "lin", x=-0.998, y=-0.709, s=0.874), key(4.5, "lin", x=-1.177, y=-0.721, s=0.881),
                  key(4.65, "lin", x=-1.348, y=-0.734, s=0.889), key(4.8, "lin", x=-1.511, y=-0.749, s=0.898),
                  key(4.95, "lin", x=-1.664, y=-0.766, s=0.908), key(5.1, "lin", x=-1.805, y=-0.785, s=0.919),
                  key(5.25, "lin", x=-1.934, y=-0.805, s=0.931), key(5.4, "lin", x=-2.048, y=-0.827, s=0.944),
                  key(5.55, "lin", x=-2.147, y=-0.851, s=0.959), key(5.7, "lin", x=-2.228, y=-0.876, s=0.974),
                  key(5.85, "lin", x=-2.29, y=-0.902, s=0.989), key(6, "lin", x=-2.328, y=-0.926, s=1.004),
                  key(6.15, "lin", x=-2.345, y=-0.945, s=1.015), key(6.3, "lin", x=-2.351, y=-0.958, s=1.022),
                  key(6.45, "lin", x=-2.352, y=-0.964, s=1.026), key(6.6, "lin", x=-2.352, y=-0.964, s=1.027)]},
        {"id": "horse3_2", "z": 14, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.94, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=1), key(0.297, "lin", a=1), key(0.397, "hold", a=0), key(0, "lin", sx=1), key(0.15, "lin", sx=0.949),
                  key(0.3, "lin", sx=0.889)]},
        {"id": "horse3_3", "z": 11, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.88, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(0.297, "hold", a=1), key(0.892, "lin", a=1), key(0.992, "hold", a=0), key(0.297, "lin", sx=1.182),
                  key(0.447, "lin", sx=1.091), key(0.597, "lin", sx=0.989), key(0.747, "lin", sx=0.878), key(0.897, "lin", sx=0.758)]},
        {"id": "horse3_4", "z": 8, "sprite": "task_eject_pk_kar_pferda90.png", "pivot": [0.5009, 0.00437], "s": 1.48, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.8, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(0.892, "hold", a=1), key(1.487, "lin", a=1), key(1.587, "hold", a=0), key(0.892, "lin", sx=1.5),
                  key(1.042, "lin", sx=1.261), key(1.192, "lin", sx=1.004), key(1.342, "lin", sx=1.268), key(1.492, "lin", sx=1.5)]},
        {"id": "horse3_5", "z": -6, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.72, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(1.487, "hold", a=1), key(2.082, "lin", a=1), key(2.182, "hold", a=0), key(1.487, "lin", sx=-0.761),
                  key(1.637, "lin", sx=-0.881), key(1.787, "lin", sx=-0.992), key(1.937, "lin", sx=-1.093), key(2.087, "lin", sx=-1.184)]},
        {"id": "horse3_6", "z": -7, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.66, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(2.082, "hold", a=1), key(2.677, "lin", a=1), key(2.777, "hold", a=0), key(2.082, "lin", sx=-0.89),
                  key(2.232, "lin", sx=-0.95), key(2.382, "lin", sx=-1.001), key(2.532, "lin", sx=-1.041), key(2.682, "lin", sx=-1.072)]},
        {"id": "horse3_7", "z": -8, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.62, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(2.677, "hold", a=1), key(3.272, "lin", a=1), key(3.372, "hold", a=0), key(2.677, "lin", sx=-0.972),
                  key(2.827, "lin", sx=-0.991), key(2.977, "lin", sx=-1), key(3.127, "lin", sx=-0.999), key(3.277, "lin", sx=-0.988)]},
        {"id": "horse3_8", "z": -9, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.6, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(3.272, "hold", a=1), key(3.967, "hold", a=0), key(3.272, "lin", sx=-1.052), key(3.422, "lin", sx=-1.031),
                  key(3.572, "lin", sx=-1), key(3.722, "lin", sx=-1.032), key(3.872, "lin", sx=-1.053)]},
        {"id": "horse3_9", "z": -8, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.62, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(3.867, "lin", a=0), key(3.967, "hold", a=1), key(4.562, "hold", a=0), key(3.867, "lin", sx=-0.988),
                  key(4.017, "lin", sx=-0.999), key(4.167, "lin", sx=-1), key(4.317, "lin", sx=-0.991), key(4.467, "lin", sx=-0.972)]},
        {"id": "horse3_10", "z": -7, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.66, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(4.462, "lin", a=0), key(4.562, "hold", a=1), key(5.157, "hold", a=0), key(4.462, "lin", sx=-1.071),
                  key(4.612, "lin", sx=-1.04), key(4.762, "lin", sx=-0.999), key(4.912, "lin", sx=-0.949), key(5.062, "lin", sx=-0.888)]},
        {"id": "horse3_11", "z": -6, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.72, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(5.057, "lin", a=0), key(5.157, "hold", a=1), key(5.752, "hold", a=0), key(5.057, "lin", sx=-1.182),
                  key(5.207, "lin", sx=-1.091), key(5.357, "lin", sx=-0.989), key(5.507, "lin", sx=-0.878), key(5.657, "lin", sx=-0.758)]},
        {"id": "horse3_12", "z": 8, "sprite": "task_eject_pk_kar_pferdz90.png", "pivot": [0.49623, -0.05828], "s": 1.47222, "x": 0, "y": 0.1, "parent": "horse3", "b": 0.8, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 7.08}],
         "keys": [key(0, "hold", a=0), key(5.652, "lin", a=0), key(5.752, "hold", a=1), key(5.652, "lin", sx=1.5), key(5.802, "lin", sx=1.261),
                  key(5.952, "lin", sx=1.01), key(6.102, "lin", sx=1.187), key(6.252, "lin", sx=1.322), key(6.402, "lin", sx=1.399),
                  key(6.552, "lin", sx=1.419)]},
        {"id": "horse3_p10", "z": 10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse3", "b": 1,
         "keys": [key(0, "hold", a=1), key(0.892, "hold", a=0)]},
        {"id": "horse3_p7", "z": 7, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse3", "b": 1,
         "keys": [key(0, "hold", a=0), key(0.892, "hold", a=1), key(1.487, "hold", a=0), key(5.652, "hold", a=1)]},
        {"id": "horse3_p-10", "z": -10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse3", "b": 0.68,
         "keys": [key(0, "hold", a=0), key(1.487, "hold", a=1), key(5.652, "hold", a=0)]},
        {"id": "horse4",
         "keys": [key(0, "lin", x=2.32, y=-0.92, s=1), key(0.15, "lin", x=2.271, y=-0.893, s=0.984), key(0.3, "lin", x=2.203, y=-0.867, s=0.968),
                  key(0.45, "lin", x=2.116, y=-0.843, s=0.954), key(0.6, "lin", x=2.012, y=-0.82, s=0.94),
                  key(0.75, "lin", x=1.893, y=-0.798, s=0.927), key(0.9, "lin", x=1.759, y=-0.778, s=0.915),
                  key(1.05, "lin", x=1.614, y=-0.76, s=0.904), key(1.2, "lin", x=1.458, y=-0.744, s=0.894),
                  key(1.35, "lin", x=1.292, y=-0.729, s=0.886), key(1.5, "lin", x=1.118, y=-0.717, s=0.878),
                  key(1.65, "lin", x=0.937, y=-0.706, s=0.872), key(1.8, "lin", x=0.751, y=-0.697, s=0.867),
                  key(1.95, "lin", x=0.56, y=-0.691, s=0.863), key(2.1, "lin", x=0.367, y=-0.686, s=0.86),
                  key(2.25, "lin", x=0.171, y=-0.683, s=0.858), key(2.4, "lin", x=-0.026, y=-0.683, s=0.858),
                  key(2.55, "lin", x=-0.223, y=-0.684, s=0.859), key(2.7, "lin", x=-0.419, y=-0.687, s=0.861),
                  key(2.85, "lin", x=-0.612, y=-0.692, s=0.864), key(3, "lin", x=-0.801, y=-0.7, s=0.868),
                  key(3.15, "lin", x=-0.986, y=-0.709, s=0.874), key(3.3, "lin", x=-1.165, y=-0.72, s=0.88),
                  key(3.45, "lin", x=-1.337, y=-0.733, s=0.888), key(3.6, "lin", x=-1.5, y=-0.748, s=0.897),
                  key(3.75, "lin", x=-1.654, y=-0.765, s=0.907), key(3.9, "lin", x=-1.796, y=-0.783, s=0.918),
                  key(4.05, "lin", x=-1.926, y=-0.804, s=0.93), key(4.2, "lin", x=-2.041, y=-0.826, s=0.944),
                  key(4.35, "lin", x=-2.141, y=-0.849, s=0.958), key(4.5, "lin", x=-2.223, y=-0.874, s=0.972),
                  key(4.65, "lin", x=-2.286, y=-0.9, s=0.988), key(4.8, "lin", x=-2.329, y=-0.927, s=1.004),
                  key(4.95, "lin", x=-2.351, y=-0.955, s=1.021), key(5.1, "lin", x=-2.348, y=-0.984, s=1.038),
                  key(5.25, "lin", x=-2.322, y=-1.013, s=1.056), key(5.4, "lin", x=-2.27, y=-1.042, s=1.073),
                  key(5.55, "lin", x=-2.193, y=-1.07, s=1.09), key(5.7, "lin", x=-2.089, y=-1.098, s=1.107),
                  key(5.85, "lin", x=-1.959, y=-1.125, s=1.123), key(6, "lin", x=-1.822, y=-1.147, s=1.136),
                  key(6.15, "lin", x=-1.706, y=-1.163, s=1.146), key(6.3, "lin", x=-1.622, y=-1.173, s=1.152),
                  key(6.45, "lin", x=-1.577, y=-1.178, s=1.155), key(6.6, "lin", x=-1.575, y=-1.178, s=1.155)]},
        {"id": "horse4_4", "z": 8, "sprite": "task_eject_pk_kar_pferda90.png", "pivot": [0.5009, 0.00437], "s": 1.48, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.8, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=1), key(0.297, "lin", a=1), key(0.397, "hold", a=0), key(0, "lin", sx=1), key(0.15, "lin", sx=1.265),
                  key(0.3, "lin", sx=1.5)]},
        {"id": "horse4_5", "z": -6, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.72, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(0.297, "hold", a=1), key(0.892, "lin", a=1), key(0.992, "hold", a=0), key(0.297, "lin", sx=-0.761),
                  key(0.447, "lin", sx=-0.881), key(0.597, "lin", sx=-0.992), key(0.747, "lin", sx=-1.093), key(0.897, "lin", sx=-1.184)]},
        {"id": "horse4_6", "z": -7, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.66, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(0.892, "hold", a=1), key(1.487, "lin", a=1), key(1.587, "hold", a=0), key(0.892, "lin", sx=-0.89),
                  key(1.042, "lin", sx=-0.95), key(1.192, "lin", sx=-1.001), key(1.342, "lin", sx=-1.041), key(1.492, "lin", sx=-1.072)]},
        {"id": "horse4_7", "z": -8, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.62, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(1.487, "hold", a=1), key(2.082, "lin", a=1), key(2.182, "hold", a=0), key(1.487, "lin", sx=-0.972),
                  key(1.637, "lin", sx=-0.991), key(1.787, "lin", sx=-1), key(1.937, "lin", sx=-0.999), key(2.087, "lin", sx=-0.988)]},
        {"id": "horse4_8", "z": -9, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.6, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(2.082, "hold", a=1), key(2.777, "hold", a=0), key(2.082, "lin", sx=-1.052), key(2.232, "lin", sx=-1.031),
                  key(2.382, "lin", sx=-1), key(2.532, "lin", sx=-1.032), key(2.682, "lin", sx=-1.053)]},
        {"id": "horse4_9", "z": -8, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.62, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(2.677, "lin", a=0), key(2.777, "hold", a=1), key(3.372, "hold", a=0), key(2.677, "lin", sx=-0.988),
                  key(2.827, "lin", sx=-0.999), key(2.977, "lin", sx=-1), key(3.127, "lin", sx=-0.991), key(3.277, "lin", sx=-0.972)]},
        {"id": "horse4_10", "z": -7, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.66, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(3.272, "lin", a=0), key(3.372, "hold", a=1), key(3.967, "hold", a=0), key(3.272, "lin", sx=-1.071),
                  key(3.422, "lin", sx=-1.04), key(3.572, "lin", sx=-0.999), key(3.722, "lin", sx=-0.949), key(3.872, "lin", sx=-0.888)]},
        {"id": "horse4_11", "z": -6, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.72, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(3.867, "lin", a=0), key(3.967, "hold", a=1), key(4.562, "hold", a=0), key(3.867, "lin", sx=-1.182),
                  key(4.017, "lin", sx=-1.091), key(4.167, "lin", sx=-0.989), key(4.317, "lin", sx=-0.878), key(4.467, "lin", sx=-0.758)]},
        {"id": "horse4_12", "z": 8, "sprite": "task_eject_pk_kar_pferdz90.png", "pivot": [0.49623, -0.05828], "s": 1.47222, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.8, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(4.462, "lin", a=0), key(4.562, "hold", a=1), key(5.157, "hold", a=0), key(4.462, "lin", sx=1.5),
                  key(4.612, "lin", sx=1.261), key(4.762, "lin", sx=1.004), key(4.912, "lin", sx=1.268), key(5.062, "lin", sx=1.5)]},
        {"id": "horse4_13", "z": 11, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.88, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(5.057, "lin", a=0), key(5.157, "hold", a=1), key(5.752, "hold", a=0), key(5.057, "lin", sx=0.761),
                  key(5.207, "lin", sx=0.881), key(5.357, "lin", sx=0.992), key(5.507, "lin", sx=1.093), key(5.657, "lin", sx=1.184)]},
        {"id": "horse4_14", "z": 14, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse4", "b": 0.94, "tint": "#ffffff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 9.44}],
         "keys": [key(0, "hold", a=0), key(5.652, "lin", a=0), key(5.752, "hold", a=1), key(5.652, "lin", sx=0.89), key(5.802, "lin", sx=0.95),
                  key(5.952, "lin", sx=0.998), key(6.102, "lin", sx=1.03), key(6.252, "lin", sx=1.049), key(6.402, "lin", sx=1.058),
                  key(6.552, "lin", sx=1.061)]},
        {"id": "horse4_p10", "z": 10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse4", "b": 1,
         "keys": [key(0, "hold", a=0), key(5.057, "hold", a=1)]},
        {"id": "horse4_p7", "z": 7, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse4", "b": 1,
         "keys": [key(0, "hold", a=1), key(0.297, "hold", a=0), key(4.462, "hold", a=1), key(5.057, "hold", a=0)]},
        {"id": "horse4_p-10", "z": -10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse4", "b": 0.68,
         "keys": [key(0, "hold", a=0), key(0.297, "hold", a=1), key(4.462, "hold", a=0)]},
        {"id": "horse5",
         "keys": [key(0, "lin", x=1.468, y=-0.745, s=0.895), key(0.15, "lin", x=1.303, y=-0.73, s=0.886), key(0.3, "lin", x=1.13, y=-0.718, s=0.879),
                  key(0.45, "lin", x=0.95, y=-0.707, s=0.872), key(0.6, "lin", x=0.764, y=-0.698, s=0.867),
                  key(0.75, "lin", x=0.573, y=-0.691, s=0.863), key(0.9, "lin", x=0.38, y=-0.686, s=0.86),
                  key(1.05, "lin", x=0.184, y=-0.683, s=0.858), key(1.2, "lin", x=-0.013, y=-0.683, s=0.858),
                  key(1.35, "lin", x=-0.21, y=-0.684, s=0.859), key(1.5, "lin", x=-0.406, y=-0.687, s=0.86),
                  key(1.65, "lin", x=-0.599, y=-0.692, s=0.863), key(1.8, "lin", x=-0.789, y=-0.699, s=0.868),
                  key(1.95, "lin", x=-0.974, y=-0.708, s=0.873), key(2.1, "lin", x=-1.153, y=-0.719, s=0.88),
                  key(2.25, "lin", x=-1.326, y=-0.732, s=0.887), key(2.4, "lin", x=-1.49, y=-0.747, s=0.896),
                  key(2.55, "lin", x=-1.644, y=-0.764, s=0.906), key(2.7, "lin", x=-1.787, y=-0.782, s=0.917),
                  key(2.85, "lin", x=-1.918, y=-0.802, s=0.93), key(3, "lin", x=-2.034, y=-0.824, s=0.943),
                  key(3.15, "lin", x=-2.135, y=-0.848, s=0.957), key(3.3, "lin", x=-2.218, y=-0.872, s=0.971),
                  key(3.45, "lin", x=-2.283, y=-0.898, s=0.987), key(3.6, "lin", x=-2.327, y=-0.925, s=1.003),
                  key(3.75, "lin", x=-2.35, y=-0.953, s=1.02), key(3.9, "lin", x=-2.349, y=-0.982, s=1.037),
                  key(4.05, "lin", x=-2.325, y=-1.011, s=1.054), key(4.2, "lin", x=-2.275, y=-1.04, s=1.072),
                  key(4.35, "lin", x=-2.199, y=-1.068, s=1.089), key(4.5, "lin", x=-2.097, y=-1.096, s=1.106),
                  key(4.65, "lin", x=-1.968, y=-1.123, s=1.122), key(4.8, "lin", x=-1.815, y=-1.148, s=1.137),
                  key(4.95, "lin", x=-1.637, y=-1.172, s=1.151), key(5.1, "lin", x=-1.436, y=-1.193, s=1.163),
                  key(5.25, "lin", x=-1.214, y=-1.211, s=1.174), key(5.4, "lin", x=-0.975, y=-1.226, s=1.183),
                  key(5.55, "lin", x=-0.721, y=-1.238, s=1.19), key(5.7, "lin", x=-0.456, y=-1.246, s=1.195),
                  key(5.85, "lin", x=-0.183, y=-1.251, s=1.198), key(6, "lin", x=0.062, y=-1.252, s=1.199),
                  key(6.15, "lin", x=0.245, y=-1.25, s=1.198), key(6.3, "lin", x=0.368, y=-1.248, s=1.197),
                  key(6.45, "lin", x=0.43, y=-1.247, s=1.196), key(6.6, "lin", x=0.433, y=-1.247, s=1.196)]},
        {"id": "horse5_6", "z": -7, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.66, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=1), key(0.297, "lin", a=1), key(0.397, "hold", a=0), key(0, "lin", sx=-1), key(0.15, "lin", sx=-1.041),
                  key(0.3, "lin", sx=-1.072)]},
        {"id": "horse5_7", "z": -8, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.62, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(0.297, "hold", a=1), key(0.892, "lin", a=1), key(0.992, "hold", a=0), key(0.297, "lin", sx=-0.972),
                  key(0.447, "lin", sx=-0.991), key(0.597, "lin", sx=-1), key(0.747, "lin", sx=-0.999), key(0.897, "lin", sx=-0.988)]},
        {"id": "horse5_8", "z": -9, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.6, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(0.892, "hold", a=1), key(1.587, "hold", a=0), key(0.892, "lin", sx=-1.052), key(1.042, "lin", sx=-1.031),
                  key(1.192, "lin", sx=-1), key(1.342, "lin", sx=-1.032), key(1.492, "lin", sx=-1.053)]},
        {"id": "horse5_9", "z": -8, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.62, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(1.487, "lin", a=0), key(1.587, "hold", a=1), key(2.182, "hold", a=0), key(1.487, "lin", sx=-0.988),
                  key(1.637, "lin", sx=-0.999), key(1.787, "lin", sx=-1), key(1.937, "lin", sx=-0.991), key(2.087, "lin", sx=-0.972)]},
        {"id": "horse5_10", "z": -7, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.66, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(2.082, "lin", a=0), key(2.182, "hold", a=1), key(2.777, "hold", a=0), key(2.082, "lin", sx=-1.071),
                  key(2.232, "lin", sx=-1.04), key(2.382, "lin", sx=-0.999), key(2.532, "lin", sx=-0.949), key(2.682, "lin", sx=-0.888)]},
        {"id": "horse5_11", "z": -6, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.72, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(2.677, "lin", a=0), key(2.777, "hold", a=1), key(3.372, "hold", a=0), key(2.677, "lin", sx=-1.182),
                  key(2.827, "lin", sx=-1.091), key(2.977, "lin", sx=-0.989), key(3.127, "lin", sx=-0.878), key(3.277, "lin", sx=-0.758)]},
        {"id": "horse5_12", "z": 8, "sprite": "task_eject_pk_kar_pferdz90.png", "pivot": [0.49623, -0.05828], "s": 1.47222, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.8, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(3.272, "lin", a=0), key(3.372, "hold", a=1), key(3.967, "hold", a=0), key(3.272, "lin", sx=1.5),
                  key(3.422, "lin", sx=1.261), key(3.572, "lin", sx=1.004), key(3.722, "lin", sx=1.268), key(3.872, "lin", sx=1.5)]},
        {"id": "horse5_13", "z": 11, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.88, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(3.867, "lin", a=0), key(3.967, "hold", a=1), key(4.562, "hold", a=0), key(3.867, "lin", sx=0.761),
                  key(4.017, "lin", sx=0.881), key(4.167, "lin", sx=0.992), key(4.317, "lin", sx=1.093), key(4.467, "lin", sx=1.184)]},
        {"id": "horse5_14", "z": 14, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.94, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(4.462, "lin", a=0), key(4.562, "hold", a=1), key(5.157, "hold", a=0), key(4.462, "lin", sx=0.89),
                  key(4.612, "lin", sx=0.95), key(4.762, "lin", sx=1.001), key(4.912, "lin", sx=1.041), key(5.062, "lin", sx=1.072)]},
        {"id": "horse5_15", "z": 17, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse5", "b": 0.98, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(5.057, "lin", a=0), key(5.157, "hold", a=1), key(5.752, "hold", a=0), key(5.057, "lin", sx=0.972),
                  key(5.207, "lin", sx=0.991), key(5.357, "lin", sx=1), key(5.507, "lin", sx=0.999), key(5.657, "lin", sx=0.988)]},
        {"id": "horse5_16", "z": 20, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse5", "b": 1, "tint": "#ffe2ea", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 11.8}],
         "keys": [key(0, "hold", a=0), key(5.652, "lin", a=0), key(5.752, "hold", a=1), key(5.652, "lin", sx=1.052), key(5.802, "lin", sx=1.031),
                  key(5.952, "lin", sx=1.001), key(6.102, "lin", sx=1.023), key(6.252, "lin", sx=1.037), key(6.402, "lin", sx=1.044),
                  key(6.552, "lin", sx=1.045)]},
        {"id": "horse5_p16", "z": 16, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse5", "b": 1,
         "keys": [key(0, "hold", a=0), key(5.057, "hold", a=1)]},
        {"id": "horse5_p10", "z": 10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse5", "b": 1,
         "keys": [key(0, "hold", a=0), key(3.867, "hold", a=1), key(5.057, "hold", a=0)]},
        {"id": "horse5_p7", "z": 7, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse5", "b": 1,
         "keys": [key(0, "hold", a=0), key(3.272, "hold", a=1), key(3.867, "hold", a=0)]},
        {"id": "horse5_p-10", "z": -10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse5", "b": 0.68,
         "keys": [key(0, "hold", a=1), key(3.272, "hold", a=0)]},
        {"id": "horse6",
         "keys": [key(0, "lin", x=0, y=-0.683, s=0.858), key(0.15, "lin", x=-0.197, y=-0.684, s=0.858), key(0.3, "lin", x=-0.393, y=-0.687, s=0.86),
                  key(0.45, "lin", x=-0.586, y=-0.692, s=0.863), key(0.6, "lin", x=-0.776, y=-0.699, s=0.867),
                  key(0.75, "lin", x=-0.962, y=-0.707, s=0.873), key(0.9, "lin", x=-1.142, y=-0.718, s=0.879),
                  key(1.05, "lin", x=-1.315, y=-0.731, s=0.887), key(1.2, "lin", x=-1.479, y=-0.746, s=0.896),
                  key(1.35, "lin", x=-1.634, y=-0.762, s=0.906), key(1.5, "lin", x=-1.778, y=-0.781, s=0.917),
                  key(1.65, "lin", x=-1.909, y=-0.801, s=0.929), key(1.8, "lin", x=-2.027, y=-0.823, s=0.942),
                  key(1.95, "lin", x=-2.128, y=-0.846, s=0.956), key(2.1, "lin", x=-2.213, y=-0.871, s=0.97),
                  key(2.25, "lin", x=-2.279, y=-0.897, s=0.986), key(2.4, "lin", x=-2.325, y=-0.924, s=1.002),
                  key(2.55, "lin", x=-2.349, y=-0.952, s=1.019), key(2.7, "lin", x=-2.35, y=-0.98, s=1.036),
                  key(2.85, "lin", x=-2.327, y=-1.009, s=1.053), key(3, "lin", x=-2.279, y=-1.038, s=1.071),
                  key(3.15, "lin", x=-2.205, y=-1.066, s=1.088), key(3.3, "lin", x=-2.104, y=-1.094, s=1.104),
                  key(3.45, "lin", x=-1.978, y=-1.121, s=1.12), key(3.6, "lin", x=-1.826, y=-1.147, s=1.136),
                  key(3.75, "lin", x=-1.649, y=-1.17, s=1.15), key(3.9, "lin", x=-1.45, y=-1.191, s=1.162),
                  key(4.05, "lin", x=-1.23, y=-1.21, s=1.174), key(4.2, "lin", x=-0.991, y=-1.225, s=1.183),
                  key(4.35, "lin", x=-0.738, y=-1.237, s=1.19), key(4.5, "lin", x=-0.473, y=-1.246, s=1.195),
                  key(4.65, "lin", x=-0.202, y=-1.251, s=1.198), key(4.8, "lin", x=0.073, y=-1.252, s=1.199),
                  key(4.95, "lin", x=0.347, y=-1.249, s=1.197), key(5.1, "lin", x=0.616, y=-1.242, s=1.193),
                  key(5.25, "lin", x=0.875, y=-1.231, s=1.186), key(5.4, "lin", x=1.12, y=-1.217, s=1.178), key(5.55, "lin", x=1.35, y=-1.2, s=1.168),
                  key(5.7, "lin", x=1.559, y=-1.18, s=1.156), key(5.85, "lin", x=1.746, y=-1.158, s=1.142), key(6, "lin", x=1.893, y=-1.136, s=1.129),
                  key(6.15, "lin", x=1.991, y=-1.119, s=1.119), key(6.3, "lin", x=2.05, y=-1.107, s=1.112),
                  key(6.45, "lin", x=2.078, y=-1.101, s=1.108), key(6.6, "lin", x=2.079, y=-1.1, s=1.108)]},
        {"id": "horse6_8", "z": -9, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.6, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=1), key(0.397, "hold", a=0), key(0, "lin", sx=-1), key(0.15, "lin", sx=-1.031), key(0.3, "lin", sx=-1.053)]},
        {"id": "horse6_9", "z": -8, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.62, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(0.297, "lin", a=0), key(0.397, "hold", a=1), key(0.992, "hold", a=0), key(0.297, "lin", sx=-0.988),
                  key(0.447, "lin", sx=-0.999), key(0.597, "lin", sx=-1), key(0.747, "lin", sx=-0.991), key(0.897, "lin", sx=-0.972)]},
        {"id": "horse6_10", "z": -7, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.66, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(0.892, "lin", a=0), key(0.992, "hold", a=1), key(1.587, "hold", a=0), key(0.892, "lin", sx=-1.071),
                  key(1.042, "lin", sx=-1.04), key(1.192, "lin", sx=-0.999), key(1.342, "lin", sx=-0.949), key(1.492, "lin", sx=-0.888)]},
        {"id": "horse6_11", "z": -6, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.72, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(1.487, "lin", a=0), key(1.587, "hold", a=1), key(2.182, "hold", a=0), key(1.487, "lin", sx=-1.182),
                  key(1.637, "lin", sx=-1.091), key(1.787, "lin", sx=-0.989), key(1.937, "lin", sx=-0.878), key(2.087, "lin", sx=-0.758)]},
        {"id": "horse6_12", "z": 8, "sprite": "task_eject_pk_kar_pferdz90.png", "pivot": [0.49623, -0.05828], "s": 1.47222, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.8, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(2.082, "lin", a=0), key(2.182, "hold", a=1), key(2.777, "hold", a=0), key(2.082, "lin", sx=1.5),
                  key(2.232, "lin", sx=1.261), key(2.382, "lin", sx=1.004), key(2.532, "lin", sx=1.268), key(2.682, "lin", sx=1.5)]},
        {"id": "horse6_13", "z": 11, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.88, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(2.677, "lin", a=0), key(2.777, "hold", a=1), key(3.372, "hold", a=0), key(2.677, "lin", sx=0.761),
                  key(2.827, "lin", sx=0.881), key(2.977, "lin", sx=0.992), key(3.127, "lin", sx=1.093), key(3.277, "lin", sx=1.184)]},
        {"id": "horse6_14", "z": 14, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.94, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(3.272, "lin", a=0), key(3.372, "hold", a=1), key(3.967, "hold", a=0), key(3.272, "lin", sx=0.89),
                  key(3.422, "lin", sx=0.95), key(3.572, "lin", sx=1.001), key(3.722, "lin", sx=1.041), key(3.872, "lin", sx=1.072)]},
        {"id": "horse6_15", "z": 17, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.98, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(3.867, "lin", a=0), key(3.967, "hold", a=1), key(4.562, "hold", a=0), key(3.867, "lin", sx=0.972),
                  key(4.017, "lin", sx=0.991), key(4.167, "lin", sx=1), key(4.317, "lin", sx=0.999), key(4.467, "lin", sx=0.988)]},
        {"id": "horse6_16", "z": 20, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse6", "b": 1, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(4.462, "lin", a=0), key(4.562, "hold", a=1), key(5.057, "lin", a=1), key(5.157, "hold", a=0),
                  key(4.462, "lin", sx=1.052), key(4.612, "lin", sx=1.031), key(4.762, "lin", sx=1), key(4.912, "lin", sx=1.032),
                  key(5.062, "lin", sx=1.053)]},
        {"id": "horse6_17", "z": 17, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.98, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(5.057, "hold", a=1), key(5.652, "lin", a=1), key(5.752, "hold", a=0), key(5.057, "lin", sx=0.988),
                  key(5.207, "lin", sx=0.999), key(5.357, "lin", sx=1), key(5.507, "lin", sx=0.991), key(5.657, "lin", sx=0.972)]},
        {"id": "horse6_18", "z": 14, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse6", "b": 0.94, "tint": "#e4ecff", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 14.16}],
         "keys": [key(0, "hold", a=0), key(5.652, "hold", a=1), key(5.652, "lin", sx=1.071), key(5.802, "lin", sx=1.04), key(5.952, "lin", sx=1.002),
                  key(6.102, "lin", sx=0.965), key(6.252, "lin", sx=0.937), key(6.402, "lin", sx=0.919), key(6.552, "lin", sx=0.914)]},
        {"id": "horse6_p16", "z": 16, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse6", "b": 1,
         "keys": [key(0, "hold", a=0), key(3.867, "hold", a=1), key(5.652, "hold", a=0)]},
        {"id": "horse6_p10", "z": 10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse6", "b": 1,
         "keys": [key(0, "hold", a=0), key(2.677, "hold", a=1), key(3.867, "hold", a=0), key(5.652, "hold", a=1)]},
        {"id": "horse6_p7", "z": 7, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse6", "b": 1,
         "keys": [key(0, "hold", a=0), key(2.082, "hold", a=1), key(2.677, "hold", a=0)]},
        {"id": "horse6_p-10", "z": -10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse6", "b": 0.68,
         "keys": [key(0, "hold", a=1), key(2.082, "hold", a=0)]},
        {"id": "horse7",
         "keys": [key(0, "lin", x=-1.468, y=-0.745, s=0.895), key(0.15, "lin", x=-1.624, y=-0.761, s=0.905),
                  key(0.3, "lin", x=-1.769, y=-0.78, s=0.916), key(0.45, "lin", x=-1.901, y=-0.8, s=0.928),
                  key(0.6, "lin", x=-2.019, y=-0.821, s=0.941), key(0.75, "lin", x=-2.122, y=-0.844, s=0.955),
                  key(0.9, "lin", x=-2.208, y=-0.869, s=0.969), key(1.05, "lin", x=-2.275, y=-0.895, s=0.985),
                  key(1.2, "lin", x=-2.322, y=-0.922, s=1.001), key(1.35, "lin", x=-2.348, y=-0.95, s=1.018),
                  key(1.5, "lin", x=-2.351, y=-0.978, s=1.035), key(1.65, "lin", x=-2.329, y=-1.007, s=1.052),
                  key(1.8, "lin", x=-2.283, y=-1.036, s=1.069), key(1.95, "lin", x=-2.21, y=-1.065, s=1.087),
                  key(2.1, "lin", x=-2.112, y=-1.093, s=1.103), key(2.25, "lin", x=-1.987, y=-1.119, s=1.119),
                  key(2.4, "lin", x=-1.837, y=-1.145, s=1.135), key(2.55, "lin", x=-1.662, y=-1.169, s=1.149),
                  key(2.7, "lin", x=-1.464, y=-1.19, s=1.162), key(2.85, "lin", x=-1.245, y=-1.209, s=1.173),
                  key(3, "lin", x=-1.008, y=-1.224, s=1.182), key(3.15, "lin", x=-0.755, y=-1.237, s=1.19),
                  key(3.3, "lin", x=-0.491, y=-1.245, s=1.195), key(3.45, "lin", x=-0.22, y=-1.25, s=1.198),
                  key(3.6, "lin", x=0.055, y=-1.252, s=1.199), key(3.75, "lin", x=0.329, y=-1.249, s=1.197),
                  key(3.9, "lin", x=0.598, y=-1.242, s=1.193), key(4.05, "lin", x=0.858, y=-1.232, s=1.187),
                  key(4.2, "lin", x=1.105, y=-1.218, s=1.179), key(4.35, "lin", x=1.335, y=-1.201, s=1.169),
                  key(4.5, "lin", x=1.546, y=-1.182, s=1.157), key(4.65, "lin", x=1.735, y=-1.159, s=1.143),
                  key(4.8, "lin", x=1.9, y=-1.135, s=1.129), key(4.95, "lin", x=2.04, y=-1.109, s=1.113), key(5.1, "lin", x=2.154, y=-1.081, s=1.097),
                  key(5.25, "lin", x=2.242, y=-1.053, s=1.08), key(5.4, "lin", x=2.304, y=-1.024, s=1.063),
                  key(5.55, "lin", x=2.341, y=-0.995, s=1.045), key(5.7, "lin", x=2.353, y=-0.967, s=1.028),
                  key(5.85, "lin", x=2.341, y=-0.938, s=1.011), key(6, "lin", x=2.311, y=-0.914, s=0.996),
                  key(6.15, "lin", x=2.278, y=-0.896, s=0.986), key(6.3, "lin", x=2.25, y=-0.884, s=0.978),
                  key(6.45, "lin", x=2.234, y=-0.878, s=0.975), key(6.6, "lin", x=2.234, y=-0.878, s=0.975)]},
        {"id": "horse7_10", "z": -7, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.66, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=1), key(0.397, "hold", a=0), key(0, "lin", sx=-1), key(0.15, "lin", sx=-0.949), key(0.3, "lin", sx=-0.889)]},
        {"id": "horse7_11", "z": -6, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.72, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(0.297, "lin", a=0), key(0.397, "hold", a=1), key(0.992, "hold", a=0), key(0.297, "lin", sx=-1.182),
                  key(0.447, "lin", sx=-1.091), key(0.597, "lin", sx=-0.989), key(0.747, "lin", sx=-0.878), key(0.897, "lin", sx=-0.758)]},
        {"id": "horse7_12", "z": 8, "sprite": "task_eject_pk_kar_pferdz90.png", "pivot": [0.49623, -0.05828], "s": 1.47222, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.8, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(0.892, "lin", a=0), key(0.992, "hold", a=1), key(1.587, "hold", a=0), key(0.892, "lin", sx=1.5),
                  key(1.042, "lin", sx=1.261), key(1.192, "lin", sx=1.004), key(1.342, "lin", sx=1.268), key(1.492, "lin", sx=1.5)]},
        {"id": "horse7_13", "z": 11, "sprite": "task_eject_pk_kar_pferdz67.png", "pivot": [0.52238, -0.05132], "s": 1.4661, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.88, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(1.487, "lin", a=0), key(1.587, "hold", a=1), key(2.182, "hold", a=0), key(1.487, "lin", sx=0.761),
                  key(1.637, "lin", sx=0.881), key(1.787, "lin", sx=0.992), key(1.937, "lin", sx=1.093), key(2.087, "lin", sx=1.184)]},
        {"id": "horse7_14", "z": 14, "sprite": "task_eject_pk_kar_pferdz45.png", "pivot": [0.49121, -0.04104], "s": 1.46703, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.94, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(2.082, "lin", a=0), key(2.182, "hold", a=1), key(2.777, "hold", a=0), key(2.082, "lin", sx=0.89),
                  key(2.232, "lin", sx=0.95), key(2.382, "lin", sx=1.001), key(2.532, "lin", sx=1.041), key(2.682, "lin", sx=1.072)]},
        {"id": "horse7_15", "z": 17, "sprite": "task_eject_pk_kar_pferdz22.png", "pivot": [0.47866, -0.02765], "s": 1.1637, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.98, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(2.677, "lin", a=0), key(2.777, "hold", a=1), key(3.372, "hold", a=0), key(2.677, "lin", sx=0.972),
                  key(2.827, "lin", sx=0.991), key(2.977, "lin", sx=1), key(3.127, "lin", sx=0.999), key(3.277, "lin", sx=0.988)]},
        {"id": "horse7_16", "z": 20, "sprite": "task_eject_pk_kar_pferda00.png", "pivot": [0.48163, -0.01783], "s": 1.16271, "x": 0, "y": 0.1, "parent": "horse7", "b": 1, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(3.272, "lin", a=0), key(3.372, "hold", a=1), key(3.867, "lin", a=1), key(3.967, "hold", a=0),
                  key(3.272, "lin", sx=1.052), key(3.422, "lin", sx=1.031), key(3.572, "lin", sx=1), key(3.722, "lin", sx=1.032),
                  key(3.872, "lin", sx=1.053)]},
        {"id": "horse7_17", "z": 17, "sprite": "task_eject_pk_kar_pferda22.png", "pivot": [0.50614, -0.00505], "s": 1.16254, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.98, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(3.867, "hold", a=1), key(4.462, "lin", a=1), key(4.562, "hold", a=0), key(3.867, "lin", sx=0.988),
                  key(4.017, "lin", sx=0.999), key(4.167, "lin", sx=1), key(4.317, "lin", sx=0.991), key(4.467, "lin", sx=0.972)]},
        {"id": "horse7_18", "z": 14, "sprite": "task_eject_pk_kar_pferda45.png", "pivot": [0.5376, 0.00125], "s": 1.46739, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.94, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(4.462, "hold", a=1), key(5.057, "lin", a=1), key(5.157, "hold", a=0), key(4.462, "lin", sx=1.071),
                  key(4.612, "lin", sx=1.04), key(4.762, "lin", sx=0.999), key(4.912, "lin", sx=0.949), key(5.062, "lin", sx=0.888)]},
        {"id": "horse7_19", "z": 11, "sprite": "task_eject_pk_kar_pferda67.png", "pivot": [0.58166, 0.00437], "s": 1.46667, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.88, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(5.057, "hold", a=1), key(5.652, "lin", a=1), key(5.752, "hold", a=0), key(5.057, "lin", sx=1.182),
                  key(5.207, "lin", sx=1.091), key(5.357, "lin", sx=0.989), key(5.507, "lin", sx=0.878), key(5.657, "lin", sx=0.758)]},
        {"id": "horse7_20", "z": 8, "sprite": "task_eject_pk_kar_pferda90.png", "pivot": [0.5009, 0.00437], "s": 1.48, "x": 0, "y": 0.1, "parent": "horse7", "b": 0.8, "tint": "#fff0d2", "wobble": [{"p": "y", "amp": 0.11, "f": 0.62, "ph": 16.52}],
         "keys": [key(0, "hold", a=0), key(5.652, "hold", a=1), key(5.652, "lin", sx=1.5), key(5.802, "lin", sx=1.261), key(5.952, "lin", sx=1.01),
                  key(6.102, "lin", sx=1.187), key(6.252, "lin", sx=1.322), key(6.402, "lin", sx=1.399), key(6.552, "lin", sx=1.419)]},
        {"id": "horse7_p16", "z": 16, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse7", "b": 1,
         "keys": [key(0, "hold", a=0), key(2.677, "hold", a=1), key(4.462, "hold", a=0)]},
        {"id": "horse7_p10", "z": 10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse7", "b": 1,
         "keys": [key(0, "hold", a=0), key(1.487, "hold", a=1), key(2.677, "hold", a=0), key(4.462, "hold", a=1), key(5.652, "hold", a=0)]},
        {"id": "horse7_p7", "z": 7, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse7", "b": 1,
         "keys": [key(0, "hold", a=0), key(0.892, "hold", a=1), key(1.487, "hold", a=0), key(5.652, "hold", a=1)]},
        {"id": "horse7_p-10", "z": -10, "sprite": "task_eject_pk_kar_stange.png", "pivot": [0.49, 0.01262], "s": 1.11111, "x": 0, "y": 0, "parent": "horse7", "b": 0.68,
         "keys": [key(0, "hold", a=1), key(0.892, "hold", a=0)]},
    ],
    "player": {"keys": [key(0, "lin", x=0, y=0, s=1)]},
    "emitters": [
    ],
    "events": [ev(0, sound="organ", vol=0.5), ev(5.85, sound="click", vol=0.6)],
})

# ---------------------------------------------------------------------------- SKIP: Park - Popcorn und Pappclown
# Niemand fliegt. Die Popcornmaschine ploppt munter vor sich hin, keiner steht an der Bude. Daneben der
# Pappclown mit der winkenden Hand. Ganz langsam dreht er den Kopf - und schaut dich an. Plopp.
SCENES.append({
    "id": "skip_popcorn", "map": "park", "skip": True, "title": "Popcorn und Pappclown", "length": 6.4, "text": [1, 2.8], "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.08, x=-0.4, y=-0.6), key(3.9, z=1.14, x=-0.8, y=-0.5), key(4.6, z=1.32, x=-2.6, y=-0.3),
               key(6.4, z=1.34, x=-2.7, y=-0.3)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_pk_fair_bg.jpg", "z": -100},
        {"id": "lamp", "sprite": "task_eject_glow_s.png", "z": -30, "x": 1.3, "y": 0.1, "s": 7.1875, "tint": "#ffd090", "a": 0.3, "flicker": {"amp": 0.15, "f": 4}},
        {"id": "clownSh", "sprite": "task_eject_glow_s.png", "z": 1, "sx": 1.7, "sy": 0.42, "tint": "#0c0518", "x": -3.6, "y": -2.26, "a": 0.55, "s": 1.7969},
        {"id": "clown", "z": 2, "sprite": "task_eject_pk_clown_koerper.png", "pivot": [0.56507, 0.07029], "s": 1.24786, "x": -3.6, "y": -2.2, "wobble": [{"p": "rot", "amp": 0.5, "f": 0.45}]},
        {"id": "clownArm", "z": 1, "sprite": "task_eject_pk_clown_arm.png", "pivot": [0.21618, 0.20909], "s": 1.25362, "x": -3.22, "y": -0.78,
         "keys": [key(0, rot=-7), key(0.7, rot=9), key(1.4, rot=-7), key(2.1, rot=9), key(2.8, rot=-7), key(3.5, "out", rot=5),
                  key(3.62, "back", rot=3)]},
        {"id": "popper", "z": 4, "sprite": "task_eject_pk_maschine.png", "pivot": [0.48478, 0.04386], "s": 1.11198, "x": 1.3, "y": -1.32, "wobble": [{"p": "x", "amp": 0.006, "f": 9}, {"p": "rot", "amp": 0.22, "f": 7}]},
        {"id": "glass", "z": 6, "sprite": "task_eject_pk_glas.png", "pivot": [0.3873, -0.21863], "s": 3.35106, "x": 1.3, "y": -1.32},
        {"id": "bags", "z": 11, "sprite": "task_eject_pk_tueten.png", "pivot": [0.47843, 0.07647], "s": 1.16438, "x": -1.8, "y": -1.32},
        {"id": "counter", "z": 10, "sprite": "task_eject_pk_theke.png", "pivot": [0.49958, 0.46933], "s": 1.42908, "x": 0.4, "y": -2.2},
        {"id": "lampR", "sprite": "task_eject_glow_s.png", "z": 12, "sx": 1.5, "sy": 1.5, "tint": "#ffd890", "x": 1.3, "y": 0.3, "a": 0.22, "flicker": {"amp": 0.35, "f": 6}, "s": 1.7969},
        {"id": "kernel", "z": 12, "sprite": "task_eject_pk_popkorn.png", "pivot": [0.55652, 0.51765], "s": 1.2, "x": 0, "y": 0,
         "keys": [key(0, "hold", a=0, x=1.3, y=0.3, rot=0), key(5, "hold", a=1, x=1.3, y=0.3), key(5.55, "lin", x=-0.45, y=-1.18, rot=420, arc=1.3),
                  key(5.72, "out", x=-0.68, y=-1.18, rot=470, arc=0.16), key(5.86, "out", x=-0.8, y=-1.2, rot=500, arc=0.05)]},
        {"id": "clownkopf0", "z": 3, "sprite": "task_eject_pk_clown_kopf0.png", "pivot": [0.5233, -0.02887], "s": 1.25112, "x": -3.65, "y": -0.65,
         "keys": [key(0, "hold", a=1), key(3.6, "hold", a=0), key(0, rot=3), key(1.75, rot=0), key(3.5, rot=3), key(3.6, "hold", rot=3),
                  key(4.02, "in", rot=5), key(4.06, "out", rot=-1), key(4.18, rot=1), key(4.24, "out", rot=-3), key(4.36, rot=-1),
                  key(4.42, "out", rot=-6), key(4.62, rot=-3), key(5.3, "hold", rot=-3), key(5.42, "out", rot=-9), key(6.4, rot=-10)]},
        {"id": "clownkopf1", "z": 3, "sprite": "task_eject_pk_clown_kopf1.png", "pivot": [0.5233, -0.02887], "s": 1.25112, "x": -3.65, "y": -0.65,
         "keys": [key(0, "hold", a=0), key(3.6, "hold", a=1), key(4.02, "hold", a=0), key(0, rot=3), key(1.75, rot=0), key(3.5, rot=3),
                  key(3.6, "hold", rot=3), key(4.02, "in", rot=5), key(4.06, "out", rot=-1), key(4.18, rot=1), key(4.24, "out", rot=-3),
                  key(4.36, rot=-1), key(4.42, "out", rot=-6), key(4.62, rot=-3), key(5.3, "hold", rot=-3), key(5.42, "out", rot=-9),
                  key(6.4, rot=-10)]},
        {"id": "clownkopf2", "z": 3, "sprite": "task_eject_pk_clown_kopf2.png", "pivot": [0.5089, -0.02877], "s": 1.24889, "x": -3.65, "y": -0.65,
         "keys": [key(0, "hold", a=0), key(4.02, "hold", a=1), key(4.2, "hold", a=0), key(0, rot=3), key(1.75, rot=0), key(3.5, rot=3),
                  key(3.6, "hold", rot=3), key(4.02, "in", rot=5), key(4.06, "out", rot=-1), key(4.18, rot=1), key(4.24, "out", rot=-3),
                  key(4.36, rot=-1), key(4.42, "out", rot=-6), key(4.62, rot=-3), key(5.3, "hold", rot=-3), key(5.42, "out", rot=-9),
                  key(6.4, rot=-10)]},
        {"id": "clownkopf3", "z": 3, "sprite": "task_eject_pk_clown_kopf3.png", "pivot": [0.5, -0.02867], "s": 1.24887, "x": -3.65, "y": -0.65,
         "keys": [key(0, "hold", a=0), key(4.2, "hold", a=1), key(4.38, "hold", a=0), key(0, rot=3), key(1.75, rot=0), key(3.5, rot=3),
                  key(3.6, "hold", rot=3), key(4.02, "in", rot=5), key(4.06, "out", rot=-1), key(4.18, rot=1), key(4.24, "out", rot=-3),
                  key(4.36, rot=-1), key(4.42, "out", rot=-6), key(4.62, rot=-3), key(5.3, "hold", rot=-3), key(5.42, "out", rot=-9),
                  key(6.4, rot=-10)]},
        {"id": "clownkopf4", "z": 3, "sprite": "task_eject_pk_clown_kopf4.png", "pivot": [0.50554, -0.02867], "s": 1.24885, "x": -3.65, "y": -0.65,
         "keys": [key(0, "hold", a=0), key(4.38, "hold", a=1), key(5.3, "hold", a=0), key(0, rot=3), key(1.75, rot=0), key(3.5, rot=3),
                  key(3.6, "hold", rot=3), key(4.02, "in", rot=5), key(4.06, "out", rot=-1), key(4.18, rot=1), key(4.24, "out", rot=-3),
                  key(4.36, rot=-1), key(4.42, "out", rot=-6), key(4.62, rot=-3), key(5.3, "hold", rot=-3), key(5.42, "out", rot=-9),
                  key(6.4, rot=-10)]},
        {"id": "clownkopf5", "z": 3, "sprite": "task_eject_pk_clown_kopf5.png", "pivot": [0.50554, -0.02867], "s": 1.24885, "x": -3.65, "y": -0.65,
         "keys": [key(0, "hold", a=0), key(5.3, "hold", a=1), key(0, rot=3), key(1.75, rot=0), key(3.5, rot=3), key(3.6, "hold", rot=3),
                  key(4.02, "in", rot=5), key(4.06, "out", rot=-1), key(4.18, rot=1), key(4.24, "out", rot=-3), key(4.36, rot=-1),
                  key(4.42, "out", rot=-6), key(4.62, rot=-3), key(5.3, "hold", rot=-3), key(5.42, "out", rot=-9), key(6.4, rot=-10)]},
    ],
    "player": {"keys": [key(0, "lin", x=0, y=0, s=1)]},
    "emitters": [
        em("task_eject_pk_popkorn.png", 5, t0=0, t1=6.2, rate=11, area=[1.16, 0.24, 1.44, 0.3], vel=[-1, 0.5, 1, 1.5], acc=[0, -6], life=[0.4, 0.62], size=[0.12, 0.17], spin=[-300, 300], rot=[0, 360], a=1),
        em("task_eject_mote.png", 9, t0=0, t1=6.4, rate=5, area=[-5, -2, 4, 2], vel=[-0.08, 0.02, 0.08, 0.12], life=[2.5, 4.5], size=[0.03, 0.07], tint="#ffd8a0", a=0.6),
    ],
    "events": [ev(0.3, sound="pop", vol=0.3), ev(0.7, sound="pop", vol=0.3), ev(0.9, sound="pop", vol=0.3), ev(1.4, sound="pop", vol=0.3),
               ev(1.6, sound="pop", vol=0.3), ev(2.1, sound="pop", vol=0.3), ev(2.5, sound="pop", vol=0.3), ev(2.6, sound="pop", vol=0.3),
               ev(3, sound="pop", vol=0.3), ev(3.5, sound="pop", vol=0.3), ev(3.9, sound="pop", vol=0.3), ev(4.4, sound="pop", vol=0.3),
               ev(5.8, sound="pop", vol=0.3), ev(3.7, sound="creak", vol=0.45), ev(5, sound="pop", vol=0.8)],
})


# ============================================================================ Amberhive (Bienenstock-Station)
# Stil V2 "Bernsteinlicht": alle Bilder in Blender modelliert und gerendert (UnknownsAtlas/tools/hive/blender/eject_<szene>.py,
# Kino-Schraegblick wie die Karte). Lage und Anker jedes Bildes stehen in tools/hive/art/eject/<bild>.json und werden hier
# gelesen (_hv), ebenso die Punkte der Szenen (<szene>_pts.json): nach einem neuen Rendern genuegt dieser Lauf.
import math  # noqa: E402

HV = "task_eject_hive_"
_HV_ART = Path(__file__).resolve().parent / "hive" / "art" / "eject"


def _hvm(name):
    return json.loads((_HV_ART / f"{name}.json").read_text(encoding="utf-8"))


def _r4(v):
    return round(v, 4)


def _hv(oid, name, z, **kw):
    """Objekt aus einem gerenderten Bild: liegt dort, wo es modelliert wurde (Anker aus den Metadaten), kw ueberschreibt."""
    m = _hvm(name)
    o = {"id": oid, "sprite": m["sprite"], "z": z}
    if "pivot" in m:
        o.update(pivot=m["pivot"], x=m["px"], y=m["py"])
    else:
        o.update(x=m["cx"], y=m["cy"])
    o.update(kw)
    return o


def _hv_glow(oid, x, y, s, z=-50, tint="#ffc860", a=0.45, amp=0.15, f=5.0, **kw):
    o = {"id": oid, "sprite": "task_eject_glow.png", "z": z, "x": _r4(x), "y": _r4(y), "s": s, "tint": tint, "a": a,
         "flicker": {"amp": amp, "f": f}}
    o.update(kw)
    return o


def _hv_rel(p, base):
    return (_r4(p[0] - base[0]), _r4(p[1] - base[1]))


HV_BEE_PIV = _hvm("bee")["pivot"]      # Biene: Anker = Mitte des Bruststuecks
HV_WING_PIV = _hvm("wing")["pivot"]    # Fluegel: Anker = Wurzel


def _hv_bee(bid, z, keys, s=0.55, parent=None, flap=None, bob=None, wing_keys=None):
    """Biene mit zwei Fluegeln (Kinder). flap = [(t0, t1, amp)] schnelles Schlagen auf sy, bob = Schweben."""
    b = {"id": bid, "sprite": HV + "bee.png", "z": z, "pivot": HV_BEE_PIV, "s": s, "keys": keys}
    if parent:
        b["parent"] = parent
    if bob:
        b["wobble"] = bob
    out = [b]
    for k, (wx, wy, rot, ws, dz, bb, ph) in enumerate(((0.0, 0.134, 24, 1.0, 1, 1.0, 0.0), (-0.07, 0.19, 46, 0.82, -1, 0.82, 1.6))):
        w = {"id": f"{bid}_w{k}", "sprite": HV + "wing.png", "parent": bid, "z": z + dz, "x": wx, "y": wy, "rot": rot, "s": ws,
             "pivot": HV_WING_PIV, "a": 0.88, "b": bb,
             "wobble": [{"p": "sy", "amp": amp, "f": 23 + k * 2, "t0": t0, "t1": t1, "ph": ph} for t0, t1, amp in (flap or [(0, 99, 0.55)])]}
        if wing_keys:
            w["keys"] = [key(t, e, rot=rot + d * (1 + k * 0.4)) for t, e, d in wing_keys]
        out.append(w)
    return out


# ---------------------------------------------------------------------------- Amberhive: Schwarm
# Kronensaal: kuehler Wabenboden, Petrol-Teppich, leuchtende Wachswand, hinten die runde Kronenoeffnung zum Abendhimmel.
# Der Spieler steht auf dem Teppich, Bienen schwirren von allen Seiten heran und packen zu. Ein Ruck, der Schwarm hebt
# ihn hoch, schwebt mit ihm durch die Oeffnung und traegt ihn in den Sonnenuntergang, bis er ein Punkt vor der Sonne ist.
_hv_sw = _hvm("swarm_pts")
HV_SW_P0 = (-0.5, _hv_sw["floor"] + 0.5)               # Spielermitte am Boden
HV_SW_END = (_r4(_hv_sw["sun"][0] - 0.05), _r4(_hv_sw["sun"][1] + 0.14))
HV_SW_LIFT = 2.3
HV_SW_BEES = [  # id, z, Ziel (relativ zum Trageobjekt), Start (relativ), Ankunft, Blickrichtung
    ("hb1", 3, (-0.45, 0.62), (-6.4, 2.6), 1.25, 1), ("hb2", 3, (0.45, 0.66), (7.2, 3.2), 1.45, -1),
    ("hb3", -3, (0.05, 0.94), (2.5, 6.0), 1.7, -1), ("hb4", 4, (-0.68, 0.06), (-6.6, 0.6), 1.85, 1),
    ("hb5", 4, (0.68, 0.1), (7.4, 1.4), 2.0, -1), ("hb6", -4, (-0.25, 1.02), (-3.4, 6.0), 2.1, 1),
]
_hv_sw_objs = [
    _hv("bg", "swarm_bg", -100),
    _hv_glow("sunGlow", _hv_sw["sun"][0], _hv_sw["sun"][1], 2.6, z=-90, tint="#ffcf88", a=0.5, amp=0.08, f=1.5),
    {"id": "shaft", "sprite": "task_eject_glow.png", "z": -60, "x": 0.5, "y": -1.0, "sx": 3.8, "sy": 4.6, "tint": "#ffd890", "a": 0.16,
     "flicker": {"amp": 0.06, "f": 0.7}},
]
for i, (lx, ly) in enumerate(_hv_sw["lamps"]):             # Laternen haengen an Ketten und schaukeln leise
    _hv_sw_objs.append(_hv(f"lamp{i}", "swarm_lamp", -40, x=lx, y=ly,
                           wobble=[{"p": "rot", "amp": 2.5, "f": 0.42 + 0.07 * i, "ph": 1.7 * i}]))
    _hv_sw_objs.append({"id": f"lampGlow{i}", "sprite": "task_eject_glow.png", "parent": f"lamp{i}", "z": -39, "x": 0, "y": -0.93, "s": 1.5,
                        "tint": "#ffc060", "a": 0.5, "flicker": {"amp": 0.2, "f": 5 - 0.7 * i}})
_hv_sw_objs += [
    _hv("shadow", "shadow", -2, x=HV_SW_P0[0] + 0.04, y=_r4(_hv_sw["floor"] + 0.02),
        keys=[key(0, "lin", a=0.9, sx=1, sy=1), key(HV_SW_LIFT, "hold", a=0.9, sx=1, sy=1), key(HV_SW_LIFT + 0.5, "out", a=0.5, sx=0.8, sy=0.8),
              key(3.6, "io", a=0, sx=0.4, sy=0.4)]),
    {"id": "carry", "keys": [key(0, "lin", x=HV_SW_P0[0], y=HV_SW_P0[1], s=1, a=1),
                             key(HV_SW_LIFT, "hold", x=HV_SW_P0[0], y=HV_SW_P0[1], s=1),
                             key(HV_SW_LIFT + 0.45, "out", y=_r4(HV_SW_P0[1] + 0.35)), key(3.6, "io", x=-0.2, y=-0.55, s=0.85),
                             key(5.0, "io", x=0.75, y=1.15, s=0.4), key(6.2, "in", x=HV_SW_END[0], y=HV_SW_END[1], s=0.05, a=1),
                             key(6.3, "lin", a=0)],
     "wobble": [{"p": "x", "amp": 0.06, "f": 0.9, "t0": HV_SW_LIFT + 0.3, "t1": 6.0}]},
]
for i, (bid, z, end, start, arrive, face) in enumerate(HV_SW_BEES):
    _hv_sw_objs += _hv_bee(bid, z, [key(0, "hold", x=start[0], y=start[1], rot=0, flip=face),
                                    key(arrive - 1.1, "hold", x=start[0], y=start[1], rot=0),
                                    key(arrive - 0.4, "lin", rot=-12 * face),
                                    key(arrive, "out", x=end[0], y=end[1], rot=0, arc=0.35),
                                    key(HV_SW_LIFT + 0.4, "io", rot=8 * face), key(4.0, "io", rot=0)],
                           s=0.55, parent="carry",
                           bob=[{"p": "y", "amp": 0.045, "f": 2.4 + 0.3 * i, "t0": arrive, "t1": 7.0, "ph": i}])
_hv_sw_objs += [
    {"id": "spark", "sprite": "task_eject_glow.png", "z": 6, "x": HV_SW_END[0], "y": HV_SW_END[1], "tint": "#fff2c0",
     "keys": [key(0, "hold", a=0, s=0.3), key(6.22, "hold", a=0, s=0.3), key(6.32, "out", a=0.9, s=0.9), key(6.9, "io", a=0, s=0.4)]},
    _hv("fgL", "swarm_fg_l", 30, depth=1.12),
    _hv("fgR", "swarm_fg_r", 30, depth=1.12),
]
SCENES.append({
    "id": "hive_swarm", "map": "amberhive", "title": "Schwarm", "length": 7.0, "text": [1.2, 2.5],
    "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.3, x=-0.5, y=-1.2), key(HV_SW_LIFT, z=1.33, x=-0.45, y=-1.15), key(4.6, "io", z=1.18, x=0.5, y=0.65),
               key(7.0, z=1.24, x=0.9, y=0.75)],
    "objects": _hv_sw_objs,
    "player": {"parent": "carry", "hide": 6.3, "keys": [
        key(0, "lin", x=0, y=0, rot=0, s=1, sx=1, sy=1, flip=1), key(0.95, "hold", flip=1), key(1.0, "hold", flip=-1),
        key(1.55, "hold", flip=-1), key(1.6, "hold", flip=1), key(1.9, y=0, sx=1, sy=1), key(2.0, "out", y=0.12, sx=0.9, sy=1.12),
        key(2.15, "in", y=0, sx=1.08, sy=0.92), key(HV_SW_LIFT, sx=1, sy=1)],
        "wobble": [{"p": "rot", "amp": 7, "f": 1.4, "t0": HV_SW_LIFT + 0.1, "t1": 6.2},
                   {"p": "x", "amp": 0.03, "f": 3.1, "t0": HV_SW_LIFT + 0.1, "t1": 5.0}]},
    "emitters": [
        burst(HV + "bee_far.png", -30, 0, 5, area=[-5.0, -1.2, 5.0, 2.4], vel=[0.6, -0.1, 1.2, 0.1], life=[5, 8], size=[0.22, 0.3]),
        em(HV + "bee_far.png", -30, t0=0, t1=7.0, rate=1.0, area=[-6.8, -1.2, -6.4, 2.4], vel=[0.8, -0.15, 1.5, 0.2], life=[8, 10],
           size=[0.22, 0.32]),
        em(HV + "bee_far.png", -5, t0=HV_SW_LIFT, t1=3.6, rate=7, area=[-1.4, -3.0, 0.6, -2.6], vel=[-0.2, 1.6, 0.8, 2.6], drag=0.2,
           life=[1.6, 2.4], size=[0.2, 0.3], fade=[0.15, 0.4]),
        em("task_eject_mote.png", 20, t0=0, t1=7.0, rate=6, area=[-2.5, -2.6, 3.5, 2.0], vel=[-0.08, 0.03, 0.12, 0.18], life=[3, 5],
           size=[0.03, 0.06], tint="#ffe49a", a=0.8, fade=[0.3, 0.4]),
        em("task_eject_droplet.png", -45, t0=0.4, t1=7.0, rate=0.8, area=[-3.62, 1.72, -3.58, 1.76], vel=[0, 0, 0, 0], acc=[0, -6],
           life=[1.02, 1.06], size=[0.07, 0.09], tint="#ffa020", a=1, fade=[0.05, 0.05]),
        burst("task_eject_puff.png", 5, HV_SW_LIFT, 8, area=[-1.0, -2.65, 0.0, -2.5], vel=[-0.8, 0.05, 0.8, 0.4], drag=1.5,
              life=[0.8, 1.4], size=[0.35, 0.6], grow=0.5, tint="#e8dcc8", a=0.5),
        burst("task_eject_mote.png", 7, 6.25, 10, area=[HV_SW_END[0] - 0.05, HV_SW_END[1] - 0.05, HV_SW_END[0] + 0.05, HV_SW_END[1] + 0.05],
              vel=[-0.6, -0.6, 0.6, 0.6], drag=1.0, life=[0.4, 0.8], size=[0.04, 0.08], tint="#fff4c0", a=1),
    ],
    "events": [ev(0.2, sound="rush", vol=0.2), ev(1.0, sound="rush", vol=0.35), ev(1.95, sound="pop", vol=0.3),
               ev(HV_SW_LIFT, sound="whoosh", vol=0.7), ev(HV_SW_LIFT, shake=[0.35, 0.05]), ev(2.45, sound="rush", vol=0.55),
               ev(4.7, sound="whoosh", vol=0.4), ev(6.25, sound="chime", vol=0.6)],
})

# ---------------------------------------------------------------------------- Amberhive: Honigbrunnen
# Der Brunnenring, vorne aufgeschnitten: man schaut in den runden Schacht auf den Honigspiegel. Der Spieler steht auf der
# Drehbruecke. Die Winde ruckt an, die Bruecke dreht sich wirklich weg (19 gerenderte Stellungen als Daumenkino), ihr Ende
# schwenkt nach vorn, er faehrt mit. Harter Anschlag, er rudert, stolpert rueckwaerts ueber das Brueckenende und platscht in
# den Honig. Er versinkt langsam hinter dem durchscheinenden Honig, Blasen steigen, die letzte ploppt.
_hv_w = _hvm("well_pts")
HV_W_AX = _hv_w["axis"]                                 # Drehachse im Bild
HV_W_HONEY = _r4(_hv_w["honey"] + _hv_w["kz"] * _hv_w["ys"])     # Spiegellinie an der Einschlagstelle
HV_W_T0, HV_W_STOP, HV_W_SPLASH = 1.0, 3.0, 4.35
HV_W_REST = 68.0                                        # Ruhestellung nach dem Anschlag (Grad)
HV_W_X = -1.05                                          # Einschlagstelle
_hv_w_imp = (_r4(_hv_w["impact"][0]), _r4(_hv_w["impact"][1]))
_hv_w_sp = (_r4(_hv_w["spout"][0]), _r4(_hv_w["spout"][1]))


def _hv_w_angle(t):
    """Brueckenwinkel: zaeh anlaufen, schneller werden, hart anschlagen (72 Grad) und auf 68 zurueckfedern."""
    if t <= HV_W_T0:
        return 0.0
    if t < HV_W_STOP:
        u = (t - HV_W_T0) / (HV_W_STOP - HV_W_T0)
        return 72.0 * u * u * (2.2 - 1.2 * u)
    d = t - HV_W_STOP
    return HV_W_REST + 4.0 * math.exp(-6 * d) * math.cos(18 * d)


def _hv_w_on(a, r=None):
    """Spielermitte auf der Bruecke beim Winkel a, r = Abstand von der Achse."""
    r = _hv_w["pr"] if r is None else r
    return (_r4(HV_W_AX[0] - r * math.cos(math.radians(a))), _r4(HV_W_AX[1] - r * _hv_w["kz"] * math.sin(math.radians(a)) + 0.5))


def _hv_w_frames():
    """Je Brueckenbild die Zeiten, in denen es zu sehen ist (hold-Keys auf a)."""
    n, step = _hv_w["frames"], _hv_w["step"]
    spans = {i: [] for i in range(n)}
    cur, t_on = 0, 0.0
    for k in range(1, int(4.2 * 240)):
        t = k / 240
        i = max(0, min(n - 1, int(round(_hv_w_angle(t) / step))))
        if i != cur:
            spans[cur].append((t_on, t))
            cur, t_on = i, t
    spans[cur].append((t_on, None))
    out = []
    for i in range(n):
        ks = [key(0, "hold", a=1 if i == 0 else 0)]
        for t0, t1 in spans[i]:
            if t0 > 0:
                ks.append(key(_r4(t0), "hold", a=1))
            if t1 is not None:
                ks.append(key(_r4(t1), "hold", a=0))
        out.append(_hv(f"br{i:02d}", f"well_br{i:02d}", -4, keys=ks,
                       wobble=[{"p": "rot", "amp": 1.3, "f": 7, "t0": HV_W_STOP, "t1": HV_W_STOP + 0.7},
                               {"p": "y", "amp": 0.008, "f": 9, "t0": HV_W_T0, "t1": HV_W_STOP}]))
    return out


_hv_w_p0, _hv_w_p1, _hv_w_p2 = _hv_w_on(0), _hv_w_on(HV_W_REST), _hv_w_on(HV_W_REST, 2.55)
_hv_w_pk = [key(0, "lin", x=_hv_w_p0[0], y=_hv_w_p0[1], rot=0, s=1, sx=1, sy=1, flip=1), key(1.7, "hold", flip=-1), key(2.5, "hold", flip=1)]
for i in range(17):                                     # mit der Bruecke mitfahren
    _t = HV_W_T0 + (HV_W_STOP - HV_W_T0) * i / 16
    _p = _hv_w_on(_hv_w_angle(_t) if i < 16 else 72.0)
    _hv_w_pk.append(key(_r4(_t), "lin", x=_p[0], y=_p[1], rot=0))
_hv_w_pk += [
    key(HV_W_STOP + 0.12, "out", x=_hv_w_p1[0], y=_hv_w_p1[1], rot=-20), key(3.35, "io", x=_r4(_hv_w_p1[0] - 0.08), y=_hv_w_p1[1], rot=14),
    key(3.55, "io", x=_r4(_hv_w_p1[0] - 0.2), y=_r4(_hv_w_p1[1] - 0.06), rot=-12),
    key(3.85, "io", x=_hv_w_p2[0], y=_hv_w_p2[1], rot=26, s=1, sx=1, sy=1),
    key(HV_W_SPLASH, "in", x=HV_W_X, y=_r4(HV_W_HONEY + 0.1), rot=70, sx=1, sy=1, arc=0.3),
    key(4.45, "out", sx=1.15, sy=0.85, y=_r4(HV_W_HONEY + 0.1), rot=62), key(4.7, sx=1, sy=1, y=_r4(HV_W_HONEY + 0.1), rot=40),
    key(5.0, "io", y=_r4(HV_W_HONEY + 0.05), rot=18), key(6.0, "io", y=_r4(HV_W_HONEY - 0.55), rot=6),
    key(6.45, "in", y=_r4(HV_W_HONEY - 1.15), rot=0),
]
_hv_w_pk.sort(key=lambda k: k[0])
_hv_w_objs = [
    _hv("bg", "well_bg", -100),
    {"id": "topLight", "sprite": "task_eject_glow.png", "z": -60, "x": 0, "y": 3.4, "sx": 7, "sy": 3, "tint": "#fff0c0", "a": 0.25},
    _hv_glow("lamp", _hv_w["lamp"][0], _hv_w["lamp"][1], 1.4, tint="#ffd070", a=0.55, amp=0.2, f=5),
    {"id": "honeyGlow", "sprite": "task_eject_glow.png", "z": -20, "x": 0, "y": -1.0, "sx": 5.2, "sy": 1.5, "tint": "#ffb030", "a": 0.25,
     "flicker": {"amp": 0.1, "f": 0.8}},
]
for i, (gx, gy) in enumerate(_hv_w["glows"]):
    _hv_w_objs.append(_hv_glow(f"cell{i}", gx, gy, 1.0, z=-55, a=0.35, amp=0.14, f=1.3 + 0.35 * i))
_hv_w_objs += [
    _hv("stream", "well_stream", -12, wobble=[{"p": "sx", "amp": 0.07, "f": 4.5}, {"p": "rot", "amp": 0.5, "f": 1.3}]),
    _hv("foam", "well_foam", -11, x=_hv_w_imp[0], y=_hv_w_imp[1],
        wobble=[{"p": "sx", "amp": 0.12, "f": 3.1}, {"p": "sy", "amp": 0.12, "f": 3.1, "ph": 1.5}]),
    _hv("cog", "well_cog", -9, x=_r4(_hv_w["cog"][0]), y=_r4(_hv_w["cog"][1]),
        keys=[key(0, rot=0), key(HV_W_T0, "hold", rot=0), key(HV_W_STOP, "in", rot=-310), key(HV_W_STOP + 0.1, "out", rot=-322),
              key(HV_W_STOP + 0.4, "io", rot=-316)]),
] + _hv_w_frames() + [
    _hv("honey", "well_honey", 20, a=0.74),
    _hv("ripple", "well_ripple", 21, x=HV_W_X, y=HV_W_HONEY,
        keys=[key(0, "hold", a=0, sx=0.4, sy=0.6), key(HV_W_SPLASH, "hold", a=0.9, sx=0.4, sy=0.6), key(5.6, "out", a=0, sx=2.4, sy=1.5)]),
    _hv("ripple2", "well_ripple", 21, x=HV_W_X + 0.05, y=HV_W_HONEY,
        keys=[key(0, "hold", a=0, sx=0.3, sy=0.5), key(6.95, "hold", a=0.9, sx=0.3, sy=0.5), key(7.2, "out", a=0.3, sx=1.2, sy=0.9)]),
    _hv("lastBubble", "well_bubble", 21, x=HV_W_X + 0.05, y=_r4(HV_W_HONEY - 0.02),
        keys=[key(0, "hold", s=0, a=1), key(6.55, "hold", s=0), key(6.9, "out", s=2.4), key(6.95, "hold", a=1), key(6.96, "hold", a=0)],
        wobble=[{"p": "sy", "amp": 0.06, "f": 6, "t0": 6.6, "t1": 6.95}]),
]
SCENES.append({
    "id": "hive_well", "map": "amberhive", "title": "Honigbrunnen", "length": 7.2, "text": [1.2, 2.6],
    "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.22, x=-0.5, y=0.55), key(HV_W_STOP, z=1.3, x=-0.5, y=0.45), key(3.8, "io", z=1.32, x=-0.6, y=0.3),
               key(4.5, "io", z=1.3, x=-0.7, y=-0.7), key(6.3, "io", z=1.42, x=-0.8, y=-1.0), key(7.2, z=1.48, x=-0.8, y=-1.05)],
    "objects": _hv_w_objs,
    "player": {"hide": 6.5, "keys": _hv_w_pk,
               "wobble": [{"p": "rot", "amp": 4, "f": 2.4, "t0": 1.3, "t1": 2.9}, {"p": "rot", "amp": 9, "f": 3, "t0": 3.1, "t1": 3.8},
                          {"p": "rot", "amp": 9, "f": 2.2, "t0": 4.5, "t1": 6.0}, {"p": "x", "amp": 0.04, "f": 1.3, "t0": 4.5, "t1": 6.3}]},
    "emitters": [
        em("task_eject_mote.png", -11, t0=0, t1=7.2, rate=8, area=[_hv_w_sp[0] - 0.07, _hv_w_sp[1] - 0.25, _hv_w_sp[0] + 0.07, _hv_w_sp[1] - 0.1],
           vel=[0, -2.9, 0, -2.5], life=[0.78, 0.86], size=[0.05, 0.1], tint="#ffe090", a=0.85, fade=[0.15, 0.15], stretch=0.5),
        em("task_eject_droplet.png", -10, t0=0, t1=7.2, rate=10, area=[_hv_w_imp[0] - 0.1, _hv_w_imp[1] - 0.02, _hv_w_imp[0] + 0.1, _hv_w_imp[1] + 0.02],
           vel=[-0.5, 0.4, 0.5, 1.2], acc=[0, -6], life=[0.25, 0.45], size=[0.05, 0.09], tint="#ffb030", a=1),
        em(HV + "well_ripple.png", -13, t0=0, t1=7.2, rate=1.2, area=[_hv_w_imp[0] - 0.02, _hv_w_imp[1] - 0.01, _hv_w_imp[0] + 0.02, _hv_w_imp[1] + 0.01],
           vel=[0, 0, 0, 0], life=[1.4, 1.6], size=[0.3, 0.34], grow=0.35, fade=[0.1, 0.7], a=0.8),
        em(HV + "bee_far.png", -40, t0=0, t1=7.2, rate=0.7, area=[-6.8, 1.4, -6.4, 2.9], vel=[0.7, -0.1, 1.2, 0.1], life=[10, 12],
           size=[0.2, 0.28]),
        em("task_eject_mote.png", 19, t0=0, t1=7.2, rate=4, area=[-4.0, -1.0, 3.0, 2.8], vel=[-0.06, 0.02, 0.08, 0.15], life=[3, 5],
           size=[0.03, 0.05], tint="#ffe49a", a=0.7, fade=[0.3, 0.4]),
        burst("task_eject_droplet.png", 22, HV_W_SPLASH, 22, area=[HV_W_X - 0.35, HV_W_HONEY - 0.05, HV_W_X + 0.35, HV_W_HONEY + 0.05],
              vel=[-2.0, 1.5, 2.0, 4.0], acc=[0, -9], life=[0.6, 1.0], size=[0.08, 0.16], tint="#ffa020", a=1, stretch=0.4),
        burst("task_eject_puff.png", 22, HV_W_SPLASH, 6, area=[HV_W_X - 0.3, HV_W_HONEY - 0.05, HV_W_X + 0.3, HV_W_HONEY + 0.1],
              vel=[-0.6, 0.2, 0.6, 0.8], drag=2.0, life=[0.4, 0.7], size=[0.3, 0.5], grow=0.4, tint="#ffb040", a=0.6),
        em(HV + "well_bubble.png", 21, t0=4.8, t1=6.5, rate=4, area=[HV_W_X - 0.3, HV_W_HONEY - 0.02, HV_W_X + 0.3, HV_W_HONEY],
           vel=[0, 0, 0, 0.02], life=[0.35, 0.7], size=[0.12, 0.22], grow=0.5, fade=[0.3, 0.2], a=1),
        burst("task_eject_mote.png", 22, 6.95, 10, area=[HV_W_X - 0.1, HV_W_HONEY, HV_W_X + 0.2, HV_W_HONEY + 0.3],
              vel=[-1.0, 0.2, 1.0, 1.4], acc=[0, -4], life=[0.3, 0.5], size=[0.05, 0.09], tint="#ffd060", a=1),
    ],
    "events": [ev(0.1, sound="rush", vol=0.18), ev(1.0, sound="creak", vol=0.55), ev(1.6, sound="grind", vol=0.35), ev(2.2, sound="creak", vol=0.45),
               ev(2.6, sound="grind", vol=0.4), ev(HV_W_STOP, sound="clack", vol=0.8), ev(HV_W_STOP, shake=[0.25, 0.07]),
               ev(3.55, sound="step", vol=0.4), ev(3.85, sound="whoosh", vol=0.45), ev(HV_W_SPLASH, sound="splash", vol=1.0),
               ev(HV_W_SPLASH, shake=[0.2, 0.04]), ev(5.3, sound="pop", vol=0.25), ev(5.8, sound="pop", vol=0.22), ev(6.2, sound="pop", vol=0.2),
               ev(6.95, sound="pop", vol=0.8)],
})

# ---------------------------------------------------------------------------- SKIP: Amberhive - Die Koenigin gaehnt
# Niemand fliegt. Thronsaal mit Fliederboden und Samtvorhaengen: die Bienenkoenigin sitzt gelangweilt auf dem Wabenthron,
# ein Diener faechelt ihr Luft zu. Sie gaehnt herzhaft, winkt muede ab, nickt weg. Die Krone rutscht schief, eine Rotzblase, Zzz.
_hv_q = _hvm("queen_pts")
HV_Q_NECK = _hv_rel(_hv_q["neck"], _hv_q["seat"])       # Hals relativ zum Sitz (Anker des Koerpers)
HV_Q_SH = _hv_rel(_hv_q["shoulder"], _hv_q["seat"])
HV_Q_CROWN = _hv_rel(_hv_q["crown"], _hv_q["neck"])
_hv_q_objs = [
    _hv("bg", "queen_bg", -100),
    _hv_glow("throneGlow", 0, 0.9, 4.4, z=-60, tint="#ffd890", a=0.22, amp=0.05, f=1.2),
]
for i, (gx, gy) in enumerate(_hv_q["glows"]):
    if abs(gx) < 1.45 or gy > 2.2:                      # hinter Thron oder Schabracke: kein Lichthof davor
        continue
    _hv_q_objs.append(_hv_glow(f"cell{i}", gx, gy, 0.95, z=-55, a=0.32, amp=0.14, f=1.1 + 0.23 * i))
for i, (fx, fy) in enumerate(_hv_q["candles"]):
    _hv_q_objs.append(_hv_glow(f"cg{i}", fx, fy + 0.12, 1.0, z=-30, tint="#ffc060", a=0.45, amp=0.15, f=6 + i * 0.4))
    _hv_q_objs.append(_hv(f"fl{i}", "queen_flame", -20, x=_r4(fx), y=_r4(fy), flicker={"amp": 0.1, "f": 9 + i},
                          wobble=[{"p": "sx", "amp": 0.1, "f": 7 + i * 0.6, "ph": i}, {"p": "rot", "amp": 4, "f": 3 + i * 0.3, "ph": i}]))
_hv_q_objs.append(_hv("body", "queen_body", -6,
                      wobble=[{"p": "sy", "amp": 0.012, "f": 0.5, "t0": 0, "t1": 4.6}, {"p": "sy", "amp": 0.025, "f": 0.35, "t0": 5.0, "t1": 7.0}],
                      keys=[key(0, sy=1), key(1.6, "hold", sy=1), key(2.2, "io", sy=1.03), key(3.0, "io", sy=1)]))
for side, wid, ph in ((-1, "wingL", 0.0), (1, "wingR", 1.2)):
    wx, wy = _hv_rel(_hv_q["wing"][0 if side < 0 else 1], _hv_q["seat"])
    _hv_q_objs.append(_hv(wid, "queen_wing", -8, parent="body", x=wx, y=wy, a=0.88,
                          keys=[key(0, rot=-36 * side), key(4.6, "hold", rot=-36 * side), key(5.2, "io", rot=-58 * side)],
                          wobble=[{"p": "sy", "amp": 0.2, "f": 3, "t0": 0, "t1": 4.6, "ph": ph}]))
_hv_q_objs += [
    _hv("arm", "queen_arm", -4, parent="body", x=HV_Q_SH[0], y=HV_Q_SH[1],
        keys=[key(0, rot=0), key(3.0, "hold", rot=0), key(3.3, "out", rot=78), key(4.0, rot=70), key(4.4, "io", rot=0)],
        wobble=[{"p": "rot", "amp": 1.5, "f": 4, "t0": 0.3, "t1": 1.5}, {"p": "rot", "amp": 18, "f": 2.6, "t0": 3.3, "t1": 4.0}]),
    {"id": "head", "parent": "body", "x": HV_Q_NECK[0], "y": HV_Q_NECK[1],
     "keys": [key(0, "lin", rot=0, y=HV_Q_NECK[1], sy=1), key(1.6, "hold", rot=0, y=HV_Q_NECK[1], sy=1),
              key(2.1, "io", rot=4, y=_r4(HV_Q_NECK[1] + 0.06), sy=1.05), key(2.6, "io", rot=3, y=_r4(HV_Q_NECK[1] + 0.08), sy=1.07),
              key(3.0, "io", rot=0, y=HV_Q_NECK[1], sy=1), key(3.6, "io", rot=-4, y=HV_Q_NECK[1]), key(4.4, "io", rot=0, y=HV_Q_NECK[1]),
              key(5.0, "io", rot=-13, y=_r4(HV_Q_NECK[1] - 0.08)), key(5.15, "out", rot=-11)],
     "wobble": [{"p": "rot", "amp": 2, "f": 0.45, "t0": 0, "t1": 1.6}, {"p": "rot", "amp": 1.5, "f": 0.35, "t0": 5.2, "t1": 7.0}]},
    _hv("headAwake", "queen_head_awake", -3, parent="head", x=0, y=0,
        keys=[key(0, "hold", a=1), key(1.7, "hold", a=0), key(3.0, "hold", a=1), key(4.75, "hold", a=0)]),
    _hv("headYawn", "queen_head_yawn", -3, parent="head", x=0, y=0, keys=[key(0, "hold", a=0), key(1.7, "hold", a=1), key(3.0, "hold", a=0)]),
    _hv("headSleep", "queen_head_sleep", -3, parent="head", x=0, y=0, keys=[key(0, "hold", a=0), key(4.75, "hold", a=1)]),
    _hv("crown", "queen_crown", -2, parent="head",
        keys=[key(0, rot=0, x=HV_Q_CROWN[0], y=HV_Q_CROWN[1]), key(4.85, "hold", rot=0, x=HV_Q_CROWN[0], y=HV_Q_CROWN[1]),
              key(5.1, "back", rot=-17, x=_r4(HV_Q_CROWN[0] + 0.13), y=_r4(HV_Q_CROWN[1] - 0.05))]),
    _hv("snot", "queen_snot", -1, parent="head", x=0.17, y=0.2,
        keys=[key(0, "hold", a=0, s=0), key(5.2, "hold", a=0.9, s=0.2), key(5.9, "io", s=1.0), key(6.4, "io", s=0.5), key(6.8, "io", s=1.1)]),
]
_hv_q_objs += _hv_bee("servant", 2, [key(0, "lin", x=-1.95, y=1.75, rot=0, flip=1)], s=0.9,
                      bob=[{"p": "y", "amp": 0.05, "f": 1.4}, {"p": "rot", "amp": 3, "f": 0.7}])
_hv_q_objs.append(_hv("fan", "queen_fan", 4, parent="servant", x=0.32, y=-0.22, rot=-28,
                      wobble=[{"p": "rot", "amp": 24, "f": 1.4, "t0": 0, "t1": 4.8}, {"p": "rot", "amp": 13, "f": 0.7, "t0": 4.8, "t1": 7.0}]))
SCENES.append({
    "id": "hive_skip_queen", "map": "amberhive", "skip": True, "title": "Die Koenigin gaehnt", "length": 6.8, "text": [1.0, 2.8],
    "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.1, x=0, y=-0.1), key(1.6, z=1.15, x=0, y=0.1), key(2.4, "io", z=1.34, x=0.05, y=0.55),
               key(3.1, "io", z=1.2, x=0.2, y=0.2), key(4.4, z=1.2, x=0.15, y=0.2), key(5.4, "io", z=1.32, x=0.1, y=0.5),
               key(6.8, z=1.36, x=0.1, y=0.5)],
    "objects": _hv_q_objs,
    "player": {"keys": [key(0, "lin", x=0, y=0, s=1)]},
    "emitters": [
        em(HV + "queen_z.png", 5, t0=5.2, t1=6.8, rate=1.4, area=[0.5, 1.35, 0.65, 1.5], vel=[0.2, 0.35, 0.4, 0.55], life=[1.4, 1.8],
           size=[0.16, 0.3], grow=0.8, spin=[-25, 25], fade=[0.2, 0.4], a=0.95),
        em("task_eject_mote.png", 10, t0=0, t1=6.8, rate=4, area=[-2.5, -1.0, 2.5, 2.6], vel=[-0.06, 0.02, 0.08, 0.14], life=[3, 5],
           size=[0.03, 0.05], tint="#ffe6a8", a=0.7, fade=[0.3, 0.4]),
    ],
    "events": [ev(0, sound="organ", vol=0.18), ev(1.8, sound="growl", vol=0.3), ev(3.3, sound="whoosh", vol=0.25),
               ev(3.7, sound="whoosh", vol=0.2), ev(4.6, sound="creak", vol=0.2), ev(5.1, sound="click", vol=0.35),
               ev(5.6, sound="growl", vol=0.14), ev(6.5, sound="growl", vol=0.14)],
})

# ---------------------------------------------------------------------------- SKIP: Amberhive - Stilles Sonnendeck
# Niemand fliegt. Das Sonnendeck oben auf dem Stock: links die Wachskuppel mit Wimpel, Dielen, Petrol-Gelaender, weit unten
# das Land, Wolken ziehen. Eine Biene summt heran, landet auf der grossen Bluete im Kuebel, die Bluete wippt. Sie nippt.
# Ein Honigtropfen sammelt sich am Bluetenblatt und faellt auf die Dielen. Plopp.
_hv_d = _hvm("deck_pts")
HV_D_TIPW = (_r4(_hv_d["tip"][0]), _r4(_hv_d["tip"][1]))           # Blattspitze im Bild
HV_D_TIP = _hv_rel(_hv_d["tip"], _hv_d["flower"])       # ... und relativ zur Bluetenmitte
HV_D_LAND = (_r4(_hv_d["land"][0]), _r4(_hv_d["land"][1]))
HV_D_SPLAT = (_r4(_hv_d["splat"][0]), _r4(_hv_d["splat"][1]))
_hv_d_fl = _hv_rel(_hv_d["flower"], _hv_d["stem"])
SCENES.append({
    "id": "hive_skip_sundeck", "map": "amberhive", "skip": True, "title": "Stilles Sonnendeck", "length": 6.6, "text": [1.0, 2.8],
    "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.06, x=-0.5, y=0.35), key(2.4, "io", z=1.4, x=0.9, y=0.3), key(3.4, z=1.55, x=1.2, y=0.3),
               key(4.6, "io", z=1.52, x=1.35, y=-0.4), key(5.3, "io", z=1.48, x=1.35, y=-1.1), key(6.6, z=1.42, x=1.2, y=-0.9)],
    "objects": [
        _hv("bg", "deck_bg", -100),
        _hv_glow("sunGlow", _hv_d["sun"][0], _hv_d["sun"][1], 2.7, z=-95, tint="#fff0b0", a=0.42, amp=0.06, f=0.6),
        _hv_glow("doorGlow", _hv_d["door"][0], _hv_d["door"][1], 1.6, z=-90, tint="#ffc860", a=0.28, amp=0.14, f=1.4),
        {"id": "cloud0", "sprite": HV + "deck_cloud0.png", "z": -80, "depth": 0.5, "keys": [key(0, "lin", x=0.9, y=2.75), key(6.6, "lin", x=1.6)]},
        {"id": "cloud1", "sprite": HV + "deck_cloud1.png", "z": -80, "depth": 0.5, "keys": [key(0, "lin", x=-1.1, y=1.9), key(6.6, "lin", x=-0.65)]},
        {"id": "cloud2", "sprite": HV + "deck_cloud2.png", "z": -80, "depth": 0.5, "keys": [key(0, "lin", x=5.15, y=2.95), key(6.6, "lin", x=5.5)]},
        _hv("flag", "deck_flag", -70, x=_r4(_hv_d["flag"][0]), y=_r4(_hv_d["flag"][1]),
            wobble=[{"p": "rot", "amp": 5, "f": 0.9}, {"p": "sy", "amp": 0.14, "f": 2.3}, {"p": "sx", "amp": 0.05, "f": 1.7, "ph": 1.0}]),
        _hv("stem", "deck_stem", 2, wobble=[{"p": "rot", "amp": 1.2, "f": 0.3}]),
        _hv("flower", "deck_flower", 3, parent="stem",
            keys=[key(0, x=_hv_d_fl[0], y=_hv_d_fl[1], rot=0), key(2.5, "hold", x=_hv_d_fl[0], y=_hv_d_fl[1], rot=0),
                  key(2.62, "out", y=_r4(_hv_d_fl[1] - 0.07), rot=-5), key(3.1, "back", y=_hv_d_fl[1], rot=0)]),
        _hv("drop", "deck_drop", 4, parent="flower", x=HV_D_TIP[0], y=HV_D_TIP[1],
            keys=[key(0, "hold", a=0, s=0, sy=1), key(3.5, "hold", a=1, s=0.1, sy=1), key(4.5, "io", s=1.0, sy=1), key(4.6, "io", sy=1.3),
                  key(4.62, "hold", a=0)]),
        _hv("dropFall", "deck_drop", 4, x=HV_D_TIPW[0], y=HV_D_TIPW[1],
            keys=[key(0, "hold", a=0, sy=1.3, y=HV_D_TIPW[1]), key(4.62, "hold", a=1, sy=1.3, y=HV_D_TIPW[1]),
                  key(5.1, "in", y=_r4(HV_D_SPLAT[1] + 0.3), sy=1.5), key(5.12, "hold", a=0)]),
        _hv("splat", "deck_splat", 1, x=HV_D_SPLAT[0], y=HV_D_SPLAT[1],
            keys=[key(0, "hold", a=0, s=0.3), key(5.1, "hold", a=1, s=0.3), key(5.3, "out", s=1.0)]),
    ] + _hv_bee("visitor", 5, [key(0, "hold", x=-6.8, y=2.1, rot=0, flip=1), key(0.3, "hold", x=-6.8, y=2.1, rot=0),
                               key(1.3, "lin", x=-3.2, y=2.4, rot=-5), key(2.0, "io", x=-0.2, y=1.6, rot=5),
                               key(2.25, "out", x=_r4(HV_D_LAND[0] - 0.08), y=_r4(HV_D_LAND[1] + 0.45), rot=0),
                               key(2.55, "io", x=HV_D_LAND[0], y=HV_D_LAND[1], rot=0), key(2.65, "out", y=_r4(HV_D_LAND[1] - 0.07), rot=0),
                               key(3.05, "io", y=HV_D_LAND[1], rot=0), key(3.4, "io", rot=-16), key(4.3, "io", rot=-16), key(4.7, "io", rot=0),
                               key(5.25, "hold", y=HV_D_LAND[1], rot=0), key(5.4, "out", y=_r4(HV_D_LAND[1] + 0.12), rot=6),
                               key(5.65, "in", y=HV_D_LAND[1], rot=0)],
                s=0.6, flap=[(0, 2.75, 0.55), (5.2, 5.7, 0.4)], wing_keys=[(0, "lin", 0), (2.75, "hold", 0), (2.95, "io", 30)],
                bob=[{"p": "y", "amp": 0.08, "f": 1.6, "t0": 0, "t1": 2.2}, {"p": "rot", "amp": 4, "f": 2.4, "t0": 3.4, "t1": 4.3},
                     {"p": "rot", "amp": 2, "f": 0.6, "t0": 5.7, "t1": 6.6}]),
    "player": {"keys": [key(0, "lin", x=0, y=0, s=1)]},
    "emitters": [
        em(HV + "bee_far.png", -60, t0=0, t1=6.6, rate=0.5, area=[-6.8, 0.6, -6.4, 2.4], vel=[0.5, -0.05, 0.9, 0.05], life=[14, 16],
           size=[0.12, 0.18]),
        em("task_eject_mote.png", 10, t0=0, t1=6.6, rate=3, area=[-4.0, -2.0, 4.0, 2.5], vel=[0.05, 0.02, 0.2, 0.12], life=[3, 5],
           size=[0.03, 0.05], tint="#fff2a0", a=0.7, fade=[0.3, 0.4]),
        em("task_eject_mote.png", 1, t0=0, t1=6.6, rate=1.6, area=[-6.4, -3.0, -1.0, -1.3], vel=[0.9, -0.05, 1.6, 0.2], life=[4, 6],
           size=[0.06, 0.09], tint="#ffb8cc", a=0.9, fade=[0.15, 0.3]),
        burst("task_eject_mote.png", 6, 2.6, 10, area=[HV_D_LAND[0] - 0.2, HV_D_LAND[1] - 0.25, HV_D_LAND[0] + 0.2, HV_D_LAND[1] - 0.1],
              vel=[-0.5, 0.1, 0.5, 0.6], drag=1.2, life=[1.0, 1.6], size=[0.04, 0.07], tint="#ffe040", a=1),
        burst("task_eject_droplet.png", 6, 5.1, 5, area=[HV_D_SPLAT[0] - 0.05, HV_D_SPLAT[1], HV_D_SPLAT[0] + 0.05, HV_D_SPLAT[1] + 0.05],
              vel=[-0.6, 0.6, 0.6, 1.2], acc=[0, -7], life=[0.25, 0.4], size=[0.04, 0.07], tint="#ffa020", a=1),
    ],
    "events": [ev(0, sound="rush", vol=0.12), ev(2.6, sound="twig", vol=0.2), ev(5.1, sound="pop", vol=0.4)],
})


# ============================================================================ Unknown's Collection: Void
# Eigene Datei fuer UC (UnknownsCollection/Resources/eject_void.json), spielt auf jeder Karte.
# Der Rauswurf faellt durch den Void: der Spieler treibt ins violette Nichts, hinter ihm oeffnet sich ein
# Riss, die Stimmzettel fliegen auf ihn zu - und durch ihn hindurch (er glitcht, halb durchsichtig,
# Stoerstreifen), der Riss schluckt sie und kollabiert. Der Spieler bleibt, schaut sich um, treibt zurueck.
RIFT = (-1.45, 0.15)
VOID_SCENES = [{
    "id": "void", "map": "any", "title": "Void", "length": 6.4, "text": [1.0, 2.6], "textStyle": "void",
    "bounds": [12, 6.8],
    "camera": [key(0, "lin", z=1.05, x=0, y=0), key(2.4, z=1.12, x=-0.3, y=0), key(3.55, "out", z=1.2, x=-0.5, y=0.05),
               key(3.8, "out", z=1.08, x=-0.4, y=0), key(6.4, z=1.05, x=-0.6, y=0.05)],
    "objects": [
        {"id": "bg", "sprite": "task_eject_void_bg.jpg", "z": -100, "depth": 0.85},
        {"id": "neb1", "sprite": "task_eject_glow.png", "z": -90, "x": -2.5, "y": 1.2, "s": 6, "tint": "#7a2cff", "a": 0.22,
         "wobble": [{"p": "x", "amp": 0.3, "f": 0.07}], "depth": 0.9},
        {"id": "neb2", "sprite": "task_eject_glow.png", "z": -90, "x": 3.2, "y": -1.1, "s": 4.5, "tint": "#ff3fe6", "a": 0.14,
         "wobble": [{"p": "y", "amp": 0.25, "f": 0.09}], "depth": 0.9},
        {"id": "rift", "sprite": "task_eject_void_rift.png", "z": -20, "x": RIFT[0], "y": RIFT[1],
         "keys": [key(0, "hold", s=0, rot=0), key(2.2, "hold", s=0), key(2.75, "back", s=1.25), key(3.55, s=1.3),
                  key(3.78, "in", s=0), key(6.4, "lin", rot=-900)]},
        {"id": "riftGlow", "sprite": "task_eject_glow.png", "parent": "rift", "z": -21, "s": 3.2, "tint": "#ff3fe6", "a": 0.55,
         "flicker": {"amp": 0.35, "f": 3}},
        {"id": "shock", "sprite": "task_eject_ripple.png", "z": -18, "x": RIFT[0], "y": RIFT[1], "tint": "#ff8cf4",
         "keys": [key(0, "hold", s=0, a=0), key(3.76, "hold", s=0.4, a=0.8), key(4.3, "out", s=7, a=0)]},
        {"id": "band1", "sprite": "task_eject_px.png", "screen": True, "z": 5, "sx": 75, "sy": 0.9, "tint": "#ff3fe6",
         "keys": [key(0, "hold", a=0, y=0.8), key(2.65, "hold", a=0.22), key(2.9, "hold", y=-1.3), key(3.15, "hold", y=0.25),
                  key(3.4, "hold", y=1.6), key(3.62, "hold", a=0)]},
        {"id": "band2", "sprite": "task_eject_px.png", "screen": True, "z": 6, "sx": 75, "sy": 0.5, "tint": "#8a4dff",
         "keys": [key(0, "hold", a=0, y=-0.6), key(2.75, "hold", a=0.26), key(3.0, "hold", y=1.1), key(3.25, "hold", y=-2.0),
                  key(3.5, "hold", y=-0.1), key(3.62, "hold", a=0)]},
    ],
    "player": {"keys": [
        key(0, "lin", x=-7, y=0.8, rot=25, s=0.95, sx=1, sy=1, flip=1), key(2.2, "out", x=-0.4, y=0.2, rot=-15),
        key(2.6, x=0, y=0.15, rot=-5), key(3.72, "hold", x=0, y=0.15, rot=-5, sx=1, sy=1),
        key(3.8, "out", sx=1.14, sy=0.88), key(4.0, x=0.05, y=0.1, rot=0, sx=1, sy=1),
        key(4.4, "hold", flip=-1), key(5.0, "hold", flip=1), key(5.1, "hold", x=0.05, y=0.1, rot=0),
        key(6.4, "in", x=-6.8, y=0.9, rot=30)],
        "wobble": [{"p": "y", "amp": 0.08, "f": 0.6, "t0": 0, "t1": 2.6}, {"p": "x", "amp": 0.07, "f": 16, "t0": 2.6, "t1": 3.65},
                   {"p": "y", "amp": 0.03, "f": 13, "t0": 2.6, "t1": 3.65}, {"p": "y", "amp": 0.06, "f": 0.5, "t0": 4.0, "t1": 6.4}],
        "flicker": {"amp": 0.7, "f": 9, "t0": 2.6, "t1": 3.65}},
    "emitters": [
        em("task_eject_mote.png", -92, t0=0, t1=6.4, rate=4, area=[-6, -3.4, 6, 3.4], life=[1, 2], size=[0.05, 0.1],
           tint="#e8dcff", a=0.8, fade=[0.4, 0.5]),
        em("task_eject_void_ballot.png", 5, t0=1.5, t1=3.45, rate=9, area=[6.2, -0.7, 6.6, 1.1], vel=[-4.9, -0.25, -4.4, 0.25],
           life=[1.62, 1.72], size=[0.34, 0.44], spin=[-140, 140], rot=[0, 360], grow=-0.25, a=1, fade=[0.05, 0.22]),
        em("task_eject_mote.png", -19, t0=2.3, t1=3.7, rate=30, area=[RIFT[0] - 1.0, RIFT[1] - 1.0, RIFT[0] + 1.0, RIFT[1] + 1.0],
           vel=[-0.2, -0.2, 0.2, 0.2], life=[0.4, 0.7], size=[0.05, 0.1], grow=-1, tint="#ff9cf4", a=1),
        burst("task_eject_void_shard.png", -17, 3.76, 22, area=[RIFT[0] - 0.2, RIFT[1] - 0.2, RIFT[0] + 0.2, RIFT[1] + 0.2],
              vel=[-2.5, -2, 2.5, 2.5], drag=1.2, life=[0.5, 1.0], size=[0.1, 0.2], spin=[-500, 500], rot=[0, 360], tint="#ff3fe6", a=1),
    ],
    "events": [ev(1.5, sound="whoosh", vol=0.5), ev(2.2, sound="growl", vol=0.5), ev(2.2, shake=[0.6, 0.02]),
               ev(2.7, sound="zap", vol=0.5), ev(3.0, sound="zap", vol=0.4), ev(3.3, sound="zap", vol=0.5),
               ev(3.76, sound="thud", vol=0.7), ev(3.76, flash=["#ff3fe6", 0.5, 0.35]), ev(3.76, shake=[0.3, 0.06]),
               ev(5.8, sound="whoosh", vol=0.25)],
}]
UC_JSON = Path(__file__).resolve().parent.parent.parent / "UnknownsCollection" / "Resources" / "eject_void.json"


def lint():
    """Meldet Eigenschaften, deren Wert sich zwischen zwei Nennungen aendert, waehrend dazwischen andere
    Keys liegen - dann gleitet der Wert ueber die ganze Strecke, was selten gewollt ist."""
    for sc in SCENES:
        for o in sc["objects"] + [dict(sc.get("player", {}), id="player")]:
            ks = sorted(o.get("keys", []), key=lambda k: k[0])
            last = {}
            for i, (t, props, ease) in enumerate(ks):
                for pr, v in props.items():
                    if pr in ("arc", "flip"):
                        continue
                    if pr in last:
                        j, t0, v0 = last[pr]
                        if i - j > 2 and v != v0 and ease != "hold":
                            print(f"  pruefen: {sc['id']}/{o['id']}.{pr} gleitet {t0}s -> {t}s ({v0} -> {v})")
                    last[pr] = (i, t, v)


# Daempfung aller Effekte - hier nachregeln statt in den einzelnen Szenen.
FX = {"shake": 0.5, "flash": 0.5, "flicker": 0.6, "glow": 0.85, "rate": 0.7, "burst": 0.75, "palpha": 0.8,
      "vignette": 0.5, "volume": 0.55}
GLOWS = ("task_eject_glow.png", "task_eject_glow_s.png", "task_eject_beam.png", "task_eject_cone.png")


def damp(sc):
    for e in sc["events"]:
        if "shake" in e:
            e["shake"] = [e["shake"][0], round(e["shake"][1] * FX["shake"], 4)]
        if "flash" in e:
            e["flash"] = [e["flash"][0], round(e["flash"][1] * FX["flash"], 3), e["flash"][2]]
        if "vol" in e:
            e["vol"] = round(e["vol"] * FX["volume"], 3)
    for o in sc["objects"]:
        if "flicker" in o:
            o["flicker"] = dict(o["flicker"], amp=round(o["flicker"]["amp"] * FX["flicker"], 3))
        if o.get("sprite") in GLOWS:
            if "a" in o:
                o["a"] = round(o["a"] * FX["glow"], 3)
            for k in o.get("keys", []):
                if "a" in k[1]:
                    k[1] = dict(k[1], a=round(k[1]["a"] * FX["glow"], 3))
    for em_ in sc["emitters"]:
        if "rate" in em_:
            em_["rate"] = round(em_["rate"] * FX["rate"], 2)
        if "n" in em_:
            em_["n"] = max(1, round(em_["n"] * FX["burst"]))
        em_["a"] = round(em_.get("a", 1) * FX["palpha"], 3)


def main():
    import sys
    if "--amberhive-only" in sys.argv:
        doc = json.loads(OUT.read_text(encoding="utf-8"))
        replacements = {sc["id"]: sc for sc in SCENES if sc.get("map") == "amberhive"}
        for sc in replacements.values():
            damp(sc)
        doc["scenes"] = [replacements.get(sc["id"], sc) for sc in doc["scenes"]]
        OUT.write_text(json.dumps(doc, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
        print(OUT, "Amberhive: 4 Szenen aktualisiert")
        return
    lint()
    for sc in SCENES:
        damp(sc)
    doc = {"version": 1, "ppu": 180, "cinema": {"top": 0.8, "bottom": 0.55, "in": 0.45, "vignette": FX["vignette"]}, "scenes": SCENES}
    OUT.write_text(json.dumps(doc, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    print(OUT, f"{OUT.stat().st_size / 1024:.1f} KB, {len(SCENES)} scenes")
    for sc in VOID_SCENES:
        damp(sc)
    vdoc = dict(doc, scenes=VOID_SCENES)
    if UC_JSON.is_relative_to(OUT.parent.parent):
        UC_JSON.write_text(json.dumps(vdoc, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
        print(UC_JSON, f"{UC_JSON.stat().st_size / 1024:.1f} KB, {len(VOID_SCENES)} scene(s)")
    else:
        print("UC-Ausgabe ausserhalb dieser Arbeitskopie ausgelassen")


if __name__ == "__main__":
    main()
