# -*- coding: utf-8 -*-
"""
Export 100% Authentic Exciting Activities (Event) UI Sprites & Database JSON
directly from Pokedaichien original UPK tables (HT_OA_CONFIG_List + HT_OA_REWARD_CONFIG_List)
and decoded UE3 UI atlases into Unity Assets/Resources/GameData/Activities/.
"""

import json
import shutil
import sys
from collections import defaultdict
from pathlib import Path
from PIL import Image

SRC_DIR = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
SCRATCH_UI = Path(r"C:\Users\Admin\.gemini\antigravity\brain\19ff0aad-4fa9-4944-83ae-f6a5d85ce3a1\scratch\activities_ui_decoded")
SCRATCH_PDX_UI = Path(r"C:\Users\Admin\.gemini\antigravity\brain\19ff0aad-4fa9-4944-83ae-f6a5d85ce3a1\scratch\pokedex_ui_decoded")
DST_GAMEDATA = Path(r"D:\SourcesPokeMaster\Assets\Resources\GameData")
DST_ACT_UI = DST_GAMEDATA / "Activities" / "UI"
DST_ACT_JSON = DST_GAMEDATA / "activities_database.json"

sys.path.insert(0, str(SRC_DIR))
from decrypt_story_and_quests import UPK_PATH, clean_ue3_plain, load_table, parse_upk_exports, scan_top_tables

# Exact 12 authentic Exciting Activities in the exact order shown in original game UI
ORDERED_ACTIVITY_IDS = [
    34,   # General Benefit (EGrowthFund)
    37,   # Pikachu's Friendship (Epikaqiu)
    4,    # Level Benefit (ELevels)
    43,   # VIP Gift (EVipmianfei)
    207,  # Cumulative recharge (ECharge)
    40,   # Daily Sale! (TTLJchongzhi)
    136,  # Adv-Capsule Gift! (ELotteryRMB)
    33,   # Daily Diamonds Rewards (EWelfareCard)
    108,  # Diamonds Burning (EConsumption)
    21,   # VIP Value Set (EVIPPackage)
    38,   # Collecting Fun (Eshouji)
    30,   # Supreme VIP Title (ETop)
]


def export_ui_sprites():
    DST_ACT_UI.mkdir(parents=True, exist_ok=True)
    copies = {
        "act_window_bg.png": SRC_DIR / "Giai_Ma_Assets" / "Giao_Dien_Misc" / "2194294428.png",
        "act_header_logo.png": SCRATCH_UI / "rgb4_4" / "font_jingcaihd.png",
        "act_countdown_label.png": SCRATCH_UI / "login" / "font_huodongdaojishi.png",
        "act_tab_selected.png": SCRATCH_UI / "fuli" / "button_anniu01.png",
        "act_tab_normal.png": SCRATCH_UI / "fuli" / "button_anniu02.png",
        "act_btn_claim.png": SCRATCH_UI / "fuli" / "button_lingquhd.png",
        "act_btn_close.png": SCRATCH_PDX_UI / "bag" / "huodong_button_close.png",
        "act_row_bg.png": SCRATCH_UI / "fuli" / "bg_xinxidi01.png",
    }
    for dst_name, src_path in copies.items():
        if not src_path.is_file():
            raise FileNotFoundError(f"Missing authentic UI sprite: {src_path}")
        shutil.copy2(src_path, DST_ACT_UI / dst_name)
    print(f"[1/2] Exported {len(copies)} authentic Activities UI sprites -> {DST_ACT_UI}")


