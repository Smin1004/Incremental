import os
from PIL import Image, ImageDraw, ImageFont

ROOT = r"C:\Users\Smin\Programming\Incremental"
R = os.path.join(ROOT, "Docs", "Reports")
OUT = os.path.join(ROOT, "Docs", "Capstone")
os.makedirs(OUT, exist_ok=True)
FB = os.path.join(ROOT, "Assets", "Game", "UI", "Fonts", "Pretendard-SemiBold.otf")
FR = os.path.join(ROOT, "Assets", "Game", "UI", "Fonts", "Pretendard-Regular.otf")


def label(img, text, size=44):
    d = ImageDraw.Draw(img)
    f = ImageFont.truetype(FB, size)
    x, y = 18, 14
    bb = d.textbbox((x, y), text, font=f)
    d.rectangle((bb[0] - 10, bb[1] - 8, bb[2] + 10, bb[3] + 8), fill=(255, 255, 255))
    d.text((x, y), text, font=f, fill=(0, 0, 0))


def load(p, crop=None):
    im = Image.open(os.path.join(R, p)).convert("RGB")
    if crop:
        im = im.crop(crop)
    return im


# Figure 1: run, result, tree stacked (each full column width)
gap = 14
run = load(r"Visual12_Screens\C_swirl_hold_ring11.png").resize((1920, 1080), Image.LANCZOS)
res = load(r"UI_Proto2_Screens\result_ring11.png").resize((1920, 1080), Image.LANCZOS)
tree = load(r"TreeV2_Screens\C_ring11_tree.png").resize((1920, 1080), Image.LANCZOS)
label(run, "(a) 판: 홀드로 먼지를 끌어모음", 60)
label(res, "(b) 결과 태양계", 60)
label(tree, "(c) 스킬트리 155노드", 60)
fig1 = Image.new("RGB", (1920, 1080 * 3 + gap * 2), (255, 255, 255))
for i, im in enumerate((run, res, tree)):
    fig1.paste(im, (0, i * (1080 + gap)))
fig1.save(os.path.join(OUT, "fig1_screens.png"))

# Figure 3: abilities (crop out old HUD and debug overlay) + supernova ending, stacked
ab = load("Abilities_Screens/v9_blackhole_138_ring11_late.png", (240, 70, 1920, 1015)).resize((1920, 1080), Image.LANCZOS)
en = load(r"Week5_Screens\ending_4.38s_blast_peak.png").resize((1920, 1080), Image.LANCZOS)
label(ab, "(a) 블랙홀 능력", 60)
label(en, "(b) 초신성 엔딩", 60)
fig3 = Image.new("RGB", (1920, 1080 * 2 + gap), (255, 255, 255))
fig3.paste(ab, (0, 0))
fig3.paste(en, (0, 1080 + gap))
fig3.save(os.path.join(OUT, "fig3_abilities_ending.png"))

# Figure 2: core loop diagram (black on white, print friendly)
S = 2
w, h = 960 * S, 640 * S
img = Image.new("RGB", (w, h), (255, 255, 255))
d = ImageDraw.Draw(img)
fb = ImageFont.truetype(FB, 30 * S)
fs = ImageFont.truetype(FR, 22 * S)


def box(cx, cy, title, sub, fill=(235, 241, 250)):
    bw, bh = 270 * S, 118 * S
    x0, y0 = cx - bw // 2, cy - bh // 2
    d.rounded_rectangle((x0, y0, x0 + bw, y0 + bh), radius=16 * S, fill=fill, outline=(40, 60, 100), width=3 * S)
    d.text((cx, cy - 22 * S), title, font=fb, fill=(10, 20, 40), anchor="mm")
    d.text((cx, cy + 24 * S), sub, font=fs, fill=(60, 70, 90), anchor="mm")
    return (x0, y0, x0 + bw, y0 + bh)


