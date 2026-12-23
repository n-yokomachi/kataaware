# -*- coding: utf-8 -*-
"""村の野の草・つた・木の葉のアトラス（VillageMeadow.png）と、芝の地（VillageTurf.png）を描く。

花壇の花（VillageFlora.png、make-garden.py）と分けて、道ばたと畑の縁に生える草、壁と塀を覆うつた、
木の枝先の葉、生け垣の刈り残しの葉を一枚にまとめる。8 月のスコットランド低地の野に合わせ、
伸びて穂の出た草・ヤナギラン・アザミ・シモツケソウ・ワラビ・ヒース・ヒナギク・ケシを入れる。

128 画素を一つの升にした 8×10 升を 1024×2048 に置く（下の 6 段は空き）。割り付けを変えたら BuildVillageWild.cs の WildCells も直す。

    python tools/make-meadow.py
"""

import importlib.util
import math
import os
import random

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))


def _garden():
    spec = importlib.util.spec_from_file_location('make_garden', os.path.join(HERE, 'make-garden.py'))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


G = _garden()
Brush, jitter, mix = G.Brush, G.jitter, G.mix
UNIT = 128

DARK = (38, 56, 28)
MID = (74, 100, 44)
LIGHT = (116, 142, 62)
STRAW = (186, 166, 104)
STRAW_DARK = (134, 122, 70)


def blade(b, rng, x, y, high, lean, width, col, tip=None):
    """根から先へ細くなり、先で垂れる葉を一枚"""
    n = 7
    pts = []
    for i in range(n + 1):
        t = i / n
        pts.append((x + lean * t * t, y - high * (t - 0.18 * abs(lean) / max(high, 1) * t * t)))
    for i in range(n):
        t = i / n
        w = max(2, int(round(width * (1 - t * 0.65))))
        b.line([pts[i], pts[i + 1]], mix(mix(DARK, col, 0.35), tip or col, t), w)
    return pts[-1]


def grass(b, rng, x0, x1, y, high, count, green, straw, seeds):
    """草むら。奥の暗い葉から手前の明るい葉へ。seeds の割合だけ穂を付ける"""
    for i in range(count):
        t = i / max(1, count - 1)
        x = rng.uniform(x0, x1)
        edge = 1 - 0.45 * abs(2 * (x - x0) / (x1 - x0) - 1) ** 2
        h = high * edge * rng.uniform(0.55, 1.0)
        base = mix(green, straw, rng.random() ** 2)
        col = jitter(mix(mix(DARK, base, 0.55), base, t), rng, 10)
        tip = mix(col, (214, 206, 142), 0.35 * t)
        at = blade(b, rng, x, y, h, rng.uniform(-0.32, 0.32) * high, rng.choice([3, 3, 4, 5]), col, tip)
        if rng.random() < seeds:
            c = jitter(STRAW, rng, 16)
            for k in range(6):
                b.ell(at[0] + rng.uniform(-3, 3), at[1] - 7 + k * 4, 2.6, 3.4, c)


def stems(b, rng, x0, x1, y, high, n, col, spread=10):
    tops = []
    for i in range(n):
        x = x0 + (x1 - x0) * (i + 0.5) / n + rng.uniform(-6, 6)
        h = high * rng.uniform(0.72, 1.0)
        tx = x + rng.uniform(-spread, spread)
        b.line([(x, y), ((x + tx) / 2 + rng.uniform(-3, 3), y - h * 0.5), (tx, y - h)], jitter(col, rng, 10), 3)
        tops.append((tx, y - h, x))
    return tops


def cell_grass_tall(rng):
    b = Brush(256, 256)
    grass(b, rng, 24, 232, 255, 236, 150, (92, 118, 50), STRAW_DARK, 0.34)
    grass(b, rng, 14, 242, 255, 120, 90, (84, 116, 46), (120, 124, 60), 0)
    return b.done()


def cell_grass_tuft(rng):
    b = Brush(256, 128)
    grass(b, rng, 14, 242, 127, 112, 150, (96, 128, 52), (142, 142, 76), 0.05)
    return b.done()


def cell_grass_seed(rng):
    b = Brush(256, 128)
    grass(b, rng, 14, 242, 127, 118, 130, (142, 138, 74), STRAW, 0.4)
    return b.done()


