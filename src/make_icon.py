# -*- coding: utf-8 -*-
"""
生成 ChatGPT Proxy Launcher 图标：
- 背景：深色圆角方块 + 细网格（呼应程序深色科技风）
- 主体：ChatGPT/OpenAI 六瓣花结（3 个旋转 60 度的椭圆环交织）
- 右上角：青色 VPN 徽章
输出多尺寸 ICO（16/24/32/48/64/128/256）与预览 PNG。
"""
from PIL import Image, ImageDraw, ImageChops, ImageFont
import math, os

S = 512                      # 高分辨率绘制，再缩小到各尺寸
CX = CY = S // 2
OUT = os.path.dirname(os.path.abspath(__file__))

# ---------- 配色（与界面 Theme 一致）----------
BG_TOP    = (18, 30, 48, 255)
BG_BOTTOM = (8, 14, 24, 255)
GRID      = (26, 44, 66, 255)
KNOT      = (232, 250, 247, 255)   # 花结主色：近白青
KNOT_ALT  = (120, 235, 215, 255)   # 交织高光
BADGE_BG  = (0, 190, 158, 255)
BADGE_BD  = (120, 255, 226, 255)
TEXT      = (255, 255, 255, 255)


def rr(d, box, radius, fill=None, outline=None, width=1):
    d.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def build():
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

    # 背景：垂直渐变圆角方块
    grad = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    for y in range(S):
        t = y / float(S)
        c = tuple(int(BG_TOP[i] * (1 - t) + BG_BOTTOM[i] * t) for i in range(4))
        gd.line([(0, y), (S, y)], fill=c)
    mask = Image.new("L", (S, S), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle([8, 8, S - 8, S - 8], radius=96, fill=255)
    img.paste(grad, (0, 0), mask)

    # 细网格
    grid = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grid)
    step = 46
    for x in range(0, S, step):
        gd.line([(x, 0), (x, S)], fill=GRID, width=1)
    for y in range(0, S, step):
        gd.line([(0, y), (S, y)], fill=GRID, width=1)
    img = Image.alpha_composite(img, Image.composite(
        grid, Image.new("RGBA", (S, S), (0, 0, 0, 0)), mask))

    # ---------- OpenAI 六瓣花结：3 个旋转 60° 的椭圆环 ----------
    # 每个环 = 外椭圆 - 内椭圆，绕中心旋转 0/60/120 度后叠加
    A, B = 132, 74          # 长/短半轴
    W = 34                  # 环带宽度
    for idx, ang in enumerate((0, 60, 120)):
        layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        ld = ImageDraw.Draw(layer)
        color = KNOT if idx % 2 == 0 else KNOT_ALT
        ld.ellipse([CX - A, CY - B, CX + A, CY + B], fill=color)
        # 挖空内部：用 alpha 相减
        inner = Image.new("L", (S, S), 0)
        idd = ImageDraw.Draw(inner)
        idd.ellipse([CX - A + W, CY - B + W, CX + A - W, CY + B - W], fill=255)
        alpha = ImageChops.subtract(layer.getchannel("A"), inner)
        layer.putalpha(alpha)
        layer = layer.rotate(ang, resample=Image.BICUBIC, center=(CX, CY))
        img = Image.alpha_composite(img, layer)

    # 中心小六边形，压住交叉缝隙
    d = ImageDraw.Draw(img)
    r = 24
    pts = [(CX + r * math.cos(math.radians(60 * i - 30)),
            CY + r * math.sin(math.radians(60 * i - 30))) for i in range(6)]
    d.polygon(pts, fill=KNOT)

    # ---------- 右上角 VPN 徽章 ----------
    bx0, by0, bx1, by1 = 318, 30, 486, 108
    rr(d, (bx0, by0, bx1, by1), 26, fill=BADGE_BG, outline=BADGE_BD, width=3)
    # 字体：Windows 自带，粗体保证小尺寸可读
    font_path = None
    for p in (r"C:\Windows\Fonts\segoeuib.ttf", r"C:\Windows\Fonts\arialbd.ttf"):
        if os.path.exists(p):
            font_path = p
            break
    font = ImageFont.truetype(font_path, 46) if font_path else ImageFont.load_default()
    txt = "VPN"
    bb = d.textbbox((0, 0), txt, font=font)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    d.text((CX - CX + (bx0 + bx1) / 2 - tw / 2 - bb[0],
            (by0 + by1) / 2 - th / 2 - bb[1]), txt, font=font, fill=TEXT)

    # ---------- 输出 ----------
    png = os.path.join(OUT, "icon-preview.png")
    img.save(png)

    ico = os.path.join(OUT, "app.ico")
    img.save(ico, format="ICO", sizes=[(16, 16), (24, 24), (32, 32),
                                       (48, 48), (64, 64), (128, 128), (256, 256)])
    print("PNG:", png)
    print("ICO:", ico, os.path.getsize(ico), "bytes")


if __name__ == "__main__":
    build()
