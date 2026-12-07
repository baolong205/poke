# -*- coding: utf-8 -*-
"""
PokeMaster Phase 1 Asset Extractor
Reads original UE3 maps, textures, NPCs, and protagonist glTF/GLB assets from
C:\\Users\\Admin\\Downloads\\Pokedaichien (strictly read-only) and writes:
  - Intermediate Unity-ready binary packs (.pmesh, .pchar, map_meta.json, phase1_manifest.json)
    into D:\\SourcesPokeMaster\\Tools\\MapExportData\\
  - Final RGBA .png textures directly into D:\\SourcesPokeMaster\\Assets\\Game\\...

Coordinate Transform (UE3 Left-Handed Z-up, cm -> Unity Left-Handed Y-up, m):
  X_u =  X_ue / 100.0
  Y_u =  Z_ue / 100.0
  Z_u = -Y_ue / 100.0
From Right-Handed glTF (gx=X_ue, gy=Z_ue, gz=Y_ue):
  pos_u = (gx, gy, -gz)
  nrm_u = (gnx, gny, -gnz)
  uv_u  = (u, 1.0 - v)
  winding: swap (i1, i2) so front faces are CW in Unity LH.
"""

import io
import json
import math
import os
import shutil
import struct
import sys
import zlib
from pathlib import Path
from PIL import Image

SRC_DIR = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
DST_ROOT = Path(r"D:\SourcesPokeMaster")
EXPORT_DATA_DIR = DST_ROOT / "Tools" / "MapExportData"
ASSETS_GAME_DIR = DST_ROOT / "Assets" / "Game"

sys.path.insert(0, str(SRC_DIR))
import build_complete_merged_maps as bcmm
import add_story_npcs_to_city_maps as npc_mod

# Override SKIP_MESH_KEYWORDS so water planes (HT_DaZhuCheng_ShuiMian / HT_ZhuCheng_ShuiMian) are KEPT!
PHASE1_SKIP_KEYWORDS = [
    kw for kw in bcmm.SKIP_MESH_KEYWORDS if kw != "ht_zhucheng_shuimian"
]

# Load real NPC roster (1001..1009 Neo Town, 2001..2023 Hector City) from game story JSON
def load_real_npc_tables():
    story_npc_json = SRC_DIR / "Giai_Ma_Cot_Truyen" / "missions_achievements_npcs.json"
    data = json.loads(story_npc_json.read_text(encoding="utf-8"))
    research_map, research_names = {}, {}
    center_map, center_names = {}, {}
    for entry in data.get("npcs", []):
        nid = entry.get("id")
        prev = entry.get("preview", "")
        if not prev:
            continue
        # Strip numeric prefix like "0037_" from "0037_HT_NPC_MaRuiYin.png"
        stem = Path(prev).stem
        mesh_name = stem.split("_", 1)[1] if len(stem) > 5 and stem[:4].isdigit() and stem[4] == "_" else stem
        disp = entry.get("name", mesh_name)
        if 1001 <= nid <= 1099:
            research_map[nid] = mesh_name
            research_names[nid] = disp
        elif 2001 <= nid <= 2099:
            center_map[nid] = mesh_name
            center_names[nid] = disp
    return research_map, research_names, center_map, center_names


_RL_NPCS, _RL_NAMES, _CC_NPCS, _CC_NAMES = load_real_npc_tables()

MAPS_CONFIG = [
    {
        "mapId": "ResearchLab",
        "displayName": "Ngoại Vi & Viện Nghiên Cứu",
        "sceneName": "ResearchLab",
        "targetPortalScene": "CenterCity",
        "cityId": 201,
        "envUpk": "3757292458.upk",
        "persistUpk": "4060150713.upk",
        "npcMap": _RL_NPCS,
        "npcDisplayNames": _RL_NAMES,
        "exportedDir": SRC_DIR / "exported_city" / "02_Ngoai_Vi_Vien_Nghien_Cuu",
        "defaultZoom": 0.65,
    },
    {
        "mapId": "CenterCity",
        "displayName": "Trung Tâm Chủ Thành",
        "sceneName": "CenterCity",
        "targetPortalScene": "ResearchLab",
        "cityId": 202,
        "envUpk": "2788425833.upk",
        "persistUpk": "1770845037.upk",
        "npcMap": _CC_NPCS,
        "npcDisplayNames": _CC_NAMES,
        "exportedDir": SRC_DIR / "exported_city" / "01_Trung_Tam_Chu_Thanh",
        "defaultZoom": 0.65,
    },
]

PROTAGONISTS = [
    ("HT_ZJ_ZhuJueNan", SRC_DIR / "Fashion_3D_Web" / "glb" / "0167_HT_ZJ_ZhuJueNan.glb"),
    ("HT_ZJ_ZhuJueNv", SRC_DIR / "Fashion_3D_Web" / "glb" / "0168_HT_ZJ_ZhuJueNv.glb"),
]

ALPHA_MODE_BYTE = {"OPAQUE": 0, "MASK": 1, "BLEND": 2}


def is_fx_dummy(mesh_name: str) -> bool:
    low = mesh_name.lower()
    if low in ("5", "8", "9", "s_fx_plane", "s_fx_plane_001", "changjing_plane01"):
        return True
    for kw in PHASE1_SKIP_KEYWORDS:
        if kw in low:
            return True
    return False


def ue_to_unity_pos(loc_cm):
    return (loc_cm[0] / 100.0, loc_cm[2] / 100.0, -loc_cm[1] / 100.0)


def ue_to_unity_offset(offset_cm):
    # HOMainPawnCameraActor offsets are relative vectors in UE3 cm
    return (offset_cm[0] / 100.0, offset_cm[2] / 100.0, -offset_cm[1] / 100.0)


def is_foliage_cutout_material(mat_name: str, mesh_name: str) -> bool:
    """Only genuine foliage/plant/vine/flower/egg materials should use AlphaClip cutout;
    UE3 building MobileMaskTextures are specular/emissive masks (85-99.9% black) and MUST stay OPAQUE."""
    combined = (mat_name + " " + mesh_name).lower()
    if "shuixidaoguan" in combined:
        return False
    return any(k in combined for k in ("shu01", "shu02", "shu03", "yeshu", "cao0", "_cao", "_hua", "hua0", "zhiwu", "tengman", "mijing_dan"))


def classify_mesh(mesh_name: str, alpha_mode: str) -> str:
    low = mesh_name.lower()
    if "chuansong" in low:
        return "Portals"
    if ("shuimian" in low or "water" in low or "_shui" in low) and "shuixidaoguan" not in low and "shuichi" not in low:
        return "Water"
    if any(k in low for k in ("dimian", "dibiao", "jieti", "luya", "guangchang", "dizhuan", "daolu", "taijie", "diban")):
        return "Ground_Walkable"
    if "qiao" in low and "qiaoweilan" not in low:
        return "Ground_Walkable"
    if alpha_mode == "MASK" or any(
        k in low for k in ("shu0", "shuzu", "_shu", "cao", "hua0")
    ):
        # Keep soft plants/trees in Foliage_Props; solid street obstacles (huatan, qiche, zhangaiwu, wujian, shitou) go to Buildings_Structures for collision
        if "yanjiusuo" not in low and "daoguan" not in low and "chezhan" not in low and "npc" not in low and "zhujiaofang" not in low and "yuanzheng" not in low and "huatan" not in low:
            return "Foliage_Props"
    return "Buildings_Structures"


def write_utf8_str(buf: bytearray, s: str):
    b = s.encode("utf-8")
    buf.extend(struct.pack("<H", len(b)))
    buf.extend(b)


def write_pmesh(out_path: Path, submeshes: list):
    """
    submeshes: list of dicts {
        "mat_name": str, "tex_name": str, "alpha_mode": str, "double_sided": bool,
        "positions": [(x,y,z)...], "normals": [(nx,ny,nz)...],
        "uvs": [(u,v)...], "indices": [int...]
    }
    """
    out_path.parent.mkdir(parents=True, exist_ok=True)
    blob = bytearray()
    blob.extend(b"PMSH")
    blob.extend(struct.pack("<II", 1, len(submeshes)))

    for sm in submeshes:
        write_utf8_str(blob, sm["mat_name"])
        write_utf8_str(blob, sm["tex_name"])
        blob.extend(struct.pack("<BB", ALPHA_MODE_BYTE.get(sm["alpha_mode"], 0), 1 if sm["double_sided"] else 0))
        v_cnt = len(sm["positions"])
        i_cnt = len(sm["indices"])
        blob.extend(struct.pack("<II", v_cnt, i_cnt))
        for x, y, z in sm["positions"]:
            blob.extend(struct.pack("<3f", x, y, z))
        for nx, ny, nz in sm["normals"]:
            blob.extend(struct.pack("<3f", nx, ny, nz))
        for u, v in sm["uvs"]:
            blob.extend(struct.pack("<2f", u, v))
        if i_cnt:
            blob.extend(struct.pack(f"<{i_cnt}I", *sm["indices"]))

    out_path.write_bytes(blob)


