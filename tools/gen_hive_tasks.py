# Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_hive_tasks.py - Minispiel-Grafik von Amberhive.
#
# Amberhive nutzt die Bausteine von Museum und Wald; "taskArt" der Kartendatei leitet deren Dateien auf die Bilder
# hier um. Deshalb gelten die Kontrakte aus gen_tasks.py: gleiche Groesse, gleicher Drehpunkt, gleiche Fenster wie
# die Datei, die ersetzt wird. Stil wie gen_tasks.py (flache Toene, Glanz, dunkle Kontur), Palette des Stocks:
# Bienenwachs, Honig, dunkles Propolis-Holz, warmes Laternenlicht.
#
#   python tools/gen_hive_tasks.py   ->  assets/amberhive/task_hive_*.png

import math
import random

import numpy as np
from PIL import Image, ImageDraw

import gen_tasks as G
from gen_tasks import C, S, INK, frame_wood, dark

OUT = G.OUT / "amberhive"
PROPOLIS = (96, 58, 26, 255)
WAX, WAX_L, WAX_D = (178, 120, 42, 255), (194, 136, 52, 255), (156, 100, 32, 255)
COMB_LINE = (116, 70, 20, 255)
HONEY, HONEY_L = (226, 142, 28, 255), (255, 206, 96, 255)


def hex_pts(cx, cy, r):
    return [(cx + math.cos(math.radians(60 * i)) * r, cy + math.sin(math.radians(60 * i)) * r) for i in range(6)]


def honey_blob(c, x0, x1, y, drops):
    """Honig, der von der Oberkante laeuft: Band mit Tropfen (x, Laenge)."""
    c.rrect(x0, y - 8, x1, y + 8, 8, HONEY, lw=4, sh=(0.25, 0.1))
    for x, d in drops:
        c.capsule((x, y + 2), (x, y + d), 13, HONEY, lw=4, sh=(0.2, 0.1))
        c.glint(x - 3, y + d * 0.55, 2, 5, 150)
    c.rrect(x0 + 4, y - 4, x1 - 4, y + 3, 4, HONEY, lw=0)               # Kontur zwischen Band und Tropfen schliessen
    c.glint((x0 + x1) / 2, y - 3, (x1 - x0) * 0.3, 2, 110)


