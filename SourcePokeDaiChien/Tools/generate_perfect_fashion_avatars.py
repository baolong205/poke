import json, os, glob
from PIL import Image, ImageEnhance

SRC_DIR = "C:/Users/Admin/Downloads/Pokedaichien"
MAIN_HUD_DIR = "D:/SourcesPokeMaster/Assets/Game/UI/MainHUD"
PROFILE_TEX_DIR = "D:/SourcesPokeMaster/Assets/Game/Characters/ProfileModels/Textures"

# 1. Load canonical fashion data
fashions = json.load(open(os.path.join(SRC_DIR, "fashion_data.json"), encoding="utf-8"))
resolved = json.load(open("D:/SourcesPokeMaster/Tools/MapExportData/profile_ui_resolved.json", encoding="utf-8"))

# Priority authentic mapping from resolved fashions
f_map = {}
for rf in resolved.get("fashions", []):
    stem = rf.get("headStem", "").lower()
    sp = rf.get("spriteKey")
    if stem and sp:
        f_map[stem] = sp
        # Also map without prefix
        f_map[stem.replace("ht_sz_", "ht_zj_")] = sp
        f_map[stem.replace("ht_sz_", "")] = sp

# Priority manual authentic 2D avatars matching Image 3 in user request
special_icons = {
    "HT_ZJ_ZhuLan": "fashion_avatar_2019",
    "HT_ZJ_ZhuLanSDZ": "fashion_avatar_2037",
    "HT_ZJ_Serena": "fashion_avatar_2021",
    "HT_ZJ_XiaoCiLang": "fashion_avatar_1022",
    "HT_ZJ_WuZang": "fashion_avatar_2031",
    "HT_ZJ_LongKui": "fashion_avatar_1023",
    "HT_ZJ_LiLiAi": "fashion_avatar_2022",
    "HT_ZJ_ChuanQiChiHong": "fashion_avatar_101001",
    "HT_ZJ_BanMuLaoDa": "fashion_avatar_101002",
    "HT_ZhenYing_BanMu_SK": "fashion_avatar_101002",
    "HT_ZhenYing_ChiHong_SK": "fashion_avatar_101001",
    "HT_ZJ_YouShuHuaLiDaSai": "fashion_avatar_1026",
    "HT_ZJ_XiaoYaoHuaLiDaSai": "fashion_avatar_2035",
    "HT_ZJ_QianLi": "fashion_avatar_1027",
    "HT_ZJ_YaSha": "fashion_avatar_2036",
    "HT_ZJ_ShuiLian": "fashion_avatar_2038",
    "HT_ZJ_FoLaDaLi": "fashion_avatar_1028",
    "HT_ZJ_MoLi": "fashion_avatar_2039",
    "HT_ZJ_MiKeLi": "fashion_avatar_1029",
    "HT_ZJ_LuShaMiNai": "fashion_avatar_2040",
    "HT_ZJ_LiJia": "fashion_avatar_2041",
    "HT_ZJ_NaZi": "fashion_avatar_2042",
    "HT_ZJ_AJu": "fashion_avatar_1030",
    "HT_NPC_XiaoMao": "fashion_avatar_1014",
    "HT_NPC_DaWu": "fashion_avatar_1009",
    "HT_NPC_KaLuNai": "fashion_avatar_2030",
    "HT_NPC_XiJiaNa": "fashion_avatar_2025",
    "HT_NPC_XiTeLong": "fashion_avatar_1007",
    "HT_NPC_XiaoXia": "fashion_avatar_2019",
    "HT_NPC_ChiRi": "fashion_avatar_1018",
    "HT_NPC_ChiYanSong": "fashion_avatar_1017",
    "HT_NPC_GouHuo": "fashion_avatar_2026",
    "HT_NPC_HuShiQiaoYi": "fashion_avatar_2007",
    "HT_NPC_JunSha": "fashion_avatar_2006",
    "HT_NPC_KeNa": "fashion_avatar_2027",
    "HT_NPC_MaLiPo": "fashion_avatar_2028",
    "HT_NPC_ShuiJianDuiShouLing": "fashion_avatar_1016",
    "HT_NPC_ShuiQuan": "fashion_avatar_2029",
    "HT_NPC_AKeLuoMa": "fashion_avatar_1019",
    "HT_NPC_Chao": "fashion_avatar_1015",
    "HT_NPC_Feng": "fashion_avatar_1013",
    "HT_ZJ_ZhuJueNan": "fashion_avatar_1003",
    "HT_ZJ_ZhuJueNv": "fashion_avatar_2001",
    "HT_ZJ_ShaoNian": "fashion_avatar_1003",
    "HT_ZJ_ShaoNv": "fashion_avatar_2001",
    "HT_ZJ_ZhengTai": "fashion_avatar_1003",
    "HT_ZJ_LuoLi": "fashion_avatar_2001",
}

# Template for unity sprite meta
META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMasterTextureLimit: 0
  doesMipmapHaveCorrectPhysicalSize: 1
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 512
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

import uuid

def ensure_sprite_meta(png_path):
    meta_path = png_path + ".meta"
    if not os.path.exists(meta_path):
        guid = uuid.uuid4().hex
        with open(meta_path, "w", encoding="utf-8") as f:
            f.write(META_TEMPLATE.replace("{guid}", guid))