def cell_parsley(rng):
    b = Brush(128, 256)
    G.foliage(b, rng, 14, 114, 176, 254, 60, 10)
    for tx, ty, x in stems(b, rng, 18, 110, 250, 226, 8, (96, 116, 58)):
        for k in range(9):
            a = math.pi * (0.08 + 0.84 * k / 8)
            px, py = tx - math.cos(a) * 13, ty + 9 - math.sin(a) * 8
            b.line([(tx, ty + 15), (px, py)], (112, 128, 70), 2)
            c = jitter(mix((236, 232, 210), (198, 184, 140), rng.random() * 0.6), rng, 8)
            b.ell(px, py, 3.8, 3.0, c)
    return b.done()


def cell_willowherb(rng):
    b = Brush(128, 256)
    G.foliage(b, rng, 14, 114, 190, 254, 50, 10)
    for tx, ty, x in stems(b, rng, 18, 110, 252, 236, 6, (120, 74, 62), 7):
        for k in range(22):
            t = k / 21
            y = ty + t * 110
            w = 3 + 9 * t
            c = mix((156, 62, 118), (212, 124, 172), rng.random())
            for s in (-1, 1):
                b.ell(tx + (x - tx) * t * 0.45 + s * rng.uniform(w * 0.3, w), y + rng.uniform(-2, 2), 4.2, 3.4, jitter(c, rng, 14))
        for k in range(12):
            y = ty + 118 + k * 8
            b.leaf(tx + (x - tx) * 0.6, y, 24, rng.choice([-1, 1]) * rng.uniform(62, 100), 3.4, jitter(MID, rng, 12))
    return b.done()


def cell_thistle(rng):
    b = Brush(128, 256)
    for tx, ty, x in stems(b, rng, 26, 102, 254, 220, 4, (102, 118, 84), 12):
        for k in range(10):
            y = 250 - k * 17
            for s in (-1, 1):
                ln = 34 * (1 - k / 14)
                col = jitter((104, 124, 92), rng, 10)
                b.leaf(x + (tx - x) * k / 14, y, ln, s * rng.uniform(48, 78), 5, col)
                b.leaf(x + (tx - x) * k / 14 + s * ln * 0.5, y - ln * 0.2, 9, s * 10, 3, col)
        b.ell(tx, ty + 7, 9, 9, (92, 112, 74))
        for k in range(15):
            b.line([(tx, ty + 5), (tx + (k - 7) * 1.7, ty - 11 - rng.uniform(0, 5))], jitter((158, 82, 168), rng, 22), 3)
    return b.done()


def cell_meadowsweet(rng):
    b = Brush(128, 256)
    G.foliage(b, rng, 10, 118, 150, 254, 90, 11, (40, 62, 32), (92, 118, 58))
    for tx, ty, x in stems(b, rng, 20, 108, 250, 214, 6, (126, 88, 66), 10):
        for k in range(30):
            a = rng.uniform(0, math.tau)
            r = rng.random() ** 0.6
            c = jitter(mix((214, 200, 158), (250, 244, 218), rng.random()), rng, 8)
            b.ell(tx + math.cos(a) * r * 14, ty + 8 + math.sin(a) * r * 15, 3.6, 3.2, c)
    return b.done()


def low_flowers(rng, paint, high=92, n=24, under=(98, 126, 54)):
    b = Brush(256, 128)
    grass(b, rng, 14, 242, 127, 76, 120, under, (128, 134, 70), 0)
    for _ in range(n):
        x = rng.uniform(24, 232)
        edge = 1 - 0.4 * abs(2 * (x - 14) / 228 - 1) ** 2
        y = 127 - high * edge * rng.uniform(0.6, 1.0)
        b.line([(x + rng.uniform(-6, 6), 122), (x, y)], (88, 112, 50), 2)
        paint(b, x, y)
    return b.done()


def cell_daisies(rng):
    def one(b, x, y):
        for k in range(9):
            a = math.tau * k / 9
            b.ell(x + math.cos(a) * 5.4, y + math.sin(a) * 4.4, 3.2, 2.8, (244, 242, 232))
        b.ell(x, y, 3.8, 3.2, (226, 176, 44))
    return low_flowers(rng, one, 100, 26)


def cell_buttercups(rng):
    def one(b, x, y):
        c = jitter((236, 200, 46), rng, 14)
        b.ell(x, y, 6, 4.8, c)
        b.ell(x - 1, y - 1, 3, 2.4, (252, 230, 110))
    return low_flowers(rng, one, 104, 30)


