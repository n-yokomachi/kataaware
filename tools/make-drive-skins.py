# -*- coding: utf-8 -*-
"""場面 8 のガレージの床・壁・天井と、市街の建物の壁の繰り返しの絵を描く。

ガレージの三枚（DriveGarageFloor・DriveGarageWall・DriveConcrete）は BuildDrive.Mat が色の代わりにそのまま貼る。
明るさは BuildDrive.Tone の色に合わせて暗く描く。2 m で一周する。
市街の二枚（CityBrickWall・CityStuccoWall）は色に掛けるので明るく描く。3.3 m で一周する。
どれも四辺が繋がる。

    python tools/make-drive-skins.py
"""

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


def main():
    r = random.Random
    paint('DriveGarageFloor', (30, 30, 30), r(11), 0.95, floor)
    paint('DriveGarageWall', (22, 22, 24), r(12), 0.95, wall, 0.08, 0.25)
    paint('DriveConcrete', (40, 40, 42), r(13), 0.95, ceiling, 0.08, 0.25)
    paint('CityBrickWall', (132, 122, 114), r(14), 1.0, brick, 0.06, 0.18)
    paint('CityStuccoWall', (150, 150, 150), r(15), 1.0, stucco, 0.05, 0.18)


if __name__ == '__main__':
    main()
