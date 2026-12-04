# Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_task_ui.py - gemeinsame Rueckmeldung aller eigenen Minispiele (AtlasMinigame): Titelschild, Schrittpunkte,
# Fortschrittsleiste, Erfolgsstempel. Stil wie gen_tasks.py (flache Toene, Glanz, dunkle Kontur).
#
# Kontrakt (im C#-Code fest): Schild 480 x 72 mit hellem Schriftfeld x 46..434, y 12..60 (dunkle Schrift);
# Punkte 28 x 28; Leiste 420 x 20 mit Fuellfenster x 6..414, y 6..14; Fuellung 100 x 8 (wird in x gestreckt);
# Stempel 240 x 240, Mitte = Bildmitte.
#
# Je Karte ein eigenes Schild (AtlasMapDef.TaskArt leitet "task_ui_plaque.png" um), der Rest ist fuer alle gleich.
#
#   python tools/gen_task_ui.py   ->  assets/task_ui_*.png

import math
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from gen_tasks import (C, S, INK, GOLD, CREAM, BRASS, BRASS_L, BRASS_D, STEEL, STEEL_L, STEEL_D, NAVY, NAVY_L, WOOD, WOOD_L,
                       WOOD_D, IRON, IRON_L, mix, dark, light)

PW, PH = 480, 72
FIELD = (46, 12, 434, 60)
OK_GREEN, OK_GREEN_L, OK_GREEN_D = (74, 190, 104, 255), (150, 236, 160, 255), (40, 122, 66, 255)


def _field(c, col, line=None):
    """Helles Schriftfeld: bei allen Karten hell genug fuer dunkle Schrift."""
    x0, y0, x1, y1 = FIELD
    c.rrect(x0, y0, x1, y1, 9, col, lw=4, sh=(0.1, 0.12))
    m, md = c.mask()
    md.rounded_rectangle([(x0 + 3) * S, (y0 + 3) * S, (x1 - 3) * S, (y1 - 3) * S], 7 * S, fill=255)
    c.mottle(0.035, 9, seed=11, mask=m)
    if line is not None:
        c.rrect(x0 + 6, y0 + 6, x1 - 6, y1 - 6, 5, None, lw=2, outline=line)
    c.glint(x0 + 60, y0 + 9, 46, 3, 70)


def plaque(name, frame, field, screw, line=None, grain=False, brushed=False, deco=None):
    c = C(PW, PH)
    c.rrect(5, 8, PW - 3, PH - 1, 16, (0, 0, 0, 70), lw=0)                  # weicher Schatten
    c.rrect(3, 3, PW - 3, PH - 5, 16, frame, lw=6, sh=(0.2, 0.26))
    m, md = c.mask()
    md.rounded_rectangle([6 * S, 6 * S, (PW - 6) * S, (PH - 8) * S], 13 * S, fill=255)
    if grain:
        c.grain(3, 3, PW - 3, PH - 5, 0.09, seed=4, freq=0.5, mask=m)
    if brushed:
        c.brushed(0.05, seed=6, mask=m)
    c.rrect(9, 9, PW - 9, PH - 11, 11, None, lw=2, outline=light(frame, 0.3))
    _field(c, field, line)
    for x in (25, PW - 25):
        c.screw(x, 35, 8, screw, rot=25 if x < 100 else 110)
    if deco:
        deco(c)
    c.save(name)


def bulbs(c):
    for x in range(64, PW - 50, 44):
        for y in (7, PH - 9):
            c.glow(x, y, 8, 8, (255, 214, 130, 110), 4)
            c.ell(x, y, 4, 4, (255, 234, 170, 255), lw=2)


def brass_corners(c):
    for x0, x1 in ((40, 58), (PW - 58, PW - 40)):
        c.line([(x0, 9), (x1, 9)], BRASS_L, 3)
        c.line([(x0, PH - 11), (x1, PH - 11)], BRASS_D, 3)


def iron_straps(c):
    for x in (52, PW - 52):
        c.rrect(x - 5, 2, x + 5, PH - 4, 3, IRON, lw=3, sh=(0.2, 0.25))
        c.rivet(x, 9, 3, IRON_L)
        c.rivet(x, PH - 12, 3, IRON_L)


def honey_drips(c):
    amber, amber_l = (232, 160, 40, 255), (255, 210, 110, 255)
    for x, d in ((78, 8), (118, 5), (PW - 96, 7), (PW - 140, 4)):
        c.capsule((x, PH - 12), (x, PH - 12 + d), 9, amber, lw=3)
        c.glint(x - 2, PH - 12 + d * 0.4, 1.6, 3, 150)
    for k in range(5):                                                   # Wabenkante oben
        cx = 70 + k * 85
        pts = [(cx + math.cos(math.radians(60 * i)) * 9, 9 + math.sin(math.radians(60 * i)) * 7) for i in range(6)]
        c.poly(pts, amber_l, lw=2)