def cell_poppies(rng):
    def one(b, x, y):
        c = jitter((206, 44, 30), rng, 18)
        b.ell(x - 4, y, 7.5, 6.6, c)
        b.ell(x + 4, y + 1, 7.5, 6.6, mix(c, (240, 92, 60), 0.35))
        b.ell(x, y + 1, 2.8, 2.6, (34, 20, 26))
    return low_flowers(rng, one, 108, 17, (112, 128, 66))


def cell_harebells(rng):
    def one(b, x, y):
        c = jitter((124, 134, 214), rng, 16)
        b.poly([(x - 6, y + 8), (x - 4, y - 2), (x, y - 5), (x + 4, y - 2), (x + 6, y + 8), (x, y + 5)], c)
    return low_flowers(rng, one, 104, 26)


def cell_bracken(rng):
    b = Brush(256, 128)
    for i in range(15):
        t = i / 14
        x = 128 + rng.uniform(-76, 76)
        ang = (x - 128) / 76 * 62 + rng.uniform(-12, 12)
        ln = rng.uniform(78, 116)
        a = math.radians(ang)
        rust = rng.random() < 0.22
        col = mix((62, 92, 36), (124, 154, 62), t) if not rust else (164, 116, 54)
        px = py = 0
        for k in range(17):
            s = k / 16
            px = x + math.sin(a) * ln * s
            py = 126 - math.cos(a) * ln * s + 16 * s * s * abs(math.sin(a))
            w = 25 * math.sin(math.pi * min(1, 0.22 + s * 0.8)) * (1 - s * 0.4)
            for q in (-1, 1):
                b.leaf(px, py, w, ang + q * 74, 3.2, jitter(col, rng, 9))
    return b.done()


def cell_nettle(rng):
    b = Brush(128, 128)
    for tx, ty, x in stems(b, rng, 16, 112, 127, 116, 7, (78, 98, 46), 5):
        for k in range(8):
            y = ty + 3 + k * 14
            ln = 11 + k * 1.7
            for s in (-1, 1):
                b.leaf(tx + (x - tx) * k / 8, y, ln, s * rng.uniform(84, 112), 5, jitter(mix(LIGHT, DARK, k / 9), rng, 10))
    return b.done()


def cell_dock(rng):
    b = Brush(128, 128)
    for i in range(18):
        b.leaf(64 + rng.uniform(-14, 14), 126, rng.uniform(46, 76), rng.uniform(-76, 76), 9, jitter(mix(DARK, (112, 134, 58), i / 17), rng, 10))
    for tx, ty, x in stems(b, rng, 44, 86, 126, 116, 3, (128, 72, 46), 6):
        for k in range(20):
            b.ell(tx + (x - tx) * k / 30 + rng.uniform(-4, 4), ty + k * 3.2, 3.4, 3, jitter((148, 78, 48), rng, 16))
    return b.done()


def cell_heather(rng):
    b = Brush(256, 128)
    for i in range(240):
        t = i / 239
        x = rng.uniform(12, 244)
        top = 1 - abs(2 * (x - 12) / 232 - 1) ** 2.4
        y = 127 - rng.random() * 24
        h = (34 + 70 * top) * rng.uniform(0.6, 1)
        tx = x + (x - 128) * 0.16 + rng.uniform(-8, 8)
        b.line([(x, y), (tx, y - h * 0.8)], mix((44, 50, 30), (86, 92, 52), t), 3)
        c = jitter(mix((118, 54, 110), (196, 122, 176), rng.random() * 0.4 + 0.6 * t), rng, 12)
        for k in range(5):
            b.ell(tx + rng.uniform(-2, 2), y - h * 0.8 + k * 5, 3.2, 3.2, c)
    return b.done()


def cell_clover(rng):
    b = Brush(256, 128)
    for i in range(300):
        x = rng.uniform(8, 248)
        y = 127 - rng.random() * 50 * (1 - 0.5 * abs(2 * x / 256 - 1))
        c = jitter(mix((56, 86, 36), (118, 148, 66), 1 - (y - 70) / 57), rng, 10)
        for k in range(3):
            a = math.tau * k / 3 + 0.5
            b.ell(x + math.cos(a) * 3, y + math.sin(a) * 2.6, 3.4, 3, c)
    for _ in range(22):
        x = rng.uniform(24, 232)
        b.ell(x, 127 - rng.uniform(30, 62), 5, 5, jitter((206, 150, 186), rng, 16))
    return b.done()


