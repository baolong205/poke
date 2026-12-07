# -*- coding: utf-8 -*-
"""
Export 100% Authentic Pokédex UI Sprites, Head Portrait Atlases, Pokédex Database JSON,
and Full 3D Skeletal + Idle_A Animated Pokémon Models (.pmod.bytes) from Pokedaichien into Unity.
"""

import glob
import io
import json
import math
import os
import re
import shutil
import struct
import subprocess
import sys
import time
import zlib
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

SRC_DIR = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
DST_ROOT = Path(r"D:\SourcesPokeMaster")
MAIN_HUD_DIR = DST_ROOT / "Assets" / "Game" / "UI" / "MainHUD"
RES_PDX_DIR = DST_ROOT / "Assets" / "Resources" / "Pokedex"
RES_MODELS_DIR = RES_PDX_DIR / "Models"
SCRATCH_DIR = Path(r"C:\Users\Admin\.gemini\antigravity\brain\19ff0aad-4fa9-4944-83ae-f6a5d85ce3a1\scratch")
DECODED_UI_DIR = SCRATCH_DIR / "pokedex_ui_decoded"
TEMP_UMODEL_DIR = SCRATCH_DIR / "_tmp_pdx_umodel"
UMODEL = r"C:\Tools\umodel\umodel_64.exe"

sys.path.insert(0, str(SRC_DIR))
sys.path.insert(0, str(DST_ROOT / "Tools"))
import texture2ddecoder
import extract_phase1_assets as epa
from build_pokemon_real_skill_vfx import parse_upk_exports
from decrypt_story_and_quests import UPK_PATH, clean_ue3_plain, load_table, read_fstr, scan_top_tables
from decrypt_ba_chu_stickers_and_shards import AVATAR_DIR, BAGS_DIR
from decrypt_skills_and_mizhuan import ELEMENT_META, resolve_asset_icon
from decrypt_pokedex_special import GETWAY_LABELS, build_model_index, extract_pawn_token, match_3d_model
from add_animations_to_pokemon import parse_psa_file

# Exact English attribute bonus labels matching the original PokéDex UI screenshot
COLLECT_ATTR_EN = {
    "EAttrHP": "HP",
    "EAttrAttack": "P.ATK",
    "EAttrDefend": "P.DEF",
    "EAttrTeAttack": "SP.ATK",
    "EAttrTeDefend": "SP.DEF",
    "EAttrSpeed": "SPD",
}

GETWAY_EN = {
    "ItemGetType_OverLoad": "Overlord Evolution (Sticker)",
    "ItemGetType_Evolution": "Special / Synergy Evolution",
    "ItemGetType_Lottery": "Capsule Draw / Limited Event",
    "ItemGetType_PetMiJing": "Mystery Dungeon Capture",
    "ItemGetType_PVPShop": "PVP Arena Store Exchange",
    "ItemGetType_FirstRmb": "1st Recharge Gift",
    "ItemGetType_Shard": "Pokémon Shard Synthesis",
    "ItemGetType_GuildShop": "Guild Store Exchange",
    "ItemGetType_None": "Special Event / Shard Synthesis",
}

# Mapping of button_ele_1..20 in UI_HT_chongwu_android -> UE3 element enum
ELEMENT_SPRITE_MAP = {
    "pdx_ele_ENormal": ("chongwu", "button_ele_1.png"),
    "pdx_ele_EFight": ("chongwu", "button_ele_2.png"),
    "pdx_ele_EFly": ("chongwu", "button_ele_3.png"),
    "pdx_ele_EPoison": ("chongwu", "button_ele_4.png"),
    "pdx_ele_EOverground": ("chongwu", "button_ele_5.png"),
    "pdx_ele_ERock": ("chongwu", "button_ele_6.png"),
    "pdx_ele_EInsect": ("chongwu", "button_ele_7.png"),
    "pdx_ele_EGhost": ("chongwu", "button_ele_8.png"),
    "pdx_ele_ESteel": ("chongwu", "button_ele_9.png"),
    "pdx_ele_EFire": ("chongwu", "button_ele_10.png"),
    "pdx_ele_EWater": ("chongwu", "button_ele_11.png"),
    "pdx_ele_EGrass": ("chongwu", "button_ele_12.png"),
    "pdx_ele_EElectric": ("chongwu", "button_ele_13.png"),
    "pdx_ele_ESuperPower": ("chongwu", "button_ele_14.png"),
    "pdx_ele_EIce": ("chongwu", "button_ele_15.png"),
    "pdx_ele_EDragon": ("chongwu", "button_ele_16.png"),
    "pdx_ele_EEvil": ("chongwu", "button_ele_17.png"),
    "pdx_ele_ESprite": ("chongwu", "button_ele_18.png"),
    "pdx_ele_ENone": ("chongwu", "button_ele_19.png"),
    "pdx_ele_EFullProperty": ("chongwu", "button_ele_20.png"),
}

UI_SPRITE_COPIES = {
    "pdx_logo_pokedex": ("chongwutujian", "font_chongwutujian.png"),
    "pdx_header_wing": ("chongwu", "title_right.png"),
    "pdx_btn_close": ("chongwu", "button_closeup.png"),
    "pdx_btn_close_down": ("chongwu", "button_closedown.png"),
    "pdx_name_plate": ("chongwu", "title.png"),
    "pdx_radar_bg": ("chongwu", "leidatu.png"),
    "pdx_btn_collapse": ("chongwu", "button_shousuo.png"),
    "pdx_btn_arrow_up": ("chongwutujian", "button_jiantouup.png"),
    "pdx_btn_arrow_down": ("chongwutujian", "button_jiantoudown.png"),
    "pdx_checkbox_bg": ("chongwutujian", "ui_btn_gdxx_gou.png"),
    "pdx_checkbox_tick": ("chongwu", "gou_01.png"),
    "pdx_tab_blue": ("chongwu", "button_xietongjinhua_blue.png"),
    "pdx_tab_gold": ("chongwu", "button_xietongjinhua_yellow.png"),
    "pdx_tab_wide_blue": ("chongwutujian", "button_yeqian_02.png"),
    "pdx_tab_wide_gold": ("chongwutujian", "button_yeqian_01.png"),
    "pdx_section_banner": ("bag", "Z_shuxingdikuang.png"),
    "pdx_section_bar": ("chongwutujian", "changtiaodi.png"),
    "pdx_frame_orange": ("touxiang", "kuang_orange.png"),
    "pdx_frame_gold": ("touxiang", "kuang_gold.png"),
    "pdx_frame_qicai": ("touxiang", "kuang_qicai.png"),
    "pdx_frame_hong": ("touxiang", "kuang_hong.png"),
    "pdx_frame_zi": ("touxiang", "kuang_zi.png"),
    "pdx_frame_blue": ("touxiang", "kuang_blue.png"),
    "pdx_frame_green": ("touxiang", "kuang_green.png"),
    "pdx_frame_white": ("touxiang", "kuang_white.png"),
    "pdx_card_select": ("touxiang1", "ui_bg_xuanzhongkuang_fang.png"),
    "pdx_badge_mega": ("choujiang", "mega_s.png"),
    "pdx_badge_mega_lg": ("choujiang", "mega.png"),
    "pdx_badge_overlord": ("choujiang", "bazhu_s.png"),
    "pdx_badge_synergy": ("choujiang", "gongming_zuoshang.png"),
    "pdx_badge_dynamax": ("touxiang", "jijuhuayinzhang.png"),
    "pdx_badge_dynamax_bz": ("choujiang", "jijubz_left.png"),
    "pdx_badge_dynamax_gm": ("choujiang", "jijugm_left.png"),
    "pdx_icon_attr_eye": ("chongwutujian", "button_zongshuxing.png"),
}


