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

from PIL import Image, ImageDraw

import gen_tasks as G
from gen_tasks import C, S, INK, frame_wood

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


def main():
    G.OUT = OUT
    hive_panel()


if __name__ == "__main__":
    main()
