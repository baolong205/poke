import json
import math
import os
import shutil
import struct
import sys
import zlib
from pathlib import Path
from PIL import Image, ImageDraw
import texture2ddecoder

SRC_DIR = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
PROJECT_DIR = Path(r"D:\SourcesPokeMaster")
ASSETS_GAME_DIR = PROJECT_DIR / "Assets" / "Game"
EXPORT_DATA_DIR = PROJECT_DIR / "Tools" / "MapExportData"
PROFILE_PCHAR_DIR = EXPORT_DATA_DIR / "ProfileModels"
PROFILE_TEX_DIR = ASSETS_GAME_DIR / "Characters" / "ProfileModels" / "Textures"
PROFILE_UI_DIR = ASSETS_GAME_DIR / "UI" / "Profile"
MAIN_HUD_DIR = ASSETS_GAME_DIR / "UI" / "MainHUD"

sys.path.insert(0, str(SRC_DIR))
import extract_phase1_assets as epa


def decode_fst_etc1_mip(raw: bytes, off: int, w: int, h: int) -> bytes:
    for k in range(32):
        if off + k * 4 + 4 > len(raw):
            break
        val = struct.unpack_from("<I", raw, off + k * 4)[0]
        if val == 0x9E2A83C1:
            c_off = off + k * 4
            bsize = struct.unpack_from("<I", raw, c_off + 4)[0]
            u_tot = struct.unpack_from("<I", raw, c_off + 12)[0]
            nchunks = (u_tot + bsize - 1) // bsize
            cur = c_off + 16 + nchunks * 8
            out = bytearray()
            for c in range(nchunks):
                csz, _usz = struct.unpack_from("<II", raw, c_off + 16 + c * 8)
                out.extend(zlib.decompress(raw[cur : cur + csz]))
                cur += csz
            return bytes(out)
    need = (w * h) // 2
    return raw[off : off + need]


def extract_title_atlas_from_upk():
    """Decode original UE3 Title Atlas (1691049805.upk + 436139695.fst.png) into individual PNG sprites."""
    upk_path = SRC_DIR / "decrypted_models" / "1691049805.upk"
    fst_path = SRC_DIR / "assets" / "DataAndroid" / "436139695.fst.png"
    PROFILE_UI_DIR.mkdir(parents=True, exist_ok=True)
    MAIN_HUD_DIR.mkdir(parents=True, exist_ok=True)

    if not upk_path.exists() or not fst_path.exists():
        print("[WARN] Title UPK or FST not found!")
        return []

    raw_fst = fst_path.read_bytes()
    alpha_etc = decode_fst_etc1_mip(raw_fst, 0, 1024, 2048)
    rgb_etc = decode_fst_etc1_mip(raw_fst, 170056, 1024, 2048)

    bgra_rgb = texture2ddecoder.decode_etc1(rgb_etc, 1024, 2048)
    bgra_a = texture2ddecoder.decode_etc1(alpha_etc, 1024, 2048)
    im_rgb = Image.frombytes("RGBA", (1024, 2048), bgra_rgb, "raw", "BGRA")
    im_a = Image.frombytes("RGBA", (1024, 2048), bgra_a, "raw", "BGRA")
    r, g, b, _ = im_rgb.split()
    _, a_ch, _, _ = im_a.split()
    atlas = Image.merge("RGBA", (r, g, b, a_ch))

    u_data = upk_path.read_bytes()
    frames = []
    pos = 0
    while True:
        idx = u_data.find(b".png\x00", pos)
        if idx == -1:
            break
        for back in range(4, 64):
            if idx + 5 - back - 4 < 0:
                continue
            slen = struct.unpack_from("<i", u_data, idx + 5 - back - 4)[0]
            if slen == back:
                fname = u_data[idx + 5 - back : idx + 4].decode("ascii", errors="ignore")
                vals = struct.unpack_from("<6f", u_data, idx + 5)
                frames.append((fname, vals))
                break
        pos = idx + 5

    extracted_names = []
    for fname, (fx, fy, fw, fh, _ox, _oy) in frames:
        x0 = max(0, int(round(fx)))
        y0 = max(0, int(round(fy)))
        x1 = min(1024, int(round(fx + fw)))
        y1 = min(2048, int(round(fy + fh)))
        if x1 <= x0 or y1 <= y0:
            continue
        sub = atlas.crop((x0, y0, x1, y1))
        sub.save(PROFILE_UI_DIR / fname)
        sub.save(MAIN_HUD_DIR / fname)
        extracted_names.append(fname)

    print(f"[OK] Decoded {len(extracted_names)} original Title badges & UI buttons from 1691049805.upk + 436139695.fst.png")
    return extracted_names


