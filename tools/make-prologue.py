"""冒頭の回想のテクスチャを描く。unity/Assets/Textures/Prologue/ へ書く。

- Signs.png    通りの店の看板の字。縦に 8 段
- AdOn/AdOff/AdBlank.png  ナーヴ・ターミナルの街頭広告。点いた物、壊れた物、字の消えた物
- BusFront.png バスの行き先
- Swarm.png    ナノマシンの群れと煙の点描。2×2 で、上の二つが塊、下の二つが流れの筋。α で切り抜く
- Glow.png     丸い灯り。黒地（加算で重ねる）

    python tools/make-prologue.py
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = os.path.join(os.path.dirname(__file__), "..", "unity", "Assets", "Textures", "Prologue")
SERIF = "/usr/share/fonts/truetype/liberation/LiberationSerif-Bold.ttf"
SANS = "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf"
rng = np.random.default_rng(2160)


def text(d, box, s, path, size, fill, spacing=0):
    f = ImageFont.truetype(path, size)
    wide = sum(d.textlength(c, font=f) + spacing for c in s) - spacing
    x = (box[0] + box[2] - wide) / 2
    top, bottom = f.getbbox("HX")[1], f.getbbox("HX")[3]
    y = (box[1] + box[3] - (bottom - top)) / 2 - top
    for c in s:
        d.text((x, y), c, font=f, fill=fill)
        x += d.textlength(c, font=f) + spacing


def signs():
    rows = [("BOOKS & MAPS", "#23352f", "#e8dfc8"), ("TEA ROOMS", "#3a1e22", "#ecd9a6"),
            ("TAILOR", "#1e2a3c", "#e8e4da"), ("BAKERY", "#5a3a1c", "#f2e2b8"),
            ("OPTICIAN", "#2b2622", "#d9d4c8"), ("FLOWERS", "#2f4030", "#efe6d2"),
            ("STATIONERS", "#3d1518", "#e6c98a"), ("CHEMIST", "#12363a", "#e4ece6")]
    im = Image.new("RGB", (512, 512))
    d = ImageDraw.Draw(im)
    for i, (s, back, ink) in enumerate(rows):
        y = i * 64
        d.rectangle((0, y, 512, y + 64), fill=back)
        d.rectangle((6, y + 5, 505, y + 58), outline=ink)
        text(d, (0, y, 512, y + 64), s, SERIF, 40, ink, 6)
    im.save(os.path.join(OUT, "Signs.png"))


def ad():
    w, h = 512, 256
    ramp = np.linspace(0, 1, w)[None, :, None] * 0.6 + np.linspace(0, 1, h)[:, None, None] * 0.4
    a, b = np.array([31, 134, 168.0]), np.array([10, 47, 73.0])
    base = np.broadcast_to(a * (1 - ramp) + b * ramp, (h, w, 3))
    on = Image.fromarray(base.astype(np.uint8))
    d = ImageDraw.Draw(on)
    for r, c in ((118, "#2f9dbd"), (92, "#3fb4d2"), (66, "#58cde6")):
        d.ellipse((w / 2 - r * 1.9, h / 2 - r, w / 2 + r * 1.9, h / 2 + r), outline=c, width=2)
    text(d, (0, 22, w, 104), "NERVE", SANS, 74, "#f0fdff", 8)
    text(d, (0, 104, w, 186), "TERMINAL", SANS, 74, "#f0fdff", 4)
    text(d, (0, 200, w, 236), "MINIMUM INFRASTRUCTURE", SANS, 24, "#bfefff", 3)
    on.save(os.path.join(OUT, "AdOn.png"))

    off = Image.new("RGB", (w, h), "#1a0c08")
    d = ImageDraw.Draw(off)
    text(d, (0, 22, w, 104), "NERVE", SANS, 74, "#ff7a2a", 8)
    text(d, (0, 104, w, 186), "TERMINAL", SANS, 74, "#ff7a2a", 4)
    px = np.array(off)
    for _ in range(30):
        y, t, s = rng.integers(0, h - 14), rng.integers(4, 14), rng.integers(-60, 60)
        px[y:y + t] = np.roll(px[y:y + t], s, axis=1)
    for _ in range(11):
        x, y = rng.integers(0, w - 150), rng.integers(0, h - 20)
        px[y:y + rng.integers(6, 20), x:x + rng.integers(40, 150)] = (6, 4, 6)
    Image.fromarray(px).save(os.path.join(OUT, "AdOff.png"))
    Image.new("RGB", (64, 32), "#d8d8dc").save(os.path.join(OUT, "AdBlank.png"))


def bus():
    im = Image.new("RGB", (256, 64), "#0c0c0c")
    d = ImageDraw.Draw(im)
    text(d, (0, 0, 70, 64), "38", SANS, 44, "#f4f0e2")
    text(d, (70, 0, 256, 64), "VICTORIA", SANS, 30, "#f4f0e2", 1)
    im.save(os.path.join(OUT, "BusFront.png"))


def swarm():
    """点の集まり。大きな塊を作ると木の葉に見えるので、細かい粒だけで描く。
    塊は芯を隙間なく詰め（まばらだと重ねても空が透けて、点の散らばりに見える）、縁へ行くほど粒が離れて、板の四角い縁を見せない"""
    n = 128
    out = np.zeros((n * 2, n * 2, 4), np.uint8)
    yy, xx = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    for k in range(4):
        if k < 2:
            # 塊。縦横の比と傾きを変えた、なだらかな山
            turn = rng.uniform(0, np.pi)
            u, v = xx * np.cos(turn) + yy * np.sin(turn), yy * np.cos(turn) - xx * np.sin(turn)
            r = np.hypot(u, v * rng.uniform(1.1, 1.5))
            dens = np.clip(1.55 - r * 1.75, 0, 1) ** 1.2 * np.clip((1 - np.hypot(xx, yy)) * 4, 0, 1)
        else:
            # 流れの筋。横へ長く引いた粒の列。まとまると葉に見えるので、まばらなままにする
            mid = 0.22 * np.sin(xx * rng.uniform(1.5, 3) + rng.uniform(0, 6))
            dens = 0.42 * np.exp(-((yy - mid) / 0.24) ** 2) * np.clip((1 - np.abs(xx)) * 2.2, 0, 1)
        # 粒は 2 画素と 4 画素。粗い画面でも一粒ずつ読める大きさ
        small = rng.random((n // 2, n // 2)).repeat(2, 0).repeat(2, 1)
        large = rng.random((n // 4, n // 4)).repeat(4, 0).repeat(4, 1)
        a = (dens > small) | (dens * (0.45 if k < 2 else 0.2) > large)
        tone = (150 + 90 * np.clip(-yy * 0.5 + 0.3 + small * 0.5, 0, 1)).astype(np.uint8)
        y, x = (k // 2) * n, (k % 2) * n
        out[y:y + n, x:x + n, :3] = tone[..., None]
        out[y:y + n, x:x + n, 3] = a * 255
    Image.fromarray(out).save(os.path.join(OUT, "Swarm.png"))


def glow():
    n = 64
    yy, xx = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    r = np.clip(1 - np.hypot(xx, yy), 0, 1)
    v = (255 * (0.55 * r ** 2.2 + 0.45 * r ** 7)).astype(np.uint8)
    Image.fromarray(np.dstack([v] * 3)).save(os.path.join(OUT, "Glow.png"))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    signs(); ad(); bus(); swarm(); glow()