def hive_panel():
    """Wabenwand: Rahmen aus Propolis-Holz, dahinter Wachswaben, Honig laeuft aus den oberen Ecken (720 x 520)."""
    c = C(720, 520)
    frame_wood(c, PROPOLIS)
    c.rrect(26, 26, 694, 494, 14, WAX_D, lw=4)
    layer = Image.new("RGBA", c.img.size, WAX_D)
    d = ImageDraw.Draw(layer)
    rnd = random.Random(12)
    r = 27
    dx, dy = r * 1.5, r * math.sqrt(3)
    col = 0
    x = 30.0
    while x < 700:
        y = 30 + (dy / 2 if col % 2 else 0)
        while y < 500:
            tone = rnd.choice((WAX, WAX, WAX_L, WAX_D))
            p = [(px * S, py * S) for px, py in hex_pts(x, y, r - 1.5)]
            d.polygon(p, fill=tone)
            d.line(p + [p[0]], fill=COMB_LINE, width=3 * S, joint="curve")
            if rnd.random() < 0.1:                                       # verdeckelte Zelle: heller Wachsdeckel
                q = [(px * S, py * S) for px, py in hex_pts(x, y, r - 8)]
                d.polygon(q, fill=(212, 166, 84, 255))
            elif rnd.random() < 0.6:                                      # Tiefe: dunkler Kern unten rechts
                q = [(px * S, py * S) for px, py in hex_pts(x + 2, y + 3, r - 11)]
                d.polygon(q, fill=(142, 90, 28, 255))
            y += dy
        x += dx
        col += 1
    m, md = c.mask()
    md.rounded_rectangle([30 * S, 30 * S, 690 * S, 490 * S], 11 * S, fill=255)
    c.img.paste(layer, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    c.mottle(0.05, 16, seed=44, mask=m)
    c.vignette(0.55, 26, 26, 694, 494)
    c.glow(360, 44, 320, 110, (255, 226, 150, 30), 40)                   # Laternenlicht von oben
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    # Honig nur in den Ecken: oben in der Mitte stehen die Minispiel-Texte
    honey_blob(c, 30, 150, 30, ((52, 44), (84, 26), (120, 36)))
    honey_blob(c, 590, 690, 30, ((612, 30), (650, 48), (674, 22)))
    for x in (40, 680):
        for y in (480,):
            c.rivet(x, y, 5, (236, 196, 110, 255))
    c.save("task_hive_panel.png")


def comb_layer(c, r, seed, tones, line, cap=None, core=None, glow=None):
    """Volle Wabenflaeche in der Groesse von c (Supersampling); cap/core/glow = Farben fuer Deckel, Tiefe, Honigzelle."""
    layer = Image.new("RGBA", c.img.size, tones[-1])
    d = ImageDraw.Draw(layer)
    rnd = random.Random(seed)
    dx, dy = r * 1.5, r * math.sqrt(3)
    col, x = 0, 0.0
    while x < c.w + r:
        y = (dy / 2 if col % 2 else 0)
        while y < c.h + r:
            p = [(px * S, py * S) for px, py in hex_pts(x, y, r - 1.5)]
            d.polygon(p, fill=rnd.choice(tones))
            d.line(p + [p[0]], fill=line, width=3 * S, joint="curve")
            k = rnd.random()
            if cap and k < 0.1:
                d.polygon([(px * S, py * S) for px, py in hex_pts(x, y, r - 8)], fill=cap)
            elif glow and k < 0.18:
                d.polygon([(px * S, py * S) for px, py in hex_pts(x, y, r - 7)], fill=glow)
            elif core and k < 0.7:
                d.polygon([(px * S, py * S) for px, py in hex_pts(x + 2, y + 3, r - 11)], fill=core)
            y += dy
        x += dx
        col += 1
    return layer


def gradient(c, top, bottom, power=1.0):
    arr = np.zeros((c.h * S, c.w * S, 4), dtype=np.float32)
    t = ((np.arange(c.h * S) / (c.h * S)) ** power)[:, None, None]
    arr[..., :3] = np.array(top[:3], dtype=np.float32) * (1 - t) + np.array(bottom[:3], dtype=np.float32) * t
    arr[..., 3] = 255
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def flower(c, x, y, r, col, core=(250, 220, 90, 255), lw=2):
    for k in range(5):
        a = math.radians(72 * k - 90)
        c.ell(x + math.cos(a) * r * 0.75, y + math.sin(a) * r * 0.75, r * 0.6, r * 0.6, col, lw=lw)
    c.ell(x, y, r * 0.45, r * 0.45, core, lw=lw)


PETALS = ((214, 70, 70, 255), (236, 196, 70, 255), (150, 110, 210, 255), (250, 246, 236, 255), (236, 130, 170, 255))


def foragemap():
    """Wiesenkarte: Blumenfelder, Bach, der Stock; oben ein heller Streifen fuer den Titel (720 x 520)."""
    paper, paper_l, paper_d = (236, 220, 170, 255), (246, 236, 200, 255), (196, 170, 112, 255)
    c = C(720, 520)
    c.rrect(40, 34, 680, 494, 20, (0, 0, 0, 100), lw=0)
    c.rrect(40, 30, 680, 490, 20, paper, lw=8, sh=(0.04, 0.08))
    m, md = c.mask()
    md.rounded_rectangle([44 * S, 34 * S, 676 * S, 486 * S], 20 * S, fill=255)
    c.mottle(0.06, 12, seed=9, mask=m)
    c.rrect(52, 42, 668, 84, 10, paper_l, lw=2, outline=paper_d)          # Titelstreifen
    rnd = random.Random(52)
    fields = ((150, 180, 80, 46, 0), (330, 150, 70, 40, 1), (540, 190, 86, 50, 2), (220, 370, 90, 50, 3), (470, 400, 84, 44, 4), (600, 330, 50, 36, 1))
    for cx, cy, rx, ry, k in fields:                                       # Blumenfelder
        pts = [(cx + math.cos(math.radians(a)) * rx * rnd.uniform(0.8, 1.1), cy + math.sin(math.radians(a)) * ry * rnd.uniform(0.8, 1.1)) for a in range(0, 360, 30)]
        c.poly(pts, (166, 196, 120, 255), lw=3, outline=(116, 150, 86, 255))
        for _ in range(int(rx * ry / 190)):
            a, t = rnd.uniform(0, 6.28), rnd.uniform(0, 0.72)
            flower(c, cx + math.cos(a) * rx * t, cy + math.sin(a) * ry * t, 5, PETALS[k], lw=1)
    stream = [(x, 262 + 34 * math.sin(x / 82) + 14 * math.sin(x / 31)) for x in range(56, 668, 18)]
    c.line(stream, (120, 164, 206, 255), 10)
    c.line(stream, (176, 210, 238, 255), 5)
    hx, hy = 92, 430                                                       # der Stock als Bienenkorb
    for k, w in enumerate((30, 27, 22, 15)):
        c.rrect(hx - w, hy - 8 - k * 13, hx + w, hy + 8 - k * 13, 7, HONEY, lw=3, sh=(0.2, 0.2))
    c.ell(hx, hy + 1, 7, 6, INK, lw=0)
    for x, y in ((600, 120), (120, 300), (400, 300)):          # Baeume
        c.ell(x, y, 15, 14, (110, 150, 92, 255), lw=3)
        c.rrect(x - 2, y + 12, x + 2, y + 22, 1, (120, 84, 50, 255), lw=2)
    c.rrect(52, 92, 668, 478, 12, None, lw=2, outline=paper_d)
    c.ell(630, 440, 26, 26, (244, 234, 204, 255), lw=3)                    # Kompassrose
    c.poly([(630, 418), (636, 440), (630, 462), (624, 440)], (200, 60, 50, 255), lw=2)
    c.poly([(608, 440), (630, 434), (652, 440), (630, 446)], (120, 110, 90, 255), lw=2)
    c.save("task_hive_foragemap.png")


def bellows_filter():
    """Gewebter Blasebalgfilter quer, im Holzrahmen (560 x 300); liegt unter der Staubschicht."""
    c = C(560, 300)
    c.rrect(14, 22, 546, 282, 22, (0, 0, 0, 80), lw=0)
    c.rrect(12, 16, 548, 276, 22, PROPOLIS, lw=7, sh=(0.14, 0.2))
    m, md = c.mask()
    md.rounded_rectangle([12 * S, 16 * S, 548 * S, 276 * S], 22 * S, fill=255)
    c.grain(12, 16, 548, 276, 0.08, seed=6, freq=0.3, mask=m)
    c.rrect(40, 44, 520, 248, 10, (150, 112, 60, 255), lw=5)
    weave, weave_l, weave_d = (214, 176, 108, 255), (236, 204, 140, 255), (170, 130, 70, 255)
    cw, ch = 30, 26                                                        # Flechtmuster: abwechselnd liegende und stehende Streifen
    for j, y in enumerate(range(48, 244, ch)):
        for i, x in enumerate(range(44, 516, cw)):
            x1, y1 = min(x + cw, 516), min(y + ch, 244)
            if (i + j) % 2 == 0:
                c.rrect(x, y + 3, x1, y1 - 3, 3, weave, lw=2, outline=weave_d, sh=(0.2, 0.2))
                c.line([(x + 4, (y + y1) / 2), (x1 - 4, (y + y1) / 2)], weave_l, 2)
            else:
                c.rrect(x + 3, y, x1 - 3, y1, 3, weave_l, lw=2, outline=weave_d, shx=(0.2, 0.2))
                c.line([((x + x1) / 2, y + 4), ((x + x1) / 2, y1 - 4)], weave, 2)
    c.rrect(40, 44, 520, 248, 10, None, lw=5)
    for x, y in ((26, 30), (534, 30), (26, 262), (534, 262)):
        c.rivet(x, y, 6, (236, 196, 110, 255))
    c.rrect(250, 252, 310, 272, 5, HONEY, lw=4, sh=(0.25, 0.2))           # Messinggriff unten
    c.save("task_hive_filter.png")


LANTERN_X = (120, 280, 440, 600)                                  # Laternen des Bausteins bei y 140 (120 x 170 Pixel)


def hall():
    """Wabenhalle bei Nacht mit vier Kerzennischen oben (720 x 520); unten links bleibt Platz fuer die Schachtel."""
    c = C(720, 520)
    frame_wood(c, (52, 32, 16, 255))
    layer = comb_layer(c, 30, 7, ((64, 40, 20, 255), (72, 46, 22, 255), (56, 34, 18, 255)), (38, 22, 10, 255), core=(44, 26, 12, 255),
                       glow=(120, 74, 22, 255))
    m, md = c.mask()
    md.rounded_rectangle([26 * S, 26 * S, 694 * S, 494 * S], 14 * S, fill=255)
    c.img.paste(layer, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    for x in LANTERN_X:                                                    # Nischen: Bogen mit Sims
        c.glow(x, 150, 90, 110, (255, 196, 96, 34), 30)
        c.rrect(x - 64, 40, x + 64, 250, 62, (34, 20, 10, 255), lw=5)
        c.rrect(x - 53, 51, x + 53, 250, 52, (58, 36, 16, 255), lw=0)
        c.rrect(x - 72, 240, x + 72, 262, 6, (112, 70, 30, 255), lw=5, sh=(0.2, 0.25))
    floor = Image.new("RGBA", c.img.size, (0, 0, 0, 0))                    # Boden aus Wachsplatten
    fd = ImageDraw.Draw(floor)
    fd.rectangle([26 * S, 360 * S, 694 * S, 494 * S], fill=(92, 58, 26, 255))
    for i, x in enumerate(range(26, 700, 84)):
        fd.line([(x * S, 360 * S), ((x - 40 + i * 6) * S, 494 * S)], fill=(60, 36, 16, 255), width=3 * S)
    fd.line([(26 * S, 410 * S), (694 * S, 410 * S)], fill=(60, 36, 16, 255), width=3 * S)
    floor.putalpha(Image.composite(floor.getchannel("A"), Image.new("L", floor.size, 0), m))
    c.img.alpha_composite(floor)
    c.d = ImageDraw.Draw(c.img)
    c.line([(30, 360), (690, 360)], (40, 24, 10, 255), 5)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    c.vignette(0.5, 26, 26, 694, 494)
    c.save("task_hive_hall.png")


def meadow():
    """Wiesenhorizont am spaeten Nachmittag, breit (1600 x 520); das Peilziel sitzt bei y 300."""
    rnd = random.Random(8)
    c = C(1600, 520)
    c.img = gradient(c, (108, 170, 226), (255, 226, 164), 0.55)
    c.d = ImageDraw.Draw(c.img)
    for x, y, s in ((180, 90, 1.0), (520, 60, 0.8), (860, 120, 1.2), (1240, 76, 0.9), (1480, 130, 0.7)):   # Wolken
        for dx, dy, r in ((-40, 6, 24), (-10, -8, 32), (26, 0, 26), (52, 8, 18)):
            c.ell(x + dx * s, y + dy * s, r * s * 1.3, r * s * 0.8, (255, 252, 244, 235), lw=0)
    layers = ((150, 196, 150, 255), (124, 182, 110, 255), (98, 164, 84, 255), (74, 140, 64, 255))
    for i, col in enumerate(layers):
        y0 = 318 + i * 50

        def crest(x, i=i, y0=y0):
            return y0 + 22 * math.sin(x / (150 + i * 40) + i * 1.7) + 9 * math.sin(x / 51 + i * 2)
        c.poly([(0, 520)] + [(x, crest(x)) for x in range(0, 1601, 20)] + [(1600, 520)], col, lw=4, sh=(0.1, 0.22))
        if i < 2:                                                          # runde Baeume am Kamm
            for _ in range(7 + i * 3):
                x = rnd.uniform(0, 1600)
                b = crest(x) + 4
                r = 16 + i * 8 + rnd.uniform(-3, 3)
                c.rrect(x - 2, b - r * 0.8, x + 2, b, 1, (110, 78, 46, 255), lw=2)
                c.ell(x, b - r * 1.5, r, r * 0.9, dark(col, 0.78), lw=3)
        for _ in range(30 + i * 30):                                       # Blumen, nach vorn groesser
            x = rnd.uniform(0, 1600)
            y = crest(x) + rnd.uniform(10, 44)
            flower(c, x, y, 2.5 + i * 1.3, rnd.choice(PETALS), lw=1 if i < 2 else 2)
    c.save("task_hive_meadow.png")


def sun():
    """Tiefstehende Sonne mit Strahlenkranz als Peilziel (160 x 130)."""
    c = C(160, 130)
    cx, cy = 80, 66
    for k in range(12):
        a = math.radians(30 * k)
        r0, r1, hw = 40, 60 if k % 2 == 0 else 52, 0.13
        c.poly([(cx + math.cos(a - hw) * r0, cy + math.sin(a - hw) * r0), (cx + math.cos(a) * r1, cy + math.sin(a) * r1),
                (cx + math.cos(a + hw) * r0, cy + math.sin(a + hw) * r0)], (255, 196, 70, 255), lw=4)
    c.ell(cx, cy, 36, 36, (255, 214, 90, 255), lw=5, sh=(0.2, 0.2))
    c.ell(cx, cy, 25, 25, (255, 236, 150, 255), lw=0)
    c.glint(cx - 12, cy - 14, 9, 5, 150, rot=30)
    c.save("task_hive_sun.png")


def bee(c, x, y, s=1.0, wing=True):
    """Biene von der Seite, schaut nach rechts; (x|y) = Rumpfmitte."""
    if wing:
        c.ell(x - 4 * s, y - 20 * s, 15 * s, 10 * s, (232, 244, 252, 230), lw=3)
        c.ell(x + 10 * s, y - 17 * s, 11 * s, 8 * s, (232, 244, 252, 230), lw=3)
    c.poly([(x - 30 * s, y), (x - 40 * s, y + 2 * s), (x - 30 * s, y + 5 * s)], INK, lw=2)        # Stachel
    c.ell(x - 4 * s, y + 2 * s, 28 * s, 17 * s, (250, 196, 50, 255), lw=4, sh=(0.2, 0.25))
    for dx in (-18, -6, 6):
        c.poly([(x + dx * s, y - 14 * s), (x + (dx + 6) * s, y - 15 * s), (x + (dx + 7) * s, y + 18 * s), (x + (dx + 1) * s, y + 18 * s)], (46, 34, 30, 255), lw=0)
    c.ell(x - 4 * s, y + 2 * s, 28 * s, 17 * s, None, lw=4)
    c.ell(x + 28 * s, y - 2 * s, 13 * s, 12 * s, (64, 48, 40, 255), lw=4)
    c.ell(x + 33 * s, y - 5 * s, 4 * s, 4 * s, (255, 255, 255, 255), lw=0)
    c.ell(x + 34 * s, y - 5 * s, 2 * s, 2 * s, INK, lw=0)
    for dx in (0, 6):
        c.line([(x + (28 + dx) * s, y - 13 * s), (x + (34 + dx * 1.5) * s, y - 26 * s)], INK, 3)


def dancer():
    """Tanzende Biene, schaut nach rechts, dahinter die Achterschleife ihres Schwaenzeltanzes (160 x 130)."""
    c = C(160, 130)
    pts = []
    for k in range(0, 361, 12):                                            # liegende Acht als Punktspur
        a = math.radians(k)
        pts.append((62 + 44 * math.sin(a), 98 + 20 * math.sin(2 * a)))
    for x, y in pts:
        c.ell(x, y, 3, 3, (255, 214, 90, 255), lw=2)
    bee(c, 92, 54, 1.25)
    c.save("task_hive_dancer.png")


def press_wheels():
    """Honigpresse von oben: Spindel mit Speichenrad, und die Trommel der Honigschleuder (je 300 x 300, drehen)."""
    c = C(300, 300)
    wood, wood_d = (176, 120, 62, 255), (126, 80, 38, 255)
    c.ell(150, 154, 138, 138, (0, 0, 0, 80), lw=0)
    c.ell(150, 150, 138, 138, wood, lw=7, sh=(0.14, 0.22))
    c.ell(150, 150, 112, 112, (0, 0, 0, 0), lw=0)
    c.ell(150, 150, 110, 110, (96, 60, 30, 255), lw=6)
    for k in range(6):                                                     # Speichen
        a = math.radians(60 * k + 12)
        c.capsule((150 + math.cos(a) * 30, 150 + math.sin(a) * 30), (150 + math.cos(a) * 122, 150 + math.sin(a) * 122), 20, wood, lw=5, sh=(0.15, 0.2))
    for k in range(4):                                                     # vier Griffknaeufe aussen
        a = math.radians(90 * k + 12)
        c.ell(150 + math.cos(a) * 124, 150 + math.sin(a) * 124, 17, 17, HONEY, lw=5, sh=(0.25, 0.25))
    c.ell(150, 150, 46, 46, wood_d, lw=6, sh=(0.2, 0.25))
    c.ell(150, 150, 30, 30, (150, 152, 162, 255), lw=5, sh=(0.3, 0.3))    # eiserne Spindel
    for r in (22, 14, 7):
        c.arc([150 - r, 150 - r, 150 + r, 150 + r], 20, 300, (84, 88, 98, 255), 3)
    c.glint(96, 84, 26, 9, 110, rot=40)
    c.save("task_hive_pressscrew.png")
    c = C(300, 300)
    steel, steel_l, steel_d = (150, 158, 170, 255), (206, 212, 222, 255), (96, 104, 116, 255)
    c.ell(150, 154, 138, 138, (0, 0, 0, 80), lw=0)
    c.ell(150, 150, 138, 138, steel, lw=7, sh=(0.2, 0.25))
    c.ell(150, 150, 118, 118, (72, 46, 20, 255), lw=6)
    c.ell(150, 150, 112, 112, HONEY, lw=0)                                 # Honig am Trommelboden
    c.ell(150, 150, 84, 84, (240, 168, 44, 255), lw=0)
    for k in range(4):                                                     # vier Wabenrahmen radial
        a = math.radians(90 * k + 20)
        ca, sa = math.cos(a), math.sin(a)
        mx, my = 150 + ca * 70, 150 + sa * 70
        pts = [(mx - sa * 46 - ca * 9, my + ca * 46 - sa * 9), (mx + sa * 46 - ca * 9, my - ca * 46 - sa * 9),
               (mx + sa * 46 + ca * 9, my - ca * 46 + sa * 9), (mx - sa * 46 + ca * 9, my + ca * 46 + sa * 9)]
        c.poly(pts, WAX_L, lw=5, sh=(0.1, 0.2))
        for t in (-0.6, -0.2, 0.2, 0.6):
            c.ell(mx + sa * 46 * t, my - ca * 46 * t, 4, 4, COMB_LINE, lw=0)
        c.line([(150 + ca * 20, 150 + sa * 20), (150 + ca * 58, 150 + sa * 58)], steel_d, 7)
    c.ell(150, 150, 24, 24, steel_l, lw=5, sh=(0.3, 0.3))
    c.ell(150, 150, 8, 8, steel_d, lw=3)
    c.rrect(142, 14, 158, 40, 4, (200, 60, 50, 255), lw=4)                # rote Marke am Rand: Drehung sichtbar
    c.arc([20, 20, 280, 280], 200, 250, steel_l, 5)
    c.save("task_hive_spinner.png")


def combwall():
    """Wabenwand im Daemmerlicht, im Rahmen (720 x 520): Hintergrund fuer Wespen und Bild im Monitor."""
    c = C(720, 520)
    frame_wood(c, PROPOLIS)
    layer = comb_layer(c, 34, 21, ((126, 84, 32, 255), (138, 94, 38, 255), (112, 72, 26, 255)), (70, 42, 14, 255), cap=(170, 128, 62, 255),
                       core=(84, 52, 18, 255), glow=(214, 140, 36, 255))
    m, md = c.mask()
    md.rounded_rectangle([26 * S, 26 * S, 694 * S, 494 * S], 14 * S, fill=255)
    c.img.paste(layer, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    c.mottle(0.05, 16, seed=3, mask=m)
    c.glow(560, 110, 200, 150, (255, 210, 120, 44), 60)                    # Abendlicht durch das Flugloch
    c.vignette(0.6, 26, 26, 694, 494)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    c.save("task_hive_combwall.png")


def wasp():
    """Wespe von oben, gelb-schwarz, Kopf oben (90 x 70 wie task_moth.png)."""
    c = C(90, 70)
    for sx in (-1, 1):                                                     # Fluegel
        c.poly([(45 + sx * 4, 26), (45 + sx * 40, 8), (45 + sx * 42, 22), (45 + sx * 10, 36)], (226, 240, 250, 215), lw=3)
        c.line([(45 + sx * 8, 28), (45 + sx * 36, 16)], (150, 170, 190, 255), 1)
    c.ell(45, 46, 11, 20, (250, 204, 50, 255), lw=4, sh=(0.15, 0.25))     # Hinterleib
    for y in (38, 47, 56):
        c.rrect(35, y - 2, 55, y + 2, 1, INK, lw=0)
    c.ell(45, 46, 11, 20, None, lw=4)
    c.ell(45, 25, 9, 8, (46, 36, 32, 255), lw=3)                          # Brust
    c.ell(45, 12, 8, 7, (250, 204, 50, 255), lw=3)                        # Kopf
    c.ell(41, 11, 2, 3, INK, lw=0); c.ell(49, 11, 2, 3, INK, lw=0)
    c.line([(42, 6), (36, 1)], INK, 2); c.line([(48, 6), (54, 1)], INK, 2)
    c.save("task_hive_wasp.png")


def main():
    G.OUT = OUT
    hive_panel()
    foragemap()
    bellows_filter()
    hall()
    meadow()
    sun()
    dancer()
    press_wheels()
    combwall()
    wasp()


if __name__ == "__main__":
    main()