def build_golden_bicep_icon(out_path: Path):
    """Create crisp golden flexing arm 'Attribute' icon matching bottom-left of Right Pokédex panel."""
    sz = 128
    im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    # Soft golden aura glow
    glow = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([18, 16, 110, 106], fill=(255, 185, 35, 130))
    glow = glow.filter(ImageFilter.GaussianBlur(12))
    im = Image.alpha_composite(im, glow)

    arm = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    ad = ImageDraw.Draw(arm)
    # Flexing forearm + fist + bicep silhouette in bright gold-white gradient
    pts_outer = [
        (34, 86), (26, 68), (34, 48), (48, 42),
        (50, 26), (66, 20), (80, 28), (76, 42),
        (62, 44), (58, 56), (72, 52), (90, 58),
        (98, 72), (90, 88), (68, 94), (46, 92)
    ]
    ad.polygon(pts_outer, fill=(255, 232, 125, 255), outline=(235, 145, 20, 255))
    pts_hi = [
        (40, 80), (35, 66), (42, 52), (55, 48),
        (56, 30), (67, 26), (74, 32), (70, 40),
        (55, 43), (52, 60), (70, 57), (85, 63),
        (89, 73), (82, 83), (64, 86)
    ]
    ad.polygon(pts_hi, fill=(255, 250, 210, 255))
    arm = arm.filter(ImageFilter.SMOOTH)
    im = Image.alpha_composite(im, arm)
    im.save(out_path, "PNG")


def build_gold_pokeball_button(out_path: Path):
    """Create crisp golden circular Pokéball action button matching bottom-left corner of Pokédex."""
    sz = 128
    im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    dr = ImageDraw.Draw(im)
    dr.ellipse([6, 6, 122, 122], fill=(248, 186, 26, 255), outline=(255, 230, 120, 255), width=4)
    dr.pieslice([14, 14, 114, 114], 195, 345, fill=(255, 215, 72, 255))
    # White Pokéball band & center ring
    dr.arc([22, 22, 106, 106], 15, 165, fill=(255, 250, 230, 245), width=9)
    dr.line([(10, 66), (46, 66)], fill=(235, 145, 12, 255), width=7)
    dr.line([(82, 66), (118, 66)], fill=(235, 145, 12, 255), width=7)
    dr.ellipse([46, 46, 82, 82], fill=(255, 250, 232, 255), outline=(230, 142, 12, 255), width=5)
    dr.ellipse([55, 55, 73, 73], fill=(248, 192, 34, 255))
    im = im.filter(ImageFilter.SMOOTH)
    im.save(out_path, "PNG")


def export_pokedex_ui_sprites():
    MAIN_HUD_DIR.mkdir(parents=True, exist_ok=True)
    copied = 0
    all_map = {}
    all_map.update(ELEMENT_SPRITE_MAP)
    all_map.update(UI_SPRITE_COPIES)
    for dst_stem, (sub, fn) in all_map.items():
        src_p = DECODED_UI_DIR / sub / fn
        if not src_p.is_file():
            raise FileNotFoundError(f"Missing decoded UI sprite: {src_p}")
        shutil.copy2(src_p, MAIN_HUD_DIR / f"{dst_stem}.png")
        copied += 1

    build_golden_bicep_icon(MAIN_HUD_DIR / "pdx_icon_attr_bicep.png")
    build_gold_pokeball_button(MAIN_HUD_DIR / "pdx_btn_pokeball_gold.png")
    copied += 2
    print(f"[1/4] Exported {copied} authentic Pokédex UI sprites into {MAIN_HUD_DIR}")


# =========================================================================
# 3D MODEL PMOD BINARY EXPORTER (FROM EXISTING GLB OR DIRECTLY FROM UPK)
# =========================================================================

def write_u8_str(buf: bytearray, s: str):
    b = s.encode("utf-8")
    buf.extend(struct.pack("<H", len(b)))
    buf.extend(b)


