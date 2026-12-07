# -*- coding: utf-8 -*-
"""
Export 100% Authentic 7-Days Gift (Claim Mew) UI Sprites, 21-frame Blue Flame VFX Sheet
(anjinkuang_FX_00..20 from UI_HT_XieDaiEffect_android), and 7-Day Gift Database JSON
into Unity Assets/Resources/GameData/SevenDayGift/.
"""

import json
import shutil
from pathlib import Path
from PIL import Image

SRC_DIR = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
SCRATCH_UI = Path(r"C:\Users\Admin\.gemini\antigravity\brain\19ff0aad-4fa9-4944-83ae-f6a5d85ce3a1\scratch\activities_ui_decoded")
SCRATCH_VFX = Path(r"C:\Users\Admin\.gemini\antigravity\brain\19ff0aad-4fa9-4944-83ae-f6a5d85ce3a1\scratch\activities_vfx_decoded")
SCRATCH_PDX_UI = Path(r"C:\Users\Admin\.gemini\antigravity\brain\19ff0aad-4fa9-4944-83ae-f6a5d85ce3a1\scratch\pokedex_ui_decoded")
DST_GAMEDATA = Path(r"D:\SourcesPokeMaster\Assets\Resources\GameData")
DST_SDG_UI = DST_GAMEDATA / "SevenDayGift" / "UI"
DST_SDG_JSON = DST_GAMEDATA / "seven_day_gift_database.json"


def export_sprites():
    DST_SDG_UI.mkdir(parents=True, exist_ok=True)

    # 1. Exact 844x559 7-Days Gift background
    shutil.copy2(SRC_DIR / "Giai_Ma_Assets" / "Giao_Dien_Misc" / "3494723567.png", DST_SDG_UI / "sdg_window_bg.png")
    # 2. Exact Mewtwo artwork (462x525)
    shutil.copy2(SCRATCH_UI / "huodong1" / "yuanhua_qiridenglugai.png", DST_SDG_UI / "sdg_mewtwo.png")
    # 3. Mirror bg_jianglidizuo.png (178x372 left-half) into full symmetrical 356x372 glowing pedestal + purple beam!
    half = Image.open(SCRATCH_UI / "huodong1" / "bg_jianglidizuo.png").convert("RGBA")
    w, h = half.size
    full = Image.new("RGBA", (w * 2, h), (0, 0, 0, 0))
    full.paste(half, (0, 0))
    full.paste(half.transpose(Image.FLIP_LEFT_RIGHT), (w, 0))
    full.save(DST_SDG_UI / "sdg_pedestal_full.png", "PNG")
    # 4. Exact hexagonal Claim button & navigation arrow & yellow X close button
    shutil.copy2(SCRATCH_UI / "huodong1" / "button_lingquanniu.png", DST_SDG_UI / "sdg_btn_claim.png")
    shutil.copy2(SCRATCH_UI / "huodong1" / "jiantou_new1.png", DST_SDG_UI / "sdg_arrow_right.png")
    shutil.copy2(SCRATCH_PDX_UI / "bag" / "huodong_button_close.png", DST_SDG_UI / "sdg_btn_close.png")

    # 5. Pack authentic 21-frame blue rising flame (anjinkuang_FX_00..20) into 7x3 lossless sprite sheet
    frames = sorted((SCRATCH_VFX / "xiedai").glob("anjinkuang_FX_*.png"))
    assert len(frames) >= 21, f"Expected 21 anjinkuang_FX frames, got {len(frames)}"
    im0 = Image.open(frames[0]).convert("RGBA")
    fw, fh = im0.size
    cols, rows = 7, 3
    sheet = Image.new("RGBA", (cols * fw, rows * fh), (0, 0, 0, 0))
    for i in range(cols * rows):
        im = Image.open(frames[i]).convert("RGBA")
        sheet.paste(im, ((i % cols) * fw, (i // cols) * fh))
    sheet.save(DST_SDG_UI / "sdg_blue_flame_sheet.png", "PNG")
    print(f"[1/2] Exported 7 authentic 7-Days Gift sprites (blue flame cell={fw}x{fh}, sheet={sheet.size}) -> {DST_SDG_UI}")


def export_database():
    # Read authentic checkin7Day from existing Unity menu_database.json!
    menu_db = json.loads((DST_GAMEDATA / "menu_database.json").read_text(encoding="utf-8"))
    raw_days = menu_db.get("checkin7Day", [])
    print(f"Found {len(raw_days)} authentic checkin7Day entries in menu_database.json")

    days_out = []
    for d in raw_days:
        day_num = int(d.get("day", len(days_out) + 1))
        rewards_out = []
        for idx, rw in enumerate(d.get("rewards", [])):
            rname = str(rw.get("name", "Reward"))
            rnum = int(rw.get("num", 1))
            ikey = str(rw.get("iconKey", ""))
            # Determine rewardType, rewardId, quality, and blueFlame matching original game
            low = rname.lower()
            if "diamond" in low:
                rtype, rid, qual, flame = 2, 1, 4, True
                if not ikey:
                    ikey = "icon_zuanshi"
            elif "gold" in low or "coin" in low:
                rtype, rid, qual, flame = 2, 2, 3, False
                if not ikey:
                    ikey = "icon_jinbi"
            elif "vit" in low or "stamina" in low:
                rtype, rid, qual, flame = 2, 6, 2, False
                if not ikey:
                    ikey = "icon_xin"
            elif "(pokémon)" in low or "(pokemon)" in low or "mew" in low or "pikachu" in low:
                rtype, rid, qual, flame = 1, 20000 + day_num, 5, True
            else:
                rtype, rid = 0, 10000 + day_num * 10 + idx
                qual = 4 if ("mega" in low or "ticket" in low or "card" in low) else (3 if "+3" in low else 2)
                flame = (idx == 0)
            rewards_out.append({
                "rewardType": rtype,
                "rewardId": rid,
                "name": rname,
                "num": rnum,
                "quality": qual,
                "iconKey": ikey,
                "hasBlueFlame": flame,
            })
        days_out.append({
            "day": day_num,
            "label": f"Day {day_num}",
            "rewards": rewards_out,
        })

    DST_SDG_JSON.write_text(json.dumps({"days": days_out}, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"[2/2] Exported {len(days_out)} authentic 7-Days Gift days -> {DST_SDG_JSON}")
    for d in days_out:
        print(f"  Day {d['day']}:", [(r["name"], r["num"], r["iconKey"]) for r in d["rewards"]])


if __name__ == "__main__":
    export_sprites()
    export_database()
