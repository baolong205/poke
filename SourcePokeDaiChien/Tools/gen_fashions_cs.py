import json
from pathlib import Path

fashions = json.load(open(r"C:\Users\Admin\Downloads\Pokedaichien\fashion_data.json"))
print(f"Loaded {len(fashions)} fashions.")

resolved = json.load(open(r"D:\SourcesPokeMaster\Tools\MapExportData\profile_ui_resolved.json"))
f_map = {f["headStem"].lower(): f["spriteKey"] for f in resolved["fashions"]}

# Manual / priority mesh to avatar mappings
special_icons = {
    "HT_ZJ_ZhuLan": "fashion_avatar_2019",
    "HT_ZJ_Serena": "fashion_avatar_2021",
    "HT_ZJ_XiaoCiLang": "fashion_avatar_1022",
    "HT_ZJ_WuZang": "fashion_avatar_2031",
    "HT_ZJ_LongKui": "fashion_avatar_1023",
    "HT_ZJ_LiLiAi": "fashion_avatar_2022",
    "HT_ZJ_ChuanQiChiHong": "fashion_avatar_101001",
    "HT_ZJ_BanMuLaoDa": "fashion_avatar_101002",
    "HT_ZJ_YouShuHuaLiDaSai": "fashion_avatar_1026",
    "HT_ZJ_XiaoYaoHuaLiDaSai": "fashion_avatar_2035",
    "HT_ZJ_QianLi": "fashion_avatar_1027",
    "HT_ZJ_YaSha": "fashion_avatar_2036",
    "HT_ZJ_ZhuLanSDZ": "fashion_avatar_2037",
    "HT_ZJ_ShuiLian": "fashion_avatar_2038",
    "HT_ZJ_FoLaDaLi": "fashion_avatar_1028",
    "HT_ZJ_MoLi": "fashion_avatar_2039",
    "HT_ZJ_MiKeLi": "fashion_avatar_1029",
    "HT_ZJ_LuShaMiNai": "fashion_avatar_2040",
    "HT_ZJ_LiJia": "fashion_avatar_2041",
    "HT_ZJ_NaZi": "fashion_avatar_2042",
    "HT_NPC_XiaoMao": "fashion_avatar_1014",
    "HT_NPC_DaWu": "fashion_avatar_1009",
    "HT_NPC_KaLuNai": "fashion_avatar_2030",
    "HT_NPC_XiJiaNa": "fashion_avatar_2025",
    "HT_NPC_XiTeLong": "fashion_avatar_1007",
    "HT_NPC_XiaoXia": "fashion_avatar_2019",
}

lines = []
for f in fashions:
    name = f["name_en"].replace('"', '\\"')
    mesh = f["mesh"]
    tier = f["tier"]
    icon = special_icons.get(mesh)
    if not icon:
        # Check resolved mapping
        stem = mesh.lower()
        if stem in f_map:
            icon = f_map[stem]
        elif stem.replace("ht_zj_", "ht_sz_") in f_map:
            icon = f_map[stem.replace("ht_zj_", "ht_sz_")]
        elif stem.replace("ht_npc_", "ht_sz_") in f_map:
            icon = f_map[stem.replace("ht_npc_", "ht_sz_")]
        else:
            icon = "fashion_avatar_2019" # default fallback
    desc = f"Exclusive {tier} Costume.\\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>"
    summary = f"{tier} Costume Stat Bonus"
    lines.append(f'            new CostumeEntry {{ name = "{name}", modelId = "{mesh}", iconKey = "{icon}", description = "{desc}", statSummary = "{summary}", shardsHave = 0, shardsNeed = 200 }},')

Path(r"D:\SourcesPokeMaster\Tools\fashions_code.txt").write_text("\n".join(lines), encoding="utf-8")
print(f"Generated {len(lines)} fashions code -> fashions_code.txt")
