# Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_signature_consoles.py - Welt-Konsolen der Signatur-Tasks (Aufgaben, die es nur auf einer Karte gibt).
# Je Task ein Einzelbild, transparent, 100 px = 1 Einheit, Fusspunkt unten Mitte. Ein eigenes Werkzeug packt die
# Bilder zu einem zusaetzlichen Konsolen-Atlas der Karte; die vorhandenen Atlanten bleiben unberuehrt.
#
#   museum  polishruby      Vitrine mit Kronjuwel            dressmannequin  Kostuempuppe
#   wald    cleantoilet     Lagerfeuer mit Marshmallows      pickuptowels    Futtertonne am Steg
#   park    makeburger      Burgerwagen                      polishruby      Getraenkekasse
#   train   sortrecords     Postsortierregal                 makeburger      Herd der Zugkueche
#
#   python tools/gen_signature_consoles.py   ->  tools/signature/<karte>/<name>.png

import math
from pathlib import Path

import gen_tasks as G
from gen_tasks import (C, INK, BRASS, BRASS_L, BRASS_D, NAVY, NAVY_L, WOOD, WOOD_L, WOOD_D, IRON, IRON_L, STEEL, STEEL_L,
                       STEEL_D, CREAM, WHITE, GOLD, label)

HERE = Path(__file__).resolve().parent
RED, RED_D = (206, 58, 62, 255), (156, 40, 48, 255)
STONE, STONE_L, STONE_D = (128, 126, 122, 255), (166, 164, 158, 255), (92, 90, 90, 255)


def out(karte):
    G.OUT = HERE / "signature" / karte
    G.OUT.mkdir(parents=True, exist_ok=True)


def shadow(c, cx, cy, rx, ry=8):
    c.glow(cx, cy, rx, ry, (0, 0, 0, 90), 4)


def flame(c, cx, base, h, w):
    """Flamme mit Fuss bei (cx, base), Hoehe h, Breite w."""
    def pts(k):
        hw, hh = w * k / 2, h * k
        return [(cx + 2 * k, base - hh), (cx + hw * 0.55, base - hh * 0.62), (cx + hw, base - hh * 0.3), (cx + hw * 0.8, base - hh * 0.08),
                (cx, base), (cx - hw * 0.8, base - hh * 0.08), (cx - hw, base - hh * 0.3), (cx - hw * 0.5, base - hh * 0.55),
                (cx - hw * 0.2, base - hh * 0.78)]
    c.glow(cx, base - h * 0.45, w * 0.8, h * 0.6, (255, 180, 70, 110), 6)
    c.poly(pts(1.0), (244, 140, 40, 255), lw=4)
    c.poly(pts(0.62), (255, 208, 84, 255), lw=0)
    c.poly(pts(0.3), (255, 246, 210, 255), lw=0)


def marshmallow_stick(c, a, b):
    c.line([a, b], INK, 6)
    c.line([a, b], (150, 104, 60, 255), 3)
    x, y = b
    c.rrect(x - 8, y - 8, x + 8, y + 6, 4, (252, 246, 236, 255), lw=3)
    c.arc([x - 6, y - 2, x + 6, y + 8], 20, 160, (226, 190, 140, 255), 2)


# ------------------------------------------------------------------------------------------------------------ museum
def museum_jewel():
    c = C(104, 160)
    shadow(c, 52, 150, 42)
    c.rrect(24, 12, 80, 86, 26, (176, 216, 240, 80), lw=0)               # Glashaube (Fuellung)
    c.ell(52, 76, 24, 8, (150, 44, 66, 255), lw=4, sh=(0.2, 0.25))       # Samtkissen
    gem = [(52, 36), (68, 52), (52, 74), (36, 52)]
    c.poly(gem, (222, 52, 72, 255), lw=4)
    c.poly([(52, 36), (68, 52), (52, 56)], (246, 110, 122, 255), lw=0)
    c.poly([(52, 56), (68, 52), (52, 74)], (170, 34, 54, 255), lw=0)
    c.poly(gem, None, lw=4)
    c.line([(36, 52), (52, 56), (68, 52)], INK, 2)
    c.line([(52, 36), (52, 74)], INK, 2)
    c.glint(46, 46, 4, 3, 190)
    c.rrect(24, 12, 80, 86, 26, None, lw=3, outline=(226, 242, 252, 235))    # Glashaube (Rand)
    c.arc([30, 18, 60, 58], 180, 262, (255, 255, 255, 220), 3)
    c.rrect(20, 90, 84, 148, 5, NAVY, lw=5, sh=(0.14, 0.22))             # Sockel
    c.rrect(14, 80, 90, 94, 4, BRASS, lw=4, sh=(0.25, 0.2))
    c.rrect(14, 138, 90, 152, 4, BRASS_D, lw=4)
    c.rrect(34, 106, 70, 126, 3, BRASS_L, lw=3)
    for y in (112, 118):
        c.line([(40, y), (64, y)], BRASS_D, 2)
    c.save("polishruby.png")