def arrow(p, q, text=None, off=(0, 0)):
    d.line((p, q), fill=(40, 60, 100), width=4 * S)
    import math
    a = math.atan2(q[1] - p[1], q[0] - p[0])
    L = 18 * S
    for s in (+0.45, -0.45):
        d.line((q, (q[0] - L * math.cos(a + s), q[1] - L * math.sin(a + s))), fill=(40, 60, 100), width=4 * S)
    if text:
        mx, my = (p[0] + q[0]) / 2 + off[0] * S, (p[1] + q[1]) / 2 + off[1] * S
        d.text((mx, my), text, font=fs, fill=(150, 60, 20), anchor="mm")


cx = [165, 480, 795]
cy = [110, 330, 550]
b1 = box(cx[0] * S, cy[0] * S, "판 시작", "제한 시간 30초~")
b2 = box(cx[1] * S, cy[0] * S, "홀드 = 중력", "먼지 흡수, 질량 누적")
b3 = box(cx[2] * S, cy[0] * S, "놓기 = 천체", "티어 1~11, 즉시 판매")
b4 = box(cx[2] * S, cy[1] * S, "결과 태양계", "이번 판 천체 공전, ×N")
b5 = box(cx[1] * S, cy[1] * S, "스킬트리", "155노드, 관문 = 링")
b6 = box(cx[0] * S, cy[1] * S, "능력 해금", "링 2~10, 5종 + 진화")
b7 = box(cx[1] * S, cy[2] * S, "청색 거성", "티어 11 도달", fill=(250, 238, 228))
b8 = box(cx[2] * S, cy[2] * S, "초신성 엔딩", "→ 엔들리스", fill=(250, 238, 228))
arrow((b1[2], cy[0] * S), (b2[0], cy[0] * S))
arrow((b2[2], cy[0] * S), (b3[0], cy[0] * S))
arrow((cx[2] * S, b3[3]), (cx[2] * S, b4[1]), "시간 종료", (-62, 0))
arrow((b4[0], cy[1] * S), (b5[2], cy[1] * S))
arrow((b5[0], cy[1] * S), (b6[2], cy[1] * S))
arrow((cx[0] * S, b6[1]), (cx[0] * S, b1[3]), "다음 판", (-54, 0))
arrow((cx[1] * S, b5[3]), (cx[1] * S, b7[1]), "링 11", (-40, 0))
arrow((b7[2], cy[2] * S), (b8[0], cy[2] * S))
img = img.resize((w // S * 2 // 2 * 1, h // S * 1), Image.LANCZOS) if False else img
img.save(os.path.join(OUT, "fig2_loop.png"))
print("ok", fig1.size, fig3.size, img.size)

# Figure 4: celestial gallery strip
gal = load("Week4_Screens/gallery.png", (280, 380, 1720, 700))
gal.save(os.path.join(OUT, "fig4_gallery.png"))

# Figure 5: title screen
load("Sound17_Screens/s2_title_B.png").save(os.path.join(OUT, "fig5_title.png"))

# Figure 7: ring 1 vs ring 11 run
r1 = load("Visual12_Screens/C_ring1_B_on.png")
r11 = load("Visual12_Screens/C_ring11_B_on.png")
label(r1, "(a) 링 1", 60)
label(r11, "(b) 링 11", 60)
fig7 = Image.new("RGB", (1920, 1080 * 2 + 14), (255, 255, 255))
fig7.paste(r1, (0, 0)); fig7.paste(r11, (0, 1094))
fig7.save(os.path.join(OUT, "fig7_ring_growth.png"))

# Figure 6: charts (runs per ring, build fps)
CW, CH = 1200, 1060
c = Image.new("RGB", (CW, CH), (255, 255, 255))
d = ImageDraw.Draw(c)
ft = ImageFont.truetype(FB, 40); fl = ImageFont.truetype(FR, 30); fs = ImageFont.truetype(FR, 26)
A = [6, 7, 5, 6, 5, 5, 6, 4, 6, 5]
B = [6, 8, 6, 4, 6, 5, 6, 5, 5, 5]
d.text((20, 10), "(a) 링별 판 수", font=ft, fill=(0, 0, 0))
x0, y0, x1, y1 = 90, 80, 1170, 440
ymax = 9
def Y(v): return y1 - (y1 - y0) * v / ymax
d.rectangle((x0, Y(7), x1, Y(5)), fill=(222, 235, 222))
for v in range(0, ymax + 1, 2):
    d.line((x0, Y(v), x1, Y(v)), fill=(225, 225, 225), width=2)
    d.text((x0 - 15, Y(v)), str(v), font=fs, fill=(80, 80, 80), anchor="rm")
d.line((x0, y0, x0, y1), fill=(0, 0, 0), width=3); d.line((x0, y1, x1, y1), fill=(0, 0, 0), width=3)
gw = (x1 - x0) / 10
for i in range(10):
    gx = x0 + gw * i
    for k, (vals, col) in enumerate(((A, (60, 90, 160)), (B, (230, 140, 50)))):
        bx = gx + gw * 0.18 + k * gw * 0.32
        d.rectangle((bx, Y(vals[i]), bx + gw * 0.30, y1), fill=col)
    d.text((gx + gw / 2, y1 + 12), str(i + 1), font=fs, fill=(0, 0, 0), anchor="mt")
d.text(((x0 + x1) / 2, y1 + 48), "링", font=fs, fill=(0, 0, 0), anchor="mt")
d.rectangle((760, 92, 790, 118), fill=(60, 90, 160)); d.text((800, 105), "완주 A", font=fs, fill=(0, 0, 0), anchor="lm")
d.rectangle((920, 92, 950, 118), fill=(230, 140, 50)); d.text((960, 105), "완주 B", font=fs, fill=(0, 0, 0), anchor="lm")
d.rectangle((1060, 92, 1090, 118), fill=(222, 235, 222), outline=(150, 180, 150)); d.text((1100, 105), "목표", font=fs, fill=(0, 0, 0), anchor="lm")

oy = 545
d.text((20, oy), "(b) 빌드 성능 (fps, 굵은 선 = 목표)", font=ft, fill=(0, 0, 0))
rows = [("먼지 8,000개 평균", 142, 145, 60), ("링 11 봇 판 평균", 118, 123, 60),
        ("최악 장면 99퍼센타일", 66.8, 73.5, 50), ("링 11 봇 판 99퍼센타일", 87, 89, 50)]
lx, rx = 400, 1150
vmax = 160
def X(v): return lx + (rx - lx) * v / vmax
for v in range(0, vmax + 1, 40):
    d.line((X(v), oy + 70, X(v), oy + 70 + 4 * 100), fill=(225, 225, 225), width=2)
    d.text((X(v), oy + 70 + 4 * 100 + 8), str(v), font=fs, fill=(80, 80, 80), anchor="mt")
for i, (name, lo, hi, tgt) in enumerate(rows):
    cy = oy + 70 + 100 * i + 50
    d.text((lx - 15, cy), name, font=fl, fill=(0, 0, 0), anchor="rm")
    d.rectangle((X(0), cy - 24, X(lo), cy + 24), fill=(60, 90, 160))
    d.rectangle((X(lo), cy - 24, X(hi), cy + 24), fill=(140, 165, 215))
    d.line((X(tgt), cy - 38, X(tgt), cy + 38), fill=(200, 30, 30), width=7)
    txt = ("%g~%g" % (lo, hi))
    d.text((X(hi) + 10, cy), txt, font=fs, fill=(0, 0, 0), anchor="lm")
c.save(os.path.join(OUT, "fig6_charts.png"))

# keep embedded images small: Hangul's PDF export dropped pictures once the total got large
for name in ("fig1_screens.png", "fig2_loop.png", "fig3_abilities_ending.png", "fig4_gallery.png", "fig5_title.png", "fig6_charts.png", "fig7_ring_growth.png"):
    p = os.path.join(OUT, name)
    im = Image.open(p)
    if im.width > 1200:
        im = im.resize((1200, round(im.height * 1200 / im.width)), Image.LANCZOS)
        im.save(p)
    print(name, im.size, os.path.getsize(p))
