# -*- coding: utf-8 -*-
"""
Export 100% Authentic Bottom-Right '+' Expandable Menu Tray sprites directly from Pokedaichien:
- UI_HT_zhujiemian1_android (1633394750.upk, lossless 2048x2048 PF_A8R8G8B8):
  Team (icon_zhenying), Computer (icon_chongwudiannao), Enhance (icon_bianqiang circular),
  Berry (icon_shuguo), Base (icon_jidi) + light/touch states.
- UI_HT_zhujiemian_android (already RGBA-corrected in Assets/Game/UI/MainHUD/):
  Guild (icon_shetuan), Friends (icon_haoyou), Achievement (icon_chengjiu), Mission (icon_renwu),
  '+' button (icon_caidan), slanted cyan bar (changtiaodi), red '!' badge (icon_redpoint).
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
from decrypt_ba_chu_stickers_and_shards import extract_uv_frames
from decrypt_story_and_quests import parse_upk_exports

FST_DIR = BASE / "assets" / "DataAndroid"
MAIN_HUD_DIR = Path(r"D:\SourcesPokeMaster\Assets\Game\UI\MainHUD")
OUT_DIR = Path(r"D:\SourcesPokeMaster\Assets\Resources\GameData\BottomTray")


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


def find_fst_exact(tfc_off: int, u_sz: int, c_sz: int) -> Path:
    tag_fst = b"\x86\xC7\xE4\x47"
    for fp_str in glob.glob(str(FST_DIR / "*.fst.png")):
        fp = Path(fp_str)
        # Fast size pre-filter for tfc_off == 0
        if tfc_off == 0 and abs(fp.stat().st_size - c_sz) > 4096:
            continue
        raw = fp.read_bytes()
        if tfc_off + 16 <= len(raw) and raw[tfc_off : tfc_off + 4] == tag_fst:
            blk_sz, c_sum, u_sum = struct.unpack_from("<III", raw, tfc_off + 4)
            if u_sum == u_sz and (len(raw) == c_sz or c_sum == c_sz or abs(len(raw) - c_sz) < 2048):
                return fp
    return None


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # 1. Decode UI_HT_zhujiemian1_android (1633394750.upk, lossless 2048x2048 PF_A8R8G8B8)
    upk_p = BASE / "decrypted_effects" / "1633394750.upk"
    names, _, exports = parse_upk_exports(upk_p)
    te = [e for e in exports if e["cls"] == "Texture2D"][0]
    d = te["data"]
    mip = None
    for sp in range(len(d) - 23):
        flag, u_sz, c_sz, tfc_off, sx, sy = struct.unpack_from("<IIIIII", d, sp)
        if flag == 3 and sx == 2048 and sy == 2048 and u_sz == sx * sy * 4:
            mip = (u_sz, c_sz, tfc_off, sx, sy)
            break
    assert mip is not None, "Could not locate 2048x2048 PF_A8R8G8B8 mip in 1633394750.upk"
    u_sz, c_sz, tfc_off, sx, sy = mip
    fst_p = find_fst_exact(tfc_off, u_sz, c_sz)
    assert fst_p is not None, f"Could not find FST for tfc_off={tfc_off}, u_sz={u_sz}, c_sz={c_sz}"
    print(f"[OK] Decoded 1633394750.upk ({sx}x{sy} lossless BGRA) from {fst_p.name}")

    raw_rgba = decomp_chunk(fst_p.read_bytes(), tfc_off)
    atlas = Image.frombytes("RGBA", (sx, sy), raw_rgba, "raw", "RGBA")

    frames = extract_uv_frames(upk_p)
    wanted_zjm1 = {
        "icon_zhenying.png": "tray_team.png",
        "icon_zhenyinglight.png": "tray_team_light.png",
        "icon_chongwudiannao.png": "tray_computer.png",
        "icon_chongwudiannaotouch.png": "tray_computer_light.png",
        "icon_bianqiang.png": "tray_enhance.png",
        "icon_bianqianglight.png": "tray_enhance_light.png",
        "icon_shuguo.png": "tray_berry.png",
        "icon_shuguolight.png": "tray_berry_light.png",
        "icon_jidi.png": "tray_base.png",
        "icon_jidilight.png": "tray_base_light.png",
    }

    for src_name, dst_name in wanted_zjm1.items():
        if src_name not in frames:
            print(f"[WARN] Missing frame: {src_name}")
            continue
        fx, fy, fw, fh = frames[src_name]
        crop = atlas.crop((max(0, fx), max(0, fy), min(sx, fx + fw), min(sy, fy + fh)))
        crop.save(OUT_DIR / dst_name, "PNG")
        print(f"  [EXPORTED] {src_name} -> {dst_name} ({crop.size[0]}x{crop.size[1]})")

    # 2. Copy remaining authentic sprites from MainHUD (already RGBA-verified!)
    copy_map = {
        "icon_shetuan.png": "tray_guild.png",
        "icon_shetuanlight.png": "tray_guild_light.png",
        "icon_haoyou.png": "tray_friends.png",
        "icon_haoyoulight.png": "tray_friends_light.png",
        "icon_chengjiu.png": "tray_achievement.png",
        "icon_chengjiulight.png": "tray_achievement_light.png",
        "icon_renwu.png": "tray_mission.png",
        "icon_renwulight.png": "tray_mission_light.png",
        "icon_caidan.png": "tray_plus.png",
        "icon_caidanlight.png": "tray_plus_light.png",
        "changtiaodi.png": "tray_bar_bg.png",
        "icon_redpoint.png": "tray_redpoint.png",
    }
    for src_name, dst_name in copy_map.items():
        src_p = MAIN_HUD_DIR / src_name
        if src_p.exists():
            shutil.copy2(src_p, OUT_DIR / dst_name)
            print(f"  [COPIED] {src_name} -> {dst_name}")
        else:
            print(f"[WARN] Missing MainHUD sprite: {src_name}")

    print("[DONE] All authentic BottomTray sprites exported!")


if __name__ == "__main__":
    main()
