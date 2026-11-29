"""itch.io 페이지 꾸밈 이미지 만들기 (2026-11-29).
배너(메인 메뉴 장면), 아래로 갈수록 깊어지는 배경, 수영장 수심 표시 모양 섹션 제목.
실행: python -I make_page_art.py <메뉴 프레임 png> <출력 폴더>
"""
import math, random, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
UF = r"C:\Users\mobu\AppData\Local\Microsoft\Windows\Fonts"
NUM = ImageFont.truetype(r"C:\Windows\Fonts\bahnschrift.ttf", 60)
NUM.set_variation_by_name("Bold")
KR = lambda s: ImageFont.truetype(UF + r"\Freesentation-6SemiBold.ttf", s)
KR_L = lambda s: ImageFont.truetype(UF + r"\Freesentation-3Light.ttf", s)

COL = (14, 18, 34)  # 본문 칸 색(BG2)과 같게


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))


def ramp(stops, y):
    for (y0, c0), (y1, c1) in zip(stops, stops[1:]):
        if y <= y1:
            return lerp(c0, c1, (y - y0) / max(1, y1 - y0))
    return stops[-1][1]


# 1) 배너: 메인 메뉴 장면(게임 제목 그대로), 메뉴 글자는 잘라 내고 아래를 본문 색으로 녹인다
src = Image.open(SRC).convert("RGB")
# DEPTH 제목(x≈962)을 가운데에 두고, 오른쪽 메뉴 글자(x≥1585)는 밖으로
crop = src.crop((360, 40, 1564, 40 + 1204 * 440 // 960)).resize((960, 440), Image.LANCZOS)
fade = Image.new("L", (960, 440), 0)
d = ImageDraw.Draw(fade)
for y in range(300, 440):
    d.line([(0, y), (960, y)], fill=int(255 * ((y - 300) / 140) ** 1.6))
crop = Image.composite(Image.new("RGB", (960, 440), COL), crop, fade)
crop.save(f"{OUT}/banner.png", optimize=True)

# 2) 배경: 위는 분홍 벽, 내려갈수록 수영장 물빛을 지나 깊은 어둠. 타일 줄눈은 깊어질수록 사라진다
W, H = 1920, 2160  # itch 배경 최대 3840x2160
stops = [(0, (236, 216, 218)), (380, (214, 200, 222)), (800, (150, 156, 200)),
         (1280, (56, 64, 112)), (1750, (18, 22, 44)), (2160, (7, 8, 15))]
bg = Image.new("RGB", (W, H))
d = ImageDraw.Draw(bg)
for y in range(H):
    d.line([(0, y), (W, y)], fill=ramp(stops, y))
grid = Image.new("L", (W, H), 0)
g = ImageDraw.Draw(grid)
T = 64
for x in range(0, W, T):
    g.line([(x, 0), (x, H)], fill=255)
for y in range(0, H, T):
    g.line([(0, y), (W, y)], fill=255)
mask = Image.new("L", (W, H))
m = ImageDraw.Draw(mask)
for y in range(H):
    m.line([(0, y), (W, y)], fill=int(34 * max(0.0, 1 - y / 1600)))
from PIL import ImageChops
grid = ImageChops.multiply(grid, mask)
bg = Image.composite(Image.new("RGB", (W, H), (255, 255, 255)), bg, grid)
# 떠 있는 빛 공(게임 속 수영장의 흰 공). 본문 칸(가운데 960) 밖에만, 깊을수록 드물고 흐리게
orbs = Image.new("RGBA", (W, H), (0, 0, 0, 0))
o = ImageDraw.Draw(orbs)
random.seed(7)
for i in range(18):
    side = i % 2
    x = random.randint(70, 400) if side == 0 else random.randint(1520, 1850)
    y = int((random.random() ** 1.5) * 1850) + 80
    r = random.randint(14, 46)
    a = int(200 * max(0.15, 1 - y / 2000))
    o.ellipse([x - r, y - r, x + r, y + r], fill=(255, 250, 252, a))
glow = orbs.filter(ImageFilter.GaussianBlur(18))
bg = Image.alpha_composite(bg.convert("RGBA"), glow)
bg = Image.alpha_composite(bg, orbs.filter(ImageFilter.GaussianBlur(2))).convert("RGB")
bg.save(f"{OUT}/background.jpg", quality=86, optimize=True, progressive=True)

# 3) 섹션 제목: 수영장 가장자리 타일에 칠한 수심 표시. 아래 섹션일수록 깊고 어둡다
marks = [("0.9", "어떤 게임인가요", 0.0), ("1.2", "이렇게 놀아요", 0.25), ("1.8", "저장", 0.5),
         ("2.4", "조작", 0.72), ("3.0", "실행", 0.9), ("∞", "깨어날 때까지", 1.0)]
for i, (num, title, depth) in enumerate(marks):
    w, h, t = 600, 96, 48
    tile = lerp((244, 240, 241), (40, 48, 92), depth ** 1.3)
    grout = lerp((206, 200, 208), (26, 31, 62), depth ** 1.3)
    ink = lerp((24, 30, 64), (232, 222, 236), 1.0 if depth > 0.6 else 0.0)
    accent = (226, 98, 128)  # 플라밍고 분홍
    im = Image.new("RGB", (w, h), grout)
    d = ImageDraw.Draw(im)
    for ty in range(0, h, t):
        for tx in range(0, w, t):
            d.rectangle([tx + 1, ty + 1, tx + t - 2, ty + t - 2], fill=tile)
    nf = NUM if num != "∞" else KR(64)  # Bahnschrift에는 ∞ 글자가 없다
    d.text((26, h // 2 + 2), num, font=nf, fill=ink, anchor="lm")
    nw = d.textlength(num, font=nf)
    d.text((26 + nw + 8, h // 2 + 14), "M", font=KR(30), fill=ink, anchor="ls")
    x2 = 26 + nw + 52
    d.line([(x2, 22), (x2, h - 22)], fill=accent, width=4)
    d.text((x2 + 22, h // 2 + 1), title, font=KR(34), fill=ink, anchor="lm")
    d.text((w - 20, h - 14), "DEPTH", font=KR_L(16), fill=lerp(ink, tile, 0.45), anchor="rs")
    im.save(f"{OUT}/h{i}.png", optimize=True)
print("done")
