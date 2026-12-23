# -*- coding: utf-8 -*-
"""記憶の中の五つの場所に置く草花と貼り物のアトラス（Dive/DiveClutter.png）を描く。

128 画素の升を 8×8 に並べ、α で形を抜く。上の三段が草花と鉢の葉、その下が電車の広告と路線図、
教室の地図とポスター、子どもの絵と写真、洗濯物と紙くず。
文字は読ませない。線の並びで文字らしく見せる。

割り付けを変えたら BuildDiveClutter.cs の Bit の表も直す。

    python tools/make-dive-clutter.py
"""

import math
import os
import random

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'unity', 'Assets', 'Textures', 'Dive', 'DiveClutter.png')
U = 128
S = 4


def dim(c, k):
    return tuple(max(0, min(255, int(round(v * k)))) for v in c[:3])


def mix(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


class Cell:
    """升ひとつ。128 画素を単位に小数で描き、4 倍で描いて縮める。base が None なら透明から始める"""

    def __init__(self, wide=1, base=None, seed=0):
        self.w, self.h = U * wide, U
        self.im = Image.new('RGBA', (self.w * S, self.h * S), (base + (255,)) if base else (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)
        self.rng = random.Random(seed)

    def rect(self, x, y, w, h, c):
        if w > 0 and h > 0:
            self.d.rectangle([x * S, y * S, (x + w) * S - 1, (y + h) * S - 1], fill=c + (255,))

    def poly(self, pts, c):
        self.d.polygon([(x * S, y * S) for x, y in pts], fill=c + (255,))

    def oval(self, x, y, rx, ry, c):
        self.d.ellipse([(x - rx) * S, (y - ry) * S, (x + rx) * S, (y + ry) * S], fill=c + (255,))

    def line(self, pts, c, w):
        self.d.line([(x * S, y * S) for x, y in pts], fill=c + (255,), width=max(1, int(w * S)), joint='curve')

    def blade(self, x, y, lean, high, wide, c):
        """根から先へ細くなる葉。lean は先の横のずれ"""
        left, right = [], []
        for i in range(9):
            t = i / 8.0
            px = x + lean * t * t
            py = y - high * t
            half = wide * 0.5 * (1 - t) ** 0.7 + 0.25
            left.append((px - half, py))
            right.append((px + half, py))
        self.poly(left + right[::-1], c)

    def leaf(self, x, y, ang, long, wide, c, vein=True):
        """付け根から ang（度、0 が右、90 が上）へ伸びる木の葉"""
        a = math.radians(ang)
        ux, uy = math.cos(a), -math.sin(a)
        vx, vy = -uy, ux
        up, down = [], []
        for i in range(9):
            t = i / 8.0
            half = wide * 0.5 * math.sin(math.pi * min(1, t * 0.96 + 0.02)) ** 0.8
            up.append((x + ux * long * t + vx * half, y + uy * long * t + vy * half))
            down.append((x + ux * long * t - vx * half, y + uy * long * t - vy * half))
        self.poly(up + down[::-1], c)
        if vein:
            self.line([(x, y), (x + ux * long * 0.9, y + uy * long * 0.9)], dim(c, 1.28), max(0.7, wide * 0.08))

    def scribble(self, x, y, w, c, high=2.4):
        at = x
        while at < x + w - 1.5:
            k = min(self.rng.uniform(2.5, 8), x + w - at)
            self.rect(at, y, k, high, c)
            at += k + self.rng.choice([1.4, 2, 3])

    def text(self, x, y, w, rows, step, c, high=2.2):
        for i in range(rows):
            self.scribble(x, y + i * step, w * (0.55 if i == rows - 1 else self.rng.uniform(0.86, 1.0)), c, high)

    def done(self):
        return self.im.resize((self.w, self.h), Image.LANCZOS)


GREENS = [(86, 112, 44), (102, 128, 52), (72, 98, 40), (120, 140, 62), (64, 88, 38)]


def grass(seed, tall, n, dry=0.0, wide=2):
    c = Cell(wide, None, seed)
    r = c.rng
    for i in range(n):
        x = r.uniform(6, c.w - 6)
        edge = 1 - abs(x / c.w - 0.5) * 0.9
        col = r.choice(GREENS)
        if r.random() < dry:
            col = r.choice([(168, 150, 92), (146, 132, 78)])
        col = mix(dim(col, 0.72), dim(col, 1.18), i / float(n))
        c.blade(x, 128, r.uniform(-20, 20), tall * edge * r.uniform(0.45, 1.0), r.uniform(3.4, 5.4), col)
    return c.done()


def daffodil(seed, heads):
    c = Cell(1, None, seed)
    r = c.rng
    for i in range(22):
        c.blade(r.uniform(18, 110), 128, r.uniform(-20, 20), r.uniform(46, 84), 5.5, mix((58, 92, 52), (106, 140, 74), i / 22.0))
    spots = [(20 + (88.0 * i / max(1, heads - 1)) + r.uniform(-6, 6), r.uniform(18, 58)) for i in range(heads)]
    for x, y in spots:
        c.line([(64 + (x - 64) * 0.62, 128), (x, y)], (98, 132, 62), 2.4)
    for x, y in sorted(spots, key=lambda p: p[1]):
        k = r.uniform(0.9, 1.1)
        spin = r.uniform(0, 60)
        for j in range(6):
            a = math.radians(spin + j * 60)
            c.oval(x + math.cos(a) * 7.4 * k, y + math.sin(a) * 6.6 * k, 5.6 * k, 5.2 * k, (246, 218, 84) if j % 2 else (232, 196, 58))
        c.oval(x, y + 0.5, 5.4 * k, 5.2 * k, (222, 132, 26))
        c.oval(x, y + 0.2, 3.2 * k, 3.0 * k, (176, 88, 18))
    return c.done()


def crocus(seed, cols):
    c = Cell(1, None, seed)
    r = c.rng
    for i in range(34):
        c.blade(r.uniform(8, 120), 128, r.uniform(-16, 16), r.uniform(22, 52), 3.0, mix((60, 88, 40), (112, 140, 70), i / 34.0))
    for i in range(9):
        x = 12 + i * 13 + r.uniform(-3, 3)
        y = r.uniform(62, 92)
        col = r.choice(cols)
        c.line([(x, 128), (x, y + 12)], (212, 214, 190), 3.4)
        c.poly([(x - 9, y - 8), (x - 5, y + 18), (x + 5, y + 18), (x + 9, y - 8), (x + 4, y - 2), (x, y - 15), (x - 4, y - 2)], col)
        c.poly([(x - 3.6, y - 5), (x - 2, y + 17), (x + 2, y + 17), (x + 3.6, y - 5), (x, y - 13)], dim(col, 1.22))
        c.oval(x, y - 4, 1.7, 3.6, (238, 150, 32))
    return c.done()


def reeds():
    c = Cell(1, None, 31)
    r = c.rng
    for i in range(26):
        col = r.choice([(150, 134, 80), (128, 122, 66), (96, 112, 52), (168, 150, 96)])
        c.blade(r.uniform(22, 106), 128, r.uniform(-34, 34), r.uniform(60, 122), 4.2, col)
    for i in range(5):
        x = 28 + i * 18 + r.uniform(-4, 4)
        top = r.uniform(8, 34)
        c.line([(64 + (x - 64) * 0.6, 128), (x, top)], (134, 118, 70), 2.2)
        c.oval(x, top + 9, 3.6, 11, (92, 58, 34))
    return c.done()


def snowdrop():
    c = Cell(1, None, 32)
    r = c.rng
    for i in range(30):
        c.blade(r.uniform(10, 118), 128, r.uniform(-16, 16), r.uniform(26, 60), 3.4, mix((70, 102, 66), (122, 150, 100), i / 30.0))
    for i in range(10):
        x = 12 + i * 11.6
        y = r.uniform(52, 82)
        c.line([(x + 3, 128), (x + 2, y - 5), (x - 2, y - 6), (x - 4, y)], (112, 144, 86), 2.0)
        c.poly([(x - 9, y + 13), (x - 6, y - 2), (x - 2, y - 2), (x + 1, y + 13), (x - 4, y + 16)], (236, 240, 232))
        c.rect(x - 5.4, y + 9, 3, 3, (110, 160, 84))
    return c.done()


def leaves(seed, n):
    """地面に散った落ち葉。真上から見た絵"""
    c = Cell(1, None, seed)
    r = c.rng
    for _ in range(n):
        a = r.uniform(0, math.tau)
        d = 58 * r.random() ** 0.62
        col = r.choice([(150, 98, 46), (122, 78, 40), (176, 126, 60), (104, 70, 42), (164, 110, 40)])
        c.leaf(64 + math.cos(a) * d * 0.88, 64 + math.sin(a) * d * 0.88, r.uniform(0, 360), r.uniform(9, 15), r.uniform(7, 10), col)
    return c.done()


def pads():
    c = Cell(1, None, 35)
    r = c.rng
    for x, y, q in [(40, 40, 24), (84, 62, 27), (44, 92, 20), (92, 104, 14), (88, 22, 13), (18, 68, 11)]:
        col = r.choice([(76, 112, 52), (92, 126, 60), (66, 98, 50)])
        c.oval(x, y, q, q, dim(col, 0.8))
        c.oval(x - 0.6, y - 0.6, q - 1.6, q - 1.6, col)
        a = r.uniform(0, math.tau)
        for k in range(7):
            b = a + 0.5 + k * 0.88
            c.line([(x, y), (x + math.cos(b) * q * 0.85, y + math.sin(b) * q * 0.85)], dim(col, 1.18), 0.9)
        c.d.polygon([(x * S, y * S), ((x + math.cos(a - 0.2) * q * 1.2) * S, (y + math.sin(a - 0.2) * q * 1.2) * S),
                     ((x + math.cos(a + 0.2) * q * 1.2) * S, (y + math.sin(a + 0.2) * q * 1.2) * S)], fill=(0, 0, 0, 0))
    return c.done()


def ivy():
    """上から垂れるつた"""
    c = Cell(1, None, 36)
    r = c.rng
    for i in range(8):
        x = 10 + i * 15.5
        end = r.uniform(58, 124)
        c.line([(x, 0), (x + r.uniform(-6, 6), end)], (74, 66, 40), 1.6)
    for i in range(150):
        x = r.uniform(6, 122)
        lim = 124 - abs(math.sin(x * 0.11)) * 46
        y = r.uniform(4, lim)
        col = mix((44, 70, 34), (98, 126, 60), r.random())
        c.leaf(x, y, r.uniform(200, 340), r.uniform(10, 15), r.uniform(9, 12), col)
    return c.done()


def spray():
    """常緑の植え込みの葉の札。縁が不揃い"""
    c = Cell(2, None, 37)
    r = c.rng
    for i in range(620):
        x = r.uniform(8, 248)
        lim = 14 + 22 * abs(math.sin(x * 0.05 + 1)) + r.uniform(0, 12)
        y = r.uniform(lim, 126)
        t = i / 620.0
        col = mix((36, 56, 28), (104, 128, 58), t * r.uniform(0.6, 1.0))
        c.leaf(x, y, r.uniform(30, 150), r.uniform(9, 14), r.uniform(6, 9), col, t > 0.5)
    return c.done()


def potted(kind):
    """鉢の植物。根元が升の下の端の真ん中"""
    c = Cell(1, None, 50 + kind)
    r = c.rng
    if kind == 0:  # オリヅルラン
        for i in range(46):
            lean = r.uniform(-58, 58)
            t = i / 46.0
            pts_c = mix((74, 108, 52), (150, 176, 104), t)
            x = 64 + lean * 0.12
            up = r.uniform(40, 96)
            pts = [(x + lean * k * k * 0.95, 126 - math.sin(k * 2.2) * up) for k in [j / 8.0 for j in range(9)]]
            c.line(pts, pts_c, 3.4)
            c.line(pts, mix(pts_c, (226, 232, 190), 0.6), 1.2)
    elif kind == 1:  # ゼラニウム
        for i in range(60):
            x, y = r.gauss(64, 24), r.uniform(56, 122)
            col = mix((50, 84, 40), (112, 142, 66), i / 60.0)
            c.oval(x, y, 9, 8, dim(col, 0.8))
            c.oval(x - 0.6, y - 0.8, 7.6, 6.6, col)
        for x, y in [(34, 40), (62, 24), (92, 38), (48, 60), (80, 58)]:
            c.line([(64, 110), (x, y)], (92, 124, 58), 2)
            for _ in range(20):
                c.oval(x + r.gauss(0, 6), y + r.gauss(0, 5), 3.8, 3.6, r.choice([(214, 52, 44), (232, 82, 66), (182, 34, 38)]))
    elif kind == 2:  # シダ
        for i in range(17):
            a = math.radians(14 + i * 9.5)
            n = 14
            long = r.uniform(58, 86)
            for k in range(n):
                t = k / float(n)
                x = 64 + math.cos(a) * long * t
                y = 124 - math.sin(a) * long * 1.25 * t + 26 * t * t
                q = 11 * (1 - t) + 3
                col = mix((52, 86, 40), (118, 152, 72), (i % 4) / 4.0 + t * 0.2)
                c.line([(x - q * math.sin(a), y - q * 0.4), (x, y), (x + q * math.sin(a), y - q * 0.2)], col, 2.6)
    elif kind == 3:  # 大きな葉の鉢
        for i in range(13):
            a = 20 + i * 11.8
            col = mix((36, 72, 42), (84, 124, 70), (i * 5 % 13) / 13.0)
            q = r.uniform(26, 58)
            x = 64 + math.cos(math.radians(a)) * q
            y = 122 - math.sin(math.radians(a)) * q * 1.1
            c.line([(64, 126), (x, y)], (86, 108, 58), 2.4)
            c.leaf(x, y, a + r.uniform(-24, 24), 36, 22, col)
    elif kind == 4:  # チューリップ
        for i in range(16):
            c.blade(r.uniform(28, 100), 127, r.uniform(-26, 26), r.uniform(40, 72), 9, mix((74, 108, 66), (132, 162, 104), i / 16.0))
        for i in range(6):
            x = 22 + i * 17
            y = 30 + (i * 13 % 26)
            col = [(206, 48, 58), (238, 176, 60), (222, 104, 128)][i % 3]
            c.line([(64 + (x - 64) * 0.5, 127), (x, y + 8)], (112, 144, 84), 2.6)
            c.poly([(x - 8.5, y - 9), (x - 8, y + 8), (x, y + 13), (x + 8, y + 8), (x + 8.5, y - 9), (x + 4, y - 3), (x, y - 11), (x - 4, y - 3)], col)
            c.poly([(x - 3, y - 4), (x - 3, y + 10), (x + 3, y + 10), (x + 3, y - 4), (x, y - 10)], dim(col, 1.2))
    elif kind == 5:  # プリムラ
        for i in range(26):
            c.leaf(64, 122, r.uniform(8, 172), r.uniform(34, 58), 18, mix((60, 94, 40), (122, 150, 72), i / 26.0))
        for i in range(26):
            x, y = r.gauss(64, 25), r.gauss(74, 13)
            col = [(240, 226, 120), (198, 70, 122), (112, 78, 176), (238, 238, 226)][i % 4]
            for j in range(5):
                a = j * math.tau / 5
                c.oval(x + math.cos(a) * 4, y + math.sin(a) * 3.8, 3.4, 3.2, col)
            c.oval(x, y, 2.2, 2.2, (232, 170, 40))
    elif kind == 6:  # 吊り鉢。鎖と籠ごと描く
        c.line([(64, 0), (30, 58)], (60, 58, 54), 1.6)
        c.line([(64, 0), (98, 58)], (60, 58, 54), 1.6)
        c.poly([(30, 56), (98, 56), (86, 84), (64, 92), (42, 84)], (92, 66, 40))
        for i in range(120):
            a = r.uniform(0, math.tau)
            x, y = 64 + math.cos(a) * 46 * r.random() ** 0.5, 66 + math.sin(a) * 26 * r.random() ** 0.5 + abs(r.gauss(0, 12))
            c.leaf(x, y, r.uniform(180, 360), 11, 7, mix((52, 84, 40), (120, 148, 70), i / 120.0))
        for i in range(44):
            a = r.uniform(0, math.tau)
            x, y = 64 + math.cos(a) * 44 * r.random() ** 0.5, 68 + math.sin(a) * 26 * r.random() ** 0.5
            c.oval(x, y, 4.2, 4, [(204, 82, 146), (238, 234, 226), (142, 92, 188)][i % 3])
            c.oval(x, y, 1.4, 1.4, (240, 220, 120))
    else:  # 台所の香草
        for i in range(120):
            x, y = r.gauss(64, 22), r.uniform(36, 124)
            c.leaf(x, y, r.uniform(20, 160), r.uniform(9, 14), 7, mix((66, 104, 44), (146, 178, 88), i / 120.0))
    return c.done()


INK = (44, 46, 54)
PAPER = (232, 228, 214)


def advert(kind):
    """電車の広告。横長"""
    base = [(28, 74, 128), (226, 188, 64), (214, 226, 224), (150, 36, 44), (36, 96, 84), (238, 228, 206)][kind]
    c = Cell(2, base, 70 + kind)
    if kind == 0:  # 浜辺の旅
        for i in range(12):
            c.rect(96, i * 6, 160, 6, mix((96, 176, 220), (214, 232, 232), i / 11.0))
        c.rect(96, 66, 160, 24, (36, 122, 158))
        c.poly([(96, 98), (150, 86), (256, 80), (256, 128), (96, 128)], (232, 204, 146))
        c.oval(214, 26, 13, 13, (252, 236, 168))
        c.poly([(142, 74), (142, 38), (172, 74)], (244, 244, 238))
        c.rect(136, 74, 42, 6, (170, 60, 48))
        c.line([(238, 116), (232, 60)], (110, 78, 46), 4)
        for a in (20, 60, 110, 150, 200, 340):
            c.leaf(232, 60, a, 34, 9, (46, 104, 62), False)
        c.scribble(10, 16, 78, (246, 240, 224), 12)
        c.scribble(10, 36, 62, (246, 240, 224), 12)
        c.text(10, 64, 76, 4, 8, (190, 214, 232))
        c.rect(10, 104, 46, 14, (240, 196, 72))
    elif kind == 1:  # 飲み物
        c.poly([(0, 128), (110, 0), (190, 0), (60, 128)], (240, 212, 110))
        c.poly([(170, 14), (222, 14), (214, 118), (178, 118)], (250, 246, 232))
        c.poly([(172, 40), (220, 40), (214, 116), (178, 116)], (198, 74, 34))
        c.oval(196, 78, 15, 15, (250, 232, 190))
        c.line([(206, 40), (222, 0)], (206, 44, 52), 4)
        c.scribble(12, 20, 130, (126, 42, 26), 20)
        c.scribble(12, 50, 100, (126, 42, 26), 12)
        c.text(12, 78, 116, 4, 9, (112, 70, 28))
    elif kind == 2:  # 本
        c.rect(150, 0, 106, 128, (72, 92, 104))
        c.poly([(172, 18), (228, 12), (236, 112), (180, 118)], (190, 62, 50))
        c.oval(206, 58, 16, 20, (238, 204, 160))
        c.rect(184, 24, 40, 6, (244, 226, 190))
        c.scribble(12, 14, 124, (40, 56, 66), 14)
        c.scribble(12, 34, 86, (40, 56, 66), 14)
        c.text(12, 62, 122, 5, 9, (92, 108, 112))
        c.rect(12, 110, 60, 9, (190, 62, 50))
    elif kind == 3:  # 芝居
        c.poly([(150, 128), (186, 0), (226, 0), (252, 128)], (236, 186, 92))
        c.oval(202, 44, 13, 15, (64, 24, 30))
        c.poly([(178, 128), (188, 58), (216, 58), (228, 128)], (64, 24, 30))
        for x in range(0, 256, 16):
            c.oval(x + 8, 4, 3, 3, (250, 224, 150))
            c.oval(x + 8, 124, 3, 3, (250, 224, 150))
        c.scribble(14, 22, 122, (248, 226, 176), 20)
        c.scribble(14, 50, 96, (248, 226, 176), 14)
        c.text(14, 80, 112, 3, 11, (232, 170, 150), 3)
    elif kind == 4:  # 学校
        c.rect(0, 0, 100, 128, (228, 212, 178))
        for i, col in enumerate([(92, 60, 44), (218, 168, 126), (142, 96, 70)]):
            x = 20 + i * 30
            c.oval(x, 58, 12, 14, col)
            c.oval(x, 48, 13, 8, dim(col, 0.4))
            c.poly([(x - 17, 128), (x - 12, 76), (x + 12, 76), (x + 17, 128)], [(196, 60, 54), (54, 96, 150), (232, 180, 62)][i])
        c.scribble(112, 16, 132, (240, 236, 214), 16)
        c.scribble(112, 40, 92, (240, 236, 214), 12)
        c.text(112, 66, 128, 4, 9, (178, 214, 196))
        c.rect(112, 106, 74, 13, (240, 196, 72))
    else:  # 茶
        c.oval(196, 74, 46, 40, (182, 206, 178))
        c.poly([(160, 52), (222, 52), (214, 104), (170, 104)], (244, 244, 240))
        c.line([(220, 62), (238, 66), (234, 86), (218, 88)], (244, 244, 240), 6)
        c.oval(191, 53, 31, 7, (138, 74, 34))
        for x in (180, 196):
            c.line([(x, 42), (x + 5, 30), (x - 3, 18), (x + 3, 6)], (206, 206, 196), 3)
        c.scribble(12, 20, 112, (62, 96, 62), 18)
        c.scribble(12, 46, 78, (62, 96, 62), 12)
        c.text(12, 76, 120, 4, 9, (118, 112, 92))
    c.rect(0, 0, c.w, 2, dim(base, 0.5))
    c.rect(0, 126, c.w, 2, dim(base, 0.5))
    return c.done()


def linemap():
    """路線図。横に四升"""
    c = Cell(4, (238, 238, 232), 80)
    c.rect(0, 0, 512, 16, (28, 62, 138))
    c.scribble(10, 5, 130, (240, 240, 236), 6)
    c.line([(20, 74), (492, 74)], (232, 122, 34), 8)
    for i in range(17):
        x = 24 + i * 29
        c.line([(x, 74), (x, 66 if i % 2 else 82)], (232, 122, 34), 5)
        y0 = 22 if i % 2 else 90
        for k in range(3):
            c.line([(x - 8 + k * 6, y0 + 34 if i % 2 else y0), (x + 6 + k * 6, y0 + 10 if i % 2 else y0 + 26)], INK, 2)
        if i % 4 == 1:
            c.oval(x, 74, 7.4, 7.4, INK)
            c.oval(x, 74, 4.6, 4.6, (248, 248, 244))
    for x0, col in ((110, (176, 40, 52)), (250, (34, 110, 70)), (396, (40, 88, 170))):
        c.line([(x0, 18), (x0 + 30, 74), (x0 + 30, 126)], col, 5)
    return c.done()


def worldmap():
    c = Cell(2, (118, 170, 200), 81)
    for x in range(0, 256, 24):
        c.rect(x, 0, 0.8, 128, (150, 192, 214))
    for y in range(0, 128, 20):
        c.rect(0, y, 256, 0.8, (150, 192, 214))
    lands = [([(18, 20), (62, 14), (86, 26), (70, 46), (58, 48), (52, 62), (40, 52), (24, 38)], (214, 178, 92)),
             ([(58, 64), (80, 70), (84, 86), (70, 114), (62, 108), (58, 82)], (116, 164, 92)),
             ([(82, 8), (102, 8), (98, 22), (86, 22)], (232, 226, 208)),
             ([(112, 26), (134, 18), (146, 28), (140, 42), (120, 46), (110, 38)], (204, 106, 92)),
             ([(110, 52), (140, 50), (156, 66), (142, 100), (132, 104), (124, 78), (110, 66)], (226, 190, 84)),
             ([(146, 14), (228, 12), (240, 26), (216, 42), (206, 60), (192, 58), (184, 72), (172, 54), (154, 52), (146, 34)], (150, 178, 98)),
             ([(190, 40), (218, 42), (206, 60), (192, 56)], (222, 138, 82)),
             ([(204, 84), (232, 80), (240, 98), (222, 108), (204, 100)], (212, 122, 120)),
             ([(20, 118), (240, 118), (240, 126), (20, 126)], (236, 234, 224))]
    for pts, col in lands:
        c.poly(pts, col)
        c.line(pts + [pts[0]], dim(col, 0.7), 1.2)
    c.rect(0, 0, 256, 5, (240, 236, 220))
    c.rect(0, 123, 256, 5, (240, 236, 220))
    c.rect(0, 0, 5, 128, (240, 236, 220))
    c.rect(251, 0, 5, 128, (240, 236, 220))
    return c.done()


def periodic():
    c = Cell(2, (240, 238, 226), 82)
    c.scribble(70, 6, 116, INK, 8)
    cols = [(226, 118, 96), (238, 188, 92), (240, 224, 130), (150, 196, 130), (120, 182, 196), (150, 146, 206), (218, 150, 186)]
    for row in range(7):
        for k in range(18):
            if row == 0 and 0 < k < 17:
                continue
            if row in (1, 2) and 1 < k < 12:
                continue
            col = cols[0] if k == 0 else cols[1] if k == 1 else cols[2] if k < 12 else cols[3 + (k - 12) // 2 % 4]
            x, y = 9 + k * 13.3, 20 + row * 12.2
            c.rect(x, y, 12.2, 11.2, col)
            c.rect(x + 3, y + 3.6, 6, 4, dim(col, 0.42))
    for row in range(2):
        for k in range(14):
            col = cols[(5 + row) % 7]
            c.rect(49 + k * 13.3, 108 + row * 9, 12.2, 8, col)
    return c.done()


def poster(kind):
    base = [(38, 58, 92), (242, 236, 220), (232, 192, 74), (84, 44, 84)][kind]
    c = Cell(1, base, 90 + kind)
    if kind == 0:  # 火山の断面
        c.poly([(0, 128), (50, 42), (76, 42), (128, 128)], (120, 78, 54))
        c.poly([(56, 42), (70, 42), (76, 128), (50, 128)], (232, 92, 36))
        c.poly([(24, 104), (102, 104), (128, 128), (0, 128)], (166, 98, 56))
        c.poly([(56, 44), (52, 128), (74, 128), (70, 44)], (244, 132, 44))
        for x, y, q in [(62, 28, 15), (48, 20, 11), (78, 18, 13), (62, 12, 12)]:
            c.oval(x, y, q, q * 0.8, (156, 156, 164))
        c.scribble(6, 116, 40, (246, 236, 210), 6)
    elif kind == 1:  # 心臓のつくり
        c.rect(0, 0, 128, 18, (176, 44, 50))
        c.scribble(12, 6, 100, (246, 240, 226), 7)
        c.poly([(36, 48), (60, 38), (92, 50), (96, 78), (66, 112), (40, 84)], (198, 58, 56))
        c.poly([(66, 48), (92, 52), (94, 78), (68, 104)], (74, 92, 164))
        c.line([(58, 44), (56, 26), (76, 26), (78, 44)], (206, 74, 70), 8)
        for x, y, q in [(8, 40, 24), (100, 36, 24), (6, 92, 26), (98, 100, 26)]:
            c.text(x, y, q, 3, 5, INK, 2)
            c.line([(x + q * 0.5, y + 7), (64, 74)], (120, 116, 110), 1)
    elif kind == 2:  # 図形と式
        c.rect(6, 6, 116, 116, (250, 244, 224))
        c.poly([(22, 66), (22, 26), (66, 66)], (76, 132, 186))
        c.oval(92, 44, 20, 20, (206, 78, 66))
        c.line([(92, 44), (112, 44)], (250, 244, 224), 2)
        for i in range(6):
            c.rect(20 + i * 15, 110 - (i * 7 % 30) - 6, 10, (i * 7 % 30) + 6, [(86, 150, 98), (226, 160, 58)][i % 2])
        c.scribble(20, 12, 86, INK, 7)
    else:  # 読書週間
        c.poly([(16, 72), (62, 80), (62, 112), (16, 104)], (246, 240, 222))
        c.poly([(112, 72), (66, 80), (66, 112), (112, 104)], (232, 224, 204))
        for i in range(4):
            c.line([(22, 80 + i * 6), (56, 86 + i * 6)], (150, 146, 140), 1.4)
            c.line([(72, 86 + i * 6), (106, 80 + i * 6)], (150, 146, 140), 1.4)
        for x, y, q, col in [(40, 40, 8, (242, 208, 88)), (64, 26, 11, (226, 112, 126)), (90, 42, 8, (124, 190, 210)), (22, 24, 5, (242, 208, 88)), (106, 20, 6, (160, 210, 130))]:
            c.poly([(x, y - q), (x + q * 0.3, y - q * 0.3), (x + q, y), (x + q * 0.3, y + q * 0.3), (x, y + q), (x - q * 0.3, y + q * 0.3), (x - q, y), (x - q * 0.3, y - q * 0.3)], col)
        c.scribble(14, 52, 100, (248, 240, 220), 9)
    return c.done()


def kid(kind):
    c = Cell(1, [(238, 236, 224), (206, 226, 236), (244, 232, 196), (236, 236, 230)][kind], 100 + kind)
    if kind == 0:  # 家と日
        c.rect(0, 100, 128, 28, (108, 164, 76))
        c.rect(34, 58, 50, 44, (206, 96, 70))
        c.poly([(28, 60), (59, 30), (90, 60)], (96, 70, 60))
        c.rect(52, 78, 13, 24, (70, 100, 166))
        c.rect(39, 66, 10, 10, (250, 236, 150))
        c.rect(70, 66, 10, 10, (250, 236, 150))
        c.oval(106, 22, 13, 13, (246, 200, 60))
        for i in range(8):
            a = i * math.tau / 8
            c.line([(106 + math.cos(a) * 16, 22 + math.sin(a) * 16), (106 + math.cos(a) * 24, 22 + math.sin(a) * 24)], (246, 200, 60), 2.6)
        for x in (12, 100, 114):
            c.line([(x, 112), (x, 94)], (70, 130, 60), 2.4)
            c.oval(x, 91, 5, 5, (222, 80, 130))
    elif kind == 1:  # 手をつなぐ家族
        c.rect(0, 108, 128, 20, (124, 178, 90))
        for x, h, col, hair in [(28, 62, (64, 100, 170), (70, 48, 36)), (62, 56, (200, 66, 84), (120, 80, 40)), (94, 38, (238, 184, 60), (120, 80, 40))]:
            y = 112
            c.poly([(x - 11, y), (x - 6, y - h * 0.62), (x + 6, y - h * 0.62), (x + 11, y)], col)
            c.oval(x, y - h * 0.8, 9, 9.5, (240, 204, 166))
            c.oval(x, y - h * 0.94, 9.5, 5, hair)
            c.line([(x - 18, y - h * 0.35), (x, y - h * 0.52), (x + 18, y - h * 0.35)], (240, 204, 166), 3)
        for x, y in [(24, 18), (84, 14)]:
            c.oval(x, y, 15, 6, (248, 250, 250))
    elif kind == 2:  # 手形の花
        for x, y, col in [(36, 44, (210, 70, 76)), (90, 40, (70, 116, 188)), (62, 82, (226, 150, 48))]:
            c.line([(x, y), (62, 126)], (86, 146, 70), 4)
            c.oval(x, y, 12, 12, col)
            for a in (200, 235, 268, 300, 340):
                b = math.radians(a)
                c.line([(x, y), (x + math.cos(b) * 25, y + math.sin(b) * 25)], col, 7)
    else:  # 猫
        c.oval(66, 86, 30, 26, (226, 146, 66))
        c.oval(50, 48, 21, 19, (226, 146, 66))
        c.poly([(33, 40), (35, 18), (49, 32)], (226, 146, 66))
        c.poly([(54, 31), (66, 18), (68, 40)], (226, 146, 66))
        c.line([(94, 92), (116, 78), (110, 52)], (226, 146, 66), 8)
        for x in (42, 57):
            c.oval(x, 46, 3, 4, (40, 40, 40))
        c.oval(50, 54, 2.6, 2, (190, 80, 90))
        for d in (-6, 0, 6):
            c.line([(38, 56 + d * 0.3), (18, 54 + d)], (70, 60, 50), 1.4)
            c.line([(62, 56 + d * 0.3), (82, 54 + d)], (70, 60, 50), 1.4)
        c.rect(0, 110, 128, 18, (116, 150, 200))
    return c.done()


def photo(kind):
    """額に入った写真"""
    c = Cell(1, (72, 50, 34), 110 + kind)
    c.rect(5, 5, 118, 118, (112, 82, 54))
    c.rect(9, 9, 110, 110, (232, 226, 210))
    if kind == 0:  # 夫婦
        for i in range(8):
            c.rect(20, 20 + i * 11, 88, 11, mix((150, 172, 176), (196, 184, 148), i / 7.0))
        for x, col, hair in [(50, (54, 60, 76), (60, 44, 34)), (78, (222, 214, 198), (150, 104, 60))]:
            c.poly([(x - 19, 108), (x - 14, 76), (x + 14, 76), (x + 19, 108)], col)
            c.oval(x, 60, 10, 12, (218, 174, 140))
            c.oval(x, 51, 11.5, 7, hair)
    else:  # 海辺の丘
        c.rect(20, 20, 88, 88, (156, 190, 206))
        c.oval(84, 34, 15, 5, (232, 236, 236))
        c.rect(20, 62, 88, 20, (76, 122, 146))
        c.poly([(20, 108), (20, 58), (52, 66), (76, 88), (108, 92), (108, 108)], (110, 132, 70))
        c.rect(36, 52, 9, 14, (236, 234, 222))
        c.poly([(34, 53), (40.5, 46), (47, 53)], (170, 72, 52))
    return c.done()


def calendar():
    c = Cell(1, (240, 238, 228), 120)
    for i in range(7):
        c.rect(0, i * 8, 128, 8, mix((130, 176, 204), (226, 220, 184), i / 6.0))
    c.poly([(0, 56), (34, 28), (58, 44), (86, 22), (128, 50), (128, 58), (0, 58)], (90, 124, 78))
    c.scribble(40, 62, 48, (176, 50, 50), 6)
    for r in range(5):
        for k in range(7):
            c.rect(8 + k * 16.4, 74 + r * 10.4, 6, 5, (176, 50, 50) if k == 6 else INK)
    c.line([(37, 84), (47, 96)], (204, 50, 60), 2)
    c.line([(47, 84), (37, 96)], (204, 50, 60), 2)
    return c.done()


def notice():
    """団地と公園の掲示。紙が何枚か重なって留まる"""
    c = Cell(1, (126, 96, 62), 121)
    for x, y, w, h, col, head in [(6, 8, 50, 62, PAPER, (176, 48, 50)), (62, 6, 58, 42, (238, 220, 128), (44, 84, 146)),
                                  (66, 54, 52, 66, (204, 224, 214), (40, 110, 80)), (10, 76, 46, 44, (240, 238, 232), INK)]:
        c.rect(x + 1.5, y + 2, w, h, (84, 62, 40))
        c.rect(x, y, w, h, col)
        c.scribble(x + 5, y + 6, w - 10, head, 6)
        c.text(x + 5, y + 18, w - 10, int((h - 22) / 6), 6, dim(INK, 1.6), 2)
        c.oval(x + w * 0.5, y + 2, 2.4, 2.4, (200, 46, 50))
    return c.done()


def laundry():
    """物干しの綱に掛けた洗濯物。綱は升の上の端"""
    c = Cell(2, None, 130)
    c.line([(0, 3), (256, 3)], (214, 210, 196), 2)

    def shirt(x, w, col):
        c.poly([(x, 4), (x + w, 4), (x + w + 13, 34), (x + w + 2, 40), (x + w - 3, 26), (x + w - 1, 78), (x + 1, 78), (x + 3, 26), (x - 2, 40), (x - 13, 34)], col)
        c.poly([(x + w * 0.62, 4), (x + w, 4), (x + w - 1, 78), (x + w * 0.7, 78)], dim(col, 0.84))
        c.poly([(x + w * 0.32, 3), (x + w * 0.68, 3), (x + w * 0.5, 12)], dim(col, 0.62))

    shirt(20, 32, (188, 58, 60))
    c.rect(72, 4, 48, 104, (226, 222, 206))
    for i in range(5):
        c.rect(72 + i * 10, 4, 4, 104, (104, 146, 184))
    c.rect(108, 4, 12, 104, (188, 190, 182))
    shirt(142, 30, (86, 128, 166))
    c.poly([(188, 4), (214, 4), (218, 96), (205, 96), (201, 30), (197, 96), (184, 96)], (62, 74, 104))
    c.poly([(224, 4), (250, 4), (254, 62), (220, 62)], (232, 190, 84))
    for x in (22, 50, 74, 118, 144, 170, 190, 212, 226, 248):
        c.rect(x - 1.5, 0, 3, 9, (196, 160, 104))
    return c.done()


def bunting():
    """三角の旗の列"""
    c = Cell(2, None, 131)
    c.line([(0, 4), (64, 14), (128, 18), (192, 14), (256, 4)], (232, 228, 214), 2.2)
    cols = [(204, 58, 60), (238, 190, 70), (70, 124, 184), (238, 234, 220), (92, 156, 96)]
    for i in range(9):
        x = 4 + i * 28
        y = 18 - abs(x + 12 - 128) * 0.105
        col = cols[i % 5]
        c.poly([(x, y), (x + 25, y), (x + 12.5, y + 40)], col)
        c.poly([(x + 16, y), (x + 25, y), (x + 12.5, y + 40)], dim(col, 0.8))
    return c.done()


def paper():
    c = Cell(1, (218, 214, 200), 132)
    c.scribble(8, 8, 112, INK, 13)
    c.rect(8, 27, 112, 1.6, INK)
    c.rect(8, 34, 62, 44, (112, 116, 118))
    c.poly([(8, 78), (26, 52), (44, 64), (70, 44), (70, 78)], (66, 72, 76))
    c.text(76, 34, 44, 8, 5.6, (92, 92, 92), 2.4)
    for k in range(3):
        c.text(8 + k * 38, 84, 34, 7, 5.6, (92, 92, 92), 2.4)
    c.rect(63, 0, 1.6, 128, (180, 176, 164))
    return c.done()


def litter():
    c = Cell(1, None, 133)
    for x, y, w, h, a, col in [(24, 26, 34, 16, 20, (236, 142, 74)), (74, 40, 36, 18, -34, (234, 230, 214)), (34, 82, 28, 14, 62, (236, 142, 74)), (84, 92, 26, 20, 12, (120, 170, 196))]:
        r = math.radians(a)
        ux, uy, vx, vy = math.cos(r), math.sin(r), -math.sin(r), math.cos(r)
        c.poly([(x + ux * p * w / 2 + vx * q * h / 2, y + uy * p * w / 2 + vy * q * h / 2) for p, q in [(-1, -1), (1, -1), (1, 1), (-1, 1)]], col)
        c.line([(x - ux * w * 0.35, y - uy * w * 0.35), (x + ux * w * 0.3, y + uy * w * 0.3)], dim(col, 0.5), 2.2)
    return c.done()


def bag():
    """背負い鞄の表"""
    c = Cell(1, (52, 74, 118), 134)
    c.rect(0, 0, 128, 6, (34, 48, 80))
    c.rect(10, 60, 108, 58, (66, 92, 142))
    c.rect(10, 60, 108, 5, (228, 224, 208))
    c.rect(10, 14, 108, 3, (30, 42, 70))
    c.rect(58, 66, 12, 5, (200, 196, 182))
    c.oval(34, 38, 9, 9, (232, 186, 70))
    c.rect(82, 28, 24, 16, (196, 60, 62))
    c.rect(0, 118, 128, 10, (34, 48, 80))
    return c.done()


def towel():
    c = Cell(1, (232, 228, 214), 135)
    for i in range(4):
        c.rect(12 + i * 30, 0, 9, 128, (190, 66, 62))
        c.rect(0, 12 + i * 30, 128, 9, (206, 120, 108))
        for k in range(4):
            c.rect(12 + i * 30, 12 + k * 30, 9, 9, (150, 40, 44))
    return c.done()


LAYOUT = [
    (0, 0, lambda: grass(1, 116, 130, 0.16)), (2, 0, lambda: grass(2, 74, 150, 0.08)),
    (4, 0, lambda: daffodil(3, 6)), (5, 0, lambda: daffodil(4, 4)),
    (6, 0, lambda: crocus(5, [(126, 82, 176), (150, 112, 204), (222, 214, 236)])), (7, 0, lambda: crocus(6, [(240, 184, 52), (246, 208, 96), (236, 234, 222)])),
    (0, 1, reeds), (1, 1, snowdrop), (2, 1, lambda: leaves(33, 34)), (3, 1, lambda: leaves(34, 18)), (4, 1, pads), (5, 1, ivy), (6, 1, spray),
] + [(i, 2, (lambda k: lambda: potted(k))(i)) for i in range(8)] \
  + [(i * 2, 3, (lambda k: lambda: advert(k))(i)) for i in range(4)] \
  + [(0, 4, linemap), (4, 4, lambda: advert(4)), (6, 4, lambda: advert(5)),
     (0, 5, worldmap), (2, 5, periodic)] \
  + [(4 + i, 5, (lambda k: lambda: poster(k))(i)) for i in range(4)] \
  + [(i, 6, (lambda k: lambda: kid(k))(i)) for i in range(4)] \
  + [(4, 6, lambda: photo(0)), (5, 6, lambda: photo(1)), (6, 6, calendar), (7, 6, notice),
     (0, 7, laundry), (2, 7, bunting), (4, 7, paper), (5, 7, litter), (6, 7, bag), (7, 7, towel)]


def bleed(im):
    """抜いた所の色を近くの色で埋める。縮めた時に縁が黒ずまないように"""
    small = im
    layers = []
    while small.width > 8:
        layers.append(small)
        small = small.resize((small.width // 2, small.height // 2), Image.BOX)
    fill = Image.new('RGB', im.size, (96, 104, 60))
    for layer in reversed(layers):
        big = layer.resize(im.size, Image.NEAREST)
        rgb = Image.merge('RGB', big.split()[:3])
        fill.paste(rgb, (0, 0), big.split()[3].point(lambda v: 255 if v > 40 else 0))
    out = fill.convert('RGBA')
    out.putalpha(im.split()[3])
    return out


def main():
    sheet = Image.new('RGBA', (U * 8, U * 8), (0, 0, 0, 0))
    for x, y, draw in LAYOUT:
        sheet.paste(draw(), (x * U, y * U))
    bleed(sheet).save(OUT)
    print(OUT)


if __name__ == '__main__':
    main()
