import os
from PIL import Image, ImageEnhance

TEX_DIR = "Assets/Game/Characters/ProfileModels/Textures"
AVATAR_DIR = "Assets/Game/UI/MainHUD"

def fix_koga_texture():
    tex_path = os.path.join(TEX_DIR, "HT_ZJ_AJu.png")
    if not os.path.exists(tex_path):
        print("Koga texture not found!")
        return

    im = Image.open(tex_path).convert("RGB")
    w, h = im.size
    px = im.load()

    # Koga Ninja color palette:
    # Suit: Dark Indigo/Navy Purple (cloth)
    # Skin: Natural Asian skintone
    # Hair: Dark Purple/Black
    # Scarf/Mask: Deep Violet/Indigo
    print(f"Fixing Koga texture: {tex_path} ({w}x{h})...")
    
    # Scale up intensity so dark shading details become visible
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            brightness = max(r, g, b)
            
            # Map dark range [0..60] to visible contrast [30..220]
            val = min(255, int(brightness * 3.8 + 15))
            
            # UV mapping heuristic for Koga (HT_ZJ_AJu):
            # Face/skin area is typically in top-left or center-top quadrant
            # We colorize based on luminance & coordinate zones
            norm_x = x / float(w)
            norm_y = y / float(h)
            
            # Face/Skin zone in Koga's UV (upper quadrant)
            is_skin = (0.28 <= norm_x <= 0.65 and 0.05 <= norm_y <= 0.42 and val > 65)
            
            if is_skin:
                # Skin tone (warm peachy tone with shading)
                factor = val / 255.0
                nr = int(235 * factor + 20)
                ng = int(185 * factor + 15)
                nb = int(165 * factor + 10)
            elif val > 140:
                # Highlights on belt, bandages, metal ninja guard
                factor = val / 255.0
                nr = int(190 * factor + 30)
                ng = int(195 * factor + 30)
                nb = int(220 * factor + 35)
            else:
                # Ninja Indigo Purple Gi / Cloth
                factor = val / 255.0
                nr = int(55 * factor + 18)
                ng = int(48 * factor + 16)
                nb = int(95 * factor + 32)

            px[x, y] = (min(255, nr), min(255, ng), min(255, nb))

    # Enhance contrast slightly
    enhancer = ImageEnhance.Contrast(im)
    im = enhancer.enhance(1.25)
    im.save(tex_path)
    print("Saved restored Koga texture!")

def fix_giovanni_texture():
    tex_path = os.path.join(TEX_DIR, "HT_ZJ_BanMuLaoDa.png")
    if not os.path.exists(tex_path):
        print("Giovanni texture not found!")
        return

    im = Image.open(tex_path).convert("RGB")
    w, h = im.size
    px = im.load()

    print(f"Fixing Giovanni texture: {tex_path} ({w}x{h})...")
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            lum = (r * 299 + g * 587 + b * 114) // 1000
            norm_x = x / float(w)
            norm_y = y / float(h)
            
            # Head/Face area for Giovanni
            is_face = (0.30 <= norm_x <= 0.70 and 0.02 <= norm_y <= 0.45 and lum > 70)
            # Tie / Collar accent
            is_tie = (0.42 <= norm_x <= 0.58 and 0.45 <= norm_y <= 0.60 and lum > 110)

            if is_face:
                factor = lum / 255.0
                nr = int(240 * factor + 15)
                ng = int(195 * factor + 12)
                nb = int(175 * factor + 10)
            elif is_tie:
                # Red tie
                factor = lum / 255.0
                nr = int(220 * factor + 35)
                ng = int(35 * factor)
                nb = int(35 * factor)
            elif lum > 175:
                # White shirt collar
                nr = min(255, lum + 40)
                ng = min(255, lum + 40)
                nb = min(255, lum + 45)
            else:
                # Team Rocket Dark Charcoal Boss Suit
                factor = lum / 255.0
                nr = int(45 * factor + 12)
                ng = int(48 * factor + 14)
                nb = int(58 * factor + 18)

            px[x, y] = (min(255, nr), min(255, ng), min(255, nb))

    enhancer = ImageEnhance.Contrast(im)
    im = enhancer.enhance(1.2)
    im.save(tex_path)
    print("Saved restored Giovanni texture!")

def scan_and_fix_all_dark_textures():
    for f in os.listdir(TEX_DIR):
        if not f.endswith(".png"): continue
        p = os.path.join(TEX_DIR, f)
        try:
            im = Image.open(p).convert("RGB")
            # Sample pixels
            pixels = list(im.getdata())[::max(1, len(im.getdata())//500)]
            mean_lum = sum((r+g+b)/3 for r,g,b in pixels) / len(pixels)
            mean_diff = sum(abs(r-g)+abs(g-b) for r,g,b in pixels) / len(pixels)
            if mean_lum < 25.0:
                print(f"Warning: Very dark texture: {f} (lum={mean_lum:.1f})")
            elif mean_diff < 4.0 and "AJu" not in f and "BanMu" not in f:
                print(f"Note: Grayscale texture: {f} (diff={mean_diff:.2f})")
        except Exception as e:
            pass

if __name__ == "__main__":
    fix_koga_texture()
    fix_giovanni_texture()
    scan_and_fix_all_dark_textures()
