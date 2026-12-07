# -*- coding: utf-8 -*-
"""
Decode authentic 3D Showcase Stage textures from Pokedaichien:
- 986445793.upk (HT_ChongWuJieMian / HT_LeiTai_BeiJing02 / T_FX_pingtai_a / TE_SuMingDuiShou_*)
- 1017335049.upk / 1000728923.upk (chongwujiemian_light_z01 / chongwujiemian_mov_z01 / T_FX_chongwujiemian_b)
And export authentic default Custom Avatar Frame (TouXiangKuang_0.png + TouXiangKuang_lv_0.png).
"""

import glob
import shutil
import struct
import sys
import zlib
from pathlib import Path
from PIL import Image

BASE = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
sys.path.insert(0, str(BASE))
import texture2ddecoder
from decrypt_story_and_quests import parse_upk_exports

FST_DIR = BASE / "assets" / "DataAndroid"
SCRATCH_OUT = Path(r"C:\Users\Admin\.gemini\antigravity\brain\19ff0aad-4fa9-4944-83ae-f6a5d85ce3a1\scratch\stage_decoded")
UNITY_OUT = Path(r"D:\SourcesPokeMaster\Assets\Resources\GameData\ProfileStage")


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


def build_fst_index():
    tag_fst = b"\x86\xC7\xE4\x47"
    idx = {}
    for fp_str in glob.glob(str(FST_DIR / "*.fst.png")):
        fp = Path(fp_str)
        raw = fp.read_bytes()
        pos = 0
        while True:
            pos = raw.find(tag_fst, pos)
            if pos == -1 or pos + 16 > len(raw):
                break
            blk_sz, c_sum, u_sum = struct.unpack_from("<III", raw, pos + 4)
            idx.setdefault((pos, u_sum), []).append((fp, c_sum, len(raw)))
            pos += 4
    return idx


def decode_upk_textures(upk_path: Path, fst_idx, out_dir: Path, filter_names=None):
    out_dir.mkdir(parents=True, exist_ok=True)
    names, _, exports = parse_upk_exports(upk_path)
    for e in exports:
        if e["cls"] != "Texture2D":
            continue
        tname = e["name"]
        if filter_names and tname not in filter_names:
            continue
        d = e["data"]
        # Scan for highest-res mip header (flag, u_sz, c_sz, tfc_off, sx, sy)
        best = None
        for sp in range(len(d) - 23):
            flag, u_sz, c_sz, off, sx, sy = struct.unpack_from("<IIIIII", d, sp)
            if sx in (64, 128, 256, 512, 1024, 2048) and sy in (64, 128, 256, 512, 1024, 2048):
                if flag == 3 and u_sz in ((sx * sy) // 2, sx * sy, sx * sy * 2, sx * sy * 4):
                    if best is None or sx * sy > best[4] * best[5]:
                        best = (flag, u_sz, c_sz, off, sx, sy, sp)
                elif flag == 0 and u_sz in ((sx * sy) // 2, sx * sy, sx * sy * 4) and sp + 24 + u_sz <= len(d) + 32:
                    if best is None or sx * sy > best[4] * best[5]:
                        best = (flag, u_sz, c_sz, off, sx, sy, sp)
        if not best:
            print(f"  [SKIP] {tname} (no matching mip, len={len(d)})")
            continue
        flag, u_sz, c_sz, off, sx, sy, sp = best
        raw = None
        if flag == 3:
            cands = fst_idx.get((off, u_sz), [])
            match_fp = None
            for fp, cs, flen in cands:
                if cs == c_sz or flen == c_sz or abs(flen - c_sz) < 2048:
                    match_fp = fp
                    break
            if not match_fp and cands:
                match_fp = cands[0][0]
            if not match_fp:
                print(f"  [MISS FST] {tname} {sx}x{sy} off={off} u={u_sz} c={c_sz}")
                continue
            raw_fst = match_fp.read_bytes()
            raw = decomp_chunk(raw_fst, off)
        else:
            # inline
            raw = d[sp + 16 : sp + 16 + u_sz]

        try:
            if len(raw) == sx * sy * 4:
                im = Image.frombytes("RGBA", (sx, sy), raw, "raw", "BGRA")
            elif len(raw) == (sx * sy) // 2:
                bgra = texture2ddecoder.decode_etc1(raw, sx, sy)
                im = Image.frombytes("RGBA", (sx, sy), bgra, "raw", "BGRA")
            elif len(raw) == sx * sy:
                bgra = texture2ddecoder.decode_bc3(raw, sx, sy)
                im = Image.frombytes("RGBA", (sx, sy), bgra, "raw", "BGRA")
            else:
                print(f"  [UNSUP] {tname} len={len(raw)} for {sx}x{sy}")
                continue
            im.save(out_dir / f"{tname}.png", "PNG")
            print(f"  [OK] {tname} ({sx}x{sy})")
        except Exception as ex:
            print(f"  [ERR] {tname}: {ex}")


def main():
    UNITY_OUT.mkdir(parents=True, exist_ok=True)
    # 1. Copy authentic default Custom Avatar Frame + Level Badge from view_avatars.html
    frames_dir = BASE / "Giai_Ma_Avatars" / "Khung_Avatar_Frames"
    shutil.copy2(frames_dir / "TouXiangKuang_0.png", UNITY_OUT / "avatar_frame_default.png")
    shutil.copy2(frames_dir / "TouXiangKuang_lv_0.png", UNITY_OUT / "avatar_lv_default.png")
    print("[OK] Copied TouXiangKuang_0.png & TouXiangKuang_lv_0.png -> ProfileStage/")

    # 2. Decode authentic 3D Showcase Stage textures
    fst_idx = build_fst_index()
    print("[INFO] Decoding 986445793.upk (HT_ChongWuJieMian)...")
    decode_upk_textures(BASE / "decrypted_maps" / "986445793.upk", fst_idx, SCRATCH_OUT / "986445793")
    print("[INFO] Decoding 1017335049.upk (chongwujiemian VFX)...")
    decode_upk_textures(
        BASE / "decrypted_maps" / "1017335049.upk",
        fst_idx,
        SCRATCH_OUT / "1017335049",
        filter_names={"chongwujiemian_light_z01", "chongwujiemian_mov_z01", "T_FX_chongwujiemian_b", "guangyun214"},
    )
    print("[INFO] Decoding 1000728923.upk (T_FX_chongwujiemian_b)...")
    decode_upk_textures(
        BASE / "decrypted_maps" / "1000728923.upk",
        fst_idx,
        SCRATCH_OUT / "1000728923",
        filter_names={"T_FX_chongwujiemian_b", "chongwujiemian_light_z01", "chongwujiemian_mov_z01"},
    )
    print("[DONE]")


if __name__ == "__main__":
    main()
