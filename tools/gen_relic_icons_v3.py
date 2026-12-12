# -*- coding: utf-8 -*-
"""重画 5 张遗物图标 v3 —— 向奶龙药水的"质感"靠拢。

v2  Feedback (2026-12-12 用户):
  1. 大小罐头: 小瓶圆柱体+一小块桃; 大瓶圆胖罐体+黄桃塞满无缝隙; 都要立体/渐变而非平涂
  2. 养龙: 猫脸+碗是错误图形, 不该保留 → 改画真正的奶龙(黄色胖身/浅肚皮/绿大眼)
  3. 东尼之霸: 红碗+几块灰石, 碗前沿遮挡石头, 去掉"15"
  4. 蛇花: 把原版蛇花立绘暴力像素化, 256x256

质感手法(照 gen_nailong_potion_icon.py):
  - 按到中心的距离/位置分多层色阶(暗→中→亮), 不是大块平涂
  - 左上高光弧 + 底部/右下阴影
  - 描边用暗色, 亮部集中在左上光源侧
"""
from PIL import Image
import hashlib
import math
import os
import re

ROOT = r"C:/Users/Peter_Tan/RiderProjects/yyl_sts2_mod/yyl_sts2_mod/yyl_sts2_mod/images/relics"
RES = "res://yyl_sts2_mod/images/relics/"
TPL = os.path.join(ROOT, "bronze_mirror.png.import")
SRC_SNAKE = r"C:/Users/Peter_Tan/RiderProjects/yyl_sts2_mod/yyl_sts2_mod/yyl_sts2_mod/images/pets/snake_flower_miss.png"

N = 40
OUT = (30, 26, 20, 255)
GLINT = (255, 253, 236, 255)

# 玻璃/金属(罐头)
GLASS_1 = (238, 250, 250, 255)   # 最亮(左上高光)
GLASS_2 = (188, 222, 228, 255)
GLASS_3 = (128, 172, 182, 255)
GLASS_4 = (78, 118, 130, 255)    # 暗边
LID_1 = (252, 232, 156, 255)
LID_2 = (216, 178, 88, 255)
LID_3 = (156, 116, 44, 255)
# 黄桃(立体: 亮黄→中黄→暗橙→暗边)
PEACH_1 = (255, 238, 152, 255)
PEACH_2 = (255, 202, 64, 255)
PEACH_3 = (226, 148, 24, 255)
PEACH_4 = (166, 96, 12, 255)
SYRUP_1 = (252, 224, 132, 255)
SYRUP_2 = (228, 186, 72, 255)
# 奶龙(黄色胖身)
DRAGON_1 = (255, 236, 148, 255)  # 亮
DRAGON_2 = (255, 208, 72, 255)   # 中
DRAGON_3 = (216, 158, 32, 255)   # 暗
DRAGON_4 = (158, 108, 20, 255)   # 暗边
BELLY_1 = (255, 248, 212, 255)
BELLY_2 = (250, 224, 164, 255)
EYE_W = (246, 252, 244, 255)
EYE_G = (72, 176, 96, 255)
EYE_D = (28, 72, 44, 255)
# 碗与石头
BOWL_1 = (244, 108, 84, 255)
BOWL_2 = (204, 62, 48, 255)
BOWL_3 = (152, 36, 30, 255)
BOWL_4 = (96, 22, 20, 255)
STONE_1 = (184, 186, 184, 255)
STONE_2 = (144, 148, 148, 255)
STONE_3 = (104, 108, 110, 255)
STONE_4 = (68, 72, 74, 255)


def blank():
    return [[None] * N for _ in range(N)]


def put(g, x, y, c):
    if 0 <= x < N and 0 <= y < N:
        g[y][x] = c


def shade(g, x, y, base, top_left=True):
    """按网格位置给一个明暗系数(左上亮/右下暗), 从色阶列表取色。"""
    t = (x + y) / (2 * (N - 1))  # 0 左上 → 1 右下
    if not top_left: t = 1 - t
    idx = min(len(base) - 1, int(t * len(base)))
    put(g, x, y, base[idx])


