# -*- coding: utf-8 -*-
"""場面 8 のガレージの床・壁・天井と、市街の建物の壁の繰り返しの絵を描く。

ガレージの三枚（DriveGarageFloor・DriveGarageWall・DriveConcrete）は BuildDrive.Mat が色の代わりにそのまま貼る。
明るさは BuildDrive.Tone の色に合わせて暗く描く。2 m で一周する。
市街の二枚（CityBrickWall・CityStuccoWall）は色に掛けるので明るく描く。3.3 m で一周する。
ここまでは四辺が繋がる。
CityPlane は街路樹のプラタナスの葉と樹皮、CityMotor は停めた車の色の升。どちらも BuildDriveStreet.cs が升の場所を持つ。

    python tools/make-drive-skins.py
"""

import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'unity', 'Assets', 'Textures')
N = 256


def cloud(rng, cells, seed_blur):
    """四辺の繋がる斑。-1..1"""
    small = Image.new('L', (cells, cells))
    small.putdata([rng.randrange(256) for _ in range(cells * cells)])
    big = Image.new('L', (cells * 3, cells * 3))
    for y in range(3):
        for x in range(3):
            big.paste(small, (x * cells, y * cells))
    big = big.resize((N * 3, N * 3), Image.BICUBIC).filter(ImageFilter.GaussianBlur(seed_blur))
    px = big.crop((N, N, N * 2, N * 2)).load()
    return [[(px[x, y] - 128) / 128.0 for x in range(N)] for y in range(N)]


