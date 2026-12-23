# -*- coding: utf-8 -*-
"""記憶の中（Dive.unity）の面に貼る、繰り返しの絵を描く。

団地・台所・教室・公園・電車は、面ごとに一色の Lit で塗り分けて組んである。
色の調子はそのまま残し、煉瓦の目地・敷石の骨材・絨毯の柄のような「絵柄」だけをここで足す。

**色は BuildDiveSkins.cs が決める。** 組み立てのときに絵の平均の色を測り、
貼った後の平均が元の一色と同じになるようにマテリアルの色を割り戻す。
だからここで描く絵は、明るさと色の揺れだけが合っていればよい。遠くではミップが平均の色に落ち着くので、
離れて見た画面は絵柄を足す前と変わらない。

**描画解像度は 320×180 しか無い。** 5 m 先の 1 m が 26 画素ほどなので、
1 画素より細かい粒は描いても雑音にしかならない。1 枚は 128 画素四方までにする。

uv は面の置かれた座標（m）から振る（Bank.Planar）。横の u は水平、縦の v は高さなので、
煉瓦の段は隣の面とも窓の上とも揃う。1 枚が覆う大きさ（m）は BuildDiveSkins.cs の Skins の表に書く。

    python tools/make-dive-skins.py          # 全部
    python tools/make-dive-skins.py brick    # 名前を並べた物だけ
"""

import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(HERE), 'unity', 'Assets', 'Textures', 'Dive', 'Skins')


# ---- 道具 --------------------------------------------------------------------

def field(rng, h, w, size, stretch=(1.0, 1.0)):
    """継ぎ目の出ない斑。size は斑の大きさ（画素）、stretch は縦と横の伸ばし。平均 0、ばらつき 1"""
    raw = np.fft.fft2(rng.standard_normal((h, w)))
    fy = np.fft.fftfreq(h)[:, None] * size * stretch[0]
    fx = np.fft.fftfreq(w)[None, :] * size * stretch[1]
    f = np.fft.ifft2(raw * np.exp(-(fx * fx + fy * fy) * 4.0)).real
    f -= f.mean()
    return f / max(f.std(), 1e-6)


def grey(h, w, value):
    return np.full((h, w, 3), float(value))


def lay(img, mask, col, amount=1.0):
    """mask（0〜1）の所へ色を重ねる"""
    a = np.clip(mask * amount, 0.0, 1.0)[..., None]
    return img * (1.0 - a) + np.asarray(col, float) * a


def shade(img, f, amount):
    """斑で明るさだけを揺らす"""
    return img * (1.0 + f[..., None] * amount)


def tint(img, f, col, amount):
    """斑で色味を揺らす。col は寄せる色の倍率"""
    return img * (1.0 + f[..., None] * (np.asarray(col, float) - 1.0) * amount)


def spots(rng, h, w, count, r0, r1):
    """継ぎ目をまたぐ丸い点"""
    m = np.zeros((h, w))
    yy, xx = np.mgrid[0:h, 0:w]
    for _ in range(count):
        cy, cx, r = rng.uniform(0, h), rng.uniform(0, w), rng.uniform(r0, r1)
        dy = np.abs(yy - cy); dy = np.minimum(dy, h - dy)
        dx = np.abs(xx - cx); dx = np.minimum(dx, w - dx)
        m = np.maximum(m, np.clip(r - np.sqrt(dx * dx + dy * dy) + 0.5, 0.0, 1.0))
    return m


def bond(rng, h, w, bw, bh, shift, joint, spread, hue, dark=0.0):
    """
    積んだ物（煉瓦・ブロック・石版）。一つずつ明るさと色味を替える。
    返すのは面の色と、目地の濃さ。段は下から数える（v が上向きなので、絵は最後に上下を返す）
    """
    img = np.zeros((h, w, 3))
    seam = np.zeros((h, w))
    rows, cols = h // bh, w // bw
    for r in range(rows):
        off = int(round((r % 2) * shift * bw)) if shift < 1.0 else 0
        for c in range(cols):
            v = 1.0 + rng.normal(0.0, spread)
            if rng.random() < dark:
                v *= 0.78
            warm = float(np.clip(rng.normal(0.0, hue), -hue * 1.6, hue * 1.6))
            col = v * np.array([1.0 + warm, 1.0, 1.0 - warm])
            xs = [(c * bw + off + i) % w for i in range(bw)]
            img[r * bh:(r + 1) * bh, xs] = col
            seam[r * bh:(r + 1) * bh, [(c * bw + off + i) % w for i in range(joint)]] = 1.0
        seam[r * bh:r * bh + joint, :] = 1.0
    return img, seam