def mix_white(c, t):
    """把颜色 c 向白色混合 t (0..1), 模拟半透明白色高光覆盖。"""
    r, g, b, a = c
    return (int(r + (255 - r) * t),
            int(g + (255 - g) * t),
            int(b + (255 - b) * t), a)


def gloss_streak(g, points, half_width, peak, skip_colors=()):
    """沿给定点序列画半透明白色渐变高光, 横穿内容物模拟玻璃反光。
    points: [(x,y),...] 折线; half_width: 亮带半宽(像素); peak: 中心不透明度。
    亮带按到中线的距离做梯度(中心最亮→边缘透明), 两端也渐隐。"""
    path = []
    for i in range(len(points) - 1):
        x0, y0 = points[i]; x1, y1 = points[i + 1]
        steps = int(max(abs(x1 - x0), abs(y1 - y0)) * 3) + 1
        for s in range(steps):
            t = s / steps
            path.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
    path.append(points[-1])
    total = len(path)
    for i, (cx, cy) in enumerate(path):
        # 两端渐隐
        end_fade = math.sin(math.pi * (i / max(1, total - 1))) ** 0.6
        if end_fade <= 0: continue
        for dy in range(-half_width, half_width + 1):
            for dx in range(-half_width, half_width + 1):
                d = math.hypot(dx, dy)
                if d > half_width: continue
                x, y = int(round(cx + dx)), int(round(cy + dy))
                if not (0 <= x < N and 0 <= y < N) or g[y][x] is None: continue
                if g[y][x] in skip_colors: continue
                # 横向梯度 + 端点渐隐
                t = peak * end_fade * (1 - d / (half_width + 0.6))
                g[y][x] = mix_white(g[y][x], t)


def cylinder(g, left, right, top, bottom, palette, edge=OUT):
    """圆柱体: 横向按距边缘分层(亮边→中→暗边), 纵向底部加深。"""
    w = right - left
    for y in range(top, bottom + 1):
        for x in range(left, right + 1):
            # 横向距离中心的归一化(0中心 → 1边缘)
            u = abs(x - (left + right) / 2) / (w / 2)
            # 圆柱受光: 左侧偏亮, 右侧偏暗
            if x <= left + 1: c = edge
            elif x >= right - 1: c = palette[3]
            elif u > 0.72: c = palette[2]
            elif u > 0.42: c = palette[1]
            else: c = palette[0]
            # 底部加深
            if y >= bottom - 1 and x > left + 1 and x < right - 1:
                c = palette[min(3, palette.index(c) + 1)] if c in palette else c
            put(g, x, y, c)
    # 上下描边
    for x in range(left, right + 1):
        put(g, x, top - 1, edge); put(g, x, bottom + 1, edge)


def peach_chunk(g, cx, cy, r, filled=False):
    """一颗黄桃: 同心色阶 亮黄→中黄→暗橙→暗边 + 左上高光点。"""
    for y in range(cy - r - 1, cy + r + 2):
        for x in range(cx - r - 1, cx + r + 2):
            d = math.hypot(x - cx, y - cy)
            if d <= r + 0.6:
                if d > r: c = PEACH_4
                elif d > r - 0.9: c = PEACH_3
                elif d > r - 2.0: c = PEACH_2
                else: c = PEACH_1
                # 右下阴影
                if x > cx + r * 0.4 and y > cy and c in (PEACH_1, PEACH_2):
                    c = PEACH_3
                put(g, x, y, c)
    put(g, cx - 1, cy - 1, GLINT)
    if r >= 3: put(g, cx - 2, cy - 1, GLINT)