def build_activities_database():
    # 1. Load existing Unity bag_database.json for exact item name/quality/iconKey lookup
    bag_db = json.loads((DST_GAMEDATA / "bag_database.json").read_text(encoding="utf-8"))
    item_by_id = {}
    for it in bag_db.get("items", []):
        item_by_id[int(it["id"])] = {
            "name": it.get("name", ""),
            "quality": int(it.get("quality", 3)),
            "iconKey": it.get("iconKey", ""),
        }

    # 2. Load stats_data.js for exact Pokémon names (used by Collecting Fun id=38)
    stats_raw = (SRC_DIR / "Giai_Ma_Chi_So" / "stats_data.js").read_text(encoding="utf-8")
    stats_data = json.loads(stats_raw[len("window.STATS_DATA = ") : -1])
    pet_name_by_id = {int(p["id"]): p["name"] for p in stats_data.get("pets", [])}

    # 3. Load character_extra_database.json for Title names (used by Supreme VIP Title id=30)
    char_extra = json.loads((DST_GAMEDATA / "character_extra_database.json").read_text(encoding="utf-8"))
    title_by_id = {int(t["id"]): t for t in char_extra.get("titles", [])}

    # 4. Parse HT_OA_CONFIG_List & HT_OA_REWARD_CONFIG_List from 2665312836.upk
    names, _, exports = parse_upk_exports(UPK_PATH)
    data = [e for e in exports if len(e["data"]) > 50_000_000][0]["data"]
    tables = scan_top_tables(data, names)

    oa_cfg = load_table(data, names, tables, "HT_OA_CONFIG_List")
    oa_rew = load_table(data, names, tables, "HT_OA_REWARD_CONFIG_List")

    cfg_by_id = {int(r["Id"]): r for r in oa_cfg if r.get("Id") is not None}
    rew_by_eid = defaultdict(list)
    for r in oa_rew:
        eid = r.get("EventsID_A")
        if eid is not None:
            rew_by_eid[int(eid)].append(r)

    def resolve_reward(rtype, rid, rnum):
        rtype = int(rtype or 0)
        rid = int(rid or 0)
        rnum = int(rnum or 0)
        if rnum <= 0:
            return None
        # Currency type == 2
        if rtype == 2:
            if rid == 1:
                return {"rewardType": 2, "rewardId": 1, "name": "Diamonds", "num": rnum, "quality": 4, "iconKey": "icon_zuanshi"}
            if rid == 2:
                return {"rewardType": 2, "rewardId": 2, "name": "Gold", "num": rnum, "quality": 3, "iconKey": "icon_jinbi"}
            if rid == 6:
                return {"rewardType": 2, "rewardId": 6, "name": "VIT", "num": rnum, "quality": 2, "iconKey": "icon_xin"}
            return {"rewardType": 2, "rewardId": rid, "name": f"Currency #{rid}", "num": rnum, "quality": 3, "iconKey": "icon_zuanshi"}
        # Title type == 4
        if rtype == 4:
            t = title_by_id.get(rid)
            return {
                "rewardType": 4,
                "rewardId": rid,
                "name": t["name"] if t else f"Title #{rid}",
                "num": rnum,
                "quality": 5,
                "iconKey": t["bannerKey"] if t and t.get("bannerKey") else "icon_chenghao",
            }
        # Item type == 0 (or fallback)
        info = item_by_id.get(rid)
        if info:
            return {
                "rewardType": rtype,
                "rewardId": rid,
                "name": info["name"],
                "num": rnum,
                "quality": info["quality"],
                "iconKey": info["iconKey"],
            }
        return {
            "rewardType": rtype,
            "rewardId": rid,
            "name": f"Item #{rid}",
            "num": rnum,
            "quality": 3,
            "iconKey": "icon_dalibao",
        }

    def format_task_title(act_id, otype, r):
        c1 = int(r.get("Condition1_A") or 0)
        c2 = int(r.get("Condition2_A") or 0)
        desc_a = clean_ue3_plain(r.get("Desc_A", ""))
        if otype == "ECharge":
            return f"Totally top up {c1} Diamonds", max(1, c1)
        if otype == "TTLJchongzhi":
            return f"Daily top up {c1} Diamonds", max(1, c1)
        if otype == "EConsumption":
            return f"Totally consume {c1} Diamonds", max(1, c1)
        if otype == "ELevels":
            return f"Reach Lv.{c1}", max(1, c1)
        if otype == "EVipmianfei":
            return f"VIP {c1} Daily Free Gift", max(0, c1)
        if otype == "EVIPPackage":
            return f"VIP {c1} Exclusive Value Set", max(0, c1)
        if otype == "EGrowthFund":
            return f"Total {c1} players bought Growth Fund", max(1, c1)
        if otype == "Epikaqiu":
            h1, m1 = c1 // 100, c1 % 100
            h2, m2 = c2 // 100, c2 % 100
            return f"VIT Feast ({h1:02d}:{m1:02d} - {h2:02d}:{m2:02d})", 1
        if otype == "Eshouji":
            pname = pet_name_by_id.get(c1, desc_a or f"Monster #{c1}")
            return f"Get {pname}", 1
        if otype == "ELotteryRMB":
            return f"Adv-Capsule Draw x{c1}", max(1, c1)
        if otype == "EWelfareCard":
            return "Monthly Card Daily Diamonds" if c1 == 1 else "Supreme Card Daily Diamonds", 1
        if otype == "ETop":
            return "Supreme VIP Title", 1
        return desc_a or f"Milestone {c1}", max(1, c1)

    activities_out = []
    for aid in ORDERED_ACTIVITY_IDS:
        cfg = cfg_by_id.get(aid)
        if not cfg:
            continue
        otype = str(cfg.get("OATargetType", ""))
        name = clean_ue3_plain(cfg.get("Activitywords", ""))
        desc = clean_ue3_plain(cfg.get("Description", ""))
        span_min = int(cfg.get("Span") or 0)
        is_permanent = span_min <= 0

        raw_rows = sorted(rew_by_eid.get(aid, []), key=lambda x: int(x.get("Id") or 0))
        tasks_out = []
        for r in raw_rows:
            rewards = []
            for slot in range(1, 7):
                rw = resolve_reward(
                    r.get(f"Reward{slot}Type_A"),
                    r.get(f"Reward{slot}ID_A"),
                    r.get(f"Reward{slot}Number_A"),
                )
                if rw:
                    rewards.append(rw)
            if not rewards:
                continue
            title, target_val = format_task_title(aid, otype, r)
            tasks_out.append({
                "taskId": int(r.get("Id") or 0),
                "title": title,
                "cond1": int(r.get("Condition1_A") or 0),
                "cond2": int(r.get("Condition2_A") or 0),
                "target": target_val,
                "rewards": rewards,
            })

        activities_out.append({
            "id": aid,
            "type": otype,
            "name": name,
            "desc": desc,
            "isPermanent": is_permanent,
            "spanMinutes": max(0, span_min),
            "tasks": tasks_out,
        })

    out_obj = {"activities": activities_out}
    DST_ACT_JSON.write_text(json.dumps(out_obj, ensure_ascii=False, indent=2), encoding="utf-8")
    total_tasks = sum(len(a["tasks"]) for a in activities_out)
    print(f"[2/2] Exported {len(activities_out)} authentic Exciting Activities ({total_tasks} tasks) -> {DST_ACT_JSON}")
    for a in activities_out:
        sample_t = a["tasks"][0]["title"] if a["tasks"] else "-"
        print(f"  [{a['id']:3d}] {a['name']:24s} ({a['type']:14s}) | perm={a['isPermanent']} | tasks={len(a['tasks']):2d} | e.g. {sample_t}")


if __name__ == "__main__":
    export_ui_sprites()
    build_activities_database()