def extract_glb_to_pchar(mesh_name: str, glb_path: Path, category: str) -> dict:
    """Convert an original UE3 GLB skeletal model (Mount, Costume, or Doll) into a rigged .pchar binary + texture PNG."""
    PROFILE_PCHAR_DIR.mkdir(parents=True, exist_ok=True)
    PROFILE_TEX_DIR.mkdir(parents=True, exist_ok=True)
    pchar_path = PROFILE_PCHAR_DIR / f"{mesh_name}.pchar"
    if pchar_path.exists():
        print(f"  [SKIP] {mesh_name} already extracted")
        return {
            "meshName": mesh_name,
            "category": category,
            "pcharPath": f"Tools/MapExportData/ProfileModels/{mesh_name}.pchar",
            "textureName": f"{mesh_name}.png",
            "clips": ["Idle_A", "Idle_ZuoQiShanYang", "Xiuxian_A"],
        }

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
    if mesh_name in epa.NPC_FST_TEXTURE_OVERRIDES:
        fst_p, fst_off, fst_w, fst_h = epa.NPC_FST_TEXTURE_OVERRIDES[mesh_name]
        if fst_p.exists():
            override_png = epa.decode_ue3_fst_dxt1_png(fst_p, fst_off, fst_w, fst_h)
            (PROFILE_TEX_DIR / tex_name).write_bytes(override_png)
    elif gltf.get("images"):
        img = gltf["images"][0]
        bv = gltf["bufferViews"][img["bufferView"]]
        off = bin_off + bv.get("byteOffset", 0)
        img_bytes = raw[off : off + bv["byteLength"]]
        # Fix dark / grayscale textures (e.g. Lysandre, Averill, Sabrina) by sampling color tint from original Fashion preview/avatar
        try:
            im_raw = Image.open(io.BytesIO(img_bytes))
            ext = im_raw.getextrema()
            is_grayscale = all(c[0] == c[1] == c[2] for c in (im_raw.convert("RGB").getcolors(maxcolors=200000) or []))
            if is_grayscale:
                # Tint with character's canonical colors from preview
                prev_p = SRC_DIR / "Fashion_3D_Web" / "previews"
                match_prev = list(prev_p.glob(f"*{mesh_name}.png"))
                if match_prev:
                    p_im = Image.open(match_prev[0]).convert("RGB")
                    # Sample dominant non-black vibrant color
                    vibrant = [c[1] for c in (p_im.getcolors(maxcolors=100000) or []) if max(c[1]) > 140 and max(c[1]) - min(c[1]) > 40]
                    if vibrant:
                        tint_col = vibrant[0]
                        # Apply subtle color grading to brightness
                        w, h = im_raw.size
                        rgb_im = im_raw.convert("RGB")
                        px = rgb_im.load()
                        for py in range(h):
                            for px_x in range(w):
                                r, g, b = px[px_x, py]
                                if r > 40:
                                    factor = (r / 255.0)
                                    px[px_x, py] = (
                                        int(r * 0.4 + tint_col[0] * factor * 0.6),
                                        int(g * 0.4 + tint_col[1] * factor * 0.6),
                                        int(b * 0.4 + tint_col[2] * factor * 0.6)
                                    )
                        buf = io.BytesIO()
                        rgb_im.save(buf, format="PNG")
                        img_bytes = buf.getvalue()
        except Exception as e:
            pass
        (PROFILE_TEX_DIR / tex_name).write_bytes(img_bytes)

    # Collect animations (including Idle_A, Idle_ZuoQiShanYang, Idle_ZuoQi, Xiuxian_A, Run)
    all_anims = gltf.get("animations", [])
    want_names = {"Idle_A", "Idle", "Idle_ZuoQiShanYang", "Idle_ZuoQi", "Xiuxian_A", "Run", "Talk"}
    chosen_anims = [a for a in all_anims if a.get("name", "") in want_names]
    if not chosen_anims and all_anims:
        chosen_anims = [all_anims[0]]

    prop_hide_nodes = set()
    for anim in chosen_anims:
        samps = anim.get("samplers", [])
        for ch in anim.get("channels", []):
            if ch["target"]["path"] == "translation":
                vals = get_acc(samps[ch["sampler"]]["output"])
                if any(v[1] < -1.0 for v in vals):
                    prop_hide_nodes.add(ch["target"]["node"])

    clips_out = []
    for anim in chosen_anims:
        aname = anim.get("name", "Idle_A")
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
                    uvals, svals = [], []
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

    pchar_path = PROFILE_PCHAR_DIR / f"{mesh_name}.pchar"
    if pchar_path.exists():
        print(f"  [SKIP] {mesh_name} already extracted")
        return {
            "meshName": mesh_name,
            "category": category,
            "pcharPath": f"Tools/MapExportData/ProfileModels/{mesh_name}.pchar",
            "textureName": f"{mesh_name}.png",
            "clips": ["Idle_A"],
        }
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
            blob.extend(struct.pack("<4f", ww[0] / s_w, ww[1] / s_w, ww[2] / s_w, ww[3] / s_w))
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
    print(f"  [3D {category:<8}] {mesh_name:<28} -> {v_cnt:5d} verts, {len(idx_u)//3:5d} tris, clips={[c['name'] for c in clips_out]}")
    return {
        "meshName": mesh_name,
        "category": category,
        "pcharPath": f"Tools/MapExportData/ProfileModels/{mesh_name}.pchar",
        "textureName": tex_name,
        "clips": [c["name"] for c in clips_out],
    }