def museum_mannequin():
    c = C(110, 176)
    shadow(c, 55, 166, 34)
    c.ell(55, 162, 28, 8, BRASS_D, lw=4, sh=(0.25, 0.2))                 # Fuss
    c.capsule((55, 158), (55, 116), 7, BRASS, lw=4)
    cape = [(28, 58), (82, 58), (96, 104), (84, 132), (55, 118), (26, 132), (14, 104)]
    c.poly(cape, (132, 30, 50, 255), lw=5)                              # Umhang hinten
    c.poly([(28, 58), (40, 60), (30, 126), (26, 132), (14, 104)], (104, 22, 40, 255), lw=0)
    c.poly(cape, None, lw=5)
    torso = [(32, 56), (78, 56), (82, 76), (74, 118), (36, 118), (28, 76)]
    c.poly(torso, (232, 224, 206, 255), lw=5, sh=(0.1, 0.22))            # Bueste
    c.poly([(30, 62), (42, 58), (82, 96), (78, 110)], GOLD, lw=3)        # Schaerpe
    for x, y in ((48, 74), (58, 84), (68, 94)):
        c.ell(x, y, 3, 3, (250, 232, 150, 255), lw=2)
    c.capsule((55, 56), (55, 44), 11, (232, 224, 206, 255), lw=4)        # Hals
    c.ell(55, 40, 9, 4, BRASS, lw=3)
    c.poly([(40, 20), (48, 30), (55, 18), (62, 30), (70, 20), (68, 38), (42, 38)], GOLD, lw=4)   # Krone
    c.ell(55, 31, 3, 3, RED, lw=2)
    c.save("dressmannequin.png")


# -------------------------------------------------------------------------------------------------------------- wald
def wald_campfire():
    c = C(150, 124)
    shadow(c, 75, 108, 64, 10)
    for x, y, r in ((40, 92, 11), (58, 86, 10), (76, 84, 10), (94, 86, 10), (112, 92, 11)):      # Steine hinten
        c.ell(x, y, r, r * 0.75, STONE_D, lw=4)
    c.capsule((50, 96), (102, 84), 12, WOOD_D, lw=4)
    c.capsule((50, 84), (102, 98), 12, WOOD, lw=4, sh=(0.2, 0.2))
    flame(c, 76, 92, 62, 44)
    marshmallow_stick(c, (14, 104), (52, 46))
    marshmallow_stick(c, (138, 104), (102, 50))
    for x, y, r in ((28, 102, 12), (50, 108, 12), (76, 110, 13), (102, 108, 12), (124, 102, 12)):  # Steine vorn
        c.ell(x, y, r, r * 0.75, STONE, lw=4, sh=(0.25, 0.25))
    c.save("cleantoilet.png")


def wald_fishfeed():
    c = C(116, 152)
    shadow(c, 52, 142, 40)
    c.capsule((96, 140), (96, 40), 7, WOOD_D, lw=4)                      # Schildpfosten
    c.rrect(56, 12, 112, 48, 4, CREAM, lw=4, sh=(0.05, 0.12))
    c.ell(80, 30, 13, 7, (96, 160, 196, 255), lw=3)                      # Fisch
    c.poly([(92, 30), (104, 22), (104, 38)], (96, 160, 196, 255), lw=3)
    c.ell(73, 28, 1.6, 1.6, INK, lw=0)
    c.rrect(22, 72, 82, 140, 10, WOOD, lw=5, sh=(0.16, 0.24))            # Tonne
    for y in (88, 124):
        c.line([(22, y), (82, y)], INK, 9)
        c.line([(24, y), (80, y)], IRON, 5)
    for x in (37, 52, 67):
        c.line([(x, 76), (x, 136)], WOOD_D, 2)
    c.ell(52, 72, 30, 10, WOOD_L, lw=5)                                  # Rand
    c.ell(52, 73, 23, 6.5, (126, 84, 50, 255), lw=0)                     # Futter
    for x, y in ((40, 72), (48, 75), (56, 71), (63, 74), (52, 69)):
        c.ell(x, y, 2.4, 1.8, (196, 150, 90, 255), lw=0)
    c.capsule((60, 68), (76, 50), 5, STEEL_L, lw=3)                      # Schaufel
    c.ell(58, 70, 9, 6, STEEL, lw=3)
    c.save("pickuptowels.png")


