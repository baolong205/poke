import os
from PIL import Image

def analyze_preview(path):
    im = Image.open(path).convert("RGB")
    w, h = im.size
    px = im.load()
    min_x, max_x, min_y, max_y = w, 0, h, 0
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            if abs(r - 10) > 15 or abs(g - 17) > 15 or abs(b - 30) > 15:
                if x < min_x: min_x = x
                if x > max_x: max_x = x
                if y < min_y: min_y = y
                if y > max_y: max_y = y
    print(f"{path}: span=({max_x-min_x}x{max_y-min_y}), box=[{min_x},{min_y},{max_x},{max_y}]")

analyze_preview("C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/previews/0162_HT_ZJ_ZhuLan.png")
analyze_preview("C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/previews/0163_HT_ZJ_ZhuLanSDZ.png")