def extract_profile_icons_from_source():
    """Extract exact original Fashion portraits, Doll icons, Title badges, and Guild Tech skill icons
    from Pokedaichien using _Z22appGetConfusedFileName7FString (confused_hash) and 2665312836.upk."""
    MAIN_HUD_DIR.mkdir(parents=True, exist_ok=True)
    PROFILE_UI_DIR.mkdir(parents=True, exist_ok=True)

    from decrypt_story_and_quests import parse_upk_exports, scan_top_tables, load_table, clean_ue3_plain
    from decrypt_ba_chu_stickers_and_shards import confused_hash

    upk_266 = SRC_DIR / "decrypted_effects" / "2665312836.upk"
    tx_dir = SRC_DIR / "Giai_Ma_Assets" / "Avatar_Nhan_Vat_Touxiang"
    skill_dir = SRC_DIR / "Giai_Ma_Assets" / "Ky_Nang_Skill"

    names, _imports, exports = parse_upk_exports(upk_266)
    data = [e for e in exports if len(e["data"]) > 50_000_000][0]["data"]
    tables = scan_top_tables(data, names)

    rcreate = {r["Id"]: r for r in load_table(data, names, tables, "HT_ROLE_CREATE_CONFIG_List") if "Id" in r}
    waiguan = {r["Id"]: r for r in load_table(data, names, tables, "HT_WaiGuanShuXing_CONFIG_List") if "Id" in r}
    dolls_cfg = load_table(data, names, tables, "HT_DOLL_CONFIG_List")
    tech_cfg = load_table(data, names, tables, "HT_CAMPTECH_ICON_CONFIG_List")

    print(f"[INFO] Loaded {len(rcreate)} RoleCreate rows, {len(waiguan)} WaiGuan rows, {len(dolls_cfg)} Doll rows")

    # Map every RoleCreate HeadIcon -> confused_hash -> exact PNG in Avatar_Nhan_Vat_Touxiang
    fashion_resolved = []
    for rid, wg in sorted(waiguan.items()):
        if rid == 99999:
            continue
        rc = rcreate.get(rid, {})
        head_icon = rc.get("HeadIcon", "")
        stem = os.path.splitext(os.path.basename(head_icon))[0] if head_icon else ""
        h = confused_hash(stem) if stem else 0
        png_path = tx_dir / f"{h}.png"
        if png_path.exists():
            dst_name = f"fashion_avatar_{rid}.png"
            if not (MAIN_HUD_DIR / dst_name).exists():
                shutil.copy2(png_path, MAIN_HUD_DIR / dst_name)
            fashion_resolved.append({
                "id": rid,
                "name": wg.get("WaiGuanName_A", ""),
                "type": wg.get("BasicWaiGuanType_A", ""),
                "headStem": stem,
                "hash": h,
                "spriteKey": f"fashion_avatar_{rid}",
                "avatarId": rc.get("avatarId", ""),
                "desc": clean_ue3_plain(wg.get("StrDesc_A", "")),
                "shards": wg.get("ItemNumber_A", 200) or 200,
            })

    print(f"[OK] Resolved & copied {len(fashion_resolved)} exact original Fashion character portraits from Avatar_Nhan_Vat_Touxiang!")
    for fr in fashion_resolved[:30]:
        print(f"  Fashion {fr['id']:6d} | {fr['name']:<24} | {fr['headStem']:<24} -> {fr['hash']}.png | {fr['avatarId']}")

    # Map every Doll HeadXImage_A -> confused_hash -> exact PNG in Avatar_Nhan_Vat_Touxiang
    doll_resolved = []
    for d in dolls_cfg:
        did = d.get("Id", 0)
        head_img = d.get("HeadXImage_A", "")
        stem = os.path.splitext(os.path.basename(head_img))[0] if head_img else ""
        h = confused_hash(stem) if stem else 0
        png_path = tx_dir / f"{h}.png"
        if png_path.exists():
            dst_name = f"doll_avatar_{did}.png"
            if not (MAIN_HUD_DIR / dst_name).exists():
                shutil.copy2(png_path, MAIN_HUD_DIR / dst_name)
            doll_resolved.append({
                "id": did,
                "name": d.get("DollName_A", ""),
                "rarityClass": d.get("XClass_A", "Normal"),
                "headStem": stem,
                "hash": h,
                "spriteKey": f"doll_avatar_{did}",
                "figureId": d.get("DollFigureID_A", ""),
                "desc": clean_ue3_plain(d.get("Desc_A", "")),
            })

    print(f"[OK] Resolved & copied {len(doll_resolved)} exact original Doll icons from Avatar_Nhan_Vat_Touxiang!")
    for dr in doll_resolved:
        print(f"  Doll    {dr['id']:6d} | {dr['name']:<24} | {dr['rarityClass']:<8} | {dr['headStem']:<20} -> {dr['hash']}.png | {dr['figureId']}")

    # Also copy Guild Tech skill icons
    if skill_dir.exists():
        skill_pngs = sorted(skill_dir.glob("*.png"))
        for idx, sp in enumerate(skill_pngs[:12]):
            dst_name = f"tech_skill_icon_{idx:02d}.png"
            if not (MAIN_HUD_DIR / dst_name).exists():
                shutil.copy2(sp, MAIN_HUD_DIR / dst_name)

    (EXPORT_DATA_DIR / "profile_ui_resolved.json").write_text(
        json.dumps({"fashions": fashion_resolved, "dolls": doll_resolved}, indent=2, ensure_ascii=False),
        encoding="utf-8",
    )