# -------------------------------------------------------------------------------------------------------------- park
def park_burgercart():
    c = C(156, 172)
    shadow(c, 78, 162, 62)
    for x in (26, 130):
        c.capsule((x, 104), (x, 44), 5, STEEL_L, lw=3)
    awn = [(22, 12), (134, 12), (148, 44), (8, 44)]
    c.poly(awn, WHITE, lw=5)
    for k in range(4):                                                   # rote Streifen
        x0, x1 = 22 + k * 28, 36 + k * 28
        b0, b1 = 8 + k * 35, 25.5 + k * 35
        c.poly([(x0, 12), (x1, 12), (b1, 44), (b0, 44)], RED, lw=0)
    c.poly(awn, None, lw=5)
    for k in range(7):                                                   # Bogenkante
        c.ell(18 + k * 20, 46, 10, 7, RED if k % 2 == 0 else WHITE, lw=4)
    c.rrect(20, 106, 136, 150, 6, RED, lw=5, sh=(0.12, 0.22))            # Wagen
    c.rrect(20, 122, 136, 134, 0, (252, 244, 226, 255), lw=0)
    c.rrect(20, 106, 136, 150, 6, None, lw=5)
    c.rrect(14, 94, 142, 110, 4, STEEL, lw=5, sh=(0.25, 0.2))            # Grillplatte
    for x in (34, 52, 70):
        c.line([(x, 97), (x + 8, 107)], STEEL_D, 2)
    c.ell(104, 92, 17, 6, (120, 72, 40, 255), lw=4)                      # Burger
    c.ell(104, 87, 17, 5, (104, 170, 80, 255), lw=3)
    c.poly([(87, 84), (89, 74), (104, 68), (119, 74), (121, 84)], (224, 160, 76, 255), lw=4)
    for x, y in ((98, 75), (106, 73), (112, 78)):
        c.ell(x, y, 1.4, 1, (252, 236, 190, 255), lw=0)
    c.ell(48, 92, 14, 5, (110, 62, 36, 255), lw=4)                       # Patty auf dem Grill
    for x in (44, 106):
        c.ell(x, 154, 13, 13, (54, 52, 60, 255), lw=4)
        c.ell(x, 154, 5, 5, STEEL_L, lw=2)
    c.save("makeburger.png")


def park_drinks():
    c = C(132, 152)
    shadow(c, 66, 142, 54)
    c.rrect(12, 84, 120, 140, 6, (56, 128, 176, 255), lw=5, sh=(0.12, 0.22))   # Tresen
    for x in range(24, 120, 24):
        c.rrect(x, 86, x + 12, 138, 0, (240, 246, 252, 255), lw=0)
    c.rrect(12, 84, 120, 140, 6, None, lw=5)
    c.rrect(6, 74, 126, 90, 4, WOOD_L, lw=5, sh=(0.2, 0.2))
    c.rrect(18, 44, 66, 76, 4, RED, lw=5, sh=(0.14, 0.22))               # Kasse
    c.rrect(24, 24, 60, 46, 3, (40, 46, 44, 255), lw=4)
    label(c, 42, 35, "4.50", 13, (130, 240, 140, 255))
    for i in range(3):
        for j in range(2):
            c.ell(28 + i * 10, 56 + j * 9, 3, 3, CREAM, lw=2)
    c.rrect(54, 54, 62, 70, 2, STEEL_L, lw=2)
    for x, col in ((86, (236, 120, 60, 255)), (108, (110, 190, 120, 255))):   # Becher
        c.line([(x + 3, 30), (x + 7, 50)], INK, 5)
        c.line([(x + 3, 30), (x + 7, 50)], WHITE, 2)
        c.poly([(x - 10, 46), (x + 10, 46), (x + 7, 76), (x - 7, 76)], CREAM, lw=4)
        c.poly([(x - 9, 56), (x + 9, 56), (x + 8, 66), (x - 8, 66)], col, lw=0)
        c.poly([(x - 10, 46), (x + 10, 46), (x + 7, 76), (x - 7, 76)], None, lw=4)
    c.save("polishruby.png")