def leaves(b, rng, inside, n, size, dark, light, w=256, h=256, tilt=(100, 260)):
    pts = []
    while len(pts) < n:
        x, y = rng.uniform(0, w), rng.uniform(0, h)
        if inside(x, y):
            pts.append((x, y))
    # 塊の下と奥を暗く、上と手前を明るく
    for i, (x, y) in enumerate(pts):
        t = i / n
        c = mix(dark, light, 0.62 * t + 0.38 * (1 - y / h) * t)
        b.leaf(x, y, size * rng.uniform(0.75, 1.2), rng.uniform(*tilt), size * 0.34, jitter(c, rng, 10))


def cell_ivy(rng):
    b = Brush(256, 256)
    edge = [rng.uniform(0.72, 1.0) for _ in range(12)]

    def inside(x, y):
        i = x / 256 * 11
        k = int(i)
        top = edge[k] + (edge[k + 1] - edge[k]) * (i - k)
        side = min(x, 256 - x) / 26
        return (256 - y) / 256 < top and side > rng.random() * 0.9
    leaves(b, rng, inside, 1500, 15, (26, 44, 24), (102, 132, 60))
    return b.done()


def blob_test(rng, seed_blobs):
    def inside(x, y):
        return any((x - cx) ** 2 / rx ** 2 + (y - cy) ** 2 / ry ** 2 < 1 for cx, cy, rx, ry in seed_blobs)
    return inside


def cell_spray(rng, dark, light, size, berries=None, n=620):
    """枝先の葉の塊。樹冠の面に貼るので、輪郭を崩して隙間を残す"""
    b = Brush(256, 256)
    blobs = [(128, 128, 78, 66)]
    for k in range(9):
        a = math.tau * k / 9 + rng.uniform(-0.2, 0.2)
        blobs.append((128 + math.cos(a) * 78, 128 + math.sin(a) * 74, rng.uniform(24, 40), rng.uniform(20, 34)))
    for cx, cy, rx, ry in blobs[1:]:
        b.line([(128, 140), (cx, cy)], (70, 56, 42), 3)
    leaves(b, rng, blob_test(rng, blobs), n, size, dark, light)
    if berries:
        for _ in range(10):
            cx, cy, rx, ry = rng.choice(blobs)
            x, y = cx + rng.uniform(-rx, rx) * 0.7, cy + rng.uniform(-ry, ry) * 0.7
            for k in range(8):
                b.ell(x + rng.uniform(-7, 7), y + rng.uniform(-5, 5), 3.4, 3.4, jitter(berries, rng, 18))
    return b.done()


def cell_fringe(rng, dark, light, size, flower=None):
    """生け垣の頭の刈り残し。下は詰め、上は伸びた枝先を疎らに"""
    b = Brush(256, 128)
    for i in range(46):
        x = rng.uniform(4, 252)
        h = rng.uniform(40, 112) * (0.6 + 0.4 * math.sin(x * 0.05 + 1.3) ** 2)
        tx = x + rng.uniform(-12, 12)
        b.line([(x, 127), (tx, 127 - h)], mix(dark, (84, 66, 44), 0.5), 2)
        m = int(h / 5)
        for k in range(m):
            t = k / m
            b.leaf(x + (tx - x) * t, 127 - h * t, size * rng.uniform(0.7, 1.1), rng.choice([-1, 1]) * rng.uniform(18, 84), size * 0.33,
                   jitter(mix(dark, light, 0.25 + 0.7 * t), rng, 10))
    leaves(b, rng, lambda x, y: y > 84 + 14 * math.sin(x * 0.09), 330, size, dark, light, 256, 128)
    if flower:
        for _ in range(24):
            x, y = rng.uniform(10, 246), rng.uniform(34, 118)
            for k in range(4):
                b.ell(x + rng.uniform(-4, 4), y + rng.uniform(-3, 3), 3.4, 3, jitter(flower, rng, 10))
    return b.done()


