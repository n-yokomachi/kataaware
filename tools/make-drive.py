# -*- coding: utf-8 -*-
"""場面 8（車内）のテクスチャを描く。

原作の「ボロのオフロード車」で、手入れではなく修理だけで走らせてきた車。
新品の内装は一枚も無い。どの絵も、

  - 地の色は BuildDrive.Tone が持っていた色に寄せる（最後に平均を合わせる）。
    マテリアルは絵があれば _BaseColor を白にするので、明るさは絵の側が持つことになる
  - 擦れ・汚れ・傷を乗せる。手と足の触る所だけ地が出て光り、隅には汚れが溜まる
  - 汚れは輪郭を立てずにぼかしてから明暗として重ねる。縁の立った染みを置くと水玉になる
  - 継ぎ目が出ないよう、線も粒子も上下左右へ畳んで描く

メーターだけは Unlit で貼るので、夜に自分で光る絵として描く。

    python tools/make-drive.py
"""

import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, 'unity', 'Assets', 'Textures')
FONT = os.path.join(ROOT, 'unity', 'Assets', 'Fonts', 'NotoSansJP-Regular.otf')

SIZE = 256


# ---- 道具 ---------------------------------------------------------------

class Wrap(object):
    """上下左右へ畳んで描く。同じ形を 9 箇所へ置くので、端で切れた分が裏から出てくる"""

    def __init__(self, im):
        self.d = ImageDraw.Draw(im)
        self.w, self.h = im.size

    def _off(self):
        for dx in (-self.w, 0, self.w):
            for dy in (-self.h, 0, self.h):
                yield dx, dy

    def line(self, xy, **kw):
        for dx, dy in self._off():
            self.d.line([(x + dx, y + dy) for (x, y) in xy], **kw)

    def ellipse(self, box, **kw):
        x0, y0, x1, y1 = box
        for dx, dy in self._off():
            self.d.ellipse([x0 + dx, y0 + dy, x1 + dx, y1 + dy], **kw)

    def rect(self, box, **kw):
        x0, y0, x1, y1 = box
        for dx, dy in self._off():
            self.d.rectangle([x0 + dx, y0 + dy, x1 + dx, y1 + dy], **kw)


def tile_blur(im, radius):
    """継ぎ目の出ないぼかし。3x3 に並べてからぼかして真ん中を切り出す"""
    w, h = im.size
    big = Image.new(im.mode, (w * 3, h * 3))
    for i in range(3):
        for j in range(3):
            big.paste(im, (w * i, h * j))
    return big.filter(ImageFilter.GaussianBlur(radius)).crop((w, h, w * 2, h * 2))


def noise(size, seed, lo=0, hi=255, blur=0.0):
    """粒子。1 画素ずつ独立に引くので、そのままで継ぎ目が出ない"""
    rng = random.Random(seed)
    im = Image.new('L', size)
    im.putdata([rng.randint(lo, hi) for _ in range(size[0] * size[1])])
    return tile_blur(im, blur) if blur > 0 else im


