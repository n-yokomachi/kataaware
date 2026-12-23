# -*- coding: utf-8 -*-
"""露店の看板の裏のテクスチャを描く。

自分の露店の看板は頭の上に吊ってあり、売り手の側へ回ると裏が買い手の頭のすぐ上に見える。
無地の板だと裸電球の光で一様に明るみ、板だけが浮いて見えるので、組み立てた裏の形を描く。

  - 横に渡した五枚の板。継ぎ目は暗く、板ごとに色が少し違う
  - 縦の桟が二本と、斜めの筋交いが一本。留めた釘の頭
  - 表の灯りへ行く電線と、桟に留めた小さな箱

    python tools/make-sign-back.py
"""

import os
import random

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(HERE), 'unity', 'Assets', 'Textures', 'AlleySignBack.png')
SIZE = (512, 256)


def wood(size, base, rng, along):
    """木目。along の向きに伸びた細い筋"""
    w, h = size
    im = Image.new('RGB', size, base)
    d = ImageDraw.Draw(im)
    for _ in range((h if along == 'x' else w) * 2):
        k = rng.uniform(0.72, 1.22)
        c = tuple(min(255, int(v * k)) for v in base)
        if along == 'x':
            y = rng.randrange(h)
            x = rng.randrange(-w // 3, w)
            d.line([x, y, x + rng.randrange(w // 6, w), y + rng.choice((0, 0, 1))], fill=c)
        else:
            x = rng.randrange(w)
            y = rng.randrange(-h // 3, h)
            d.line([x, y, x + rng.choice((0, 0, 1)), y + rng.randrange(h // 6, h)], fill=c)
    return im


def shaded(im, at, piece, drop=5):
    """piece を at へ、下と右に影を落として貼る"""
    dark = Image.new('L', im.size, 0)
    ImageDraw.Draw(dark).rectangle([at[0] + drop, at[1] + drop, at[0] + piece.width + drop, at[1] + piece.height + drop], fill=150)
    im.paste((8, 7, 6), (0, 0), dark.filter(ImageFilter.GaussianBlur(3)))
    im.paste(piece, at)
    d = ImageDraw.Draw(im)
    d.line([at[0], at[1], at[0] + piece.width - 1, at[1]], fill=(74, 62, 50))
    d.line([at[0], at[1], at[0], at[1] + piece.height - 1], fill=(66, 55, 45))


def nail(d, x, y):
    d.ellipse([x - 2, y - 2, x + 2, y + 2], fill=(20, 18, 17))
    d.point([x - 1, y - 1], fill=(120, 112, 104))


def main():
    rng = random.Random(1202)
    w, h = SIZE
    im = Image.new('RGB', SIZE, (12, 10, 9))
    rows = 5
    step = h / float(rows)
    for i in range(rows):
        k = rng.uniform(0.84, 1.14)
        base = (int(44 * k), int(36 * k), int(29 * k))
        top = int(i * step) + 2
        im.paste(wood((w, int(step) - 3), base, rng, 'x'), (0, top))
    # 筋交い。桟の下に入る
    brace = Image.new('RGBA', SIZE, (0, 0, 0, 0))
    b = ImageDraw.Draw(brace)
    b.line([118, 232, 396, 26], fill=(8, 7, 6, 170), width=30)
    b.line([114, 226, 392, 20], fill=(52, 43, 34, 255), width=24)
    b.line([106, 218, 384, 12], fill=(68, 57, 46, 255), width=2)
    im.paste(brace, (0, 0), brace)
    d = ImageDraw.Draw(im)
    for x in (84, 392):
        shaded(im, (x, 0), wood((34, h), (56, 46, 37), rng, 'y'))
        d = ImageDraw.Draw(im)
        for i in range(rows):
            y = int((i + 0.5) * step)
            nail(d, x + 10, y - 7)
            nail(d, x + 24, y + 8)
    # 表の灯りへ行く電線と箱
    d.line([(409, 0), (404, 40), (414, 84), (408, 122)], fill=(14, 14, 16), width=4)
    d.line([(408, 150), (330, 176), (236, 170), (150, 196), (101, 188)], fill=(14, 14, 16), width=4, joint='curve')
    shaded(im, (392, 118), Image.new('RGB', (34, 36), (40, 44, 50)), 4)
    d = ImageDraw.Draw(im)
    d.rectangle([396, 122, 421, 149], outline=(66, 72, 80))
    d.rectangle([414, 126, 417, 129], fill=(196, 60, 44))
    # 雨の染み。上から下へ
    stain = Image.new('L', SIZE, 0)
    s = ImageDraw.Draw(stain)
    for _ in range(26):
        x = rng.randrange(w)
        s.line([x, 0, x + rng.randrange(-4, 5), rng.randrange(40, h)], fill=rng.randrange(20, 70), width=rng.randrange(2, 9))
    im.paste((10, 9, 9), (0, 0), stain.filter(ImageFilter.GaussianBlur(4)))
    im.save(OUT)
    print(OUT, im.size)


if __name__ == '__main__':
    main()