def wood(rng, h, w, amount):
    """縦に通る木目"""
    warp = field(rng, h, w, 26, (3.0, 1.0)) * 2.2
    base = field(rng, h, w, 3.0, (24.0, 1.0))
    fine = field(rng, h, w, 1.0, (26.0, 1.0))
    ys, xs = np.mgrid[0:h, 0:w]
    ring = np.sin((xs + warp) / w * np.pi * 2.0 * 7.0)
    f = base * 0.45 + fine * 0.55 + ring * 0.45
    img = shade(grey(h, w, 0.72), f, amount)
    return tint(img, base, (1.03, 1.0, 0.96), 0.4)


# ---- 絵 ----------------------------------------------------------------------

def brick(rng):
    """煉瓦。225 × 75 mm の段を 8 × 16。1.8 × 1.2 m"""
    h = w = 128
    img, seam = bond(rng, h, w, 16, 8, 0.5, 1, 0.11, 0.045, 0.07)
    img *= np.array([0.62, 0.58, 0.55])
    img = shade(img, field(rng, h, w, 2.0), 0.05)
    # 上の縁は雨と煤で沈み、下の縁は光を拾う
    ys = np.arange(h) % 8
    img *= np.where(ys == 7, 0.88, 1.0)[:, None, None]
    img = lay(img, seam, (0.80, 0.86, 0.90), 0.80)
    # 雨だれの縦の染みと、白く吹いた跡
    img = shade(img, np.clip(field(rng, h, w, 20, (3.0, 1.0)), -2, 0.4), 0.035)
    img = lay(img, np.clip(field(rng, h, w, 26) - 1.3, 0, 1), (0.86, 0.86, 0.84), 0.12)
    return img


def cast(rng):
    """型枠の跡の残る打ち放し。板の幅 150 mm。2.4 × 1.2 m"""
    h, w = 64, 128
    img = grey(h, w, 0.74)
    for r in range(8):
        img[r * 8:(r + 1) * 8] *= 1.0 + rng.normal(0.0, 0.035)
        img[r * 8] *= 0.87
    img = shade(img, field(rng, h, w, 2.4, (1.0, 7.0)), 0.035)
    img = shade(img, field(rng, h, w, 30), 0.03)
    # 雨だれ。上から下へ細く
    img = shade(img, np.clip(field(rng, h, w, 5, (12.0, 1.0)) - 0.6, 0, 2.5), -0.028)
    img = tint(img, field(rng, h, w, 26), (1.02, 1.0, 0.96), 0.4)
    # 型枠を締めた穴
    for cx in (16, 80):
        yy, xx = np.mgrid[0:h, 0:w]
        img = lay(img, (np.hypot(xx - cx, yy - 36) < 1.6).astype(float), (0.40, 0.40, 0.40), 0.9)
    return img


def slab(rng):
    """歩かれたコンクリートの床。骨材の粒・染み・踏まれたガム。2 m 四方。ひびは 2 m おきに並んで見えるので描かない"""
    h = w = 128
    img = grey(h, w, 0.74)
    img = shade(img, field(rng, h, w, 30), 0.030)
    img = shade(img, field(rng, h, w, 9), 0.030)
    img = shade(img, rng.standard_normal((h, w)), 0.040)
    img = lay(img, spots(rng, h, w, 46, 0.3, 0.9), (0.52, 0.51, 0.49), 0.75)
    img = lay(img, spots(rng, h, w, 34, 0.3, 0.8), (0.93, 0.92, 0.88), 0.6)
    img = lay(img, spots(rng, h, w, 5, 1.0, 1.7), (0.48, 0.48, 0.48), 0.7)
    img = lay(img, np.clip(field(rng, h, w, 22) - 1.2, 0, 1), (0.50, 0.49, 0.46), 0.18)
    return img


def tarmac(rng):
    """舗装。砕石の粒。1.6 m 四方"""
    h = w = 128
    img = grey(h, w, 0.62)
    img = shade(img, rng.standard_normal((h, w)), 0.13)
    img = shade(img, field(rng, h, w, 2.0), 0.08)
    img = shade(img, field(rng, h, w, 32), 0.035)
    img = lay(img, spots(rng, h, w, 80, 0.3, 0.9), (0.95, 0.95, 0.96), 0.55)
    return img


