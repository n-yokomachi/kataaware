# -*- coding: utf-8 -*-
"""一人称の煙草の絵（unity/Assets/Textures/HandCigarette.png）を作る。

横は煙草のまわり（つながる）、縦は下から順に帯で分ける。帯の境は HandCigaretteShape.cs の値と揃える。
画面では煙草の太さが 5 画素前後になるので、細かい模様は入れず、フィルターの斑・紙の焦げ・灰の割れ・火のむらだけを描く。

帯（下から数えた縦の画素）
    2-54    フィルターの巻き紙。口の側から紙の側へ
    56-136  紙
    136-150 紙の焦げ。火の側へ濃くなる
    156-178 灰
    184-206 火。紙の側がいちばん明るい。Unlit の色に掛かる
    210-230 葉の断面。下が真ん中で上が縁
    234-254 フィルターの断面。下が真ん中で上が縁

    python tools/make-cigarette.py
"""
import os

import numpy as np
from PIL import Image

W, H = 32, 256
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "Textures", "HandCigarette.png")
rng = np.random.default_rng(41)


def grain(h, cell_x, cell_y):
    """横につながるむら。0〜1"""
    nx, ny = max(1, W // cell_x), max(2, h // cell_y + 2)
    g = rng.random((ny, nx))
    x = np.arange(W) / cell_x
    y = np.arange(h) / cell_y
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - x0, (y - y0)[:, None]
    a = g[y0][:, x0 % nx] * (1 - fx) + g[y0][:, (x0 + 1) % nx] * fx
    b = g[y0 + 1][:, x0 % nx] * (1 - fx) + g[y0 + 1][:, (x0 + 1) % nx] * fx
    return a * (1 - fy) + b * fy


def mix(a, b, k):
    k = np.asarray(k, float)[..., None]
    return np.asarray(a, float) * (1 - k) + np.asarray(b, float) * k


def main():
    img = np.zeros((H, W, 3))  # 行 0 が下

    def lay(lo, hi, band, pad=2):
        """帯を入れ、上下へ pad 画素だけ端の色を延ばす（縮小した時に隣の帯が混ざらないように）"""
        img[lo:hi] = band
        for k in range(1, pad + 1):
            if lo - k >= 0:
                img[lo - k] = band[0]
            if hi - 1 + k < H:
                img[hi - 1 + k] = band[-1]

    # フィルターの巻き紙。黄土色に濃い斑。紙との境に細い線が二本
    h = 52
    cork = mix((0.74, 0.50, 0.27), (0.86, 0.65, 0.40), grain(h, 8, 8))
    cork = mix(cork, (0.55, 0.33, 0.16), (rng.random((h, W)) < 0.10) * 0.55)
    cork[-5] = cork[-5] * 0.72
    cork[-3] = cork[-3] * 0.72
    lay(2, 54, cork, 0)

    # 紙。継ぎ目の薄い線が縦に一本
    h = 80
    paper = mix((0.83, 0.82, 0.78), (0.91, 0.90, 0.87), grain(h, 8, 10))
    paper[:, 5] *= 0.93
    lay(56, 136, paper, 0)

    # 焦げ。火に近いほど濃い茶、境は波打つ
    h = 14
    edge = grain(h, 4, 14)[0] * 5.0
    k = np.clip((np.arange(h)[:, None] + edge[None, :] - 4.0) / 10.0, 0, 1)
    burnt = mix(mix((0.86, 0.85, 0.81), (0.46, 0.27, 0.13), np.clip(k * 1.7, 0, 1)), (0.07, 0.05, 0.04), np.clip(k * 2.2 - 1.1, 0, 1))
    lay(136, 150, burnt, 0)
    img[150:153] = img[149]

    # 灰。明るい灰と暗い灰の片。割れ目は黒い
    h = 22
    ash = mix((0.42, 0.41, 0.40), (0.82, 0.81, 0.79), np.clip(grain(h, 4, 4) * 1.5 - 0.25, 0, 1))
    ash = mix(ash, (0.12, 0.11, 0.11), (rng.random((h, W)) < 0.08) * 0.8)
    lay(156, 178, ash)

    # 火。芯の明るい片と、赤黒く沈んだ片。紙の側が明るく、先ほど暗い
    h = 22
    up = np.linspace(0, 1, h)[:, None]
    heat = np.clip(grain(h, 4, 5) * 1.5 - 0.15 + 0.35 * (1 - up) - 0.25 * up, 0, 1)
    lay(184, 206, np.stack([0.38 + 0.62 * heat, 0.20 + 0.80 * heat, 0.15 + 0.85 * heat], -1))

    # 葉の断面。茶の刻み
    h = 20
    leaf = mix((0.20, 0.12, 0.06), (0.56, 0.38, 0.20), grain(h, 2, 3))
    leaf[-3:] = mix(leaf[-3:], (0.84, 0.83, 0.79), np.full((3, W), 0.8))
    lay(210, 230, leaf, 1)

    # フィルターの断面。白い綿の縁に巻き紙
    h = 20
    wool = mix((0.72, 0.69, 0.62), (0.90, 0.88, 0.82), grain(h, 4, 4))
    wool[-3:] = mix(wool[-3:], (0.74, 0.52, 0.30), np.full((3, W), 0.85))
    lay(234, 254, wool, 1)

    Image.fromarray((np.clip(img[::-1], 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(OUT)
    print("書いた", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
