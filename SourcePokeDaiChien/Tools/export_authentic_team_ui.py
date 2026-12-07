# -*- coding: utf-8 -*-
"""
Export 100% Authentic Team (DuiWu) UI sprites & 3D stage grid background directly
from Pokedaichien source UPKs:
- 696390867.upk (UI_HT_chongwu_android -> 2048x2048 ETC1 RGB + ETC1 Alpha atlas)
- 1007369346.upk (DM_DuiWu_BeiJing -> 512x512 futuristic dark blue grid background)
Into Unity Assets/Resources/GameData/Team/.
"""

import glob
import struct
import sys
import zlib
from pathlib import Path
from PIL import Image

BASE = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
sys.path.insert(0, str(BASE))
import texture2ddecoder
from decrypt_ba_chu_stickers_and_shards import extract_uv_frames
from decrypt_story_and_quests import parse_upk_exports

FST_DIR = BASE / "assets" / "DataAndroid"
OUT_DIR = Path(r"D:\SourcesPokeMaster\Assets\Resources\GameData\Team")


def decomp_chunk(raw: bytes, offset: int) -> bytes:
    tag, blk_sz, c_sum, u_sum = struct.unpack_from("<IIII", raw, offset)
    num_blks = (u_sum + blk_sz - 1) // blk_sz
    hdr_off = offset + 16
    bpos = hdr_off + num_blks * 8
    out = bytearray()
    for _ in range(num_blks):
        bc_sz, _ = struct.unpack_from("<II", raw, hdr_off)
        hdr_off += 8
        out.extend(zlib.decompress(raw[bpos : bpos + bc_sz]))
        bpos += bc_sz
    return bytes(out)


def find_fst_for_mip(tfc_off: int, u_sz: int, c_sz: int) -> Path:
    tag_fst = b"\x86\xC7\xE4\x47"
    best = None
    for fp_str in glob.glob(str(FST_DIR / "*.fst.png")):
        fp = Path(fp_str)
        raw = fp.read_bytes()
        if tfc_off + 16 <= len(raw) and raw[tfc_off : tfc_off + 4] == tag_fst:
            blk_sz, c_sum, u_sum = struct.unpack_from("<III", raw, tfc_off + 4)
            if u_sum == u_sz:
                if c_sum == c_sz or abs(c_sum - c_sz) < 64:
                    return fp
                if best is None:
                    best = fp
    return best


def decode_etc1_rgba_atlas(upk_name: str):
    upk_p = BASE / "decrypted_effects" / upk_name
    names, _, exports = parse_upk_exports(upk_p)
    te = [e for e in exports if e["cls"] == "Texture2D"][0]
    d = te["data"]
    mips = []
    for sp in range(len(d) - 23):
        fl, u_sz, c_sz, tfc_off, sx, sy = struct.unpack_from("<IIIIII", d, sp)
        if fl == 3 and sx == 2048 and sy == 2048 and u_sz == (sx * sy) // 2:
            mips.append((u_sz, c_sz, tfc_off, sx, sy))
    assert len(mips) >= 2, f"Expected 2 ETC1 2048x2048 mips (RGB+Alpha) in {upk_name}, got {len(mips)}"

    # Both RGB and Alpha mips live in the SAME .fst.png file!
    m0, m1 = mips[0], mips[1]
    tag_fst = b"\x86\xC7\xE4\x47"
    matched_fst = None
    for fp_str in glob.glob(str(FST_DIR / "*.fst.png")):
        fp = Path(fp_str)
        raw = fp.read_bytes()
        off0, off1 = m0[2], m1[2]
        if off0 + 16 <= len(raw) and off1 + 16 <= len(raw):
            if raw[off0 : off0 + 4] == tag_fst and raw[off1 : off1 + 4] == tag_fst:
                _, _, u0 = struct.unpack_from("<III", raw, off0 + 4)
                _, _, u1 = struct.unpack_from("<III", raw, off1 + 4)
                if u0 == m0[0] and u1 == m1[0]:
                    matched_fst = (fp, raw)
                    break
    assert matched_fst is not None, f"No single FST matches both mips of {upk_name}"
    fst_p, raw_fst = matched_fst
    print(f"[OK] Exact FST match for {upk_name}: {fst_p.name} (size={len(raw_fst)})")

    decoded = []
    for (u_sz, c_sz, tfc_off, sx, sy) in (m0, m1):
        raw_etc1 = decomp_chunk(raw_fst, tfc_off)
        bgra = texture2ddecoder.decode_etc1(raw_etc1, sx, sy)
        img = Image.frombytes("RGBA", (sx, sy), bgra, "raw", "BGRA")
        decoded.append(img)

    # Determine which is RGB vs Alpha: alpha channel image is grayscale (R==G==B)
    def color_diff(im):
        px = im.resize((64, 64)).convert("RGB")
        return sum(abs(r - g) + abs(g - b) for r, g, b in px.getdata())

    d0, d1 = color_diff(decoded[0]), color_diff(decoded[1])
    rgb_img, alpha_img = (decoded[0], decoded[1]) if d0 >= d1 else (decoded[1], decoded[0])
    r, g, b, _ = rgb_img.split()
    a = alpha_img.convert("L")
    atlas = Image.merge("RGBA", (r, g, b, a))
    print(f"[OK] Decoded ETC1+A {upk_name} (2048x2048, d0={d0}, d1={d1})")
    frames = extract_uv_frames(upk_p)
    return atlas, frames, 2048, 2048