def render(rng):
    """小石を吹き付けた壁。1.6 m 四方"""
    h = w = 128
    f = field(rng, h, w, 2.6)
    # 粒の上は明るく、下は影
    img = shade(grey(h, w, 0.70), f - np.roll(f, 1, axis=0), 0.10)
    img = shade(img, field(rng, h, w, 40), 0.022)
    return shade(img, np.clip(field(rng, h, w, 6, (10.0, 1.0)) - 0.8, 0, 2), -0.06)


def tile(rng):
    """150 mm の陶板。0.6 m 四方"""
    h = w = 64
    img, _ = bond(rng, h, w, 16, 16, 0.0, 1, 0.022, 0.008)
    img *= 0.88
    ys, xs = np.mgrid[0:h, 0:w]
    img[ys % 16 == 0] = (0.56, 0.55, 0.52)
    img[xs % 16 == 0] = (0.56, 0.55, 0.52)
    # 釉の縁が光を拾う線
    img[(ys % 16 == 14) & (xs % 16 > 2) & (xs % 16 < 14)] *= 1.07
    return img


def boards(rng):
    """床板。幅 125 mm を 8 枚。1.0 × 2.0 m"""
    h, w = 128, 128
    img = wood(rng, h, w, 0.055)
    for c in range(8):
        x = slice(c * 16, (c + 1) * 16)
        img[:, x] *= 1.0 + rng.normal(0.0, 0.075)
        img[:, x] = np.roll(img[:, x], rng.integers(0, h), axis=0)
        img[:, c * 16] *= 0.52
        y = rng.integers(0, h)
        img[y, x] *= 0.60
        for dx in (4, 12):
            for dy in (-3, 3):
                img[(y + dy) % h, c * 16 + dx] *= 0.55
    return img


def grain(rng):
    """塗っていない木。0.6 × 1.2 m"""
    return wood(rng, 128, 64, 0.085)


def beech(rng):
    """木目を刷った化粧板。0.8 × 1.6 m"""
    return wood(rng, 128, 64, 0.045)


def woodchip(rng):
    """木屑を漉き込んだ壁紙の上に塗った壁。0.8 m 四方"""
    h = w = 64
    bump = spots(rng, h, w, 150, 0.3, 0.9)
    img = shade(grey(h, w, 0.86), bump - np.roll(bump, 1, axis=0), 0.065)
    img = shade(img, field(rng, h, w, 30), 0.007)
    return tint(img, field(rng, h, w, 24), (1.01, 1.0, 0.98), 0.2)


def plaster(rng):
    """刷毛で叩いた天井。1.2 m 四方"""
    h = w = 128
    f = field(rng, h, w, 4.5)
    return shade(shade(grey(h, w, 0.88), f - np.roll(f, 1, axis=0), 0.045), field(rng, h, w, 44), 0.014)


def _sprig(img, cy, cx, col, leaf, size, flip=1):
    """花の一枝。花びら五枚と葉三枚"""
    h, w = img.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]

    def gap(py, px):
        dy = (yy - py + h / 2) % h - h / 2
        dx = (xx - px + w / 2) % w - w / 2
        return dy, dx

    for k, (ang, far) in enumerate(((-2.2, 1.5), (-1.0, 1.9), (-1.7, 2.6))):
        ly, lx = cy - np.sin(ang) * size * far * -1.0, cx + np.cos(ang) * size * far * flip
        dy, dx = gap(ly, lx)
        a = ang if flip > 0 else np.pi - ang
        along = dx * np.cos(a) + dy * np.sin(a)
        across = -dx * np.sin(a) + dy * np.cos(a)
        img = lay(img, np.clip(1.3 - np.hypot(along / (size * 0.75), across / (size * 0.32)), 0, 1), leaf, 0.75)
    for k in range(5):
        a = k / 5.0 * 2 * np.pi + 0.3
        dy, dx = gap(cy + np.sin(a) * size * 0.62, cx + np.cos(a) * size * 0.62)
        img = lay(img, np.clip(size * 0.55 - np.hypot(dx, dy) + 0.5, 0, 1), col, 0.85)
    dy, dx = gap(cy, cx)
    return lay(img, np.clip(size * 0.32 - np.hypot(dx, dy) + 0.5, 0, 1), np.asarray(col) * 0.62, 0.9)