def crop_head_bust_portrait(src_preview_path, dst_avatar_path):
    """Crops the top 50% (head & chest) of the character silhouette and frames it as a clean bust portrait."""
    if not os.path.exists(src_preview_path):
        return False

    im = Image.open(src_preview_path).convert("RGBA")
    w, h = im.size
    px = im.load()

    # Detect bounding box of character
    min_x, max_x, min_y, max_y = w, 0, h, 0
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if abs(r - 10) > 15 or abs(g - 17) > 15 or abs(b - 30) > 15:
                if x < min_x: min_x = x
                if x > max_x: max_x = x
                if y < min_y: min_y = y
                if y > max_y: max_y = y

    if max_x <= min_x or max_y <= min_y:
        # Fallback to center
        min_x, max_x = w // 4, 3 * w // 4
        min_y, max_y = h // 6, 4 * h // 6

    char_h = max_y - min_y
    char_w = max_x - min_x
    center_x = (min_x + max_x) // 2

    # Bust crop: from head top (min_y) down to ~45% of total height (chest/shoulders)
    bust_h = int(char_h * 0.48)
    bust_w = int(bust_h * 0.95)
    
    crop_x0 = max(0, center_x - bust_w // 2)
    crop_x1 = min(w, center_x + bust_w // 2)
    crop_y0 = max(0, min_y - int(bust_h * 0.08)) # small headroom above hair/hat
    crop_y1 = min(h, crop_y0 + bust_h)

    # Ensure square crop
    crop_w_actual = crop_x1 - crop_x0
    crop_h_actual = crop_y1 - crop_y0
    side = max(crop_w_actual, crop_h_actual)

    # Re-center side
    side_x0 = max(0, center_x - side // 2)
    side_x1 = min(w, side_x0 + side)
    side_y0 = max(0, crop_y0)
    side_y1 = min(h, side_y0 + side)

    cropped = im.crop((side_x0, side_y0, side_x1, side_y1))
    resized = cropped.resize((200, 200), Image.Resampling.LANCZOS)
    
    # Slight contrast enhance
    enhancer = ImageEnhance.Contrast(resized.convert("RGB"))
    final_im = enhancer.enhance(1.15)
    final_im.save(dst_avatar_path)
    ensure_sprite_meta(dst_avatar_path)
    return True

# Map all 172 fashions to guaranteed high-quality portrait avatars
resolved_costume_entries = []

for item in fashions:
    mesh = item["mesh"]
    name_en = item["name_en"]
    name_vn = item["name_vn"]
    tier = item.get("tier_name", "Ordinary Suits")
    
    # Determine category
    tier_l = tier.lower()
    if "event" in tier_l: category = "Event Suits"
    elif "crossover" in tier_l: category = "Special Suits"
    elif "special" in tier_l: category = "Special Suits"
    elif "master" in tier_l: category = "Master Suit"
    elif "gym" in tier_l or "owner" in tier_l: category = "Gym Leader Suit"
    elif "default" in tier_l or "starter" in tier_l: category = "Default Suit"
    else: category = "Ordinary Suit"

    # 1. Check special priority icon
    icon_key = special_icons.get(mesh)
    
    # 2. Check f_map from authentic mobile client config
    if not icon_key:
        m_lower = mesh.lower()
        if m_lower in f_map:
            icon_key = f_map[m_lower]
        elif m_lower.replace("ht_zj_", "ht_sz_") in f_map:
            icon_key = f_map[m_lower.replace("ht_zj_", "ht_sz_")]

    # Check if the avatar file actually exists in MainHUD
    has_valid_avatar = False
    if icon_key:
        av_path = os.path.join(MAIN_HUD_DIR, f"{icon_key}.png")
        if os.path.exists(av_path):
            has_valid_avatar = True
            ensure_sprite_meta(av_path)

    # 3. If no authentic 2D avatar exists, create a perfectly framed bust portrait from preview
    if not has_valid_avatar:
        target_avatar_key = f"fashion_avatar_{mesh}"
        target_png_path = os.path.join(MAIN_HUD_DIR, f"{target_avatar_key}.png")
        
        prev_rel = item.get("preview_rel", "")
        prev_full = os.path.join(SRC_DIR, prev_rel)
        if not os.path.exists(prev_full):
            # Try searching in Fashion_3D_Web/previews
            cand = glob.glob(os.path.join(SRC_DIR, f"Fashion_3D_Web/previews/*{mesh}.png"))
            if cand:
                prev_full = cand[0]

        if os.path.exists(prev_full):
            crop_head_bust_portrait(prev_full, target_png_path)
            icon_key = target_avatar_key
        else:
            icon_key = "fashion_avatar_1003" # Clean fallback

    resolved_costume_entries.append({
        "name": name_en,
        "modelId": mesh,
        "iconKey": icon_key,
        "category": category,
        "desc": f"Authentic {category} - {name_vn}.\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>",
        "statSummary": f"{category} Stat Bonus",
        "unlocked": (mesh in ("HT_ZJ_ZhuJueNan", "HT_ZJ_ZhuJueNan02", "HT_ZJ_ShaoNian")),
    })

print(f"Successfully processed {len(resolved_costume_entries)} fashion avatars!")

# Output stats
cats = {}
for e in resolved_costume_entries:
    cats[e["category"]] = cats.get(e["category"], 0) + 1
print("Categories distribution:", cats)

# Save json for inspection and C# code generation
with open("D:/SourcesPokeMaster/Tools/resolved_costumes_for_ui.json", "w", encoding="utf-8") as f:
    json.dump(resolved_costume_entries, f, indent=2, ensure_ascii=False)
