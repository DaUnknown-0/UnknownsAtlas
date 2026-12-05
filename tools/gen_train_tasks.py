# Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_train_tasks.py - Minispiel-Grafik des Polaris Express.
#
# Der Zug nutzt die Bausteine von Museum und Wald; "taskArt" der Kartendatei leitet deren Dateien auf die Bilder hier
# um. Es gelten die Kontrakte aus gen_tasks.py: gleiche Groesse, gleicher Drehpunkt, gleiche Fenster wie die Datei,
# die ersetzt wird. Stil wie gen_tasks.py (flache Toene, Glanz, dunkle Kontur), Palette des Zugs: Messing, Weinrot,
# dunkles Holz, Nachtblau.
#
#   python tools/gen_train_tasks.py   ->  assets/train/task_train_*.png

import math
import random

import numpy as np
from PIL import Image, ImageDraw

import gen_tasks as G
from gen_tasks import C, S, INK, BRASS, BRASS_L, BRASS_D, frame_wood, dark, light

OUT = G.OUT / "train"
WINE, WINE_D = (122, 34, 44, 255), (88, 22, 32, 255)
PAPER, PAPER_L, PAPER_D = (232, 218, 176, 255), (244, 234, 204, 255), (190, 168, 120, 255)
COPPER, COPPER_L, COPPER_D = (190, 112, 66, 255), (228, 158, 104, 255), (140, 76, 44, 255)
RAIL = (60, 58, 66, 255)


def gradient(c, top, bottom, power=1.0):
    arr = np.zeros((c.h * S, c.w * S, 4), dtype=np.float32)
    t = ((np.arange(c.h * S) / (c.h * S)) ** power)[:, None, None]
    arr[..., :3] = np.array(top[:3], dtype=np.float32) * (1 - t) + np.array(bottom[:3], dtype=np.float32) * t
    arr[..., 3] = 255
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def fir(c, x, y, h, col, lw=3):
    for k in range(3):
        yy = y - h + k * h * 0.28
        hw = (h * 0.24) * (0.55 + k * 0.28)
        c.poly([(x, yy), (x + hw, yy + h * 0.44), (x - hw, yy + h * 0.44)], col, lw=lw)


def track(c, pts, w=7):
    """Gleis auf einer Karte: dunkle Linie mit hellen Schwellenstrichen."""
    c.line(pts, RAIL, w)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(1, int(math.hypot(x1 - x0, y1 - y0) / 14))
        for k in range(n):
            t = (k + 0.5) / n
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            c.ell(x, y, 2, 2, PAPER_L, lw=0)


def railmap():
    """Streckenkarte: Papier, Gleise, Bahnhoefe, Berge, See; oben ein heller Streifen fuer den Titel (720 x 520)."""
    c = C(720, 520)
    c.rrect(40, 34, 680, 494, 20, (0, 0, 0, 100), lw=0)
    c.rrect(40, 30, 680, 490, 20, PAPER, lw=8, sh=(0.04, 0.08))
    m, md = c.mask()
    md.rounded_rectangle([44 * S, 34 * S, 676 * S, 486 * S], 20 * S, fill=255)
    c.mottle(0.06, 12, seed=9, mask=m)
    c.rrect(52, 42, 668, 84, 10, PAPER_L, lw=2, outline=PAPER_D)          # Titelstreifen
    rnd = random.Random(31)
    c.poly([(430, 300), (470, 280), (540, 286), (580, 312), (566, 346), (500, 356), (444, 338)], (150, 190, 222, 255), lw=3,
           outline=(96, 140, 180, 255))                                    # See
    for y in (306, 322, 338):
        c.line([(470, y), (500, y - 3), (540, y)], (190, 220, 240, 255), 2)
    for cx, cy, s in ((150, 190, 1.0), (196, 176, 1.25), (250, 196, 0.9), (560, 170, 1.1), (606, 184, 0.85), (300, 420, 0.8)):
        w, h = 34 * s, 44 * s                                              # Berge mit Schneekappe
        c.poly([(cx - w, cy + h * 0.5), (cx, cy - h * 0.5), (cx + w, cy + h * 0.5)], (158, 146, 124, 255), lw=3)
        c.poly([(cx - w * 0.36, cy - h * 0.14), (cx, cy - h * 0.5), (cx + w * 0.36, cy - h * 0.14), (cx + w * 0.12, cy - h * 0.04),
                (cx, cy - h * 0.18), (cx - w * 0.14, cy - h * 0.04)], (250, 250, 246, 255), lw=0)
    for _ in range(26):                                                    # Wald
        x, y = rnd.uniform(80, 640), rnd.uniform(110, 460)
        if 420 < x < 590 and 270 < y < 360: continue
        c.poly([(x, y - 14), (x + 9, y + 4), (x - 9, y + 4)], (110, 146, 96, 220), lw=2)
    main = [(70, 430), (150, 400), (220, 330), (300, 300), (380, 250), (470, 230), (560, 240), (650, 200)]
    branch = [(300, 300), (340, 380), (420, 420), (520, 430), (640, 440)]
    north = [(380, 250), (360, 180), (410, 130), (500, 112)]
    for line in (main, branch, north):
        track(c, line)
    for x, y, big in ((70, 430, 1), (220, 330, 0), (300, 300, 1), (470, 230, 0), (650, 200, 1), (420, 420, 0), (640, 440, 1), (500, 112, 1), (360, 180, 0)):
        r = 10 if big else 7                                               # Bahnhoefe
        c.ell(x, y, r, r, PAPER_L, lw=4)
        if big: c.ell(x, y, 4, 4, WINE, lw=0)
    c.rrect(52, 92, 668, 478, 12, None, lw=2, outline=PAPER_D)
    c.ell(104, 136, 26, 26, (240, 230, 200, 255), lw=3)                    # Kompassrose
    c.poly([(104, 114), (110, 136), (104, 158), (98, 136)], (200, 60, 50, 255), lw=2)
    c.poly([(82, 136), (104, 130), (126, 136), (104, 142)], (120, 110, 90, 255), lw=2)
    c.save("task_train_railmap.png")