def cell_bramble(rng):
    b = Brush(256, 128)
    for i in range(16):
        x = rng.uniform(10, 246)
        s = rng.choice([-1, 1])
        r = rng.uniform(40, 84)
        pts = [(x + s * r * t, 127 - math.sin(t * math.pi * 0.82) * rng.uniform(86, 92) * r / 84) for t in [k / 9 for k in range(10)]]
        b.line(pts, (112, 60, 54), 3)
        for p in pts[1:]:
            for k in range(3):
                b.leaf(p[0], p[1], 15, rng.uniform(0, 360), 5.4, jitter(mix(DARK, LIGHT, rng.random()), rng, 10))
            if rng.random() < 0.4:
                b.ell(p[0], p[1] + 5, 4.6, 5, jitter(rng.choice([(38, 24, 44), (150, 40, 52)]), rng, 8))
    leaves(b, rng, lambda x, y: y > 78 + 20 * math.sin(x * 0.05), 300, 14, DARK, LIGHT, 256, 128)
    return b.done()


def cell_rush(rng):
    b = Brush(128, 128)
    for i in range(46):
        x = 64 + rng.uniform(-22, 22)
        c = jitter(mix((58, 82, 50), (112, 136, 76), i / 45), rng, 8)
        tx, ty = x + (x - 64) * 1.5 + rng.uniform(-6, 6), 126 - rng.uniform(80, 122)
        b.line([(x, 127), (tx, ty)], c, 3)
        if rng.random() < 0.3:
            b.ell(tx, ty + 14, 4, 4.6, (118, 84, 48))
    return b.done()


def cell_fern(rng):
    b = Brush(128, 128)
    for i in range(11):
        ang = -78 + 156 * i / 10
        a = math.radians(ang)
        ln = rng.uniform(70, 100)
        col = mix((54, 84, 38), (120, 156, 66), rng.random())
        for k in range(14):
            s = k / 13
            x = 64 + math.sin(a) * ln * s
            y = 126 - math.cos(a) * ln * s + 22 * s * s * abs(math.sin(a))
            for q in (-1, 1):
                b.leaf(x, y, 15 * (1 - s * 0.75), ang + q * 68, 2.8, jitter(col, rng, 8))
    return b.done()


def cell_moss(rng):
    """石の頭と屋根の苔。横長の斑で、地の石が透ける"""
    b = Brush(256, 128)
    for _ in range(13):
        cx, cy = rng.uniform(34, 222), rng.uniform(26, 102)
        rx, ry = rng.uniform(16, 38), rng.uniform(8, 20)
        for k in range(70):
            a, r = rng.uniform(0, math.tau), rng.random() ** 0.5
            b.ell(cx + math.cos(a) * r * rx, cy + math.sin(a) * r * ry, 3.6, 3,
                  jitter(mix((74, 88, 40), (138, 148, 76), rng.random()), rng, 10))
    return b.done()


def cell_panel(rng, dark, light, size, flower=None):
    """生け垣の横の面に重ねる葉の塊。四方の縁を崩し、隣の札と重ねても継ぎ目が線にならないようにする"""
    b = Brush(256, 128)

    def inside(x, y):
        ex, ey = min(x, 256 - x) / 34, min(y, 128 - y) / 26
        return min(ex, ey) > rng.random() ** 1.3 * (0.7 + 0.5 * math.sin(x * 0.11 + y * 0.07))
    pts = []
    while len(pts) < 760:
        x, y = rng.uniform(0, 256), rng.uniform(0, 128)
        if inside(x, y):
            pts.append((x, y))
    for i, (x, y) in enumerate(pts):
        t = i / 760
        b.leaf(x, y, size * rng.uniform(0.75, 1.2), rng.uniform(40, 320), size * 0.36, jitter(mix(dark, light, t * rng.uniform(0.6, 1.0)), rng, 8))
    if flower:
        for _ in range(9):
            x, y = rng.uniform(30, 226), rng.uniform(24, 104)
            for k in range(5):
                b.ell(x + rng.uniform(-4, 4), y + rng.uniform(-3, 3), 2.8, 2.5, jitter(flower, rng, 10))
    return b.done()