def floral(rng):
    """古い花柄の壁紙。0.53 m の幅で半分ずつずらして送る。1.06 m 四方"""
    h = w = 128
    img = grey(h, w, 0.82) * np.array([1.0, 0.985, 0.95])
    xs = np.arange(w)
    img *= (1.0 - 0.035 * (np.abs((xs % 32) - 16) < 1.0))[None, :, None]
    for c in range(2):
        for r in range(2):
            y0 = r * 64 + (32 if c else 0) + 14
            img = _sprig(img, y0, c * 64 + 20, (0.86, 0.56, 0.52), (0.56, 0.62, 0.46), 6.2)
            img = _sprig(img, y0 + 32, c * 64 + 50, (0.80, 0.66, 0.50), (0.58, 0.62, 0.48), 4.4, -1)
    img = shade(img, field(rng, h, w, 40), 0.012)
    return shade(img, rng.standard_normal((h, w)), 0.012)


def trellis(rng):
    """廊下の壁紙。縦縞と小さな花。1.06 m 四方"""
    h = w = 128
    img = grey(h, w, 0.80)
    xs = np.arange(w) % 32
    img *= np.where(xs < 16, 1.05, 0.95)[None, :, None]
    img *= np.where((xs == 0) | (xs == 15), 0.86, 1.0)[None, :, None]
    for c in range(4):
        for r in range(4):
            img = _sprig(img, r * 32 + (16 if c % 2 else 0) + 6, c * 32 + 8, (0.96, 0.88, 0.76), (0.60, 0.70, 0.56), 2.6)
    return shade(img, field(rng, h, w, 40), 0.010)


def fleck(rng):
    """杢の絨毯。0.8 m 四方"""
    h = w = 64
    img = grey(h, w, 0.72)
    img = shade(img, rng.standard_normal((h, w)), 0.085)
    img = lay(img, (rng.random((h, w)) > 0.93).astype(float), (0.92, 0.90, 0.84), 0.6)
    img = lay(img, (rng.random((h, w)) > 0.94).astype(float), (0.48, 0.50, 0.54), 0.6)
    return shade(img, field(rng, h, w, 26), 0.022)


def swirl(rng):
    """七〇年代の絨毯。輪を重ねた柄。1.2 m 四方"""
    h = w = 128
    yy, xx = np.mgrid[0:h, 0:w]
    img = grey(h, w, 0.66)
    for r in range(4):
        for c in range(4):
            cy, cx = r * 32 + 16, (c * 32 + (16 if r % 2 else 0)) % w
            dy = (yy - cy + h / 2) % h - h / 2
            dx = (xx - cx + w / 2) % w - w / 2
            d = np.hypot(dx, dy)
            img = lay(img, (np.abs(d - 13.0) < 2.2).astype(float), (0.92, 0.78, 0.56), 0.62)
            img = lay(img, (d < 8.0).astype(float), (0.52, 0.42, 0.38), 0.65)
            img = lay(img, (d < 3.6).astype(float), (0.98, 0.76, 0.48), 0.75)
    img = shade(img, rng.standard_normal((h, w)), 0.055)
    return shade(img, field(rng, h, w, 40), 0.025)


def lincrusta(rng):
    """型押しの腰壁。菱を並べて厚く塗ったもの。0.4 m 四方"""
    h = w = 64
    yy, xx = np.mgrid[0:h, 0:w]
    ay = np.abs((yy % 32) - 15.5)
    ax = np.abs((xx % 32) - 15.5)
    d = ax + ay
    rise = np.where(d < 13.0, 1.0, 0.0) - np.where(d < 9.0, 0.6, 0.0) + np.where(d < 4.0, 0.8, 0.0)
    img = shade(grey(h, w, 0.74), rise - np.roll(rise, 1, axis=0), 0.17)
    return shade(img, field(rng, h, w, 20), 0.018)