def decode_single_etc1(upk_name: str, tex_name: str, out_path: Path):
    upk_p = BASE / "decrypted_effects" / upk_name
    names, _, exports = parse_upk_exports(upk_p)
    te = [e for e in exports if e["cls"] == "Texture2D" and e["name"] == tex_name][0]
    d = te["data"]
    best_mip = None
    for sp in range(len(d) - 23):
        fl, u_sz, c_sz, tfc_off, sx, sy = struct.unpack_from("<IIIIII", d, sp)
        if fl == 3 and sx in (256, 512, 1024) and sy in (256, 512, 1024) and u_sz == (sx * sy) // 2:
            if best_mip is None or sx > best_mip[3]:
                best_mip = (u_sz, c_sz, tfc_off, sx, sy)
    assert best_mip is not None, f"No ETC1 mip for {tex_name}"
    u_sz, c_sz, tfc_off, sx, sy = best_mip
    fst_p = find_fst_for_mip(tfc_off, u_sz, c_sz)
    assert fst_p is not None, f"No FST match for {tex_name} off={tfc_off} c_sz={c_sz}"
    raw_etc1 = decomp_chunk(fst_p.read_bytes(), tfc_off)
    bgra = texture2ddecoder.decode_etc1(raw_etc1, sx, sy)
    img = Image.frombytes("RGBA", (sx, sy), bgra, "raw", "BGRA")
    img.save(out_path, "PNG")
    print(f"[OK] Decoded {tex_name} ({sx}x{sy}) -> {out_path.name}")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # 1. Decode DM_DuiWu_BeiJing (Team 3D stage dark blue futuristic grid background!)
    decode_single_etc1("1007369346.upk", "DM_DuiWu_BeiJing", OUT_DIR / "team_stage_grid_bg.png")

    # 2. Decode UI_HT_chongwu_android (696390867.upk)
    atlas, frames, sx, sy = decode_etc1_rgba_atlas("696390867.upk")

    wanted = [
        "duiwu_button.png",
        "duiwu_cube_1.png",
        "duiwu_cube_2.png",
        "duiwu_cube_3.png",
        "duiwu_cube_4.png",
        "duiwu_cube_5.png",
        "duiwu_cube_6.png",
        "duiwu_cube_7.png",
        "team_1.png",
        "team_2.png",
        "team_3.png",
        "team_4.png",
        "plus.png",
        "lock_01.png",
        "lock_02.png",
        "bg_bottom.png",
        "bg_left.png",
        "bg_top.png",
        "button_add_1.png",
        "button_add_2.png",
        "button_blue.png",
        "button_small.png",
        "button_smalllight.png",
        "button_closeup.png",
        "button_closedown.png",
        "close_01.png",
        "jiantou_left.png",
        "jiantou_lefttouch.png",
        "jiantou_01.png",
        "jiantou_02.png",
        "jiantou_03.png",
        "jiantou_04.png",
        "jiantou_up.png",
        "di_zhanli.png",
        "kuohao.png",
        "kuohao02.png",
        "xuanzhongkuang_huang.png",
        "bg_xiangke.png",
        "bg_xiangke_mask.png",
        "shuxing_xuanzhongkuang.png",
        "liebiao_2bei.png",
        "liebiao_jianban.png",
        "liebiao_wuxiao.png",
        "liebiao_yiban.png",
        "liebiao_gedou.png",
        "liebiao_feixing.png",
        "liebiao_du.png",
        "liebiao_dishang.png",
        "liebiao_yanshi.png",
        "liebiao_chong.png",
        "liebiao_youling.png",
        "liebiao_gang.png",
        "liebiao_huo.png",
        "liebiao_shui.png",
        "liebiao_cao.png",
        "liebiao_dian.png",
        "liebiao_chaonengli.png",
        "liebiao_bing.png",
        "liebiao_long.png",
        "liebiao_e.png",
        "liebiao_yaojing.png",
        "liebiao_wenhao.png",
        "liebiao_quanshuxing.png",
    ]
    for i in range(1, 21):
        wanted.append(f"button_ele_{i}.png")

    exported = 0
    for src in wanted:
        if src not in frames:
            print(f"  [MISS] {src}")
            continue
        fx, fy, fw, fh = frames[src]
        crop = atlas.crop((max(0, fx), max(0, fy), min(sx, fx + fw), min(sy, fy + fh)))
        dst = OUT_DIR / f"team_{src}"
        crop.save(dst, "PNG")
        exported += 1
    print(f"[DONE] Exported {exported} authentic Team UI sprites to {OUT_DIR}")


if __name__ == "__main__":
    main()