def peach_can_small():
    """小瓶: 细高圆柱玻璃罐, 糖水 + 一小块黄桃, 金属盖, 玻璃高光弧。"""
    g = blank()
    L, R, T, B = 13, 27, 11, 36
    # 玻璃罐身(圆柱)
    cylinder(g, L, R, T + 3, B, [GLASS_1, GLASS_2, GLASS_3, GLASS_4])
    # 糖水(下半, 横向色阶)
    for y in range(T + 12, B):
        for x in range(L + 2, R - 1):
            u = abs(x - (L + R) / 2) / ((R - L) / 2)
            c = SYRUP_1 if u < 0.45 else SYRUP_2
            if y >= B - 2: c = PEACH_3
            put(g, x, y, c)
    # 一小块黄桃(居中偏下)
    peach_chunk(g, 20, 29, 3)
    # 盖
    for y in range(T, T + 3):
        for x in range(L - 1, R + 2):
            put(g, x, y, OUT if (x in (L - 1, R + 2) or y == T) else (LID_1 if y == T + 1 else LID_2))
    for x in range(L + 1, R): put(g, x, T + 1, LID_1)
    # 玻璃高光竖弧(左上)
    for y in range(T + 5, B - 2):
        put(g, L + 2, y, GLINT)
        if y < T + 12: put(g, L + 3, y, GLASS_1)
    return g


def peach_can_big():
    """大瓶: 圆胖罐体(近球), 黄桃塞满无缝隙, 玻璃高光。"""
    g = blank()
    CX, CY = 19.5, 24.0
    RX, RY = 13.5, 14.5
    # 圆胖罐身(按椭圆距离分层, 左上亮右下暗)
    for y in range(N):
        for x in range(N):
            u = ((x - CX) / RX) ** 2 + ((y - CY) / RY) ** 2
            if u <= 1.0:
                light = (x - CX) * -0.35 + (y - CY) * -0.45  # 左上亮
                if u > 0.93: c = OUT
                elif u > 0.82: c = GLASS_4
                elif u > 0.70: c = GLASS_3
                elif light > 2.5: c = GLASS_1
                elif light > -1: c = GLASS_2
                else: c = GLASS_3
                put(g, x, y, c)
    # 内部黄桃塞满(密铺圆块), 但必须留出玻璃瓶身边缘 —— 桃块中心限制在椭圆 0.62 内,
    #   半径 3, 使最外缘桃块(中心距 0.62 + 半径3/13.5≈0.22 → 0.84)仍不碰到瓶壁(0.82 起)。
    centers = [(15, 18), (21, 17), (25, 21), (14, 24), (19, 24), (25, 26),
               (16, 29), (22, 30), (19, 33)]
    for cx, cy in centers:
        if ((cx - CX) / RX) ** 2 + ((cy - CY) / RY) ** 2 < 0.50:
            peach_chunk(g, cx, cy, 3)
    # 缝隙填糖水(只在内部, u<0.55; 0.55~0.70 留玻璃, 确保瓶壁包住黄桃)
    for y in range(N):
        for x in range(N):
            if g[y][x] is None: continue
            if g[y][x] in (GLASS_1, GLASS_2, GLASS_3, GLASS_4):
                u = ((x - CX) / RX) ** 2 + ((y - CY) / RY) ** 2
                if u < 0.55:
                    put(g, x, y, SYRUP_2 if (x + y) % 3 else SYRUP_1)
    # 盖(圆罐顶部)
    for y in range(7, 11):
        for x in range(11, 29):
            put(g, x, y, OUT if y == 7 else (LID_1 if x < 20 else LID_2))
    # ★玻璃半透明高光(2026-12-12 用户定调): 两道白色渐变亮带横穿内容物, 模拟真实玻璃反光。
    #   跳过描边/盖子颜色, 只覆盖瓶内(黄桃+糖水+玻璃), 让桃看起来在玻璃后面。
    glass_skip = (OUT, LID_1, LID_2, LID_3)
    # ★2026-12-12 用户定调: 高光移到靠近左下角 (而不是贯穿中部)。
    gloss_streak(g, [(11, 26), (14, 30), (17, 34)], half_width=2, peak=0.72, skip_colors=glass_skip)
    gloss_streak(g, [(24, 27), (25, 31), (24, 34)], half_width=1, peak=0.42, skip_colors=glass_skip)
    # 左上玻璃高光弧(沿瓶壁)
    for (x, y) in [(10, 18), (9, 20), (9, 22), (10, 24), (11, 26), (12, 28)]:
        if g[y][x] is not None: put(g, x, y, GLINT)
    return g