# ------------------------------------------------------------------------------------------------------------- train
TAN, TAN_D = (200, 164, 112, 255), (150, 116, 72, 255)


def letter(c, x, y, w=18, h=11, stamp=True):
    c.rrect(x, y, x + w, y + h, 1, (250, 244, 230, 255), lw=2)
    c.line([(x + 1, y + 1), (x + w / 2, y + h / 2), (x + w - 1, y + 1)], (170, 160, 140, 255), 1.5)
    if stamp:
        c.rrect(x + w - 6, y + 2, x + w - 2, y + 6, 0, RED, lw=0)


def mail_shelf(c, body=TAN, cell=(60, 44, 34, 255), plate="MAIL"):
    shadow(c, 55, 142, 46)
    for x in (20, 90):
        c.rrect(x - 5, 126, x + 5, 144, 2, TAN_D, lw=4)
    c.rrect(10, 14, 100, 132, 4, body, lw=5, sh=(0.12, 0.2))
    n = 0
    for row in range(3):
        for col in range(3):
            x0, y0 = 17 + col * 27, 21 + row * 28
            c.rrect(x0, y0, x0 + 22, y0 + 22, 2, cell, lw=3)
            n += 1
            if n in (1, 3, 4, 6, 8):
                letter(c, x0 + 2, y0 + 9, stamp=n % 2 == 0)
            if n in (3, 8):
                letter(c, x0 + 1, y0 + 4, stamp=False)
    c.rrect(30, 108, 80, 126, 3, BRASS_L, lw=3)
    label(c, 55, 117, plate, 12)


def train_mail():
    c = C(110, 150)
    mail_shelf(c)
    c.save("sortrecords.png")


def stove(c):
    shadow(c, 60, 134, 52)
    c.rrect(12, 62, 108, 130, 5, STEEL, lw=5, sh=(0.16, 0.24))           # Herd
    c.rrect(24, 86, 96, 122, 4, STEEL_D, lw=4)
    c.rrect(32, 94, 88, 114, 3, (40, 30, 28, 255), lw=3)                 # Ofenfenster
    c.glow(60, 106, 22, 6, (255, 150, 60, 200), 4)
    c.capsule((34, 88), (86, 88), 4, STEEL_L, lw=3)
    for x in (26, 44, 76, 94):
        c.ell(x, 74, 4.5, 4.5, (54, 52, 60, 255), lw=2)
    c.rrect(8, 52, 112, 66, 3, STEEL_L, lw=5, sh=(0.25, 0.2))            # Herdplatte


def train_galley():
    c = C(120, 142)
    stove(c)
    c.capsule((20, 28), (36, 44), 6, (54, 52, 60, 255), lw=3)            # Pfanne mit Stiel
    c.ell(48, 48, 24, 8, (54, 52, 60, 255), lw=4)
    c.ell(48, 47, 18, 5, (30, 30, 34, 255), lw=0)
    c.ell(44, 46, 9, 3.5, (116, 66, 38, 255), lw=2)                      # Bratling
    c.ell(56, 48, 5, 2.5, (250, 244, 226, 255), lw=1)                    # Ei
    c.ell(56, 48, 2, 1.2, (250, 196, 60, 255), lw=0)
    c.ell(90, 50, 17, 5.5, CREAM, lw=3)                                  # Teller mit Glocke
    c.poly([(76, 49), (78, 36), (90, 30), (102, 36), (104, 49)], STEEL_L, lw=4, sh=(0.3, 0.2))
    c.ell(90, 28, 3.5, 3, STEEL_L, lw=2)
    c.glint(84, 38, 3, 5, 150)
    c.save("makeburger.png")


def main():
    out("museum")
    museum_jewel()
    museum_mannequin()
    out("wald")
    wald_campfire()
    wald_fishfeed()
    out("park")
    park_burgercart()
    park_drinks()
    out("train")
    train_mail()
    train_galley()


if __name__ == "__main__":
    main()