def hood():
    """Kupferne Dunstabzugshaube des Speisewagenherds, quer (560 x 300); liegt unter der Staubschicht."""
    c = C(560, 300)
    c.rrect(236, 6, 324, 96, 8, COPPER_D, lw=6, shx=(0.2, 0.25))          # Abzugsrohr
    for y in (30, 62):
        c.line([(240, y), (320, y)], dark(COPPER_D, 0.8), 4)
    c.poly([(150, 92), (410, 92), (530, 228), (30, 228)], COPPER, lw=7, sh=(0.2, 0.22))      # Haube
    c.poly([(196, 106), (300, 106), (330, 214), (120, 214)], COPPER_L, lw=0)                 # Glanzflaeche
    c.poly([(150, 92), (410, 92), (530, 228), (30, 228)], None, lw=7)
    c.rrect(18, 224, 542, 268, 10, COPPER_D, lw=7, sh=(0.25, 0.2))        # Randwulst
    for x in range(40, 530, 38):
        c.rivet(x, 246, 5, COPPER_L)
    for x in (110, 280, 450):                                              # Filterlamellen unten
        c.rrect(x - 60, 274, x + 60, 292, 5, (64, 58, 60, 255), lw=4)
        for k in range(5):
            c.line([(x - 48 + k * 24, 278), (x - 48 + k * 24, 288)], (120, 112, 112, 255), 3)
    c.rrect(250, 150, 310, 186, 6, BRASS, lw=4, sh=(0.25, 0.2))           # Messingschild
    c.line([(260, 162), (300, 162)], BRASS_D, 3)
    c.line([(264, 174), (296, 174)], BRASS_D, 3)
    c.glint(180, 130, 46, 12, 120, rot=-48)
    c.save("task_train_hood.png")