def verify_winding(positions, normals, indices, label):
    if not indices:
        return 100.0
    pos_dot = 0
    total = 0
    step = max(1, (len(indices) // 3) // 1000)
    for t in range(0, len(indices) - 2, 3 * step):
        i0, i1, i2 = indices[t], indices[t + 1], indices[t + 2]
        v0, v1, v2 = positions[i0], positions[i1], positions[i2]
        ax, ay, az = v1[0] - v0[0], v1[1] - v0[1], v1[2] - v0[2]
        bx, by, bz = v2[0] - v0[0], v2[1] - v0[1], v2[2] - v0[2]
        cx = ay * bz - az * by
        cy = az * bx - ax * bz
        cz = ax * by - ay * bx
        n0, n1, n2 = normals[i0], normals[i1], normals[i2]
        nx = n0[0] + n1[0] + n2[0]
        ny = n0[1] + n1[1] + n2[1]
        nz = n0[2] + n1[2] + n2[2]
        d = cx * nx + cy * ny + cz * nz
        if d > 0:
            pos_dot += 1
        elif d == 0:
            pos_dot += 1
        total += 1
    pct = (100.0 * pos_dot / total) if total else 100.0
    if pct < 85.0:
        print(f"    [WARN] Winding check {label}: {pct:.1f}% CW-vs-normal")
    return pct


def snap_to_ground_triangles(gx: float, gz: float, ref_y: float, ground_tris: list) -> float:
    """Ray-test downward / vertical against Ground_Walkable triangles at (gx, gz), fallback to nearest vertex."""
    hits = []
    for (x0, y0, z0), (x1, y1, z1), (x2, y2, z2) in ground_tris:
        if gx < min(x0, x1, x2) - 0.05 or gx > max(x0, x1, x2) + 0.05:
            continue
        if gz < min(z0, z1, z2) - 0.05 or gz > max(z0, z1, z2) + 0.05:
            continue
        denom = (z1 - z2) * (x0 - x2) + (x2 - x1) * (z0 - z2)
        if abs(denom) < 1e-8:
            continue
        w0 = ((z1 - z2) * (gx - x2) + (x2 - x1) * (gz - z2)) / denom
        w1 = ((z2 - z0) * (gx - x2) + (x0 - x2) * (gz - z2)) / denom
        w2 = 1.0 - w0 - w1
        if w0 >= -0.02 and w1 >= -0.02 and w2 >= -0.02:
            y_hit = w0 * y0 + w1 * y1 + w2 * y2
            if abs(y_hit - ref_y) < 6.0:
                hits.append(y_hit)
    if hits:
        # Pick closest to ref_y (in case of overpass/bridge)
        return min(hits, key=lambda y: abs(y - ref_y))

    # Fallback: nearest triangle vertex within 5m
    best_y = ref_y
    best_d = 25.0
    for tri in ground_tris:
        for vx, vy, vz in tri:
            d2 = (vx - gx) ** 2 + (vz - gz) ** 2
            if d2 < best_d and abs(vy - ref_y) < 5.0:
                best_d = d2
                best_y = vy
    return best_y


NPC_FST_TEXTURE_OVERRIDES = {
    # 0057_HT_NPC_ZiLuoLan.glb embedded a 256x256 grayscale mask; real 512x512 DXT1 diffuse T_HT_ZJ_ZiLuoLan is in 845351188.fst.png @ 34453
    "HT_NPC_ZiLuoLan": (SRC_DIR / "assets" / "DataAndroid" / "845351188.fst.png", 34453, 512, 512),
}


_ETC1_TABLES = [(2, 8), (5, 17), (9, 29), (13, 42), (18, 60), (24, 80), (33, 106), (47, 183)]


def decode_etc1_rgb(data: bytes, w: int, h: int) -> Image.Image:
    """Pure-Python ETC1 decoder (big-endian 64-bit blocks, 4x4 texels, row-major block order)."""
    img = bytearray(w * h * 3)
    bi = 0
    for by in range(0, h, 4):
        for bx in range(0, w, 4):
            hi, lo = struct.unpack_from(">II", data, bi)
            bi += 8
            flip = hi & 1
            t1 = _ETC1_TABLES[(hi >> 5) & 7]
            t2 = _ETC1_TABLES[(hi >> 2) & 7]
            if (hi >> 1) & 1:
                r1, g1, b1 = (hi >> 27) & 31, (hi >> 19) & 31, (hi >> 11) & 31
                dr, dg, db = (hi >> 24) & 7, (hi >> 16) & 7, (hi >> 8) & 7
                dr, dg, db = [d - 8 if d >= 4 else d for d in (dr, dg, db)]
                c1 = [(c << 3) | (c >> 2) for c in (r1, g1, b1)]
                c2 = [((c & 31) << 3) | ((c & 31) >> 2) for c in (r1 + dr, g1 + dg, b1 + db)]
            else:
                c1 = [((hi >> s) & 15) * 17 for s in (28, 20, 12)]
                c2 = [((hi >> s) & 15) * 17 for s in (24, 16, 8)]
            for px in range(4):
                for py in range(4):
                    k = px * 4 + py
                    idx = (((lo >> (16 + k)) & 1) << 1) | ((lo >> k) & 1)
                    sub = (py >= 2) if flip else (px >= 2)
                    base = c2 if sub else c1
                    tb = t2 if sub else t1
                    mod = (tb[0], tb[1], -tb[0], -tb[1])[idx]
                    o = ((by + py) * w + (bx + px)) * 3
                    img[o] = max(0, min(255, base[0] + mod))
                    img[o + 1] = max(0, min(255, base[1] + mod))
                    img[o + 2] = max(0, min(255, base[2] + mod))
    return Image.frombytes("RGB", (w, h), bytes(img))


def decode_ue3_fst_dxt1_png(fst_path: Path, offset: int, width: int, height: int) -> bytes:
    """Decompress a UE3 TFC/FST DXT1 mip chunk and encode it as an RGB PNG."""
    raw = fst_path.read_bytes()
    magic, blk_sz, _sum_c, sum_u = struct.unpack_from("<4I", raw, offset)
    if magic not in (0x47E4C786, 0x9E2A83C1):
        raise ValueError(f"Unexpected UE3 chunk magic {hex(magic)} in {fst_path} @ {offset}")
    expected_bytes = (width * height) // 2
    if sum_u != expected_bytes:
        raise ValueError(f"Expected {expected_bytes} DXT1 bytes, got {sum_u} in {fst_path} @ {offset}")
    n_blocks = (sum_u + blk_sz - 1) // blk_sz
    pos = offset + 16
    blocks = [struct.unpack_from("<2I", raw, pos + i * 8) for i in range(n_blocks)]
    pos += n_blocks * 8
    dxt1 = bytearray()
    for cs, us in blocks:
        chunk = zlib.decompress(raw[pos : pos + cs])
        if len(chunk) != us:
            raise ValueError(f"Decompressed block size mismatch: {len(chunk)} != {us}")
        dxt1.extend(chunk)
        pos += cs
    # Android build: the payload is ETC1 (props still say PF_DXT1), so decode as ETC1 4x4 blocks
    im = decode_etc1_rgb(bytes(dxt1), width, height)
    buf = io.BytesIO()
    im.save(buf, format="PNG")
    return buf.getvalue()


def _parse_ue3_polys(raw: bytes, soff: int, ssz: int):
    """Parse a UE3 UPolys export (brush geometry): DbNum, DbMax, Owner, then FPoly records."""
    blob = raw[soff : soff + ssz]
    start = None
    for o in range(0, 40, 4):
        n, m = struct.unpack_from("<ii", blob, o)
        if 0 < n <= 4096 and n == m:
            start = o
            break
    if start is None:
        return None
    pos = start + 12
    polys = []
    for _ in range(n):
        pos += 48  # Base, Normal, TextureU, TextureV
        nv = struct.unpack_from("<i", blob, pos)[0]
        pos += 4
        if not (3 <= nv <= 64):
            return None
        polys.append([struct.unpack_from("<3f", blob, pos + i * 12) for i in range(nv)])
        pos += nv * 12 + 80  # vertices + fixed FPoly trailer (flags, actor, material, item name, links, lightmass)
    return polys


def extract_blocking_volumes(upk_path: Path, label: str):
    """Extract original UE3 BlockingVolume brushes as Unity-space collision triangle meshes."""
    raw, names, exports = bcmm.load_uncompressed_upk(str(upk_path))
    polys_refs = {e[0] + 1 for e in exports if e[1] == "Polys"}
    volumes = []
    for e in exports:
        if e[1] != "BlockingVolume":
            continue
        pr = bcmm.get_props(raw, names, e[4], e[5])
        brush = pr.get("Brush")
        if not brush or brush < 1 or brush > len(exports):
            continue
        me = exports[brush - 1]
        mblob = raw[me[4] : me[4] + me[5]]
        pref = None
        for o in range(0, len(mblob) - 3, 4):
            v = struct.unpack_from("<i", mblob, o)[0]
            if v in polys_refs:
                pref = v
        if pref is None:
            continue
        pe = exports[pref - 1]
        polys = _parse_ue3_polys(raw, pe[4], pe[5])
        if not polys:
            continue

        loc = pr.get("Location", (0.0, 0.0, 0.0))
        rot = pr.get("Rotation", (0.0, 0.0, 0.0))
        ds = pr.get("DrawScale", 1.0) or 1.0
        ds3 = pr.get("DrawScale3D", (1.0, 1.0, 1.0))
        pivot = pr.get("PrePivot", (0.0, 0.0, 0.0))
        R = bcmm.ue_rot_matrix(rot[0], rot[1], rot[2])
        sx, sy, sz = ds * ds3[0], ds * ds3[1], ds * ds3[2]

        verts, tris = [], []
        for poly in polys:
            base = len(verts) // 3
            for vx, vy, vz in poly:
                lx, ly, lz = (vx - pivot[0]) * sx, (vy - pivot[1]) * sy, (vz - pivot[2]) * sz
                wx = lx * R[0][0] + ly * R[1][0] + lz * R[2][0] + loc[0]
                wy = lx * R[0][1] + ly * R[1][1] + lz * R[2][1] + loc[1]
                wz = lx * R[0][2] + ly * R[1][2] + lz * R[2][2] + loc[2]
                ux, uy, uz = ue_to_unity_pos((wx, wy, wz))
                verts.extend((round(ux, 4), round(uy, 4), round(uz, 4)))
            for k in range(1, len(poly) - 1):
                # Double-sided so the CharacterController is blocked regardless of brush winding
                tris.extend((base, base + k, base + k + 1))
                tris.extend((base, base + k + 1, base + k))
        volumes.append({"name": f"{label}_BlockingVolume_{e[2]}", "verts": verts, "tris": tris})
    return volumes


def parse_psa_file(psa_path: Path):
    """Parse an ActorX .psa file into (psa_bones, anims_info, raw_keys_bytes)."""
    psa = psa_path.read_bytes()
    pos = 0
    chunks = {}
    while pos + 32 <= len(psa):
        cid, _fl, sz, cnt = struct.unpack_from("<20s3i", psa, pos)
        cname = cid.split(b"\x00")[0].decode("latin1", errors="ignore")
        chunks[cname] = (sz, cnt, psa[pos + 32 : pos + 32 + sz * cnt])
        pos += 32 + sz * cnt
    if "BONENAMES" not in chunks or "ANIMINFO" not in chunks or "ANIMKEYS" not in chunks:
        return [], [], b""
    b_sz, b_cnt, b_dat = chunks["BONENAMES"]
    psa_bones = [b_dat[i * b_sz : i * b_sz + 64].split(b"\x00")[0].decode("latin1", errors="ignore") for i in range(b_cnt)]
    a_sz, a_cnt, a_dat = chunks["ANIMINFO"]
    anims_info = []
    for a_i in range(a_cnt):
        off = a_i * a_sz
        aname = a_dat[off : off + 64].split(b"\x00")[0].decode("latin1", errors="ignore")
        tbones, _rinc, _kcomp, _kquot, _kred, _ttime, arate, _sbone, fframe, nframes = struct.unpack_from("<4i3f3i", a_dat, off + 128)
        if nframes > 0:
            anims_info.append((aname, tbones, arate, fframe, nframes))
    return psa_bones, anims_info, chunks["ANIMKEYS"][2]


def extract_animated_building_pchar(
    mesh_name: str,
    gltf_path: Path,
    mat_info: dict,
    tex_map: dict,
    tex_dst_dir: Path,
    pchar_out_dir: Path,
) -> dict:
    """Extract a SkeletalMesh3 building/prop (.gltf + .bin) and its matching .psa animation into a multi-submesh .pchar."""
    gltf = json.loads(gltf_path.read_text(encoding="utf-8"))
    raw_bin = gltf_path.with_suffix(".bin").read_bytes()

    fmt_map = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
    ncomp_map = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

    def get_acc(idx):
        a = gltf["accessors"][idx]
        bv = gltf["bufferViews"][a["bufferView"]]
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        fch, fsz = fmt_map[a["componentType"]]
        nc = ncomp_map[a["type"]]
        st = struct.Struct("<" + fch * nc)
        stride = bv.get("byteStride", 0) or (fsz * nc)
        res = [st.unpack_from(raw_bin, off + i * stride) for i in range(a["count"])]
        if a.get("normalized") and a["componentType"] == 5121:
            res = [tuple(v / 255.0 for v in row) for row in res]
        return res

    nodes_json = gltf.get("nodes", [])
    parent_map = [-1] * len(nodes_json)
    for pi, nd in enumerate(nodes_json):
        for ci in nd.get("children", []):
            parent_map[ci] = pi

    nodes = []
    node_name_to_idx = {}
    bind_t_gltf = {}
    for i, nd in enumerate(nodes_json):
        nm = nd.get("name", f"Node_{i}")
        node_name_to_idx[nm] = i
        t = list(nd.get("translation", [0.0, 0.0, 0.0]))
        r = list(nd.get("rotation", [0.0, 0.0, 0.0, 1.0]))
        s = list(nd.get("scale", [1.0, 1.0, 1.0]))
        bind_t_gltf[nm] = t
        nodes.append({
            "name": nm,
            "parent": parent_map[i],
            "t": (t[0], t[1], -t[2]),
            "r": (-r[0], -r[1], r[2], r[3]),
            "s": tuple(s),
        })

    skin = gltf["skins"][0]
    joints = skin["joints"]
    root_bone = skin.get("skeleton", joints[0])
    ibms_unity = [convert_gltf_ibm_to_unity(m) for m in get_acc(skin["inverseBindMatrices"])]

    submeshes_out = []
    mats_json = gltf.get("materials", [])
    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            attrs = prim["attributes"]
            p_pos = get_acc(attrs["POSITION"])
            p_nrm = get_acc(attrs["NORMAL"]) if "NORMAL" in attrs else [(0.0, 1.0, 0.0)] * len(p_pos)
            p_uv = get_acc(attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else [(0.0, 0.0)] * len(p_pos)
            p_jnt = get_acc(attrs["JOINTS_0"]) if "JOINTS_0" in attrs else [(0, 0, 0, 0)] * len(p_pos)
            p_wgt = get_acc(attrs["WEIGHTS_0"]) if "WEIGHTS_0" in attrs else [(1.0, 0.0, 0.0, 0.0)] * len(p_pos)
            p_idx = [t[0] for t in get_acc(prim["indices"])] if "indices" in prim else list(range(len(p_pos)))

            pos_u = [(x, y, -z) for x, y, z in p_pos]
            nrm_u = [(nx, ny, -nz) for nx, ny, nz in p_nrm]
            uv_u = [(u, 1.0 - v) for u, v in p_uv]
            idx_u = []
            for i in range(0, len(p_idx) - 2, 3):
                idx_u.extend((p_idx[i], p_idx[i + 2], p_idx[i + 1]))

            m_idx = prim.get("material")
            mkey = mats_json[m_idx]["name"] if (m_idx is not None and m_idx < len(mats_json)) else mesh_name
            minfo = mat_info.get(mkey.lower()) or mat_info.get(mkey.lower().replace("_mat", ""))
            tex_path = minfo["png_path"] if (minfo and os.path.exists(minfo["png_path"])) else None
            if tex_path and tex_path.lower().endswith("_rgba.png") and not is_foliage_cutout_material(mkey, mesh_name):
                orig_rgb = tex_path[:-9] + ".png"
                if os.path.exists(orig_rgb):
                    tex_path = orig_rgb
                else:
                    stem_no_rgba = os.path.splitext(os.path.basename(tex_path))[0][:-5].lower()
                    tex_path = tex_map.get(stem_no_rgba, tex_path)
            if not tex_path:
                ml = mkey.lower()
                if ml == "ht_cj_zhucheng_gaoshipai_03_mat":
                    tex_path = tex_map.get("th_zhucheng_gaoshipai_03")
                elif ml == "ht_zhucheng_lupai02_mat":
                    tex_path = tex_map.get("te_zhucheng_lupai_d") or tex_map.get("te_zhucheng_lupai_d_rgba")

            tex_name = ""
            if tex_path and os.path.exists(tex_path):
                tex_name = os.path.basename(tex_path)
                dst_png = tex_dst_dir / tex_name
                if not dst_png.exists():
                    shutil.copy2(tex_path, dst_png)

            submeshes_out.append({
                "tex_name": tex_name,
                "pos_u": pos_u,
                "nrm_u": nrm_u,
                "uv_u": uv_u,
                "jnt_raw": p_jnt,
                "wgt_raw": p_wgt,
                "idx_u": idx_u,
            })

    # Find matching .psa in the package folder
    pkg_root = gltf_path.parent.parent
    psas = list(pkg_root.rglob("*.psa"))
    stem_low = gltf_path.stem.lower()
    best_psa = next(
        (
            p for p in psas
            if stem_low in p.stem.lower()
            or p.stem.lower().replace("_anims", "").replace("_anim", "").replace("set_matinee", "") in stem_low
        ),
        None,
    )

    clips_out = []
    if best_psa and best_psa.exists():
        psa_bones, anims_info, k_dat = parse_psa_file(best_psa)
        b_cnt = len(psa_bones)
        # Prefer Idle_A or first sequence
        chosen_seq = next((a for a in anims_info if a[0] == "Idle_A"), anims_info[0] if anims_info else None)
        if chosen_seq and b_cnt > 0:
            aname, _tbones, arate, fframe, nframes = chosen_seq
            fps = arate if arate > 1.0 else 30.0
            times = [f / fps for f in range(nframes)]
            max_time = times[-1] if times else 0.0
            tracks = []

            for b_i, bname in enumerate(psa_bones):
                if bname not in node_name_to_idx:
                    continue
                ni = node_name_to_idx[bname]
                bt = bind_t_gltf.get(bname, [0.0, 0.0, 0.0])

                ts_g = []
                qs_u = []
                prev_q = None
                for f in range(nframes):
                    k_off = ((fframe + f) * b_cnt + b_i) * 32
                    if k_off + 32 > len(k_dat):
                        break
                    px, py, pz, qx, qy, qz, qw, _ = struct.unpack_from("<8f", k_dat, k_off)
                    ts_g.append((px / 100.0, pz / 100.0, -py / 100.0))
                    # glTF q = (qx, qz, -qy, -qw) -> Unity LH q = (-qx_g, -qy_g, qz_g, qw_g) = (-qx, -qz, -qy, -qw)
                    uq = (-qx, -qz, -qy, -qw)
                    if prev_q is not None:
                        dot = prev_q[0] * uq[0] + prev_q[1] * uq[1] + prev_q[2] * uq[2] + prev_q[3] * uq[3]
                        if dot < 0.0:
                            uq = (-uq[0], -uq[1], -uq[2], -uq[3])
                    prev_q = uq
                    qs_u.append(uq)

                if len(ts_g) == nframes:
                    t0 = ts_g[0]
                    t_span = max(max(abs(t[k] - t0[k]) for k in range(3)) for t in ts_g)
                    if t_span > 1e-4:
                        uvals_t = [
                            (
                                bt[0] + (t[0] - t0[0]),
                                bt[1] + (t[1] - t0[1]),
                                -(bt[2] + (t[2] - t0[2])),
                            )
                            for t in ts_g
                        ]
                        tracks.append({"node": ni, "path": 0, "times": times, "values": uvals_t})
                    tracks.append({"node": ni, "path": 1, "times": times, "values": qs_u})

            if tracks:
                clips_out.append({"name": "Idle_A", "duration": max_time, "tracks": tracks})

    pchar_out_dir.mkdir(parents=True, exist_ok=True)
    pchar_path = pchar_out_dir / f"{mesh_name}.pchar"

    blob = bytearray()
    blob.extend(b"PCHR")
    blob.extend(struct.pack("<II", 1, len(nodes)))
    for nd in nodes:
        write_utf8_str(blob, nd["name"])
        blob.extend(struct.pack("<i", nd["parent"]))
        blob.extend(struct.pack("<3f", *nd["t"]))
        blob.extend(struct.pack("<4f", *nd["r"]))
        blob.extend(struct.pack("<3f", *nd["s"]))

    blob.extend(struct.pack("<iI", root_bone, len(joints)))
    for j in joints:
        blob.extend(struct.pack("<i", j))
    for ibm in ibms_unity:
        blob.extend(struct.pack("<16f", *ibm))

    blob.extend(struct.pack("<I", len(submeshes_out)))
    for sm in submeshes_out:
        write_utf8_str(blob, sm["tex_name"])
        v_cnt = len(sm["pos_u"])
        blob.extend(struct.pack("<I", v_cnt))
        for p in sm["pos_u"]:
            blob.extend(struct.pack("<3f", *p))
        for n in sm["nrm_u"]:
            blob.extend(struct.pack("<3f", *n))
        for uv in sm["uv_u"]:
            blob.extend(struct.pack("<2f", *uv))
        for jj in sm["jnt_raw"]:
            blob.extend(struct.pack("<4i", jj[0], jj[1], jj[2], jj[3]))
        for ww in sm["wgt_raw"]:
            s_w = ww[0] + ww[1] + ww[2] + ww[3]
            if s_w > 1e-6:
                blob.extend(struct.pack("<4f", ww[0] / s_w, ww[1] / s_w, ww[2] / s_w, ww[3] / s_w))
            else:
                blob.extend(struct.pack("<4f", 1.0, 0.0, 0.0, 0.0))
        blob.extend(struct.pack("<I", len(sm["idx_u"])))
        blob.extend(struct.pack(f"<{len(sm['idx_u'])}I", *sm["idx_u"]))

    blob.extend(struct.pack("<I", len(clips_out)))
    for cl in clips_out:
        write_utf8_str(blob, cl["name"])
        blob.extend(struct.pack("<fI", cl["duration"], len(cl["tracks"])))
        for tr in cl["tracks"]:
            kcnt = len(tr["times"])
            blob.extend(struct.pack("<iBI", tr["node"], tr["path"], kcnt))
            blob.extend(struct.pack(f"<{kcnt}f", *tr["times"]))
            for val in tr["values"]:
                blob.extend(struct.pack(f"<{len(val)}f", *val))

    pchar_path.write_bytes(blob)
    return {
        "meshName": mesh_name,
        "pcharPath": pchar_path.relative_to(DST_ROOT).as_posix(),
        "submeshes": len(submeshes_out),
        "clips": [c["name"] for c in clips_out],
    }


def snap_npc_to_walkable_surface(gx: float, gz: float, raw_y: float, ground_tris: list, building_tris: list) -> float:
    """Ray-test downward from slightly above raw_y to land on the highest walkable deck (not bridge undersides)."""
    def collect_hits(tris):
        hits = []
        for (x0, y0, z0), (x1, y1, z1), (x2, y2, z2) in tris:
            if gx < min(x0, x1, x2) - 0.05 or gx > max(x0, x1, x2) + 0.05:
                continue
            if gz < min(z0, z1, z2) - 0.05 or gz > max(z0, z1, z2) + 0.05:
                continue
            denom = (z1 - z2) * (x0 - x2) + (x2 - x1) * (z0 - z2)
            if abs(denom) < 1e-8:
                continue
            w0 = ((z1 - z2) * (gx - x2) + (x2 - x1) * (gz - z2)) / denom
            w1 = ((z2 - z0) * (gx - x2) + (x0 - x2) * (gz - z2)) / denom
            w2 = 1.0 - w0 - w1
            if w0 >= -0.02 and w1 >= -0.02 and w2 >= -0.02:
                y_hit = w0 * y0 + w1 * y1 + w2 * y2
                if (raw_y - 2.6) <= y_hit <= (raw_y + 0.25):
                    hits.append(y_hit)
        return hits

    g_hits = collect_hits(ground_tris)
    if g_hits:
        return max(g_hits)

    b_hits = collect_hits(building_tris)
    if b_hits:
        return max(b_hits)

    return snap_to_ground_triangles(gx, gz, raw_y - 1.35, ground_tris)


def extract_persistent_metadata(persist_upk_path: Path, cfg: dict):
    raw, names, exports = bcmm.load_uncompressed_upk(str(persist_upk_path))
    ni_npcid = names.index("NPCID") if "NPCID" in names else -1

    player_start = None
    cam_props = None
    path_nodes = []
    npcs = []

    for _, oname, onum, _, soff, ssz in exports:
        if oname == "PlayerStart":
            pr = bcmm.get_props(raw, names, soff, ssz)
            loc = pr.get("Location", (0.0, 0.0, 0.0))
            rot = pr.get("Rotation", (0.0, 0.0, 0.0))
            ux, uy, uz = ue_to_unity_pos(loc)
            # UE3 yaw + 90 -> Unity yaw
            uyaw = (rot[1] + 90.0) % 360.0
            player_start = {"x": ux, "y": uy, "z": uz, "yaw": uyaw, "ueLocation": list(loc), "ueRotation": list(rot)}
        elif oname == "HOMainPawnCameraActor":
            pr = bcmm.get_props(raw, names, soff, ssz)
            fov = pr.get("FOVAngle", 36.0)
            min_off = ue_to_unity_offset(pr.get("MinOffsetLocation", (1500.0, 1500.0, 600.0)))
            max_off = ue_to_unity_offset(pr.get("MaxOffsetLocation", (2300.0, 2300.0, 1800.0)))
            min_rot = pr.get("MinOffsetRotation", (-15.0, -135.0, 0.0))
            max_rot = pr.get("MaxOffsetRotation", (-30.0, -135.0, 0.0))
            cam_props = {
                "horizontalFov": round(fov, 3),
                "minOffset": [round(v, 4) for v in min_off],
                "maxOffset": [round(v, 4) for v in max_off],
                "minPitch": round(-min_rot[0], 3),
                "maxPitch": round(-max_rot[0], 3),
                "fixedYaw": round(min_rot[1] + 90.0, 3),
                "defaultZoom": cfg["defaultZoom"],
            }
        elif oname == "HTPathFindNode":
            pr = bcmm.get_props(raw, names, soff, ssz)
            loc = pr.get("Location")
            if loc:
                ux, uy, uz = ue_to_unity_pos(loc)
                path_nodes.append([round(ux, 3), round(uy, 3), round(uz, 3)])
        elif oname == "HOQuestNPCPawn":
            pr = bcmm.get_props(raw, names, soff, ssz)
            loc = pr.get("Location")
            if not loc:
                continue
            rot = pr.get("Rotation", (0.0, 0.0, 0.0))
            ds = pr.get("DrawScale", 1.1)
            if ds is None or ds <= 0.01:
                ds = 1.1
            npcid = None
            if ni_npcid != -1:
                hit = raw[soff : soff + ssz].find(struct.pack("<i", ni_npcid))
                if hit != -1 and hit + 28 <= ssz:
                    npcid = struct.unpack_from("<i", raw, soff + hit + 24)[0]
            # In Neo Town (4060150713.upk), HOQuestNPCPawn 4 has default unserialized NPCID = 1001 (Zinnia)
            if npcid is None and cfg["cityId"] == 201 and 1001 in cfg["npcMap"]:
                npcid = 1001
            mesh_name = cfg["npcMap"].get(npcid)
            if mesh_name:
                ux, uy, uz = ue_to_unity_pos(loc)
                npcs.append({
                    "npcId": npcid,
                    "meshName": mesh_name,
                    "displayName": cfg["npcDisplayNames"].get(npcid, mesh_name),
                    "position": [ux, uy, uz],
                    # UE3 NPC forward at Yaw=0 is +Y_ue (-Z_u). Local NPC .pmesh faces -Z_u, so Unity Euler Y = Yaw_ue!
                    "yaw": round(rot[1] % 360.0, 3),
                    "drawScale": round(ds, 3),
                    "scale": 0.72,
                })

    return player_start, cam_props, path_nodes, npcs


def build_composite_water_textures(tex_map: dict, tex_dst_dir: Path):
    """Synthesize original UE3 two-layer water textures from xinshoucun_water_01/02/03:
    - xinshoucun_water_base_RGBA.png (HT_ZhuCheng_Water01_Mat): bright sky-blue water_02 + subtle water_01 caustics (alpha 88%).
    - xinshoucun_water_caustic_RGBA.png (HT_ZhuCheng_Water02_Mat): scrolling wave foam/caustic overlay 5cm above (water_03 mask + water_01)."""
    base_dst = tex_dst_dir / "xinshoucun_water_base_RGBA.png"
    caustic_dst = tex_dst_dir / "xinshoucun_water_caustic_RGBA.png"
    p1 = tex_map.get("xinshoucun_water_01")
    p2 = tex_map.get("xinshoucun_water_02")
    p3 = tex_map.get("xinshoucun_water_03")
    if not (p1 and p2 and p3 and os.path.exists(p1) and os.path.exists(p2) and os.path.exists(p3)):
        return
    from PIL import Image
    im1 = Image.open(p1).convert("RGB").resize((256, 256), Image.BILINEAR)
    im2 = Image.open(p2).convert("RGB").resize((256, 256), Image.BILINEAR)
    im3 = Image.open(p3).convert("L").resize((256, 256), Image.BILINEAR)
    px1 = im1.load()
    px2 = im2.load()
    px3 = im3.load()

    out_base = Image.new("RGBA", (256, 256))
    pb = out_base.load()
    out_top = Image.new("RGBA", (256, 256))
    pt = out_top.load()

    for y in range(256):
        for x in range(256):
            r1, g1, b1 = px1[x, y]
            r2, g2, b2 = px2[x, y]
            m3 = px3[x, y]
            rb = min(255, int(r2 + r1 * 0.45))
            gb = min(255, int(g2 + g1 * 0.45))
            bb = min(255, int(b2 + b1 * 0.45))
            pb[x, y] = (rb, gb, bb, 224)

            c_str = max(r1, g1, b1)
            a_top = min(255, int(m3 * 0.65 + c_str * 0.45))
            pt[x, y] = (215, 250, 255, a_top)

    out_base.save(base_dst)
    out_top.save(caustic_dst)


def copy_portal_fx_assets(map_id: str, pkg_dir: str, tex_map: dict, tex_dst_dir: Path, map_export_dir: Path):
    """Copy original UE3 portal & MiJing (Secret Realm) FX textures and S_FX_luoxuan.pmesh so Unity can render authentic portal light & vortex effects."""
    fx_tex_keys = [
        "t_fx_chuansongmen_01",
        "te_zhucheng_chuansongmen_alpha",
        "yuan_01",
        "yuan_02",
        "yuan_03",
        "ring_02",
        "ring_03",
        "ring_04",
        "t_fx_jinhua_d",
        "t_fx_of_0200",
        "t_fx_guiwang_01",
        "t_fx_mijing_dotadd",
        "t_fx_flareringshaft",
        "ray",
        "te_mj_guang",
    ]
    for k in fx_tex_keys:
        src = tex_map.get(k)
        if src and os.path.exists(src):
            dst = tex_dst_dir / os.path.basename(src)
            if not dst.exists():
                shutil.copy2(src, dst)

    # Shared UE3 VFX package textures (T_FX_move_004 soft core glow & fractalnoise_02 plasma vortex)
    extra_fx = [
        SRC_DIR / "Xuat_Hieu_Ung_VFX" / "2305611563" / "2305611563" / "Texture2D" / "T_FX_move_004.png",
        SRC_DIR / "Xuat_Hieu_Ung_VFX" / "1340769899" / "1340769899" / "Texture2D" / "fractalnoise_02.png",
    ]
    for ep in extra_fx:
        if ep.exists():
            dst = tex_dst_dir / ep.name
            if not dst.exists():
                shutil.copy2(ep, dst)

    # Bake RGBA twins (alpha = luminance) for FX textures + procedural soft glow orb
    import math as _m
    for fx_png in list(tex_dst_dir.glob("*.png")):
        n = fx_png.name
        if n.endswith("_FXA.png") or not any(k in n.lower() for k in ("t_fx_", "yuan_", "ring_", "ray.", "fractalnoise")):
            continue
        im = Image.open(fx_png).convert("RGB")
        px = im.load()
        out = Image.new("RGBA", im.size)
        po = out.load()
        for y in range(im.size[1]):
            for x in range(im.size[0]):
                r, g, b = px[x, y]
                a = max(r, g, b)
                if a < 4:
                    po[x, y] = (255, 255, 255, 0)
                else:
                    po[x, y] = (min(255, r * 255 // a), min(255, g * 255 // a), min(255, b * 255 // a), a)
        out.save(tex_dst_dir / (fx_png.stem + "_FXA.png"))
    glow = Image.new("RGBA", (128, 128))
    pg = glow.load()
    for y in range(128):
        for x in range(128):
            d = _m.hypot((x - 63.5) / 64.0, (y - 63.5) / 64.0)
            f = max(0.0, 1.0 - d)
            a = int(255 * (f ** 1.8))
            core = max(0.0, 1.0 - d / 0.45) ** 1.5
            pg[x, y] = (int(120 + 135 * core), int(205 + 50 * core), 255, a)
    glow.save(tex_dst_dir / "FX_SoftGlow_FXA.png")

    # Export S_FX_luoxuan.gltf (spiral vortex cone mesh used by P_FX_mijing in CenterCity)
    for root, _dirs, files in os.walk(pkg_dir):
        for f in files:
            if f.lower() == "s_fx_luoxuan.gltf":
                gp = os.path.join(root, f)
                prims = bcmm.read_gltf_mesh_data(gp)
                if prims:
                    pr = prims[0]
                    pos_u = [(x, y, -z) for x, y, z in pr["positions"]]
                    nrm_u = [(nx, ny, -nz) for nx, ny, nz in pr["normals"]]
                    uv_u = [(u, 1.0 - v) for u, v in pr["uvs"]]
                    inds = pr["indices"]
                    idx_u = []
                    for i in range(0, len(inds) - 2, 3):
                        idx_u.extend((inds[i], inds[i + 2], inds[i + 1]))
                    write_pmesh(
                        map_export_dir / "S_FX_luoxuan.pmesh",
                        [{
                            "mat_name": "MI_FX_zhuangjiadabai_shield02",
                            "tex_name": "T_FX_of_0200.png",
                            "alpha_mode": "BLEND",
                            "double_sided": True,
                            "positions": pos_u,
                            "normals": nrm_u,
                            "uvs": uv_u,
                            "indices": idx_u,
                        }],
                    )
                break


def extract_map(cfg: dict):
    map_id = cfg["mapId"]
    env_upk = SRC_DIR / "decrypted_maps" / cfg["envUpk"]
    persist_upk = SRC_DIR / "decrypted_maps" / cfg["persistUpk"]
    pkg_dir = str(cfg["exportedDir"])

    print(f"\n=== Extracting Map: {map_id} ({cfg['displayName']}) ===")
    mat_info, tex_map = bcmm.prepare_materials_and_textures(pkg_dir)

    orig_skip = bcmm.is_fx_dummy_mesh
    bcmm.is_fx_dummy_mesh = is_fx_dummy
    try:
        placements = bcmm.extract_map_placements(str(env_upk), pkg_dir)
    finally:
        bcmm.is_fx_dummy_mesh = orig_skip

    print(f"  Placements loaded: {len(placements)}")

    mesh_cache = {}
    for _, gp, _, _, _, _ in placements:
        if gp not in mesh_cache:
            mesh_cache[gp] = bcmm.read_gltf_mesh_data(gp)

    # First pass: bounds in Unity space excluding water planes
    main_xs, main_ys, main_zs = [], [], []
    portal_positions = []
    for m_name, gp, tr, rt, sc, sc3 in placements:
        is_water = any(w in m_name.lower() for w in ("shuimian", "_shui", "water")) and "shuixidaoguan" not in m_name.lower()
        is_skeletal = "skeletalmesh3" in gp.lower()
        if "chuansongmen" in m_name.lower():
            portal_positions.append(ue_to_unity_pos(tr))
        if is_water:
            continue
        R = bcmm.ue_rot_matrix(rt[0], rt[1], rt[2])
        sx, sy, sz = sc * sc3[0], sc * sc3[1], sc * sc3[2]
        tx, ty, tz = tr[0] / 100.0, tr[1] / 100.0, tr[2] / 100.0
        for prim in mesh_cache.get(gp, []):
            pts = prim["positions"]
            for xg, yg, zg in pts[:: max(1, len(pts) // 25)]:
                # UModel exports SkeletalMesh3 rotated +90° relative to C: (x_g,y_g,z_g)=(-y_ue,z_ue,x_ue) -> inverse C(z,-x,y)
                lx, ly, lz = (zg, -xg, yg) if is_skeletal else (xg, zg, yg)
                xue, yue, zue = lx * sx, ly * sy, lz * sz
                wx = xue * R[0][0] + yue * R[1][0] + zue * R[2][0] + tx
                wy = xue * R[0][1] + yue * R[1][1] + zue * R[2][1] + ty
                wz = xue * R[0][2] + yue * R[1][2] + zue * R[2][2] + tz
                ux, uy, uz = wx, wz, -wy
                main_xs.append(ux)
                main_ys.append(uy)
                main_zs.append(uz)

    bmin = [min(main_xs), min(main_ys), min(main_zs)]
    bmax = [max(main_xs), max(main_ys), max(main_zs)]
    cmin = [bmin[0] - 2.0, bmin[1] - 2.0, bmin[2] - 2.0]
    cmax = [bmax[0] + 2.0, bmax[1] + 2.0, bmax[2] + 2.0]

    # Build semantic groups -> mat_key -> geometry
    groups = {
        "Ground_Walkable": {},
        "Buildings_Structures": {},
        "Foliage_Props": {},
        "Water": {},
        "Portals": {},
    }
    ground_tris = []
    building_tris = []
    skeletal_collider_tris = {"positions": [], "normals": [], "uvs": [], "indices": [], "mat_name": "AnimatedCollider", "alpha_mode": "OPAQUE"}
    animated_buildings = []
    extracted_anim_bldg_pchars = {}
    tex_dst_dir = ASSETS_GAME_DIR / "Maps" / map_id / "Textures"
    tex_dst_dir.mkdir(parents=True, exist_ok=True)
    map_export_dir = EXPORT_DATA_DIR / "Maps" / map_id
    map_export_dir.mkdir(parents=True, exist_ok=True)
    anim_bldg_pchar_dir = map_export_dir / "AnimatedBuildings"

    for m_name, gp, tr, rt, sc, sc3 in placements:
        is_water = any(w in m_name.lower() for w in ("shuimian", "_shui", "water")) and "shuixidaoguan" not in m_name.lower() and "shuichi" not in m_name.lower()
        is_skeletal = "skeletalmesh3" in gp.lower()
        R = bcmm.ue_rot_matrix(rt[0], rt[1], rt[2])
        sx, sy, sz = sc * sc3[0], sc * sc3[1], sc * sc3[2]
        tx, ty, tz = tr[0] / 100.0, tr[1] / 100.0, tr[2] / 100.0
        flip_w = (sx * sy * sz) < 0.0
        inv_sx = (1.0 / sx) if abs(sx) > 1e-6 else 1.0
        inv_sy = (1.0 / sy) if abs(sy) > 1e-6 else 1.0
        inv_sz = (1.0 / sz) if abs(sz) > 1e-6 else 1.0

        if is_skeletal:
            gp_path = Path(gp)
            bldg_mesh_name = gp_path.stem
            if bldg_mesh_name not in extracted_anim_bldg_pchars:
                extracted_anim_bldg_pchars[bldg_mesh_name] = extract_animated_building_pchar(
                    bldg_mesh_name, gp_path, mat_info, tex_map, tex_dst_dir, anim_bldg_pchar_dir
                )
            pchar_meta = extracted_anim_bldg_pchars[bldg_mesh_name]
            animated_buildings.append({
                "meshName": bldg_mesh_name,
                "pcharPath": pchar_meta["pcharPath"],
                "position": [round(tx, 4), round(tz, 4), round(-ty, 4)],
                "yaw": round(rt[1], 4),
                "scale": [round(sx, 4), round(sz, 4), round(sy, 4)],
            })

        for prim in mesh_cache.get(gp, []):
            mkey = prim["mat_name"]
            if is_water:
                # Original UE3 stacks two water StaticMeshComponents 5cm apart vertically:
                # bottom layer (-699.0 in ResearchLab, +0.1 in CenterCity) -> HT_ZhuCheng_Water01_Mat (sky-blue base)
                # top layer (-694.0 in ResearchLab, +5.0 in CenterCity) -> HT_ZhuCheng_Water02_Mat (scrolling foam/caustics)
                is_upper_water = (map_id == "ResearchLab" and tr[2] >= -696.0) or (map_id == "CenterCity" and tr[2] >= 2.5)
                mkey = "HT_ZhuCheng_Water02_Mat" if is_upper_water else "HT_ZhuCheng_Water01_Mat"
            elif mkey == "dummy_material_0":
                if "taijie" in m_name.lower():
                    mkey = "HT_DaZhuCheng_TaiJie_Mat"
                elif "mijing_cao" in m_name.lower():
                    continue
                else:
                    continue
            minfo = mat_info.get(mkey.lower()) or mat_info.get(mkey.lower().replace("_mat", ""))
            amode = minfo["alpha_mode"] if minfo else "OPAQUE"
            if amode == "MASK" and not is_foliage_cutout_material(mkey, m_name):
                amode = "OPAQUE"
            if is_water:
                amode = "BLEND"
            grp_name = classify_mesh(m_name, amode)
            mat_dict = groups[grp_name]

            if is_skeletal:
                g = skeletal_collider_tris
            else:
                if mkey not in mat_dict:
                    mat_dict[mkey] = {
                        "positions": [],
                        "normals": [],
                        "uvs": [],
                        "indices": [],
                        "mat_name": mkey,
                        "alpha_mode": amode,
                    }
                g = mat_dict[mkey]
            base_v = len(g["positions"])

            t_pos = []
            for (xg, yg, zg), (nx, ny, nz), (u, v) in zip(prim["positions"], prim["normals"], prim["uvs"]):
                # UModel exports SkeletalMesh3 rotated +90° relative to UE3: inverse C(zg, -xg, yg)
                lx, ly, lz = (zg, -xg, yg) if is_skeletal else (xg, zg, yg)
                xue, yue, zue = lx * sx, ly * sy, lz * sz
                wx = xue * R[0][0] + yue * R[1][0] + zue * R[2][0] + tx
                wy = xue * R[0][1] + yue * R[1][1] + zue * R[2][1] + ty
                wz = xue * R[0][2] + yue * R[1][2] + zue * R[2][2] + tz

                ux, uy, uz = wx, wz, -wy

                # Inverse-transpose normal transform for non-uniform / mirrored Scale3D
                lnx, lny, lnz = (nz, -nx, ny) if is_skeletal else (nx, nz, ny)
                nx_u, ny_u, nz_u = lnx * inv_sx, lny * inv_sy, lnz * inv_sz
                wnx = nx_u * R[0][0] + ny_u * R[1][0] + nz_u * R[2][0]
                wny = nx_u * R[0][1] + ny_u * R[1][1] + nz_u * R[2][1]
                wnz = nx_u * R[0][2] + ny_u * R[1][2] + nz_u * R[2][2]
                unx, uny, unz = wnx, wnz, -wny
                nl = math.sqrt(unx * unx + uny * uny + unz * unz) or 1.0
                unx, uny, unz = unx / nl, uny / nl, unz / nl

                pt = (ux, uy, uz)
                g["positions"].append(pt)
                g["normals"].append((unx, uny, unz))
                g["uvs"].append((u, 1.0 - v))
                t_pos.append(pt)

            inds = prim["indices"]
            for i in range(0, len(inds) - 2, 3):
                i0, i1, i2 = inds[i], inds[i + 1], inds[i + 2]
                if is_water:
                    p0, p1_pt, p2_pt = t_pos[i0], t_pos[i1], t_pos[i2]
                    if (p0[1] < -50.0 or p0[2] > 200.0 or
                        p1_pt[1] < -50.0 or p1_pt[2] > 200.0 or
                        p2_pt[1] < -50.0 or p2_pt[2] > 200.0):
                        continue
                # RH glTF -> LH Unity swaps (i1, i2); negative scale flips once more -> back to (i1, i2)
                if not flip_w:
                    i1, i2 = i2, i1
                g["indices"].extend((base_v + i0, base_v + i1, base_v + i2))
                if grp_name == "Ground_Walkable":
                    ground_tris.append((t_pos[i0], t_pos[i1], t_pos[i2]))
                elif grp_name == "Buildings_Structures":
                    building_tris.append((t_pos[i0], t_pos[i1], t_pos[i2]))

    # Write static collider-only mesh for animated SkeletalMesh3 buildings
    if skeletal_collider_tris["positions"] and skeletal_collider_tris["indices"]:
        write_pmesh(
            map_export_dir / "AnimatedBuildings_Collider.pmesh",
            [{
                "mat_name": "AnimatedCollider",
                "tex_name": "",
                "alpha_mode": "OPAQUE",
                "double_sided": True,
                "positions": skeletal_collider_tris["positions"],
                "normals": skeletal_collider_tris["normals"],
                "uvs": skeletal_collider_tris["uvs"],
                "indices": skeletal_collider_tris["indices"],
            }],
        )
    print(f"  [AnimatedBuildings] {len(animated_buildings)} placements ({len(extracted_anim_bldg_pchars)} unique rigged models)")

    group_stats = {}
    winding_scores = []
    build_composite_water_textures(tex_map, tex_dst_dir)
    copy_portal_fx_assets(map_id, pkg_dir, tex_map, tex_dst_dir, map_export_dir)

    for grp_name, mat_dict in groups.items():
        submeshes = []
        ordered_items = sorted(mat_dict.items(), key=lambda kv: kv[0]) if grp_name == "Water" else list(mat_dict.items())
        for mkey, g in ordered_items:
            if not g["positions"] or not g["indices"]:
                continue
            minfo = mat_info.get(mkey.lower()) or mat_info.get(mkey.lower().replace("_mat", ""))
            tex_path = minfo["png_path"] if (minfo and os.path.exists(minfo["png_path"])) else None
            if grp_name == "Water":
                ml = mkey.lower()
                if "water02" in ml:
                    tex_path = str(tex_dst_dir / "xinshoucun_water_caustic_RGBA.png")
                else:
                    tex_path = str(tex_dst_dir / "xinshoucun_water_base_RGBA.png")
            elif g["alpha_mode"] == "OPAQUE" and tex_path and tex_path.lower().endswith("_rgba.png"):
                orig_rgb = tex_path[:-9] + ".png"
                if os.path.exists(orig_rgb):
                    tex_path = orig_rgb
                else:
                    stem_no_rgba = os.path.splitext(os.path.basename(tex_path))[0][:-5].lower()
                    tex_path = tex_map.get(stem_no_rgba, tex_path)
            if not tex_path:
                ml = mkey.lower()
                if ml == "ht_dazhucheng_taijie_mat":
                    tex_path = tex_map.get("te_zhucheng_taijie")
                elif ml == "ht_cj_zhucheng_gaoshipai_03_mat":
                    tex_path = tex_map.get("th_zhucheng_gaoshipai_03")
                elif ml == "ht_zhucheng_lupai02_mat":
                    tex_path = tex_map.get("te_zhucheng_lupai_d") or tex_map.get("te_zhucheng_lupai_d_rgba")
                elif grp_name == "Water":
                    tex_path = tex_map.get("xinshoucun_water_01")

            tex_name = ""
            double_sided = False if g["alpha_mode"] == "OPAQUE" else (bool(minfo.get("double_sided", False)) if minfo else False)
            if tex_path and os.path.exists(tex_path):
                tex_name = os.path.basename(tex_path)
                dst_png = tex_dst_dir / tex_name
                if not dst_png.exists():
                    shutil.copy2(tex_path, dst_png)
            if grp_name in ("Foliage_Props", "Water"):
                double_sided = True

            pct = verify_winding(g["positions"], g["normals"], g["indices"], f"{map_id}/{grp_name}/{mkey}")
            winding_scores.append(pct)
            if pct < 85.0:
                double_sided = True

            submeshes.append({
                "mat_name": mkey,
                "tex_name": tex_name,
                "alpha_mode": g["alpha_mode"],
                "double_sided": double_sided,
                "positions": g["positions"],
                "normals": g["normals"],
                "uvs": g["uvs"],
                "indices": g["indices"],
            })

        if submeshes:
            pmesh_path = map_export_dir / f"{grp_name}.pmesh"
            write_pmesh(pmesh_path, submeshes)
            v_tot = sum(len(s["positions"]) for s in submeshes)
            t_tot = sum(len(s["indices"]) // 3 for s in submeshes)
            group_stats[grp_name] = {"submeshes": len(submeshes), "verts": v_tot, "tris": t_tot}
            print(f"  [Group] {grp_name:<22} -> {len(submeshes):2d} mats, {v_tot:6d} verts, {t_tot:6d} tris")

    # Persistent level metadata + ground snapping
    player_start, cam_props, path_nodes, npcs = extract_persistent_metadata(persist_upk, cfg)

    if player_start:
        snapped_y = snap_to_ground_triangles(player_start["x"], player_start["z"], player_start["y"], ground_tris)
        print(f"  [PlayerStart] raw=({player_start['x']:.2f}, {player_start['y']:.2f}, {player_start['z']:.2f}) -> ground snapped Y={snapped_y:.3f} (yaw={player_start['yaw']:.1f}°)")
        player_start["y"] = round(snapped_y, 4)

    for npc in npcs:
        nx, ny, nz = npc["position"]
        s_y = snap_npc_to_walkable_surface(nx, nz, ny, ground_tris, building_tris)
        npc["position"] = [round(nx, 4), round(s_y, 4), round(nz, 4)]

    # Clamp camera target bounds tightly to playable area (from pathNodes if present, else terrain bounds)
    if path_nodes:
        pxs = [p[0] for p in path_nodes]
        pzs = [p[2] for p in path_nodes]
        cam_props["boundsMin"] = [round(min(pxs) - 6.0, 2), round(bmin[1], 2), round(min(pzs) - 6.0, 2)]
        cam_props["boundsMax"] = [round(max(pxs) + 6.0, 2), round(bmax[1], 2), round(max(pzs) + 6.0, 2)]
    else:
        cam_props["boundsMin"] = [round(bmin[0], 2), round(bmin[1], 2), round(bmin[2], 2)]
        cam_props["boundsMax"] = [round(bmax[0], 2), round(bmax[1], 2), round(bmax[2], 2)]

    portal_meta = None
    if portal_positions:
        p0 = portal_positions[0]
        py_snap = snap_to_ground_triangles(p0[0], p0[2], p0[1], ground_tris)
        portal_pos = [round(p0[0], 4), round(py_snap, 4), round(p0[2], 4)]
        portal_meta = {
            "position": portal_pos,
            "targetScene": cfg["targetPortalScene"],
        }
    else:
        portal_pos = None

    avg_winding = sum(winding_scores) / len(winding_scores) if winding_scores else 100.0
    print(f"  [WindingAvg] {avg_winding:.1f}% positive normal match | NPCs={len(npcs)} | Portal={portal_pos}")

    # Original UE3 BlockingVolumes (invisible walls, ramps over stairs, out-of-bounds blockers)
    blocking_volumes = extract_blocking_volumes(env_upk, "Env") + extract_blocking_volumes(persist_upk, "Persist")
    print(f"  [BlockingVolumes] {len(blocking_volumes)} original collision brushes extracted")

    meta = {
        "mapId": map_id,
        "displayName": cfg["displayName"],
        "sceneName": cfg["sceneName"],
        "cityId": cfg["cityId"],
        "playerStart": player_start,
        "camera": cam_props,
        "portal": portal_meta,
        "pathNodes": path_nodes,
        "storyNpcs": npcs,
        "animatedBuildings": animated_buildings,
        "blockingVolumes": blocking_volumes,
        "groups": group_stats,
        "boundsMin": [round(v, 3) for v in bmin],
        "boundsMax": [round(v, 3) for v in bmax],
        "windingAvgPct": round(avg_winding, 2),
    }
    (map_export_dir / "map_meta.json").write_text(json.dumps(meta, indent=2, ensure_ascii=False), encoding="utf-8")
    return meta


def parse_glb(glb_path: Path):
    raw = glb_path.read_bytes()
    jlen = struct.unpack_from("<I", raw, 12)[0]
    gltf = json.loads(raw[20 : 20 + jlen])
    bin_off = 20 + jlen + 8

    fmt_map = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
    ncomp_map = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

    def get_acc(idx):
        a = gltf["accessors"][idx]
        bv = gltf["bufferViews"][a["bufferView"]]
        off = bin_off + bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        fch, fsz = fmt_map[a["componentType"]]
        nc = ncomp_map[a["type"]]
        st = struct.Struct("<" + fch * nc)
        stride = bv.get("byteStride", 0) or (fsz * nc)
        res = [st.unpack_from(raw, off + i * stride) for i in range(a["count"])]
        if a.get("normalized") and a["componentType"] == 5121:
            res = [tuple(v / 255.0 for v in row) for row in res]
        return res

    return raw, gltf, bin_off, get_acc


def convert_gltf_ibm_to_unity(ibm16):
    # Column-major 4x4 matrix M_u = S * M_g * S where S = diag(1, 1, -1, 1)
    # Negate row/col 2 off-diagonal entries: indices 2, 6, 8, 9, 11, 14
    m = list(ibm16)
    for idx in (2, 6, 8, 9, 11, 14):
        m[idx] = -m[idx]
    return m


def extract_protagonist(mesh_name: str, glb_path: Path):
    print(f"\n=== Extracting Rigged Protagonist: {mesh_name} ===")
    raw, gltf, bin_off, get_acc = parse_glb(glb_path)

    nodes_json = gltf["nodes"]
    parent_map = [-1] * len(nodes_json)
    for pi, nd in enumerate(nodes_json):
        for ci in nd.get("children", []):
            parent_map[ci] = pi

    nodes = []
    for i, nd in enumerate(nodes_json):
        t = list(nd.get("translation", [0.0, 0.0, 0.0]))
        r = list(nd.get("rotation", [0.0, 0.0, 0.0, 1.0]))
        s = list(nd.get("scale", [1.0, 1.0, 1.0]))
        # Z-reflection into Unity LH
        t_u = (t[0], t[1], -t[2])
        r_u = (-r[0], -r[1], r[2], r[3])
        nodes.append({
            "name": nd.get("name", f"Node_{i}"),
            "parent": parent_map[i],
            "t": t_u,
            "r": r_u,
            "s": tuple(s),
        })

    skin = gltf["skins"][0]
    joints = skin["joints"]
    root_bone = skin.get("skeleton", joints[0])
    ibms_raw = get_acc(skin["inverseBindMatrices"])
    ibms_unity = [convert_gltf_ibm_to_unity(m) for m in ibms_raw]

    mesh = gltf["meshes"][0]
    prim = mesh["primitives"][0]
    attrs = prim["attributes"]
    pos_raw = get_acc(attrs["POSITION"])
    nrm_raw = get_acc(attrs["NORMAL"]) if "NORMAL" in attrs else [(0.0, 1.0, 0.0)] * len(pos_raw)
    uv_raw = get_acc(attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else [(0.0, 0.0)] * len(pos_raw)
    jnt_raw = get_acc(attrs["JOINTS_0"])
    wgt_raw = get_acc(attrs["WEIGHTS_0"])
    idx_raw = [t[0] for t in get_acc(prim["indices"])]

    pos_u = [(x, y, -z) for x, y, z in pos_raw]
    nrm_u = [(nx, ny, -nz) for nx, ny, nz in nrm_raw]
    uv_u = [(u, 1.0 - v) for u, v in uv_raw]

    # Swap winding for RH -> LH
    idx_u = []
    for i in range(0, len(idx_raw) - 2, 3):
        idx_u.extend((idx_raw[i], idx_raw[i + 2], idx_raw[i + 1]))

    verify_winding(pos_u, nrm_u, idx_u, f"Protagonist/{mesh_name}")

    # Extract texture PNG
    tex_dst_dir = ASSETS_GAME_DIR / "Characters" / "Protagonist" / "Textures"
    tex_dst_dir.mkdir(parents=True, exist_ok=True)
    tex_name = f"{mesh_name}.png"
    if gltf.get("images"):
        img = gltf["images"][0]
        bv = gltf["bufferViews"][img["bufferView"]]
        off = bin_off + bv.get("byteOffset", 0)
        (tex_dst_dir / tex_name).write_bytes(raw[off : off + bv["byteLength"]])

    # Extract Idle_A, Run, Xiuxian_A animations
    want_clips = {"Idle_A", "Run", "Xiuxian_A"}
    clips_out = []
    for anim in gltf.get("animations", []):
        aname = anim.get("name", "")
        if aname not in want_clips:
            continue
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
                ptype = 0
                uvals = [(v[0], v[1], -v[2]) for v in vals]
            elif path == "rotation":
                ptype = 1
                uvals = []
                prev = None
                for qx, qy, qz, qw in vals:
                    uq = (-qx, -qy, qz, qw)
                    # Shortest-arc continuity
                    if prev is not None:
                        dot = prev[0] * uq[0] + prev[1] * uq[1] + prev[2] * uq[2] + prev[3] * uq[3]
                        if dot < 0.0:
                            uq = (-uq[0], -uq[1], -uq[2], -uq[3])
                    prev = uq
                    uvals.append(uq)
            else:
                ptype = 2
                uvals = [tuple(v) for v in vals]
            tracks.append({"node": ni, "path": ptype, "times": times, "values": uvals})
        clips_out.append({"name": aname, "duration": max_time, "tracks": tracks})

    # Write .pchar binary
    pchar_dir = EXPORT_DATA_DIR / "Characters"
    pchar_dir.mkdir(parents=True, exist_ok=True)
    pchar_path = pchar_dir / f"{mesh_name}.pchar"

    blob = bytearray()
    blob.extend(b"PCHR")
    blob.extend(struct.pack("<II", 1, len(nodes)))
    for nd in nodes:
        write_utf8_str(blob, nd["name"])
        blob.extend(struct.pack("<i", nd["parent"]))
        blob.extend(struct.pack("<3f", *nd["t"]))
        blob.extend(struct.pack("<4f", *nd["r"]))
        blob.extend(struct.pack("<3f", *nd["s"]))

    blob.extend(struct.pack("<iI", root_bone, len(joints)))
    for j in joints:
        blob.extend(struct.pack("<i", j))
    for ibm in ibms_unity:
        blob.extend(struct.pack("<16f", *ibm))

    # Mesh data (1 submesh)
    blob.extend(struct.pack("<I", 1))
    write_utf8_str(blob, tex_name)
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
            blob.extend(struct.pack("<4f", ww[0] / s_w, ww[1] / s_w, ww[2] / s_w, ww[3] / s_w))
        else:
            blob.extend(struct.pack("<4f", 1.0, 0.0, 0.0, 0.0))

    blob.extend(struct.pack("<I", len(idx_u)))
    blob.extend(struct.pack(f"<{len(idx_u)}I", *idx_u))

    # Clips
    blob.extend(struct.pack("<I", len(clips_out)))
    for cl in clips_out:
        write_utf8_str(blob, cl["name"])
        blob.extend(struct.pack("<fI", cl["duration"], len(cl["tracks"])))
        for tr in cl["tracks"]:
            kcnt = len(tr["times"])
            blob.extend(struct.pack("<iBI", tr["node"], tr["path"], kcnt))
            blob.extend(struct.pack(f"<{kcnt}f", *tr["times"]))
            for val in tr["values"]:
                blob.extend(struct.pack(f"<{len(val)}f", *val))

    pchar_path.write_bytes(blob)
    min_y = min(p[1] for p in pos_u)
    max_y = max(p[1] for p in pos_u)
    print(f"  [OK] {mesh_name}: {len(nodes)} nodes, {len(joints)} bones, {v_cnt} verts, {len(idx_u)//3} tris, height={max_y-min_y:.3f}m, clips={[c['name'] for c in clips_out]}")
    return {
        "meshName": mesh_name,
        "pcharPath": f"Tools/MapExportData/Characters/{mesh_name}.pchar",
        "textureName": tex_name,
        "verts": v_cnt,
        "tris": len(idx_u) // 3,
        "height": round(max_y - min_y, 3),
        "clips": [c["name"] for c in clips_out],
    }


def read_glb_exact_idle_a(glb_path: Path):
    """Load GLB, evaluate exact Idle_A frame 0 skinning (never mount-riding Idle_ZuoQi*), return primitives & PNGs."""
    raw = glb_path.read_bytes()
    jlen = struct.unpack_from("<I", raw, 12)[0]
    gltf = json.loads(raw[20 : 20 + jlen])
    bin_off = 20 + jlen + 8

    fmt_map = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
    ncomp_map = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

    def get_acc(idx):
        a = gltf["accessors"][idx]
        bv = gltf["bufferViews"][a["bufferView"]]
        off = bin_off + bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        fch, fsz = fmt_map[a["componentType"]]
        nc = ncomp_map[a["type"]]
        st = struct.Struct("<" + fch * nc)
        stride = bv.get("byteStride", 0) or (fsz * nc)
        res = [st.unpack_from(raw, off + i * stride) for i in range(a["count"])]
        if a.get("normalized") and a["componentType"] == 5121:
            res = [tuple(v / 255.0 for v in row) for row in res]
        return res

    nodes = []
    for n in gltf.get("nodes", []):
        nodes.append({
            "name": n.get("name", ""),
            "children": n.get("children", []),
            "mesh": n.get("mesh"),
            "skin": n.get("skin"),
            "t": list(n.get("translation", [0.0, 0.0, 0.0])),
            "r": list(n.get("rotation", [0.0, 0.0, 0.0, 1.0])),
            "s": list(n.get("scale", [1.0, 1.0, 1.0])),
            "wmat": npc_mod.mat4_ident(),
        })

    anims = gltf.get("animations", [])
    idle = next((a for a in anims if a.get("name", "") == "Idle_A"), None)
    if idle is None:
        idle = next((a for a in anims if a.get("name", "").lower() == "idle"), None)
    if idle is None:
        idle = next(
            (a for a in anims if "idle" in a.get("name", "").lower() and not any(k in a.get("name", "").lower() for k in ("zuoqi", "motor", "bike", "ball"))),
            anims[0] if anims else None,
        )
    if idle:
        samps = idle.get("samplers", [])
        for ch in idle.get("channels", []):
            ni = ch["target"]["node"]
            path = ch["target"]["path"]
            out_vals = get_acc(samps[ch["sampler"]]["output"])
            if not out_vals:
                continue
            if path == "translation":
                nodes[ni]["t"] = list(out_vals[0])
            elif path == "rotation":
                nodes[ni]["r"] = list(out_vals[0])
            elif path == "scale":
                nodes[ni]["s"] = list(out_vals[0])

    def walk(ni, pmat):
        nd = nodes[ni]
        nd["wmat"] = npc_mod.mat4_mul(pmat, npc_mod.mat4_trs(nd["t"], nd["r"], nd["s"]))
        for ci in nd["children"]:
            walk(ci, nd["wmat"])

    roots = gltf.get("scenes", [{"nodes": [0]}])[0].get("nodes", [0])
    for ri in roots:
        walk(ri, npc_mod.mat4_ident())

    skins_jmats = []
    for sk in gltf.get("skins", []):
        ibms = get_acc(sk["inverseBindMatrices"])
        jm = [npc_mod.mat4_mul(nodes[j]["wmat"], list(ibms[k])) for k, j in enumerate(sk["joints"])]
        skins_jmats.append(jm)

    png_list = []
    for img in gltf.get("images", []):
        bv = gltf["bufferViews"][img["bufferView"]]
        off = bin_off + bv.get("byteOffset", 0)
        png_list.append(raw[off : off + bv["byteLength"]])

    prims_out = []
    for nd in nodes:
        if nd["mesh"] is None:
            continue
        mesh = gltf["meshes"][nd["mesh"]]
        sk_idx = nd["skin"] if nd["skin"] is not None else (0 if skins_jmats else -1)
        jmats = skins_jmats[sk_idx] if 0 <= sk_idx < len(skins_jmats) else None

        for p in mesh["primitives"]:
            attrs = p["attributes"]
            bpos = get_acc(attrs["POSITION"])
            bnrm = get_acc(attrs["NORMAL"]) if "NORMAL" in attrs else [(0, 1, 0)] * len(bpos)
            buv = get_acc(attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else [(0, 0)] * len(bpos)
            inds = [t[0] for t in get_acc(p["indices"])] if "indices" in p else list(range(len(bpos)))

            if jmats and "JOINTS_0" in attrs and "WEIGHTS_0" in attrs:
                jnts = get_acc(attrs["JOINTS_0"])
                wgts = get_acc(attrs["WEIGHTS_0"])
                spos, snrm = [], []
                for (vx, vy, vz), (nx, ny, nz), jj, ww in zip(bpos, bnrm, jnts, wgts):
                    px = py = pz = rnx = rny = rnz = 0.0
                    for k in range(4):
                        w = ww[k]
                        if w <= 0:
                            continue
                        m = jmats[jj[k]]
                        px += w * (m[0] * vx + m[4] * vy + m[8] * vz + m[12])
                        py += w * (m[1] * vx + m[5] * vy + m[9] * vz + m[13])
                        pz += w * (m[2] * vx + m[6] * vy + m[10] * vz + m[14])
                        rnx += w * (m[0] * nx + m[4] * ny + m[8] * nz)
                        rny += w * (m[1] * nx + m[5] * ny + m[9] * nz)
                        rnz += w * (m[2] * nx + m[6] * ny + m[10] * nz)
                    spos.append((px, py, pz))
                    nl = math.sqrt(rnx * rnx + rny * rny + rnz * rnz) or 1.0
                    snrm.append((rnx / nl, rny / nl, rnz / nl))
            else:
                spos, snrm = bpos, bnrm

            tex_bytes = None
            alpha_mode = "OPAQUE"
            if p.get("material") is not None:
                mat = gltf["materials"][p["material"]]
                alpha_mode = mat.get("alphaMode", "OPAQUE")
                ti = mat.get("pbrMetallicRoughness", {}).get("baseColorTexture", {}).get("index")
                if ti is not None:
                    src = gltf["textures"][ti]["source"]
                    tex_bytes = png_list[src]

            prims_out.append({
                "pos": spos,
                "nrm": snrm,
                "uv": buv,
                "idx": inds,
                "png": tex_bytes,
                "alpha": alpha_mode,
            })

    # Exclude hidden underground prop vertices (y < -0.5m in Idle_A, such as b_Ball, b_Qiu, b_dizi, b_Flower_1)
    all_y = [pt[1] for pr in prims_out for pt in pr["pos"] if pt[1] > -0.5]
    min_y = min(all_y) if all_y else 0.0
    head_y = None
    eye_y = None
    for nd in nodes:
        nm = nd["name"].lower()
        if "head" in nm and "nub" not in nm and head_y is None:
            head_y = nd["wmat"][13]
        if "eye" in nm and eye_y is None:
            eye_y = nd["wmat"][13]
    head_above_min = (head_y - min_y) if head_y is not None else None
    eye_above_min = (eye_y - min_y) if eye_y is not None else None
    if abs(min_y) > 1e-4:
        for pr in prims_out:
            pr["pos"] = [(x, y - min_y, z) for x, y, z in pr["pos"]]

    return prims_out, head_above_min, eye_above_min, min_y


def extract_rigged_npc_pchar(mesh_name: str, glb_path: Path, min_y_shift: float, override_png: bytes = None) -> dict:
    """Extract full rigged skeleton, skin weights, texture, and full translation+rotation+prop-scale Idle_A/Xiuxian_A/Xiuxian_B/Talk clips into .pchar."""
    raw, gltf, bin_off, get_acc = parse_glb(glb_path)

    nodes_json = gltf["nodes"]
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

    skin = gltf["skins"][0]
    joints = skin["joints"]
    root_bone = skin.get("skeleton", joints[0])
    ibms_raw = get_acc(skin["inverseBindMatrices"])
    ibms_unity = [convert_gltf_ibm_to_unity(m) for m in ibms_raw]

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

    verify_winding(pos_u, nrm_u, idx_u, f"RiggedNPC/{mesh_name}")

    tex_dst_dir = ASSETS_GAME_DIR / "Characters" / "NPCs" / "Textures"
    tex_dst_dir.mkdir(parents=True, exist_ok=True)
    tex_name = f"{mesh_name}.png"
    if override_png is not None:
        (tex_dst_dir / tex_name).write_bytes(override_png)
    elif gltf.get("images"):
        img = gltf["images"][0]
        bv = gltf["bufferViews"][img["bufferView"]]
        off = bin_off + bv.get("byteOffset", 0)
        (tex_dst_dir / tex_name).write_bytes(raw[off : off + bv["byteLength"]])

    # Extract original game standing/relax/talk clips with full translation, rotation, and scale tracks
    # In UE3, detachable props (b_Ball, b_Qiu, b_dizi, b_Flower_1) are hidden when translated to y < -1.0m;
    # we emit a scale=(0,0,0) track when hidden (y < -1.0m) and clamp hidden y so they never streak through the floor.
    want_clips = {"Idle_A", "Xiuxian_A", "Xiuxian_B", "Talk"}
    # Pre-scan which prop nodes ever hide underground (v[1] < -1.0m) in any clip of this NPC
    prop_hide_nodes = set()
    for anim in gltf.get("animations", []):
        if anim.get("name", "") not in want_clips:
            continue
        samps = anim.get("samplers", [])
        for ch in anim.get("channels", []):
            if ch["target"]["path"] == "translation":
                vals = get_acc(samps[ch["sampler"]]["output"])
                if any(v[1] < -1.0 for v in vals):
                    prop_hide_nodes.add(ch["target"]["node"])

    clips_out = []
    for anim in gltf.get("animations", []):
        aname = anim.get("name", "")
        if aname not in want_clips:
            continue
        samps = anim.get("samplers", [])
        tracks = []
        max_time = 0.0
        has_scale_track = {ch["target"]["node"] for ch in anim.get("channels", []) if ch["target"]["path"] == "scale"}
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
                if ni in prop_hide_nodes:
                    visible_vals = [(v[0], v[1], -v[2]) for v in vals if v[1] >= -1.0]
                    fallback_pos = visible_vals[0] if visible_vals else (0.0, 0.8, 0.0)
                    uvals = []
                    svals = []
                    for v in vals:
                        if v[1] < -1.0:
                            uvals.append(fallback_pos)
                            svals.append((0.0, 0.0, 0.0))
                        else:
                            uvals.append((v[0], v[1], -v[2]))
                            svals.append((1.0, 1.0, 1.0))
                    tracks.append({"node": ni, "path": 0, "times": times, "values": uvals})
                    if ni not in has_scale_track:
                        tracks.append({"node": ni, "path": 2, "times": times, "values": svals})
                else:
                    uvals = [(v[0], v[1], -v[2]) for v in vals]
                    tracks.append({"node": ni, "path": 0, "times": times, "values": uvals})
            elif path == "rotation":
                uvals = []
                prev = None
                for qx, qy, qz, qw in vals:
                    uq = (-qx, -qy, qz, qw)
                    if prev is not None:
                        dot = prev[0] * uq[0] + prev[1] * uq[1] + prev[2] * uq[2] + prev[3] * uq[3]
                        if dot < 0.0:
                            uq = (-uq[0], -uq[1], -uq[2], -uq[3])
                    prev = uq
                    uvals.append(uq)
                tracks.append({"node": ni, "path": 1, "times": times, "values": uvals})
            else:
                uvals = [tuple(v) for v in vals]
                tracks.append({"node": ni, "path": 2, "times": times, "values": uvals})
        if tracks:
            clips_out.append({"name": aname, "duration": max_time, "tracks": tracks})

    npc_out_dir = EXPORT_DATA_DIR / "NPCs"
    npc_out_dir.mkdir(parents=True, exist_ok=True)
    pchar_path = npc_out_dir / f"{mesh_name}.pchar"

    blob = bytearray()
    blob.extend(b"PCHR")
    blob.extend(struct.pack("<II", 1, len(nodes)))
    for nd in nodes:
        write_utf8_str(blob, nd["name"])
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
    write_utf8_str(blob, tex_name)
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
            blob.extend(struct.pack("<4f", ww[0] / s_w, ww[1] / s_w, ww[2] / s_w, ww[3] / s_w))
        else:
            blob.extend(struct.pack("<4f", 1.0, 0.0, 0.0, 0.0))

    blob.extend(struct.pack("<I", len(idx_u)))
    blob.extend(struct.pack(f"<{len(idx_u)}I", *idx_u))

    blob.extend(struct.pack("<I", len(clips_out)))
    for cl in clips_out:
        write_utf8_str(blob, cl["name"])
        blob.extend(struct.pack("<fI", cl["duration"], len(cl["tracks"])))
        for tr in cl["tracks"]:
            kcnt = len(tr["times"])
            blob.extend(struct.pack("<iBI", tr["node"], tr["path"], kcnt))
            blob.extend(struct.pack(f"<{kcnt}f", *tr["times"]))
            for val in tr["values"]:
                blob.extend(struct.pack(f"<{len(val)}f", *val))

    pchar_path.write_bytes(blob)
    return {
        "pcharPath": f"Tools/MapExportData/NPCs/{mesh_name}.pchar",
        "clips": [c["name"] for c in clips_out],
    }


def extract_story_npcs(mesh_names: set):
    print(f"\n=== Extracting {len(mesh_names)} Rigged Story NPCs (.pchar + Animations) ===")
    tex_dst_dir = ASSETS_GAME_DIR / "Characters" / "NPCs" / "Textures"
    tex_dst_dir.mkdir(parents=True, exist_ok=True)
    npc_out_dir = EXPORT_DATA_DIR / "NPCs"
    npc_out_dir.mkdir(parents=True, exist_ok=True)

    exported = {}
    heights = {}
    for mname in sorted(mesh_names):
        glb = npc_mod.find_glb_for_mesh(mname)
        if not glb or not glb.exists():
            print(f"  [WARN] GLB not found for NPC {mname}")
            continue
        prims, head_above_min, eye_above_min, min_y_shift = read_glb_exact_idle_a(glb)
        override_png = None
        if mname in NPC_FST_TEXTURE_OVERRIDES:
            fst_p, fst_off, fst_w, fst_h = NPC_FST_TEXTURE_OVERRIDES[mname]
            override_png = decode_ue3_fst_dxt1_png(fst_p, fst_off, fst_w, fst_h)
            print(f"  [TEX OVERRIDE] {mname} decoded {fst_w}x{fst_h} color diffuse from {fst_p.name}")
        submeshes = []
        max_y = 0.0
        for pi, pr in enumerate(prims):
            pos_u = [(x, y, -z) for x, y, z in pr["pos"]]
            valid_ys = [p[1] for p in pos_u if p[1] > -0.5]
            if valid_ys:
                max_y = max(max_y, max(valid_ys))
            nrm_u = [(nx, ny, -nz) for nx, ny, nz in pr["nrm"]]
            uv_u = [(u, 1.0 - v) for u, v in pr["uv"]]
            inds = pr["idx"]
            idx_u = []
            for i in range(0, len(inds) - 2, 3):
                idx_u.extend((inds[i], inds[i + 2], inds[i + 1]))

            tex_bytes = override_png if override_png is not None else pr["png"]
            tex_name = ""
            if tex_bytes:
                tex_name = f"{mname}_{pi}.png" if len(prims) > 1 else f"{mname}.png"
                (tex_dst_dir / tex_name).write_bytes(tex_bytes)

            verify_winding(pos_u, nrm_u, idx_u, f"NPC/{mname}_{pi}")
            submeshes.append({
                "mat_name": f"{mname}_Mat_{pi}",
                "tex_name": tex_name,
                "alpha_mode": pr["alpha"],
                "double_sided": True,
                "positions": pos_u,
                "normals": nrm_u,
                "uvs": uv_u,
                "indices": idx_u,
            })

        pmesh_path = npc_out_dir / f"{mname}.pmesh"
        write_pmesh(pmesh_path, submeshes)
        pchar_info = extract_rigged_npc_pchar(mname, glb, min_y_shift, override_png)
        exported[mname] = pchar_info["pcharPath"]
        # Compute uniform human body height using b_Eye (1.68m on 2.20m protag -> ratio 1.31) + head_above_min (caps Clemont's 3.65m backpack arm & tall hair spikes)
        if head_above_min and head_above_min > 0.3:
            capped_top = min(max_y, head_above_min * 1.48)
            if eye_above_min and eye_above_min > 0.4:
                body_h = 0.5 * (capped_top + eye_above_min * 1.31)
            else:
                body_h = 0.5 * (capped_top + head_above_min * 1.44)
        else:
            all_ys_sorted = sorted(p[1] for sm in submeshes for p in sm["positions"])
            p96 = all_ys_sorted[int(len(all_ys_sorted) * 0.96)] if all_ys_sorted else 2.05
            body_h = min(max_y, p96 * 1.08)
        heights[mname] = round(max(body_h, 1.0), 4)
        print(f"  [NPC] {mname:<32} -> rawHeight={max_y:.2f}m, bodyH={heights[mname]:.2f}m, clips={pchar_info['clips']}")
    return exported, heights


def extract_ui_main_hud_icons():
    """Copy all 205 extracted UI feature PNG icons from Xuat_Giao_Dien_UI/Bieu_Tuong_Tinh_Nang
    plus circular & rectangular player/mount/pet portraits from Avatar_Nhan_Vat_Touxiang into Assets/Game/UI/MainHUD."""
    ui_src = SRC_DIR / "Xuat_Giao_Dien_UI" / "Bieu_Tuong_Tinh_Nang"
    tx_src = SRC_DIR / "Giai_Ma_Assets" / "Avatar_Nhan_Vat_Touxiang"
    dst_ui = ASSETS_GAME_DIR / "UI" / "MainHUD"
    dst_ui.mkdir(parents=True, exist_ok=True)

    copied = 0
    if ui_src.exists():
        for p in sorted(ui_src.glob("*.png")):
            dst = dst_ui / p.name
            if not dst.exists():
                shutil.copy2(p, dst)
            copied += 1

    avatar_map = {
        "avatar_player_ash.png": "3617586205.png",
        "avatar_mount_latias.png": "3389870994.png",
        "avatar_pet_charizard.png": "760599968.png",
        "avatar_pet_pikachu.png": "2221835717.png",
        "avatar_pet_koraidon.png": "2133666492.png",
        "avatar_pet_miraidon.png": "1772060098.png",
        "avatar_pet_lugia.png": "3539777733.png",
        "avatar_pet_mewtwo_x.png": "2933222120.png",
        "avatar_pet_rayquaza.png": "299561870.png",
        "avatar_pet_kyogre.png": "504596694.png",
        "avatar_pet_groudon.png": "1689293687.png",
        "avatar_pet_zeraora.png": "1023783339.png",
        "avatar_pet_hooh.png": "3985919490.png",
        "avatar_pet_darkrai.png": "1712153382.png",
    }
    if tx_src.exists():
        from PIL import ImageDraw
        mask = Image.new("L", (200, 200), 0)
        ImageDraw.Draw(mask).ellipse((4, 4, 195, 195), fill=255)
        for out_name, src_name in avatar_map.items():
            sp = tx_src / src_name
            dst_circ = dst_ui / out_name
            if sp.exists() and not dst_circ.exists():
                im = Image.open(sp).convert("RGBA").resize((200, 200), Image.LANCZOS)
                out = Image.new("RGBA", (200, 200), (0, 0, 0, 0))
                out.paste(im, (0, 0), mask)
                out.save(dst_circ)
    print(f"\n=== Extracted UI MainHUD: {copied} original PNG icons + {len(avatar_map)} avatars -> {dst_ui} ===")


def main():
    print("=" * 72)
    print("  POKEMASTER PHASE 1 ASSET EXTRACTOR (Read-Only from Pokedaichien)")
    print("=" * 72)

    EXPORT_DATA_DIR.mkdir(parents=True, exist_ok=True)
    extract_ui_main_hud_icons()

    maps_meta = []
    all_npc_meshes = set()
    for cfg in MAPS_CONFIG:
        meta = extract_map(cfg)
        maps_meta.append(meta)
        for npc in meta["storyNpcs"]:
            all_npc_meshes.add(npc["meshName"])

    protags_meta = []
    for mname, glb in PROTAGONISTS:
        protags_meta.append(extract_protagonist(mname, glb))

    npc_meshes_meta, npc_heights = extract_story_npcs(all_npc_meshes)

    # Normalize every Story NPC uniformly across both maps:
    # - All human NPCs match the 2.05m protagonist body height (2.05 / body_h)
    # - Small Pokemon NPCs (drawScale <= 0.75: Meowth, Weavile) stand at a uniform 1.25m height
    for meta in maps_meta:
        for npc in meta["storyNpcs"]:
            body_h = npc_heights.get(npc["meshName"], 2.05)
            ds = npc.get("drawScale", 1.1)
            target_h = 1.25 if ds <= 0.75 else 2.05
            norm_scale = target_h / body_h
            npc["scale"] = round(max(0.45, min(1.35, norm_scale)), 4)
        meta_path = EXPORT_DATA_DIR / "Maps" / meta["mapId"] / "map_meta.json"
        meta_path.write_text(json.dumps(meta, indent=2, ensure_ascii=False), encoding="utf-8")

    manifest = {
        "version": 1,
        "maps": maps_meta,
        "protagonists": protags_meta,
        "npcMeshes": npc_meshes_meta,
    }
    manifest_path = EXPORT_DATA_DIR / "phase1_manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"\n[DONE] Manifest written to {manifest_path}")


if __name__ == "__main__":
    main()