def clouds(size, seed, octaves=4, blur=1.0):
    """粗い斑。小さい粒子を引き伸ばして重ねる。汚れと褪せの下地"""
    acc = Image.new('L', size, 128)
    for o in range(octaves):
        step = 2 ** (o + 1)
        small = noise((max(2, size[0] // step), max(2, size[1] // step)), seed + o * 97)
        acc = Image.blend(acc, small.resize(size, Image.BICUBIC), 0.5 / (o + 1))
    return tile_blur(acc, blur)


def spread(grey, gain):
    """
    明るさの地図の幅を広げる。128 を中立として増減を gain 倍する。

    clouds が返す斑はもともと 116〜138 ほどの幅しか持たない。平均を作る重ね方の
    ためで、そのまま tint に渡すと二色の中ほどばかりが出て、斑が絵に残らない。
    低い描画解像度では細かい模様が画素に届かないので、絵に残ってほしいのは
    この大きな斑の方になる
    """
    return grey.point(lambda v: max(0, min(255, int(128 + (v - 128) * gain))))


def tint(size, grey, lo, hi):
    """明るさの地図を色に直す。lo が暗い側、hi が明るい側"""
    return Image.composite(Image.new('RGB', size, hi), Image.new('RGB', size, lo), grey)


def shade(im, mask, amount):
    """
    128 を中立とした地図で明暗を付ける。amount が最大の増減（1.0 で倍まで）。

    汚れも擦れもこれで重ねる。色を上から塗ると絵の具を置いたようになるが、
    もとの粒子を残したまま明暗だけ動かせば、下の素材が透けたまま汚れる
    """
    px = im.load()
    mx = mask.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            k = 1.0 + (mx[x, y] - 128) / 128.0 * amount
            c = px[x, y]
            px[x, y] = (min(255, max(0, int(c[0] * k))),
                        min(255, max(0, int(c[1] * k))),
                        min(255, max(0, int(c[2] * k))))
    return im


def blot(size, seed, count, span, deep, soft, sign=-1):
    """
    染みの地図。sign が -1 なら暗く、+1 なら明るく。
    一度 L へ描いてからぼかすので、縁が立たない
    """
    rng = random.Random(seed)
    m = Image.new('L', size, 128)
    w = Wrap(m)
    for _ in range(count):
        x, y = rng.randrange(size[0]), rng.randrange(size[1])
        r = rng.uniform(span * 0.35, span)
        v = 128 + sign * rng.randint(int(deep * 0.35), deep)
        w.ellipse([x - r, y - r * rng.uniform(0.5, 1.0),
                   x + r, y + r * rng.uniform(0.5, 1.0)], fill=int(v))
    return tile_blur(m, soft)


def aim(im, target):
    """平均をこの色へ寄せる。マテリアルが持っていた明るさを絵へ移すため"""
    px = im.load()
    w, h = im.size
    n = float(w * h)
    tot = [0.0, 0.0, 0.0]
    for y in range(h):
        for x in range(w):
            c = px[x, y]
            for k in range(3):
                tot[k] += c[k]
    gain = [target[k] / max(1.0, tot[k] / n) for k in range(3)]
    for y in range(h):
        for x in range(w):
            c = px[x, y]
            px[x, y] = tuple(min(255, int(c[k] * gain[k] + 0.5)) for k in range(3))
    return im


def hblur(im, radius):
    """横だけ畳んでぼかす。縦へ繰り返さない絵（麦の札）に使う"""
    w, h = im.size
    big = Image.new(im.mode, (w * 3, h))
    for i in range(3):
        big.paste(im, (w * i, 0))
    return big.filter(ImageFilter.GaussianBlur(radius)).crop((w, 0, w * 2, h))


class Pen(object):
    """
    明暗と α へ同時に描く。横だけ畳むので、左右は繋がり上下は繋がらない。

    麦の札のように、下端が根で上端が穂先と決まっている絵に使う。
    上下へ畳むと、穂が絵の下から生えてくる
    """

    def __init__(self, col, mask):
        self.c = ImageDraw.Draw(col)
        self.a = ImageDraw.Draw(mask)
        self.w = col.size[0]

    @staticmethod
    def _tone(v):
        return max(0, min(255, int(v)))

    def line(self, xy, tone, width=1):
        v = self._tone(tone)
        for dx in (-self.w, 0, self.w):
            pts = [(x + dx, y) for (x, y) in xy]
            self.c.line(pts, fill=(v, v, v), width=width)
            self.a.line(pts, fill=255, width=width)

    def poly(self, xy, tone):
        v = self._tone(tone)
        for dx in (-self.w, 0, self.w):
            pts = [(x + dx, y) for (x, y) in xy]
            self.c.polygon(pts, fill=(v, v, v))
            self.a.polygon(pts, fill=255)


def level(im, mask, target):
    """
    α の残っているところだけを見て、その平均をこの明るさへ寄せる。

    aim と違って α のある絵に使う。透けたところまで平均に数えると、
    抜いたぶん暗い方へ引かれて、絵ぜんたいが持ち上がってしまう
    """
    px = im.load()
    mx = mask.load()
    w, h = im.size
    tot = 0.0
    n = 0
    for y in range(h):
        for x in range(w):
            if mx[x, y] > 0:
                tot += px[x, y][0]
                n += 1
    if n == 0:
        return im
    gain = target / max(1.0, tot / n)
    for y in range(h):
        for x in range(w):
            c = px[x, y]
            px[x, y] = tuple(min(255, int(c[k] * gain + 0.5)) for k in range(3))
    return im


def save(im, name):
    path = os.path.join(OUT, 'Drive' + name + '.png')
    im.save(path)
    print('%-24s %dx%d' % (os.path.basename(path), im.size[0], im.size[1]))


# ---- 内装 ---------------------------------------------------------------
#
# 車内は面ごとに素材を分ける。前は計器盤も内張りも天井もハンドルの輪も同じ灰色の樹脂の絵 1 枚で、
# 5 画素おきの横の目が画面ではちょうど 5 画素の筋になり、どこを見ても畝のある布に見えた。
# 1 枚が 0.83 m（Texel 1.2）なので、運転席の目からは絵の 1 画素がほぼ画面の 1 画素に当たる。
# 規則正しい線は筋に見える。素材の目は粒の揺れで出し、線は縫い目や板の継ぎ目のように理由のある所だけに引く

def leather(seed, lo, hi, grain, creases):
    """
    革と、革に似せた樹脂の地。細かいしぼの粒と、ゆるい擦れのむらと、向きの揃わない浅い皺。

    grain はしぼの深さ（0〜1）、creases は皺の数
    """
    size = (SIZE, SIZE)
    # 明るさの大きなむら。手や腕の当たる所が磨かれて明るい
    im = tint(size, spread(clouds(size, seed, 5, 5.0), 1.7), lo, hi)
    # しぼ。大小の粒を重ねると、砂ではなく革の目に見える
    im = shade(im, spread(noise(size, seed + 11, 40, 216, 0.9), 2.2), grain)
    im = shade(im, spread(noise(size, seed + 23, 40, 216, 2.2), 3.2), grain * 0.8)
    rng = random.Random(seed + 37)
    crease = Image.new('L', size, 128)
    w = Wrap(crease)
    for _ in range(creases):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        a = rng.uniform(0, math.pi)
        pts = [(x, y)]
        for _ in range(rng.randint(3, 6)):
            a += rng.uniform(-0.5, 0.5)
            step = rng.uniform(5, 13)
            pts.append((pts[-1][0] + step * math.cos(a), pts[-1][1] + step * math.sin(a)))
        w.line(pts, fill=74, width=1)
        w.line([(px + 1, py + 1) for px, py in pts], fill=164, width=1)
    return shade(im, tile_blur(crease, 0.6), 0.34)


def pad():
    """計器盤の天板・計器の塊・窓の下の縁。黒に近い焦げ茶の、手の跡の付いた柔らかい樹脂"""
    size = (SIZE, SIZE)
    im = leather(5501, (52, 48, 47), (96, 90, 87), 0.20, 14)
    # 拭き残しの埃。天板は掃除の手が届かない
    im = shade(im, blot(size, 4402, 9, 34, 46, 14.0, +1), 0.34)
    return aim(im, (70, 65, 63))


def trim():
    """ドアと側面の内張り。使い込んだ鞍の色の革。明るさは前の灰色の樹脂（100 前後）より少しだけ下げる"""
    size = (SIZE, SIZE)
    im = leather(8821, (100, 72, 54), (146, 110, 84), 0.12, 14)
    im = shade(im, blot(size, 3301, 7, 34, 60, 14.0, -1), 0.32)
    im = shade(im, blot(size, 4411, 6, 30, 40, 14.0, +1), 0.26)
    return aim(im, (114, 84, 65))


def rim():
    """
    ハンドルの輪に巻いた革。横（u）が管の周り、縦（v）が輪に沿う向き。

    u の真ん中が輪の内側の縁で、縫い目はそこに斜めの糸で走る。
    輪の長さは 1.03 m で、絵を縦に 4 回繰り返すので 1 枚が 0.26 m（1 画素 1 mm）
    """
    size = (SIZE, SIZE)
    im = leather(6113, (62, 40, 31), (126, 84, 63), 0.16, 10)
    # 握る所の照り
    im = shade(im, blot(size, 6121, 6, 60, 52, 20.0, +1), 0.36)
    groove = Image.new('L', size, 128)
    w = Wrap(groove)
    # 縫い合わせの窪み
    w.rect([116, 0, 140, SIZE], fill=70)
    # 巻き革の継ぎ目。絵の上下の境で 1 か所
    w.rect([0, -3, SIZE, 2], fill=52)
    im = shade(im, tile_blur(groove, 3.0), 0.55)
    w = Wrap(im)
    for y in range(4, SIZE, 14):
        w.line([(112, y), (144, y + 7)], fill=(176, 142, 108), width=4)
    return aim(tile_blur(im, 0.7), (94, 63, 48))


def wood():
    """
    物入れの蓋と計器の下の板。艶の残る胡桃の突板。

    木目は横（u）に走らせる。横の波を粗い斑で曲げて、山形の杢を中ほどに出す
    """
    size = (SIZE, SIZE)
    bend = clouds(size, 2207, 6, 9.0).load()
    fine = noise(size, 2213, 0, 255, 0.0).resize(size).load()
    im = Image.new('RGB', size)
    px = im.load()
    for y in range(SIZE):
        for x in range(SIZE):
            t = x * math.pi * 2 / SIZE
            v = y * math.pi * 2 / SIZE
            # 上下左右で繋がるよう、曲げも波も絵の幅の整数倍で回す
            sway = 0.55 * math.sin(t + 0.6) + 0.30 * math.sin(2 * t + 2.0) + (bend[x, y] - 128) / 15.0
            ring = math.sin(4 * v + 2.2 * sway) * 0.5 + 0.5
            fibre = math.sin(17 * v + 3.4 * sway) * 0.5 + 0.5
            thin = math.sin(43 * v + 6.0 * sway) * 0.5 + 0.5
            k = 0.40 + 0.26 * ring + 0.20 * fibre + 0.14 * thin
            # 導管。横に短く伸びた暗い点
            pore = fine[(x // 9) % SIZE, y]
            if pore > 226:
                k *= 0.72
            px[x, y] = (int(74 + 92 * k), int(44 + 60 * k), int(26 + 40 * k))
    im = tile_blur(im, 0.5)
    im = shade(im, blot(size, 2221, 5, 40, 34, 16.0, -1), 0.30)
    return aim(im, (96, 65, 46))


def cloth():
    """天井と柱に張った布。煙草のやにで黄ばんだ生成り。皺と、柱の際に溜まった煤"""
    size = (SIZE, SIZE)
    im = tint(size, spread(clouds(size, 9011, 5, 6.0), 2.6), (112, 106, 94), (168, 161, 146))
    im = shade(im, spread(noise(size, 9013, 60, 196, 0.6), 1.6), 0.16)
    im = shade(im, blot(size, 9029, 9, 46, 60, 17.0, -1), 0.34)
    return aim(im, (138, 131, 117))


def mat():
    """
    床と変速機の覆いに敷いたゴム。前後（v）へ走る浅い畝と、乾いた泥。

    畝は 16 画素（5 cm）おきに太く取る。細かくすると画面の画素とうなりを起こす
    """
    size = (SIZE, SIZE)
    im = tint(size, clouds(size, 7001, 4, 3.0), (44, 43, 44), (78, 76, 76))
    rib = Image.new('L', size, 128)
    w = Wrap(rib)
    for x in range(0, SIZE, 16):
        w.rect([x, 0, x + 5, SIZE], fill=84)
        w.rect([x + 7, 0, x + 9, SIZE], fill=166)
    im = shade(im, tile_blur(rib, 1.4), 0.50)
    mud = Image.composite(Image.new('RGB', size, (112, 94, 74)), im, blot(size, 7019, 14, 30, 90, 9.0, +1).point(
        lambda v: max(0, min(255, (v - 128) * 2))))
    im = Image.blend(im, mud, 0.55)
    im = shade(im, noise(size, 7027, 70, 186, 0.6), 0.18)
    return aim(im, (66, 62, 59))


def steel():
    """
    塗った鉄。ハンドルの輻・スイッチの座・取っ手と、外では前後の緩衝と桟。
    **砂色にしない。** 褪せた砂色で塗っていたときは、車体の緑と合わさって
    砂漠の軍用車にしか見えなかった。冷たい鼠色へ寄せ、角だけ塗りが剥げて
    下の錆が出ている
    """
    size = (SIZE, SIZE)
    base = Image.blend(noise(size, 3313, 112, 148, 0.8), clouds(size, 771, 5, 2.2), 0.55)
    im = tint(size, base, (78, 80, 84), (166, 168, 172))
    im = shade(im, blot(size, 6607, 12, 34, 60, 10.0, -1), 0.45)
    w = Wrap(im)
    rng = random.Random(5519)
    # 錆。塗りの薄い所から滲む。輪郭を立てずに小さく散らす
    rust = Image.new('L', size, 0)
    rw = Wrap(rust)
    for _ in range(7):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        r = rng.randint(7, 20)
        rw.ellipse([x - r, y - r * 0.45, x + r, y + r * 0.45], fill=rng.randint(58, 118))
    rust = tile_blur(rust, 6.0)
    im = Image.composite(Image.new('RGB', size, (100, 76, 58)), im, rust)
    # 引っ掻き傷
    for _ in range(18):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        ln = rng.randint(8, 26)
        a = rng.uniform(0, math.pi)
        w.line([(x, y), (x + ln * math.cos(a), y + ln * math.sin(a))],
               fill=(176, 178, 182), width=1)
    im = tile_blur(im, 0.6)
    return aim(im, (104, 107, 112))


# ---- 座席と荷 -----------------------------------------------------------

def seat():
    """
    座席の革。左半分が畝 4 本ぶん（32 画素 = 10 cm おき）、右半分が土手と側面と枕に貼る無地。

    畝の丸みは実際の形（Cushion.cs）が持つので、ここでは縫い目の底の暗がりと糸と、頂きの擦れだけを描く。
    右半分は左の端（右の土手の縫い目）と右の端（左の土手の縫い目）に、縫い代を押さえた糸が一本ずつ走る
    """
    size = (SIZE, SIZE)
    half = SIZE // 2
    im = leather(4409, (104, 76, 52), (150, 114, 82), 0.12, 14)
    roll = Image.new('L', size, 128)
    px = roll.load()
    for x in range(SIZE):
        # 縫い目までの距離。左半分は 32 画素おき、右半分は両端だけ
        d = min(x % 32, 32 - x % 32) if x <= half else min(x - half, SIZE - x)
        tone = 128 - 74 * math.exp(-(d / 2.6) ** 2) - 20 * math.exp(-(d / 7.0) ** 2)
        if x < half:
            tone += 22 * math.sin(math.pi * (x % 32) / 32.0) ** 2
        for y in range(SIZE):
            px[x, y] = int(max(0, min(255, tone)))
    im = shade(im, roll, 0.62)
    w = Wrap(im)
    # 糸。畝の底と、縫い代を押さえた所（縫い目の 8 画素 = 2.6 cm 外）
    for x in range(0, half + 1, 32):
        for y in range(0, SIZE, 8):
            w.line([(x, y), (x, y + 3)], fill=(158, 126, 92), width=1)
    for x in (half + 8, SIZE - 8):
        for y in range(0, SIZE, 8):
            w.line([(x + 1, y), (x + 1, y + 4)], fill=(74, 54, 38), width=1)
            w.line([(x, y), (x, y + 4)], fill=(166, 134, 98), width=1)
    im = tile_blur(im, 0.45)
    # 腰と腿の当たる所の照りと、染み
    im = shade(im, blot(size, 1733, 5, 60, 50, 22.0, +1), 0.34)
    im = shade(im, blot(size, 1907, 5, 26, 56, 12.0, -1), 0.30)
    return aim(im, (124, 94, 67))


def crate():
    """荷室の木箱。乾いた松の板を横に四枚。板ごとに色が違い、継ぎ目の両端に釘"""
    size = (SIZE, SIZE)
    rng = random.Random(1207)
    im = Image.new('RGB', size)
    d = ImageDraw.Draw(im)
    px = im.load()
    for b in range(4):
        bright = rng.uniform(0.88, 1.12)
        base = (132 * bright, 107 * bright, (80 + rng.uniform(-3, 3)) * bright)
        waves = rng.uniform(5, 8)
        lean = rng.uniform(0, 6.28)
        for y in range(b * 64, b * 64 + 64):
            for x in range(SIZE):
                t = x * math.pi * 2 / SIZE
                g = math.sin((y - b * 64) / 64.0 * waves * 6.28 + 1.6 * math.sin(t + lean)) * 0.5 + 0.5
                k = 0.80 + 0.22 * g
                px[x, y] = tuple(int(c * k) for c in base)
        # 継ぎ目の隙間と、上の角の欠けた明るい縁
        d.rectangle([0, b * 64, SIZE, b * 64 + 2], fill=(34, 27, 21))
        d.line([(0, b * 64 + 3), (SIZE, b * 64 + 3)], fill=(168, 142, 110), width=1)
        for x in (14, 118, 138, 242):
            for y in (b * 64 + 16, b * 64 + 48):
                d.ellipse([x - 2, y - 2, x + 2, y + 2], fill=(58, 50, 46))
    im = shade(im, noise(size, 1213, 60, 196, 0.7), 0.20)
    im = tile_blur(im, 0.5)
    im = shade(im, blot(size, 1217, 10, 30, 74, 10.0, -1), 0.40)
    return aim(im, (112, 91, 68))


def canvas():
    """荷に掛けた帆布。色の褪せた灰緑。大きくたるんだ皺と、折り目の白い擦れ"""
    size = (SIZE, SIZE)
    im = tint(size, spread(clouds(size, 1301, 6, 9.0), 4.0), (70, 74, 60), (134, 138, 116))
    im = shade(im, noise(size, 1303, 56, 200, 0.6), 0.20)
    fold = Image.new('L', size, 128)
    w = Wrap(fold)
    rng = random.Random(1307)
    for k in range(6):
        # 荷の角から垂れる皺。ほぼ縦に、幅を変えて並べる
        x, y = k * 43 + rng.randint(-10, 10), rng.randrange(SIZE)
        a = math.pi * 0.5 + rng.uniform(-0.25, 0.25)
        pts = [(x, y)]
        for _ in range(9):
            a += rng.uniform(-0.12, 0.12)
            pts.append((pts[-1][0] + 18 * math.cos(a), pts[-1][1] + 18 * math.sin(a)))
        wide = rng.randint(6, 14)
        w.line(pts, fill=72, width=wide)
        w.line([(px + wide, py) for px, py in pts], fill=182, width=wide)
    im = shade(im, tile_blur(fold, 6.0), 0.60)
    return aim(im, (96, 99, 82))


# ---- ボンネット ---------------------------------------------------------

def body():
    """
    ボンネットと外装の塗り。**斑で塗り分けない。**

    前は褪せた緑を大きな斑で二色に散らしていて、絵だけ見ると迷彩そのものだった。
    無骨さは残しつつ品を出すため、色を落ち着いた鼠緑の一色へ寄せ、
    大きな斑は塗りの厚みむらの範囲まで弱める。車体を語らせるのは色の塊ではなく、
    細かい塗りの肌・擦り傷・角の欠けといった、使い込みの痕のほうにする。

    **明暗の幅は残す。** 夜の帯（0〜2）でボンネットを読ませているのは平均ではなく
    明るい側で、平らな一色にすると前の縁が路面へ溶けて車体が消える。幅は保ったまま、
    幅の中身を「緑と茶の二色」から「同じ色の明暗」へ入れ替える。

    錆は数を絞り、橙ではなく沈んだ茶で置く。泥はねも薄く留める
    """
    size = (SIZE, SIZE)
    rng = random.Random(9091)
    # 塗りの厚みむら。**octave を 1 まで落とす。** 前はここに 3 octave を
    # 5.5 倍で掛けていて、中くらいの塊がいくつも並ぶ絵になっていた。色を抜いても
    # 塊の並びが残るかぎり迷彩に見えるので、幅は「塊の数」ではなく
    # 「絵の端から端まで掛かるゆるい掃き」で出す
    broad = spread(clouds(size, 4231, 1, 13.0), 6.5)
    # 沈んだ鼠緑から、日に灼けて白茶けたところまで。彩りは残すが幅は狭く取る
    im = tint(size, broad, (74, 80, 76), (206, 209, 203))
    # 塗りの肌。細かい粒を薄く重ねる。無いと平らな板になって、樹脂に見える
    im = shade(im, noise(size, 7717, 96, 160, 0.7), 0.26)
    # 日に灼けて白く粉を吹いたところ。天面の塗りは上から抜けるので広く薄く
    im = shade(im, blot(size, 4801, 2, 108, 40, 40.0, +1), 0.26)
    # 影の溜まり。塊の輪郭を立てるのではなく、面に奥行きを与えるだけ
    im = shade(im, blot(size, 4903, 2, 96, 44, 36.0, -1), 0.28)
    # 錆の吹き。数を絞り、橙ではなく沈んだ茶で置く
    rust = Image.new('L', size, 0)
    rw = Wrap(rust)
    for _ in range(4):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        r = rng.randint(5, 12)
        rw.ellipse([x - r, y - r * 0.4, x + r, y + r * 0.4], fill=rng.randint(46, 96))
    rust = tile_blur(rust, 5.0)
    im = Image.composite(Image.new('RGB', size, (104, 84, 68)), im, rust)
    w = Wrap(im)
    # 角の欠け。下の鉄が出るところだけ明るく、縁は錆びる。
    # **夜に縁を残しているのはこの粒。** 平均を落としたぶんをここが補う
    for _ in range(11):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        r = rng.uniform(0.8, 1.9)
        w.ellipse([x - r - 0.8, y - r * 0.7 - 0.8, x + r + 0.8, y + r * 0.7 + 0.8],
                  fill=(118, 100, 82))
        w.ellipse([x - r, y - r * 0.7, x + r, y + r * 0.7], fill=(178, 180, 172))
    # 擦り傷。前後に走る向きで揃える。細く、地との差を小さく
    for _ in range(14):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        ln = rng.randint(14, 44)
        a = math.pi * 0.5 + rng.uniform(-0.12, 0.12)
        w.line([(x, y), (x + ln * math.cos(a), y + ln * math.sin(a))],
               fill=(170, 172, 164), width=1)
    # 泥はね。未舗装路を走る車なので散らすが、斑に見えない濃さに留める
    im = shade(im, blot(size, 6101, 18, 9, 34, 3.0, -1), 0.16)
    im = tile_blur(im, 0.55)
    # **平均は夜が決める。** 品を出すぶん暗くするが、下げ過ぎると夜に車体が消える。
    # 前の (160,177,140) から明るさで 39% 落とし、彩りもほぼ抜いて深い鼠緑へ寄せた。
    # 一度 (144,150,143) で止めたときは、ガレージの管を正面から受けたボンネットが
    # 白茶けて、品のある車には見えなかった。
    #
    # **下げ過ぎの境は実測で確かめてある。** この値での帯 0 の運転席からの絵で、
    # ボンネットの天板が luma 41〜44、その先の路面が 18〜21。2.1 倍あるので
    # 縁は残る。これ以上暗くするなら同じ絵を撮り直して測り直すこと
    return aim(im, (96, 105, 98))


# ---- 計器 ---------------------------------------------------------------

DIALS = (512, 128)

# 盤の数字。横 3 升 × 縦 5 升。フォントの字は縮めると線が 1 画素を切って消える。
# 運転席の目からは絵の 1 画素が 0.33〜0.43 画素に写るので、升を 3 以上にすると線が 1 画素残る
NUMERALS = {
    '0': '111101101101111', '1': '010110010010111', '2': '111001111100111',
    '3': '111001111001111', '4': '101101111001001', '5': '111100111001111',
    '8': '111101111101111',
}


def numeral(d, ss, text, cx, cy, cell, fill):
    """text を (cx, cy) を真ん中にして升で描く。2 桁以上の数の 1 は棒 1 本に詰める"""
    marks = [('11111', 1) if c == '1' and len(text) > 1 else (NUMERALS[c], 3) for c in text]
    x = cx - (sum(n + 1 for _, n in marks) - 1) * cell * 0.5
    y = cy - 2.5 * cell
    for cells, n in marks:
        for i, on in enumerate(cells):
            if on == '1':
                left, top = x + (i % n) * cell, y + (i // n) * cell
                d.rectangle([left * ss, top * ss, (left + cell) * ss - 1, (top + cell) * ss - 1], fill=fill)
        x += (n + 1) * cell


def dials():
    """
    メーターの面。Unlit で貼るので、夜はこれだけが自分で光る。

    動く針のほかは、丸い形も数字も全部ここに描く。低い解像度では、板を並べて丸を作るより
    絵に描いた方が読める。速度計・回転計と、小さい燃料計・水温計。

    **針は琥珀色にする。** 夜の車内で唯一の暖色になり、外の青白い光と分かれる
    """
    ss = 3
    size = (DIALS[0] * ss, DIALS[1] * ss)
    im = Image.new('RGB', size, (16, 16, 19))
    d = ImageDraw.Draw(im)
    # 地の板。上へ向かうほど暗くして、庇の影を焼き込む
    for y in range(size[1]):
        k = 0.55 + 0.45 * (y / float(size[1]))
        d.line([(0, y), (size[0], y)], fill=(int(34 * k), int(33 * k), int(38 * k)))

    def face(cx, cy, r, ticks, major, needle, numbers=()):
        cx, cy, r = cx * ss, cy * ss, r * ss
        # 枠の輪。塗った鉄
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(104, 99, 90))
        d.ellipse([cx - r + 3 * ss, cy - r + 3 * ss,
                   cx + r - 3 * ss, cy + r - 3 * ss], fill=(20, 19, 22))
        for i in range(ticks + 1):
            a = math.radians(135 + 270.0 * i / ticks)
            big = (i % major) == 0
            # 数字のある盤は目盛りを短くして、字と離す
            long = 9 if numbers else 11
            r0, r1 = r - (long if big else 7) * ss, r - (4 if numbers else 5) * ss
            col = (238, 228, 198) if big else (148, 142, 124)
            d.line([cx + r0 * math.cos(a), cy + r0 * math.sin(a),
                    cx + r1 * math.cos(a), cy + r1 * math.sin(a)],
                   fill=col, width=(3 if big else 2) * ss)
        if needle is not None:
            a = math.radians(135 + 270.0 * needle)
            d.line([cx - r * 0.18 * math.cos(a), cy - r * 0.18 * math.sin(a),
                    cx + (r - 9 * ss) * math.cos(a), cy + (r - 9 * ss) * math.sin(a)],
                   fill=(252, 160, 56), width=3 * ss)
        d.ellipse([cx - 5 * ss, cy - 5 * ss, cx + 5 * ss, cy + 5 * ss], fill=(126, 118, 104))
        for text, x, y, cell in numbers:
            numeral(d, ss, text, cx / ss + x, cy / ss + y, cell, (238, 228, 198))

    # 速度計と回転計の針は描かない。動かすので別の物（Car/SpeedNeedle と Car/RevNeedle）にある
    # 速度計は 20 マイル毎時ごとの太い目盛り、回転計は 1000 回転ごと。
    # 0 は止まっている針の右下へ外す。針の先へ置くと、停車中に針で潰れて読めない
    face(74, 64, 52, 12, 2, None,
         (('0', -13, 30, 3.2), ('40', -18, -18, 3.4), ('80', 18, -18, 3.4), ('120', 15, 22, 3.0)))
    face(190, 64, 52, 10, 2, None,
         (('0', -13, 30, 3.2), ('1', -29, -8, 3.4), ('2', -13, -26, 3.4), ('3', 13, -26, 3.4),
          ('4', 29, -8, 3.4), ('5', 20, 23, 3.4)))
    face(292, 64, 34, 4, 2, 0.62)
    face(366, 64, 34, 4, 2, 0.28)
    # 警告灯。消えている玉が二つと、点いている玉がひとつ
    for x, col in ((424, (54, 40, 34)), (452, (216, 76, 48)), (480, (44, 50, 42))):
        d.ellipse([(x - 8) * ss, 38 * ss, (x + 8) * ss, 54 * ss], fill=col)
    f = ImageFont.truetype(FONT, 14 * ss)
    d.text((424 * ss, 72 * ss), '08214', font=f, fill=(196, 188, 164))

    im = im.resize(DIALS, Image.LANCZOS)
    # 硝子の内側に溜まった埃。読めなくならない程度に
    im = shade(im, clouds(DIALS, 5171, 4, 1.4).point(lambda v: 128 + (v - 128) // 4), 0.30)
    return im


# ---- 帯 4。畑と未舗装路 -------------------------------------------------

def wheat():
    """
    麦の札の絵。**α が形そのもの。**

    箱に麦の絵を貼っても、輪郭は箱のままになる。天面が平らに切れて、株のあいだが
    覗けない。麦が麦に見えるのは面の絵柄ではなく輪郭で、穂先の凸凹と株の隙間が
    それを作っている。そこで形を α に持たせ、交差させた札（BuildDrive.Furrows）へ
    貼って、シェーダーが閾値で抜く。三角も箱の 12 枚から 2 枚へ減る。

    横は繰り返す。札ごとに u をずらすので、同じ並びが隣へ続かない。
    縦は繰り返さない。下端が根、上端が穂の芒で、上へ行くほど疎になる。
    この疎になり方がそのまま畑の稜線の毛羽立ちになる。

    **色はここが持たない。** 黄金色は WheatMat の根元色と穂先色が持っていて、
    この絵は明暗と α だけを預かる。明暗の平均は α の残っているところで中庸（128）に
    寄せてあり、シェーダーが 2 倍して albedo に掛ける。透けたところの rgb も
    同じ 128 で埋める。黒のまま残すと、mip で縁に暗い輪が出る
    """
    size = (SIZE, SIZE)
    rng = random.Random(3307)
    col = Image.new('RGB', size, (128, 128, 128))
    mask = Image.new('L', size, 0)
    pen = Pen(col, mask)

    def py(u):
        """下端を 0、上端を 1 とした高さを画素の y に直す"""
        return (SIZE - 1) * (1.0 - u)

    # 根元の下草。株の付け根を塞ぐ。ここが抜けていると、
    # 近くの札の下から畑の地がそのまま覗いて、麦が宙に浮いて見える。
    #
    # **本数と丈を増やした。** 130 本・丈 0.30 では、札を二枚交差させて重ねても
    # 光の 4 割が素通りして、畑の地が株のあいだからそのまま見えていた。
    # 麦畑を横から見たとき、地面が見えるのは足元の一列だけで、その先は
    # 茎の重なりで詰まっている。密にするのはこの帯で、穂の側ではない
    for _ in range(190):
        x = rng.uniform(0, SIZE)
        tone = rng.randint(48, 104)
        pen.line([(x, py(-0.02)), (x + rng.uniform(-5.5, 5.5), py(rng.uniform(0.10, 0.42)))],
                 tone, width=rng.randint(1, 3))

    # 奥の株。細く暗い茎だけを疎らに立てて、手前の株のあいだを埋める。
    # **手前の株を太らせて埋めてはいけない。** 太らせると穂の輪郭が鈍って、
    # 低い描画解像度では麦ではなく穂綿の塊になる。奥へもう一列置けば、
    # 覆いは増えるのに輪郭は変わらず、そのうえ札 1 枚の中に前後が出る
    for i in range(9):
        x0 = (i + 0.5 + rng.uniform(-0.45, 0.45)) * SIZE / 9.0
        lean = rng.uniform(-11.0, 11.0)
        top = rng.uniform(0.34, 0.62)
        tone = rng.randint(40, 72)
        pts = [(x0 + lean * (k / 9.0) ** 2, py(top * k / 9.0)) for k in range(10)]
        pen.line(pts, tone, width=2)
        for _ in range(rng.randint(1, 2)):
            lu = rng.uniform(0.12, top * 0.8)
            lx = x0 + lean * (lu / max(top, 1e-3)) ** 2
            out = (1 if rng.random() < 0.5 else -1) * rng.uniform(6.0, 14.0)
            tip = lu + rng.uniform(0.08, 0.18)
            pen.poly([(lx - 1.0, py(lu)),
                      (lx + out * 0.70, py(lu + (tip - lu) * 0.50)),
                      (lx + out, py(tip)),
                      (lx + out * 0.42, py(lu + (tip - lu) * 0.44)),
                      (lx + 1.5, py(lu))], tone)

    # 株。奥から手前へ描く。手前ほど明るく太くして、1 枚の札の中にも前後を出す
    stalks = 13
    order = list(range(stalks))
    rng.shuffle(order)
    for rank, i in enumerate(order):
        deep = rank / float(stalks - 1)
        x0 = (i + 0.5 + rng.uniform(-0.38, 0.38)) * SIZE / float(stalks)
        lean = rng.uniform(-13.0, 13.0)
        base = rng.uniform(0.40, 0.60)          # 穂の付け根の高さ
        ear = rng.uniform(0.16, 0.26)           # 穂の丈
        stem = int(56 + 64 * deep + rng.uniform(-10, 14))
        thick = 3 if deep > 0.55 else 2
        pts = []
        for k in range(10):
            t = k / 9.0
            pts.append((x0 + lean * t * t, py(base * t)))
        pen.line(pts, stem, width=thick)
        # 葉。茎だけだと針金を並べたように見える。**札の中ほどの嵩はこれが持つ。**
        # 0〜2 枚では茎と茎のあいだが空いたままで、そこが畑の透け方をそのまま決めていた
        for _ in range(rng.randint(2, 4)):
            lu = rng.uniform(0.08, 0.44)
            lx = x0 + lean * (lu / base) ** 2
            out = (1 if rng.random() < 0.5 else -1) * rng.uniform(8.0, 20.0)
            tip = lu + rng.uniform(0.12, 0.26)
            pen.poly([(lx - 1.0, py(lu)),
                      (lx + out * 0.70, py(lu + (tip - lu) * 0.50)),
                      (lx + out, py(tip)),
                      (lx + out * 0.42, py(lu + (tip - lu) * 0.44)),
                      (lx + 1.5, py(lu))], int(stem * 1.12))
        # 穂。**ここが麦と草を分ける。** 穂軸に沿って小穂を左右へ振り分け、
        # それぞれを斜め上へ向けると、麦の穂の矢筈が出る
        bx = x0 + lean
        tipx = bx + lean * rng.uniform(0.25, 0.70)
        wide = rng.uniform(4.4, 7.0)
        grain = int(148 + 78 * deep + rng.uniform(-16, 22))
        pen.line([(bx, py(base)), (tipx, py(base + ear))], int(grain * 0.66), width=2)
        rows = rng.randint(7, 10)
        for k in range(rows):
            t = k / float(rows - 1)
            cx = bx + (tipx - bx) * t
            cu = base + ear * t
            half = wide * (0.55 + 0.45 * math.sin(math.pi * min(1.0, 0.22 + 0.78 * t))) * (1.0 - 0.45 * t)
            for s in (-1, 1):
                pen.line([(cx + s * half * 0.18, py(cu)),
                          (cx + s * half, py(cu + ear * 0.15))],
                         grain + rng.randint(-14, 14) + int(20 * t),
                         width=3 if deep > 0.45 else 2)
        # 芒。穂の先から跳ねる細い毛。**上端をぎざぎざにしているのはこれ。**
        # 1 画素の線なので遠くでは消えるが、消えたぶんは mip の α が拾う
        for _ in range(rng.randint(3, 6)):
            pen.line([(tipx + rng.uniform(-2.0, 2.0), py(base + ear * rng.uniform(0.55, 1.0))),
                      (tipx + rng.uniform(-6.5, 6.5), py(base + ear + rng.uniform(0.02, 0.10)))],
                     int(grain * 0.92), width=1)

    # ぼかしは明暗だけ。α をぼかすと、閾値で抜いた縁が距離で太ったり痩せたりする
    col = Image.blend(col, hblur(col, 0.7), 0.35)
    col = level(col, mask, 128)
    # **明暗の幅を狭める。** 描いたままだと穂が 255 近くまで行き、シェーダーが 2 倍して
    # 穂先の色（0.935）に掛けた先が振り切れて白く飛ぶ。描画解像度が 1/3 なので、
    # 飛んだ画素は隣と混ざらずそのまま残り、畑が金銀の砂を撒いたようにちらつく。
    # 株を株として見せているのは明暗ではなく α の抜けなので、幅は詰めてよい
    cp = col.load()
    for y in range(SIZE):
        for x in range(SIZE):
            v = int(128 + (cp[x, y][0] - 128) * 0.65)
            cp[x, y] = (v, v, v)
    # 透けたところは平均色で塗り直す。mip が縁の外の色を混ぜても明るさが動かない
    cp = col.load()
    mp = mask.load()
    for y in range(SIZE):
        for x in range(SIZE):
            if mp[x, y] == 0:
                cp[x, y] = (128, 128, 128)
    im = col.convert('RGBA')
    im.putalpha(mask)
    return im


def field():
    """
    畑の地。株のあいだから覗く面と、株の届かない遠くの丘を覆う絵。

    真上からではなく浅い角度で見るので、条播きの筋を道と同じ向きに通す。
    uv は道を横切る向きが u、道に沿う向きが v（BuildDrive.FieldTexel）なので、
    筋は縦線として描く。上下左右へ繰り返す。

    **株の絵と同じく、色はここが持たない。** 地も株と同じシェーダーで塗るので、
    黄金色は FieldMat の色が持つ。平均は中庸（128）
    """
    size = (SIZE, SIZE)
    rng = random.Random(9151)
    # 熟れ具合のむら。これが遠くの丘に斑を作って、一枚の板に見せない
    patch = clouds(size, 2237, 5, 2.4)
    im = tint(size, patch, (84, 84, 84), (176, 176, 176))
    w = Wrap(im)
    # 条播きの筋。0.6 m 間隔にあたる 23 画素ごと。
    # **薄く通す。** 濃く引くと、浅い角度で見たときに畑ではなく板張りに見える
    for i in range(11):
        x = i * SIZE / 11.0 + rng.uniform(-2.0, 2.0)
        w.line([(x, -4), (x + rng.uniform(-6, 6), SIZE + 4)], fill=(186, 186, 186), width=1)
        w.line([(x + 9, -4), (x + 9 + rng.uniform(-6, 6), SIZE + 4)], fill=(96, 96, 96), width=1)
    im = Image.blend(im, tile_blur(im, 2.0), 0.75)
    w = Wrap(im)
    # 穂の粒。筋だけだと縞の板になるので、細かい点を撒いて面を荒らす。
    # **明るさの幅は詰める。** 地は株の陰として暗く塗る（BuildDrive.FieldMat）ので、
    # 235 の粒はシェーダーが二倍した先で 1.84 倍になり、暗い地の上に
    # 白い粒が散って見える。畑の地ではなく砂利を撒いた面に見えた
    for _ in range(1100):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        v = rng.randint(142, 190)
        w.line([(x, y), (x + rng.uniform(-1, 1), y - rng.randint(2, 5))], fill=(v, v, v), width=1)
    im = shade(im, blot(size, 7717, 14, 46, 46, 9.0), 0.34)
    return aim(im, (128, 128, 128))


def dirt():
    """
    未舗装路の土。乾いて白茶けた地面に、小石と車の擦った跡。

    **灰にしない。** 朝日は 11 度から薙ぐので路面に直に当たる光は弱く、
    青い空の環境光が勝つ。絵の側を土の色へ振り切っておかないと、
    黄金色の畑のあいだを灰色の帯が抜けていくことになる
    """
    size = (SIZE, SIZE)
    rng = random.Random(6619)
    grain = Image.blend(noise(size, 1811, 96, 190, 0.6), clouds(size, 5507, 5, 1.8), 0.55)
    im = tint(size, grain, (76, 56, 34), (188, 154, 108))
    w = Wrap(im)
    # 小石。粒を置いて、上側だけ明るくする
    for _ in range(140):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        r = rng.uniform(1.2, 3.4)
        v = rng.randint(150, 210)
        w.ellipse([x - r, y - r * 0.8, x + r, y + r * 0.8], fill=(v, v - 14, v - 34))
        w.ellipse([x - r, y - r * 0.9, x + r * 0.5, y - r * 0.1],
                  fill=(min(255, v + 34), v + 16, v - 12))
    # 引きずった跡。道は z 方向に流れるので筋も縦へ向くが、
    # 端まで通すと板目になる。短く切って途中で絶えさせる
    for _ in range(22):
        x = rng.randrange(SIZE)
        y = rng.randrange(SIZE)
        ln = rng.randint(24, 80)
        v = rng.randint(74, 112)
        w.line([(x, y), (x + rng.uniform(-6, 6), y + ln)],
               fill=(v, v - 8, v - 18), width=rng.randint(1, 2))
    im = Image.blend(im, tile_blur(im, 1.4), 0.55)
    im = shade(im, blot(size, 4231, 16, 40, 40, 8.0), 0.26)
    # **赤を上げて青を抜いた。** 帯 4 の霧は一乗で掛かるので、一番近い路面
    # （ボンネットの先、およそ 10 m）でも 8% の白が乗る。霧は足し算で入るから、
    # 絵を暗くしても色は戻らない。戻るのは赤を足したときだけ。
    # (124,94,58) では乾いた舗装に見える。(152,94,38) は、いまの薄い靄（BuildDrive の density 0.0058）では
    # 霧の白が乗らずに煉瓦の赤土に見え、スコットランドの農道から離れる。その間に置く
    return aim(im, (144, 101, 58))


def rut():
    """
    車輪の通る筋。**土より明るい。**

    夏の朝の乾いた農道で、轍は埃が磨かれて白茶ける。湿った暗い轍として描くと、
    黄金色の畑のあいだを暗い溝が抜けることになり、道が水路に見える。
    踏み固められているので小石は路肩へ弾かれて残らない
    """
    size = (SIZE, SIZE)
    rng = random.Random(2903)
    grain = Image.blend(noise(size, 3313, 108, 176, 1.1), clouds(size, 7727, 5, 2.6), 0.6)
    im = tint(size, grain, (96, 72, 46), (206, 174, 128))
    w = Wrap(im)
    # 轍の溝。縦に通るが、板目に見えないよう本数を抑えて薄く引く
    for _ in range(14):
        x = rng.randrange(SIZE)
        v = rng.randint(58, 92)
        w.line([(x, -4), (x + rng.uniform(-9, 9), SIZE + 4)], fill=(v, v - 6, v - 14), width=1)
    for _ in range(9):
        x = rng.randrange(SIZE)
        v = rng.randint(138, 176)
        w.line([(x, -4), (x + rng.uniform(-9, 9), SIZE + 4)], fill=(v, v - 12, v - 30), width=1)
    # 泥のはねと乾いた斑。踏み固めた面なので粒立ちは残さない
    for _ in range(70):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        r = rng.uniform(1.5, 5.0)
        v = rng.randint(96, 150)
        w.ellipse([x - r, y - r * 0.6, x + r, y + r * 0.6], fill=(v, v - 10, v - 24))
    im = Image.blend(im, tile_blur(im, 2.2), 0.7)
    im = shade(im, blot(size, 8837, 12, 52, 38, 10.0), 0.24)
    # 土（dirt）と同じ理由で赤を上げて青を抜く。運転席から見えている路面は
    # ほとんどがこの轍なので、霧に色を明け渡して困るのはこちらの方が大きい
    return aim(im, (171, 126, 74))


def torn():
    """
    千切れ雲。原作の「真っ白な千切れ雲と、まだ薄青い高い空」。

    層雲の一枚板ではなく、切れ切れの積雲にする。芯を白く抜いて縁を毛羽立たせ、
    小さな千切れも散らす。空の板は下から見上げるので、透けるところは
    まるごと抜く（α 0）。上下左右へ繰り返す
    """
    size = (512, 512)
    rng = random.Random(5477)
    a = Image.new('L', size, 0)
    w = Wrap(a)

    def puff(cx, cy, span, tall, seed):
        """積雲ひとつ。丸を重ねて、上を盛り上げ下を平らにする"""
        r2 = random.Random(seed)
        lumps = int(span / 7) + 5
        for _ in range(lumps):
            t = r2.uniform(-1.0, 1.0)
            x = cx + t * span
            lift = (1.0 - t * t) * tall
            r = r2.uniform(span * 0.14, span * 0.34) * (0.5 + 0.7 * (1.0 - abs(t)))
            y = cy - r2.uniform(0.0, lift)
            w.ellipse([x - r, y - r * 0.82, x + r, y + r * 0.82], fill=r2.randint(228, 255))
        # 底。平らに切り揃える
        for _ in range(lumps // 2):
            t = r2.uniform(-0.9, 0.9)
            x = cx + t * span
            r = r2.uniform(span * 0.10, span * 0.22)
            w.ellipse([x - r, cy - r * 0.34, x + r, cy + r * 0.30], fill=r2.randint(196, 236))

    for i in range(5):
        puff(rng.randrange(512), rng.randrange(512), rng.uniform(46, 96), rng.uniform(30, 64), 700 + i)
    for i in range(9):
        puff(rng.randrange(512), rng.randrange(512), rng.uniform(16, 34), rng.uniform(9, 20), 800 + i)
    # 千切れ。小さな欠片をばら撒く
    for _ in range(40):
        x, y = rng.randrange(512), rng.randrange(512)
        r = rng.uniform(2.5, 9.0)
        w.ellipse([x - r, y - r * rng.uniform(0.28, 0.5), x + r, y + r * rng.uniform(0.28, 0.5)],
                  fill=rng.randint(120, 210))
    # 縁を毛羽立たせる。斑を掛けてから縁だけ削る
    a = tile_blur(a, 2.2)
    ragged = clouds(size, 6121, 5, 1.6)
    ap = a.load()
    rp = ragged.load()
    for y in range(512):
        for x in range(512):
            v = ap[x, y]
            if v == 0:
                continue
            k = 0.45 + rp[x, y] / 255.0 * 1.15
            ap[x, y] = min(255, max(0, int(v * k)))
    a = tile_blur(a, 1.1)
    # 芯は白く抜く。α が 200 止まりだと、真っ白な雲にならない
    a = a.point(lambda v: min(255, int(v * 1.45)))
    # 底はわずかに影る。真っ白のままだと切り絵に見える
    sh = clouds(size, 9311, 4, 2.2).point(lambda v: 210 + v // 6)
    body = Image.composite(Image.new('RGB', size, (255, 255, 255)),
                           Image.new('RGB', size, (222, 230, 244)), sh)
    im = body.convert('RGBA')
    im.putalpha(a)
    return im


def skyhigh():
    """
    高い空を青く沈める板。

    帯 4 の空はカメラの塗り潰し（一色）で、そこには朝靄の白を置いてある。
    地平まで塗り潰しが届くので、畑が靄に溶け切ったところに継ぎ目が出ない。
    そのうえへこの板を敷き、仰角が上がるほど濃く青を乗せて、原作の
    「まだ薄青い高い空」を出す。**靄の側ではなく青の側を板にするのが肝。**
    板には必ず縁があり、縁の外の仰角は塗り潰しの色がそのまま出る。
    青を塗り潰しに置くと、その縁の外に生の青が帯になって残る。

    絵は一様でよいが、まったくの平面だと帯が出るので薄い斑を入れる。
    α は抜かない。濃さは板の色（_BaseColor）と仰角の薄れが決める
    """
    size = (64, 64)
    body = tint(size, clouds(size, 3733, 3, 1.6), (236, 236, 240), (255, 255, 255))
    im = body.convert('RGBA')
    im.putalpha(Image.new('L', size, 255))
    return im


# ---- 路面に落ちる灯り ---------------------------------------------------
#
# どれも HalfAware/RoadGlow で路面へ加算する板の絵。板の縦（v）は 0 が奥、
# 1 が手前で、Bank が振る uv をマテリアルの _BaseMap_ST で 0〜1 へ畳んだもの。
# 明るさの絶対値はマテリアルの色（_BaseColor）が決めるので、ここでは形だけ描く。
# 縁はどれも黒で閉じる。繰り返しの設定のまま貼るので、端が滲むと隣が出る


def smoothstep(a, b, x):
    """
    a から b へ、両端を寝かせて 0→1。

    **a > b でも通す。** 落ちる側の裾を引くのに同じ式を逆向きで使うので、
    そこで 0 を返す書き方にすると板ぜんたいが黙って消える（実際に消した）
    """
    if b == a:
        return 0.0 if x < a else 1.0
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3.0 - 2.0 * t)


# **書き出していない。** 前照灯の照らしは絵をやめ、
# Headlamp.shader が円錐の式から直に描くようになった（2026-09-21）。
# 関数は残してあるので、絵に戻すなら main の save をひとつ足せば効く
def beam():
    """
    前照灯が路面を照らした跡。帯 0〜3 に敷く。

    原作の帯 3 は「街灯が絶え、ヘッドライトだけ」で、その灯りが無いと道そのものが
    見えない。左右の灯りが少し離れて重なるので、手前で二つの芯が並び、
    遠くでひとつに溶ける。真下は照らさない。灯りは鼻先より前に付いていて、
    そこから先へ投げるものなので、車のすぐ前には届かない。

    板は幅 16 m・長さ 44 m で、車の鼻先の 2.6 m 先から敷く。
    照らす幅は距離に連れて開き、11 m あたりで一番明るくなってから落ちる。

    **一番明るいところを手前へ寄せすぎない。** 運転席から道が見え始めるのは
    10.5 m 先（ボンネットの天板の前の角で切れる）で、それより手前は絵に出ない。
    8 m に山を置いていたときは、山がボンネットの陰に隠れたまま、その先の落ちる側だけが
    見えて、道を照らす光ではなく手前に置いた白い塊になった
    """
    wide, deep, near = 16.0, 44.0, 2.6
    size = (128, 256)
    im = Image.new('RGB', size, (0, 0, 0))
    px = im.load()
    grain = clouds(size, 4517, 3, 1.6)
    gp = grain.load()
    for j in range(size[1]):
        # v は 0 が奥。絵は上の行が v 1（手前）に来る
        v = 1.0 - (j + 0.5) / size[1]
        d = near + deep * (1.0 - v)
        half = 1.90 + 0.145 * d
        # 距離の profile。鼻先の前で立ち上がり、11 m で満ちてから落ちる
        rise = smoothstep(near, near + 4.5, d)
        fall = 1.0 / (1.0 + ((max(0.0, d - 11.0)) / 17.0) ** 2)
        # 板の端に届く前に消し切る。残すと遠くの縁が横一線になる
        cut = smoothstep(near + deep, near + deep - 14.0, d)
        run = rise * fall * cut
        if run <= 0.002:
            continue
        for i in range(size[0]):
            x = ((i + 0.5) / size[0] - 0.5) * wide
            t = abs(x) / half
            if t >= 1.0:
                continue
            # 縁の落ち。端で 0 になる
            edge = math.cos(t * math.pi * 0.5) ** 2
            # 左右の芯。灯りが二つ離れて付いているぶん、手前ほど割れて見える
            split = 0.46 * half * smoothstep(30.0, 8.0, d)
            core = 0.0
            for c in (-split, split):
                core += math.exp(-((x - c) / (0.62 * half)) ** 2)
            core = min(1.35, core)
            k = run * edge * (0.55 + 0.45 * core)
            # 濡れた路面でも照らしは一様ではない。粒を薄く掛ける
            k *= 0.86 + gp[i, j] / 255.0 * 0.28
            px[i, j] = _warm(k, (1.00, 0.965, 0.885))
    return im


def pool():
    """
    街灯が一本ぶん路面へ落とす橙の溜まり。帯 1 に敷く。

    設計書の帯 2（実装の帯 1）は「街灯の橙が一定の間隔で流れる」。街灯の頭が
    光っているだけでは点が並ぶだけで、流れるのはこの溜まりの方。
    板は幅 12 m・長さ 22 m で、灯りの腕の真下に置く。
    縁を立てると道に橙の楕円が置いてあるように見えるので、外へ長く引く。

    **絵は明暗だけ持つ。** 橙はマテリアル（BuildDrive.LampHue）が掛ける。
    絵にも色を持たせていたときは橙が二度掛かり、溜まりが (1, 0.53, 0.15) の
    彩度 85% になって、路面ではなく塗料の池に見えた
    """
    size = (128, 128)
    im = Image.new('RGB', size, (0, 0, 0))
    px = im.load()
    grain = clouds(size, 8821, 3, 1.8)
    gp = grain.load()
    for j in range(size[1]):
        b = ((j + 0.5) / size[1] - 0.5) * 2.0
        for i in range(size[0]):
            a = ((i + 0.5) / size[0] - 0.5) * 2.0
            # uv では円。板が道に沿って長いので、路面では楕円になる。
            # ここで縦を詰めると縁で消え切らず、板の前後の端が横一線に出る
            r = math.sqrt(a * a + b * b)
            if r >= 1.0:
                continue
            k = math.cos(r * math.pi * 0.5) ** 2
            # 芯を足す。真下だけは白へ寄る
            k = min(1.0, k * 0.72 + math.exp(-(r / 0.34) ** 2) * 0.46)
            k *= 0.88 + gp[i, j] / 255.0 * 0.24
            px[i, j] = _warm(k, (1.0, 1.0, 1.0))
    return im


def smear():
    """
    濡れた舗装に落ちるネオンの映り込み。帯 0 に敷く。

    設計書の帯 1（実装の帯 0）は「濡れた舗装。まだ雨」で「ネオンの照り返し」。
    看板が自分で光っているだけでは、路面が濡れている理由がどこにも出ない。
    映り込みは看板の足元から手前へ長く伸び、途中で波に千切れる。
    板は幅 2.2 m・長さ 20 m。色はマテリアルが看板ごとに持つ
    """
    size = (64, 256)
    im = Image.new('RGB', size, (0, 0, 0))
    px = im.load()
    rng = random.Random(3391)
    # 波の刻み。手前ほど大きく崩れる
    ripple = [rng.uniform(0.0, math.pi * 2.0) for _ in range(7)]
    for j in range(size[1]):
        v = 1.0 - (j + 0.5) / size[1]
        # 看板の足元は板の真ん中。そこから両側へ伸びるが、手前側を長く残す
        along = v - 0.5
        run = math.exp(-((along * (3.4 if along > 0 else 2.0)) ** 2))
        if run <= 0.003:
            continue
        # 波で千切れる。足元から離れるほど深く切れる
        broken = 1.0
        for k, ph in enumerate(ripple):
            broken *= 1.0 - 0.30 * abs(along) * 2.0 * max(0.0, math.sin(v * (9.0 + k * 5.0) * math.pi + ph))
        broken = max(0.0, broken)
        # 看板の足元がいちばん太く、離れるほど細って千切れる
        half = 0.86 - 0.46 * abs(along) * 2.0
        for i in range(size[0]):
            a = ((i + 0.5) / size[0] - 0.5) * 2.0
            t = abs(a) / half
            if t >= 1.0:
                continue
            k = math.cos(t * math.pi * 0.5) ** 2 * run * (0.35 + 0.65 * broken)
            px[i, j] = _warm(k, (1.0, 1.0, 1.0))
    return im


def _warm(k, hue):
    """0〜1 の強さを色に直す。芯は白へ寄せる。板は加算なので α は使わない"""
    k = max(0.0, min(1.0, k))
    out = []
    for c in hue:
        # 強いところほど色が抜ける。灯りの芯はどの色でも白い
        mix = c + (1.0 - c) * k * k * 0.55
        out.append(int(max(0.0, min(255.0, 255.0 * k * mix)) + 0.5))
    return tuple(out)


# ---- ガレージ。油染み・ゴム・隣の車の塗り -------------------------------

def oilstain():
    """
    床の油染み。**唯一 α を持つ床の絵で、唯一の判じ物でもある。**

    これまでは輪郭を崩した扇にほぼ真っ黒（0.030）を塗っていた。実画面では
    床に開いた穴か、でなければ水たまりにしか見えない。オーナーの第一声が
    「あの黒いのは水たまり？」だったのはそのとおりで、油だと読める手掛かりが
    絵にも形にも一つも無かった。

    油だと分かるのは次の 3 つが揃ったときで、どれも欠かせない。

      - **薄膜の虹。** これが決め手。水たまりは虹を出さない。
        コンクリートの上の油だけが、膜の厚みに応じて赤紫から青緑へ色を回す
      - **縁がぼける。** 油は染み込むので、濃い芯のまわりに地の染みた輪が広がり、
        外へ行くほど薄れて消える。四角く切れた縁や、はっきりした輪郭は水の方の印
      - **芯は黒ではなく焦茶。** 真っ黒は穴に見える。溜まった油は褐色を帯びる

    虹は **濃く描く。** 画面は 32 段に落として Bayer で撒くので、値は 8.2 刻みに
    しか乗らない。実物ほどの淡さで描くと、posterise を通ったところで丸ごと
    床と同じ段に落ちて消える。

    α を持つので `Stain` は 0〜1 の uv を振って 1 枚ずつ貼る（`FanY` の
    位置そのままの uv ではなく `Patch`）。染みの大きさが変わっても
    芯と輪と虹の割合は変わらない
    """
    size = (SIZE, SIZE)
    col = Image.new('RGB', size, (0, 0, 0))
    mask = Image.new('L', size, 0)
    cp = col.load()
    mp = mask.load()
    # 縁の崩れと膜の斑。虹が同心円に並ばないよう、位相をこの斑で散らす
    edge = clouds(size, 6607, 4, 2.2).load()
    # **spread を通す。** clouds は 116〜138 ほどの幅しか返さないので、
    # そのまま位相に使うと色が回りきらず、虹が一色の靄になる（実際そうなった）
    film = spread(clouds(size, 9103, 2, 6.0), 5.0).load()
    thin = spread(clouds(size, 2207, 2, 5.0), 4.0).load()
    grain = noise(size, 2411, 0, 255, 0.6).load()
    mid = (SIZE - 1) * 0.5
    for y in range(SIZE):
        for x in range(SIZE):
            dx = (x - mid) / mid
            dy = (y - mid) / mid
            r = math.sqrt(dx * dx + dy * dy)
            # 縁を崩す。丸いままだと判子を押したように見える
            r *= 1.0 + (edge[x, y] - 128) / 128.0 * 0.42
            if r >= 1.0:
                continue
            # 芯はべったり、そのまわりに染みた輪。二つ足して 1 で止める。
            # 一続きの傾きで落とすと、濃さの無い埃の跡になる
            a = (1.0 - smoothstep(0.46, 0.74, r)) + (1.0 - smoothstep(0.55, 1.0, r)) * 0.55
            a = min(1.0, a) * (0.88 + (grain[x, y] / 255.0) * 0.12)
            if a <= 0.02:
                continue
            # 地の色。芯は溜まった油、外は染みたコンクリート。
            # 外へ行くほど褐色へ寄せる。灰色のまま薄めると濡れた石に見える。
            #
            # **値は sRGB で置く。** 絵は sRGB として読まれるので、床の地の色
            # （線形 0.098 ＝ sRGB 88）と同じ物差しでは比べられない。芯の 40 は
            # 線形の 0.021 にあたり、床のおよそ 5 分の 1 になる
            k = smoothstep(0.05, 0.88, r)
            base = [40 + 46 * k, 34 + 36 * k, 29 + 26 * k]
            # 薄膜の虹。**位相はほとんど斑が持つ。** 半径から回すと同心の輪になり、
            # 油ではなく的に見えた。膜は流れて溜まるので、色は島のように散る
            phase = r * 2.0 + (film[x, y] - 128) / 128.0 * 6.2
            glow = smoothstep(0.18, 0.40, r) * (1.0 - smoothstep(0.62, 0.95, r))
            # 斑そのものでも間引く。膜の薄いところにしか虹は出ない
            glow *= 0.62 * max(0.0, min(1.0, (thin[x, y] - 96) / 78.0))
            for i in range(3):
                hue = 0.5 + 0.5 * math.sin(phase + i * 2.094)
                base[i] = base[i] * (1.0 - glow) + (62 + 88 * hue) * glow
            cp[x, y] = tuple(max(0, min(255, int(v + 0.5))) for v in base)
            mp[x, y] = max(0, min(255, int(a * 255 + 0.5)))
    # 撥ねと垂れ。大きな染みのまわりの小さな粒が、床にこぼしたものだと言う
    rng = random.Random(5519)
    d = ImageDraw.Draw(col)
    a = ImageDraw.Draw(mask)
    for _ in range(22):
        ang = rng.uniform(0, math.pi * 2)
        far = rng.uniform(0.78, 1.16) * mid
        px_ = mid + math.cos(ang) * far
        py_ = mid + math.sin(ang) * far * 1.05
        rr = rng.uniform(1.6, 5.2)
        d.ellipse([px_ - rr, py_ - rr, px_ + rr, py_ + rr], fill=(46, 39, 33))
        a.ellipse([px_ - rr, py_ - rr, px_ + rr, py_ + rr], fill=rng.randint(150, 225))
    col = col.filter(ImageFilter.GaussianBlur(1.0))
    mask = mask.filter(ImageFilter.GaussianBlur(0.8))
    col.putalpha(mask)
    return col


def tyre():
    """
    車輪のゴム。左半分が踏み面、右半分が側面（真ん中が肩、右の端がリムに掛かる縁）。縦が回る向き。

    ガレージの灯りの下で見るので、真っ黒に塗ると車輪が四つの穴になる。
    **値は sRGB で置く。** 平均の 44 は線形の 0.026 にあたり、実物のゴムの反射率
    （0.03〜0.05）に収まる。はじめ 13 で焼いたときは線形 0.004 まで落ちて、
    灯りの下でも車輪が四つの黒い穴だった。
    `Texel` 3.0 で貼るので縦は 0.33 m。山の一つが 4 cm ほどに来る
    """
    size = (SIZE, SIZE)
    half = SIZE // 2
    base = clouds(size, 7717, 4, 1.2)
    im = tint(size, spread(base, 1.6), (38, 38, 40), (58, 58, 62))
    w = Wrap(im)
    d = ImageDraw.Draw(im)
    # 踏み面。真ん中の縦の溝の左右に、斜めに切った山を互い違いに並べる
    d.rectangle([0, 0, half - 1, SIZE], fill=(17, 17, 18))
    for j in range(0, SIZE, 32):
        for side in (0, 1):
            y = j + 16 * side
            mid = [(half // 2 - 4, y + 3), (half // 2 - 4, y + 22), (34, y + 30), (34, y + 9)]
            edge = [(30, y + 11), (30, y + 28), (0, y + 28), (0, y + 11)]
            for quad in (mid, edge):
                pts = quad if side == 0 else [(half - 1 - x, v) for x, v in quad]
                for dy in (-SIZE, 0, SIZE):
                    q = [(x, v + dy) for x, v in pts]
                    d.polygon(q, fill=(66, 66, 70))
                    d.line([q[0], q[3]], fill=(92, 91, 92), width=2)
    # 側面。肩の山の続き、浮き出た輪が二本、メーカーの字の代わりの短い浮き彫り
    for j in range(0, SIZE, 16):
        w.rect([half, j + 3, half + 20, j + 11], fill=(66, 66, 70))
    ring = Image.new('L', size, 128)
    rd = ImageDraw.Draw(ring)
    for x, tone, width in ((half + 25, 60, 3), (half + 29, 176, 2), (half + 78, 64, 2), (half + 81, 170, 2), (half + 112, 56, 5), (half + 118, 166, 3)):
        rd.line([(x, 0), (x, SIZE)], fill=tone, width=width)
    rng = random.Random(3307)
    y = 20
    while y < 150:
        tall = rng.randint(6, 13)
        rd.rectangle([half + 44, y, half + 62, y + tall], fill=172)
        rd.rectangle([half + 49, y + 2, half + 57, y + tall - 3], fill=120)
        y += tall + 4
    im = shade(im, tile_blur(ring, 0.7), 0.60)
    # 乾いた泥。溝の底と側面の下に、茶色が薄く残る
    mud = Image.new('RGB', size, (74, 64, 52))
    im = Image.composite(mud, im, spread(clouds(size, 9127, 4, 3.0), 2.0).point(lambda v: max(0, min(120, (v - 118) * 2))))
    im = tile_blur(im, 0.6)
    # 使い込んだ肌。細かい傷と、縁石で削れた明るい擦れ
    w = Wrap(im)
    for _ in range(70):
        x, y = rng.randrange(SIZE), rng.randrange(SIZE)
        ln = rng.randint(4, 14)
        ang = rng.uniform(0, math.pi)
        w.line([(x, y), (x + ln * math.cos(ang), y + ln * math.sin(ang))],
               fill=(88, 88, 90) if rng.random() < 0.3 else (18, 18, 19), width=1)
    im = tile_blur(im, 0.4)
    return aim(im, (46, 45, 44))


def paint():
    """
    隣の車の塗り。**色は持たず、汚れと褪せだけを持つ。**

    共用のガレージに何台も並べるので、車ごとに絵を焼くと絵だけで 5 枚増える。
    平均をほぼ白に揃えた 1 枚を全部で使い回し、色はマテリアルの `_BaseColor` で
    掛ける（`Paint`）。URP の Lit は絵に地の色を掛けるので、これで色だけ差し替わる。

    縦の 1 枚が 1.6 m にあたり、下の端が床（BuildDriveNeighbours の PaintUv）。
    敷居のまわりに走った跡の泥が撥ね、上へ行くほど薄れる。上の半分は屋根とボンネットにも貼る。
    前は一面に縦の筋と丸い剥げを散らしていて、節のある板で作った車に見えた

    自分の車（`CarBody`）はこれを使わない。あちらは褪せた緑そのものを絵が持っていて、
    斑も剥げもその色に合わせて描いてある
    """
    size = (SIZE, SIZE)
    im = tint(size, spread(clouds(size, 4441, 5, 9.0), 1.5), (214, 213, 212), (250, 250, 250))
    rng = random.Random(6661)
    # 乗った埃。細かい粒なので、近くで粉をふいて見えるだけ
    im = shade(im, spread(noise(size, 771, 60, 196, 0.7), 1.2), 0.07)
    # 泥。下の端がいちばん濃く、撥ねた粒が上へ散る
    mask = Image.new('L', size, 0)
    mx = mask.load()
    cloud = spread(clouds(size, 9341, 5, 2.0), 2.4).load()
    for y in range(SIZE):
        # 絵の下の端からの高さ。m
        up = (SIZE - 1 - y) / float(SIZE) * 1.6
        near = max(0.0, 1.0 - max(0.0, up - 0.22) / 0.34)
        for x in range(SIZE):
            mx[x, y] = int(max(0, min(190, 190 * near ** 1.5 * (0.45 + 0.75 * cloud[x, y] / 255.0))))
    d = ImageDraw.Draw(mask)
    for _ in range(170):
        up = 0.30 + abs(rng.gauss(0, 0.17))
        x, y = rng.randrange(SIZE), SIZE - up / 1.6 * SIZE
        r = rng.uniform(0.6, 1.9)
        d.ellipse([x - r, y - r, x + r, y + r], fill=rng.randint(60, 140))
    im = Image.composite(Image.new('RGB', size, (138, 124, 108)), im, mask.filter(ImageFilter.GaussianBlur(0.7)))
    # 洗わずに雨に当たった跡。腰の線（0.7 の高さ）から下へ、ごく薄く
    streak = Image.new('L', size, 128)
    w = ImageDraw.Draw(streak)
    for _ in range(16):
        x = rng.randrange(SIZE)
        y = rng.randint(70, 110)
        w.line([(x, y), (x + rng.randint(-1, 1), y + rng.randint(20, 60))], fill=104, width=rng.randint(1, 3))
    im = shade(im, tile_blur(streak, 1.6), 0.30)
    # 擦り傷。横に浅く
    w = Wrap(im)
    for _ in range(9):
        x, y = rng.randrange(SIZE), rng.randrange(60, SIZE - 50)
        ln = rng.randint(8, 34)
        w.line([(x, y), (x + ln, y + rng.randint(-3, 3))], fill=(255, 255, 255), width=1)
    im = im.filter(ImageFilter.GaussianBlur(0.4))
    return aim(im, (232, 230, 227))


def detail():
    """
    車の内装の細かい印刷物をまとめた一枚。ラジオの面、暖房の操作盤、折り畳んだ道路地図、
    車検の丸い札、変速の握りの図、カセットの札、警笛の押しの紋。升の置き場は BuildDriveCabin.cs の Print と揃える
    """
    ss = 3
    im = Image.new('RGB', (512 * ss, 256 * ss), (20, 19, 19))
    d = ImageDraw.Draw(im)

    def font(px):
        return ImageFont.truetype(FONT, int(px * ss))

    def box(x0, y0, x1, y1, fill, r=0, line=None, wide=1):
        d.rounded_rectangle([x0 * ss, y0 * ss, x1 * ss - 1, y1 * ss - 1], r * ss, fill=fill, outline=line, width=wide * ss)

    def word(text, x, y, px, fill, anchor='mm'):
        d.text((x * ss, y * ss), text, font=font(px), fill=fill, anchor=anchor)

    # ラジオ。上に目盛りの窓、下にカセットの口（0..256, 0..80）
    box(0, 0, 256, 80, (30, 29, 29))
    box(4, 4, 252, 76, (18, 17, 18), 4, (78, 75, 70))
    box(22, 8, 234, 38, (54, 33, 14), 2)
    for k in range(21):
        x = 32 + k * 9.6
        d.line([x * ss, 23 * ss, x * ss, (30 if k % 5 else 34) * ss], fill=(226, 176, 92), width=2 * ss)
    for text, x in (('55', 34), ('70', 80), ('90', 128), ('120', 176), ('160', 222)):
        word(text, x, 15, 11, (240, 196, 112))
    box(46, 46, 210, 66, (6, 6, 7), 2, (92, 88, 82))
    box(52, 50, 204, 56, (38, 37, 38))
    word('STEREO', 26, 56, 8, (170, 164, 150))
    word('TAPE', 230, 56, 9, (170, 164, 150))

    # 暖房（0..256, 80..144）。溝三本と、青から赤への印
    box(0, 80, 256, 144, (26, 25, 26))
    for k, name in enumerate(('AIR', 'HEAT', 'FAN')):
        y = 92 + k * 19
        box(58, y - 3, 228, y + 3, (6, 6, 7), 2)
        word(name, 30, y, 12, (206, 198, 178))
        if k == 1:
            for x in range(58, 228):
                t = (x - 58) / 170.0
                d.line([x * ss, (y + 5) * ss, x * ss, (y + 8) * ss], fill=(int(50 + 160 * t), 60, int(170 - 130 * t)), width=ss)

    # 道路地図（256..384, 0..96）
    box(256, 0, 384, 96, (196, 190, 164))
    rnd = random.Random(8123)
    for col, wide, n in (((150, 172, 128), 11, 7), ((120, 156, 178), 4, 3), ((196, 92, 60), 2, 5), ((214, 170, 74), 2, 7)):
        for _ in range(n):
            x, y = 256 + rnd.random() * 128, rnd.random() * 96
            way = [(x * ss, y * ss)]
            a = rnd.random() * 6.28
            for _ in range(9):
                a += rnd.uniform(-0.6, 0.6)
                x = min(382, max(258, x + math.cos(a) * 15))
                y = min(94, max(2, y + math.sin(a) * 15))
                way.append((x * ss, y * ss))
            d.line(way, fill=col, width=wide * ss)
    for x in (288, 320, 352):
        d.line([x * ss, 0, x * ss, 96 * ss], fill=(150, 144, 122), width=2 * ss)

    # 地図の表紙（384..512, 0..96）
    box(384, 0, 512, 96, (36, 62, 96))
    box(384, 0, 512, 26, (178, 56, 42))
    word('ROAD ATLAS', 448, 13, 16, (236, 226, 198))
    word('SCOTLAND', 448, 48, 20, (232, 224, 200))
    word('2158', 448, 74, 16, (210, 180, 90))

    # 丸い札（256..320, 96..160）
    d.ellipse([258 * ss, 98 * ss, 318 * ss, 158 * ss], fill=(206, 200, 176))
    d.ellipse([264 * ss, 104 * ss, 312 * ss, 152 * ss], outline=(70, 112, 96), width=4 * ss)
    word('66', 288, 128, 26, (60, 60, 58))
    # 変速の図（320..384, 96..160）
    d.ellipse([320 * ss, 96 * ss, 384 * ss, 160 * ss], fill=(24, 23, 23))
    ink = (222, 216, 198)
    for x in (338, 352, 366):
        d.line([x * ss, 114 * ss, x * ss, (142 if x < 360 else 128) * ss], fill=ink, width=3 * ss)
    d.line([338 * ss, 128 * ss, 366 * ss, 128 * ss], fill=ink, width=3 * ss)
    # 警笛の押しの紋（384..448, 96..160）
    d.rectangle([384 * ss, 96 * ss, 448 * ss, 160 * ss], fill=(34, 31, 30))
    d.ellipse([392 * ss, 104 * ss, 440 * ss, 152 * ss], fill=(120, 112, 98))
    d.ellipse([396 * ss, 108 * ss, 436 * ss, 148 * ss], fill=(28, 44, 38))
    d.polygon([(402 * ss, 138 * ss), (412 * ss, 118 * ss), (418 * ss, 128 * ss), (423 * ss, 120 * ss), (431 * ss, 138 * ss)], fill=(196, 188, 166))
    # カセットの札（448..512, 96..136）
    box(448, 96, 512, 136, (196, 186, 158))
    box(448, 96, 512, 105, (190, 84, 48))
    d.line([454 * ss, 113 * ss, 500 * ss, 113 * ss], fill=(70, 74, 104), width=2 * ss)
    box(462, 119, 498, 131, (34, 32, 32), 5)
    # 書き付け（256..384, 160..240）
    box(256, 160, 384, 240, (206, 200, 180))
    for k in range(7):
        d.line([264 * ss, (170 + k * 10) * ss, (264 + rnd.uniform(60, 108)) * ss, (170 + k * 10) * ss], fill=(86, 90, 116), width=2 * ss)
    # 扉の鏡に映る後ろの道（384..448, 160..256）。上が霞んだ空、下が地面と消えていく道
    for y in range(160, 256):
        t = (y - 160) / 40
        hue = (150 + 40 * t, 162 + 32 * t, 172 + 14 * t) if y < 200 else (112 - 0.5 * (y - 200), 106 - 0.5 * (y - 200), 88 - 0.5 * (y - 200))
        box(384, y, 448, y + 1, tuple(int(max(0, c)) for c in hue))
    d.polygon([(414 * ss, 200 * ss), (418 * ss, 200 * ss), (448 * ss, 246 * ss), (448 * ss, 256 * ss), (384 * ss, 256 * ss), (384 * ss, 252 * ss)], fill=(66, 65, 64))
    d.polygon([(384 * ss, 200 * ss), (384 * ss, 192 * ss), (396 * ss, 189 * ss), (406 * ss, 195 * ss), (414 * ss, 200 * ss)], fill=(92, 98, 84))
    im = im.resize((512, 256), Image.LANCZOS)
    return shade(im, clouds((512, 256), 6217, 4, 1.2).point(lambda v: 128 + (v - 128) // 3), 0.35)


def save_plain(im, name):
    """Drive を冠さない名前で保存する。雲の絵は帯をまたいで名前が決まっている"""
    path = os.path.join(OUT, name + '.png')
    im.save(path)
    print('%-24s %dx%d' % (os.path.basename(path), im.size[0], im.size[1]))


def main():
    if not os.path.isdir(OUT):
        raise SystemExit('テクスチャの置き場が無い: ' + OUT)
    save(pad(), 'CarPad')
    save(trim(), 'CarTrim')
    save(rim(), 'CarRim')
    save(wood(), 'CarWood')
    save(cloth(), 'CarCloth')
    save(mat(), 'CarMat')
    save(steel(), 'CarSteel')
    save(seat(), 'CarSeat')
    save(crate(), 'CarCrate')
    save(canvas(), 'CarCanvas')
    save(body(), 'CarBody')
    save(dials(), 'CarDials')
    save(detail(), 'CarDetail')
    save(wheat(), 'Wheat')
    save(field(), 'Field')
    save(dirt(), 'Dirt')
    save(rut(), 'Rut')
    save(pool(), 'Pool')
    save(smear(), 'Smear')
    save(oilstain(), 'OilStain')
    save(tyre(), 'CarTyre')
    save(paint(), 'CarPaint')
    save_plain(torn(), 'CloudTorn')
    save_plain(skyhigh(), 'SkyHigh')


if __name__ == '__main__':
    main()
