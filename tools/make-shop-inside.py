# -*- coding: utf-8 -*-
"""店の中のアトラス（ShopInside.png）を描く。組み立ては ShopInside.cs。

1024×1024。上の 2 段が人の体（256 画素の升を 4×2）、その下が頭、髪の房（128 画素の升を 8 つずつ）、
いちばん下の 2 段が棚の品と床と壁（128 画素の升を 8×2）。
人の絵は Rocketbox の模型（Assets/Models/rocketbox、MIT）のテクスチャを縮めた物で、髪の房だけ α で抜く。
灯りの当たり方は組み立ての側が頂点カラーに焼くので、ここでは陰りを描かない。

割り付けを変えたら ShopInside.cs の Skin と People の並びも変える。

    python tools/make-shop-inside.py
"""

import glob
import importlib.util
import os

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, '..', 'unity', 'Assets')
spec = importlib.util.spec_from_file_location('clutter', os.path.join(HERE, 'make-alley-clutter.py'))
k = importlib.util.module_from_spec(spec)
spec.loader.exec_module(k)

PEOPLE = ['Business_Male_06', 'Business_Male_04', 'Male_Adult_20', 'Male_Adult_16',
          'Business_Female_01', 'Business_Female_02', 'Female_Adult_01', 'Male_Adult_08']


def bowls():
    c = k.Cell(base=(70, 52, 40), seed=11)
    for row in range(3):
        for i in range(4):
            x, y = 16 + i * 32, 14 + row * 42
            for j in range(3):
                t = c.rng.choice([(206, 200, 186), (84, 112, 142), (170, 78, 58), (206, 200, 186)])
                c.d.pieslice([x - 13, y - 8 + j * 8, x + 13, y + 14 + j * 8], 0, 180, fill=k.dim(t, 0.8 + 0.1 * j))
    return c.dirt(0.05, 0.1)


def bottles():
    c = k.Cell(base=(150, 96, 52), seed=12)
    x = 3
    while x < 118:
        w, h = c.rng.randint(9, 14), c.rng.randint(76, 112)
        t = c.rng.choice([(52, 104, 70), (150, 82, 32), (120, 38, 34), (206, 184, 128), (66, 92, 120)])
        c.rect(x, 128 - h + 34, w, h - 34, t)
        c.rect(x + w // 2 - 2, 128 - h, 5, 36, k.dim(t, 0.8))
        c.rect(x + 1, 128 - h + 38, 2, h - 44, k.dim(t, 1.6))
        c.rect(x + 1, 128 - h // 2, w - 2, 16, (216, 206, 180))
        x += w + 3
    return c.im


def drawers():
    c = k.Cell(base=(96, 74, 50), seed=13)
    for y in range(4):
        for x in range(4):
            c.block(1 + x * 32, 1 + y * 32, 30, 30, k.jitter(c.rng, (156, 122, 82), 10))
            c.rect(11 + x * 32, 8 + y * 32, 10, 6, (220, 212, 190))
            c.rect(14 + x * 32, 19 + y * 32, 5, 4, (210, 184, 110))
    return c.dirt(0.05, 0.05)


def washer():
    c = k.Cell(base=(204, 208, 206), seed=14)
    c.block(0, 0, 128, 128, (204, 208, 206))
    c.rect(8, 7, 58, 14, (56, 62, 70))
    c.rect(84, 8, 10, 10, (90, 230, 140))
    c.d.ellipse([18, 26, 110, 118], fill=(112, 120, 126))
    c.d.ellipse([28, 36, 100, 108], fill=(34, 46, 60))
    c.d.pieslice([30, 38, 98, 106], 20, 190, fill=(120, 132, 160))
    c.d.arc([34, 42, 94, 102], 200, 280, fill=(150, 176, 196), width=4)
    return c.dirt(0.03, 0.05)


def crt():
    c = k.Cell(base=(48, 50, 56), seed=15)
    c.rect(12, 12, 104, 84, (90, 200, 210))
    for j in range(9):
        c.scribble(20, 18 + j * 9, 86, (200, 250, 246), 4)
    for i in range(4):
        c.rect(20 + i * 14, 106, 8, 8, (150, 150, 150))
    return c.dirt(0.05, 0.1)


def menu():
    c = k.Cell(base=(222, 206, 164), seed=16)
    for i in range(4):
        c.rect(i * 32, 0, 2, 128, (150, 120, 84))
        for j in range(6):
            c.scribble(8 + i * 32, 12 + j * 18, 18, (128, 40, 32), 9)
    return c.dirt(0.05, 0.05)


def tile():
    c = k.Cell(base=(196, 200, 196), seed=17)
    for y in range(4):
        for x in range(4):
            c.rect(x * 32 + 1, y * 32 + 1, 30, 30, k.jitter(c.rng, (190, 194, 190) if (x + y) % 2 else (160, 166, 164), 8))
    return c.dirt(0.05, 0.0)


def plank():
    c = k.Cell(base=(166, 126, 86), seed=18)
    for x in range(8):
        c.rect(x * 16, 0, 15, 128, k.jitter(c.rng, (176, 134, 92), 16))
        c.rect(x * 16 + 15, 0, 1, 128, (92, 66, 44))
        for _ in range(3):
            c.rect(x * 16 + c.rng.randint(2, 12), c.rng.randint(0, 100), 1, c.rng.randint(10, 28), (138, 100, 68))
    return c.dirt(0.05, 0.0)


def plain():
    c = k.Cell(base=(228, 228, 228), seed=19)
    return c.dirt(0.05, 0.0)


def cloth():
    c = k.Cell(base=(214, 214, 214), seed=20)
    for x in range(0, 128, 8):
        c.rect(x, 0, 8, 128, k.dim((222, 222, 222), c.rng.uniform(0.62, 1.05)))
    c.rect(0, 0, 128, 6, (130, 130, 130))
    return c.dirt(0.05, 0.05)


def goods():
    flat = lambda im: im
    return [flat(k.tins(300)), flat(k.phones(301)), bowls(), flat(k.books(304)), flat(k.boards(305)), flat(k.jars(306)), bottles(), drawers(),
            washer(), crt(), menu(), plank(), tile(), plain(), cloth(), k.fridge(204).crop((8, 8, 120, 120)).resize((128, 128), Image.LANCZOS)]


def main():
    im = Image.new('RGBA', (1024, 1024), (0, 0, 0, 255))
    for i, who in enumerate(PEOPLE):
        read = lambda part: Image.open(p[0]) if (p := [q for q in glob.glob(os.path.join(ASSETS, 'Models/rocketbox', who, '*_%s_color.png' % part)) if 'glasses' not in q]) else None
        im.paste(read('body').convert('RGB').resize((256, 256), Image.LANCZOS), (i % 4 * 256, i // 4 * 256))
        im.paste(read('head').convert('RGB').resize((128, 128), Image.LANCZOS), (i * 128, 512))
        hair = read('opacity')
        if hair is not None:
            im.paste(hair.convert('RGBA').resize((128, 128), Image.LANCZOS), (i * 128, 640))
    for i, cell in enumerate(goods()):
        im.paste(cell.convert('RGB'), (i % 8 * 128, 768 + i // 8 * 128))
    path = os.path.join(ASSETS, 'Textures', 'ShopInside.png')
    im.save(path)
    print(path, im.size, os.path.getsize(path) // 1024, 'KB')


if __name__ == '__main__':
    main()