def dots():
    for name, col, glow in (("task_ui_dot_off.png", (58, 62, 72, 255), None), ("task_ui_dot_on.png", OK_GREEN, (120, 255, 150, 130))):
        c = C(28, 28)
        if glow:
            c.glow(14, 14, 11, 11, glow, 3)
        c.ell(14, 14, 9, 9, col, lw=4, sh=(0.3, 0.3) if glow else (0.05, 0.3))
        if glow:
            c.glint(11, 10, 3.2, 2.2, 190, rot=30)
        c.save(name)


def bar():
    c = C(420, 20)
    c.rrect(1, 1, 419, 19, 9, (36, 38, 46, 255), lw=4, sh=(0.0, 0.0))
    c.rrect(6, 6, 414, 14, 4, (22, 23, 29, 255), lw=0)
    for x in range(6 + 51, 414, 51):                                      # Achtel-Teilstriche
        c.line([(x, 6), (x, 14)], (52, 56, 66, 255), 1)
    c.save("task_ui_bar.png")
    f = C(100, 8)
    f.d.rectangle([0, 0, 100 * S, 8 * S], fill=OK_GREEN)
    f.d.rectangle([0, 0, 100 * S, 3 * S], fill=OK_GREEN_L)
    f.d.rectangle([0, 6 * S, 100 * S, 8 * S], fill=OK_GREEN_D)
    f.save("task_ui_bar_fill.png")


def stamp():
    """Erfolgsstempel: Doppelring mit Haken, Stempelfarbe mit leicht unruhigem Auftrag, 10 Grad gedreht."""
    w = 240
    big = Image.new("RGBA", (w * S, w * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    cx = cy = w / 2 * S
    for r, lw in ((104, 9), (88, 4)):
        d.ellipse([cx - r * S, cy - r * S, cx + r * S, cy + r * S], outline=OK_GREEN, width=lw * S)
    for k in range(24):                                                   # Zackenkranz zwischen den Ringen
        a = math.radians(k * 15)
        x, y = cx + math.cos(a) * 96 * S, cy + math.sin(a) * 96 * S
        d.ellipse([x - 2.6 * S, y - 2.6 * S, x + 2.6 * S, y + 2.6 * S], fill=OK_GREEN)
    pts = [(74, 124), (106, 156), (170, 84)]
    d.line([(x * S, y * S) for x, y in pts], fill=OK_GREEN, width=26 * S, joint="curve")
    for x, y in pts:
        d.ellipse([(x - 13) * S, (y - 13) * S, (x + 13) * S, (y + 13) * S], fill=OK_GREEN)
    big = big.rotate(10, resample=Image.BICUBIC)
    arr = np.asarray(big).astype(np.float32)
    rnd = np.random.default_rng(31)                                       # Farbauftrag: fleckig, kleine Aussetzer
    small = rnd.random((w // 6 + 2, w // 6 + 2)).astype(np.float32)
    n = np.asarray(Image.fromarray((small * 255).astype(np.uint8)).resize(big.size, Image.BICUBIC), dtype=np.float32) / 255
    fine = rnd.random((w // 2 + 2, w // 2 + 2)).astype(np.float32)
    n2 = np.asarray(Image.fromarray((fine * 255).astype(np.uint8)).resize(big.size, Image.BICUBIC), dtype=np.float32) / 255
    arr[..., 3] *= np.clip(0.62 + n * 0.5, 0, 1) * np.where(n2 > 0.9, 0.35, 1.0)
    edge = Image.fromarray(arr[..., 3].astype(np.uint8)).filter(ImageFilter.GaussianBlur(S * 5))
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    shadow = Image.new("RGBA", big.size, (20, 60, 30, 0))
    shadow.putalpha(edge.point(lambda v: int(v * 0.35)))
    shadow.alpha_composite(out)
    c = C(w, w)
    c.img = shadow
    c.save("task_ui_stamp.png")


def main():
    random.seed(1)
    plaque("task_ui_plaque.png", STEEL, (226, 230, 236, 255), STEEL_L, brushed=True)
    plaque("task_ui_plaque_museum.png", NAVY, CREAM, BRASS_L, line=BRASS, deco=brass_corners)
    plaque("task_ui_plaque_wald.png", WOOD, (240, 228, 198, 255), IRON_L, grain=True, deco=iron_straps)
    plaque("task_ui_plaque_park.png", (146, 36, 44, 255), CREAM, GOLD, line=GOLD, deco=bulbs)
    plaque("task_ui_plaque_train.png", (118, 62, 38, 255), (246, 236, 208, 255), BRASS_L, line=BRASS, grain=True, deco=brass_corners)
    plaque("task_ui_plaque_hive.png", (176, 112, 30, 255), (255, 240, 200, 255), (255, 214, 120, 255), deco=honey_drips)
    dots()
    bar()
    stamp()


if __name__ == "__main__":
    main()
