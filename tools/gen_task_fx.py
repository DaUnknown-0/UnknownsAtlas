# Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_task_fx.py - kleine Welt-Sprites fuer die sichtbaren Tasks (AtlasWorldFx, Schluessel "taskFx" der Kartendatei).
# Fuer alle Karten gleich; die Karte waehlt Art, Anzahl, Groesse und Farbton. Helle Bilder (Signal, Staub) sind zum
# Einfaerben gedacht. 100 px = 1 Einheit in der Welt.
#
#   task_fx_flame.png    Kerzen- oder Fackelflamme mit Schein      (lamps)
#   task_fx_signal.png   leuchtende Signallampe, weiss             (lamps, Farbe aus der Karte)
#   task_fx_dust.png     Staubwolke, hell                          (puff, Farbe aus der Karte)
#   task_fx_snow.png     Schneeklumpen                             (burst, puff)
#   task_fx_leaf.png     Herbstblatt                               (burst)
#   task_fx_paper.png    Fetzen Geschenkpapier                     (burst)
#   task_fx_rubble.png   Steinbrocken                              (burst)
#
#   python tools/gen_task_fx.py   ->  assets/task_fx_*.png

import math

from gen_tasks import C, INK

WHITE = (255, 255, 255, 255)


def blob(c, parts, fill, outline, lw):
    """Wolke aus Kreisen mit gemeinsamer Kontur: erst alle Kreise in Konturfarbe, dann alle in Fuellfarbe."""
    for x, y, r in parts:
        c.ell(x, y, r + lw, r + lw, outline, lw=0)
    for x, y, r in parts:
        c.ell(x, y, r, r, fill, lw=0)


def smooth(pts, keep=0, rounds=2):
    """Ecken abrunden (Chaikin); der Punkt mit Index keep bleibt spitz."""
    tip = pts[keep]
    for _ in range(rounds):
        out = []
        for i, a in enumerate(pts):
            b = pts[(i + 1) % len(pts)]
            if a == tip:
                out.append(a)
                out.append((a[0] * 0.5 + b[0] * 0.5, a[1] * 0.5 + b[1] * 0.5))
            elif b == tip:
                out.append((a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25))
            else:
                out.append((a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25))
                out.append((a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75))
        pts = out
    return pts


def flame():
    c = C(96, 128)
    c.glow(48, 78, 34, 40, (255, 190, 80, 120), 10)
    outer = smooth([(53, 9), (60, 34), (72, 58), (76, 82), (69, 102), (57, 113), (48, 115), (39, 113), (27, 102), (20, 82),
                    (25, 60), (36, 46), (42, 30)])
    c.poly(outer, (246, 142, 40, 255), lw=5)
    mid = [(50 + (x - 48) * 0.62, 92 + (y - 92) * 0.66) for x, y in outer]
    c.poly(mid, (255, 208, 84, 255), lw=0)
    core = [(49 + (x - 48) * 0.3, 98 + (y - 98) * 0.36) for x, y in outer]
    c.poly(core, (255, 248, 214, 255), lw=0)
    c.save("task_fx_flame.png")


def signal():
    c = C(96, 96)
    c.glow(48, 48, 40, 40, (255, 255, 255, 130), 9)
    c.ell(48, 48, 27, 27, (70, 72, 82, 255), lw=5)                      # Gehaeuse
    c.ell(48, 48, 19, 19, WHITE, lw=3, outline=(200, 204, 214, 255))    # Linse
    c.arc([35, 35, 61, 61], 200, 290, (225, 228, 236, 255), 3)
    c.ell(41, 40, 4, 3, WHITE, lw=0)
    c.save("task_fx_signal.png")


def dust():
    c = C(128, 128)
    parts = [(44, 78, 24), (70, 62, 28), (92, 80, 22), (62, 90, 22), (86, 56, 16), (40, 58, 15)]
    blob(c, parts, (232, 228, 220, 245), (96, 92, 98, 235), 4)
    for x, y, r in ((62, 52, 14), (38, 70, 10), (88, 70, 9)):          # helle Kuppen
        c.ell(x, y - 3, r, r * 0.8, (250, 248, 244, 255), lw=0)
    for x, y, r in ((52, 96, 12), (84, 92, 10)):                        # Schatten unten
        c.ell(x, y + 3, r, r * 0.6, (198, 192, 186, 255), lw=0)
    c.save("task_fx_dust.png")


def snow():
    c = C(64, 64)
    parts = [(24, 36, 13), (38, 30, 14), (44, 42, 10), (30, 44, 10)]
    blob(c, parts, (250, 252, 255, 255), (86, 116, 158, 255), 3)
    c.ell(34, 46, 12, 5, (196, 216, 240, 255), lw=0)
    c.ell(34, 26, 7, 4, WHITE, lw=0)
    for x, y, r in ((10, 20, 3.5), (54, 18, 3), (56, 54, 2.5)):         # lose Flocken
        c.ell(x, y, r, r, (250, 252, 255, 255), lw=2, outline=(86, 116, 158, 255))
    c.save("task_fx_snow.png")


def leaf():
    c = C(56, 56)
    pts = [(8, 44), (12, 26), (24, 12), (44, 8), (48, 22), (40, 38), (26, 46)]
    c.poly(pts, (214, 120, 38, 255), lw=3)
    c.poly([(26, 46), (40, 38), (48, 22), (44, 8), (30, 28)], (184, 84, 30, 255), lw=0)   # dunkle Haelfte
    c.poly(pts, None, lw=3)
    c.line([(6, 50), (44, 10)], INK, 2)                                 # Mittelrippe mit Stiel
    for a, b in (((20, 36), (16, 24)), ((30, 26), (27, 14)), ((22, 34), (36, 38)), ((32, 24), (44, 26))):
        c.line([a, b], (120, 60, 24, 255), 2)
    c.save("task_fx_leaf.png")


def paper():
    c = C(56, 56)
    pts = [(8, 18), (30, 6), (50, 20), (44, 30), (48, 46), (24, 50), (14, 38), (18, 28)]
    c.poly(pts, (200, 46, 52, 255), lw=3)
    for k in range(-2, 5):                                              # goldene Streifen, schraeg
        x = k * 13
        c.line([(x, 56), (x + 40, 0)], (240, 198, 84, 255), 4)
    mask = C(56, 56)
    mask.poly(pts, WHITE, lw=0)
    c.img.putalpha(Image_min(c.img.getchannel("A"), mask.img.getchannel("A")))
    c.poly(pts, None, lw=3)
    c.save("task_fx_paper.png")


def Image_min(a, b):
    from PIL import ImageChops
    return ImageChops.darker(a, b)


def rubble():
    c = C(56, 56)
    pts = [(10, 34), (16, 16), (32, 8), (46, 18), (48, 36), (36, 48), (18, 46)]
    c.poly(pts, (132, 128, 124, 255), lw=4)
    c.poly([(16, 16), (32, 8), (46, 18), (30, 24)], (176, 172, 166, 255), lw=0)           # helle Oberseite
    c.poly([(30, 24), (46, 18), (48, 36), (36, 48)], (100, 96, 96, 255), lw=0)             # Schattenseite
    c.poly(pts, None, lw=4)
    c.line([(30, 24), (36, 48)], INK, 2)
    c.line([(16, 16), (30, 24), (46, 18)], INK, 2)
    c.save("task_fx_rubble.png")


def main():
    flame()
    signal()
    dust()
    snow()
    leaf()
    paper()
    rubble()


if __name__ == "__main__":
    main()
