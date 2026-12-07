import json
from pathlib import Path

dolls = json.load(open(r"C:\Users\Admin\Downloads\Pokedaichien\doll_viewer_data.json"))
print(f"Loaded {len(dolls)} dolls.")

# Existing avatar mappings from profile_ui_resolved
resolved = json.load(open(r"D:\SourcesPokeMaster\Tools\MapExportData\profile_ui_resolved.json"))
d_map = {d["headStem"].lower(): d["spriteKey"] for d in resolved["dolls"]}
mesh_to_avatar = {
    "HT_WO_ShuiYueYu": "doll_avatar_11001",
    "HT_WO_HuoZhiJi": "doll_avatar_11002",
    "HT_WO_PiPiJing": "doll_avatar_13001",
    "HT_WO_ChengLong": "doll_avatar_13002",
    "HT_WO_PenHuoLong": "doll_avatar_13003",
    "HT_WO_HaLiLi": "doll_avatar_13004",
    "HT_WO_KaBiShou": "doll_avatar_14001",
    "HT_WO_KaBiShou_SG": "doll_avatar_14002",
    "HT_WO_PenHuoLongX": "doll_avatar_14007",
    "HT_WO_PenHuoLongX_SG": "doll_avatar_14010",
    "HT_WO_PiKaQiu": "doll_avatar_14005",
    "HT_WO_PiKaQiu_SG": "doll_avatar_14006",
    "HT_WO_DiAnXi": "doll_avatar_15001",
    "HT_WO_DiAnXi01": "doll_avatar_15002",
    "HT_WO_DiAnXi_SG": "doll_avatar_15003",
    "HT_WO_FengWang": "doll_avatar_15004",
    "HT_WO_ShanGuangFengWang": "doll_avatar_15005",
    "HT_WO_GuLaDuo": "doll_avatar_15006",
    "HT_WO_GuLaDuo_SG": "doll_avatar_15007",
    "HT_WO_PaLuQiYa": "doll_avatar_14008",
    "HT_WO_PaLuQiYa_SG": "doll_avatar_14009",
    "HT_WO_XueLaBi": "doll_avatar_14003",
    "HT_WO_XueLaBi_SG": "doll_avatar_14004",
    "HT_WO_HuangJinLiYuWang": "doll_avatar_14011",
    "HT_WO_MiaoMiao": "doll_avatar_11002",
}

lines = []
for d in dolls:
    name = d["name_en"]
    mesh = d["mesh"]
    cat = d["cat_label"]
    rarity = "Epic" if ("Shiny" in name or "Mega" in name or "Thần Thú" in cat or "Huyền Thoại" in cat or "Flash" in name) else ("Rare" if ("Rare" in name or "Snorlax" in name or "Lapras" in name or "Charizard" in name or "Clefairy" in name) else "Normal")
    icon = mesh_to_avatar.get(mesh, "doll_avatar_14005")
    bonus = "HP +5% , ATK +3% , DEF +3%" if rarity == "Epic" else ("HP +1000 , P.DEF +200" if rarity == "Rare" else "SP.ATK +200 , SP.DEF +100")
    lines.append(f'            new DollEntry {{ name = "{name}", modelId = "{mesh}", iconKey = "{icon}", rarity = "{rarity}", bonusLine = "{bonus}", shardsHave = 0, shardsNeed = 200 }},')

out_txt = "\n".join(lines)
Path(r"D:\SourcesPokeMaster\Tools\dolls_code.txt").write_text(out_txt, encoding="utf-8")
print(f"Generated {len(lines)} dolls code -> dolls_code.txt")