def lino(rng):
    """300 mm の樹脂の床板。大理石模様を市松に向きを替えて貼る。1.2 m 四方"""
    h = w = 128
    a = field(rng, h, w, 7, (1.0, 5.0))
    b = field(rng, h, w, 7, (5.0, 1.0))
    ys, xs = np.mgrid[0:h, 0:w]
    odd = ((ys // 32 + xs // 32) % 2).astype(bool)
    img = shade(grey(h, w, 0.80), np.where(odd, a, b), 0.038)
    img = lay(img, np.where(odd, np.clip(a - 1.5, 0, 1), np.clip(b - 1.5, 0, 1)), (0.60, 0.60, 0.58), 0.55)
    img *= np.where(odd, 1.03, 0.97)[..., None]
    img[(ys % 32 == 0) | (xs % 32 == 0)] *= 0.86
    # 椅子と靴の擦れ
    for _ in range(9):
        y, x = rng.integers(0, h), rng.integers(0, w)
        for i in range(rng.integers(4, 11)):
            img[(y + i // 3) % h, (x + i) % w] *= 0.86
    return shade(img, field(rng, h, w, 40), 0.03)


def terracotta(rng):
    """素焼きの床。300 mm の升に揃えて一枚ずつ焼きむらを替える。1.2 m 四方"""
    h = w = 128
    img, _ = bond(rng, h, w, 32, 32, 0.0, 1, 0.06, 0.012)
    img *= 0.72
    img = shade(img, field(rng, h, w, 9), 0.055)
    img = lay(img, spots(rng, h, w, 40, 0.3, 0.9), (0.44, 0.44, 0.46), 0.5)
    return shade(img, rng.standard_normal((h, w)), 0.02)


def cord(rng):
    """椅子張りの布。菱の織り柄。0.48 m 四方"""
    h = w = 64
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.abs((yy % 16) - 7.5) + np.abs((xx % 16) - 7.5)
    img = grey(h, w, 0.70)
    img = lay(img, (np.abs(d - 6.5) < 1.2).astype(float), (0.94, 0.90, 0.72), 0.45)
    img = lay(img, (d < 2.4).astype(float), (0.50, 0.42, 0.34), 0.5)
    img *= np.where(xx % 2 == 0, 1.03, 0.97)[..., None]
    return shade(img, field(rng, h, w, 18), 0.008)


def weave(rng):
    """服と布。0.5 m 四方"""
    h = w = 64
    img = shade(grey(h, w, 0.80), field(rng, h, w, 1.6, (1.0, 4.0)), 0.045)
    img = shade(img, field(rng, h, w, 1.6, (4.0, 1.0)), 0.045)
    return shade(img, field(rng, h, w, 16), 0.025)


def block(rng):
    """塗ったコンクリートの積みブロック。450 × 225 mm。1.8 × 0.9 m"""
    h, w = 64, 128
    img, seam = bond(rng, h, w, 32, 16, 0.5, 1, 0.018, 0.006)
    img *= 0.86
    f = field(rng, h, w, 1.8)
    img = shade(img, f - np.roll(f, 1, axis=0), 0.030)
    img = lay(img, seam, (0.66, 0.66, 0.65), 0.75)
    # 目地の下の縁。塗りが溜まって光る
    img = lay(img, np.roll(seam, 1, axis=0) * (1 - seam), (0.97, 0.97, 0.96), 0.35)
    return shade(img, field(rng, h, w, 36), 0.025)


def grass(rng):
    """芝。株の明暗と葉先。2 m 四方"""
    h = w = 128
    img = grey(h, w, 0.62)
    img = shade(img, field(rng, h, w, 7), 0.10)
    img = shade(img, field(rng, h, w, 1.8, (2.6, 1.0)), 0.13)
    img = tint(img, field(rng, h, w, 14), (1.10, 1.0, 0.92), 0.4)
    for _ in range(420):
        y, x, n = rng.integers(0, h), rng.integers(0, w), rng.integers(2, 5)
        up = rng.random() < 0.62
        lean = rng.choice([-1, 0, 0, 1])
        for i in range(n):
            p = ((y + i) % h, (x + (lean if i > n // 2 else 0)) % w)
            img[p] *= (1.24, 1.20, 1.04) if up else (0.72, 0.76, 0.74)
    return img


def leaf(rng):
    """刈り込んだ生け垣の葉。1 m 四方"""
    h = w = 128
    img = grey(h, w, 0.30)
    yy, xx = np.mgrid[0:h, 0:w]
    for i in range(760):
        cy, cx = rng.uniform(0, h), rng.uniform(0, w)
        a, big = rng.uniform(0, np.pi), rng.uniform(2.0, 3.8)
        v = 0.38 + 0.42 * (i / 760.0) + rng.normal(0, 0.07)
        dy = (yy - cy + h / 2) % h - h / 2
        dx = (xx - cx + w / 2) % w - w / 2
        along = dx * np.cos(a) + dy * np.sin(a)
        across = -dx * np.sin(a) + dy * np.cos(a)
        m = (np.hypot(along / big, across / (big * 0.52)) < 1.0).astype(float)
        warm = rng.normal(0.0, 0.06)
        img = lay(img, m, np.array([v * (1 + warm), v, v * (1 - warm * 1.6)]), 0.95)
    return img


def bark(rng):
    """幹と、風雨に晒した板。縦に走る割れ。0.6 × 1.2 m"""
    h, w = 128, 64
    f = field(rng, h, w, 3.0, (8.0, 1.0))
    img = shade(grey(h, w, 0.68), f - np.roll(f, 1, axis=1), 0.10)
    img = lay(img, np.clip(-f - 1.1, 0, 1), (0.40, 0.39, 0.37), 0.45)
    img = lay(img, np.clip(field(rng, h, w, 9, (3.0, 1.0)) - 0.9, 0, 1), (0.92, 0.91, 0.86), 0.32)
    return shade(img, field(rng, h, w, 30), 0.022)


def gravel(rng):
    """突き固めた砂利の小径。1.6 m 四方"""
    h = w = 128
    img = grey(h, w, 0.70)
    img = shade(img, rng.standard_normal((h, w)), 0.065)
    img = shade(img, field(rng, h, w, 34), 0.028)
    for count, r, v in ((230, 1.1, 0.88), (230, 1.1, 0.54), (60, 1.7, 0.80), (60, 1.7, 0.60)):
        for _ in range(4):
            col = v * (1.0 + rng.normal(0, 0.05, 3) * np.array([1.0, 0.6, 1.0]))
            img = lay(img, spots(rng, h, w, count // 4, 0.4, r), col, 0.75)
    return img


def slate(rng):
    """石版の屋根。250 × 150 mm。2 × 1.2 m"""
    h, w = 64, 128
    img, seam = bond(rng, h, w, 16, 8, 0.5, 1, 0.10, 0.03)
    img *= 0.70
    return lay(img, seam, (0.36, 0.36, 0.38), 0.7)


def scuff(rng):
    """車内の樹脂の内張り。拭き跡と擦り傷。床から 2.4 m で一巡り。2.4 m 四方"""
    h = w = 128
    img = grey(h, w, 0.88)
    img = shade(img, field(rng, h, w, 20, (1.0, 4.0)), 0.022)
    img = shade(img, rng.standard_normal((h, w)), 0.010)
    for _ in range(26):
        y, x = rng.integers(0, h), rng.integers(0, w)
        v = 0.90 if rng.random() < 0.7 else 1.06
        for i in range(rng.integers(4, 14)):
            img[(y + int(i * 0.4)) % h, (x + i) % w] *= v
    return img


PICTURES = {
    'brick': brick, 'cast': cast, 'slab': slab, 'tarmac': tarmac, 'render': render, 'tile': tile,
    'boards': boards, 'grain': grain, 'beech': beech, 'woodchip': woodchip, 'plaster': plaster,
    'floral': floral, 'trellis': trellis, 'fleck': fleck, 'swirl': swirl, 'lincrusta': lincrusta,
    'lino': lino, 'terracotta': terracotta, 'cord': cord, 'weave': weave, 'block': block,
    'grass': grass, 'leaf': leaf, 'bark': bark, 'gravel': gravel, 'slate': slate, 'scuff': scuff,
}


def main(names):
    os.makedirs(OUT, exist_ok=True)
    for name in names or sorted(PICTURES):
        # 種は名前から取る。ほかの絵を足しても、前からある絵は変わらない
        seed = sum((i + 1) * ord(ch) for i, ch in enumerate(name)) * 7919
        img = np.clip(PICTURES[name](np.random.default_rng(seed)), 0.0, 1.0)
        # v は上向き。絵の下の行が壁の下に来るように返す
        out = Image.fromarray((img[::-1] * 255.0 + 0.5).astype(np.uint8), 'RGB')
        path = os.path.join(OUT, name[0].upper() + name[1:] + '.png')
        out.save(path)
        print(path, out.size, 'mean', [round(float(c), 3) for c in img.reshape(-1, 3).mean(0)])


if __name__ == '__main__':
    main(sys.argv[1:])
