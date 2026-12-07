import json
import math
import os
import shutil
import struct
import sys
import uuid
from pathlib import Path
from PIL import Image, ImageEnhance

SRC_DIR = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
PROJECT_DIR = Path(r"D:\SourcesPokeMaster")
ASSETS_GAME_DIR = PROJECT_DIR / "Assets" / "Game"
EXPORT_DATA_DIR = PROJECT_DIR / "Tools" / "MapExportData"
PROFILE_PCHAR_DIR = EXPORT_DATA_DIR / "ProfileModels"
PROFILE_TEX_DIR = ASSETS_GAME_DIR / "Characters" / "ProfileModels" / "Textures"
MAIN_HUD_DIR = ASSETS_GAME_DIR / "UI" / "MainHUD"

sys.path.insert(0, str(PROJECT_DIR / "Tools"))
sys.path.insert(0, str(SRC_DIR))
import extract_phase1_assets as epa
from decrypt_ba_chu_stickers_and_shards import confused_hash

SPRITE_META_TEMPLATE = """fileFormatVersion: 2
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

def ensure_sprite_meta(png_path: Path):
    meta_path = Path(str(png_path) + ".meta")
    if not meta_path.exists():
        meta_path.write_text(SPRITE_META_TEMPLATE.replace("{guid}", uuid.uuid4().hex), encoding="utf-8")

def trs_mat(t, r, s):
    x, y, z, w = r
    xx, yy, zz = x*x, y*y, z*z
    xy, xz, yz = x*y, x*z, y*z
    wx, wy, wz = w*x, w*y, w*z
    return [
        [(1 - 2*(yy+zz))*s[0], 2*(xy-wz)*s[1],     2*(xz+wy)*s[2],     t[0]],
        [2*(xy+wz)*s[0],       (1 - 2*(xx+zz))*s[1], 2*(yz-wx)*s[2],     t[1]],
        [2*(xz-wy)*s[0],       2*(yz+wx)*s[1],     (1 - 2*(xx+yy))*s[2], t[2]],
        [0.0,                  0.0,                0.0,                1.0]
    ]

def mat_mul(A, B):
    return [[sum(A[r][k]*B[k][c] for k in range(4)) for c in range(4)] for r in range(4)]

def convert_mount_glb_to_pchar(mesh_name: str, glb_path: Path, keep_all_anims: bool = False):
    pchar_path = PROFILE_PCHAR_DIR / f"{mesh_name}.pchar"
    raw, gltf, bin_off, get_acc = epa.parse_glb(glb_path)

    nodes_json = gltf.get("nodes", [])
    parent_map = [-1] * len(nodes_json)
    for pi, nd in enumerate(nodes_json):
        for ci in nd.get("children", []):
            parent_map[ci] = pi

    nodes = []
    for i, nd in enumerate(nodes_json):
        t = list(nd.get("translation", [0.0, 0.0, 0.0]))
        r = list(nd.get("rotation", [0.0, 0.0, 0.0, 1.0]))
        s = list(nd.get("scale", [1.0, 1.0, 1.0]))
        t_u = (t[0], t[1], -t[2])
        r_u = (-r[0], -r[1], r[2], r[3])
        nodes.append({
            "name": nd.get("name", f"Node_{i}"),
            "parent": parent_map[i],
            "t": t_u,
            "r": r_u,
            "s": tuple(s),
        })

    skins = gltf.get("skins", [])
    if not skins:
        return None
    skin = skins[0]
    joints = skin["joints"]
    root_bone = skin.get("skeleton", joints[0])
    ibms_raw = get_acc(skin["inverseBindMatrices"])
    ibms_unity = [epa.convert_gltf_ibm_to_unity(m) for m in ibms_raw]

    mesh = gltf["meshes"][0]
    pos_u, nrm_u, uv_u, jnt_raw, wgt_raw, idx_u = [], [], [], [], [], []
    for prim in mesh["primitives"]:
        attrs = prim["attributes"]
        p_pos = get_acc(attrs["POSITION"])
        p_nrm = get_acc(attrs["NORMAL"]) if "NORMAL" in attrs else [(0.0, 1.0, 0.0)] * len(p_pos)
        p_uv = get_acc(attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else [(0.0, 0.0)] * len(p_pos)
        p_jnt = get_acc(attrs["JOINTS_0"]) if "JOINTS_0" in attrs else [(0, 0, 0, 0)] * len(p_pos)
        p_wgt = get_acc(attrs["WEIGHTS_0"]) if "WEIGHTS_0" in attrs else [(1.0, 0.0, 0.0, 0.0)] * len(p_pos)
        p_idx = [t[0] for t in get_acc(prim["indices"])] if "indices" in prim else list(range(len(p_pos)))

        base_v = len(pos_u)
        pos_u.extend((x, y, -z) for x, y, z in p_pos)
        nrm_u.extend((nx, ny, -nz) for nx, ny, nz in p_nrm)
        uv_u.extend((u, 1.0 - v) for u, v in p_uv)
        jnt_raw.extend(p_jnt)
        wgt_raw.extend(p_wgt)
        for i in range(0, len(p_idx) - 2, 3):
            idx_u.extend((base_v + p_idx[i], base_v + p_idx[i + 2], base_v + p_idx[i + 1]))

    tex_name = f"{mesh_name}.png"
    if gltf.get("images"):
        img = gltf["images"][0]
        bv = gltf["bufferViews"][img["bufferView"]]
        off = bin_off + bv.get("byteOffset", 0)
        img_bytes = raw[off : off + bv["byteLength"]]
        (PROFILE_TEX_DIR / tex_name).write_bytes(img_bytes)

    all_anims = gltf.get("animations", [])
    if keep_all_anims:
        chosen_anims = all_anims
    else:
        # Keep ALL Idle_* and Run_* clips for Mounts
        chosen_anims = [a for a in all_anims if a.get("name", "").lower().startswith(("idle", "run"))]
        if not chosen_anims and all_anims:
            chosen_anims = all_anims

    # Sort clips so mesh-specific Idle_* comes first
    stem_lower = mesh_name.replace("HT_ZQ_", "").lower()
    def anim_sort_key(a):
        nm = a.get("name", "")
        nl = nm.lower()
        is_idle = 0 if nl.startswith("idle") else 1
        is_own = 0 if (stem_lower in nl or nl == "idle_a") else 1
        return (is_idle, is_own, nm)
    chosen_anims = sorted(chosen_anims, key=anim_sort_key)

    clips_out = []
    for anim in chosen_anims:
        aname = anim.get("name", "Idle")
        samps = anim.get("samplers", [])
        tracks = []
        max_time = 0.0
        for ch in anim.get("channels", []):
            ni = ch["target"]["node"]
            path = ch["target"]["path"]
            if path not in ("translation", "rotation", "scale"):
                continue
            smp = samps[ch["sampler"]]
            times = [t[0] for t in get_acc(smp["input"])]
            vals = get_acc(smp["output"])
            if not times or not vals:
                continue
            max_time = max(max_time, times[-1])
            if path == "translation":
                uvals = [(v[0], v[1], -v[2]) for v in vals]
                tracks.append({"node": ni, "path": 0, "times": times, "values": uvals})
            elif path == "rotation":
                uvals = []
                prev = None
                for qx, qy, qz, qw in vals:
                    uq = (-qx, -qy, qz, qw)
                    if prev is not None:
                        dot = prev[0]*uq[0] + prev[1]*uq[1] + prev[2]*uq[2] + prev[3]*uq[3]
                        if dot < 0.0:
                            uq = (-uq[0], -uq[1], -uq[2], -uq[3])
                    prev = uq
                    uvals.append(uq)
                tracks.append({"node": ni, "path": 1, "times": times, "values": uvals})
            elif path == "scale":
                uvals = [(v[0], v[1], v[2]) for v in vals]
                tracks.append({"node": ni, "path": 2, "times": times, "values": uvals})

        clips_out.append({
            "name": aname,
            "duration": max(max_time, 0.0333),
            "tracks": tracks,
        })

    # Compute Idle frame 0 posed bounds & Saddle world coordinate in Unity space
    idle_anim = chosen_anims[0] if chosen_anims else None
    local_t = [list(n["t"]) for n in nodes]
    local_r = [list(n["r"]) for n in nodes]
    local_s = [list(n["s"]) for n in nodes]
    if idle_anim:
        samps = idle_anim.get("samplers", [])
        for ch in idle_anim.get("channels", []):
            ni = ch["target"]["node"]
            path = ch["target"]["path"]
            vals = get_acc(samps[ch["sampler"]]["output"])
            if not vals: continue
            if path == "translation":
                v = vals[0]
                local_t[ni] = [v[0], v[1], -v[2]]
            elif path == "rotation":
                qx, qy, qz, qw = vals[0]
                local_r[ni] = [-qx, -qy, qz, qw]
            elif path == "scale":
                v = vals[0]
                local_s[ni] = [v[0], v[1], v[2]]

    world_mats = [None] * len(nodes)
    def get_w(i):
        if world_mats[i] is not None: return world_mats[i]
        M = trs_mat(local_t[i], local_r[i], local_s[i])
        p = nodes[i]["parent"]
        if p >= 0:
            M = mat_mul(get_w(p), M)
        world_mats[i] = M
        return M
    for i in range(len(nodes)):
        get_w(i)

    saddle_pos = [0.0, 1.4, 0.0]
    saddle_name = ""
    for i, n in enumerate(nodes):
        if "saddle" in n["name"].lower():
            M = world_mats[i]
            saddle_pos = [round(M[0][3], 4), round(M[1][3], 4), round(M[2][3], 4)]
            saddle_name = n["name"]
            break

    skin_mats = []
    for ji, jnode in enumerate(joints):
        ibm_u = ibms_unity[ji]
        I_mat = [[ibm_u[c*4 + r] for c in range(4)] for r in range(4)]
        skin_mats.append(mat_mul(world_mats[jnode], I_mat))

    min_p = [999.0, 999.0, 999.0]
    max_p = [-999.0, -999.0, -999.0]
    for vi, pu in enumerate(pos_u):
        jj = jnt_raw[vi]
        ww = wgt_raw[vi]
        sw = sum(ww) or 1.0
        vx = vy = vz = 0.0
        for k in range(4):
            w = ww[k] / sw
            if w <= 1e-5: continue
            M = skin_mats[jj[k]]
            vx += w * (M[0][0]*pu[0] + M[0][1]*pu[1] + M[0][2]*pu[2] + M[0][3])
            vy += w * (M[1][0]*pu[0] + M[1][1]*pu[1] + M[1][2]*pu[2] + M[1][3])
            vz += w * (M[2][0]*pu[0] + M[2][1]*pu[1] + M[2][2]*pu[2] + M[2][3])
        min_p = [min(min_p[0], vx), min(min_p[1], vy), min(min_p[2], vz)]
        max_p = [max(max_p[0], vx), max(max_p[1], vy), max(max_p[2], vz)]

    # Write PCHR binary
    blob = bytearray()
    blob.extend(b"PCHR")
    blob.extend(struct.pack("<II", 1, len(nodes)))
    for nd in nodes:
        epa.write_utf8_str(blob, nd["name"])
        blob.extend(struct.pack("<i", nd["parent"]))
        blob.extend(struct.pack("<3f", *nd["t"]))
        blob.extend(struct.pack("<4f", *nd["r"]))
        blob.extend(struct.pack("<3f", *nd["s"]))

    blob.extend(struct.pack("<iI", root_bone, len(joints)))
    for j in joints:
        blob.extend(struct.pack("<i", j))
    for ibm in ibms_unity:
        blob.extend(struct.pack("<16f", *ibm))

    blob.extend(struct.pack("<I", 1))
    epa.write_utf8_str(blob, tex_name)
    v_cnt = len(pos_u)
    blob.extend(struct.pack("<I", v_cnt))
    for p in pos_u:
        blob.extend(struct.pack("<3f", *p))
    for n in nrm_u:
        blob.extend(struct.pack("<3f", *n))
    for uv in uv_u:
        blob.extend(struct.pack("<2f", *uv))
    for jj in jnt_raw:
        blob.extend(struct.pack("<4i", jj[0], jj[1], jj[2], jj[3]))
    for ww in wgt_raw:
        s_w = ww[0] + ww[1] + ww[2] + ww[3]
        if s_w > 1e-6:
            blob.extend(struct.pack("<4f", ww[0]/s_w, ww[1]/s_w, ww[2]/s_w, ww[3]/s_w))
        else:
            blob.extend(struct.pack("<4f", 1.0, 0.0, 0.0, 0.0))

    blob.extend(struct.pack("<I", len(idx_u)))
    blob.extend(struct.pack(f"<{len(idx_u)}I", *idx_u))

    blob.extend(struct.pack("<I", len(clips_out)))
    for cl in clips_out:
        epa.write_utf8_str(blob, cl["name"])
        blob.extend(struct.pack("<fI", cl["duration"], len(cl["tracks"])))
        for tr in cl["tracks"]:
            kcnt = len(tr["times"])
            blob.extend(struct.pack("<iBI", tr["node"], tr["path"], kcnt))
            blob.extend(struct.pack(f"<{kcnt}f", *tr["times"]))
            for val in tr["values"]:
                blob.extend(struct.pack(f"<{len(val)}f", *val))

    pchar_path.write_bytes(blob)
    span_x = round(max_p[0] - min_p[0], 3)
    span_y = round(max_p[1] - min_p[1], 3)
    span_z = round(max_p[2] - min_p[2], 3)
    return {
        "meshName": mesh_name,
        "pcharPath": f"Tools/MapExportData/ProfileModels/{mesh_name}.pchar",
        "textureName": tex_name,
        "clips": [c["name"] for c in clips_out],
        "saddleName": saddle_name,
        "saddlePos": saddle_pos,
        "minY": round(min_p[1], 3),
        "maxY": round(max_p[1], 3),
        "span": [span_x, span_y, span_z],
    }

def crop_mount_preview_icon(src_preview: Path, dst_icon: Path):
    im = Image.open(src_preview).convert("RGBA")
    w, h = im.size
    px = im.load()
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
        min_x, max_x, min_y, max_y = 20, w-20, 20, h-20
    pad = 12
    cx = (min_x + max_x) // 2
    cy = (min_y + max_y) // 2
    side = max(max_x - min_x, max_y - min_y) + pad * 2
    half = side // 2
    x0 = max(0, cx - half)
    y0 = max(0, cy - half)
    x1 = min(w, x0 + side)
    y1 = min(h, y0 + side)
    cropped = im.crop((x0, y0, x1, y1))
    # Make square canvas
    sq = Image.new("RGB", (max(1, x1 - x0), max(1, y1 - y0)), (16, 30, 52))
    sq.paste(cropped.convert("RGB"), (0, 0))
    sq = sq.resize((200, 200), Image.Resampling.LANCZOS)
    sq = ImageEnhance.Contrast(sq).enhance(1.12)
    sq.save(dst_icon)
    ensure_sprite_meta(dst_icon)

def main():
    PROFILE_PCHAR_DIR.mkdir(parents=True, exist_ok=True)
    PROFILE_TEX_DIR.mkdir(parents=True, exist_ok=True)
    MAIN_HUD_DIR.mkdir(parents=True, exist_ok=True)

    vdata = json.load(open(SRC_DIR / "thu_cuoi_viewer_data.json", encoding="utf-8"))
    raw_cfg = json.load(open(EXPORT_DATA_DIR / "mounts_raw_config.json", encoding="utf-8"))
    tx_dir = SRC_DIR / "Giai_Ma_Assets" / "Avatar_Nhan_Vat_Touxiang"

    # Build lookup from mesh short stem -> HT_MOUNT_CONFIG_List row
    cfg_by_stem = {}
    for r in raw_cfg["mounts_config"]:
        pawn = r.get("VehiclePawn", "")
        short = pawn.split(".")[-1].rstrip("'").lower() if "." in pawn else pawn.lower()
        cfg_by_stem[short] = r
        if short == "zuojishanyang":
            cfg_by_stem["zuoqishanyang"] = r
        elif short == "juqiantangtang":
            cfg_by_stem["juqiantanglang"] = r
        elif short == "bilijiweng":
            cfg_by_stem["bilijiwen"] = r

    # Check which riding animations exist on Protagonist HT_ZJ_ZhuJueNan
    protag_glb = SRC_DIR / "Fashion_3D_Web" / "glb" / "0167_HT_ZJ_ZhuJueNan.glb"
    print("=== Updating HT_ZJ_ZhuJueNan_Profile with ALL riding animations ===")
    protag_info = convert_mount_glb_to_pchar("HT_ZJ_ZhuJueNan_Profile", protag_glb, keep_all_anims=True)
    print(f"  HT_ZJ_ZhuJueNan_Profile clips ({len(protag_info['clips'])}): {protag_info['clips'][:15]} ...")

    # Build manifest for all 32 Mounts
    mounts_out = []
    manifest_path = EXPORT_DATA_DIR / "profile_models_manifest.json"
    p_manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    existing_models = {m["meshName"]: m for m in p_manifest.get("models", [])}
    existing_models["HT_ZJ_ZhuJueNan_Profile"] = {
        "meshName": "HT_ZJ_ZhuJueNan_Profile",
        "category": "Protagonist",
        "pcharPath": protag_info["pcharPath"],
        "textureName": "HT_ZJ_ZhuJueNan.png",
        "clips": protag_info["clips"],
    }

    # Explicit mapping for extra mounts + Touxiang icon stems
    EXTRA_CONFIG = {
        "HT_ZQ_MegaBanJiLa": {"name": "Mega Tyranitar", "quality": 5, "speed": 1500, "stem": "HT_CW_MegaBanJiLa", "src": "Tyranitar Mega Evolve Stone", "desc": "Tyranitar awakened by the Evolve Stone, radiating overwhelming dark rock fury."},
        "HT_ZQ_Guiwang": {"name": "Ghost King", "quality": 5, "speed": 1500, "stem": "HT_ZQ_Guiwang", "src": "Limited Event Mount", "desc": "A phantom sovereign drifting out of deep shadow, carrying its rider across the night sky."},
        "HT_ZQ_FeiJi_K": {"name": "Fighter Jet K", "quality": 5, "speed": 1600, "stem": "", "src": "Special Tech Mount", "desc": "High-altitude supersonic fighter craft equipped with twin thrusters and armored cockpit."},
        "HT_ZQ_GuanGuangQiu": {"name": "Sightseeing Balloon", "quality": 4, "speed": 1300, "stem": "", "src": "Festival Event Mount", "desc": "A cheerful Pokémon hot-air balloon drifting gently above cities and oceans."},
        "HT_ZQ_JiQiRen_K": {"name": "Battle Mech K", "quality": 5, "speed": 1500, "stem": "", "src": "Special Tech Mount", "desc": "Heavy bipedal combat mecha fitted with an energy core saddle on its back."},
        "HT_ZQ_MoTuoChe02_K": {"name": "Cyber Moto K-02", "quality": 5, "speed": 1600, "stem": "", "src": "Special Tech Mount", "desc": "Futuristic cybernetic racing motorcycle built for extreme urban velocity."},
        "HT_ZQ_Motuohong": {"name": "Red Racing Moto", "quality": 4, "speed": 1500, "stem": "HT_ZQ_Motuohong", "src": "Special Vehicle Mount", "desc": "Sleek crimson sports motorcycle tuned for rapid overland travel."},
    }

    # Rider animation lookup for each mount
    RIDER_ANIM_MAP = {
        "HT_ZQ_ZuoQiShanYang": ("Idle_ZuoQiShanYang", "Run_ZuoQiShanYang"),
        "HT_ZQ_BanJiLa": ("Idle_BanJiLa", "Run_BanJiLa"),
        "HT_ZQ_MegaBanJiLa": ("Idle_MegaBanJiLa", "Run_MegaBanJiLa"),
        "HT_ZQ_GaiOuKa": ("Idle_GaiOuKa", "Run_GaiOuKa"),
        "HT_ZQ_ShangGuangGaiOuKa": ("Idle_GaiOuKa", "Run_GaiOuKa"),
        "HT_ZQ_GuLaDuo": ("Idle_GuLaDuo", "Run_GuLaDuo"),
        "HT_ZQ_SuoErJiaLeiOu": ("Idle_SuoErJiaLeiOu", "Run_SuoErJiaLeiOu"),
        "HT_ZQ_LuNaiYaLa": ("Idle_LuNaiYaLa", "Run_LuNaiYaLa"),
        "HT_ZQ_ZheErNiYaSi": ("Idle_ZheErNiYaSi", "Run_ZheErNiYaSi"),
        "HT_ZQ_KeLeiSeLiYa": ("Idle_KeLeiSeLiYa", "Run_KeLeiSeLiYa"),
        "HT_ZQ_LaDiYaSi": ("Idle_LaDiYaSi", "Run_LaDiYaSi"),
        "HT_ZQ_ShanGuangLaDiYaSi": ("Idle_LaDiYaSi", "Run_LaDiYaSi"),
        "HT_ZQ_TieJiaXiNiu": ("Idle_TieJiaXiNiu", "Run_TieJiaXiNiu"),
        "HT_ZQ_JuQianTangLang": ("Idle_JuQianTangLang", "Run_JuQianTangLang"),
        "HT_ZQ_HouJingWang": ("Idle_HouJingWang", "Run_HouJingWang"),
        "HT_ZQ_JDPiKaQiu": ("Idle_JDPiKaQiu", "Run_JDPiKaQiu"),
        "HT_ZQ_DaiLaJiWeng": ("Idle_JDPiKaQiu", "Run_JDPiKaQiu"),
        "HT_ZQ_MoTuoXi": ("Idle_Motor", "Run_Motor"),
        "HT_ZQ_MoTuoChe02_K": ("Idle_Motor", "Run_Motor"),
        "HT_ZQ_Motuohong": ("Idle_Motor", "Run_Motor"),
        "HT_ZQ_Guiwang": ("Idle_Bike", "Run_Bike"),
        "HT_ZQ_GuanGuangQiu": ("Idle_Ball", "Run_Ball"),
        "HT_ZQ_GuLeDun": ("Idle_Motor", "Run_Motor"),
        "HT_ZQ_MiLeDun": ("Idle_Motor", "Run_Motor"),
        "HT_ZQ_GouPaLuWeng": ("Idle_ZuoQiShanYang", "Run_ZuoQiShanYang"),
        "HT_ZQ_BiLiJiWen": ("Idle_ZuoQiShanYang", "Run_ZuoQiShanYang"),
        "HT_ZQ_YouWeiXuanYuCi": ("Idle_LuNaiYaLa", "Run_LuNaiYaLa"),
        "HT_ZQ_ShanGuangYouWeiXuanYuCi": ("Idle_LuNaiYaLa", "Run_LuNaiYaLa"),
        "HT_ZQ_YouWeiXuanYuXiong": ("Idle_LuNaiYaLa", "Run_LuNaiYaLa"),
        "HT_ZQ_ShanGuangYouWeiXuanYuXiong": ("Idle_LuNaiYaLa", "Run_LuNaiYaLa"),
        "HT_ZQ_FeiJi_K": ("Idle_Motor", "Run_Motor"),
        "HT_ZQ_JiQiRen_K": ("Idle_ZuoQiShanYang", "Run_ZuoQiShanYang"),
    }

    print(f"\n=== Extracting all {len(vdata)} Mount 3D GLBs, Textures & Icons ===")
    for item in vdata:
        mesh = item["mesh"]
        glb_p = SRC_DIR / item["glb_rel"]
        info = convert_mount_glb_to_pchar(mesh, glb_p, keep_all_anims=False)

        existing_models[mesh] = {
            "meshName": mesh,
            "category": "Mount",
            "pcharPath": info["pcharPath"],
            "textureName": info["textureName"],
            "clips": info["clips"],
        }

        short = mesh.replace("HT_ZQ_", "").lower()
        cfg = cfg_by_stem.get(short)
        extra = EXTRA_CONFIG.get(mesh)

        # Resolve authentic icon
        icon_key = f"mount_avatar_{mesh}"
        dst_icon = MAIN_HUD_DIR / f"{icon_key}.png"
        copied_orig = False

        if cfg:
            icon_field = cfg.get("Icon", "")
            icon_stem = os.path.splitext(os.path.basename(icon_field))[0] if icon_field else ""
            # Handle shiny latias / shiny kyogre distinct previews if config reused base icon
            if mesh in ("HT_ZQ_ShanGuangLaDiYaSi", "HT_ZQ_ShangGuangGaiOuKa"):
                # Keep authentic base icon? Wait: check if avatar_mount_latias exists or crop shiny preview so shiny looks shiny!
                # Actually let's check both: for Shiny Kyogre/Latias, let's keep distinct visual or use authentic icon
                pass
            if icon_stem:
                h = confused_hash(icon_stem)
                src_png = tx_dir / f"{h}.png"
                if src_png.exists():
                    shutil.copy2(src_png, dst_icon)
                    ensure_sprite_meta(dst_icon)
                    copied_orig = True
        elif extra and extra["stem"]:
            h = confused_hash(extra["stem"])
            src_png = tx_dir / f"{h}.png"
            if src_png.exists():
                shutil.copy2(src_png, dst_icon)
                ensure_sprite_meta(dst_icon)
                copied_orig = True

        if not copied_orig:
            prev_p = SRC_DIR / item["preview_rel"]
            crop_mount_preview_icon(prev_p, dst_icon)

        # Pick Idle & Run clip names on the mount itself
        clips = info["clips"]
        idle_clip = next((c for c in clips if c.lower().startswith("idle")), clips[0] if clips else "")
        run_clip = next((c for c in clips if c.lower().startswith("run")), idle_clip)

        rider_idle, rider_run = RIDER_ANIM_MAP.get(mesh, ("Idle_ZuoQiShanYang", "Run_ZuoQiShanYang"))

        # Determine display stats (matching Game Design + Authentic Quality/RunSpeed)
        quality = cfg["Quality"] if cfg else (extra["quality"] if extra else 4)
        run_speed = cfg["RunSpeed"] if cfg else (extra["speed"] if extra else 1400)
        mount_id = cfg["Id"] if cfg else (71000 + item["id"])
        name_en = cfg["Name"] if cfg else (extra["name"] if extra else item["name_en"].replace(" Mount", ""))
        desc = cfg["SkinDesc_clean"] if (cfg and cfg.get("SkinDesc_clean")) else (extra["desc"] if extra else item["name_vn"])
        src_desc = cfg["SourceDesc_clean"] if (cfg and cfg.get("SourceDesc_clean")) else (extra["src"] if extra else "Special Mount")

        # Yaw correction: DaiLaJiWeng head points +Z instead of -Z
        yaw_offset = 180.0 if mesh == "HT_ZQ_DaiLaJiWeng" else 0.0

        mounts_out.append({
            "index": item["id"],
            "mountId": mount_id,
            "meshName": mesh,
            "nameEn": name_en,
            "nameVn": item["name_vn"],
            "category": item["cat_label"],
            "catKey": item["category"],
            "quality": quality,
            "runSpeed": run_speed,
            "speedPct": max(30, (run_speed - 600) // 10),
            "iconKey": icon_key,
            "idleClip": idle_clip,
            "runClip": run_clip,
            "riderIdleClip": rider_idle,
            "riderRunClip": rider_run,
            "saddleName": info["saddleName"],
            "saddlePos": info["saddlePos"],
            "minY": info["minY"],
            "maxY": info["maxY"],
            "span": info["span"],
            "yawOffset": yaw_offset,
            "isShiny": item.get("is_shiny", False),
            "desc": desc,
            "sourceDesc": src_desc,
            "origIconCopied": copied_orig,
        })
        print(f"  [{item['id']:2d}/32] {mesh:<32} | {name_en:<22} | Q={quality} | clips={clips} | origIcon={copied_orig} | span={info['span']}")

    p_manifest["models"] = list(existing_models.values())
    manifest_path.write_text(json.dumps(p_manifest, indent=2, ensure_ascii=False), encoding="utf-8")
    (EXPORT_DATA_DIR / "mounts_manifest.json").write_text(json.dumps(mounts_out, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"\n[DONE] Extracted {len(mounts_out)} Mounts -> profile_models_manifest.json (total models={len(p_manifest['models'])}) and mounts_manifest.json!")

if __name__ == "__main__":
    main()
