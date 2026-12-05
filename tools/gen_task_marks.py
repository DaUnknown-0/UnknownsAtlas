# Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_task_marks.py - kleine Marken rund um die Tasks, fuer alle Karten gleich (je 64 x 64).
#
#   task_state_spark.png / _busy.png / _done.png   Zustand einer Welt-Konsole (AtlasConsoleState)
#   task_map_<art>.png                             Symbol je Task-Art auf der Uebersichtskarte (AtlasMapIcons)
#
# Stil wie gen_tasks.py: flache Toene, dunkle Kontur. Die Kartensymbole sind gelbe Plaketten wie die Markierung des
# Spiels, mit einem dunklen Zeichen, das auch in Kartengroesse (etwa 20 Pixel) lesbar bleibt.
#
#   python tools/gen_task_marks.py   ->  assets/task_state_*.png, assets/task_map_*.png

import math

from gen_tasks import C, INK

YELLOW, YELLOW_L, YELLOW_D = (255, 214, 60, 255), (255, 236, 140, 255), (214, 160, 30, 255)
GREEN, GREEN_L = (70, 190, 96, 255), (140, 226, 150, 255)
WHITE = (255, 255, 255, 255)
D = INK                                                               # Zeichenfarbe


def badge(col=YELLOW, hi=YELLOW_L):
    c = C(64, 64)
    c.ell(32, 34, 28, 28, (0, 0, 0, 90), lw=0)
    c.ell(32, 32, 28, 28, col, lw=5, sh=(0.18, 0.2))
    c.arc([10, 10, 54, 54], 200, 280, hi, 3)
    return c


def states():
    c = C(64, 64)                                                      # Glitzern: vierzackiger Stern mit Schein
    c.glow(32, 32, 20, 20, (255, 240, 170, 120), 6)
    pts = []
    for k in range(8):
        a = math.radians(45 * k - 90)
        r = 27 if k % 2 == 0 else 8
        pts.append((32 + math.cos(a) * r, 32 + math.sin(a) * r))
    c.poly(pts, (255, 248, 210, 255), lw=3, outline=(214, 160, 30, 255))
    c.ell(32, 32, 5, 5, WHITE, lw=0)
    c.save("task_state_spark.png")
    c = badge()                                                        # in Arbeit: drei Punkte
    for x in (19, 32, 45):
        c.ell(x, 32, 5, 5, D, lw=0)
    c.save("task_state_busy.png")
    c = badge(GREEN, GREEN_L)                                          # erledigt: Haken
    c.line([(18, 33), (28, 43), (46, 22)], D, 12)
    c.line([(18, 33), (28, 43), (46, 22)], WHITE, 7)
    c.save("task_state_done.png")


def wires(c):
    c.line([(12, 22), (52, 22)], D, 6)
    c.line([(12, 42), (22, 42), (30, 32), (42, 32), (52, 32)], D, 6)
    c.line([(12, 32), (20, 32), (30, 42), (52, 42)], D, 6)
    for y in (22, 32, 42):
        c.ell(12, y, 4, 4, D, lw=0)
        c.ell(52, y, 4, 4, D, lw=0)


def card(c):
    c.rrect(12, 19, 52, 45, 5, WHITE, lw=5)
    c.rrect(14, 25, 50, 31, 0, D, lw=0)
    c.line([(18, 38), (32, 38)], D, 3)


def dial(c):
    c.arc([13, 17, 51, 55], 180, 360, D, 7)
    c.line([(13, 37), (51, 37)], D, 5)
    c.line([(32, 36), (42, 22)], D, 5)
    c.ell(32, 36, 5, 5, D, lw=0)


def route(c):
    for x, y in ((16, 44), (22, 36), (30, 32), (38, 30)):
        c.ell(x, y, 3, 3, D, lw=0)
    c.ell(46, 22, 9, 9, D, lw=0)
    c.poly([(39, 26), (53, 26), (46, 40)], D, lw=0)
    c.ell(46, 22, 3.5, 3.5, YELLOW, lw=0)


def clean(c):
    c.line([(46, 14), (30, 32)], D, 6)
    c.poly([(22, 28), (36, 40), (26, 52), (12, 40)], D, lw=0)
    c.line([(18, 40), (24, 46)], YELLOW, 2)
    for x, y in ((48, 38), (44, 48)):
        c.line([(x - 4, y), (x + 4, y)], D, 3)
        c.line([(x, y - 4), (x, y + 4)], D, 3)