def headlamp_view():
    """Rundes Bild: Gleis bei Nacht im Kegel der Stirnlampe (440 x 440, Rand wie task_sky.png)."""
    c = C(440, 440)
    base = gradient(c, (10, 14, 38), (26, 40, 58), 0.8)
    scene = C(440, 440)
    scene.img = base
    scene.d = ImageDraw.Draw(scene.img)
    rnd = random.Random(14)
    for _ in range(70):
        scene.ell(rnd.uniform(20, 420), rnd.uniform(20, 170), rnd.choice((1.2, 1.6, 2.2)), rnd.choice((1.2, 1.6, 2.2)), (255, 250, 226, 255), lw=0)
    scene.glow(330, 86, 40, 40, (255, 244, 200, 90), 14)
    scene.ell(330, 86, 20, 20, (250, 244, 214, 255), lw=0)
    scene.poly([(0, 230), (60, 190), (130, 222), (200, 176), (270, 214), (350, 184), (440, 226), (440, 260), (0, 260)], (30, 44, 74, 255), lw=0)
    scene.poly([(0, 244), (440, 244), (440, 440), (0, 440)], (24, 44, 40, 255), lw=0)      # Boden
    for x, h in ((24, 150), (70, 110), (112, 84), (150, 62), (300, 64), (338, 88), (382, 118), (424, 156)):
        fir(scene, x, 250 + h * 0.34, h, (16, 34, 30, 255), lw=2)
    vx, vy = 222, 246                                                      # Fluchtpunkt
    scene.poly([(vx - 4, vy), (vx + 4, vy), (372, 440), (72, 440)], (72, 66, 62, 255), lw=0)   # Schotterbett
    cone = Image.new("RGBA", scene.img.size, (0, 0, 0, 0))                 # Lichtkegel der Stirnlampe
    ImageDraw.Draw(cone).polygon(scene.P([(vx - 30, vy - 6), (vx + 30, vy - 6), (420, 440), (20, 440)]), fill=(255, 232, 160, 84))
    from PIL import ImageFilter
    cone = cone.filter(ImageFilter.GaussianBlur(10 * S))
    scene.img.alpha_composite(cone)
    scene.d = ImageDraw.Draw(scene.img)
    for k in range(9):                                                     # Schwellen, nach vorn groesser
        t = (k / 8) ** 1.8
        y = vy + 8 + t * 186
        hw = 8 + t * 150
        scene.rrect(vx - hw, y - 2 - t * 7, vx + hw, y + 2 + t * 7, 2, (88, 62, 42, 255), lw=2)
    for sx in (-1, 1):                                                     # Schienen
        scene.poly([(vx + sx * 3, vy), (vx + sx * 5, vy), (vx + sx * 132, 440), (vx + sx * 112, 440)], (196, 200, 210, 255), lw=2)
    m, md = c.mask()
    md.ellipse([12 * S, 12 * S, 428 * S, 428 * S], fill=255)
    c.ell(220, 220, 212, 212, (14, 18, 46, 255), lw=8)
    c.img.paste(scene.img, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    c.vignette(0.3, 8, 8, 432, 432, power=3)
    c.ell(220, 220, 212, 212, None, lw=8)
    c.ell(220, 220, 204, 204, None, lw=2, outline=BRASS_D)
    c.save("task_train_headlamp_view.png")


def card(c):
    c.rrect(6, 10, 104, 108, 16, (0, 0, 0, 90), lw=0)
    c.rrect(6, 6, 104, 104, 16, (240, 232, 206, 255), lw=5, sh=(0.06, 0.12))
    c.rrect(14, 14, 96, 96, 10, None, lw=2, outline=(206, 190, 150, 255))


def icons():
    """Fuenf Zielsymbole des Telegramms (110 x 110, Karte wie task_icon_dino.png)."""
    c = C(110, 110); card(c)                                               # Bergdorf
    c.poly([(18, 84), (48, 28), (66, 58), (76, 44), (94, 84)], (150, 150, 162, 255), lw=4, sh=(0.1, 0.25))
    c.poly([(38, 46), (48, 28), (58, 46), (52, 42), (48, 50), (43, 42)], (250, 250, 250, 255), lw=0)
    c.rrect(44, 68, 68, 88, 2, (214, 170, 110, 255), lw=3)
    c.poly([(40, 70), (56, 56), (72, 70)], WINE, lw=3)
    c.rrect(53, 76, 59, 88, 1, INK, lw=0)
    c.save("task_train_icon_mountain.png")
    c = C(110, 110); card(c)                                               # Stadt
    for x0, x1, y0, col in ((22, 40, 46, (120, 140, 176, 255)), (42, 62, 24, (90, 110, 150, 255)), (64, 86, 40, (140, 158, 190, 255))):
        c.rrect(x0, y0, x1, 90, 2, col, lw=4, shx=(0.1, 0.2))
        for y in range(y0 + 8, 84, 12):
            for x in range(x0 + 5, x1 - 4, 8):
                c.rrect(x, y, x + 3, y + 5, 0, (255, 232, 150, 255), lw=0)
    c.line([(52, 24), (52, 14)], INK, 4)
    c.line([(16, 90), (94, 90)], INK, 4)
    c.save("task_train_icon_city.png")
    c = C(110, 110); card(c)                                               # Hafen: Anker
    a = (70, 96, 130, 255)
    c.ell(55, 28, 9, 9, None, lw=7); c.ell(55, 28, 9, 9, None, lw=3, outline=a)
    c.line([(55, 36), (55, 86)], INK, 11); c.line([(55, 36), (55, 86)], a, 6)
    c.line([(38, 48), (72, 48)], INK, 10); c.line([(39, 48), (71, 48)], a, 5)
    c.arc([27, 44, 83, 90], 20, 160, INK, 11); c.arc([27, 44, 83, 90], 22, 158, a, 6)
    c.poly([(22, 66), (34, 64), (30, 78)], a, lw=3); c.poly([(88, 66), (76, 64), (80, 78)], a, lw=3)
    c.save("task_train_icon_harbor.png")
    c = C(110, 110); card(c)                                               # See: Segelboot
    c.rrect(18, 70, 92, 92, 6, (120, 176, 214, 255), lw=3)
    c.line([(26, 80), (40, 77), (54, 80), (68, 77), (84, 80)], (190, 222, 240, 255), 3)
    c.poly([(30, 62), (82, 62), (72, 76), (40, 76)], (150, 92, 52, 255), lw=4, sh=(0.1, 0.25))
    c.line([(54, 62), (54, 20)], INK, 4)
    c.poly([(58, 22), (82, 56), (58, 56)], (250, 246, 236, 255), lw=4)
    c.poly([(50, 30), (50, 56), (32, 56)], WINE, lw=4)
    c.save("task_train_icon_lake.png")
    c = C(110, 110); card(c)                                               # Bergwerk: Lore mit Erz
    c.poly([(26, 46), (84, 46), (76, 76), (34, 76)], (96, 100, 112, 255), lw=4, sh=(0.15, 0.25))
    for x, y, col in ((40, 40, (236, 190, 70, 255)), (56, 34, (150, 150, 162, 255)), (70, 40, (236, 190, 70, 255)), (50, 44, (150, 150, 162, 255))):
        c.poly([(x - 9, y + 6), (x - 3, y - 7), (x + 8, y - 3), (x + 9, y + 6)], col, lw=3)
    c.poly([(26, 46), (84, 46), (82, 54), (28, 54)], (120, 124, 136, 255), lw=4)
    for x in (42, 68):
        c.ell(x, 82, 9, 9, (60, 58, 66, 255), lw=4); c.ell(x, 82, 3, 3, (170, 170, 180, 255), lw=0)
    c.line([(16, 93), (94, 93)], INK, 4)
    c.save("task_train_icon_mine.png")


def telegram():
    """Telegrammformular hochkant, zum Einschieben (120 x 200)."""
    c = C(120, 200)
    c.rrect(14, 12, 108, 194, 6, (0, 0, 0, 80), lw=0)
    c.rrect(12, 8, 106, 190, 6, PAPER_L, lw=5, sh=(0.0, 0.08))
    c.rrect(12, 8, 106, 40, 6, WINE, lw=5)
    c.rrect(15, 30, 103, 40, 0, WINE, lw=0)
    c.line([(12, 40), (106, 40)], INK, 4)
    for x in (30, 44, 58):                                                 # Blitz-Signet im Kopf
        c.ell(x, 24, 3, 3, PAPER_L, lw=0)
    c.line([(70, 24), (92, 24)], PAPER_L, 5)
    for i, y in enumerate((60, 80, 100, 120, 140)):                        # Zeilen aus aufgeklebten Streifen
        w = (70, 58, 74, 46, 62)[i]
        c.rrect(22, y - 6, 22 + w, y + 6, 2, (250, 248, 238, 255), lw=2, outline=PAPER_D)
        for x in range(28, 16 + w, 9):
            c.rrect(x, y - 2, x + 5, y + 2, 0, (70, 66, 72, 255), lw=0)
    c.ell(82, 166, 15, 15, None, lw=4, outline=(170, 50, 56, 255))        # Stempel
    c.ell(82, 166, 9, 9, None, lw=2, outline=(170, 50, 56, 255))
    c.line([(22, 166), (56, 166)], PAPER_D, 3)
    c.save("task_train_telegram.png")


def trackbg():
    """Gleis durch naechtlichen Wald quer durchs Bild (720 x 520); Tiere laufen bei y 240..450 ueber die Schienen."""
    c = C(720, 520)
    frame_wood(c, (48, 36, 30, 255))
    sky = gradient(c, (18, 26, 52), (40, 70, 60))
    mk = Image.new("L", c.img.size, 0)
    ImageDraw.Draw(mk).rounded_rectangle([26 * S, 26 * S, 694 * S, 494 * S], 14 * S, fill=255)
    c.img.paste(sky, (0, 0), mk)
    c.d = ImageDraw.Draw(c.img)
    rnd = random.Random(4)
    for _ in range(50):
        c.ell(rnd.uniform(40, 680), rnd.uniform(36, 150), 1.5, 1.5, (255, 250, 230, 220), lw=0)
    c.glow(120, 90, 60, 60, (255, 244, 200, 90), 20)
    c.ell(120, 90, 28, 28, (250, 244, 214, 255), lw=0)
    for mx, my, mr in ((110, 82, 6), (128, 98, 4)):
        c.ell(mx, my, mr, mr, (222, 214, 184, 255), lw=0)
    for i, (y0, col) in enumerate(((150, (24, 48, 40, 255)), (200, (30, 62, 44, 255)))):
        for x in range(30, 700, 24):
            fir(c, x, y0 + 40, rnd.uniform(60, 120) + i * 30, col)
    c.rrect(30, 250, 690, 490, 6, (52, 90, 54, 255), lw=0)                # Wiese
    m, md = c.mask()
    md.rectangle([30 * S, 250 * S, 690 * S, 490 * S], fill=255)
    c.mottle(0.1, 12, seed=17, mask=m)
    c.shade(m, 0.08, 0.25)
    c.poly([(30, 318), (690, 318), (690, 420), (30, 420)], (92, 86, 84, 255), lw=0)           # Schotterbett
    m2, md2 = c.mask()
    md2.rectangle([30 * S, 318 * S, 690 * S, 420 * S], fill=255)
    c.mottle(0.14, 5, seed=23, mask=m2)
    c.line([(30, 318), (690, 318)], (60, 56, 56, 255), 3)
    c.line([(30, 420), (690, 420)], (60, 56, 56, 255), 3)
    for x in range(44, 690, 44):                                           # Schwellen
        c.rrect(x - 9, 328, x + 9, 410, 2, (104, 72, 46, 255), lw=3, shx=(0.1, 0.2))
    for y in (346, 392):                                                   # Schienen
        c.rrect(30, y - 5, 690, y + 5, 0, (70, 72, 82, 255), lw=0)
        c.line([(30, y - 5), (690, y - 5)], INK, 3)
        c.line([(30, y + 5), (690, y + 5)], INK, 3)
        c.line([(30, y - 1), (690, y - 1)], (190, 196, 208, 255), 2)
    for _ in range(60):                                                    # Grasbueschel
        x, y = rnd.uniform(40, 680), rnd.choice((rnd.uniform(262, 310), rnd.uniform(430, 482)))
        for dx in (-5, 0, 5):
            c.line([(x, y), (x + dx, y - 10 - rnd.uniform(0, 6))], (78, 128, 72, 255), 2)
    px = 620                                                               # Signalmast mit roter Laterne
    c.rrect(px - 4, 190, px + 4, 318, 2, (58, 54, 60, 255), lw=3)
    c.rrect(px - 16, 176, px + 16, 214, 5, (44, 42, 48, 255), lw=4)
    c.glow(px, 195, 26, 26, (255, 90, 70, 90), 10)
    c.ell(px, 195, 8, 8, (240, 80, 64, 255), lw=3)
    c.line([(30, 250), (690, 250)], (74, 120, 70, 255), 4)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    c.vignette(0.35, 26, 26, 694, 494)
    c.save("task_train_trackbg.png")


def crossarm():
    """Quertraeger eines Telegrafenmasts mit Isolatoren, von vorn (280 x 280); dreht um die Mitte wie task_dish.png."""
    c = C(280, 280)
    wood, wood_d = (150, 104, 62, 255), (108, 72, 40, 255)
    c.rrect(128, 96, 152, 268, 5, wood_d, lw=6, shx=(0.2, 0.25))          # Maststueck unter dem Traeger
    for x0, x1 in ((140, 62), (140, 218)):                                 # Streben
        c.capsule((x0, 200), (x1, 132), 9, (84, 88, 98, 255), lw=4)
    c.rrect(16, 112, 264, 142, 7, wood, lw=6, sh=(0.2, 0.25))             # Quertraeger
    for x in (60, 110, 170, 220):
        c.line([(x - 12, 118), (x + 12, 118)], wood_d, 2)
    for x in (40, 96, 184, 240):                                           # Isolatoren aus Porzellan
        c.rrect(x - 4, 92, x + 4, 114, 2, (84, 88, 98, 255), lw=3)
        c.rrect(x - 15, 62, x + 15, 96, 9, (236, 240, 244, 255), lw=5, sh=(0.1, 0.22))
        c.rrect(x - 18, 74, x + 18, 82, 3, (206, 214, 224, 255), lw=4)
        c.ell(x, 58, 9, 7, (236, 240, 244, 255), lw=4)
        c.glint(x - 6, 68, 3, 6, 150)
    c.rrect(120, 104, 160, 150, 6, BRASS, lw=5, sh=(0.25, 0.2))           # Messingschelle in der Mitte
    c.screw(140, 127, 8, BRASS_L)
    c.save("task_train_crossarm.png")


def main():
    G.OUT = OUT
    railmap()
    hood()
    headlamp_view()
    icons()
    telegram()
    trackbg()
    crossarm()


if __name__ == "__main__":
    main()