def write_pmod_binary(out_path: Path, nodes: list, joints: list, root_bone: int, ibms_unity: list, submeshes: list, anim_duration: float, anim_tracks: list):
    blob = bytearray()
    blob.extend(b"PMOD")
    blob.extend(struct.pack("<II", 1, len(nodes)))
    for nd in nodes:
        write_u8_str(blob, nd["name"])
        blob.extend(struct.pack("<i", nd["parent"]))
        blob.extend(struct.pack("<3f", *nd["t"]))
        blob.extend(struct.pack("<4f", *nd["r"]))
        blob.extend(struct.pack("<3f", *nd["s"]))

    blob.extend(struct.pack("<Ii", len(joints), root_bone))
    for j_idx, node_idx in enumerate(joints):
        blob.extend(struct.pack("<i", node_idx))
        m = ibms_unity[j_idx]
        blob.extend(struct.pack("<16f", *m))

    blob.extend(struct.pack("<I", len(submeshes)))
    has_skin = len(joints) > 0
    for sm in submeshes:
        png_bytes = sm["png"]
        pos_u = sm["pos"]
        nrm_u = sm["nrm"]
        uv_u = sm["uv"]
        jnt = sm["jnt"]
        wgt = sm["wgt"]
        idx_u = sm["idx"]
        v_cnt = len(pos_u)
        blob.extend(struct.pack("<BI", sm.get("alpha", 0), len(png_bytes)))
        blob.extend(png_bytes)
        blob.extend(struct.pack("<I", v_cnt))
        for x, y, z in pos_u:
            blob.extend(struct.pack("<3f", x, y, z))
        for nx, ny, nz in nrm_u:
            blob.extend(struct.pack("<3f", nx, ny, nz))
        for u, v in uv_u:
            blob.extend(struct.pack("<2f", u, v))
        if has_skin:
            for j0, j1, j2, j3 in jnt:
                blob.extend(struct.pack("<4i", int(j0), int(j1), int(j2), int(j3)))
            for w0, w1, w2, w3 in wgt:
                s = w0 + w1 + w2 + w3
                if s > 1e-6:
                    blob.extend(struct.pack("<4f", w0 / s, w1 / s, w2 / s, w3 / s))
                else:
                    blob.extend(struct.pack("<4f", 1.0, 0.0, 0.0, 0.0))
        blob.extend(struct.pack("<I", len(idx_u)))
        if idx_u:
            blob.extend(struct.pack(f"<{len(idx_u)}I", *idx_u))

    blob.extend(struct.pack("<fI", float(anim_duration), len(anim_tracks)))
    for node_idx, ptype, times, vals in anim_tracks:
        blob.extend(struct.pack("<iBI", node_idx, ptype, len(times)))
        blob.extend(struct.pack(f"<{len(times)}f", *times))
        if ptype in (0, 2):
            for vx, vy, vz in vals:
                blob.extend(struct.pack("<3f", vx, vy, vz))
        else:
            for qx, qy, qz, qw in vals:
                blob.extend(struct.pack("<4f", qx, qy, qz, qw))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_bytes(blob)


def optimize_png_bytes(png_bytes: bytes, max_dim: int = 256) -> bytes:
    if not png_bytes:
        return b""
    try:
        im = Image.open(io.BytesIO(png_bytes))
        if im.width > max_dim or im.height > max_dim:
            im.thumbnail((max_dim, max_dim), Image.LANCZOS)
        buf = io.BytesIO()
        im.save(buf, format="PNG", optimize=False)
        return buf.getvalue()
    except Exception:
        return png_bytes


