# -*- coding: utf-8 -*-
"""路地裏の小物のアトラス（AlleyClutter.png）と、店の中のアトラス（AlleyShops.png）を描く。

AlleyClutter は灯りを受ける物の絵で、128 画素の升を 8×8 に並べる。荷の箱、ごみ箱、露店の品、
前垂れの布、棚、貼り紙、吊るした束を入れる。
AlleyShops は自分で光る面の絵で、上の 2 段が店の奥の壁（256 画素の升を 4×2）、
3 段目が自動販売機と冷蔵の棚と横の壁（128×256）、その下が窓辺に飾る品、いちばん下が
場面 8 の市街の上の階の窓（どちらも 128 画素の升）。
文字は読ませない。線の並びで文字らしく見せる。

割り付けを変えたら BuildAlleyClutter.cs の Junk と Lit の表も直す。

    python tools/make-alley-clutter.py
"""

import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'unity', 'Assets', 'Textures')
U = 128


def mix(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def dim(c, k):
    return tuple(max(0, min(255, int(round(v * k)))) for v in c)


def jitter(rng, c, n):
    d = rng.uniform(-n, n)
    return tuple(max(0, min(255, int(v + d + rng.uniform(-n, n) * 0.3))) for v in c)


class Cell:
    """升ひとつ。0..w、0..h の座標で描いて、最後に汚れと縁の陰りを乗せる"""

    def __init__(self, w=U, h=U, base=(60, 60, 60), seed=0):
        self.w, self.h = w, h
        self.im = Image.new('RGB', (w, h), base)
        self.d = ImageDraw.Draw(self.im)
        self.rng = random.Random(seed)

    def rect(self, x, y, w, h, c):
        if w > 0 and h > 0:
            self.d.rectangle([x, y, x + w - 1, y + h - 1], fill=c)

    def block(self, x, y, w, h, c, lit=1.25, shade=0.6):
        """面取りの付いた四角。上と左が明るく、下と右が暗い"""
        self.rect(x, y, w, h, c)
        self.rect(x, y, w, 2, dim(c, lit))
        self.rect(x, y + h - 2, w, 2, dim(c, shade))
        self.rect(x + w - 2, y, 2, h, dim(c, (shade + 1) * 0.5))

    def ball(self, x, y, r, c, squash=1.0):
        self.d.ellipse([x - r, y - r * squash, x + r, y + r * squash], fill=dim(c, 0.55))
        self.d.ellipse([x - r * 0.88, y - r * squash * 0.95, x + r * 0.82, y + r * squash * 0.72], fill=c)
        self.d.ellipse([x - r * 0.5, y - r * squash * 0.7, x + r * 0.1, y - r * squash * 0.1], fill=dim(c, 1.3))

    def scribble(self, x, y, w, c, high=3):
        """文字らしい並び"""
        at = x
        while at < x + w - 2:
            k = self.rng.randint(2, 7)
            k = min(k, x + w - at)
            self.rect(at, y + self.rng.choice([0, 0, 1]), k, high, c)
            at += k + self.rng.choice([1, 2, 2, 4])

    def dirt(self, n=0.12, edge=0.25, streaks=0):
        """ざらつきと、縁の陰りと、縦の雨だれ"""
        px = self.im.load()
        run = {}
        for _ in range(streaks):
            x = self.rng.randrange(self.w)
            run[x] = (self.rng.randrange(self.h // 2), self.rng.uniform(0.55, 0.8))
        for y in range(self.h):
            for x in range(self.w):
                e = min(x, y, self.w - 1 - x, self.h - 1 - y)
                k = 1 - edge * max(0.0, 1 - e / 7.0)
                k *= 1 + self.rng.uniform(-n, n)
                if x in run and y > run[x][0]:
                    k *= run[x][1]
                px[x, y] = dim(px[x, y], k)
        return self.im


# ---- 灯りを受ける物 -----------------------------------------------------------------


def crate(c, seed):
    """樹脂のケース。格子の抜けた側面"""
    k = Cell(base=c, seed=seed)
    k.block(0, 0, 128, 128, c)
    for row in range(3):
        for col in range(5):
            k.rect(9 + col * 23, 34 + row * 30, 17, 23, dim(c, 0.22))
            k.rect(9 + col * 23, 55 + row * 30, 17, 2, dim(c, 1.2))
    k.rect(40, 8, 48, 14, dim(c, 0.25))
    k.rect(0, 26, 128, 3, dim(c, 1.3))
    return k.dirt(0.10, 0.3, 6)


def crate_top(seed):
    """ケースに差した瓶を上から"""
    k = Cell(base=(26, 28, 32), seed=seed)
    for y in range(4):
        for x in range(5):
            c = k.rng.choice([(58, 92, 70), (96, 62, 34), (110, 118, 112), (46, 62, 92), (30, 32, 36)])
            k.d.ellipse([5 + x * 24, 5 + y * 31, 25 + x * 24, 27 + y * 31], fill=dim(c, 0.6))
            k.d.ellipse([10 + x * 24, 9 + y * 31, 20 + x * 24, 20 + y * 31], fill=dim(c, 1.35))
    return k.dirt(0.1, 0.4)


CARD = (146, 112, 74)


def carton(seed, printed):
    k = Cell(base=CARD, seed=seed)
    for y in range(0, 128, 6):
        k.rect(0, y, 128, 1, dim(CARD, 0.94))
    k.rect(0, 0, 128, 3, dim(CARD, 1.2))
    k.rect(54, 0, 18, 30, (168, 146, 104))
    k.rect(0, 124, 128, 4, dim(CARD, 0.5))
    if printed:
        ink = k.rng.choice([(36, 58, 96), (112, 36, 30), (34, 34, 36)])
        k.rect(14, 44, 60, 26, ink)
        k.scribble(20, 52, 46, CARD, 9)
        k.scribble(14, 78, 92, ink)
        k.scribble(14, 86, 70, ink)
        k.d.polygon([(96, 66), (108, 66), (108, 54), (114, 54), (102, 42), (90, 54), (96, 54)], fill=ink)
    else:
        k.rect(70, 52, 42, 32, (190, 184, 168))
        for i in range(12):
            k.rect(74 + i * 3, 58, k.rng.choice([1, 2]), 14, (30, 30, 32))
        k.scribble(74, 76, 32, (60, 58, 56), 2)
        k.d.line([(10, 118), (38, 96), (30, 70)], fill=dim(CARD, 0.7), width=2)
    return k.dirt(0.08, 0.3, 4)


def carton_top(seed):
    k = Cell(base=dim(CARD, 1.08), seed=seed)
    k.rect(0, 62, 128, 3, dim(CARD, 0.45))
    k.rect(0, 52, 128, 22, (172, 150, 108))
    k.rect(0, 63, 128, 2, (128, 104, 70))
    k.scribble(12, 14, 50, (84, 60, 40))
    return k.dirt(0.09, 0.3)


def slats(seed, c=(126, 96, 62)):
    """荷の木箱。横板と釘"""
    k = Cell(base=(22, 18, 14), seed=seed)
    for i in range(4):
        b = jitter(k.rng, c, 14)
        k.block(0, 3 + i * 32, 128, 26, b, 1.2, 0.6)
        for _ in range(4):
            x = k.rng.randrange(110)
            y = 8 + i * 32 + k.rng.randrange(16)
            k.rect(x, y, k.rng.randint(12, 40), 1, dim(b, 0.76))
    for x in (4, 108):
        k.block(x, 0, 16, 128, dim(c, 0.86), 1.2, 0.6)
        for i in range(4):
            k.rect(x + 6, 14 + i * 32, 3, 3, (40, 38, 38))
    k.scribble(36, 44, 54, (44, 36, 30), 12)
    return k.dirt(0.1, 0.3, 5)


def bag(c, seed):
    """ごみ袋の皺と照り"""
    k = Cell(base=c, seed=seed)
    for _ in range(46):
        x, y = k.rng.randrange(128), k.rng.randrange(128)
        a = k.rng.uniform(-0.9, 0.9) + (x - 64) / 80.0
        n = k.rng.randint(14, 44)
        to = (x + math.sin(a) * n, y + math.cos(a) * n)
        k.d.line([(x, y), to], fill=dim(c, k.rng.choice([0.45, 0.55, 1.9, 2.4])), width=k.rng.choice([1, 2, 3]))
    im = k.im.filter(ImageFilter.GaussianBlur(0.8))
    k.im = im
    return k.dirt(0.1, 0.25)


def bin_front(seed):
    c = (44, 74, 62)
    k = Cell(base=c, seed=seed)
    for x in (16, 44, 72, 100):
        k.block(x, 18, 10, 104, dim(c, 0.86))
    k.rect(0, 0, 128, 12, dim(c, 1.25))
    k.rect(0, 12, 128, 4, dim(c, 0.4))
    k.rect(34, 40, 60, 44, (156, 154, 142))
    k.scribble(40, 48, 48, (40, 44, 44), 7)
    k.scribble(40, 62, 40, (120, 44, 36), 5)
    k.scribble(40, 72, 48, (60, 60, 60), 3)
    return k.dirt(0.1, 0.3, 14)


def bin_side(seed):
    c = (40, 66, 56)
    k = Cell(base=c, seed=seed)
    for x in range(14, 120, 26):
        k.block(x, 14, 12, 108, dim(c, 0.88))
    k.rect(0, 0, 128, 10, dim(c, 1.2))
    k.scribble(20, 60, 84, (134, 128, 110), 10)
    return k.dirt(0.1, 0.35, 16)


def vent(seed):
    k = Cell(base=(78, 80, 84), seed=seed)
    k.block(0, 0, 128, 128, (86, 88, 92))
    k.rect(12, 12, 104, 104, (16, 17, 20))
    for i in range(9):
        k.rect(12, 14 + i * 11, 104, 6, (98, 100, 104))
        k.rect(12, 19 + i * 11, 104, 2, (46, 47, 50))
    for x, y in ((4, 4), (120, 4), (4, 120), (120, 120)):
        k.rect(x, y, 4, 4, (38, 38, 40))
    return k.dirt(0.1, 0.2, 18)


def meter(seed):
    k = Cell(base=(96, 98, 94), seed=seed)
    k.block(0, 0, 128, 128, (104, 106, 100))
    k.block(8, 8, 52, 70, (74, 78, 78))
    k.d.ellipse([16, 14, 52, 50], fill=(186, 186, 172))
    k.d.line([(34, 32), (44, 22)], fill=(160, 40, 30), width=2)
    k.rect(16, 58, 36, 12, (20, 24, 22))
    k.scribble(20, 61, 28, (150, 190, 120), 6)
    k.block(68, 8, 52, 112, (92, 96, 92))
    for i in range(5):
        k.block(76, 18 + i * 18, 36, 12, (34, 35, 38))
        k.rect(82, 21 + i * 18, 8, 6, k.rng.choice([(150, 60, 40), (64, 110, 70), (140, 130, 60)]))
    k.d.polygon([(34, 84), (52, 114), (16, 114)], fill=(190, 156, 44))
    k.rect(33, 94, 3, 11, (24, 22, 20))
    k.rect(33, 107, 3, 3, (24, 22, 20))
    return k.dirt(0.1, 0.25, 14)


def gas(seed):
    c = (134, 62, 42)
    k = Cell(base=c, seed=seed)
    k.rect(0, 0, 128, 26, (108, 112, 112))
    k.rect(0, 26, 128, 4, dim(c, 0.5))
    k.scribble(10, 54, 108, (190, 180, 160), 14)
    k.scribble(10, 76, 80, (190, 180, 160), 6)
    k.rect(0, 116, 128, 12, dim(c, 0.4))
    return k.dirt(0.12, 0.1, 20)


def rubber(seed):
    k = Cell(base=(30, 31, 34), seed=seed)
    for i in range(0, 128, 16):
        k.rect(0, i, 128, 3, (46, 47, 51))
        k.rect(0, i + 3, 128, 2, (16, 16, 18))
    return k.dirt(0.12, 0.2)


def heap(base, tones, r, seed, squash=1.0, count=70):
    """山に積んだ丸い物を斜め上から"""
    k = Cell(base=base, seed=seed)
    for i in range(count):
        y = -4 + 138.0 * i / count
        k.ball(k.rng.uniform(-4, 132), y, r * k.rng.uniform(0.82, 1.15), jitter(k.rng, k.rng.choice(tones), 12), squash)
    return k


def greens(seed):
    k = Cell(base=(26, 40, 22), seed=seed)
    for i in range(90):
        x, y = k.rng.randrange(128), 130 * i / 90
        c = jitter(k.rng, k.rng.choice([(62, 108, 46), (88, 132, 60), (44, 84, 42)]), 12)
        a = k.rng.uniform(-0.8, 0.8)
        for s in (-1, 0, 1):
            tip = (x + math.sin(a + s * 0.5) * 17, y - math.cos(a + s * 0.5) * 15)
            k.d.polygon([(x - 3, y), tip, (x + 5, y + 2)], fill=dim(c, 1 + 0.18 * s))
        k.d.line([(x, y + 3), (x + math.sin(a) * 9, y - 9)], fill=(174, 188, 140), width=2)
    return k.dirt(0.08, 0.25)


def fish(seed):
    k = Cell(base=(150, 164, 172), seed=seed)
    for _ in range(420):
        x, y = k.rng.randrange(128), k.rng.randrange(128)
        k.rect(x, y, k.rng.randint(2, 6), k.rng.randint(2, 5), jitter(k.rng, (176, 190, 198), 26))
    for i in range(6):
        y = 12 + i * 20
        c = k.rng.choice([(92, 106, 122), (150, 92, 78), (108, 118, 116)])
        x = 8 + (i % 2) * 14
        k.d.ellipse([x, y - 8, x + 86, y + 9], fill=dim(c, 0.6))
        k.d.ellipse([x, y - 8, x + 84, y + 5], fill=c)
        k.d.ellipse([x + 8, y - 1, x + 74, y + 7], fill=(196, 198, 194))
        k.d.polygon([(x + 80, y), (x + 100, y - 10), (x + 98, y + 10)], fill=dim(c, 0.8))
        k.rect(x + 8, y - 3, 4, 4, (20, 20, 22))
    return k.dirt(0.05, 0.2)


def spices(seed):
    k = Cell(base=(40, 34, 28), seed=seed)
    tones = [(170, 84, 30), (178, 142, 44), (128, 44, 30), (96, 104, 48), (112, 78, 48), (178, 160, 120)]
    for i, c in enumerate(tones):
        x, y = 4 + (i % 3) * 42, 6 + (i // 3) * 62
        k.block(x, y, 38, 54, (72, 58, 44))
        k.d.polygon([(x + 3, y + 50), (x + 19, y + 8), (x + 35, y + 50)], fill=c)
        k.d.polygon([(x + 19, y + 8), (x + 35, y + 50), (x + 21, y + 50)], fill=dim(c, 0.68))
        k.rect(x + 13, y + 3, 14, 9, (190, 186, 170))
    return k.dirt(0.12, 0.2)


def buns(seed):
    k = Cell(base=(74, 56, 38), seed=seed)
    for y in range(4):
        for x in range(4):
            k.ball(16 + x * 32 + k.rng.uniform(-2, 2), 16 + y * 32, 15, jitter(k.rng, (188, 152, 104), 12), 0.86)
            k.rect(14 + x * 32, 12 + y * 32, 5, 3, (126, 74, 40))
    return k.dirt(0.06, 0.3)


def boards(seed):
    """基板と部品"""
    k = Cell(base=(30, 34, 34), seed=seed)
    for i in range(7):
        w, h = k.rng.randint(36, 62), k.rng.randint(28, 46)
        x, y = k.rng.randrange(128 - w + 8) - 4, int(i * 14)
        c = k.rng.choice([(34, 92, 60), (30, 66, 104), (38, 82, 52), (96, 36, 40)])
        k.block(x, y, w, h, c)
        for _ in range(9):
            k.rect(x + 3 + k.rng.randrange(w - 12), y + 3 + k.rng.randrange(h - 10), k.rng.randint(4, 10), k.rng.randint(3, 8),
                   k.rng.choice([(20, 20, 22), (190, 170, 90), (150, 154, 156), (20, 20, 22)]))
        for t in range(0, w - 8, 4):
            k.rect(x + 4 + t, y + h - 4, 2, 4, (206, 176, 84))
    return k.dirt(0.06, 0.25)


def coils(seed):
    k = Cell(base=(36, 34, 34), seed=seed)
    for i in range(9):
        x, y = 22 + (i % 3) * 42, 22 + (i // 3) * 42
        c = k.rng.choice([(150, 48, 40), (46, 84, 146), (166, 140, 48), (30, 30, 34), (150, 150, 144), (56, 116, 78)])
        for r in (20, 16, 12):
            k.d.ellipse([x - r, y - r, x + r, y + r], outline=dim(c, 0.7 + 0.03 * r), width=3)
        k.rect(x - 3, y - 22, 6, 12, (176, 170, 150))
    return k.dirt(0.06, 0.25)


def phones(seed):
    k = Cell(base=(66, 58, 52), seed=seed)
    for y in range(4):
        for x in range(6):
            c = k.rng.choice([(26, 27, 30), (40, 42, 48), (120, 122, 124), (92, 44, 50)])
            k.block(4 + x * 21, 4 + y * 31, 16, 27, c)
            s = k.rng.choice([(40, 90, 120), (18, 20, 24), (18, 20, 24), (90, 60, 120), (60, 110, 90)])
            k.rect(6 + x * 21, 7 + y * 31, 12, 18, s)
            if s[1] > 50:
                k.scribble(7 + x * 21, 10 + y * 31, 9, dim(s, 1.7), 2)
    return k.dirt(0.05, 0.25)


def tins(seed):
    k = Cell(base=(34, 30, 28), seed=seed)
    for y in range(4):
        for x in range(6):
            c = jitter(k.rng, k.rng.choice([(150, 52, 40), (50, 92, 128), (172, 142, 58), (80, 118, 70), (168, 160, 142), (110, 62, 110)]), 8)
            X, Y = 1 + x * 21, 3 + y * 32
            k.block(X, Y, 20, 28, c)
            k.rect(X, Y, 20, 3, (176, 176, 172))
            k.rect(X + 3, Y + 9, 14, 10, (206, 198, 176))
            k.scribble(X + 4, Y + 12, 11, dim(c, 0.5), 3)
            k.rect(X + 15, Y + 3, 5, 25, dim(c, 0.6))
    return k.dirt(0.05, 0.25)


def books(seed):
    k = Cell(base=(26, 22, 20), seed=seed)
    for row in range(3):
        x = 0
        base = 40 + row * 43
        while x < 124:
            w, h = k.rng.randint(5, 13), k.rng.randint(26, 38)
            c = jitter(k.rng, k.rng.choice([(112, 42, 38), (40, 62, 92), (64, 82, 56), (140, 116, 74), (54, 46, 60), (168, 156, 130)]), 10)
            k.block(x, base - h, w, h, c)
            if w > 7:
                k.rect(x + 2, base - h + 6, w - 5, 3, (190, 166, 104))
                k.rect(x + 2, base - 9, w - 5, 2, (190, 166, 104))
            x += w + (3 if k.rng.random() < 0.1 else 0)
        k.rect(0, base, 128, 3, (92, 70, 48))
    return k.dirt(0.06, 0.25)


def jars(seed):
    k = Cell(base=(34, 32, 32), seed=seed)
    for y in range(3):
        for x in range(4):
            c = k.rng.choice([(166, 100, 40), (110, 40, 44), (78, 112, 76), (170, 156, 100), (64, 84, 110)])
            X, Y = 3 + x * 32, 4 + y * 42
            k.block(X + 2, Y, 22, 7, (128, 112, 74))
            k.block(X, Y + 7, 26, 30, c)
            k.rect(X + 3, Y + 9, 3, 24, dim(c, 1.7))
            k.rect(X + 8, Y + 17, 14, 11, (198, 192, 172))
    return k.dirt(0.06, 0.25)


def parts(seed):
    """義手と関節の部品"""
    k = Cell(base=(58, 56, 60), seed=seed)
    for i in range(4):
        x = 14 + i * 32
        c = [(172, 142, 122), (140, 144, 150), (84, 88, 96), (178, 156, 138)][i]
        k.d.rounded_rectangle([x - 9, 56, x + 9, 122], 5, fill=dim(c, 0.72))
        k.d.rounded_rectangle([x - 8, 56, x + 5, 122], 5, fill=c)
        k.rect(x - 10, 62, 20, 5, (40, 42, 46))
        k.d.rounded_rectangle([x - 10, 30, x + 9, 58], 5, fill=c)
        for f in range(4):
            k.rect(x - 10 + f * 5, 10 + abs(f - 1) * 3, 4, 26, c)
            k.rect(x - 7 + f * 5, 10 + abs(f - 1) * 3, 1, 26, dim(c, 0.5))
        k.rect(x + 9, 38, 5, 16, dim(c, 0.85))
        k.rect(x - 4, 90, 6, 3, (90, 190, 200) if i % 2 else (190, 90, 60))
    return k.dirt(0.06, 0.25)


def cloth(ground, seed, kind):
    """前垂れと日除けの布。襞の明暗を縦に通す"""
    k = Cell(256, 128, ground, seed)
    if kind == 'stripe':
        for i in range(0, 256, 32):
            k.rect(i, 0, 16, 128, (176, 168, 150))
    elif kind == 'check':
        for i in range(0, 256, 32):
            k.rect(i, 0, 10, 128, dim(ground, 1.6))
        for i in range(0, 128, 32):
            k.rect(0, i, 256, 10, mix(ground, (190, 176, 140), 0.45))
    elif kind == 'border':
        k.rect(0, 84, 256, 6, (186, 150, 74))
        k.rect(0, 106, 256, 4, (186, 150, 74))
        for i in range(8, 256, 24):
            k.d.polygon([(i, 98), (i + 7, 91), (i + 14, 98), (i + 7, 105)], fill=(190, 172, 130))
        for i in range(12, 256, 40):
            for j in range(16, 80, 32):
                k.d.ellipse([i + (j // 32 % 2) * 20, j, i + 12 + (j // 32 % 2) * 20, j + 12], fill=dim(ground, 1.7))
    else:
        for _ in range(5):
            x, y = k.rng.randrange(230), k.rng.randrange(100)
            w, h = k.rng.randint(26, 60), k.rng.randint(24, 44)
            k.block(x, y, w, h, jitter(k.rng, mix(ground, (150, 130, 100), k.rng.random() * 0.6), 14))
            for i in range(0, w, 6):
                k.rect(x + i, y + 1, 3, 1, (186, 176, 150))
    px = k.im.load()
    for x in range(256):
        f = 0.80 + 0.30 * math.sin(x * 0.20 + 1.4 * math.sin(x * 0.043 + seed))
        for y in range(128):
            t = y / 127.0
            px[x, y] = dim(px[x, y], 1 + (f - 0.9) * (0.45 + 0.75 * t))
    k.rect(0, 0, 256, 4, dim(ground, 0.6))
    k.rect(0, 122, 256, 2, dim(ground, 0.5))
    return k.dirt(0.06, 0.15)


def shelf(seed, kind):
    """露店の後ろに立てた棚。三段に品を詰める"""
    k = Cell(256, 128, (24, 21, 20), seed)
    for row in range(3):
        base = 38 + row * 43
        x = 6
        while x < 246:
            if kind == 0:
                w, h = k.rng.randint(12, 30), k.rng.randint(12, 32)
                c = k.rng.choice([(122, 98, 66), (70, 74, 82), (48, 78, 98), (128, 52, 42), (150, 144, 128)])
                k.block(x, base - h, min(w, 248 - x), h, jitter(k.rng, c, 10))
                if w > 16:
                    k.rect(x + 3, base - h + 5, w - 8, 5, (182, 176, 158))
            elif kind == 1:
                w = k.rng.randint(8, 13)
                h = k.rng.randint(20, 33)
                c = k.rng.choice([(52, 98, 72), (134, 84, 40), (88, 100, 110), (150, 60, 46), (170, 150, 90)])
                k.rect(x, base - h + 9, w, h - 9, jitter(k.rng, c, 10))
                k.rect(x + w // 2 - 2, base - h, 4, 10, dim(c, 0.8))
                k.rect(x + 1, base - h + 12, 2, h - 14, dim(c, 1.7))
                k.rect(x + 1, base - 14, w - 2, 7, (188, 180, 156))
            else:
                w = k.rng.randint(22, 40)
                h = k.rng.randint(18, 32)
                c = (52, 54, 60)
                k.block(x, base - h, min(w, 248 - x), h, jitter(k.rng, c, 8))
                s = k.rng.choice([(52, 116, 128), (140, 90, 40), (22, 24, 28), (70, 120, 70)])
                k.rect(x + 3, base - h + 4, max(4, min(w, 248 - x) - 12), h - 9, s)
                k.scribble(x + 5, base - h + 8, max(4, min(w, 248 - x) - 18), dim(s, 1.7), 2)
                k.rect(x + min(w, 248 - x) - 6, base - h + 6, 3, 3, (190, 60, 40))
            x += w + k.rng.randint(1, 5)
        k.block(0, base, 256, 5, (96, 74, 50))
    for x in (0, 124, 251):
        k.block(x, 0, 6, 128, (84, 64, 44))
    return k.dirt(0.06, 0.2)


def graffiti(seed):
    """シャッターと壁に吹いた字。128×64 を四つ。地はシャッターの鉄に合わせて暗い"""
    im = Image.new('RGB', (256, 128))
    tags = [
        ([[(10, 50), (18, 14), (32, 44), (40, 14), (54, 14), (58, 48), (74, 48), (72, 16), (90, 14), (88, 34), (104, 48), (116, 14)]], (170, 66, 104), (214, 134, 90), 11),
        ([[(26, 16), (12, 22), (12, 44), (28, 48)], [(40, 48), (40, 16), (58, 22), (42, 32), (60, 48)], [(72, 16), (72, 46), (88, 46)], [(98, 48), (106, 14), (118, 48)]], (60, 140, 150), (150, 206, 190), 8),
        ([[(14, 40), (24, 18), (40, 16), (46, 32), (34, 46), (20, 44)], [(56, 46), (58, 18), (72, 34), (84, 16), (88, 46)], [(98, 18), (116, 18), (100, 46), (118, 46)]], (190, 160, 60), (60, 40, 40), 10),
        ([[(8, 34), (30, 26), (54, 38), (80, 22), (120, 30)], [(26, 14), (30, 50)], [(62, 12), (58, 52)], [(92, 10), (96, 50)]], (168, 164, 150), (120, 50, 50), 4),
    ]
    for n, (lines, c, hi, w) in enumerate(tags):
        k = Cell(128, 64, (33, 34, 37), seed + n)
        for y in range(0, 64, 6):
            k.rect(0, y, 128, 1, (18, 18, 20))
        for pts in lines:
            if w > 5:
                k.d.line(pts, fill=(12, 12, 15), width=w + 5, joint='curve')
        for pts in lines:
            k.d.line(pts, fill=c, width=w, joint='curve')
            k.d.line([(x - 1, y - 2) for x, y in pts], fill=hi, width=max(1, w // 3), joint='curve')
        for x, y in lines[0][::2]:
            k.rect(x, y + w // 2, 1, k.rng.randint(5, 14), c)
        im.paste(k.dirt(0.08, 0.0, 6), (n % 2 * 128, n // 2 * 64))
    return im


def poster(seed):
    """貼り紙。絵の大きな一枚と文字の帯。端が破れて下の紙が見える"""
    rng = random.Random(seed)
    ground = [(150, 62, 44), (40, 72, 92), (176, 150, 96), (52, 48, 70), (170, 166, 150), (60, 92, 74), (156, 108, 46), (38, 38, 44)][seed % 8]
    ink = (28, 26, 30) if sum(ground) > 330 else (198, 188, 160)
    k = Cell(base=ground, seed=seed)
    kind = seed % 4
    if kind == 0:
        k.d.ellipse([22, 14, 106, 84], fill=mix(ground, (220, 180, 90), 0.7))
        k.d.polygon([(46, 88), (58, 36), (72, 34), (84, 88)], fill=dim(ground, 0.35))
        k.d.ellipse([56, 20, 74, 42], fill=dim(ground, 0.35))
    elif kind == 1:
        for i in range(6):
            k.rect(14 + i * 17, 74 - rng.randint(18, 60), 14, 74, mix(ground, (210, 200, 170), 0.25 + 0.1 * (i % 3)))
        k.rect(0, 76, 128, 4, ink)
    elif kind == 2:
        for r in (40, 31, 22, 12):
            k.d.ellipse([64 - r, 46 - r, 64 + r, 46 + r], fill=ink if r in (40, 22) else ground)
    else:
        k.block(18, 12, 92, 62, mix(ground, (200, 190, 170), 0.5))
        k.d.ellipse([48, 18, 80, 56], fill=(158, 122, 100))
        k.rect(44, 16, 40, 14, (34, 28, 30))
        k.rect(36, 56, 56, 18, (44, 48, 60))
    k.scribble(12, 90, 104, ink, 11)
    k.scribble(12, 107, 80, ink, 4)
    k.scribble(12, 115, 94, ink, 4)
    for _ in range(4):
        x, y = rng.choice([0, 128]), rng.randrange(128)
        k.d.polygon([(x, y), (x + (-1 if x else 1) * rng.randint(8, 24), y + rng.randint(4, 16)), (x, y + rng.randint(14, 34))], fill=(150, 144, 130))
    k.d.line([(0, 62), (128, 66)], fill=dim(ground, 0.75), width=1)
    return k.dirt(0.1, 0.2, 8)


def hang(seed, kind):
    """店先に吊るした品。奥は暗い"""
    k = Cell(base=(20, 18, 19), seed=seed)
    k.rect(0, 0, 128, 5, (120, 116, 108))
    for i in range(5):
        x = 2 + i * 25
        if kind == 0:
            c = jitter(k.rng, k.rng.choice([(124, 72, 44), (52, 58, 72), (150, 126, 84), (112, 40, 44), (70, 84, 60)]), 8)
            k.d.arc([x + 5, 4, x + 18, 46], 180, 360, fill=dim(c, 0.8), width=2)
            k.block(x, 34, 23, 50 + k.rng.randint(0, 28), c)
            k.rect(x + 3, 52, 17, 3, dim(c, 0.5))
            k.rect(x + 9, 50, 5, 7, (190, 164, 90))
        elif kind == 1:
            for j in range(4):
                c = k.rng.choice([(150, 48, 40), (44, 76, 130), (36, 36, 40), (150, 132, 58), (140, 140, 134)])
                k.rect(x + j * 5, 5, 4, 82 + k.rng.randint(0, 38), c)
                k.rect(x + j * 5, 5, 1, 82, dim(c, 1.5))
            k.rect(x, 30, 21, 5, (30, 30, 32))
        elif kind == 2:
            c = k.rng.choice([(134, 58, 44), (156, 92, 62), (110, 46, 40)])
            for j in range(5):
                k.ball(x + 11, 18 + j * 22, 10, jitter(k.rng, c, 10), 1.15)
                k.rect(x + 9, 26 + j * 22, 4, 4, (176, 160, 130))
        else:
            c = k.rng.choice([(150, 148, 140), (96, 100, 108), (150, 112, 54)])
            k.rect(x + 10, 5, 3, 66, dim(c, 0.8))
            k.d.ellipse([x + 1, 58, x + 23, 98], fill=dim(c, 0.6))
            k.d.ellipse([x + 2, 58, x + 19, 92], fill=c)
    return k.dirt(0.06, 0.2)


def awning(seed, c):
    k = Cell(base=c, seed=seed)
    for i in range(0, 128, 32):
        k.rect(i, 0, 16, 128, (168, 160, 142))
    px = k.im.load()
    for y in range(128):
        for x in range(128):
            px[x, y] = dim(px[x, y], 1.05 - 0.35 * y / 127)
    k.rect(0, 100, 128, 3, dim(c, 0.4))
    return k.dirt(0.1, 0.1, 22)


def planter(seed):
    k = Cell(base=(28, 46, 26), seed=seed)
    for _ in range(220):
        x, y = k.rng.randrange(128), k.rng.randrange(128)
        c = jitter(k.rng, k.rng.choice([(58, 96, 48), (84, 124, 58), (38, 68, 38), (110, 134, 72)]), 10)
        a = k.rng.uniform(0, 6.28)
        k.d.polygon([(x, y), (x + math.cos(a) * 12, y + math.sin(a) * 12), (x + math.cos(a + 0.5) * 8, y + math.sin(a + 0.5) * 8)], fill=c)
    for _ in range(9):
        k.ball(k.rng.randrange(128), k.rng.randrange(128), 4, k.rng.choice([(180, 74, 80), (190, 160, 80)]))
    return k.dirt(0.08, 0.1)


def plank(seed):
    c = (104, 80, 54)
    k = Cell(base=c, seed=seed)
    for i in range(4):
        b = jitter(k.rng, c, 14)
        k.block(0, i * 32, 128, 31, b, 1.15, 0.5)
        for _ in range(6):
            k.rect(k.rng.randrange(100), i * 32 + k.rng.randrange(5, 27), k.rng.randint(20, 60), 1, dim(b, 0.75))
    return k.dirt(0.08, 0.1)


# ---- 自分で光る面 -------------------------------------------------------------------


def glowmap(im, lamps, ambient):
    """灯りの当たり方。lamps は (x, y, 届く画素, 色, 強さ)"""
    w, h = im.size
    px = im.load()
    for y in range(h):
        for x in range(w):
            k = [ambient[0], ambient[1], ambient[2]]
            for lx, ly, r, c, s in lamps:
                q = math.hypot(x - lx, (y - ly) * 1.1) / r
                if q < 1:
                    f = (1 - q) ** 1.6 * s
                    k[0] += c[0] * f
                    k[1] += c[1] * f
                    k[2] += c[2] * f
            p = px[x, y]
            px[x, y] = tuple(min(255, int(p[i] * k[i])) for i in range(3))
    return im


def person(k, x, foot, high, c, facing=1):
    """店の人と客。肩から下は台に隠れることが多いので、頭と肩の形だけは丁寧に"""
    s = high / 100.0
    hair = k.rng.choice([(34, 26, 24), (70, 48, 34), (120, 116, 112), (24, 24, 30)])
    skin = k.rng.choice([(168, 124, 98), (138, 98, 74), (100, 70, 54)])
    k.d.rounded_rectangle([x - 17 * s, foot - 80 * s, x + 17 * s, foot], int(9 * s), fill=c)
    k.d.rectangle([x + 5 * s, foot - 72 * s, x + 17 * s, foot], fill=dim(c, 0.65))
    k.rect(int(x - 4 * s), int(foot - 88 * s), int(8 * s), int(10 * s), dim(skin, 0.7))
    k.d.ellipse([x - 9 * s, foot - 106 * s, x + 9 * s, foot - 82 * s], fill=skin)
    k.d.pieslice([x - 11 * s, foot - 109 * s, x + 10 * s, foot - 84 * s], 170 if facing > 0 else 190, 370 if facing > 0 else 350, fill=hair)


WARM = (1.35, 1.0, 0.62)
COOL = (0.85, 1.05, 1.15)


def shop(kind, seed):
    k = Cell(256, 256, (92, 76, 60), seed)
    rng = k.rng
    lamps = []
    ambient = (0.42, 0.36, 0.30)
    if kind == 0:   # 麺の店。奥の棚の丼、品書きの短冊、台と湯気
        k.rect(0, 0, 256, 256, (118, 84, 56))
        for i in range(0, 256, 32):
            k.rect(i, 0, 2, 256, (84, 58, 40))
        for i in range(9):
            k.block(12 + i * 27, 38, 18, 44, (206, 190, 150))
            for j in range(4):
                k.rect(17 + i * 27, 44 + j * 9, 8, 5, (112, 34, 28))
        for row in range(2):
            y = 116 + row * 30
            k.block(8, y, 240, 5, (92, 60, 38))
            for i in range(11):
                c = rng.choice([(176, 170, 156), (68, 96, 128), (146, 62, 46)])
                k.d.pieslice([14 + i * 21, y - 18, 32 + i * 21, y + 14], 0, 180, fill=c)
        person(k, 84, 222, 108, (196, 190, 178))
        person(k, 190, 226, 92, (58, 70, 92), -1)
        k.block(0, 186, 256, 70, (110, 60, 36))
        k.block(0, 182, 256, 9, (168, 116, 70))
        for x in (32, 128, 224):
            k.block(x - 14, 160, 28, 24, (120, 124, 126))
            k.d.ellipse([x - 11, 154, x + 11, 164], fill=(214, 206, 186))
        lamps = [(50, 20, 150, WARM, 1.0), (128, 14, 170, WARM, 1.2), (206, 20, 150, WARM, 1.0)]
    elif kind == 1:   # 修理の店。箱の棚とブラウン管
        k.rect(0, 0, 256, 256, (66, 72, 78))
        for row in range(5):
            y = 48 + row * 34
            x = 4
            while x < 250:
                w = rng.randint(12, 34)
                h = rng.randint(14, 28)
                c = jitter(rng, rng.choice([(80, 84, 92), (120, 98, 66), (54, 60, 70), (128, 56, 44), (60, 94, 104)]), 8)
                k.block(x, y - h, w, h, c)
                if rng.random() < 0.5:
                    k.rect(x + 3, y - h + 4, 3, 3, rng.choice([(90, 255, 160), (255, 90, 60), (90, 200, 255)]))
                x += w + 2
            k.block(0, y, 256, 5, (112, 112, 114))
        for i, x in enumerate((24, 96, 170)):
            k.block(x, 168, 60, 46, (46, 48, 54))
            s = [(70, 150, 170), (80, 170, 110), (160, 120, 60)][i]
            k.rect(x + 6, 174, 40, 32, s)
            for j in range(6):
                k.scribble(x + 9, 177 + j * 5, 32, dim(s, 1.55), 2)
        k.block(0, 214, 256, 42, (86, 74, 60))
        k.block(0, 210, 256, 7, (138, 120, 94))
        lamps = [(70, 6, 190, COOL, 1.0), (200, 6, 190, COOL, 0.9), (54, 190, 60, (0.4, 0.9, 1.0), 0.7), (126, 190, 60, (0.4, 1.0, 0.6), 0.6)]
        ambient = (0.36, 0.40, 0.46)
    elif kind == 2:   # 薬屋。小さな引き出しと色の瓶
        k.rect(0, 0, 256, 256, (128, 140, 136))
        for row in range(3):
            y = 62 + row * 32
            x = 6
            while x < 246:
                w = rng.randint(7, 13)
                h = rng.randint(14, 26)
                c = rng.choice([(70, 130, 96), (150, 96, 44), (90, 110, 140), (196, 200, 190), (150, 58, 58)])
                k.block(x, y - h, w, h, c)
                k.rect(x + 1, y - h + 8, w - 3, 6, (220, 220, 208))
                x += w + 2
            k.block(0, y, 256, 4, (196, 204, 198))
        for y in range(3):
            for x in range(10):
                k.block(3 + x * 25, 136 + y * 18, 23, 16, (142, 112, 76))
                k.rect(12 + x * 25, 143 + y * 18, 5, 3, (206, 180, 110))
        person(k, 170, 240, 112, (206, 212, 208), -1)
        k.block(0, 196, 256, 60, (164, 174, 168))
        k.block(0, 190, 256, 9, (214, 222, 216))
        k.rect(20, 14, 34, 12, (70, 200, 120))
        k.rect(31, 3, 12, 34, (70, 200, 120))
        lamps = [(128, 0, 260, (0.95, 1.1, 1.0), 1.0)]
        ambient = (0.42, 0.46, 0.44)
    elif kind == 3:   # 古着。掛けた上着の列と帽子
        k.rect(0, 0, 256, 256, (104, 82, 74))
        k.block(0, 44, 256, 5, (92, 70, 52))
        for i in range(8):
            c = rng.choice([(70, 54, 46), (128, 96, 60), (56, 62, 78), (104, 48, 48)])
            k.d.ellipse([6 + i * 32, 32, 34 + i * 32, 44], fill=c)
            k.d.ellipse([12 + i * 32, 22, 28 + i * 32, 42], fill=dim(c, 1.1))
        k.rect(0, 74, 256, 4, (170, 170, 166))
        for i in range(17):
            c = jitter(rng, rng.choice([(74, 60, 52), (56, 68, 92), (112, 96, 70), (122, 52, 46), (62, 78, 60), (44, 44, 50), (150, 140, 122)]), 8)
            x = 2 + i * 15
            low = 176 + rng.randint(0, 26)
            k.d.polygon([(x + 6, 80), (x - 2, 92), (x - 1, low), (x + 14, low), (x + 15, 92)], fill=c)
            k.rect(x + 10, 92, 4, low - 92, dim(c, 0.55))
            k.rect(x + 1, 94, 2, low - 96, dim(c, 1.35))
        k.block(0, 206, 256, 50, (88, 64, 46))
        for i in range(9):
            c = jitter(rng, rng.choice([(122, 100, 74), (78, 88, 104), (132, 66, 56), (150, 144, 130)]), 8)
            for j in range(3):
                k.block(6 + i * 28, 200 - j * 7, 25, 7, dim(c, 1 - 0.1 * j))
        lamps = [(64, 24, 170, WARM, 1.1), (192, 24, 170, WARM, 1.1)]
        ambient = (0.40, 0.34, 0.32)
    elif kind == 4:   # 酒場。奥から照らした瓶の棚
        k.rect(0, 0, 256, 256, (64, 40, 34))
        for row in range(3):
            y = 78 + row * 36
            k.rect(14, y - 32, 228, 32, (168, 108, 56))
            x = 18
            while x < 236:
                w = rng.randint(7, 11)
                h = rng.randint(20, 29)
                c = rng.choice([(58, 112, 74), (164, 92, 34), (132, 40, 36), (196, 170, 110), (70, 100, 128)])
                k.rect(x, y - h + 9, w, h - 9, c)
                k.rect(x + w // 2 - 2, y - h, 4, 10, dim(c, 0.8))
                k.rect(x + 1, y - h + 11, 2, h - 13, dim(c, 1.6))
                x += w + 2
            k.block(10, y, 236, 5, (108, 66, 40))
        person(k, 128, 236, 116, (44, 40, 46))
        person(k, 38, 252, 104, (84, 60, 52), -1)
        person(k, 214, 252, 100, (52, 62, 78))
        k.block(0, 204, 256, 52, (92, 50, 34))
        k.block(0, 198, 256, 9, (150, 92, 54))
        for x in (76, 88, 168):
            k.rect(x, 184, 8, 14, (206, 160, 80))
        lamps = [(128, 100, 170, (1.4, 0.9, 0.5), 1.1), (40, 10, 100, (1.2, 0.5, 0.4), 0.6), (216, 10, 100, (1.2, 0.5, 0.4), 0.6)]
        ambient = (0.40, 0.28, 0.26)
    elif kind == 5:   # 食料の店。冷蔵の棚と包みの棚
        k.rect(0, 0, 256, 256, (120, 126, 122))
        for row in range(5):
            y = 58 + row * 36
            x = 4
            while x < 150:
                w = rng.randint(9, 20)
                h = rng.randint(16, 29)
                c = jitter(rng, rng.choice([(172, 66, 46), (206, 164, 60), (70, 124, 84), (66, 104, 154), (196, 188, 166), (140, 84, 140)]), 8)
                k.block(x, y - h, min(w, 152 - x), h, c)
                k.rect(x + 2, y - h + 6, max(2, min(w, 152 - x) - 5), 7, (226, 220, 200))
                x += w + 1
            k.block(0, y, 156, 5, (190, 194, 188))
            k.scribble(4, y + 1, 146, (200, 70, 50), 3)
        k.block(160, 22, 92, 220, (150, 160, 164))
        for d in range(2):
            k.rect(166 + d * 42, 30, 38, 204, (60, 96, 112))
            for row in range(6):
                y = 60 + row * 33
                for i in range(5):
                    c = rng.choice([(190, 210, 214), (90, 160, 90), (206, 120, 50), (180, 60, 70), (230, 226, 200)])
                    k.block(168 + d * 42 + i * 7, y - 22, 6, 22, c)
                k.rect(166 + d * 42, y, 38, 3, (170, 196, 204))
        lamps = [(70, 0, 240, (1.05, 1.08, 1.0), 0.9), (206, 120, 150, (0.7, 1.05, 1.2), 0.8)]
        ambient = (0.40, 0.44, 0.45)
    elif kind == 6:   # 洗濯屋。丸い窓の並び
        k.rect(0, 0, 256, 256, (138, 148, 150))
        for y in range(0, 256, 16):
            k.rect(0, y, 256, 1, (116, 126, 130))
        for x in range(0, 256, 16):
            k.rect(x, 0, 1, 256, (116, 126, 130))
        k.block(20, 16, 216, 26, (60, 96, 132))
        k.scribble(32, 23, 190, (216, 222, 216), 12)
        for row in range(2):
            for i in range(4):
                x, y = 2 + i * 64, 56 + row * 80
                k.block(x, y, 60, 76, (196, 202, 200))
                k.rect(x + 6, y + 5, 30, 8, (60, 66, 72))
                k.rect(x + 42, y + 6, 6, 6, rng.choice([(90, 230, 140), (240, 130, 60)]))
                k.d.ellipse([x + 8, y + 18, x + 52, y + 62], fill=(110, 118, 122))
                k.d.ellipse([x + 13, y + 23, x + 47, y + 57], fill=(36, 48, 60))
                c = rng.choice([(150, 70, 60), (90, 120, 160), (190, 184, 166), (100, 134, 100)])
                k.d.pieslice([x + 14, y + 24, x + 46, y + 56], 10 + rng.randint(0, 40), 190, fill=c)
        person(k, 140, 250, 100, (92, 78, 104))
        k.block(0, 222, 256, 34, (110, 96, 78))
        lamps = [(128, 0, 280, (0.9, 1.1, 1.15), 1.0)]
        ambient = (0.40, 0.44, 0.48)
    else:   # 古本。天井までの棚と梯子と台の灯り
        k.rect(0, 0, 256, 256, (56, 42, 32))
        for row in range(6):
            y = 40 + row * 36
            x = 4
            while x < 250:
                w = rng.randint(4, 11)
                h = rng.randint(20, 31)
                c = jitter(rng, rng.choice([(122, 48, 40), (48, 68, 96), (76, 92, 62), (156, 126, 78), (70, 54, 66), (178, 162, 130)]), 10)
                k.block(x, y - h, w, h, c)
                if w > 6:
                    k.rect(x + 2, y - h + 6, w - 4, 2, (206, 178, 110))
                x += w + (4 if rng.random() < 0.08 else 0)
            k.block(0, y, 256, 5, (110, 78, 50))
        for x in (0, 84, 170, 250):
            k.block(x, 0, 6, 256, (96, 68, 44))
        k.d.line([(188, 256), (212, 10)], fill=(160, 122, 76), width=5)
        k.d.line([(218, 256), (232, 10)], fill=(160, 122, 76), width=5)
        for i in range(9):
            y = 244 - i * 26
            k.d.line([(190 + i * 2.4, y), (219 + i * 1.4, y)], fill=(160, 122, 76), width=4)
        person(k, 62, 248, 104, (96, 84, 66))
        k.block(0, 214, 170, 42, (92, 62, 40))
        for i in range(5):
            for j in range(rng.randint(2, 6)):
                k.block(96 + i * 14, 208 - j * 6, 14, 6, rng.choice([(130, 54, 44), (60, 80, 104), (166, 140, 92)]))
        lamps = [(60, 120, 150, WARM, 1.2), (190, 30, 170, WARM, 0.9)]
        ambient = (0.36, 0.30, 0.26)
    im = k.im.filter(ImageFilter.GaussianBlur(0.5))
    im = glowmap(im, lamps, ambient)
    # 天井の際と床の際を落とす
    d = ImageDraw.Draw(im)
    for x in {0: (50, 128, 206), 3: (64, 192), 4: (40, 216), 7: (60,)}.get(kind, ()):
        y = 12 if kind != 7 else 92
        d.rectangle([x - 1, 0, x + 1, y], fill=(20, 16, 14))
        d.ellipse([x - 12, y - 4, x + 12, y + 14], fill=(255, 206, 132))
        d.ellipse([x - 7, y, x + 7, y + 11], fill=(255, 240, 204))
    if kind in (1, 2, 5, 6):
        for x in (34, 150):
            d.rectangle([x, 2, x + 74, 7], fill=(236, 246, 240))
    return im


def vending(seed, c, glow):
    """自動販売機の正面。3 段の缶と、取り出し口"""
    k = Cell(128, 256, c, seed)
    k.block(0, 0, 128, 256, c, 1.3, 0.5)
    k.rect(8, 8, 112, 22, dim(glow, 0.95))
    k.scribble(16, 13, 94, dim(c, 0.6), 12)
    k.rect(8, 36, 84, 148, dim(glow, 0.55))
    for row in range(4):
        y = 68 + row * 36
        for i in range(6):
            t = k.rng.choice([(200, 60, 50), (60, 120, 190), (90, 170, 100), (226, 190, 80), (220, 220, 210), (150, 80, 150)])
            k.block(11 + i * 14, y - 26, 11, 24, t)
            k.rect(12 + i * 14, y - 18, 8, 6, (240, 236, 220))
        k.rect(8, y, 84, 5, (30, 32, 36))
        for i in range(6):
            k.rect(14 + i * 14, y + 1, 5, 2, k.rng.choice([(120, 255, 170), (120, 255, 170), (255, 90, 60)]))
    k.rect(98, 44, 22, 60, (28, 30, 34))
    k.rect(102, 50, 14, 14, dim(glow, 0.9))
    for i in range(3):
        k.rect(102, 72 + i * 9, 14, 5, (110, 112, 116))
    k.rect(14, 204, 90, 30, (14, 15, 18))
    k.rect(14, 204, 90, 3, (90, 92, 96))
    k.rect(0, 246, 128, 10, (12, 12, 14))
    return k.dirt(0.04, 0.15, 5)


def fridge(seed):
    k = Cell(128, 256, (150, 160, 164), seed)
    k.rect(8, 8, 112, 236, (66, 108, 124))
    for row in range(6):
        y = 46 + row * 38
        x = 11
        while x < 112:
            w = k.rng.randint(7, 15)
            h = k.rng.randint(18, 30)
            k.block(x, y - h, min(w, 117 - x), h, k.rng.choice([(206, 216, 210), (110, 180, 110), (214, 130, 60), (190, 70, 74), (90, 140, 200)]))
            x += w + 1
        k.rect(8, y, 112, 4, (190, 214, 220))
    return k.dirt(0.03, 0.2)


def wall(seed, c, warm):
    """店の横の壁。奥の灯りが手前へ落ちていく。左が奥"""
    k = Cell(128, 256, c, seed)
    for y in range(0, 256, 32):
        k.rect(0, y, 128, 2, dim(c, 0.8))
    k.block(20, 60, 40, 52, (150, 130, 100))
    k.scribble(25, 68, 30, (70, 50, 42), 4)
    k.scribble(25, 78, 24, (70, 50, 42), 4)
    k.block(74, 92, 26, 34, (88, 96, 104))
    px = k.im.load()
    for y in range(256):
        for x in range(128):
            f = (0.95 - 0.7 * x / 127) * (1.05 - 0.5 * y / 255)
            px[x, y] = tuple(min(255, int(px[x, y][i] * f * warm[i])) for i in range(3))
    return k.dirt(0.05, 0.0)


def lit_goods(seed, kind):
    """窓辺に飾る品。暗い地に、灯りを受けた物だけを見せる"""
    warm = [(1.25, 1.0, 0.72), (0.85, 1.02, 1.12)][kind % 2]
    src = [tins, phones, buns, parts, books, boards, jars, lambda s: heap((40, 26, 18), [(206, 118, 40), (190, 92, 40)], 13, s).dirt(0.05, 0.2)][kind](seed)
    px = src.load()
    for y in range(128):
        for x in range(128):
            f = 0.72 + 0.42 * (1 - y / 127)
            px[x, y] = tuple(min(255, int(px[x, y][i] * f * warm[i])) for i in range(3))
    return src


def window(seed, kind):
    """上の階の点いた窓。窓掛け・日除け・鉢・人影・画面の光・本棚"""
    warm = kind % 4 != 3
    base = (226, 170, 100) if warm else (134, 170, 206)
    k = Cell(base=base, seed=seed)
    k.rect(0, 0, 128, 40, dim(base, 1.12))
    k.rect(0, 92, 128, 36, dim(base, 0.62))
    if kind == 0:
        for x, w in ((0, 40), (92, 36)):
            for i in range(0, w, 8):
                k.rect(x + i, 0, 8, 128, dim((186, 92, 62), 0.75 + 0.35 * (i // 8 % 2)))
    elif kind == 1:
        for y in range(0, 84, 9):
            k.rect(0, y, 128, 5, dim(base, 0.6))
    elif kind == 2:
        k.d.ellipse([54, 40, 80, 70], fill=(48, 34, 30))
        k.d.rounded_rectangle([42, 68, 92, 128], 12, fill=(48, 34, 30))
        k.rect(0, 0, 24, 128, dim(base, 0.7))
    elif kind == 3:
        k.rect(0, 0, 128, 128, (38, 52, 78))
        k.block(30, 58, 60, 38, (150, 200, 236))
        k.d.ellipse([4, 68, 30, 96], fill=(18, 22, 32))
    elif kind == 4:
        for i in range(3):
            x = 14 + i * 38
            k.block(x, 100, 24, 22, (120, 62, 40))
            for j in range(9):
                a = k.rng.uniform(-1, 1)
                k.d.line([(x + 12, 100), (x + 12 + math.sin(a) * 26, 100 - math.cos(a) * 34)], fill=(52, 82, 44), width=4)
    elif kind == 5:
        for row in range(3):
            x = 6
            while x < 118:
                w = k.rng.randint(5, 12)
                h = k.rng.randint(18, 30)
                k.rect(x, 38 + row * 40 - h, w, h, k.rng.choice([(130, 56, 44), (70, 72, 90), (90, 96, 60), (190, 150, 90)]))
                x += w + 1
            k.rect(0, 38 + row * 40, 128, 4, (96, 60, 38))
    elif kind == 6:
        k.rect(62, 0, 3, 34, (60, 44, 34))
        k.d.polygon([(44, 52), (84, 52), (72, 32), (56, 32)], fill=(255, 232, 180))
        k.rect(0, 92, 128, 6, (110, 70, 44))
        k.block(20, 98, 88, 30, (120, 74, 46))
    else:
        for i in range(0, 128, 10):
            k.rect(i, 0, 10, 128, dim((96, 128, 146), 0.75 + 0.4 * (i // 10 % 2)))
    # 窓枠
    c = (30, 28, 30)
    for x, y, w, h in ((0, 0, 128, 6), (0, 122, 128, 6), (0, 0, 6, 128), (122, 0, 6, 128), (61, 0, 6, 128), (0, 58, 128, 5)):
        k.rect(x, y, w, h, c)
    return k.dirt(0.04, 0.1)


def clutter():
    im = Image.new('RGB', (1024, 1024), (40, 40, 42))
    fruit = lambda base, tones, r, s, q=1.0: heap(base, tones, r, s, q).dirt(0.05, 0.25)
    rows = [
        [crate((150, 46, 40), 1), crate((40, 78, 132), 2), crate((50, 104, 66), 3), crate_top(4), carton(5, False), carton(6, True), carton_top(7), slats(8)],
        [bag((24, 25, 29), 11), bag((34, 58, 92), 12), bin_front(13), bin_side(14), vent(15), meter(16), gas(17), rubber(18)],
        [fruit((60, 34, 14), [(196, 112, 36), (180, 92, 34)], 13, 21), greens(22), fruit((52, 18, 14), [(168, 44, 34), (184, 62, 40)], 12, 23),
         fruit((22, 16, 26), [(70, 42, 84), (56, 34, 66), (96, 128, 60)], 15, 24, 0.7), fish(25), spices(26),
         fruit((46, 38, 30), [(168, 148, 118), (140, 112, 84)], 11, 27, 0.8), buns(28)],
        [boards(31), coils(32), phones(33), tins(34), books(35), jars(36), parts(37), hang(38, 3)],
    ]
    for r, row in enumerate(rows):
        for c, cell in enumerate(row):
            im.paste(cell, (c * U, r * U))
    wide = [[cloth((124, 44, 40), 41, 'stripe'), cloth((44, 66, 98), 42, 'check'), cloth((52, 84, 68), 43, 'border'), cloth((112, 88, 58), 44, 'patch')],
            [shelf(51, 0), shelf(52, 1), shelf(53, 2), graffiti(54)]]
    for r, row in enumerate(wide):
        for c, cell in enumerate(row):
            im.paste(cell, (c * U * 2, (4 + r) * U))
    for i in range(8):
        im.paste(poster(i), (i * U, 6 * U))
    last = [hang(71, 0), hang(72, 1), hang(73, 2), awning(75, (108, 38, 36)), awning(76, (36, 74, 66)), planter(77), plank(78), slats(79, (74, 78, 86))]
    for c, cell in enumerate(last):
        im.paste(cell, (c * U, 7 * U))
    return im


def shops():
    im = Image.new('RGB', (1024, 1024), (10, 10, 12))
    for i in range(8):
        im.paste(shop(i, 100 + i), ((i % 4) * 256, (i // 4) * 256))
    tall = [vending(201, (168, 50, 46), (240, 236, 220)), vending(202, (48, 92, 150), (214, 236, 246)), vending(203, (206, 206, 196), (250, 214, 150)), fridge(204),
            wall(205, (130, 98, 70), (1.2, 0.95, 0.68)), wall(206, (126, 138, 138), (0.9, 1.02, 1.05))]
    for i, cell in enumerate(tall):
        im.paste(cell, (i * 128, 512))
    for i in range(8):
        im.paste(lit_goods(300 + i, i), (i * 128, 768))
        im.paste(window(400 + i, i), (i * 128, 896))
    return im


def main():
    for name, im in (('AlleyClutter.png', clutter()), ('AlleyShops.png', shops())):
        path = os.path.join(OUT, name)
        im.save(path)
        print(path, im.size, os.path.getsize(path) // 1024, 'KB')


if __name__ == '__main__':
    main()