CELLS = [
    ('GrassTall', 0, 0, cell_grass_tall), ('GrassTuft', 2, 0, cell_grass_tuft), ('GrassSeed', 2, 1, cell_grass_seed),
    ('Parsley', 4, 0, cell_parsley), ('Willowherb', 5, 0, cell_willowherb), ('Thistle', 6, 0, cell_thistle), ('Meadowsweet', 7, 0, cell_meadowsweet),
    ('Daisies', 0, 2, cell_daisies), ('Buttercups', 2, 2, cell_buttercups), ('Poppies', 4, 2, cell_poppies), ('Harebells', 6, 2, cell_harebells),
    ('Bracken', 0, 3, cell_bracken), ('Nettle', 2, 3, cell_nettle), ('Dock', 3, 3, cell_dock), ('Heather', 4, 3, cell_heather), ('Clover', 6, 3, cell_clover),
    ('IvySheet', 0, 4, cell_ivy),
    ('OakSpray', 2, 4, lambda r: cell_spray(r, (36, 54, 24), (122, 140, 58), 17)),
    ('RowanSpray', 4, 4, lambda r: cell_spray(r, (44, 66, 30), (132, 158, 72), 14, (206, 66, 30))),
    ('BirchSpray', 6, 4, lambda r: cell_spray(r, (62, 84, 36), (164, 178, 88), 10, None, 760)),
    ('YewFringe', 0, 6, lambda r: cell_fringe(r, (20, 36, 28), (70, 100, 62), 11)),
    ('ThornFringe', 2, 6, lambda r: cell_fringe(r, (34, 52, 24), (114, 138, 60), 12)),
    ('BeechFringe', 4, 6, lambda r: cell_fringe(r, (52, 64, 28), (150, 158, 74), 14)),
    ('PrivetFringe', 6, 6, lambda r: cell_fringe(r, (40, 62, 30), (132, 160, 84), 11, (240, 236, 220))),
    ('Bramble', 0, 7, cell_bramble), ('Fern', 2, 7, cell_fern), ('Rush', 3, 7, cell_rush), ('Moss', 4, 7, cell_moss),
    ('YewSpray', 0, 8, lambda r: cell_spray(r, (26, 44, 32), (74, 104, 62), 11, None, 900)),
    ('YewPanel', 2, 8, lambda r: cell_panel(r, (28, 46, 34), (72, 100, 62), 10)),
    ('ThornPanel', 4, 8, lambda r: cell_panel(r, (36, 54, 28), (104, 130, 58), 11)),
    ('BeechPanel', 6, 8, lambda r: cell_panel(r, (50, 66, 28), (128, 140, 62), 13)),
    ('PrivetPanel', 2, 9, lambda r: cell_panel(r, (38, 60, 30), (110, 140, 72), 10, (232, 228, 212))),
]


def turf():
    """路肩・庭・放牧地の芝。繰り返しても継ぎ目が出ないよう畳んで描く。均した色は前の一色の芝（sRGB 69, 87, 38）に揃える"""
    size = (256, 256)
    rng = random.Random(4201)
    im = Image.new('RGB', size, (64, 80, 36))
    w = G.D.Wrap(im)
    for _ in range(70):
        x, y, r = rng.uniform(0, 256), rng.uniform(0, 256), rng.uniform(14, 34)
        w.ellipse([x - r, y - r * 0.8, x + r, y + r * 0.8], fill=jitter(mix((56, 74, 32), (86, 96, 46), rng.random()), rng, 4))
    for _ in range(5200):
        x, y = rng.uniform(0, 256), rng.uniform(0, 256)
        c = jitter(mix((44, 60, 26), (102, 118, 54), rng.random()), rng, 8)
        w.line([(x, y), (x + rng.uniform(-3, 3), y - rng.uniform(4, 9))], fill=c, width=2)
    for _ in range(130):
        x, y = rng.uniform(0, 256), rng.uniform(0, 256)
        w.ellipse([x - 1.6, y - 1.4, x + 1.6, y + 1.4], fill=rng.choice([(150, 138, 84), (196, 192, 170), (176, 156, 60)]))
    path = os.path.join(G.OUT, 'VillageTurf.png')
    im.save(path)
    print(path)


def main():
    out = Image.new('RGBA', (1024, 2048), (70, 90, 44, 0))
    for i, (name, x, y, paint) in enumerate(CELLS):
        out.paste(paint(random.Random(4100 + i)), (x * UNIT, y * UNIT))
    path = os.path.join(G.OUT, 'VillageMeadow.png')
    out.save(path)
    print(path)
    turf()


if __name__ == '__main__':
    main()