def nailong_rearing():
    """养龙: 真正的奶龙 —— 黄色圆胖身 + 浅色大肚皮 + 绿大眼, 立体色阶。"""
    g = blank()
    CX, CY = 19.5, 21.0
    RX, RY = 12.5, 13.5
    # 蛋形胖身(上窄下宽): X 半径随 y 从顶部 0.78*RX 渐变到底部 1.05*RX, 按左上光源分层
    for y in range(N):
        t = (y - (CY - RY)) / (2 * RY)   # 0 顶 → 1 底
        t = max(0.0, min(1.0, t))
        rx_y = RX * (0.78 + 0.27 * t)     # 上窄下宽
        for x in range(N):
            u = ((x - CX) / rx_y) ** 2 + ((y - CY) / RY) ** 2
            if u <= 1.0:
                light = (x - CX) * -0.4 + (y - CY) * -0.5
                if u > 0.94: c = OUT
                elif u > 0.84: c = DRAGON_4
                elif u > 0.72: c = DRAGON_3
                elif light > 3.0: c = DRAGON_1
                elif light > -1.0: c = DRAGON_2
                else: c = DRAGON_3
                put(g, x, y, c)
    # 浅色大肚皮(下半椭圆)
    for y in range(23, 33):
        for x in range(12, 28):
            u = ((x - CX) / 7.5) ** 2 + ((y - 27.5) / 6.0) ** 2
            if u <= 1.0:
                c = BELLY_1 if (x < 19 and y < 29) else BELLY_2
                put(g, x, y, c)
    # 头上的大眼睛(两只, 白底绿瞳黑点+高光)
    for ex in (16, 23):
        for y in range(12, 18):
            for x in range(ex - 2, ex + 3):
                if (x - ex) ** 2 + ((y - 15) * 0.8) ** 2 <= 4:
                    put(g, x, y, EYE_W)
        for y in range(14, 17):
            for x in range(ex - 1, ex + 2):
                put(g, x, y, EYE_G)
        put(g, ex, 15, EYE_D)
        put(g, ex - 1, 13, GLINT)
    # 小嘴(一条弯线)
    for x in range(18, 22): put(g, x, 20, DRAGON_4)
    put(g, 17, 19, DRAGON_4); put(g, 22, 19, DRAGON_4)
    # ★不画四肢 —— 纯圆润蛋形即可 (2026-12-12 用户定调)
    return g


def dong_ni_zhi_ba():
    """东尼之霸: 红碗 + 灰色石头, 碗前沿遮挡石头下半, 立体色阶, 无数字。"""
    g = blank()
    CX, CY = 19.5, 26.0
    RX, RY = 14.5, 8.0
    # 先画石头(在碗后方, 会被碗前沿遮挡)
    stones = [(13, 19, 4), (20, 17, 5), (27, 20, 4), (17, 21, 3)]
    for cx, cy, r in stones:
        for y in range(cy - r - 1, cy + r + 2):
            for x in range(cx - r - 1, cx + r + 2):
                d = math.hypot(x - cx, y - cy)
                if d <= r + 0.5:
                    if d > r: c = STONE_4
                    elif d > r - 0.9: c = STONE_3
                    elif (x - cx) * -0.4 + (y - cy) * -0.5 > 0.5: c = STONE_1
                    else: c = STONE_2
                    put(g, x, y, c)
    # 碗(覆盖石头下半) —— 碗前沿 y=23 以下完全遮住石头
    for y in range(22, 36):
        for x in range(4, 36):
            u = ((x - CX) / RX) ** 2 + ((y - CY) / RY) ** 2
            if u <= 1.0 and y >= 22:
                light = (x - CX) * -0.3 + (y - 26) * -0.4
                if u > 0.93: c = BOWL_4
                elif u > 0.82: c = BOWL_3
                elif light > 2.0: c = BOWL_1
                elif light > -1.5: c = BOWL_2
                else: c = BOWL_3
                put(g, x, y, c)
    # 碗沿(亮红边 + 暗影)
    for x in range(5, 35):
        put(g, x, 22, BOWL_4)
        if 6 <= x <= 33: put(g, x, 23, BOWL_1)
    # 碗身高光弧
    for (x, y) in [(9, 26), (9, 27), (10, 29), (11, 31), (13, 33)]:
        put(g, x, y, BOWL_1)
    return g


