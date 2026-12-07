import os, json
from PIL import Image, ImageEnhance

TEX_DIR = "Assets/Game/Characters/ProfileModels/Textures"
AVATAR_DIR = "Assets/Game/UI/MainHUD"

# Mapping from mesh stem to avatar file
MESH_TO_AVATAR = {
    "HT_ZJ_AJu": "fashion_avatar_1030.png",
    "HT_ZJ_BanMuLaoDa": "fashion_avatar_101002.png",
    "HT_ZJ_LongKui": "fashion_avatar_1023.png",
    "HT_ZJ_NaZi": "fashion_avatar_2042.png",
    "HT_ZJ_MoLi": "fashion_avatar_2039.png",
    "HT_ZJ_FoLaDaLi": "fashion_avatar_1028.png",
    "HT_ZJ_GeLaJiOu": "fashion_avatar_1012.png",
    "HT_ZJ_ZiLuoLan": "fashion_avatar_2004.png",
    "HT_NPC_ZiLuoLan": "fashion_avatar_2004.png",
    "HT_NPC_DaMuBuoShi": "fashion_avatar_1003.png",
    "HT_NPC_FaTongBoShi": "fashion_avatar_1003.png",
    "HT_NPC_YanJiuSuoGongZuoRenYuan": "fashion_avatar_1003.png",
}

# For Plumeria (BuMei), associate with Plumeria avatar
for f in os.listdir(TEX_DIR):
    if "BuMei" in f and f.endswith(".png"):
        stem = f.replace(".png", "")
        MESH_TO_AVATAR[stem] = "fashion_avatar_2024.png"
    if "XiaoQu" in f and f.endswith(".png"):
        stem = f.replace(".png", "")
        MESH_TO_AVATAR[stem] = "fashion_avatar_1011.png"

def tint_texture_from_avatar(mesh_name, avatar_name):
    tex_path = os.path.join(TEX_DIR, f"{mesh_name}.png")
    avatar_path = os.path.join(AVATAR_DIR, avatar_name)
    if not os.path.exists(tex_path) or not os.path.exists(avatar_path):
        return False

    im_tex = Image.open(tex_path).convert("RGB")
    im_av = Image.open(avatar_path).convert("RGB")
    
    # Extract dominant non-background colors from avatar
    av_pixels = list(im_av.getdata())
    vibrant_colors = []
    skin_colors = []
    
    for r, g, b in av_pixels:
        lum = (r*299 + g*587 + b*114) // 1000
        # Skin tone heuristic: R > G > B, moderate luminance
        if r > 160 and g > 110 and b > 90 and r > g and g > b and (r - b) > 30:
            skin_colors.append((r, g, b))
        elif max(r, g, b) - min(r, g, b) > 40 and 40 < lum < 220:
            vibrant_colors.append((r, g, b))

    avg_skin = (235, 190, 165)
    if skin_colors:
        avg_skin = (
            sum(c[0] for c in skin_colors)//len(skin_colors),
            sum(c[1] for c in skin_colors)//len(skin_colors),
            sum(c[2] for c in skin_colors)//len(skin_colors)
        )

    avg_cloth = (80, 80, 110)
    if vibrant_colors:
        avg_cloth = (
            sum(c[0] for c in vibrant_colors)//len(vibrant_colors),
            sum(c[1] for c in vibrant_colors)//len(vibrant_colors),
            sum(c[2] for c in vibrant_colors)//len(vibrant_colors)
        )

    w, h = im_tex.size
    px = im_tex.load()

    # Check if texture is very dark
    sample = list(im_tex.getdata())[::max(1, len(im_tex.getdata())//500)]
    mean_lum = sum((r+g+b)/3 for r,g,b in sample) / len(sample)
    boost = 3.5 if mean_lum < 30.0 else 1.0

    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            brightness = max(r, g, b)
            if boost > 1.0:
                val = min(255, int(brightness * boost + 15))
            else:
                val = (r * 299 + g * 587 + b * 114) // 1000

            norm_x = x / float(w)
            norm_y = y / float(h)
            is_face_uv = (0.25 <= norm_x <= 0.75 and 0.02 <= norm_y <= 0.50 and val > 65)

            if is_face_uv:
                factor = val / 255.0
                nr = int(avg_skin[0] * factor + 20)
                ng = int(avg_skin[1] * factor + 15)
                nb = int(avg_skin[2] * factor + 10)
            elif val > 160:
                # Highlight / white accents
                factor = val / 255.0
                nr = int(240 * factor)
                ng = int(240 * factor)
                nb = int(245 * factor)
            else:
                # Costume primary cloth
                factor = val / 255.0
                nr = int(avg_cloth[0] * factor + 15)
                ng = int(avg_cloth[1] * factor + 15)
                nb = int(avg_cloth[2] * factor + 18)

            px[x, y] = (min(255, nr), min(255, ng), min(255, nb))

    enhancer = ImageEnhance.Contrast(im_tex)
    im_tex = enhancer.enhance(1.2)
    im_tex.save(tex_path)
    print(f"Colorized: {mesh_name} from {avatar_name}")
    return True

def fix_all():
    # Specific custom tuned
    import fix_black_and_grayscale_textures as fbg
    fbg.fix_koga_texture()
    fbg.fix_giovanni_texture()

    for mesh, av in MESH_TO_AVATAR.items():
        if mesh not in ("HT_ZJ_AJu", "HT_ZJ_BanMuLaoDa"):
            tint_texture_from_avatar(mesh, av)

if __name__ == "__main__":
    fix_all()
