# -*- coding: utf-8 -*-
"""
Export 100% Authentic Main City HUD sprites matching Reference Screenshot 2
directly from Pokedaichien lossless 2048x2048 PF_A8R8G8B8 atlases:
- UI_HT_zhujiemian1_android (1633394750.upk -> 1420635460.fst.png)
- UI_HT_zhujiemian2_android (1606773507.upk)
Into Unity Assets/Resources/GameData/MainHUD_Ref/.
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
OUT_DIR = Path(r"D:\SourcesPokeMaster\Assets\Resources\GameData\MainHUD_Ref")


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
        if tfc_off == 0 and abs(fp.stat().st_size - c_sz) > 4096:
            continue
        raw = fp.read_bytes()
        if tfc_off + 16 <= len(raw) and raw[tfc_off : tfc_off + 4] == tag_fst:
            blk_sz, c_sum, u_sum = struct.unpack_from("<III", raw, tfc_off + 4)
            if u_sum == u_sz and (len(raw) == c_sz or c_sum == c_sz or abs(len(raw) - c_sz) < 2048):
                return fp
    return None


def decode_rgba_atlas(upk_name: str):
    upk_p = BASE / "decrypted_effects" / upk_name
    names, _, exports = parse_upk_exports(upk_p)
    te = [e for e in exports if e["cls"] == "Texture2D"][0]
    d = te["data"]
    mip = None
    for sp in range(len(d) - 23):
        flag, u_sz, c_sz, tfc_off, sx, sy = struct.unpack_from("<IIIIII", d, sp)
        if flag == 3 and sx == 2048 and sy == 2048 and u_sz == sx * sy * 4:
            mip = (u_sz, c_sz, tfc_off, sx, sy)
            break
    assert mip is not None, f"No 2048x2048 PF_A8R8G8B8 mip in {upk_name}"
    u_sz, c_sz, tfc_off, sx, sy = mip
    fst_p = find_fst_exact(tfc_off, u_sz, c_sz)
    assert fst_p is not None, f"No FST match for {upk_name} (c_sz={c_sz})"
    print(f"[OK] Decoded {upk_name} from {fst_p.name}")
    raw_rgba = decomp_chunk(fst_p.read_bytes(), tfc_off)
    atlas = Image.frombytes("RGBA", (sx, sy), raw_rgba, "raw", "RGBA")
    frames = extract_uv_frames(upk_p)
    return atlas, frames, sx, sy


def export_list(atlas, frames, sx, sy, mapping):
    for src, dst in mapping.items():
        if src not in frames:
            print(f"  [MISS] {src}")
            continue
        fx, fy, fw, fh = frames[src]
        crop = atlas.crop((max(0, fx), max(0, fy), min(sx, fx + fw), min(sy, fy + fh)))
        crop.save(OUT_DIR / dst, "PNG")
        print(f"  [OK] {src} -> {dst} ({crop.size[0]}x{crop.size[1]})")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # 1. zhujiemian1 (1633394750.upk)
    a1, f1, sx1, sy1 = decode_rgba_atlas("1633394750.upk")
    export_list(a1, f1, sx1, sy1, {
        "icon_huoyuerenwu.png": "hud_active_quest.png",
        "icon_chengzhangjijin.png": "hud_growth_fund.png",
        "icon_yueka.png": "hud_mcard.png",
        "icon_jinlile.png": "hud_golden_carp.png",
        "icon_kuafuchongzhi.png": "hud_cross_recharge.png",
        "icon_kuafuxiaofei.png": "hud_cross_consumption.png",
        "icon_xinggechongzhi.png": "hud_nature_reset.png",
        "icon_xingyunq.png": "hud_lucky_lot.png",
        "icon_jingxibaoxiang.png": "hud_surprise_chest.png",
        "icon_xingyunduobao.png": "hud_lucky_treasure.png",
        "icon_ziyuanzhuihui.png": "hud_retrieve_resources.png",
        "icon_zhengduomibao.png": "hud_treasure_raid.png",
        "icon_yuanzhu01.png": "hud_assist.png",
        "icon_yuanzhutouch.png": "hud_assist_touch.png",
        "icon_zhaohui_tilixiaohao.png": "hud_ap_consumption.png",
    })

    # 2. zhujiemian2 (1606773507.upk)
    a2, f2, sx2, sy2 = decode_rgba_atlas("1606773507.upk")
    export_list(a2, f2, sx2, sy2, {
        "icon_bingo.png": "hud_bingo.png",
        "icon_qiji.png": "hud_miracle_exchange.png",
        "icon_zhanling.png": "hud_war_token.png",
        "icon_zzl.png": "hud_monopoly.png",
        "icon_ccl.png": "hud_hammer_joy.png",
        "button_guanjia.png": "hud_housekeeper.png",
        "button_guanjiatouch.png": "hud_housekeeper_touch.png",
        "icon_jinglingqiu.png": "hud_pokeball.png",
        "icon_jinglingqiutouch.png": "hud_pokeball_touch.png",
    })

    # 3. Copy already-verified MainHUD icons needed for Reference 2
    for src, dst in {
        "icon_shijian.png": "hud_topright_event.png",
        "icon_shijiantouch.png": "hud_topright_event_touch.png",
        "icon_talk.png": "hud_chat.png",
        "icon_talklight.png": "hud_chat_light.png",
        "icon_redpoint.png": "hud_redpoint.png",
    }.items():
        p = MAIN_HUD_DIR / src
        if p.exists():
            shutil.copy2(p, OUT_DIR / dst)
            print(f"  [COPY] {src} -> {dst}")

    print("[DONE] Exported Reference 2 HUD icons!")


if __name__ == "__main__":
    main()