def snake_pixelated():
    """蛇花遗物: 把原版蛇花立绘暴力像素化 —— 缩到 40x40 再 NEAREST 放大。"""
    src = Image.open(SRC_SNAKE).convert("RGBA")
    # 暴力降采样到 40x40 (LANCZOS 保留主体形状), 再 NEAREST 放大
    tiny = src.resize((N, N), Image.LANCZOS)
    # 强化色阶(量化到 4bit/channel), 让像素感更明确
    px = tiny.load()
    for y in range(N):
        for x in range(N):
            r, g, b, a = px[x, y]
            if a < 40:
                px[x, y] = (0, 0, 0, 0)
            else:
                q = lambda v: min(255, int(v / 32) * 32 + 16)
                px[x, y] = (q(r), q(g), q(b), 255)
    return tiny


ICONS = {
    'peach_can': peach_can_small,
    'nl_can2': peach_can_big,
    'nailong_rearing': nailong_rearing,
    'dong_ni_zhi_ba': dong_ni_zhi_ba,
    'snake_flower_miss': snake_pixelated,
}


def render(grid, size):
    # snake_pixelated 直接返回 40x40 Image; 其它返回 grid
    if isinstance(grid, Image.Image):
        return grid.resize((size, size), Image.NEAREST)
    base = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    px = base.load()
    for y in range(N):
        for x in range(N):
            if grid[y][x]: px[x, y] = grid[y][x]
    return base.resize((size, size), Image.NEAREST)


def write_import(src_file, import_path, uid):
    h = hashlib.md5(src_file.encode()).hexdigest()
    ctex = "res://.godot/imported/%s-%s.ctex" % (os.path.basename(src_file), h)
    t = open(TPL, encoding="utf-8").read()
    t = re.sub(r"uid://[a-z0-9]+", "uid://" + uid, t)
    t = re.sub(r'path="res://\.godot/imported/[^"]+"', 'path="%s"' % ctex, t)
    t = re.sub(r'source_file="[^"]+"', 'source_file="%s"' % src_file, t)
    t = re.sub(r'dest_files=\["[^"]+"\]', 'dest_files=["%s"]' % ctex, t)
    with open(import_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(t)


for name, fn in ICONS.items():
    grid = fn()
    small = render(grid, 94)
    big = render(grid, 256)
    outline = Image.new("RGBA", (94, 94), (255, 255, 255, 0))
    outline.putalpha(small.getchannel("A"))
    small.save(os.path.join(ROOT, name + ".png"))
    big.save(os.path.join(ROOT, "big", name + ".png"))
    outline.save(os.path.join(ROOT, "outline", name + "_outline.png"))
    uid = ("v3" + hashlib.md5(name.encode()).hexdigest()[:10])
    write_import(RES + name + ".png", os.path.join(ROOT, name + ".png.import"), uid + "s")
    write_import(RES + "big/" + name + ".png", os.path.join(ROOT, "big", name + ".png.import"), uid + "b")
    write_import(RES + "outline/" + name + "_outline.png", os.path.join(ROOT, "outline", name + "_outline.png.import"), uid + "o")
    print("已重画 v3", name, "bbox", small.getbbox())
