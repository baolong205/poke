# -*- coding: utf-8 -*-
"""
Exports 100% authentic game data tables, UI frame sprites, 76 Title graphic banners,
and packed square icon atlases directly from C:\\Users\\Admin\\Downloads\\Pokedaichien
into D:\\SourcesPokeMaster\\Assets\\Resources\\GameData\\.
"""
import json
import re
import shutil
import time
import zlib
from pathlib import Path
from PIL import Image

SRC_DIR = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
DST_ROOT = Path(r"D:\SourcesPokeMaster")
OUT_DIR = DST_ROOT / "Assets" / "Resources" / "GameData"
OUT_UI_DIR = OUT_DIR / "UI"
OUT_ATLAS_DIR = OUT_DIR / "Atlases"

SALT = "+90f11c74-16bc-4529-b2f0-f60fbb1d335d"


def ue3_hash_stem(tex_ref: str) -> str:
    if not tex_ref:
        return ""
    s = tex_ref.strip()
    if "'" in s:
        s = s.split("'")[1]
    stem = Path(s.replace("\\", "/")).stem.lower()
    crc = zlib.crc32((stem + SALT).encode("ascii", errors="ignore")) & 0xFFFFFFFF
    return f"{crc}.png"


def convert_ue3_rich_text(text: str) -> str:
    if not text:
        return ""
    s = str(text).replace("\r\n", "\n").replace("\r", "\n")
    # Convert <C:RRGGBBAA>...</C> to Unity <color=#RRGGBB>...</color>
    s = re.sub(r"<C:([0-9A-Fa-f]{6})[0-9A-Fa-f]{0,2}>", r"<color=#\1>", s)
    s = re.sub(r"</C>", "</color>", s, flags=re.IGNORECASE)
    return s.strip()


def safe_int(val, default: int = 0) -> int:
    if val is None:
        return default
    if isinstance(val, (int, float)):
        return int(val)
    s = str(val).strip()
    if s.lstrip("-").isdigit():
        return int(s)
    m = re.search(r"(\d+)", s)
    return int(m.group(1)) if m else default


def safe_float(val, default: float = 0.0) -> float:
    try:
        return float(val)
    except Exception:
        return default


def extract_mesh_stem(avatar_str: str) -> str:
    if not avatar_str:
        return ""
    s = str(avatar_str)
    if "'" in s:
        s = s.split("'")[1]
    parts = re.split(r"[./\\]", s)
    for p in reversed(parts):
        if p.startswith(("HT_NPC_", "HT_ZJ_", "NPC_", "HT_M_")):
            if p.startswith("NPC_"):
                return "HT_" + p
            return p
    return parts[-1] if parts else ""