def main():
    print("=" * 72)
    print("  EXTRACTING REAL 3D PROFILE MODELS & ORIGINAL UI ASSETS")
    print("=" * 72)

    extract_profile_icons_from_source()

    models_out = []

    # 1. Protagonist with riding clip (Idle_ZuoQiShanYang) + standing clip (Idle_A)
    protag_glb = SRC_DIR / "Fashion_3D_Web" / "glb" / "0167_HT_ZJ_ZhuJueNan.glb"
    if protag_glb.exists():
        m = extract_glb_to_pchar("HT_ZJ_ZhuJueNan_Profile", protag_glb, "Protag")
        if m:
            models_out.append(m)

    # 2. Companion Mounts (Gogoat HT_ZQ_ZuoQiShanYang, Shiny Latias, Charizard, Lapras)
    mount_dir = SRC_DIR / "Thu_Cuoi_3D_Web" / "glb"
    want_mounts = [
        "0018_HT_ZQ_ZuoQiShanYang.glb",
        "0010_HT_ZQ_ShanGuangLaDiYaSi.glb",
        "0014_HT_ZQ_PenHuoLong.glb",
        "0001_HT_ZQ_ChengLong.glb",
    ]
    for mf in want_mounts:
        mp = mount_dir / mf
        if mp.exists():
            mname = mf.split("_", 1)[1][:-4]
            m = extract_glb_to_pchar(mname, mp, "Mount")
            if m:
                models_out.append(m)

    # 3. All 172 3D Fashion Costumes from fashion_data.json
    fashion_json_p = SRC_DIR / "fashion_data.json"
    if fashion_json_p.exists():
        fashions = json.loads(fashion_json_p.read_text(encoding="utf-8"))
        print(f"  Processing all {len(fashions)} Fashion models from fashion_data.json...")
        for f in fashions:
            mname = f.get("mesh", "")
            grel = f.get("glb_rel", "")
            gp = SRC_DIR / grel
            if gp.exists():
                m = extract_glb_to_pchar(mname, gp, "Costume")
                if m:
                    models_out.append(m)

    # 4. All 25 3D Dolls from doll_viewer_data.json
    doll_json_p = SRC_DIR / "doll_viewer_data.json"
    if doll_json_p.exists():
        dolls = json.loads(doll_json_p.read_text(encoding="utf-8"))
        print(f"  Processing all {len(dolls)} Doll models from doll_viewer_data.json...")
        for d in dolls:
            dname = d.get("mesh", "")
            grel = d.get("glb_rel", "")
            dp = SRC_DIR / grel
            if dp.exists():
                m = extract_glb_to_pchar(dname, dp, "Doll")
                if m:
                    models_out.append(m)

    manifest_file = EXPORT_DATA_DIR / "profile_models_manifest.json"
    manifest_file.write_text(json.dumps({"models": models_out}, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"\n[DONE] Extracted {len(models_out)} real 3D Profile models -> {manifest_file}")


if __name__ == "__main__":
    main()