def power(c):
    c.poly([(36, 10), (18, 34), (30, 34), (26, 54), (46, 28), (34, 28)], D, lw=0)


def lamp(c):
    c.ell(32, 27, 14, 14, D, lw=0)
    c.ell(32, 27, 8, 8, YELLOW_L, lw=0)
    c.rrect(25, 40, 39, 46, 2, D, lw=0)
    c.rrect(27, 48, 37, 52, 2, D, lw=0)


def steer(c):
    c.ell(32, 32, 18, 18, None, lw=6, outline=D)
    for a in (90, 210, 330):
        c.line([(32, 32), (32 + math.cos(math.radians(a)) * 16, 32 + math.sin(math.radians(a)) * 16)], D, 5)
    c.ell(32, 32, 5, 5, D, lw=0)


def valve(c):
    for a in (0, 90, 180, 270):
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        c.line([(32, 32), (32 + ca * 17, 32 + sa * 17)], D, 6)
        c.ell(32 + ca * 18, 32 + sa * 18, 5.5, 5.5, D, lw=0)
    c.ell(32, 32, 8, 8, D, lw=0)
    c.ell(32, 32, 3.5, 3.5, YELLOW, lw=0)


def data(c):
    c.line([(23, 48), (23, 22)], D, 6)
    c.poly([(13, 26), (23, 12), (33, 26)], D, lw=0)
    c.line([(41, 16), (41, 42)], D, 6)
    c.poly([(31, 38), (41, 52), (51, 38)], D, lw=0)


def gear(c):
    for k in range(8):
        a = math.radians(45 * k)
        c.line([(32 + math.cos(a) * 12, 32 + math.sin(a) * 12), (32 + math.cos(a) * 21, 32 + math.sin(a) * 21)], D, 8)
    c.ell(32, 32, 15, 15, D, lw=0)
    c.ell(32, 32, 6, 6, YELLOW, lw=0)


def target(c):
    c.ell(32, 32, 15, 15, None, lw=5, outline=D)
    c.ell(32, 32, 4, 4, D, lw=0)
    for a in (0, 90, 180, 270):
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        c.line([(32 + ca * 10, 32 + sa * 10), (32 + ca * 22, 32 + sa * 22)], D, 5)


def bin_(c):
    c.rrect(18, 16, 46, 22, 2, D, lw=0)
    c.rrect(27, 11, 37, 17, 2, D, lw=0)
    c.poly([(20, 25), (44, 25), (41, 52), (23, 52)], D, lw=0)
    for x in (28, 36):
        c.line([(x, 30), (x, 47)], YELLOW, 3)


def fuel(c):
    c.poly([(32, 9), (46, 32), (18, 32)], D, lw=0)
    c.ell(32, 37, 15, 15, D, lw=0)
    c.arc([23, 28, 41, 46], 100, 170, YELLOW_L, 3)


def sample(c):
    c.rrect(25, 11, 39, 16, 2, D, lw=0)
    c.poly([(28, 15), (36, 15), (36, 26), (49, 50), (15, 50), (28, 26)], D, lw=0)
    c.poly([(26, 38), (38, 38), (43, 46), (21, 46)], YELLOW_L, lw=0)


def start(c):
    c.arc([15, 17, 49, 51], 300, 600, D, 7)
    c.line([(32, 10), (32, 30)], D, 7)


def scan(c):
    c.ell(32, 22, 8, 8, D, lw=0)
    c.poly([(18, 50), (20, 38), (26, 32), (38, 32), (44, 38), (46, 50)], D, lw=0)
    c.line([(10, 42), (54, 42)], YELLOW_L, 4)
    c.line([(10, 42), (54, 42)], D, 2)


def other(c):
    c.rrect(28, 12, 36, 38, 4, D, lw=0)
    c.ell(32, 47, 5, 5, D, lw=0)


def map_icons():
    for name, fn in (("wires", wires), ("card", card), ("dial", dial), ("route", route), ("clean", clean), ("power", power), ("lamp", lamp),
                     ("steer", steer), ("valve", valve), ("data", data), ("gear", gear), ("target", target), ("bin", bin_), ("fuel", fuel),
                     ("sample", sample), ("start", start), ("scan", scan), ("other", other)):
        c = badge()
        fn(c)
        c.save(f"task_map_{name}.png")


def main():
    states()
    map_icons()


if __name__ == "__main__":
    main()
