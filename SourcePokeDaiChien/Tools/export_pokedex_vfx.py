# -*- coding: utf-8 -*-
"""
Export 100% Authentic Per-Pokémon Idle VFX (PawnMeshParticle + SkeletalMeshSockets +
UE3 ParticleSystems + Decoded VFX Textures + VFX StaticMeshes) from Pokedaichien into Unity.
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
from collections import Counter, defaultdict
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path
from PIL import Image

SRC_DIR = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
DST_ROOT = Path(r"D:\SourcesPokeMaster")
RES_PDX_DIR = DST_ROOT / "Assets" / "Resources" / "Pokedex"
RES_MODELS_DIR = RES_PDX_DIR / "Models"
RES_VFX_DIR = RES_PDX_DIR / "VFX"
RES_VFX_TEX_DIR = RES_VFX_DIR / "Textures"
RES_VFX_MESH_DIR = RES_VFX_DIR / "Meshes"
SCRATCH_DIR = Path(r"C:\Users\Admin\.gemini\antigravity\brain\19ff0aad-4fa9-4944-83ae-f6a5d85ce3a1\scratch")
TMP_MESH_DIR = SCRATCH_DIR / "_tmp_vfx_meshes"
UMODEL = r"C:\Tools\umodel\umodel_64.exe"

sys.path.insert(0, str(SRC_DIR))
sys.path.insert(0, str(DST_ROOT / "Tools"))
import texture2ddecoder
from build_pokemon_real_skill_vfx import read_props, skip_struct_props
from decrypt_story_and_quests import UPK_PATH, load_table, scan_top_tables, read_fstr
from decrypt_pokedex_special import extract_pawn_token

DUMMY_SOLID_TEXS = {"bai", "black", "white", "01010101010111"}
DISTORTION_NORMAL_TEXS = {
    "t_fx_move_001", "t_fx_move_004", "ef_spot001_n", "ef_ring_003_n",
    "ef_halo008_n", "ef_radial023_n", "ef_glow_flair041_n2",
}
GENERIC_COLLIDING_NAMES = {
    "001", "002", "003", "004", "005", "1", "2", "3", "4", "5", "6", "7", "8", "9",
    "di", "di2", "m_mianpian", "s_fx_plane", "s_fx_chongwujiemian_b", "guiji2",
    "circle2", "qunzi", "toufa", "shikuai_m", "lk_02",
}


def read_fname(vb: bytes, names: list) -> str:
    if not vb or len(vb) < 4:
        return ""
    ni = struct.unpack_from("<i", vb, 0)[0]
    num = struct.unpack_from("<i", vb, 4)[0] if len(vb) >= 8 else 0
    if not (0 <= ni < len(names)):
        return ""
    base = names[ni]
    return f"{base}_{num - 1}" if num > 0 else base


def parse_upk_exports_full(upk_path: Path):
    """Parse UPK names, imports, and exports including FName instance numbers (name_num > 0 -> name_{num-1})."""
    raw = upk_path.read_bytes()
    if len(raw) < 120 or struct.unpack_from("<I", raw, 0)[0] != 0x9E2A83C1:
        return None
    name_count, name_offset, exp_count, exp_offset, imp_count, imp_offset = struct.unpack("<IIIIII", raw[25:49])
    chunk_count = struct.unpack("<I", raw[113:117])[0]
    if chunk_count == 0 or chunk_count > 1000:
        full = raw
    else:
        full = bytearray(raw[:name_offset])
        pos = 117
        for _ in range(chunk_count):
            u_off, u_sz, c_off, c_sz = struct.unpack("<IIII", raw[pos:pos + 16])
            pos += 16
            tag, blk_sz, c_sum, u_sum = struct.unpack("<IIII", raw[c_off:c_off + 16])
            num_blks = (u_sum + blk_sz - 1) // blk_sz
            bpos = c_off + 16 + num_blks * 8
            for _ in range(num_blks):
                bc_sz, _ = struct.unpack("<II", raw[c_off + 16 + _ * 8:c_off + 24 + _ * 8])
                full.extend(zlib.decompress(raw[bpos:bpos + bc_sz]))
                bpos += bc_sz

    pos = name_offset
    names = []
    for _ in range(name_count):
        slen = struct.unpack("<i", full[pos:pos + 4])[0]
        pos += 4
        if slen < 0:
            s = full[pos:pos + (-slen) * 2].decode("utf-16le", errors="ignore").rstrip("\x00")
            pos += (-slen) * 2
        else:
            s = full[pos:pos + slen - 1].decode("latin1", errors="ignore") if slen > 0 else ""
            pos += max(0, slen)
        pos += 8
        names.append(s)

    def fmt_fname(idx: int, num: int) -> str:
        base = names[idx] if 0 <= idx < len(names) else "?"
        return f"{base}_{num - 1}" if num > 0 else base

    pos = imp_offset
    imports = []
    for _ in range(imp_count):
        obj_name_idx, obj_name_num = struct.unpack_from("<ii", full, pos + 20)
        pos += 28
        imports.append(fmt_fname(obj_name_idx, obj_name_num))

    pos = exp_offset
    exports = []
    for i in range(exp_count):
        cls_idx, _, pkg_idx, obj_name_idx, obj_name_num, _ = struct.unpack("<iiiiii", full[pos:pos + 24])
        ser_sz, ser_off = struct.unpack("<ii", full[pos + 32:pos + 40])
        pos += 40
        _, net_cnt = struct.unpack("<ii", full[pos:pos + 8])
        pos += 8 + net_cnt * 4 + 20
        cname = imports[-cls_idx - 1] if cls_idx < 0 and (-cls_idx - 1) < len(imports) else "Class"
        oname = fmt_fname(obj_name_idx, obj_name_num)
        exports.append({
            "idx": i + 1,
            "cls": cname,
            "name": oname,
            "outer": pkg_idx,
            "data": bytes(full[ser_off:ser_off + ser_sz]),
        })
    return names, imports, exports


def sanitize_key(name: str) -> str:
    return re.sub(r"[^A-Za-z0-9_\-]", "_", name).strip("_") or "unnamed"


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


def decode_upk_tex_png(tex_e: dict, names: list, fst_exact: dict, max_dim: int = 512) -> bytes:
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
        if flag == 3 and sx in (16, 32, 64, 128, 256, 512, 1024) and sy in (16, 32, 64, 128, 256, 512, 1024):
            if u_sz not in ((sx * sy) // 2, sx * sy, sx * sy * 4):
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
            elif u_sz == sx * sy:
                im = Image.frombytes("RGBA", (sx, sy), texture2ddecoder.decode_bc3(rgb_bytes, sx, sy), "raw", "BGRA")
            else:
                im = Image.frombytes("RGBA", (sx, sy), rgb_bytes, "raw", "BGRA")
            if sx > max_dim or sy > max_dim:
                im.thumbnail((max_dim, max_dim), Image.LANCZOS)
            buf = io.BytesIO()
            im.save(buf, format="PNG")
            return buf.getvalue()
        elif flag == 1 and sx in (16, 32, 64, 128, 256, 512) and sy in (16, 32, 64, 128, 256, 512):
            if u_sz == (sx * sy) // 2 or u_sz == sx * sy or u_sz == sx * sy * 4:
                inline_off = pos + sp + 24
                if inline_off + u_sz <= len(d):
                    raw_mip = d[inline_off : inline_off + u_sz]
                    if u_sz == (sx * sy) // 2:
                        im = Image.frombytes("RGBA", (sx, sy), texture2ddecoder.decode_bc1(raw_mip, sx, sy), "raw", "BGRA")
                    elif u_sz == sx * sy:
                        im = Image.frombytes("RGBA", (sx, sy), texture2ddecoder.decode_bc3(raw_mip, sx, sy), "raw", "BGRA")
                    else:
                        im = Image.frombytes("RGBA", (sx, sy), raw_mip, "raw", "BGRA")
                    if sx > max_dim or sy > max_dim:
                        im.thumbnail((max_dim, max_dim), Image.LANCZOS)
                    buf = io.BytesIO()
                    im.save(buf, format="PNG")
                    return buf.getvalue()
    return b""


def parse_raw_dist(raw_bytes: bytes, names: list, num_ch: int = 1):
    """
    Decode UE3 FRawDistribution (Float or Vector).
    Returns dict: { 'op': 1|2, 'min': [...], 'max': [...], 'curve': [[...], ...] } or None.
    """
    sub = read_props(raw_bytes, names, 0)
    if "LookupTable" not in sub:
        return None
    vb = sub["LookupTable"][1]
    if len(vb) < 8:
        return None
    vcnt = struct.unpack_from("<i", vb, 0)[0]
    if vcnt < 3 or 4 + vcnt * 4 > len(vb):
        return None
    vals = struct.unpack_from(f"<{vcnt}f", vb, 4)
    op = 1
    if "Op" in sub and isinstance(sub["Op"], tuple) and len(sub["Op"][1]) >= 1:
        op = sub["Op"][1][0]
    chunk = num_ch * (2 if op == 2 else 1)
    if "LookupTableChunkSize" in sub and isinstance(sub["LookupTableChunkSize"], tuple) and len(sub["LookupTableChunkSize"][1]) >= 1:
        c = sub["LookupTableChunkSize"][1][0]
        if c > 0:
            chunk = c

    entries_raw = vals[2:]
    n_ent = len(entries_raw) // max(1, chunk)
    if n_ent <= 0:
        return None

    if op == 2 and chunk == num_ch * 2:
        # Uniform random between two vectors/floats
        v0 = list(entries_raw[0 : num_ch])
        v1 = list(entries_raw[num_ch : num_ch * 2])
        mn = [min(a, b) for a, b in zip(v0, v1)]
        mx = [max(a, b) for a, b in zip(v0, v1)]
        return {"op": 2, "min": mn, "max": mx, "curve": [mn, mx]}
    else:
        # Constant or curve sampled uniformly over [0, 1]
        samples = [list(entries_raw[i * chunk : i * chunk + num_ch]) for i in range(n_ent)]
        mn = [min(s[c] for s in samples) for c in range(num_ch)]
        mx = [max(s[c] for s in samples) for c in range(num_ch)]
        return {"op": 1, "min": mn, "max": mx, "curve": samples}


def sample_curve_5(samples: list, ch: int = 1):
    """Linearly interpolate a UE3 lookup curve at 5 evenly-spaced keys: t = 0.0, 0.25, 0.50, 0.75, 1.0."""
    n = len(samples)
    if n == 0:
        return [1.0] * 5 if ch == 1 else [[1.0] * ch for _ in range(5)]
    if n == 1:
        v = samples[0]
        return [round(v[0], 3)] * 5 if ch == 1 else [[round(x, 3) for x in v] for _ in range(5)]
    ts = (0.0, 0.25, 0.50, 0.75, 1.0)
    out = []
    for t in ts:
        pos = t * (n - 1)
        i0 = int(math.floor(pos))
        i1 = min(n - 1, i0 + 1)
        frac = pos - i0
        if ch == 1:
            val = samples[i0][0] * (1.0 - frac) + samples[i1][0] * frac
            out.append(round(val, 3))
        else:
            vec = [round(samples[i0][c] * (1.0 - frac) + samples[i1][c] * frac, 3) for c in range(ch)]
            out.append(vec)
    return out


def parse_struct_array(raw_bytes: bytes, names: list, exp_by_idx: dict, imps: list):
    if len(raw_bytes) < 4:
        return []
    cnt = struct.unpack_from("<i", raw_bytes, 0)[0]
    pos = 4
    items = []
    nlen = len(names)
    for _ in range(cnt):
        it = {}
        while pos + 8 <= len(raw_bytes):
            ni, _ = struct.unpack_from("<ii", raw_bytes, pos)
            pos += 8
            if not (0 <= ni < nlen) or names[ni] == "None":
                break
            pname = names[ni]
            if pos + 16 > len(raw_bytes):
                break
            ti, _, sz, _ = struct.unpack_from("<iiii", raw_bytes, pos)
            pos += 16
            pt = names[ti] if 0 <= ti < nlen else "?"
            if pt in ("StructProperty", "ByteProperty"):
                pos += 8
            elif pt == "BoolProperty":
                it[pname] = bool(raw_bytes[pos]) if pos < len(raw_bytes) else False
                pos += 1
                continue
            if pos + sz > len(raw_bytes):
                break
            vb = raw_bytes[pos : pos + sz]
            pos += sz
            if pt == "NameProperty" and len(vb) >= 4:
                it[pname] = read_fname(vb, names)
            elif pt == "ObjectProperty" and len(vb) >= 4:
                ref = struct.unpack_from("<i", vb, 0)[0]
                if ref > 0 and ref in exp_by_idx:
                    it[pname] = (exp_by_idx[ref]["cls"], exp_by_idx[ref]["name"], ref)
                elif ref < 0 and -ref <= len(imps):
                    it[pname] = ("Import", str(imps[-ref - 1]), ref)
            elif pt == "FloatProperty" and len(vb) >= 4:
                it[pname] = round(struct.unpack_from("<f", vb, 0)[0], 4)
            elif pt == "IntProperty" and len(vb) >= 4:
                it[pname] = struct.unpack_from("<i", vb, 0)[0]
        items.append(it)
    return items


def read_pmod_bone_names(pmod_path: Path) -> set:
    if not pmod_path.is_file():
        return set()
    data = pmod_path.read_bytes()
    off = 4
    _, ncnt = struct.unpack_from("<II", data, off)
    off += 8
    out = set()
    for _ in range(ncnt):
        slen, = struct.unpack_from("<H", data, off)
        off += 2
        nname = data[off : off + slen].decode("utf-8", "replace")
        off += slen + 4 + 12 + 16 + 12
        out.add(nname.lower())
    return out


def ue3_rot_to_unity_euler(pitch_u: int, yaw_u: int, roll_u: int):
    # UE3 FRotator: 65536 = 360 deg. (Pitch=Y, Yaw=Z, Roll=X) -> Unity (X, Y, Z)
    k = 360.0 / 65536.0
    p = pitch_u * k
    y = yaw_u * k
    r = roll_u * k
    return [round(p, 2), round(-y, 2), round(-r, 2)]


def extract_particle_system(ps_exp: dict, names: list, imps: list, exp_by_idx: dict, upk_rel: str,
                            needed_textures: dict, needed_meshes: dict, resolve_import_mat=None):
    gp = lambda e: read_props(e["data"], names, 4) or read_props(e["data"], names, 0)
    ps_p = gp(ps_exp)
    if "Emitters" not in ps_p:
        return None
    eb = ps_p["Emitters"][1]
    if len(eb) < 4:
        return None
    ec = struct.unpack_from("<i", eb, 0)[0]
    emitters_out = []

    for ei in range(min(ec, 24)):
        if 4 + ei * 4 + 4 > len(eb):
            break
        em = exp_by_idx.get(struct.unpack_from("<i", eb, 4 + ei * 4)[0])
        if not em:
            continue
        ep = gp(em)
        if "LODLevels" not in ep or len(ep["LODLevels"][1]) < 8:
            continue
        lod = exp_by_idx.get(struct.unpack_from("<i", ep["LODLevels"][1], 4)[0])
        if not lod:
            continue
        lp = gp(lod)
        if lp.get("bEnabled", True) is False:
            continue

        # Skip ribbon emitters and resolve StaticMesh (both exported and imported) — NEVER fall back to 2D sprite!
        is_mesh = False
        mesh_name = ""
        if "TypeDataModule" in lp and len(lp["TypeDataModule"][1]) >= 4:
            td = exp_by_idx.get(struct.unpack_from("<i", lp["TypeDataModule"][1], 0)[0])
            if td:
                if td["cls"] == "ParticleModuleTypeDataMesh":
                    is_mesh = True
                    tp = gp(td)
                    if "Mesh" in tp and len(tp["Mesh"][1]) >= 4:
                        smr = struct.unpack_from("<i", tp["Mesh"][1], 0)[0]
                        if smr > 0 and smr in exp_by_idx:
                            sm_exp = exp_by_idx[smr]
                            base_mk = sanitize_key(sm_exp["name"])
                            if base_mk.lower() in GENERIC_COLLIDING_NAMES or (base_mk in needed_meshes and needed_meshes[base_mk] != (upk_rel, sm_exp["name"])):
                                mesh_name = f"{Path(upk_rel).stem}_{base_mk}"
                            else:
                                mesh_name = base_mk
                            needed_meshes[mesh_name] = (upk_rel, sm_exp["name"])
                        elif smr < 0 and -smr <= len(imps):
                            iname = str(imps[-smr - 1])
                            if iname:
                                mesh_name = sanitize_key(iname)
                                needed_meshes.setdefault(mesh_name, ("__IMPORT__", iname))
                    if not mesh_name:
                        continue
                elif "Ribbon" in td["cls"] or "Trail" in td["cls"]:
                    continue

        # RequiredModule -> Material, SubUV, LocalSpace, Duration
        rm = exp_by_idx.get(struct.unpack_from("<i", lp["RequiredModule"][1], 0)[0]) if "RequiredModule" in lp else None
        rp = gp(rm) if rm else {}
        local_space = bool(rp.get("bUseLocalSpace", False))
        sub_h = struct.unpack_from("<i", rp["SubImages_Horizontal"][1], 0)[0] if "SubImages_Horizontal" in rp else 1
        sub_v = struct.unpack_from("<i", rp["SubImages_Vertical"][1], 0)[0] if "SubImages_Vertical" in rp else 1
        sub_h = max(1, min(16, sub_h))
        sub_v = max(1, min(16, sub_v))
        em_dur = struct.unpack_from("<f", rp["EmitterDuration"][1], 0)[0] if "EmitterDuration" in rp else 1.0
        if not (0.05 <= em_dur <= 20.0):
            em_dur = 1.0
        sa_str = ""
        if "ScreenAlignment" in rp and len(rp["ScreenAlignment"][1]) >= 4:
            sni = struct.unpack_from("<i", rp["ScreenAlignment"][1], 0)[0]
            if 0 <= sni < len(names) and "velocity" in names[sni].lower():
                sa_str = "vel"

        # Material parsing (resolve both local export and imported MaterialInstanceConstant)
        blend = "add"
        base_tex = ""
        mask_tex = ""
        pan_x = 0.0
        pan_y = 0.0
        uv_sx = 1.0
        uv_sy = 1.0

        if "Material" in rp and len(rp["Material"][1]) >= 4:
            mr = struct.unpack_from("<i", rp["Material"][1], 0)[0]
            me = exp_by_idx.get(mr) if mr > 0 else None
            m_names, m_imps, m_exp_by_idx, m_upk_rel = names, imps, exp_by_idx, upk_rel
            if me is None and mr < 0 and -mr <= len(imps) and resolve_import_mat is not None:
                res_m = resolve_import_mat(str(imps[-mr - 1]))
                if res_m:
                    me, m_names, m_imps, m_exp_by_idx, m_upk_rel = res_m

            if me:
                m_gp = lambda e: read_props(e["data"], m_names, 4) or read_props(e["data"], m_names, 0)
                mp = m_gp(me)
                par_name = ""
                if "Parent" in mp and len(mp["Parent"][1]) >= 4:
                    pr = struct.unpack_from("<i", mp["Parent"][1], 0)[0]
                    if pr > 0 and pr in m_exp_by_idx:
                        par_name = m_exp_by_idx[pr]["name"]
                    elif pr < 0 and -pr <= len(m_imps):
                        par_name = str(m_imps[-pr - 1])
                pl = (par_name + " " + me["name"]).lower()
                if "add" in pl:
                    blend = "add"
                elif any(w in pl for w in ("trans", "tran", "mask", "blend", "alpha")):
                    blend = "alpha"
                else:
                    blend = "add"

                def register_local_tex(te_obj):
                    if "flattened" in te_obj["name"].lower():
                        return ""
                    base_tk = sanitize_key(te_obj["name"])
                    if base_tk.lower() in GENERIC_COLLIDING_NAMES or (base_tk in needed_textures and needed_textures[base_tk] != (m_upk_rel, te_obj["name"])):
                        tk = f"{Path(m_upk_rel).stem}_{base_tk}"
                    else:
                        tk = base_tk
                    needed_textures[tk] = (m_upk_rel, te_obj["name"])
                    return tk

                def get_tex_ref(prop_key):
                    if prop_key not in mp or not isinstance(mp[prop_key], tuple) or len(mp[prop_key][1]) < 4:
                        return ""
                    tr = struct.unpack_from("<i", mp[prop_key][1], 0)[0]
                    if tr > 0 and tr in m_exp_by_idx and m_exp_by_idx[tr]["cls"] == "Texture2D":
                        return register_local_tex(m_exp_by_idx[tr])
                    if tr < 0 and -tr <= len(m_imps):
                        iname = str(m_imps[-tr - 1])
                        if iname and "flattened" not in iname.lower():
                            tk = sanitize_key(iname)
                            needed_textures.setdefault(tk, ("__IMPORT__", iname))
                            return tk
                    return ""

                t_base = get_tex_ref("MobileBaseTexture")
                t_detail = get_tex_ref("MobileDetailTexture")
                t_mask = get_tex_ref("MobileMaskTexture")
                t_emi = get_tex_ref("MobileEmissiveTexture")

                base_is_dummy = (not t_base) or (t_base.lower() in DUMMY_SOLID_TEXS)
                detail_ok = bool(t_detail) and (t_detail.lower() not in DUMMY_SOLID_TEXS)
                mask_ok = bool(t_mask) and (t_mask.lower() not in DUMMY_SOLID_TEXS)
                emi_ok = bool(t_emi) and (t_emi.lower() not in DUMMY_SOLID_TEXS)

                if base_is_dummy and detail_ok:
                    base_tex = t_detail
                    mask_tex = t_mask if (mask_ok and t_mask != base_tex) else ""
                elif base_is_dummy and emi_ok:
                    base_tex = t_emi
                    mask_tex = t_mask if (mask_ok and t_mask != base_tex) else ""
                elif base_is_dummy and mask_ok:
                    base_tex = t_mask
                    mask_tex = ""
                elif not base_is_dummy:
                    base_tex = t_base
                    if detail_ok and t_detail != base_tex:
                        mask_tex = t_mask if (mask_ok and t_mask != base_tex) else t_detail
                    elif mask_ok and t_mask != base_tex:
                        mask_tex = t_mask

                # Also check TextureParameterValues on MaterialInstanceConstant
                if (not base_tex or base_tex.lower() in DUMMY_SOLID_TEXS) and "TextureParameterValues" in mp:
                    tpv = parse_struct_array(mp["TextureParameterValues"][1], m_names, m_exp_by_idx, m_imps)
                    for tv in tpv:
                        pv = tv.get("ParameterValue")
                        if isinstance(pv, tuple) and len(pv) >= 3:
                            pcls, pname, pidx = pv
                            if pcls == "Texture2D" and pidx in m_exp_by_idx and pname.lower() not in DUMMY_SOLID_TEXS:
                                base_tex = register_local_tex(m_exp_by_idx[pidx])
                                if base_tex:
                                    break
                            elif pcls == "Import" and pname and pname.lower() not in DUMMY_SOLID_TEXS and "flattened" not in pname.lower():
                                tk = sanitize_key(pname)
                                needed_textures.setdefault(tk, ("__IMPORT__", pname))
                                base_tex = tk
                                break

                # Fallback: scan material bytes for non-dummy Texture2D export refs
                if not base_tex or base_tex.lower() in DUMMY_SOLID_TEXS:
                    for te in m_exp_by_idx.values():
                        if te["cls"] == "Texture2D" and "flattened" not in te["name"].lower() and te["name"].lower() not in DUMMY_SOLID_TEXS:
                            if struct.pack("<i", te["idx"]) in me["data"]:
                                base_tex = register_local_tex(te)
                                break

                if "MobilePannerSpeedX" in mp and len(mp["MobilePannerSpeedX"][1]) >= 4:
                    pan_x = round(struct.unpack_from("<f", mp["MobilePannerSpeedX"][1], 0)[0], 3)
                if "MobilePannerSpeedY" in mp and len(mp["MobilePannerSpeedY"][1]) >= 4:
                    pan_y = round(struct.unpack_from("<f", mp["MobilePannerSpeedY"][1], 0)[0], 3)
                if "MobileFixedScaleX" in mp and len(mp["MobileFixedScaleX"][1]) >= 4:
                    uv_sx = round(struct.unpack_from("<f", mp["MobileFixedScaleX"][1], 0)[0], 3)
                if "MobileFixedScaleY" in mp and len(mp["MobileFixedScaleY"][1]) >= 4:
                    uv_sy = round(struct.unpack_from("<f", mp["MobileFixedScaleY"][1], 0)[0], 3)
                if not (0.05 <= abs(uv_sx) <= 20.0): uv_sx = 1.0
                if not (0.05 <= abs(uv_sy) <= 20.0): uv_sy = 1.0

        # Never emit a 2D sprite quad with an empty, solid-white/black dummy, or screen-space normal/refraction texture!
        bt_low = base_tex.lower() if base_tex else ""
        if not is_mesh:
            if not bt_low or bt_low in DUMMY_SOLID_TEXS or bt_low in DISTORTION_NORMAL_TEXS or bt_low.endswith(("_n", "_n2", "_normal")):
                continue

        # SpawnModule -> Rate & BurstList (respecting UE3 CDO default Rate when "Rate" is omitted!)
        rate = 0.0
        burst = 0
        bursts_flat = []
        has_explicit_rate = False
        if "SpawnModule" in lp and len(lp["SpawnModule"][1]) >= 4:
            sm = exp_by_idx.get(struct.unpack_from("<i", lp["SpawnModule"][1], 0)[0])
            if sm:
                sp = gp(sm)
                if "Rate" in sp:
                    rd = parse_raw_dist(sp["Rate"][1], names, 1)
                    if rd is not None:
                        has_explicit_rate = True
                        rate = max(0.0, rd["max"][0])
                if "BurstList" in sp and len(sp["BurstList"][1]) >= 4:
                    bl = parse_struct_array(sp["BurstList"][1], names, exp_by_idx, imps)
                    for b in bl:
                        c = b.get("Count", 0)
                        t = float(b.get("Time", 0.0) or 0.0)
                        if isinstance(c, int) and c > 0:
                            burst += c
                            bursts_flat.extend([round(max(0.0, t), 3), min(c, 16)])
        if rate <= 0.0 and burst <= 0 and "SpawnRate" in rp:
            rd = parse_raw_dist(rp["SpawnRate"][1], names, 1)
            if rd and rd["max"][0] > 0.001:
                has_explicit_rate = True
                rate = max(0.0, rd["max"][0])
        if not has_explicit_rate and rate <= 0.0 and burst <= 0:
            # UE3 UParticleModuleSpawn CDO default continuous spawn rate when "Rate" property is unserialized
            if is_mesh:
                rate = 0.0
                burst = 1
                bursts_flat = [0.0, 1]
            else:
                rate = 8.0

        # Skip disabled zero-spawn emitters
        if rate <= 0.001 and burst <= 0:
            continue

        # Modules
        has_lifetime_mod = False
        valid_lifetime = True
        ax_lock = ""
        life_min, life_max = 1.0, 1.5
        size_min = [1.0, 1.0, 1.0] if is_mesh else [0.25, 0.25, 0.25]
        size_max = list(size_min)
        size_curve = [1.0] * 5
        size_curve_x = [1.0] * 5
        size_curve_y = [1.0] * 5
        size_curve_z = [1.0] * 5
        vel_min, vel_max = [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]
        vel_rad = 0.0
        loc_min, loc_max = [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]
        sphere_r = 0.0
        rot_min, rot_max = 0.0, 0.0
        rot_rate_min, rot_rate_max = 0.0, 0.0
        mesh_rot = [0.0, 0.0, 0.0]
        mesh_rot_max = [0.0, 0.0, 0.0]
        mesh_rot_rate = [0.0, 0.0, 0.0]
        mesh_rot_rate_max = [0.0, 0.0, 0.0]
        orbit_off = [0.0, 0.0, 0.0]
        orbit_rate = [0.0, 0.0, 0.0]
        color_curve = [[1.0, 1.0, 1.0] for _ in range(5)]
        alpha_curve = [1.0, 0.85, 0.65, 0.35, 0.0]
        has_color = False
        has_alpha = False

        if "Modules" in lp and len(lp["Modules"][1]) >= 4:
            mb = lp["Modules"][1]
            mc = struct.unpack_from("<i", mb, 0)[0]
            for mi in range(min(mc, 32)):
                if 4 + mi * 4 + 4 > len(mb):
                    break
                md = exp_by_idx.get(struct.unpack_from("<i", mb, 4 + mi * 4)[0])
                if not md:
                    continue
                mcls = md["cls"]
                mp = gp(md)
                # Respect UE3 ParticleModule.bEnabled == False (e.g. disabled MeshRotationRate / StartLocation in HT_FX_gongming_suishen_01!)
                if mp.get("bEnabled", True) is False:
                    continue

                if mcls == "ParticleModuleLifetime":
                    has_lifetime_mod = True
                    d = parse_raw_dist(mp["Lifetime"][1], names, 1) if "Lifetime" in mp else None
                    if not d or d["max"][0] <= 0.001:
                        # UE3 default CDO Lifetime (1.0s) or persistent burst=1 mesh with Lifetime=0
                        life_min = max(0.8, min(10.0, em_dur))
                        life_max = life_min
                    else:
                        life_min = max(0.08, min(10.0, d["min"][0]))
                        life_max = max(life_min, min(10.0, d["max"][0]))

                elif mcls == "ParticleModuleSize" and "StartSize" in mp:
                    d = parse_raw_dist(mp["StartSize"][1], names, 3)
                    if d:
                        if is_mesh:
                            # Mesh emitter StartSize in UE3 is scale factor in (X, Y, Z) -> Unity (X, Z, Y)
                            s0 = [abs(d["min"][0]), abs(d["min"][2]), abs(d["min"][1])]
                            s1 = [abs(d["max"][0]), abs(d["max"][2]), abs(d["max"][1])]
                        else:
                            # Sprite emitter StartSize in UE3 is cm -> Unity meters (/100)
                            s0 = [abs(d["min"][0]) / 100.0, abs(d["min"][1]) / 100.0, abs(d["min"][2]) / 100.0]
                            s1 = [abs(d["max"][0]) / 100.0, abs(d["max"][1]) / 100.0, abs(d["max"][2]) / 100.0]
                        size_min = [round(x, 4) for x in s0]
                        size_max = [round(x, 4) for x in s1]

                elif mcls in ("ParticleModuleSizeMultiplyLife", "ParticleModuleSizeScale") and "LifeMultiplier" in mp:
                    d = parse_raw_dist(mp["LifeMultiplier"][1], names, 3)
                    if d:
                        sc5 = sample_curve_5(d["curve"], 3)
                        # Multiply across stacked SizeMultiplyLife modules AND preserve 3D curves (UE3 X,Z,Y -> Unity X,Y,Z).
                        # For 2D sprites where UE3 only populates X (Y==0 and Z==0), use X directly instead of dividing by 3!
                        sprite_1d = (not is_mesh) and all(abs(sc5[j][1]) < 0.001 and abs(sc5[j][2]) < 0.001 for j in range(5))
                        if not is_mesh and abs(sc5[0][1]) < 0.001 and abs(sc5[0][2]) < 0.001 and abs(sc5[0][0]) > 0.01:
                            sprite_1d = True
                        for k in range(5):
                            ax, ay, az = abs(sc5[k][0]), abs(sc5[k][1]), abs(sc5[k][2])
                            avg = ax if sprite_1d else (ax + ay + az) / 3.0
                            size_curve[k] = round(size_curve[k] * avg, 3)
                            size_curve_x[k] = round(size_curve_x[k] * ax, 3)
                            size_curve_y[k] = round(size_curve_y[k] * az, 3)
                            size_curve_z[k] = round(size_curve_z[k] * ay, 3)

                elif mcls == "ParticleModuleVelocity":
                    if "StartVelocity" in mp:
                        d = parse_raw_dist(mp["StartVelocity"][1], names, 3)
                        if d:
                            # UE3 (x,y,z) cm/s -> Unity (x/100, z/100, y/100) m/s
                            vel_min = [round(d["min"][0] / 100.0, 3), round(d["min"][2] / 100.0, 3), round(d["min"][1] / 100.0, 3)]
                            vel_max = [round(d["max"][0] / 100.0, 3), round(d["max"][2] / 100.0, 3), round(d["max"][1] / 100.0, 3)]
                    if "StartVelocityRadial" in mp:
                        d = parse_raw_dist(mp["StartVelocityRadial"][1], names, 1)
                        if d:
                            vel_rad = round((d["min"][0] + d["max"][0]) * 0.5 / 100.0, 3)

                elif mcls in ("ParticleModuleLocation", "ParticleModuleLocation_Seeded") and "StartLocation" in mp:
                    d = parse_raw_dist(mp["StartLocation"][1], names, 3)
                    if d:
                        loc_min = [round(d["min"][0] / 100.0, 3), round(d["min"][2] / 100.0, 3), round(d["min"][1] / 100.0, 3)]
                        loc_max = [round(d["max"][0] / 100.0, 3), round(d["max"][2] / 100.0, 3), round(d["max"][1] / 100.0, 3)]

                elif "LocationPrimitiveSphere" in mcls or "LocationPrimitiveCylinder" in mcls:
                    if "StartRadius" in mp:
                        d = parse_raw_dist(mp["StartRadius"][1], names, 1)
                        if d:
                            sphere_r = max(sphere_r, round(abs(d["max"][0]) / 100.0, 3))

                elif mcls == "ParticleModuleOrientationAxisLock" and "LockAxisFlags" in mp:
                    if len(mp["LockAxisFlags"][1]) >= 4:
                        ani = struct.unpack_from("<i", mp["LockAxisFlags"][1], 0)[0]
                        if 0 <= ani < len(names) and names[ani].upper().endswith("_Z"):
                            ax_lock = "Z"

                elif mcls == "ParticleModuleRotation":
                    d = parse_raw_dist(mp["StartRotation"][1], names, 1) if "StartRotation" in mp else None
                    if d:
                        rot_min = round(d["min"][0] * 360.0, 1)
                        rot_max = round(d["max"][0] * 360.0, 1)
                    else:
                        # UE3 default ParticleModuleRotation when Distribution is default uniform [0..1]
                        rot_min, rot_max = 0.0, 360.0

                elif mcls == "ParticleModuleRotationRate" and "StartRotationRate" in mp:
                    d = parse_raw_dist(mp["StartRotationRate"][1], names, 1)
                    if d:
                        rot_rate_min = round(d["min"][0] * 360.0, 1)
                        rot_rate_max = round(d["max"][0] * 360.0, 1)

                elif mcls == "ParticleModuleMeshRotation" and "StartRotation" in mp:
                    d = parse_raw_dist(mp["StartRotation"][1], names, 3)
                    if d:
                        mesh_rot = [round(d["min"][0] * 360.0, 1), round(d["min"][2] * 360.0, 1), round(d["min"][1] * 360.0, 1)]
                        mesh_rot_max = [round(d["max"][0] * 360.0, 1), round(d["max"][2] * 360.0, 1), round(d["max"][1] * 360.0, 1)]

                elif mcls == "ParticleModuleMeshRotationRate" and "StartRotationRate" in mp:
                    d = parse_raw_dist(mp["StartRotationRate"][1], names, 3)
                    if d:
                        mesh_rot_rate = [round(d["min"][0] * 360.0, 1), round(d["min"][2] * 360.0, 1), round(d["min"][1] * 360.0, 1)]
                        mesh_rot_rate_max = [round(d["max"][0] * 360.0, 1), round(d["max"][2] * 360.0, 1), round(d["max"][1] * 360.0, 1)]

                elif mcls == "ParticleModuleOrbit":
                    if "OffsetAmount" in mp:
                        d = parse_raw_dist(mp["OffsetAmount"][1], names, 3)
                        if d:
                            orbit_off = [round(d["max"][0] / 100.0, 3), round(d["max"][2] / 100.0, 3), round(d["max"][1] / 100.0, 3)]
                    if "RotationRateAmount" in mp:
                        d = parse_raw_dist(mp["RotationRateAmount"][1], names, 3)
                        if d:
                            orbit_rate = [round(d["max"][0], 3), round(d["max"][2], 3), round(d["max"][1], 3)]

                elif mcls in ("ParticleModuleColorOverLife", "ParticleModuleColor", "ParticleModuleColorScaleOverLife"):
                    for ck in ("ColorOverLife", "StartColor", "ColorScaleOverLife"):
                        if ck in mp:
                            d = parse_raw_dist(mp[ck][1], names, 3)
                            if d:
                                c5 = sample_curve_5(d["curve"], 3)
                                if not has_color or mcls != "ParticleModuleColorScaleOverLife":
                                    color_curve = c5
                                    has_color = True
                                else:
                                    color_curve = [[round(color_curve[k][c] * c5[k][c], 3) for c in range(3)] for k in range(5)]
                            break
                    for ak in ("AlphaOverLife", "StartAlpha", "AlphaScaleOverLife"):
                        if ak in mp:
                            d = parse_raw_dist(mp[ak][1], names, 1)
                            if d:
                                a5 = sample_curve_5(d["curve"], 1)
                                if not has_alpha or mcls != "ParticleModuleColorScaleOverLife":
                                    alpha_curve = a5
                                    has_alpha = True
                                else:
                                    alpha_curve = [round(alpha_curve[k] * a5[k], 3) for k in range(5)]
                            break

        if has_lifetime_mod and not valid_lifetime:
            continue

        # Preserve authentic UE3 HDR RGB (up to 2.0 peak, preserving exact hue & saturation)
        norm_colors = []
        for rgb in color_curve:
            r, g, b = max(0.0, rgb[0]), max(0.0, rgb[1]), max(0.0, rgb[2])
            mx = max(r, g, b)
            if mx > 2.0:
                sc = 2.0 / mx
                r, g, b = r * sc, g * sc, b * sc
            norm_colors.append([round(r, 3), round(g, 3), round(b, 3)])

        norm_alphas = [round(max(0.0, min(1.0, a)), 3) for a in alpha_curve]

        # Flatten 5x3 color curve to 15 floats for Unity JsonUtility compatibility
        col_flat = []
        for rgb in norm_colors:
            col_flat.extend(rgb)

        emitters_out.append({
            "type": "mesh" if is_mesh else "sprite",
            "mesh": mesh_name,
            "tex": base_tex,
            "mask": mask_tex,
            "blend": blend,
            "pan": [pan_x, pan_y],
            "uvs": [uv_sx, uv_sy],
            "sub": [sub_h, sub_v],
            "local": local_space,
            "dur": round(em_dur, 3),
            "rate": round(min(rate, 40.0), 2),
            "burst": min(burst, 16),
            "bursts": bursts_flat,
            "sa": sa_str,
            "axLock": ax_lock,
            "life": [round(life_min, 3), round(life_max, 3)],
            "sMin": size_min,
            "sMax": size_max,
            "sCurv": size_curve,
            "sCurvX": size_curve_x,
            "sCurvY": size_curve_y,
            "sCurvZ": size_curve_z,
            "vMin": vel_min,
            "vMax": vel_max,
            "vRad": vel_rad,
            "lMin": loc_min,
            "lMax": loc_max,
            "rad": sphere_r,
            "rMin": rot_min,
            "rMax": rot_max,
            "rrMin": rot_rate_min,
            "rrMax": rot_rate_max,
            "mRot": mesh_rot,
            "mRotMax": mesh_rot_max,
            "mRotR": mesh_rot_rate,
            "mRotRMax": mesh_rot_rate_max,
            "orbOff": orbit_off,
            "orbRate": orbit_rate,
            "colFlat": col_flat,
            "alp": norm_alphas,
        })

    return emitters_out if emitters_out else None


def export_static_mesh_to_vmsh(mesh_key: str, upk_rel: str, orig_mesh_name: str) -> tuple:
    """Export a UE3 StaticMesh via umodel -> glTF -> compact binary VMSH (.bytes)."""
    out_path = RES_VFX_MESH_DIR / f"{mesh_key}.bytes"
    if out_path.is_file() and out_path.stat().st_size > 32:
        try:
            b = out_path.read_bytes()
            if b[:4] == b"VMSH":
                vcnt, _ = struct.unpack_from("<II", b, 4)
                ex = ey = ez = 0.0
                for vi in range(vcnt):
                    x, y, z = struct.unpack_from("<3f", b, 12 + vi * 12)
                    if abs(x) > ex: ex = abs(x)
                    if abs(y) > ey: ey = abs(y)
                    if abs(z) > ez: ez = abs(z)
                return (mesh_key, True, max(ex, ey, ez), (ex, ey, ez))
        except Exception:
            pass
        return (mesh_key, True, 0.5, (0.5, 0.5, 0.5))
    upk_p = SRC_DIR / upk_rel
    work_dir = TMP_MESH_DIR / mesh_key
    work_dir.mkdir(parents=True, exist_ok=True)
    try:
        subprocess.run(
            [UMODEL, "-export", "-gltf", "-notex", f"-out={work_dir}", str(upk_p), f"-obj={orig_mesh_name}"],
            capture_output=True, timeout=15
        )
        gltfs = list(work_dir.rglob("*.gltf"))
        if not gltfs:
            return (mesh_key, False, 0.0, (0.0, 0.0, 0.0))
        gf = gltfs[0]
        bin_b = gf.with_suffix(".bin").read_bytes()
        g = json.loads(gf.read_text(encoding="utf-8"))
        comp_fmt = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
        type_cnt = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}

        def get_acc(idx):
            acc = g["accessors"][idx]
            bv = g["bufferViews"][acc["bufferView"]]
            ch, sz = comp_fmt[acc["componentType"]]
            ne = type_cnt[acc["type"]]
            stride = bv.get("byteStride", sz * ne)
            bo = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
            return [struct.unpack_from(f"<{ne}{ch}", bin_b, bo + i * stride) for i in range(acc["count"])]

        all_pos, all_nrm, all_uv, all_idx = [], [], [], []
        for mesh in g.get("meshes", []):
            for prim in mesh.get("primitives", []):
                attrs = prim["attributes"]
                if "POSITION" not in attrs:
                    continue
                base_v = len(all_pos)
                pos = get_acc(attrs["POSITION"])
                nrm = get_acc(attrs["NORMAL"]) if "NORMAL" in attrs else [(0.0, 1.0, 0.0)] * len(pos)
                uv = get_acc(attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else [(0.0, 0.0)] * len(pos)
                idx = [t[0] for t in get_acc(prim["indices"])] if "indices" in prim else list(range(len(pos)))
                # glTF -> Unity coordinate flip (x, y, -z), flip winding, flip V
                all_pos.extend([(x, y, -z) for x, y, z in pos])
                all_nrm.extend([(nx, ny, -nz) for nx, ny, nz in nrm])
                all_uv.extend([(u, 1.0 - v) for u, v in uv])
                for k in range(0, len(idx) - 2, 3):
                    all_idx.extend((base_v + idx[k], base_v + idx[k + 2], base_v + idx[k + 1]))

        if not all_pos or not all_idx:
            return (mesh_key, False, 0.0, (0.0, 0.0, 0.0))

        ex = max(abs(p[0]) for p in all_pos)
        ey = max(abs(p[1]) for p in all_pos)
        ez = max(abs(p[2]) for p in all_pos)
        max_ext = max(ex, ey, ez)

        blob = bytearray(b"VMSH")
        blob.extend(struct.pack("<II", len(all_pos), len(all_idx)))
        for x, y, z in all_pos:
            blob.extend(struct.pack("<3f", x, y, z))
        for nx, ny, nz in all_nrm:
            blob.extend(struct.pack("<3f", nx, ny, nz))
        for u, v in all_uv:
            blob.extend(struct.pack("<2f", u, v))
        blob.extend(struct.pack(f"<{len(all_idx)}I", *all_idx))
        out_path.parent.mkdir(parents=True, exist_ok=True)
        out_path.write_bytes(bytes(blob))
        return (mesh_key, True, max_ext, (ex, ey, ez))
    except Exception:
        return (mesh_key, False, 0.0, (0.0, 0.0, 0.0))
    finally:
        shutil.rmtree(work_dir, ignore_errors=True)


def main():
    t0 = time.time()
    RES_VFX_TEX_DIR.mkdir(parents=True, exist_ok=True)
    RES_VFX_MESH_DIR.mkdir(parents=True, exist_ok=True)
    TMP_MESH_DIR.mkdir(parents=True, exist_ok=True)

    print("[1/5] Loading Pokédex database + exact Pawn mappings from 2665312836.upk...")
    db = json.loads((RES_PDX_DIR / "pokedex_database.json").read_text(encoding="utf-8"))
    pawn_idx = json.loads((SCRATCH_DIR / "full_pawn_3d_index.json").read_text(encoding="utf-8"))

    # Exact avatar -> pawn lookup from original UPK tables!
    names_t, _, exps_t = parse_upk_exports_full(UPK_PATH)
    big_data = [e for e in exps_t if len(e["data"]) > 50_000_000][0]["data"]
    tables = scan_top_tables(big_data, names_t)
    raw_pets = load_table(big_data, names_t, tables, "HT_PET_BASE_CONFIG_List")
    raw_big = load_table(big_data, names_t, tables, "HT_BIGGEST_EXCHANGE_List")
    pet_by_id = {int(p["Id"]): p for p in raw_pets if p.get("Id")}
    big_by_id = {int(b.get("BiggestID_A") or (3000000 + int(b["Id"]))): b for b in raw_big if b.get("Id")}

    skel_to_pawns = defaultdict(list)
    for pk, info in pawn_idx.items():
        if "walk" in pk.lower() or pk.lower().endswith("_jy"):
            continue
        for sk in info.get("skels", []):
            skel_to_pawns[sk.lower()].append((pk, info))
    for pk, info in pawn_idx.items():
        for sk in info.get("skels", []):
            if sk.lower() not in skel_to_pawns:
                skel_to_pawns[sk.lower()].append((pk, info))

    # Map each unique modelKey to its EXACT (pawn_name, dir, upk)
    mk_to_pawn = {}
    mk_to_meta = {}
    for entry in db["monsters"] + db["dynamax"]:
        mk = entry.get("modelKey", "")
        if not mk:
            continue
        mk_to_meta[mk] = (entry["name"], entry["rarity"], entry.get("elements", []))
        if mk in mk_to_pawn:
            continue
        pid = entry.get("petId", 0)
        uid = entry.get("uid", "")
        av_strs = []
        if uid.startswith("dmax_"):
            bid = int(uid.split("_")[1])
            br = big_by_id.get(bid)
            if br:
                av_strs = [br.get("BiggestFigureID_A", ""), br.get("BiggestComXFigureID_A", "")]
        p = pet_by_id.get(pid)
        if p:
            av_strs.extend([p.get("avatarId", ""), p.get("AvatarId2", "")])

        chosen = None
        for av in av_strs:
            tok = extract_pawn_token(av)
            if tok and tok in pawn_idx:
                chosen = (tok, pawn_idx[tok])
                break
        if not chosen:
            sk = mk.split("_", 2)[2] if mk.startswith("upk_") else mk.split("_", 1)[1]
            cands = skel_to_pawns.get(sk.lower(), [])
            if cands:
                chosen = cands[0]
        if chosen:
            mk_to_pawn[mk] = chosen

    print(f"      -> Mapped {len(mk_to_pawn)}/{len(mk_to_meta)} unique Pokémon models to exact UPK Pawns.")

    print("[2/5] Extracting PawnMeshParticle + Sockets + ParticleSystem definitions from UPKs...")
    upk_cache = {}
    def get_upk(upk_rel: str):
        if upk_rel not in upk_cache:
            p = SRC_DIR / upk_rel
            upk_cache[upk_rel] = parse_upk_exports_full(p) if p.is_file() else None
        return upk_cache[upk_rel]

    import_mat_cache = {}
    def resolve_import_mat(mat_name: str):
        key = mat_name.lower()
        if key in import_mat_cache:
            return import_mat_cache[key]
        # 1. Search already-parsed UPKs
        for u_rel, parsed in list(upk_cache.items()):
            if not parsed:
                continue
            m_names, m_imps, m_exps = parsed
            for e in m_exps:
                if e["cls"] in ("MaterialInstanceConstant", "Material") and e["name"].lower() == key:
                    res = (e, m_names, m_imps, {x["idx"]: x for x in m_exps}, u_rel)
                    import_mat_cache[key] = res
                    return res
        # 2. Search decrypted_effects & decrypted_models
        raw_needle = mat_name.encode("ascii", "ignore")
        for extra_dir in ("decrypted_effects", "decrypted_models"):
            for upk_p in (SRC_DIR / extra_dir).glob("*.upk"):
                rel = f"{extra_dir}/{upk_p.name}"
                if rel in upk_cache:
                    continue
                if raw_needle not in upk_p.read_bytes():
                    continue
                parsed = get_upk(rel)
                if not parsed:
                    continue
                m_names, m_imps, m_exps = parsed
                for e in m_exps:
                    if e["cls"] in ("MaterialInstanceConstant", "Material") and e["name"].lower() == key:
                        res = (e, m_names, m_imps, {x["idx"]: x for x in m_exps}, rel)
                        import_mat_cache[key] = res
                        return res
        import_mat_cache[key] = None
        return None

    pokemon_vfx = {}       # modelKey -> [ { bone, pos, rot, scale, psys } ]
    particle_systems = {}  # psysKey -> [ emitterDefs... ]
    needed_textures = {}   # texKey -> (upk_rel, orig_tex_name)
    needed_meshes = {}     # meshKey -> (upk_rel, orig_mesh_name)

    for mk, (pk, info) in sorted(mk_to_pawn.items()):
        upk_rel = f"{info['dir']}/{info['upk']}"
        parsed = get_upk(upk_rel)
        if not parsed:
            continue
        names, imps, exps = parsed
        exp_by_idx = {e["idx"]: e for e in exps}
        gp = lambda e: read_props(e["data"], names, 4) or read_props(e["data"], names, 0)

        sk_name = mk.split("_", 2)[2] if mk.startswith("upk_") else mk.split("_", 1)[1]
        target_skel_idxs = {e["idx"] for e in exps if e["cls"] == "SkeletalMesh" and e["name"].lower() == sk_name.lower()}
        if not target_skel_idxs:
            target_skel_idxs = {e["idx"] for e in exps if e["cls"] == "SkeletalMesh"}

        # Build SkeletalMeshSocket map (preferring sockets owned by target SkeletalMesh, with full 8-byte FName!)
        all_socks = {}
        owned_socks = {}
        for e in exps:
            if e["cls"] == "SkeletalMeshSocket":
                p = gp(e)
                if "SocketName" not in p:
                    continue
                sn = read_fname(p["SocketName"][1], names)
                bn = read_fname(p["BoneName"][1], names) if "BoneName" in p else "b_Root"
                loc = struct.unpack_from("<3f", p["RelativeLocation"][1], 0) if "RelativeLocation" in p else (0.0, 0.0, 0.0)
                rot = struct.unpack_from("<3i", p["RelativeRotation"][1], 0) if "RelativeRotation" in p else (0, 0, 0)
                scl = struct.unpack_from("<3f", p["RelativeScale"][1], 0) if "RelativeScale" in p else (1.0, 1.0, 1.0)
                s_entry = {
                    "bone": bn,
                    "pos": [round(loc[0] / 100.0, 4), round(loc[2] / 100.0, 4), round(-loc[1] / 100.0, 4)],
                    "rot": ue3_rot_to_unity_euler(rot[0], rot[1], rot[2]),
                    "scale": round(max(0.1, (abs(scl[0]) + abs(scl[1]) + abs(scl[2])) / 3.0), 3),
                }
                all_socks[sn.lower()] = s_entry
                if e["outer"] in target_skel_idxs:
                    owned_socks[sn.lower()] = s_entry

        socks = dict(all_socks)
        socks.update(owned_socks)
        pmod_bones = read_pmod_bone_names(RES_MODELS_DIR / f"{mk}.bytes")

        def resolve_socket_info(sname: str):
            if not sname or sname.lower() == "none":
                return None
            sl = sname.lower()
            if sl in owned_socks:
                return owned_socks[sl]
            if sl in socks:
                return socks[sl]
            # Handle UE3 socket typos (e.g. jianjia_zuo <-> jinajia_zuo on Armarouge, or s_1 <-> s on Snorlax)
            typo_map = {
                "jianjia_zuo": "jinajia_zuo",
                "jianjia_you": "jinajia_you",
                "s": "s_1",
                "s_03": "s_01",
                "s_04": "s_01",
            }
            if sl in typo_map and typo_map[sl] in socks:
                return socks[typo_map[sl]]
            if sl in pmod_bones:
                return {"bone": sname, "pos": [0.0, 0.0, 0.0], "rot": [0.0, 0.0, 0.0], "scale": 1.0}
            return None

        def is_valid_species_psys(ps_name_str: str) -> bool:
            pl = ps_name_str.lower()
            mkl = mk.lower()
            if "huoxiyi_idle" in pl:
                return any(k in mkl for k in ("huoxiyi", "huokonglong", "xiaohuolong"))
            if "kapumoumou_suishen" in pl and "kapumoumou" not in mkl:
                return False
            if "xuwuyide_suishen" in pl and "xuwuyide" not in mkl:
                return False
            if "honglianqishishou_suishen" in pl and "honglianqishishou" not in mkl:
                return False
            if "dukuwa_skill_shuishen" in pl and "dukuwa" not in mkl:
                return False
            if "dianxi_suishen" in pl and "dianxi" not in mkl:
                return False
            return True

        def get_ps_key(ps_name_str: str) -> str:
            base_k = sanitize_key(ps_name_str)
            if base_k.lower() in ("idle_001", "idle", "suishen", "suishen01", "suishen_01"):
                return f"{Path(upk_rel).stem}_{base_k}"
            return base_k

        # Find exact HOCompanionPawn matching pk
        pawn_exps = [e for e in exps if e["cls"] == "HOCompanionPawn" and e["name"].lower() == pk.lower()]
        if not pawn_exps:
            pawn_exps = [e for e in exps if e["cls"] == "HOCompanionPawn" and "walk" not in e["name"].lower()]
        if not pawn_exps:
            pawn_exps = [e for e in exps if e["cls"] == "HOCompanionPawn"]

        pmp_items = []
        if pawn_exps:
            pr = gp(pawn_exps[0])
            if "PawnMeshParticle" in pr:
                pmp_items = parse_struct_array(pr["PawnMeshParticle"][1], names, exp_by_idx, imps)

        seen_ps_keys = set()
        seen_sock_ps = set()
        attachments = []
        for si_idx, it in enumerate(pmp_items):
            sock_name = str(it.get("Socket", ""))
            pt = it.get("ParticleTemplate")
            if not isinstance(pt, tuple) or pt[0] != "ParticleSystem":
                continue
            ps_name = pt[1]
            ps_idx = pt[2]
            scale = float(it.get("Scale", 1.0) or 1.0)

            if not is_valid_species_psys(ps_name):
                continue

            # Special case: Ash's Snorlax has two 'S' entries in PawnMeshParticle intended for S_1 and S_2
            if sock_name.lower() == "s" and "s_2" in ps_name.lower() and "s_2" in socks:
                sock_name = "S_2"
            sk_info = resolve_socket_info(sock_name)
            if sk_info is None:
                continue

            ps_key = get_ps_key(ps_name)
            if ps_key not in particle_systems:
                ps_exp = exp_by_idx.get(ps_idx)
                if ps_exp:
                    ems = extract_particle_system(ps_exp, names, imps, exp_by_idx, upk_rel, needed_textures, needed_meshes, resolve_import_mat)
                    if ems:
                        particle_systems[ps_key] = ems

            if ps_key in particle_systems:
                seen_ps_keys.add(ps_key)
                seen_sock_ps.add((sk_info["bone"].lower(), ps_key))
                attachments.append({
                    "bone": sk_info["bone"],
                    "pos": sk_info["pos"],
                    "rot": sk_info["rot"],
                    "scale": round(scale * sk_info["scale"], 3),
                    "psys": ps_key,
                })

        # Also check AnimSequence("Idle_A" / "Idle_B").Notifies -> AnimNotify_PlayParticleEffect
        for e in exps:
            if e["cls"] != "AnimSequence":
                continue
            ap = gp(e)
            if "SequenceName" not in ap or len(ap["SequenceName"][1]) < 4:
                continue
            seq_name = read_fname(ap["SequenceName"][1], names)
            if seq_name.lower() not in ("idle_a", "idle", "idle_b"):
                continue
            if "Notifies" not in ap or len(ap["Notifies"][1]) < 4:
                continue
            nb = ap["Notifies"][1]
            cnt = struct.unpack_from("<i", nb, 0)[0]
            npos = 4
            for _ in range(min(cnt, 40)):
                if npos >= len(nb):
                    break
                np = read_props(nb, names, npos)
                npos = skip_struct_props(nb, names, npos)
                nv = struct.unpack_from("<i", np["Notify"][1], 0)[0] if "Notify" in np and len(np["Notify"][1]) >= 4 else 0
                ne = exp_by_idx.get(nv)
                if not ne or ne["cls"] != "AnimNotify_PlayParticleEffect":
                    continue
                nep = gp(ne)
                pv = struct.unpack_from("<i", nep["PSTemplate"][1], 0)[0] if "PSTemplate" in nep and len(nep["PSTemplate"][1]) >= 4 else 0
                ps_obj = exp_by_idx.get(pv)
                if not ps_obj or ps_obj["cls"] != "ParticleSystem":
                    continue
                if not is_valid_species_psys(ps_obj["name"]):
                    continue
                nl_not = ps_obj["name"].lower()
                if any(bad in nl_not for bad in ("_skilla", "_skillb", "_skillc", "_skilld", "_skill_", "_atk", "_hit")):
                    continue
                ps_key = get_ps_key(ps_obj["name"])
                if ps_key in seen_ps_keys:
                    continue
                sock_name = ""
                for sk_field in ("SocketName", "BoneName"):
                    if sk_field in nep and len(nep[sk_field][1]) >= 4:
                        fn_val = read_fname(nep[sk_field][1], names)
                        if fn_val and fn_val != "None":
                            sock_name = fn_val
                            break
                if "liyuwang_idle_smoke" in nl_not and "foot" in socks:
                    sock_name = "foot"
                sk_info = resolve_socket_info(sock_name) if sock_name else None
                if sk_info is None:
                    if not sock_name:
                        sk_info = {"bone": "b_Root", "pos": [0.0, 0.0, 0.0], "rot": [0.0, 0.0, 0.0], "scale": 1.0}
                    else:
                        continue
                if ps_key not in particle_systems:
                    ems = extract_particle_system(ps_obj, names, imps, exp_by_idx, upk_rel, needed_textures, needed_meshes, resolve_import_mat)
                    if ems:
                        particle_systems[ps_key] = ems
                if ps_key in particle_systems:
                    seen_ps_keys.add(ps_key)
                    seen_sock_ps.add((sk_info["bone"].lower(), ps_key))
                    attachments.append({
                        "bone": sk_info["bone"],
                        "pos": sk_info["pos"],
                        "rot": sk_info["rot"],
                        "scale": sk_info["scale"],
                        "psys": ps_key,
                    })

        # Also check dedicated idle ParticleSystems in the same UPK (*_suishen*, *_changtai*, *_idle*, *_tail*, *_s_1, *_s_2)
        # even when Overlord BUFF_BZ is already in attachments!
        idle_ps_cands = []
        for e in exps:
            if e["cls"] != "ParticleSystem":
                continue
            if not is_valid_species_psys(e["name"]):
                continue
            nl = e["name"].lower()
            is_skill_idle = ("_skill_idle" in nl or "_skill_suishen" in nl)
            if not is_skill_idle and any(bad in nl for bad in ("_atk", "_hit", "_skill", "_ult", "_s1", "_s2", "_s3", "_cast", "_beam", "_bullet", "_zd", "_shifa", "_c_xuli", "_a_0", "_b_0", "_c_0", "_d_0")):
                continue
            if any(good in nl for good in ("_suishen", "_shuisheng", "_shuishen", "_changtai", "_idle", "_tail", "_s_1", "_s_2")):
                idle_ps_cands.append(e)

        for ps_obj in idle_ps_cands:
            ps_key = get_ps_key(ps_obj["name"])
            if ps_key in seen_ps_keys:
                continue
            nl = ps_obj["name"].lower()
            target_sk_infos = []
            if "guladuo_tail_z01" in nl and ("tail01" in socks or "tail02" in socks):
                for sn in ("tail01", "tail02"):
                    if sn in socks:
                        target_sk_infos.append(socks[sn])
            elif "huoqiushu_suishen1" in nl and ("s_01" in socks or "s_02" in socks):
                for sn in ("s_01", "s_02"):
                    if sn in socks:
                        target_sk_infos.append(socks[sn])
            elif "xiaoZhidekabishou_s_2".lower() in nl and "s_2" in socks:
                target_sk_infos.append(socks["s_2"])
            elif "kabishou_s_1" in nl and "s_1" in socks:
                target_sk_infos.append(socks["s_1"])
            elif "houjingwang_idle_b_03" in nl and "idel_b_01" in socks:
                target_sk_infos.append(socks["idel_b_01"])
            elif "megadianxi_suishen" == nl and "b_bip001" in pmod_bones:
                target_sk_infos.append({"bone": "B_Bip001", "pos": [0.0, 0.0, 0.0], "rot": [0.0, 0.0, 0.0], "scale": 1.0})
            elif "_tail" in nl:
                for sn in ("tail", "tail01", "s_tail", "weiba", "b_weiba01"):
                    if sn in socks:
                        target_sk_infos.append(socks[sn])
                        break
            else:
                for sn in ("s_suishen", "suishen", "suishen_01", "suishen01", "suishen1", "s_01", "s_1", "s", "idel_b_01", "zhongxin", "bazhu", "foot"):
                    if sn in socks:
                        target_sk_infos.append(socks[sn])
                        break
                if not target_sk_infos:
                    for bn in ("b_spine1", "b_spine", "b_pelvis", "b_root"):
                        if bn in pmod_bones:
                            target_sk_infos.append({"bone": bn, "pos": [0.0, 0.0, 0.0], "rot": [0.0, 0.0, 0.0], "scale": 1.0})
                            break

            if not target_sk_infos:
                continue
            if ps_key not in particle_systems:
                ems = extract_particle_system(ps_obj, names, imps, exp_by_idx, upk_rel, needed_textures, needed_meshes, resolve_import_mat)
                if ems:
                    particle_systems[ps_key] = ems
            if ps_key in particle_systems:
                seen_ps_keys.add(ps_key)
                for sk_info in target_sk_infos:
                    attachments.append({
                        "bone": sk_info["bone"],
                        "pos": sk_info["pos"],
                        "rot": sk_info["rot"],
                        "scale": sk_info["scale"],
                        "psys": ps_key,
                    })

        if attachments:
            pokemon_vfx[mk] = attachments

    # Ensure Overlord Tapu Koko also inherits Tapu Koko's signature lightning shell aura (HT_FX_KaPuMingMing_suishen) alongside BUFF_BZ
    if "0084_HT_M_BZKaPuMingMing" in pokemon_vfx and "HT_FX_KaPuMingMing_suishen" in particle_systems:
        atts_koko = pokemon_vfx["0084_HT_M_BZKaPuMingMing"]
        if not any(a["psys"] == "HT_FX_KaPuMingMing_suishen" for a in atts_koko):
            atts_koko.append({
                "bone": "b_Spine",
                "pos": [0.2875, 0.0, -0.0],
                "rot": [0.0, 0.0, 0.0],
                "scale": 1.0,
                "psys": "HT_FX_KaPuMingMing_suishen",
            })

    # Ensure core authentic aura ParticleSystems are always exported
    required_core_ps = {
        "HT_FX_BUFF_BZ_Big", "HT_FX_BUFF_BZ_Small", "HT_FX_BUFF_GM_Big",
        "HT_FX_chongwuhuanrao", "HT_FX_gongming_suishen_01", "HT_FX_RiShiNaiKeLuoZiMa_suishen_02",
    }
    missing_core = {k for k in required_core_ps if k not in particle_systems}
    if missing_core:
        for upk_rel, parsed in list(upk_cache.items()):
            if not parsed or not missing_core:
                continue
            names, imps, exps = parsed
            exp_by_idx = {e["idx"]: e for e in exps}
            for e in exps:
                if e["cls"] == "ParticleSystem" and e["name"] in missing_core:
                    ems = extract_particle_system(e, names, imps, exp_by_idx, upk_rel, needed_textures, needed_meshes, resolve_import_mat)
                    if ems:
                        particle_systems[e["name"]] = ems
                        missing_core.discard(e["name"])

    # Also ensure we decode clean authentic ambient textures (fx_light, caoxiyi_leaf_z01, daiouqixisi_smoke01)
    # for subtle elemental signature effects on Pokemon without UPK PawnMeshParticle
    print(f"      -> Extracted authentic UPK VFX for {len(pokemon_vfx)}/{len(mk_to_meta)} Pokémon!")
    print(f"      -> Unique ParticleSystems: {len(particle_systems)}, Textures: {len(needed_textures)}, StaticMeshes: {len(needed_meshes)}")

    print("[3/5] Indexing FST texture caches and decoding authentic VFX textures...")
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

    # Group textures by upk_rel for fast decoding; resolve __IMPORT__ textures across all cached UPKs + shared UPKs
    tex_by_upk = defaultdict(list)
    import_texs = {}
    for tk, (upk_rel, orig_name) in needed_textures.items():
        if upk_rel == "__IMPORT__":
            import_texs[orig_name.lower()] = (tk, orig_name)
        else:
            tex_by_upk[upk_rel].append((tk, orig_name))

    if import_texs:
        # First search all already-parsed UPKs
        for upk_rel, parsed in upk_cache.items():
            if not parsed or not import_texs:
                continue
            _, _, exps = parsed
            for e in exps:
                if e["cls"] == "Texture2D" and e["name"].lower() in import_texs:
                    tk, orig = import_texs.pop(e["name"].lower())
                    tex_by_upk[upk_rel].append((tk, orig))
        # Also search decrypted_effects for remaining shared textures (e.g., T_FX_Light_003_b)
        if import_texs:
            for extra_dir in ("decrypted_effects", "decrypted_models"):
                for upk_p in (SRC_DIR / extra_dir).glob("*.upk"):
                    if not import_texs:
                        break
                    rel = f"{extra_dir}/{upk_p.name}"
                    if rel in upk_cache:
                        continue
                    # Fast raw-bytes pre-check before full parse!
                    raw_b = upk_p.read_bytes()
                    hit = any(orig.encode("ascii", "ignore") in raw_b for _, orig in import_texs.values())
                    if not hit:
                        continue
                    parsed = get_upk(rel)
                    if not parsed:
                        continue
                    for e in parsed[2]:
                        if e["cls"] == "Texture2D" and e["name"].lower() in import_texs:
                            tk, orig = import_texs.pop(e["name"].lower())
                            tex_by_upk[rel].append((tk, orig))

    decoded_ok = 0
    decoded_fail = list(tk for tk, _ in import_texs.values())
    for upk_rel, tlist in tex_by_upk.items():
        parsed = get_upk(upk_rel)
        if not parsed:
            continue
        names, _, exps = parsed
        tex_map = {e["name"].lower(): e for e in exps if e["cls"] == "Texture2D"}
        for tk, orig_name in tlist:
            out_p = RES_VFX_TEX_DIR / f"{tk}.png"
            if out_p.is_file() and out_p.stat().st_size > 64:
                decoded_ok += 1
                continue
            te = tex_map.get(orig_name.lower())
            if not te:
                decoded_fail.append(tk)
                continue
            png_b = decode_upk_tex_png(te, names, fst_exact, max_dim=512)
            if png_b:
                out_p.write_bytes(png_b)
                decoded_ok += 1
            else:
                decoded_fail.append(tk)

    print(f"      -> Decoded {decoded_ok}/{len(needed_textures)} authentic VFX textures (failed={len(decoded_fail)}).")

    print(f"      -> Resolving imported StaticMeshes & exporting {len(needed_meshes)} authentic VFX StaticMeshes via umodel...")
    import_meshes = {orig.lower(): (mk, orig) for mk, (ur, orig) in needed_meshes.items() if ur == "__IMPORT__"}
    if import_meshes:
        for upk_rel, parsed in list(upk_cache.items()):
            if not parsed or not import_meshes:
                continue
            for e in parsed[2]:
                if e["cls"] == "StaticMesh" and e["name"].lower() in import_meshes:
                    mk, orig = import_meshes.pop(e["name"].lower())
                    needed_meshes[mk] = (upk_rel, e["name"])
        if import_meshes:
            for extra_dir in ("decrypted_effects", "decrypted_models"):
                for upk_p in (SRC_DIR / extra_dir).glob("*.upk"):
                    if not import_meshes:
                        break
                    rel = f"{extra_dir}/{upk_p.name}"
                    if rel in upk_cache:
                        continue
                    raw_b = upk_p.read_bytes()
                    if not any(orig.encode("ascii", "ignore") in raw_b for _, orig in import_meshes.values()):
                        continue
                    parsed = get_upk(rel)
                    if not parsed:
                        continue
                    for e in parsed[2]:
                        if e["cls"] == "StaticMesh" and e["name"].lower() in import_meshes:
                            mk, orig = import_meshes.pop(e["name"].lower())
                            needed_meshes[mk] = (rel, e["name"])

    mesh_ok = 0
    mesh_extents = {}
    mesh_extents3 = {}
    with ThreadPoolExecutor(max_workers=10) as pool:
        futs = [pool.submit(export_static_mesh_to_vmsh, mk, ur, om) for mk, (ur, om) in needed_meshes.items() if ur != "__IMPORT__"]
        for fut in as_completed(futs):
            mkey, ok, ext, ext3 = fut.result()
            if ok:
                mesh_ok += 1
                mesh_extents[mkey] = round(ext, 3)
                mesh_extents3[mkey] = [round(ext3[0], 4), round(ext3[1], 4), round(ext3[2], 4)]
    shutil.rmtree(TMP_MESH_DIR, ignore_errors=True)
    print(f"      -> Exported {mesh_ok}/{len(needed_meshes)} VFX StaticMeshes! Sample extents (meters): {list(mesh_extents.items())[:10]}")

    print("[5/5] Writing pokedex_vfx_manifest.json...")
    # Clean any missing mesh/tex references — NEVER turn a missing mesh into a 2D sprite!
    valid_texs = {p.stem for p in RES_VFX_TEX_DIR.glob("*.png")}
    valid_meshes = {p.stem for p in RES_VFX_MESH_DIR.glob("*.bytes")}
    for psk in list(particle_systems.keys()):
        cleaned = []
        for em in particle_systems[psk]:
            if em["tex"] and em["tex"] not in valid_texs:
                em["tex"] = ""
            if em["mask"] and em["mask"] not in valid_texs:
                em["mask"] = ""
            if not em["tex"] and em["mask"]:
                em["tex"] = em["mask"]
                em["mask"] = ""
            if em["type"] == "mesh":
                if em["mesh"] not in valid_meshes or not em["tex"]:
                    continue
                em["meshExt"] = round(mesh_extents.get(em["mesh"], 0.5), 4)
                em["meshExt3"] = mesh_extents3.get(em["mesh"], [0.5, 0.5, 0.5])
            else:
                if not em["tex"] or em["tex"].lower() in DUMMY_SOLID_TEXS:
                    continue
                em["meshExt"] = 0.0
                em["meshExt3"] = [0.0, 0.0, 0.0]
            cleaned.append(em)
        if cleaned:
            particle_systems[psk] = cleaned
        else:
            del particle_systems[psk]

    # Convert to Unity JsonUtility-friendly array structure!
    manifest = {
        "pokemonVfx": [
            {"modelKey": mk, "attachments": atts}
            for mk, atts in sorted(pokemon_vfx.items())
        ],
        "particleSystems": [
            {"name": psk, "emitters": ems}
            for psk, ems in sorted(particle_systems.items())
        ],
    }
    out_json = RES_VFX_DIR / "pokedex_vfx_manifest.json"
    out_json.write_text(json.dumps(manifest, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")

    # Summary by rarity
    rar_ok = Counter()
    rar_tot = Counter()
    for mk, (nm, rar, _) in mk_to_meta.items():
        rar_tot[rar] += 1
        if mk in pokemon_vfx:
            rar_ok[rar] += 1
    print(f"\n[DONE] Exported Pokédex VFX in {time.time()-t0:.1f}s!")
    print(f"  Manifest: {out_json} ({out_json.stat().st_size/1024:.1f} KB)")
    print(f"  Coverage by rarity:")
    for r in sorted(rar_tot.keys()):
        print(f"    {r:10s}: {rar_ok[r]:3d} / {rar_tot[r]:3d}")


if __name__ == "__main__":
    main()