def paint(name, base, rng, gain, draw=None, grain=0.10, rough=0.35):
    im = Image.new('RGB', (N, N), base)
    if draw:
        draw(ImageDraw.Draw(im))
    a, b = cloud(rng, 4, 2), cloud(rng, 13, 1)
    px = im.load()
    for y in range(N):
        for x in range(N):
            k = gain * (1 + rough * a[y][x] + rough * 0.5 * b[y][x] + rng.uniform(-grain, grain))
            px[x, y] = tuple(max(0, min(255, int(v * k))) for v in px[x, y])
    path = os.path.join(OUT, name + '.png')
    im.save(path)
    print(name, os.path.getsize(path) // 1024, 'KB')


def scale(c, k):
    return tuple(int(v * k) for v in c)


def floor(d):
    rng = random.Random(3)
    c = (30, 30, 30)
    for _ in range(3):
        x, y = rng.randrange(N), rng.randrange(N)
        for _ in range(9):
            nx, ny = x + rng.randint(-14, 22), y + rng.randint(4, 20)
            for ox in (-N, 0, N):
                for oy in (-N, 0, N):
                    d.line([(x + ox, y + oy), (nx + ox, ny + oy)], fill=(13, 13, 14), width=1)
            x, y = nx, ny
    d.rectangle([0, 0, N, 3], fill=(12, 12, 13))
    d.rectangle([0, 4, N, 5], fill=scale(c, 1.4))
    for _ in range(16):
        x, y, r = rng.randrange(20, 236), rng.randrange(20, 236), rng.randint(2, 7)
        d.ellipse([x - r, y - r * 0.7, x + r, y + r * 0.7], fill=scale(c, rng.choice([0.6, 0.7, 1.25])))


def wall(d):
    rng = random.Random(4)
    for row in range(8):
        y = row * 32
        for col in range(-1, 4):
            x = col * 64 + (32 if row % 2 else 0)
            k = rng.uniform(0.86, 1.14)
            if col == 3 and row % 2:
                k = 1.0
            d.rectangle([x + 2, y + 2, x + 63, y + 31], fill=scale((38, 38, 40), k))
            d.rectangle([x + 2, y + 2, x + 63, y + 4], fill=scale((52, 52, 54), k))


def ceiling(d):
    rng = random.Random(5)
    for i in range(8):
        d.rectangle([0, i * 32, N, i * 32 + 31], fill=scale((40, 40, 42), rng.uniform(0.86, 1.14)))
        d.rectangle([0, i * 32, N, i * 32 + 1], fill=(20, 20, 22))
        d.rectangle([0, i * 32 + 2, N, i * 32 + 3], fill=(54, 54, 56))
    for x in (64, 192):
        for y in (48, 176):
            d.ellipse([x - 3, y - 3, x + 3, y + 3], fill=(16, 16, 18))


def brick(d):
    rng = random.Random(6)
    for row in range(32):
        y = row * 8
        for col in range(-1, 12):
            x = col * 23.27 + (11.6 if row % 2 else 0)
            c = rng.choice([(214, 196, 180), (196, 172, 154), (226, 210, 194), (180, 150, 132)])
            d.rectangle([x + 1, y + 1, x + 21, y + 7], fill=c)


def stucco(d):
    rng = random.Random(7)
    for row in range(8):
        for col in range(-1, 4):
            x, y = col * 64 + (32 if row % 2 else 0), row * 32
            d.rectangle([x + 1, y + 1, x + 63, y + 31], fill=scale((214, 214, 212), rng.uniform(0.94, 1.05)))
            d.rectangle([x + 1, y + 1, x + 63, y + 2], fill=(236, 236, 232))
    for _ in range(20):
        x, y, h = rng.randrange(N), rng.randrange(N), rng.randint(30, 120)
        for o in (0, -N):
            d.rectangle([x, y + o, x + rng.randint(0, 3), y + h + o], fill=(170, 170, 170))


# ---- 街路樹 ----------------------------------------------------------------------

LEAF = 128      # 葉の升の一辺。上の段に二つ並べる。下の段 256 x 128 は樹皮
FINE = 4        # 葉はこの倍で描いてから縮める


def lobes(x, y, size, turn):
    """プラタナスの葉。五つに裂けた掌の形"""
    out = []
    for tip, far in ((-128, 0.62), (-62, 0.90), (0, 1.0), (62, 0.90), (128, 0.62)):
        for off, k in ((-27, 0.68), (-11, 0.86), (0, 1.0), (11, 0.86), (27, 0.68)):
            a = math.radians(turn + tip + off)
            out.append((x + math.sin(a) * size * far * k, y - math.cos(a) * size * far * k))
    a = math.radians(turn + 180)
    out.append((x + math.sin(a) * size * 0.16, y - math.cos(a) * size * 0.16))
    return out


def spray(rng):
    """枝先ひとつ分の葉。奥ほど暗く、手前と上ほど明るい"""
    n = LEAF * FINE
    im = Image.new('RGBA', (n, n), (58, 74, 38, 0))
    d = ImageDraw.Draw(im)
    mid = n * 0.5
    for _ in range(7):
        a = rng.uniform(0, math.tau)
        d.line([mid, mid, mid + math.cos(a) * n * 0.40, mid + math.sin(a) * n * 0.40], fill=(66, 58, 44, 255), width=5)
    many = 118
    for i in range(many):
        near = i / (many - 1)
        a = rng.uniform(0, math.tau)
        far = n * 0.415 * math.sqrt(rng.uniform(0.02, 1)) * (1.04 - 0.24 * near)
        x, y = mid + math.cos(a) * far, mid + math.sin(a) * far
        size = n * rng.uniform(0.066, 0.090)
        # 葉の先は外と下を向く
        turn = math.degrees(math.atan2(x - mid, mid - y)) * 0.55 + 180 * (rng.random() < 0.25) + rng.uniform(-50, 50)
        light = 0.52 + 0.46 * near + 0.16 * (0.5 - y / n) + rng.uniform(-0.09, 0.09)
        base = rng.choice(((104, 124, 58), (92, 116, 54), (118, 130, 64), (88, 106, 56)))
        if rng.random() < 0.07:
            base = (150, 134, 66)
        col = tuple(max(0, min(255, int(v * light))) for v in base)
        d.polygon(lobes(x, y, size, turn), fill=col + (255,))
        # 葉脈
        for tip, k in ((0, 0.80), (-58, 0.62), (58, 0.62)):
            v = math.radians(turn + tip)
            d.line([x, y, x + math.sin(v) * size * k, y - math.cos(v) * size * k],
                   fill=tuple(min(255, int(c * 1.22)) for c in col) + (255,), width=3)
    return im


def bark(rng):
    """樹皮。灰緑の皮がまだらに剥がれて、下の淡い黄土と灰白が出る。左右が繋がる"""
    w, h = 256, 128
    im = Image.new('RGB', (w, h), (112, 108, 88))
    d = ImageDraw.Draw(im)
    tones = ((156, 146, 112), (134, 128, 100), (92, 90, 70), (74, 72, 58), (170, 162, 132), (104, 104, 80))
    for i in range(150):
        x, y = rng.randrange(w), rng.randrange(-8, h + 8)
        a, b = rng.uniform(5, 15), rng.uniform(7, 20)
        blot = []
        for k in range(9):
            t = math.tau * k / 9
            r = rng.uniform(0.62, 1.05)
            blot.append((math.cos(t) * a * r, math.sin(t) * b * r))
        col = scale(tones[i % len(tones)], rng.uniform(0.92, 1.06))
        for o in (-w, 0, w):
            d.polygon([(x + o + u, y + v) for u, v in blot], fill=col)
            d.line([(x + o + u, y + v + 1) for u, v in blot[1:5]], fill=scale(col, 0.70), width=1)
    return im


def plane():
    """CityPlane.png。上の段が葉の升二つ（α で抜く）、下の段が樹皮"""
    rng = random.Random(31)
    im = Image.new('RGBA', (LEAF * 2, LEAF * 2), (70, 88, 44, 0))
    for i in range(2):
        big = spray(rng)
        im.paste(big.resize((LEAF, LEAF), Image.BOX), (i * LEAF, 0))
    im.paste(bark(rng).convert('RGBA'), (0, LEAF))
    # 抜けた所の色を葉に揃える。縮めた絵で葉の縁が黒く縁取られないように
    px = im.load()
    for y in range(LEAF):
        for x in range(LEAF * 2):
            r, g, b, a = px[x, y]
            if a < 128:
                px[x, y] = (70, 88, 44, 0)
            else:
                px[x, y] = (r, g, b, 255)
    path = os.path.join(OUT, 'CityPlane.png')
    im.save(path)
    print('CityPlane', os.path.getsize(path) // 1024, 'KB')


# ---- 停めた車の色 ------------------------------------------------------------------

# 並びは BuildDriveStreet.cs の Hue と同じ。初めの八つが塗り
MOTOR = (
    (134, 137, 143), (178, 175, 166), (40, 52, 86), (96, 30, 32),
    (40, 66, 54), (62, 64, 70), (122, 108, 82), (84, 108, 126),
    (22, 22, 25), (126, 130, 136), (20, 20, 22), (15, 18, 25),
    (176, 176, 166), (128, 22, 20),
)


def motors():
    """CityMotor.png。4 x 4 の升。升の真ん中だけを引くので、にじまない大きさで足りる"""
    cell = 16
    im = Image.new('RGB', (cell * 4, cell * 4))
    d = ImageDraw.Draw(im)
    for i, c in enumerate(MOTOR):
        x, y = i % 4 * cell, i // 4 * cell
        d.rectangle([x, y, x + cell - 1, y + cell - 1], fill=c)
    path = os.path.join(OUT, 'CityMotor.png')
    im.save(path)
    print('CityMotor', os.path.getsize(path), 'B')


def main():
    r = random.Random
    paint('DriveGarageFloor', (30, 30, 30), r(11), 1.7, floor)
    paint('DriveGarageWall', (22, 22, 24), r(12), 1.4, wall, 0.08, 0.25)
    paint('DriveConcrete', (40, 40, 42), r(13), 1.25, ceiling, 0.08, 0.25)
    paint('CityBrickWall', (132, 122, 114), r(14), 1.0, brick, 0.06, 0.18)
    paint('CityStuccoWall', (150, 150, 150), r(15), 1.0, stucco, 0.05, 0.18)
    plane()
    motors()


if __name__ == '__main__':
    main()