def main():
    t0 = time.time()
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    OUT_UI_DIR.mkdir(parents=True, exist_ok=True)
    OUT_ATLAS_DIR.mkdir(parents=True, exist_ok=True)

    # -------------------------------------------------------------------------
    # 1. Copy authentic original UI frames & title tab buttons
    # -------------------------------------------------------------------------
    ui_sources = [
        SRC_DIR / "Giai_Ma_Ky_Nang" / "khung_skill_goc",
        SRC_DIR / "Giai_Ma_PRO" / "khung_pro",
        SRC_DIR / "Giai_Ma_Sticker_Manh" / "khung_va_mat_na_goc",
    ]
    copied_ui = 0
    for folder in ui_sources:
        if not folder.exists():
            continue
        for png in folder.glob("*.png"):
            dst = OUT_UI_DIR / png.name
            if not dst.exists():
                shutil.copy2(png, dst)
                copied_ui += 1

    title_icon_dir = SRC_DIR / "Giai_Ma_Character_System" / "Title_ChengHao_Icons"
    if title_icon_dir.exists():
        for png in title_icon_dir.glob("button_*.png"):
            dst = OUT_UI_DIR / png.name
            if not dst.exists():
                shutil.copy2(png, dst)
                copied_ui += 1
    print(f"[1/7] Copied {copied_ui} authentic UI frame & button sprites to {OUT_UI_DIR}")

    # Registry for square icons (64x64) and horizontal title banners (248x58)
    icon_paths_by_key = {}
    icon_keys_ordered = []
    banner_paths_by_key = {}
    banner_keys_ordered = []

    def resolve_src_image(rel_or_ref: str) -> Path:
        if not rel_or_ref:
            return None
        clean = str(rel_or_ref).strip().replace("\\", "/")
        cand = SRC_DIR / clean
        if cand.is_file():
            return cand
        # Try png instead of jpg if decrypted_assets/Images/...
        if clean.lower().endswith(".jpg"):
            cand_png = SRC_DIR / (clean[:-4] + ".png")
            if cand_png.is_file():
                return cand_png
            stem = Path(clean).name[:-4] + ".png"
            for sub in (
                "Giai_Ma_Assets/Ky_Nang_Skill",
                "Giai_Ma_Assets/Bieu_Tuong_Tui_Do_Bags",
                "Giai_Ma_Assets/Avatar_Nhan_Vat_Touxiang",
            ):
                c2 = SRC_DIR / sub / stem
                if c2.is_file():
                    return c2
        # Try UE3 CRC hash lookup
        h_png = ue3_hash_stem(clean)
        if h_png:
            for sub in (
                "Giai_Ma_Assets/Avatar_Nhan_Vat_Touxiang",
                "Giai_Ma_Assets/Bieu_Tuong_Tui_Do_Bags",
                "Giai_Ma_Assets/Ky_Nang_Skill",
            ):
                c3 = SRC_DIR / sub / h_png
                if c3.is_file():
                    return c3
        return None

    def reg_icon(rel_or_ref: str) -> str:
        p = resolve_src_image(rel_or_ref)
        if not p:
            return ""
        rel_key = str(p.relative_to(SRC_DIR)).replace("\\", "/")
        if rel_key not in icon_paths_by_key:
            icon_paths_by_key[rel_key] = p
            icon_keys_ordered.append(rel_key)
        return rel_key

    def reg_banner(rel_or_ref: str) -> str:
        p = resolve_src_image(rel_or_ref)
        if not p:
            return ""
        rel_key = "banner:" + p.stem
        if rel_key not in banner_paths_by_key:
            banner_paths_by_key[rel_key] = p
            banner_keys_ordered.append(rel_key)
        return rel_key

    # -------------------------------------------------------------------------
    # 2. Export Character Extra Database (76 Titles, 3 Tech Trees, 22 Tech Nodes, 5 Medals, Master Levels)
    # -------------------------------------------------------------------------
    cs_raw = json.loads((SRC_DIR / "character_system_data.json").read_text(encoding="utf-8"))
    titles_out = []
    for t in cs_raw.get("titles", []):
        bkey = reg_banner(t.get("icon_rel", ""))
        titles_out.append({
            "id": int(t.get("id", 0)),
            "name": str(t.get("name", "")).strip(),
            "desc": convert_ue3_rich_text(t.get("desc", "")),
            "bannerKey": bkey,
            "timeLimit": int(t.get("time_limit", 0) or 0),
            "zhanli": int(t.get("zhanli", 0) or 0),
            "upHp": int(t.get("up_hp", 0) or 0),
            "upAtk": int(t.get("up_atk", 0) or 0),
            "upDef": int(t.get("up_def", 0) or 0),
            "upSpatk": int(t.get("up_spatk", 0) or 0),
            "upSpdef": int(t.get("up_spdef", 0) or 0),
            "upSpd": int(t.get("up_spd", 0) or 0),
            "perHp": float(t.get("per_hp", 0.0) or 0.0),
            "perAtk": float(t.get("per_atk", 0.0) or 0.0),
            "perDef": float(t.get("per_def", 0.0) or 0.0),
            "perSpatk": float(t.get("per_spatk", 0.0) or 0.0),
            "perSpdef": float(t.get("per_spdef", 0.0) or 0.0),
            "perSpd": float(t.get("per_spd", 0.0) or 0.0),
        })

    tech_trees_out = []
    for tt in cs_raw.get("tech_trees", []):
        tech_trees_out.append({
            "id": int(tt.get("id", 0)),
            "name": str(tt.get("name", "")),
            "primaryBranch": int(tt.get("primary_branch", 0) or 0),
            "iconKey": reg_icon(tt.get("icon_rel", "")),
        })

    tech_nodes_out = []
    for tn in cs_raw.get("tech_nodes", []):
        m_upg = tn.get("max_upg") or {}
        tech_nodes_out.append({
            "id": int(tn.get("id", 0)),
            "branch": int(tn.get("branch", 0) or 0),
            "stage": int(tn.get("stage", 1) or 1),
            "name": str(tn.get("name", "")),
            "desc": convert_ue3_rich_text(tn.get("desc", "")),
            "iconKey": reg_icon(tn.get("icon_rel", "")),
            "maxRank": int(tn.get("max_rank", 50) or 50),
            "preId": int(tn.get("pre_id", 0) or 0),
            "preRank": int(tn.get("pre_rank", 0) or 0),
            "maxCost": int(m_upg.get("cost", 10) or 10),
            "propName": str(m_upg.get("p1", "")),
            "maxVal": int(m_upg.get("v1", 0) or 0),
        })

    medals_out = []
    for md_it in cs_raw.get("medals", []):
        medals_out.append({
            "id": int(md_it.get("id", 0)),
            "name": str(md_it.get("name", "")),
            "desc": convert_ue3_rich_text(md_it.get("desc", "")),
            "rarity": int(md_it.get("rarity", 1) or 1),
            "iconKey": reg_icon(md_it.get("icon_rel", "")),
            "shardId": int(md_it.get("shard_id", 0) or 0),
            "attrExt": int(md_it.get("attr_ext", 0) or 0),
            "skillExt": int(md_it.get("skill_ext", 0) or 0),
        })

    master_lv_out = []
    for ml in cs_raw.get("master_levels", [])[:200]:
        master_lv_out.append({
            "id": int(ml.get("id", 0)),
            "exp": int(ml.get("exp", 0) or 0),
            "rewardId": int(ml.get("reward_id", 0) or 0),
            "rewardNum": int(ml.get("reward_num", 0) or 0),
            "hp": int(ml.get("hp", 0) or 0),
            "patk": int(ml.get("patk", 0) or 0),
            "satk": int(ml.get("satk", 0) or 0),
            "pdef": int(ml.get("pdef", 0) or 0),
            "sdef": int(ml.get("sdef", 0) or 0),
            "spd": int(ml.get("spd", 0) or 0),
        })

    (OUT_DIR / "character_extra_database.json").write_text(
        json.dumps({
            "titles": titles_out,
            "techTrees": tech_trees_out,
            "techNodes": tech_nodes_out,
            "medals": medals_out,
            "masterLevels": master_lv_out,
        }, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8",
    )
    print(f"[2/7] Saved character_extra_database.json ({len(titles_out)} Titles, {len(tech_nodes_out)} Tech Nodes, {len(medals_out)} Medals)")

    # -------------------------------------------------------------------------
    # 3. Export Stickers & Shards Database (316 authentic items)
    # -------------------------------------------------------------------------
    ss_raw = json.loads((SRC_DIR / "Giai_Ma_Sticker_Manh/stickers_shards_data.json").read_text(encoding="utf-8"))
    stickers_out = []
    for it in ss_raw.get("items", []):
        ikey = reg_icon(it.get("outputPath") or it.get("sourcePortraitPath") or "")
        stickers_out.append({
            "id": int(it.get("id", 0)),
            "category": str(it.get("category", "")),
            "name": str(it.get("name", "")),
            "shortName": str(it.get("shortName", "")),
            "desc": convert_ue3_rich_text(it.get("desc", "")),
            "quality": int(it.get("quality", 4) or 4),
            "rarity": str(it.get("rarity", "SS")),
            "needShards": int(it.get("needShards", 100) or 100),
            "exchangeRate": int(it.get("exchangeRate", 1) or 1),
            "elements": [str(e) for e in (it.get("elements") or [])],
            "iconKey": ikey,
        })
    (OUT_DIR / "stickers_database.json").write_text(
        json.dumps({"items": stickers_out}, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8",
    )
    print(f"[3/7] Saved stickers_database.json ({len(stickers_out)} Shards & Overlord/Resonant/Dynamax Stickers)")

    # -------------------------------------------------------------------------
    # 4. Export Bag Database (Items + Chest Drop Tables)
    # -------------------------------------------------------------------------
    bag_raw = json.loads((SRC_DIR / "Giai_Ma_Tui_Do/bag_data.json").read_text(encoding="utf-8"))
    bag_items_out = []
    item_name_by_id = {}
    for it in bag_raw.get("items", []):
        raw_id_str = str(it.get("id", ""))
        iid = safe_int(raw_id_str, 0)
        nm = str(it.get("name", "")).strip()
        item_name_by_id[raw_id_str] = nm
        if iid > 0:
            item_name_by_id[str(iid)] = nm
        bag_items_out.append({
            "uid": raw_id_str,
            "id": iid,
            "bagTab": str(it.get("bagTab", "Item")),
            "category": str(it.get("category", "dao_cu")),
            "name": nm,
            "desc": convert_ue3_rich_text(it.get("desc", "")),
            "quality": safe_int(it.get("quality", 1), 1),
            "maxStack": safe_int(it.get("maxStack", 999), 999),
            "usageType": str(it.get("usageType", "")),
            "attr1": safe_int(it.get("attr1", 0), 0),
            "iconKey": reg_icon(it.get("icon", "")),
        })

    drop_groups = bag_raw.get("dropGroups", {})
    chests_out = []
    for cid_str, cobj in (bag_raw.get("chests") or {}).items():
        drops = []
        for grp in cobj.get("groups", []):
            gid = str(grp.get("groupId", ""))
            for dr in drop_groups.get(gid, [])[:8]:
                did = safe_int(dr.get("itemId", 0), 0)
                if did > 0:
                    drops.append({
                        "itemId": did,
                        "name": item_name_by_id.get(str(did), f"Item #{did}"),
                        "count": safe_int(dr.get("count", 1), 1),
                        "weight": safe_int(dr.get("rate", 10), 10),
                    })
        if drops:
            chests_out.append({
                "id": safe_int(cobj.get("id", cid_str), 0),
                "itemCount": safe_int(cobj.get("itemCount", 1), 1),
                "drops": drops[:12],
            })

    (OUT_DIR / "bag_database.json").write_text(
        json.dumps({"items": bag_items_out, "chests": chests_out}, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8",
    )
    print(f"[4/7] Saved bag_database.json ({len(bag_items_out)} Items, {len(chests_out)} Chest Drop Pools)")

    # -------------------------------------------------------------------------
    # 5. Export Skills, Esoteric Skills (Mizhuan), PRO System, Natures & Carry Props
    # -------------------------------------------------------------------------
    sk_raw = json.loads((SRC_DIR / "Giai_Ma_Ky_Nang/skills_mizhuan_data.json").read_text(encoding="utf-8"))
    pr_raw = json.loads((SRC_DIR / "Giai_Ma_PRO/pro_system_data.json").read_text(encoding="utf-8"))
    st_txt = (SRC_DIR / "Giai_Ma_Chi_So/stats_data.js").read_text(encoding="utf-8", errors="ignore")
    st_raw = json.loads(st_txt[st_txt.find("{"):].rstrip().rstrip(";"))

    skills_dict = sk_raw.get("skills", {})
    mizhuan_out = []
    for mz in sk_raw.get("mizhuan", []):
        sk_id = str(mz.get("skillId", ""))
        sk_info = skills_dict.get(sk_id, {})
        ikey = reg_icon(mz.get("iconPath") or sk_info.get("iconPath") or "")
        mizhuan_out.append({
            "id": int(mz.get("id", 0)),
            "name": str(mz.get("name", "")),
            "desc": convert_ue3_rich_text(mz.get("desc") or sk_info.get("desc") or ""),
            "quality": int(mz.get("quality", 1) or 1),
            "romaLabel": str(mz.get("romaLabel", "")),
            "tierGroup": str(mz.get("tierGroup", "")),
            "skillId": int(mz.get("skillId", 0) or 0),
            "iconKey": ikey,
        })

    pro_families_out = []
    for rf in pr_raw.get("regularFamilies", []):
        tiers = []
        for tr in rf.get("tiers", []):
            tiers.append({
                "rank": int(tr.get("rank", 1) or 1),
                "texingId": int(tr.get("texingId", 0) or 0),
                "name": str(tr.get("name", "")),
                "desc": convert_ue3_rich_text(tr.get("desc", "")),
                "quality": int(tr.get("quality", 1) or 1),
                "zhanLiExt": float(tr.get("zhanLiExt", 0.0) or 0.0),
            })
        pro_families_out.append({
            "id": int(rf.get("parentId", 0)),
            "isDream": False,
            "name": str(rf.get("name", "")),
            "note": str(rf.get("note", "")),
            "rangeLabel": str(rf.get("rangeLabel", "")),
            "iconKey": reg_icon(rf.get("iconPath", "")),
            "tiers": tiers,
        })

    for dg in pr_raw.get("dreamGroups", []):
        tiers = []
        for tr in dg.get("ranks", []):
            tiers.append({
                "rank": int(tr.get("rank", 1) or 1),
                "texingId": int(tr.get("texingId", 0) or 0),
                "name": str(tr.get("name", "")),
                "desc": convert_ue3_rich_text(tr.get("desc", "")),
                "quality": 5,
                "zhanLiExt": float(tr.get("zhanLiExt", 0.0) or 0.0),
            })
        pro_families_out.append({
            "id": int(dg.get("dreamId", 0)),
            "isDream": True,
            "name": str(dg.get("name", "")),
            "note": f"Dream Ability ({dg.get('petCount', 0)} Pokémon)",
            "rangeLabel": "I - X",
            "iconKey": reg_icon(dg.get("iconPath", "")),
            "tiers": tiers,
        })

    natures_out = []
    for nt in st_raw.get("natures", []):
        natures_out.append({
            "id": int(nt.get("id", 0)),
            "name": str(nt.get("name", "")),
            "atk": float(nt.get("atk", 1.0) or 1.0),
            "def": float(nt.get("def", 1.0) or 1.0),
            "spatk": float(nt.get("spatk", 1.0) or 1.0),
            "spdef": float(nt.get("spdef", 1.0) or 1.0),
            "spd": float(nt.get("spd", 1.0) or 1.0),
        })

    equips_out = []
    for eq in st_raw.get("equip", []):
        equips_out.append({
            "id": str(eq.get("id", "")),
            "rawId": int(eq.get("rawId", 0) or 0),
            "cat": str(eq.get("cat", "")),
            "catLabel": str(eq.get("catLabel", "")),
            "sub": str(eq.get("sub", "")),
            "name": str(eq.get("name", "")),
            "quality": int(eq.get("quality", 1) or 1),
            "reqLv": int(eq.get("reqLv", 1) or 1),
            "desc": convert_ue3_rich_text(eq.get("desc", "")),
            "iconKey": reg_icon(eq.get("icon", "")),
        })

    pet_skills_out = []
    for pt in sk_raw.get("pets", []):
        moves = []
        for sl in pt.get("skillSlots", []):
            sid = str(sl.get("skillId", ""))
            sinfo = skills_dict.get(sid)
            if not sinfo:
                continue
            moves.append({
                "slot": int(sl.get("slot", 1) or 1),
                "skillId": int(sinfo.get("id", 0)),
                "name": str(sinfo.get("name", "")),
                "element": str(sinfo.get("element", "ENone")),
                "skillType": str(sinfo.get("skillType", "")),
                "power": int(sinfo.get("power", 0) or 0),
                "unlockAffinity": int(sl.get("unlockAfinity", 0) or 0),
                "desc": convert_ue3_rich_text(sinfo.get("desc", "")),
                "iconKey": reg_icon(sinfo.get("iconPath", "")),
            })
        pet_skills_out.append({
            "petId": int(pt.get("id", 0)),
            "name": str(pt.get("name", "")),
            "rarity": str(pt.get("rarity", "")),
            "esSkillCount": int(pt.get("esSkillCount", 8) or 8),
            "iconKey": reg_icon(pt.get("headIconPath", "")),
            "moves": moves,
        })

    (OUT_DIR / "skills_pro_database.json").write_text(
        json.dumps({
            "mizhuan": mizhuan_out,
            "proFamilies": pro_families_out,
            "natures": natures_out,
            "equips": equips_out,
            "petSkills": pet_skills_out,
        }, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8",
    )
    print(f"[5/7] Saved skills_pro_database.json ({len(mizhuan_out)} Mizhuan, {len(pro_families_out)} PRO Families, {len(natures_out)} Natures, {len(equips_out)} Equips, {len(pet_skills_out)} Pet Movesets)")

    # -------------------------------------------------------------------------
    # 6. Export Story, 557 Quests, Achievements & 43 City NPCs Database
    # -------------------------------------------------------------------------
    sq_raw = json.loads((SRC_DIR / "Giai_Ma_Cot_Truyen/story_quests_data.json").read_text(encoding="utf-8"))
    q557_raw = json.loads((SRC_DIR / "Giai_Ma_Cot_Truyen/quests_557_main_branch.json").read_text(encoding="utf-8"))

    chapters_out = []
    for ch in sq_raw.get("chapters", []):
        dc = ch.get("diffCounts") or {}
        sr = (ch.get("starRewards") or [{}])[0]
        pet_rw = sr.get("pet") or {}
        chapters_out.append({
            "id": int(ch.get("id", 0)),
            "chapterNum": int(ch.get("chapterNum", 0)),
            "name": str(ch.get("name", "")),
            "zone": str(ch.get("zone", "Hytac")),
            "unlockLevel": int(ch.get("unlockLevel", 1) or 1),
            "totalStages": int(ch.get("totalStages", 0) or 0),
            "normalCount": int(dc.get("Normal", 0) or 0),
            "eliteCount": int(dc.get("Elite", 0) or 0),
            "masterCount": int(dc.get("Master", 0) or 0),
            "rewardRmb": int(sr.get("rmb", 25) or 25),
            "rewardPetName": str(pet_rw.get("name", "")),
        })

    legend_trips_out = []
    for lt in sq_raw.get("legendTrip", []):
        legend_trips_out.append({
            "id": int(lt.get("id", 0)),
            "chapterNum": int(lt.get("chapterNum", 0)),
            "name": str(lt.get("name", "")),
            "desc": convert_ue3_rich_text(lt.get("desc", "")),
        })

    legend_bosses_out = []
    for lb in sq_raw.get("legendBosses", []):
        rws = [f"{r.get('name', 'Item')} x{r.get('count', 1)}" for r in (lb.get("rewards") or [])[:4]]
        legend_bosses_out.append({
            "id": int(lb.get("id", 0)),
            "name": str(lb.get("name", "")),
            "iconKey": reg_icon(lb.get("headIcon", "")),
            "rewardSummary": ", ".join(rws),
        })

    quests_out = []
    for q_group in ("main", "branch", "daily", "loop"):
        for q in q557_raw.get(q_group, []):
            if q.get("isTest"):
                continue
            acc_list = q.get("acceptDialogs") or []
            fin_list = q.get("finishDialogs") or []
            npc_acc = convert_ue3_rich_text(acc_list[0].get("npc", "")) if acc_list else ""
            plr_acc = convert_ue3_rich_text(acc_list[0].get("player", "")) if acc_list else ""
            npc_fin = convert_ue3_rich_text(fin_list[0].get("npc", "")) if fin_list else ""
            rw_items = [f"{ri.get('name', 'Item')} x{ri.get('count', 1)}" for ri in (q.get("items") or [])[:3]]
            quests_out.append({
                "id": int(q.get("id", 0)),
                "questType": str(q.get("questType", "Main")),
                "questName": str(q.get("questName", "")),
                "chapterNum": int(q.get("chapterNum", 0) or 0),
                "requireLevel": int(q.get("requireLevel", 1) or 1),
                "questDesc": convert_ue3_rich_text(q.get("questDesc", "")),
                "goalDesc": convert_ue3_rich_text(q.get("goalDesc", "")),
                "startMapId": int(q.get("startMapId", 0) or 0),
                "startNpcId": int(q.get("startNpcId", 0) or 0),
                "startNpcName": str(q.get("startNpcName", "")),
                "endNpcId": int(q.get("endNpcId", 0) or 0),
                "endNpcName": str(q.get("endNpcName", "")),
                "npcAcceptLine": npc_acc,
                "playerAcceptLine": plr_acc,
                "npcFinishLine": npc_fin,
                "unfinishedLine": convert_ue3_rich_text(q.get("unfinishedDialog", "")),
                "exp": int(q.get("exp", 0) or 0),
                "gold": int(q.get("gold", 0) or 0),
                "rmb": int(q.get("rmb", 0) or 0),
                "rewardSummary": ", ".join(rw_items),
            })

    achievements_out = []
    for ac in sq_raw.get("achievements", []):
        achievements_out.append({
            "id": int(ac.get("id", 0)),
            "type": str(ac.get("type", "")),
            "subClass": str(ac.get("subClass", "")),
            "name": str(ac.get("name", "")),
            "desc": convert_ue3_rich_text(ac.get("desc", "")),
            "progress": str(ac.get("progress", "")),
            "gold": int(ac.get("gold", 0) or 0),
            "rmb": int(ac.get("rmb", 0) or 0),
        })

    npcs_out = []
    for npc in sq_raw.get("npcs", []):
        npcs_out.append({
            "id": int(npc.get("id", 0)),
            "name": str(npc.get("name", "")),
            "defaultDialogue": convert_ue3_rich_text(npc.get("defaultDialogue", "")),
            "city": str(npc.get("city", "")),
            "meshName": extract_mesh_stem(npc.get("avatarId", "")),
            "iconKey": reg_icon(npc.get("preview", "")),
            "questIds": [int(qid) for qid in (npc.get("questIds") or [])[:15]],
        })

    (OUT_DIR / "story_quests_database.json").write_text(
        json.dumps({
            "chapters": chapters_out,
            "legendTrips": legend_trips_out,
            "legendBosses": legend_bosses_out,
            "quests": quests_out,
            "achievements": achievements_out,
            "npcs": npcs_out,
        }, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8",
    )
    print(f"[6/7] Saved story_quests_database.json ({len(chapters_out)} Chapters, {len(legend_trips_out)} Movies, {len(quests_out)} Quests, {len(achievements_out)} Achievements, {len(npcs_out)} NPCs)")

    # -------------------------------------------------------------------------
    # 7. Export Main Menu 37-System Database (menu_data.js)
    # -------------------------------------------------------------------------
    md_txt = (SRC_DIR / "Giai_Ma_Menu/menu_data.js").read_text(encoding="utf-8", errors="ignore")
    md_raw = json.loads(md_txt[md_txt.find("{"):].rstrip().rstrip(";"))

    def map_icon_list(items, icon_field="icon"):
        res = []
        for row in items:
            c = dict(row)
            if icon_field in c:
                c["iconKey"] = reg_icon(c.pop(icon_field))
            if "desc" in c:
                c["desc"] = convert_ue3_rich_text(c["desc"])
            if "content" in c:
                c["content"] = convert_ue3_rich_text(c["content"])
            res.append(c)
        return res

    checkin7_out = []
    for d7 in md_raw.get("checkin7Day", []):
        rws = []
        for rw in d7.get("rewards", []):
            rws.append({
                "name": str(rw.get("name", "")),
                "num": int(rw.get("num", 1) or 1),
                "iconKey": reg_icon(rw.get("icon", "")),
            })
        checkin7_out.append({"day": int(d7.get("day", 1)), "rewards": rws})

    mails_out = []
    for ml in md_raw.get("mails", []):
        atts = []
        for a in (ml.get("att") or []):
            if isinstance(a, dict):
                atts.append(f"{a.get('name', 'Item')} x{a.get('num', 1)}")
        mails_out.append({
            "id": int(ml.get("id", 0)),
            "title": str(ml.get("title", "")),
            "sender": str(ml.get("sender", "System")),
            "content": convert_ue3_rich_text(ml.get("content", "")),
            "attSummary": ", ".join(atts),
        })

    menu_payload = {
        "rankings": md_raw.get("rankings", []),
        "recharges": map_icon_list(md_raw.get("recharges", [])),
        "vips": md_raw.get("vips", []),
        "vipPacks": map_icon_list(md_raw.get("vipPacks", [])),
        "checkinMonth": map_icon_list(md_raw.get("checkinMonth", [])),
        "checkin7Day": checkin7_out,
        "auctions": map_icon_list(md_raw.get("auctions", [])),
        "growthFund": md_raw.get("growthFund", []),
        "wheelPool": map_icon_list(md_raw.get("wheelPool", [])),
        "labaPool": map_icon_list(md_raw.get("labaPool", [])),
        "goldfish": md_raw.get("goldfish", []),
        "lilyai": map_icon_list(md_raw.get("lilyai", [])),
        "flashList": map_icon_list(md_raw.get("flashList", [])),
        "lotteryTypes": map_icon_list(md_raw.get("lotteryTypes", [])),
        "lotteryNormal": map_icon_list(md_raw.get("lotteryNormal", [])),
        "lotteryAdv": map_icon_list(md_raw.get("lotteryAdv", [])),
        "shops": md_raw.get("shops", []),
        "shopGoods": map_icon_list(md_raw.get("shopGoods", [])),
        "mails": mails_out,
        "events": map_icon_list(md_raw.get("events", [])),
        "actions": map_icon_list(md_raw.get("actions", [])),
        "cultivations": md_raw.get("cultivations", []),
        "gymSkills": md_raw.get("gymSkills", []),
        "champAwards": map_icon_list(md_raw.get("champAwards", [])),
        "exchanges": map_icon_list(md_raw.get("exchanges", [])),
    }
    (OUT_DIR / "menu_database.json").write_text(
        json.dumps(menu_payload, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8",
    )

    # -------------------------------------------------------------------------
    # Pack Atlases (Square Icons + Horizontal Title Banners)
    # -------------------------------------------------------------------------
    ATLAS_SZ = 2048
    ICON_SZ = 64
    PAD = 2
    CELL = ICON_SZ + PAD * 2  # 68px -> 30x30 = 900 icons per 2048x2048 sheet
    COLS = ATLAS_SZ // CELL
    PER_SHEET = COLS * COLS

    atlas_entries = []
    num_icon_sheets = max(1, (len(icon_keys_ordered) + PER_SHEET - 1) // PER_SHEET)
    icon_sheets = [Image.new("RGBA", (ATLAS_SZ, ATLAS_SZ), (0, 0, 0, 0)) for _ in range(num_icon_sheets)]

    for idx, ikey in enumerate(icon_keys_ordered):
        s_idx = idx // PER_SHEET
        loc = idx % PER_SHEET
        col = loc % COLS
        row = loc // COLS
        px = col * CELL + PAD
        py_top = row * CELL + PAD
        try:
            im = Image.open(icon_paths_by_key[ikey]).convert("RGBA").resize((ICON_SZ, ICON_SZ), Image.LANCZOS)
            icon_sheets[s_idx].paste(im, (px, py_top))
            unity_y = ATLAS_SZ - py_top - ICON_SZ
            atlas_entries.append({
                "key": ikey,
                "isBanner": False,
                "a": s_idx,
                "x": px,
                "y": unity_y,
                "w": ICON_SZ,
                "h": ICON_SZ,
            })
        except Exception:
            pass

    for s_idx, sh in enumerate(icon_sheets):
        sh.save(OUT_ATLAS_DIR / f"game_icons_{s_idx}.png", "PNG")

    # Pack 76 horizontal Title Banners into title_banners_0.png (cells 256x64 -> 8x32 = 256 slots)
    BCOL_W, BROW_H = 256, 64
    BCOLS = ATLAS_SZ // BCOL_W
    banner_sheet = Image.new("RGBA", (ATLAS_SZ, ATLAS_SZ), (0, 0, 0, 0))
    for idx, bkey in enumerate(banner_keys_ordered):
        col = idx % BCOLS
        row = idx // BCOLS
        cell_x = col * BCOL_W
        cell_y_top = row * BROW_H
        try:
            im = Image.open(banner_paths_by_key[bkey]).convert("RGBA")
            iw, ih = im.size
            max_w, max_h = BCOL_W - 8, BROW_H - 6
            scale = min(max_w / max(1, iw), max_h / max(1, ih))
            nw = max(1, int(round(iw * scale)))
            nh = max(1, int(round(ih * scale)))
            im_rs = im.resize((nw, nh), Image.LANCZOS)
            ox = cell_x + (BCOL_W - nw) // 2
            oy_top = cell_y_top + (BROW_H - nh) // 2
            banner_sheet.paste(im_rs, (ox, oy_top))
            unity_y = ATLAS_SZ - oy_top - nh
            atlas_entries.append({
                "key": bkey,
                "isBanner": True,
                "a": 0,
                "x": ox,
                "y": unity_y,
                "w": nw,
                "h": nh,
            })
        except Exception:
            pass

    banner_sheet.save(OUT_ATLAS_DIR / "title_banners_0.png", "PNG")

    (OUT_ATLAS_DIR / "atlas_manifest.json").write_text(
        json.dumps({
            "iconSheetCount": num_icon_sheets,
            "bannerSheetCount": 1,
            "entries": atlas_entries,
        }, ensure_ascii=False, separators=(",", ":")),
        encoding="utf-8",
    )
    print(f"[7/7] Packed {len(icon_keys_ordered)} unique icons into {num_icon_sheets} sheets + {len(banner_keys_ordered)} Title Banners in {time.time() - t0:.1f}s!")


if __name__ == "__main__":
    main()
