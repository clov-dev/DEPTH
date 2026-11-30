"""itch.io 섹션 제목(수심 표시) 영어판·한국어판 (2026-11-30).
make_page_art.py의 3) 섹션 제목과 같은 모양. 붉은 선·제목은 모든 이미지에서 같은 x.
영어는 외국 사람도 읽기 쉬운 짧은 단어로.
실행: python make_headers.py <출력 폴더>   → h0_en.png ~ h5_en.png, h0.png ~ h5.png
"""
import sys
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1]
UF = r"C:\Users\mobu\AppData\Local\Microsoft\Windows\Fonts"
BAHN = r"C:\Windows\Fonts\bahnschrift.ttf"


def bahn(size, style):
    f = ImageFont.truetype(BAHN, size)
    f.set_variation_by_name(style)
    return f


NUM = bahn(60, "Bold")
TITLE = bahn(34, "SemiBold")
UNIT = bahn(30, "SemiBold")
SMALL = bahn(16, "Light")
INF = ImageFont.truetype(UF + r"\Freesentation-6SemiBold.ttf", 64)  # Bahnschrift에는 ∞가 없다


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))


KR = ImageFont.truetype(UF + r"\Freesentation-6SemiBold.ttf", 34)
NUMS = [("0.9", 0.0), ("1.2", 0.25), ("1.8", 0.5), ("2.4", 0.72), ("3.0", 0.9), ("∞", 1.0)]
SETS = {
    "_en": (TITLE, ["ABOUT", "HOW TO PLAY", "SAVE", "CONTROLS", "HOW TO RUN", "UNTIL YOU WAKE UP"]),
    "": (KR, ["어떤 게임인가요", "이렇게 놀아요", "저장", "조작", "실행", "깨어날 때까지"]),
}
marks = NUMS
# 붉은 선·제목은 모든 이미지에서 같은 x에 둔다(가장 넓은 숫자 + M 기준)
_d = ImageDraw.Draw(Image.new("RGB", (1, 1)))
BAR_X = 26 + max(_d.textlength(n, font=NUM if n != "∞" else INF) for n, _ in marks) + 8 \
    + _d.textlength("M", font=UNIT) + 22
for suffix, (tfont, titles) in SETS.items():
  for i, ((num, depth), title) in enumerate(zip(marks, titles)):
      w, h, t = 600, 96, 48
      tile = lerp((244, 240, 241), (40, 48, 92), depth ** 1.3)
      grout = lerp((206, 200, 208), (26, 31, 62), depth ** 1.3)
      ink = lerp((24, 30, 64), (232, 222, 236), 1.0 if depth > 0.6 else 0.0)
      accent = (226, 98, 128)
      im = Image.new("RGB", (w, h), grout)
      d = ImageDraw.Draw(im)
      for ty in range(0, h, t):
          for tx in range(0, w, t):
              d.rectangle([tx + 1, ty + 1, tx + t - 2, ty + t - 2], fill=tile)
      nf = NUM if num != "∞" else INF
      d.text((26, h // 2 + 2), num, font=nf, fill=ink, anchor="lm")
      nw = d.textlength(num, font=nf)
      d.text((26 + nw + 8, h // 2 + 14), "M", font=UNIT, fill=ink, anchor="ls")
      x2 = int(BAR_X)
      d.line([(x2, 22), (x2, h - 22)], fill=accent, width=4)
      d.text((x2 + 22, h // 2 + 1), title, font=tfont, fill=ink, anchor="lm")
      d.text((w - 20, h - 14), "DEPTH", font=SMALL, fill=lerp(ink, tile, 0.45), anchor="rs")
      im.save(f"{OUT}/h{i}{suffix}.png", optimize=True)
print("done")