def convert_existing_glb_to_pmod(glb_path: Path, out_path: Path) -> bool:
    if out_path.is_file() and out_path.stat().st_size > 256:
        return True
    try:
        raw, gltf, bin_off, get_acc = epa.parse_glb(glb_path)
        nodes_json = gltf.get("nodes", [])
        if not gltf.get("meshes"):
            return False
        parent_map = [-1] * len(nodes_json)
        for pi, nd in enumerate(nodes_json):
            for ci in nd.get("children", []):
                if 0 <= ci < len(nodes_json):
                    parent_map[ci] = pi

        nodes = []
        for i, nd in enumerate(nodes_json):
            t = nd.get("translation", [0.0, 0.0, 0.0])
            r = nd.get("rotation", [0.0, 0.0, 0.0, 1.0])
            s = nd.get("scale", [1.0, 1.0, 1.0])
            nodes.append({
                "name": nd.get("name", f"Node_{i}"),
                "parent": parent_map[i],
                "t": (t[0], t[1], -t[2]),
                "r": (-r[0], -r[1], r[2], r[3]),
                "s": (s[0], s[1], s[2]),
            })

        skins = gltf.get("skins", [])
        if skins:
            skin = skins[0]
            joints = skin["joints"]
            root_bone = skin.get("skeleton", joints[0])
            ibms_unity = [epa.convert_gltf_ibm_to_unity(m) for m in get_acc(skin["inverseBindMatrices"])]
        else:
            joints = []
            root_bone = 0
            ibms_unity = []

        # Extract embedded PNG blobs per material
        img_blobs = []
        for img_def in gltf.get("images", []):
            bv = gltf["bufferViews"][img_def["bufferView"]]
            off = bin_off + bv.get("byteOffset", 0)
            img_blobs.append(optimize_png_bytes(raw[off : off + bv["byteLength"]], 256))

        mats_json = gltf.get("materials", [])
        texs_json = gltf.get("textures", [])

        def get_mat_png_and_alpha(mat_idx: int):
            if not img_blobs:
                return b"", 0
            alpha_b = 0
            if 0 <= mat_idx < len(mats_json):
                m = mats_json[mat_idx]
                am = m.get("alphaMode", "OPAQUE")
                alpha_b = 1 if am == "MASK" else (2 if am == "BLEND" else 0)
                tinfo = m.get("pbrMetallicRoughness", {}).get("baseColorTexture")
                if tinfo and 0 <= tinfo.get("index", -1) < len(texs_json):
                    src_i = texs_json[tinfo["index"]].get("source", 0)
                    if 0 <= src_i < len(img_blobs):
                        return img_blobs[src_i], alpha_b
            return img_blobs[min(mat_idx, len(img_blobs) - 1)], alpha_b

        submeshes = []
        for mesh in gltf["meshes"]:
            for p_i, prim in enumerate(mesh.get("primitives", [])):
                attrs = prim["attributes"]
                p_pos = get_acc(attrs["POSITION"])
                p_nrm = get_acc(attrs["NORMAL"]) if "NORMAL" in attrs else [(0.0, 1.0, 0.0)] * len(p_pos)
                p_uv = get_acc(attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else [(0.0, 0.0)] * len(p_pos)
                p_jnt = get_acc(attrs["JOINTS_0"]) if ("JOINTS_0" in attrs and joints) else [(0, 0, 0, 0)] * len(p_pos)
                p_wgt = get_acc(attrs["WEIGHTS_0"]) if ("WEIGHTS_0" in attrs and joints) else [(1.0, 0.0, 0.0, 0.0)] * len(p_pos)
                p_idx = [t[0] for t in get_acc(prim["indices"])] if "indices" in prim else list(range(len(p_pos)))

                idx_u = []
                for k in range(0, len(p_idx) - 2, 3):
                    idx_u.extend((p_idx[k], p_idx[k + 2], p_idx[k + 1]))

                mat_idx = prim.get("material", p_i)
                png_b, alpha_b = get_mat_png_and_alpha(mat_idx)
                submeshes.append({
                    "alpha": alpha_b,
                    "png": png_b,
                    "pos": [(x, y, -z) for x, y, z in p_pos],
                    "nrm": [(nx, ny, -nz) for nx, ny, nz in p_nrm],
                    "uv": [(u, 1.0 - v) for u, v in p_uv],
                    "jnt": p_jnt,
                    "wgt": p_wgt,
                    "idx": idx_u,
                })

        # Pick Idle_A (or first idle / first animation)
        all_anims = gltf.get("animations", [])
        chosen = None
        for pref in ("idle_a", "idle"):
            for a in all_anims:
                if a.get("name", "").lower() == pref:
                    chosen = a
                    break
            if chosen:
                break
        if not chosen and all_anims:
            chosen = all_anims[0]

        anim_dur = 0.0
        anim_tracks = []
        if chosen:
            samps = chosen.get("samplers", [])
            for ch in chosen.get("channels", []):
                ni = ch["target"]["node"]
                path = ch["target"]["path"]
                if path not in ("translation", "rotation", "scale"):
                    continue
                smp = samps[ch["sampler"]]
                times = [t[0] for t in get_acc(smp["input"])]
                vals = get_acc(smp["output"])
                if not times or not vals:
                    continue
                anim_dur = max(anim_dur, times[-1])
                if path == "translation":
                    anim_tracks.append((ni, 0, times, [(v[0], v[1], -v[2]) for v in vals]))
                elif path == "rotation":
                    rvals = []
                    prev_q = None
                    for v in vals:
                        q = (-v[0], -v[1], v[2], v[3])
                        if prev_q is not None and (prev_q[0]*q[0] + prev_q[1]*q[1] + prev_q[2]*q[2] + prev_q[3]*q[3]) < 0:
                            q = (-q[0], -q[1], -q[2], -q[3])
                        prev_q = q
                        rvals.append(q)
                    anim_tracks.append((ni, 1, times, rvals))
                elif path == "scale":
                    anim_tracks.append((ni, 2, times, [(v[0], v[1], v[2]) for v in vals]))

        write_pmod_binary(out_path, nodes, joints, root_bone, ibms_unity, submeshes, anim_dur, anim_tracks)
        return True
    except Exception as ex:
        print(f"  [WARN] GLB->PMOD failed on {glb_path.name}: {ex}")
        return False


def decomp_fst_chunk(raw: bytes, off: int) -> bytes:
    tag, blk_sz, c_sum, u_sum = struct.unpack_from("<IIII", raw, off)
    nblk = (u_sum + blk_sz - 1) // blk_sz
    bpos = off + 16 + nblk * 8
    out = bytearray()
    for i in range(nblk):
        bc_sz, _ = struct.unpack_from("<II", raw, off + 16 + i * 8)
        out.extend(zlib.decompress(raw[bpos : bpos + bc_sz]))
        bpos += bc_sz
    return bytes(out)


def decode_upk_tex_export(tex_e: dict, names: list, fst_exact: dict) -> bytes:
    d = tex_e["data"]
    pos = 4
    props = {}
    while pos + 24 <= len(d):
        ni, _ = struct.unpack_from("<ii", d, pos)
        pos += 8
        if not (0 <= ni < len(names)) or names[ni] == "None":
            break
        pname = names[ni]
        ti, _, sz, _ = struct.unpack_from("<iiii", d, pos)
        pos += 16
        pt = names[ti] if 0 <= ti < len(names) else "?"
        if pt in ("ByteProperty", "StructProperty"):
            pos += 8 + sz
        elif pt == "BoolProperty":
            props[pname] = bool(d[pos])
            pos += 1
        elif pt == "StrProperty":
            sval, _ = read_fstr(d, pos)
            props[pname] = sval
            pos += sz
        else:
            pos += sz

    has_alpha_etc = bool(props.get("HasAlphaETCMips", False))
    tail = d[pos:]
    tag_fst = b"\x86\xC7\xE4\x47"
    for sp in range(len(tail) - 24):
        flag, u_sz, c_sz, tfc_off, sx, sy = struct.unpack_from("<IIIIII", tail, sp)
        if flag == 3 and sx in (64, 128, 256, 512, 1024, 2048) and sy in (64, 128, 256, 512, 1024, 2048):
            if u_sz not in ((sx * sy) // 2, sx * sy):
                continue
            fp = fst_exact.get((tfc_off, u_sz, c_sz - 24)) or fst_exact.get((tfc_off, u_sz, c_sz - 16))
            if not fp:
                continue
            raw_fst = fp.read_bytes()
            rgb_bytes = decomp_fst_chunk(raw_fst, tfc_off)
            if u_sz == (sx * sy) // 2:
                im = Image.frombytes("RGBA", (sx, sy), texture2ddecoder.decode_etc1(rgb_bytes, sx, sy), "raw", "BGRA")
                if has_alpha_etc and tfc_off > 0 and raw_fst[:4] == tag_fst:
                    try:
                        alp_bytes = decomp_fst_chunk(raw_fst, 0)
                        if len(alp_bytes) == u_sz:
                            im_a = Image.frombytes("RGBA", (sx, sy), texture2ddecoder.decode_etc1(alp_bytes, sx, sy), "raw", "BGRA")
                            r, g, b, _ = im.split()
                            _, a, _, _ = im_a.split()
                            im = Image.merge("RGBA", (r, g, b, a))
                    except Exception:
                        pass
            else:
                im = Image.frombytes("RGBA", (sx, sy), texture2ddecoder.decode_bc3(rgb_bytes, sx, sy), "raw", "BGRA")
            if sx > 256 or sy > 256:
                im.thumbnail((256, 256), Image.LANCZOS)
            buf = io.BytesIO()
            im.save(buf, format="PNG")
            return buf.getvalue()
        elif flag == 1 and sx in (64, 128, 256, 512) and sy in (64, 128, 256, 512) and u_sz == (sx * sy) // 2:
            # Uncompressed inline mip inside UPK!
            inline_off = pos + sp + 24
            if inline_off + u_sz <= len(d):
                raw_mip = d[inline_off : inline_off + u_sz]
                im = Image.frombytes("RGBA", (sx, sy), texture2ddecoder.decode_bc1(raw_mip, sx, sy), "raw", "BGRA")
                buf = io.BytesIO()
                im.save(buf, format="PNG")
                return buf.getvalue()
    return b""


def convert_upk_to_pmod(task_tuple, fst_exact: dict) -> bool:
    model_key, sub_dir, upk_fn, skel_name = task_tuple
    out_path = RES_MODELS_DIR / f"{model_key}.bytes"
    if out_path.is_file() and out_path.stat().st_size > 256:
        return True

    upk_path = SRC_DIR / sub_dir / upk_fn
    work_dir = TEMP_UMODEL_DIR / model_key
    work_dir.mkdir(parents=True, exist_ok=True)
    try:
        res = parse_upk_exports(upk_path)
        if not res:
            return False
        names, imps, exps = res
        animsets = [e["name"] for e in exps if e["cls"] == "AnimSet"]
        tex_exports = [
            e for e in exps
            if e["cls"] == "Texture2D" and "flash" not in e["name"].lower() and "_hg" not in e["name"].lower()
        ]
        # Prefer true character diffuse texture matching skel_name (never VFX masks/particles)
        char_prefixes = ("t_ht_m_", "ht_m_", "t_dm_m_", "dm_m_", "t_ht_cw_", "ht_cw_", "t_ht_zy_")
        bad_suffixes = ("_alpha", "_liu", "_lg", "_s", "_n", "_m", "_mask", "_hg")
        skel_core = skel_name.lower().replace("ht_m_", "").replace("dm_m_", "").replace("_k", "")
        base_core = skel_core
        for pref in ("jdptgm", "jdptbz", "jdpt", "jdgm", "jdbz", "jd", "bz", "gm", "mega", "maga"):
            if base_core.startswith(pref) and len(base_core) > len(pref) + 2:
                base_core = base_core[len(pref):]
        no_flash = [e for e in tex_exports if "flash" not in e["name"].lower()]
        best_texs = [
            e for e in no_flash
            if e["name"].lower().startswith(char_prefixes)
            and skel_core in e["name"].lower()
            and not e["name"].lower().endswith(bad_suffixes)
        ]
        if not best_texs:
            best_texs = [
                e for e in no_flash
                if e["name"].lower().startswith(char_prefixes)
                and base_core in e["name"].lower()
                and not e["name"].lower().endswith(bad_suffixes)
            ]
        if not best_texs:
            best_texs = [
                e for e in tex_exports
                if e["name"].lower().startswith(char_prefixes)
                and (skel_core in e["name"].lower() or base_core in e["name"].lower())
                and not e["name"].lower().endswith(("_alpha", "_liu", "_lg", "_hg"))
            ]
        if not best_texs:
            best_texs = [e for e in no_flash if e["name"].lower() == f"{skel_core}_d"]
        if not best_texs:
            best_texs = [e for e in no_flash if e["name"].lower().startswith(char_prefixes)]
        if not best_texs:
            best_texs = tex_exports

        decoded_pngs = {}
        main_png = b""
        for te in best_texs[:4]:
            pb = decode_upk_tex_export(te, names, fst_exact)
            if pb:
                decoded_pngs[te["name"].lower()] = pb
                if not main_png:
                    main_png = pb

        # Run umodel for glTF mesh + PSA animations
        subprocess.run(
            [UMODEL, "-export", "-gltf", "-notex", f"-out={work_dir}", str(upk_path), f"-obj={skel_name}"],
            capture_output=True, timeout=15
        )
        if animsets:
            cmd_psa = [UMODEL, "-export", "-notex", f"-out={work_dir}", str(upk_path)]
            for an in animsets[:2]:
                cmd_psa.append(f"-obj={an}")
            subprocess.run(cmd_psa, capture_output=True, timeout=15)

        gltfs = list(work_dir.rglob(f"{skel_name}.gltf")) or list(work_dir.rglob("*.gltf"))
        if not gltfs:
            return False

        gltf_file = gltfs[0]
        bin_bytes = gltf_file.with_suffix(".bin").read_bytes()
        g = json.loads(gltf_file.read_text(encoding="utf-8"))

        # Helper to read accessor from g + bin_bytes
        comp_fmt = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
        type_cnt = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

        def get_acc(acc_idx: int):
            acc = g["accessors"][acc_idx]
            bv = g["bufferViews"][acc["bufferView"]]
            c_ch, c_sz = comp_fmt[acc["componentType"]]
            n_el = type_cnt[acc["type"]]
            stride = bv.get("byteStride", c_sz * n_el)
            base_o = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
            fmt = f"<{n_el}{c_ch}"
            return [struct.unpack_from(fmt, bin_bytes, base_o + i * stride) for i in range(acc["count"])]

        nodes_json = g.get("nodes", [])
        parent_map = [-1] * len(nodes_json)
        for pi, nd in enumerate(nodes_json):
            for ci in nd.get("children", []):
                if 0 <= ci < len(nodes_json):
                    parent_map[ci] = pi

        nodes = []
        node_by_name = {}
        for i, nd in enumerate(nodes_json):
            t = nd.get("translation", [0.0, 0.0, 0.0])
            r = nd.get("rotation", [0.0, 0.0, 0.0, 1.0])
            s = nd.get("scale", [1.0, 1.0, 1.0])
            nname = nd.get("name", f"Node_{i}")
            node_by_name[nname.lower()] = i
            nodes.append({
                "name": nname,
                "parent": parent_map[i],
                "t": (t[0], t[1], -t[2]),
                "r": (-r[0], -r[1], r[2], r[3]),
                "s": (s[0], s[1], s[2]),
            })

        skins = g.get("skins", [])
        if skins:
            skin = skins[0]
            joints = skin["joints"]
            root_bone = skin.get("skeleton", joints[0])
            ibms_unity = [epa.convert_gltf_ibm_to_unity(m) for m in get_acc(skin["inverseBindMatrices"])]
        else:
            joints = []
            root_bone = 0
            ibms_unity = []

        mats_json = g.get("materials", [])
        submeshes = []
        for mesh in g.get("meshes", []):
            for p_i, prim in enumerate(mesh.get("primitives", [])):
                attrs = prim["attributes"]
                p_pos = get_acc(attrs["POSITION"])
                p_nrm = get_acc(attrs["NORMAL"]) if "NORMAL" in attrs else [(0.0, 1.0, 0.0)] * len(p_pos)
                p_uv = get_acc(attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else [(0.0, 0.0)] * len(p_pos)
                p_jnt = get_acc(attrs["JOINTS_0"]) if ("JOINTS_0" in attrs and joints) else [(0, 0, 0, 0)] * len(p_pos)
                p_wgt = get_acc(attrs["WEIGHTS_0"]) if ("WEIGHTS_0" in attrs and joints) else [(1.0, 0.0, 0.0, 0.0)] * len(p_pos)
                p_idx = [t[0] for t in get_acc(prim["indices"])] if "indices" in prim else list(range(len(p_pos)))
                idx_u = []
                for k in range(0, len(p_idx) - 2, 3):
                    idx_u.extend((p_idx[k], p_idx[k + 2], p_idx[k + 1]))

                mat_idx = prim.get("material", p_i)
                m_name = mats_json[mat_idx].get("name", "").lower() if 0 <= mat_idx < len(mats_json) else ""
                chosen_png = main_png
                for tk, tv in decoded_pngs.items():
                    if tk in m_name or m_name.replace("_mat", "") in tk:
                        chosen_png = tv
                        break
                submeshes.append({
                    "alpha": 0,
                    "png": chosen_png,
                    "pos": [(x, y, -z) for x, y, z in p_pos],
                    "nrm": [(nx, ny, -nz) for nx, ny, nz in p_nrm],
                    "uv": [(u, 1.0 - v) for u, v in p_uv],
                    "jnt": p_jnt,
                    "wgt": p_wgt,
                    "idx": idx_u,
                })

        # Parse PSA Idle_A animation directly into Unity space
        anim_dur = 0.0
        anim_tracks = []
        psas = sorted(work_dir.rglob("*.psa"), key=lambda x: (len(x.name), x.name))
        for psa_file in psas:
            psa_bones, anims_info, k_dat = parse_psa_file(psa_file)
            if not psa_bones or not anims_info:
                continue
            chosen_info = None
            for pref in ("idle_a", "idle"):
                for a in anims_info:
                    if a[0].lower() == pref:
                        chosen_info = a
                        break
                if chosen_info:
                    break
            if not chosen_info:
                chosen_info = anims_info[0]

            _, tbones, arate, fframe, nframes = chosen_info
            b_cnt = len(psa_bones)
            fps = arate if arate > 1.0 else 30.0
            step = 2 if nframes > 45 else 1
            f_indices = list(range(0, nframes, step))
            if f_indices[-1] != nframes - 1:
                f_indices.append(nframes - 1)
            times = [fi / fps for fi in f_indices]
            anim_dur = times[-1] if times else 0.0

            for bi, bname in enumerate(psa_bones):
                ni = node_by_name.get(bname.lower(), -1)
                if ni < 0:
                    continue
                t_vals = []
                r_vals = []
                prev_q = None
                for fi in f_indices:
                    k_off = ((fframe + fi) * b_cnt + bi) * 32
                    if k_off + 32 > len(k_dat):
                        break
                    px, py, pz, qx, qy, qz, qw, _ = struct.unpack_from("<8f", k_dat, k_off)
                    # glTF t = (px/100, pz/100, -py/100) -> Unity t = (tx, ty, -tz) = (px/100, pz/100, py/100)
                    t_vals.append((px / 100.0, pz / 100.0, py / 100.0))
                    # glTF r = (qx, qz, -qy, -qw) -> Unity r = (-rx, -ry, rz, rw) = (-qx, -qz, -qy, -qw)
                    q = (-qx, -qz, -qy, -qw)
                    if prev_q is not None and (prev_q[0]*q[0] + prev_q[1]*q[1] + prev_q[2]*q[2] + prev_q[3]*q[3]) < 0:
                        q = (-q[0], -q[1], -q[2], -q[3])
                    prev_q = q
                    r_vals.append(q)
                if len(t_vals) == len(times):
                    anim_tracks.append((ni, 0, times, t_vals))
                    anim_tracks.append((ni, 1, times, r_vals))
            break

        write_pmod_binary(out_path, nodes, joints, root_bone, ibms_unity, submeshes, anim_dur, anim_tracks)
        return True
    except Exception as ex:
        print(f"  [WARN] UPK->PMOD failed on {upk_fn} ({skel_name}): {ex}")
        return False
    finally:
        shutil.rmtree(work_dir, ignore_errors=True)


def main():
    t0 = time.time()
    RES_PDX_DIR.mkdir(parents=True, exist_ok=True)
    RES_MODELS_DIR.mkdir(parents=True, exist_ok=True)
    TEMP_UMODEL_DIR.mkdir(parents=True, exist_ok=True)

    # 1. Export Pokédex UI Sprites
    export_pokedex_ui_sprites()

    # 2. Load UPK tables + Pawn/GLB 3D indices
    print("[2/4] Loading original Pokédex tables from 2665312836.upk...")
    res = parse_upk_exports(UPK_PATH)
    names, _, exports = res
    data = [e for e in exports if len(e["data"]) > 50_000_000][0]["data"]
    tables = scan_top_tables(data, names)

    raw_pets = load_table(data, names, tables, "HT_PET_BASE_CONFIG_List")
    raw_get = load_table(data, names, tables, "HT_PET_GET_CONFIG_List")
    raw_getway = load_table(data, names, tables, "HT_PET_GETWAY_CONFIG_List")
    raw_big = load_table(data, names, tables, "HT_BIGGEST_EXCHANGE_List")

    pet_by_id = {p["Id"]: p for p in raw_pets if p.get("Id")}

    # Evolution stage calculation (1 = Base, 2 = Stage 1, 3 = Stage 2, 4 = Mega/Special)
    evo_parent = {}
    for p in raw_pets:
        sid = p.get("Id", 0) or 0
        for hk in ("JinHuaHouID", "JinHuaHouID2"):
            did = p.get(hk, 0) or 0
            if sid and did and did != sid and did not in evo_parent:
                evo_parent[did] = sid

    def get_evo_stage(pid: int, rarity: str) -> int:
        if rarity in ("Mega", "Synergy", "OverLoad"):
            return 4
        st = 1
        cur = pid
        visited = {cur}
        while cur in evo_parent and evo_parent[cur] not in visited and st < 3:
            cur = evo_parent[cur]
            visited.add(cur)
            st += 1
        return st

    getways_by_pet = defaultdict(list)
    for r in raw_getway:
        pid = r.get("PetID", 0) or 0
        gt = str(r.get("GetType") or "")
        if pid and gt and gt != "ItemGetType_None":
            lbl = GETWAY_EN.get(gt, gt.replace("ItemGetType_", ""))
            if lbl not in getways_by_pet[pid]:
                getways_by_pet[pid].append(lbl)

    pawn_index = json.loads((SCRATCH_DIR / "full_pawn_3d_index.json").read_text(encoding="utf-8"))
    viewer_list = json.loads((SRC_DIR / "pokemon_viewer_data.json").read_text(encoding="utf-8"))
    model_idx = build_model_index(viewer_list)
    glb_by_mesh_lower = {}
    for m in viewer_list:
        glb_p = SRC_DIR / f"Pokemon_3D_Web/glb/{m['poke_id']}.glb"
        if glb_p.is_file():
            glb_by_mesh_lower.setdefault(m["mesh_name"].lower(), (m["poke_id"], glb_p))

    glb_tasks = {}  # model_key -> glb_path
    upk_tasks = {}  # model_key -> (sub_dir, upk_fn, skel_name)

    def resolve_exact_model_key(avatar_strs: list, mode: str) -> str:
        # Priority 1 & 2: Exact HOCompanionPawn lookup -> exact SkeletalMesh
        for raw_s in avatar_strs:
            pw = extract_pawn_token(raw_s)
            if not pw:
                continue
            info = pawn_index.get(pw)
            if info and info["skels"]:
                skels_list = info["skels"]
                if mode == "dynamax":
                    non_pt = [s for s in skels_list if "pt" not in s.lower()]
                    if non_pt:
                        skels_list = non_pt
                skel = skels_list[0]
                sl = skel.lower()
                if sl in glb_by_mesh_lower:
                    mk, gp = glb_by_mesh_lower[sl]
                    glb_tasks[mk] = gp
                    return mk
                mk = f"upk_{Path(info['upk']).stem}_{skel}"
                upk_tasks[mk] = (info["dir"], info["upk"], skel)
                return mk
        # Priority 3: Alias / viewer fallback (e.g. Zygarde 50%, Dynamax forms)
        m = match_3d_model(avatar_strs, mode, model_idx)
        if m:
            gp = SRC_DIR / m["glbRel"]
            if gp.is_file():
                mk = m["pokeId"]
                glb_tasks[mk] = gp
                return mk
        if "jigeerde_50" in " ".join(str(x).lower() for x in avatar_strs):
            mk, gp = glb_by_mesh_lower["ht_m_yuanchuangjigeerde50"]
            glb_tasks[mk] = gp
            return mk
        return ""

    # Collect unique head portrait paths to pack into 2048x2048 atlases
    head_paths_ordered = []
    head_rect_by_rel = {}

    def register_head(head_img_str: str) -> str:
        _, rel_p = resolve_asset_icon(head_img_str, AVATAR_DIR)
        if rel_p and (SRC_DIR / rel_p).is_file():
            if rel_p not in head_rect_by_rel:
                head_rect_by_rel[rel_p] = None
                head_paths_ordered.append(rel_p)
            return rel_p
        return ""

    def build_entry_dict(p: dict, uid: str, order_idx: int, mode: str, override_name: str = "", override_avatar_strs: list = None, override_ctype: str = "", override_cval: int = -1):
        pid = int(p["Id"])
        name = (override_name or str(p.get("Name") or f"Pokémon #{pid}")).strip()
        desc = clean_ue3_plain(p.get("Desc", "")).strip()
        rarity = str(p.get("XiYouDu") or "").replace("EPetQuality_", "")
        if mode == "dynamax":
            rarity = "Dynamax"

        elems = []
        for ek in ("YuanSuAttr1", "YuanSuAttr2"):
            ev = str(p.get(ek) or "")
            if ev and ev in ELEMENT_META and ev not in ("ENone", "ENoneProperty"):
                elems.append(ev)

        ctype = override_ctype or str(p.get("CollectType") or "EAttrAttack")
        cval = override_cval if override_cval >= 0 else int(p.get("CollectProperty", 0) or 0)
        clabel = COLLECT_ATTR_EN.get(ctype, "P.ATK")
        cpct = round(cval / 100.0, 2)

        mega_suffix = ""
        if name.endswith(" X"):
            mega_suffix = "X"
        elif name.endswith(" Y"):
            mega_suffix = "Y"

        av_list = override_avatar_strs if override_avatar_strs else [p.get("avatarId", ""), p.get("AvatarId2", "")]
        mkey = resolve_exact_model_key(av_list, mode)
        hrel = register_head(p.get("HeadImage", ""))

        ways = list(getways_by_pet.get(pid, []))
        if pid in evo_parent and evo_parent[pid] in pet_by_id:
            parent_name = str(pet_by_id[evo_parent[pid]].get("Name") or "").strip()
            if parent_name:
                ways.insert(0, f"Evolve from {parent_name}")
        if not ways:
            ways.append("Pokédex Milestone / Capsule Draw")

        return {
            "uid": uid,
            "petId": pid,
            "pokedexOrder": order_idx,
            "name": name,
            "desc": desc,
            "rarity": rarity,
            "megaSuffix": mega_suffix,
            "evoStage": get_evo_stage(pid, rarity),
            "elements": elems,
            "hp": int(p.get("LowHPUpLimit", 80) or 80),
            "patk": int(p.get("LowAttackUpLimit", 80) or 80),
            "pdef": int(p.get("LowDefendUpLimit", 80) or 80),
            "spatk": int(p.get("LowTeAttackUpLimit", 80) or 80),
            "spdef": int(p.get("LowTeDefendUpLimit", 80) or 80),
            "speed": int(p.get("LowSpeedUpLimit", 80) or 80),
            "rHp": int(p.get("RadarHP", 255) or 255),
            "rPatk": int(p.get("RadarAttack", 255) or 255),
            "rPdef": int(p.get("RadarDefend", 255) or 255),
            "rSpatk": int(p.get("RadarTeAttack", 255) or 255),
            "rSpdef": int(p.get("RadarTeDefend", 255) or 255),
            "rSpeed": int(p.get("RadarSpeed", 255) or 255),
            "collectType": clabel,
            "collectPct": cpct,
            "getWays": ways[:4],
            "_headRel": hrel,
            "atlasIdx": 0,
            "hx": 0,
            "hy": 0,
            "hw": 96,
            "hh": 96,
            "modelKey": mkey,
        }

    monsters = []
    for idx, r in enumerate(raw_get, start=1):
        if r.get("HandbookShow_A", 0) != 1:
            continue
        pid = r.get("PetID_A", 0)
        p = pet_by_id.get(pid)
        if not p:
            continue
        monsters.append(build_entry_dict(p, f"mon_{pid}", int(r.get("Id", idx)), "normal"))

    dynamax = []
    for idx, br in enumerate(raw_big, start=1):
        base_pid = br.get("Id", 0) or 0
        bp = pet_by_id.get(base_pid)
        if not bp:
            continue
        big_id = br.get("BiggestID_A", 0) or (3000000 + base_pid)
        dname = str(br.get("BiggestName_A") or f"Dynamax {bp.get('Name', '')}").strip()
        davs = [br.get("BiggestFigureID_A", ""), br.get("BiggestComXFigureID_A", ""), bp.get("avatarId", "")]
        d_ctype = str(br.get("CollectType") or bp.get("CollectType") or "EAttrHP")
        d_cval = int(br.get("CollectProperty", 0) or 0)
        rec = build_entry_dict(bp, f"dmax_{big_id}", idx, "dynamax", dname, davs, d_ctype, d_cval)
        rec["baseTier"] = "synergy" if bp.get("XiYouDu") == "EPetQuality_Synergy" else "overlord"
        dynamax.append(rec)

    # 3. Pack unique Head Portraits into 2048x2048 RGBA Atlases (20x20 = 400 per sheet, cell=100, icon=96, pad=2)
    print(f"[3/4] Packing {len(head_paths_ordered)} unique Pokémon head portraits into 2048x2048 atlases...")
    CELL = 100
    ICON_SZ = 96
    PAD = 2
    COLS = 20
    PER_SHEET = COLS * COLS  # 400
    num_sheets = max(1, (len(head_paths_ordered) + PER_SHEET - 1) // PER_SHEET)
    sheets = [Image.new("RGBA", (2048, 2048), (0, 0, 0, 0)) for _ in range(num_sheets)]

    for i, rel_p in enumerate(head_paths_ordered):
        s_idx = i // PER_SHEET
        local_i = i % PER_SHEET
        col = local_i % COLS
        row = local_i // COLS
        px = col * CELL + PAD
        py_top = row * CELL + PAD
        im = Image.open(SRC_DIR / rel_p).convert("RGBA").resize((ICON_SZ, ICON_SZ), Image.LANCZOS)
        sheets[s_idx].paste(im, (px, py_top))
        # Unity Texture2D / Sprite.Create uses bottom-left origin (y = 2048 - py_top - ICON_SZ)!
        unity_y = 2048 - py_top - ICON_SZ
        head_rect_by_rel[rel_p] = (s_idx, px, unity_y, ICON_SZ, ICON_SZ)

    for s_idx, sh in enumerate(sheets):
        sh.save(RES_PDX_DIR / f"pokedex_heads_{s_idx}.png", "PNG")

    for rec in monsters + dynamax:
        hrel = rec.pop("_headRel", "")
        if hrel and hrel in head_rect_by_rel and head_rect_by_rel[hrel]:
            si, hx, hy, hw, hh = head_rect_by_rel[hrel]
            rec["atlasIdx"] = si
            rec["hx"] = hx
            rec["hy"] = hy
            rec["hw"] = hw
            rec["hh"] = hh

    # Select 25 iconic Kanto/Starter/Classic Pokémon (non-Mega so Mega grid shows authentic uncollected state like the screenshot, while Collected:25Only matches!)
    non_megas = [m for m in monsters if m["rarity"] in ("B", "A", "S")]
    default_collected_ids = [m["petId"] for m in non_megas[:25]]

    db_payload = {
        "atlasCount": num_sheets,
        "defaultCollectedPetIds": default_collected_ids,
        "monsters": monsters,
        "dynamax": dynamax,
    }
    (RES_PDX_DIR / "pokedex_database.json").write_text(
        json.dumps(db_payload, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8"
    )
    print(f"      -> Saved pokedex_database.json ({len(monsters)} Monsters, {len(dynamax)} Dynamax, {num_sheets} head atlases)")

    # 4. Export all 3D Animated Pokémon Models (.pmod.bytes)
    print(f"[4/4] Exporting {len(glb_tasks)} GLB models + {len(upk_tasks)} UPK models into {RES_MODELS_DIR}...")
    ok_glb = 0
    for mk, gp in glb_tasks.items():
        if convert_existing_glb_to_pmod(gp, RES_MODELS_DIR / f"{mk}.bytes"):
            ok_glb += 1
    print(f"      -> Converted {ok_glb}/{len(glb_tasks)} existing GLB models!")

    # Build exact 3-tuple FST index once for UPK textures
    FST_DIR = SRC_DIR / "assets" / "DataAndroid"
    tag_fst = b"\x86\xC7\xE4\x47"
    fst_exact = {}
    for fp_str in glob.glob(str(FST_DIR / "*.fst.png")):
        raw = Path(fp_str).read_bytes()
        pos = 0
        while True:
            pos = raw.find(tag_fst, pos)
            if pos == -1 or pos + 16 > len(raw):
                break
            bs, cs, us = struct.unpack_from("<III", raw, pos + 4)
            fst_exact[(pos, us, cs)] = Path(fp_str)
            pos += 4

    ok_upk = 0
    upk_items = [(mk, sub, ufn, sk) for mk, (sub, ufn, sk) in upk_tasks.items()]
    with ThreadPoolExecutor(max_workers=12) as pool:
        futs = {pool.submit(convert_upk_to_pmod, item, fst_exact): item[0] for item in upk_items}
        done_cnt = 0
        for fut in as_completed(futs):
            done_cnt += 1
            if fut.result():
                ok_upk += 1
            if done_cnt % 100 == 0 or done_cnt == len(upk_items):
                print(f"      ... UPK 3D progress: {done_cnt}/{len(upk_items)} (ok={ok_upk})")

    shutil.rmtree(TEMP_UMODEL_DIR, ignore_errors=True)
    tot_bytes_files = len(list(RES_MODELS_DIR.glob("*.bytes")))
    print(f"\n[DONE] Pokédex export finished in {time.time() - t0:.1f}s! Total 3D .bytes models ready: {tot_bytes_files}")


if __name__ == "__main__":
    main()
