# -*- coding: utf-8 -*-
"""
Export 100% Authentic Shard (Zhaohuan) UI sprites directly from Pokedaichien
696390867.upk (UI_HT_chongwu_android -> 404535740.fst.png) into
Assets/Resources/GameData/Shard/.
"""

import sys
from pathlib import Path

sys.path.insert(0, r"D:\SourcesPokeMaster\Tools")
import export_authentic_team_ui as ex

OUT_DIR = Path(r"D:\SourcesPokeMaster\Assets\Resources\GameData\Shard")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    atlas, frames, sx, sy = ex.decode_etc1_rgba_atlas("696390867.upk")

    wanted = [
        "zhaohuan_title.png",
        "zhaohuan_kuang_bg.png",
        "zhaohuan_kuang_S.png",
        "zhaohuan_kuang_SS.png",
        "zhaohuan_kuang_select.png",
        "bg_top.png",
        "bg_left.png",
        "bg_01.png",
        "bg_02.png",
        "button_gray.png",
        "button_blue.png",
        "button_green.png",
        "youhua_button_yellow_1.png",
        "youhua_button_yellow_2.png",
        "exp_cube_bg.png",
        "exp_cube_1.png",
        "exp_cube_2.png",
        "exp_cube_3.png",
        "font_wenhao.png",
        "leidatu.png",
        "icon_ronghe.png",
        "button_normal.png",
        "button_quedingup.png",
        "button_zhaiup.png",
        "button_longup.png",
        "jiantou_up.png",
    ]

    exported = 0
    for src in wanted:
        if src not in frames:
            print(f"  [MISS] {src}")
            continue
        fx, fy, fw, fh = frames[src]
        crop = atlas.crop((max(0, fx), max(0, fy), min(sx, fx + fw), min(sy, fy + fh)))
        crop.save(OUT_DIR / f"shard_{src}", "PNG")
        exported += 1
        print(f"  [OK] {src} ({fw}x{fh})")
    print(f"[DONE] Exported {exported} authentic Shard UI sprites to {OUT_DIR}")


if __name__ == "__main__":
    main()
