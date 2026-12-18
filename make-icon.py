#!/usr/bin/env python3
"""Keyboard Mouse Locker のアプリアイコン(app.ico)を生成する。

設定画面のアクセント色(#0A84FF)の角丸四角に、白い南京錠。
1024px で描いて各サイズへ縮小するので、16px でも潰れにくい。
"""
from PIL import Image, ImageDraw

S = 1024
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

# --- 背景: 青の縦グラデーションを角丸で切り抜く ---
top = (10, 132, 255)      # #0A84FF
bottom = (0, 92, 210)     # 少し濃い青
gradient = Image.new("RGB", (1, S))
for y in range(S):
    t = y / (S - 1)
    gradient.putpixel((0, y), tuple(
        round(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))
gradient = gradient.resize((S, S))

mask = Image.new("L", (S, S), 0)
md = ImageDraw.Draw(mask)
md.rounded_rectangle([48, 48, S - 48, S - 48], radius=210, fill=255)
img.paste(gradient, (0, 0), mask)

d = ImageDraw.Draw(img)
white = (255, 255, 255, 255)
keyhole_blue = (0, 105, 225, 255)

# --- 錠前のツル(閉じた状態) ---
# 中心 x=512、ツルの外側は x 322..702、頂点 y=238、線の太さ 92。
# 下端は本体の中へ入れてつながって見せる。
d.arc([322, 238, 702, 618], start=180, end=360, fill=white, width=92)
# ツルの直線部分(本体へ差し込む)
d.rectangle([322, 420, 414, 540], fill=white)
d.rectangle([610, 420, 702, 540], fill=white)

# --- 錠前の本体 ---
d.rounded_rectangle([262, 478, 762, 838], radius=64, fill=white)

# --- 鍵穴 ---
d.ellipse([452, 568, 572, 688], fill=keyhole_blue)
d.polygon([(478, 640), (546, 640), (562, 752), (462, 752)], fill=keyhole_blue)

# --- ICO(複数サイズ)とプレビューPNGを保存 ---
sizes = [(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (24, 24), (16, 16)]
img.save("app.ico", format="ICO", sizes=sizes)
img.resize((256, 256), Image.LANCZOS).save("app-icon-preview.png")
print("app.ico と app-icon-preview.png を生成しました")
