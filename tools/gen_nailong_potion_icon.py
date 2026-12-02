# -*- coding: utf-8 -*-
"""生成药水「奶龙药水」的三张图标 + Godot .import 文件。

像素画做法：先在 40x40 的网格上用有限色板逐格绘制（硬边、无抗锯齿），
再 NEAREST 放大到 77x79（原版药水图集格子尺寸）/ 大图 256x256；
轮廓图 = 小图 alpha 的纯白剪影。与 tools/gen_bronze_mirror_icon.py 同款流程。

造型：圆形瓶身 + 鲜黄色内容物 + 软木塞瓶口 + 玻璃高光，参考原版火焰药水的构图。
"""
from PIL import Image
import hashlib
import math
import os
import re

ROOT = r"C:/Users/Peter_Tan/RiderProjects/yyl_sts2_mod/yyl_sts2_mod/yyl_sts2_mod/images/potions"
RES = "res://yyl_sts2_mod/images/potions/"

# 有限色板：暗描边 / 玻璃 / 鲜黄药液 / 软木塞 / 高光
OUTLINE = (28, 24, 16, 255)
GLASS_DARK = (92, 78, 44, 255)
GLASS_EDGE = (198, 176, 104, 255)
LIQUID_DARK = (214, 152, 12, 255)
LIQUID = (255, 214, 24, 255)       # 鲜黄色内容物
LIQUID_LIGHT = (255, 240, 120, 255)
CORK_DARK = (96, 62, 30, 255)
CORK = (158, 108, 52, 255)
CORK_LIGHT = (198, 148, 88, 255)
GLINT = (255, 252, 224, 255)
SHADOW = (150, 96, 8, 255)

N = 40
CX, CY = 19.5, 24.0   # 圆心偏下，给瓶口留空间
BODY_R = 13.0         # 圆形瓶身半径


def build_grid():
    grid = [[None] * N for _ in range(N)]

    def put(x, y, color):
        if 0 <= x < N and 0 <= y < N:
            grid[y][x] = color

    # 圆形瓶身（同心层：描边→玻璃边→药液→亮部）
    for y in range(N):
        for x in range(N):
            d = math.hypot(x - CX, y - CY)
            if d > BODY_R + 1.5:
                continue
            if d > BODY_R:
                c = OUTLINE
            elif d > BODY_R - 1.2:
                c = GLASS_EDGE
            elif d > BODY_R - 2.2:
                c = GLASS_DARK
            elif y < 15:
                # 液面上方的空玻璃
                c = GLASS_EDGE if (x + y) % 5 == 0 else GLASS_DARK
            elif d > BODY_R - 4.0:
                c = LIQUID_DARK
            else:
                c = LIQUID
                # 药液里的明暗层次
                if y > 30 and (x + y) % 3 == 0:
                    c = SHADOW
                elif 17 < y < 27 and x < 18:
                    c = LIQUID_LIGHT
            put(x, y, c)

    # 液面线（一条亮黄横线）
    for x in range(9, 31):
        d = math.hypot(x - CX, 15.0 - CY)
        if d < BODY_R - 0.8:
            put(x, 15, LIQUID_LIGHT)

    # 瓶颈（瓶口下方的窄玻璃柱）
    for y in range(7, 13):
        for x in range(16, 24):
            put(x, y, GLASS_EDGE if x in (16, 23) else GLASS_DARK)

    # 软木塞
    for y in range(2, 8):
        for x in range(15, 25):
            put(x, y, OUTLINE)
    for y in range(3, 8):
        for x in range(16, 24):
            c = CORK
            if (x + y) % 3 == 0:
                c = CORK_DARK
            elif (x + y) % 4 == 0:
                c = CORK_LIGHT
            put(x, y, c)
    # 塞顶高光
    for x in range(17, 22):
        put(x, 3, CORK_LIGHT)

    # 瓶身左上玻璃高光弧
    for (x, y) in [(11, 18), (10, 19), (10, 21), (10, 23), (11, 25), (12, 27)]:
        if grid[y][x] is not None:
            put(x, y, GLINT)
    # 药液里的小气泡
    for (x, y) in [(22, 22), (24, 26), (20, 29), (25, 20)]:
        if grid[y][x] in (LIQUID, LIQUID_LIGHT):
            put(x, y, GLINT)

    return grid


def render(size):
    grid = build_grid()
    base = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    px = base.load()
    for y in range(N):
        for x in range(N):
            if grid[y][x]:
                px[x, y] = grid[y][x]
    return base.resize((size, size), Image.NEAREST)


def write_import(src_file, import_path, template_path, uid):
    h = hashlib.md5(src_file.encode()).hexdigest()
    base = os.path.basename(src_file)
    ctex = "res://.godot/imported/%s-%s.ctex" % (base, h)
    t = open(template_path, encoding="utf-8").read()
    t = re.sub(r"uid://[a-z0-9]+", "uid://" + uid, t)
    t = re.sub(r'path="res://\.godot/imported/[^"]+"', 'path="%s"' % ctex, t)
    t = re.sub(r'source_file="[^"]+"', 'source_file="%s"' % src_file, t)
    t = re.sub(r'dest_files=\["[^"]+"\]', 'dest_files=["%s"]' % ctex, t)
    with open(import_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(t)
    print("  import ->", import_path, "|", ctex)


small = render(77)
big = render(256)
outline = Image.new("RGBA", (77, 79), (255, 255, 255, 0))
# outline 用 77x79 画布，把 77x77 的 alpha 贴上去
alpha = small.getchannel("A")
o = Image.new("L", (77, 79), 0)
o.paste(alpha, (0, 1))
outline.putalpha(o)

small.save(os.path.join(ROOT, "nailong_potion.png"))
big.save(os.path.join(ROOT, "big", "nailong_potion.png"))
outline.save(os.path.join(ROOT, "outline", "nailong_potion_outline.png"))
print("已写出 3 张图标:", small.size, big.size, outline.size, "bbox", small.getbbox())

TPL = r"C:/Users/Peter_Tan/RiderProjects/yyl_sts2_mod/yyl_sts2_mod/yyl_sts2_mod/images/relics/bronze_mirror.png.import"
write_import(RES + "nailong_potion.png",
             os.path.join(ROOT, "nailong_potion.png.import"), TPL, "na1l0ngp0t10n")
write_import(RES + "outline/nailong_potion_outline.png",
             os.path.join(ROOT, "outline", "nailong_potion_outline.png.import"), TPL, "na1l0ngp0out")
write_import(RES + "big/nailong_potion.png",
             os.path.join(ROOT, "big", "nailong_potion.png.import"), TPL, "na1l0ngp0b1g")
