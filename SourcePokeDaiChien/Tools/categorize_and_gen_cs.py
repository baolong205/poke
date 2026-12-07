import json

entries = json.load(open("D:/SourcesPokeMaster/Tools/resolved_costumes_for_ui.json", encoding="utf-8"))

GYM_LEADERS = {
    "HT_ZJ_AJu", "HT_NPC_XiTeLong", "HT_NPC_XiaoXia", "HT_ZJ_NaZi", "HT_ZJ_LiJia",
    "HT_ZJ_YaSha", "HT_ZJ_QianLi", "HT_ZJ_ZiLuoLan", "HT_NPC_ZiLuoLan", "HT_ZJ_GeJiHua",
    "HT_NPC_MaLiPo", "HT_NPC_Feng", "HT_NPC_GangXiGuanZhang", "HT_ZJ_ShuiLian", "HT_ZJ_MoLi",
    "HT_ZJ_XiaoQu", "HT_NPC_XiaoQu"
}

DEFAULT_SUITS = {
    "HT_ZJ_ZhuJueNan", "HT_ZJ_ZhuJueNv", "HT_ZJ_ZhuJueNan02", "HT_ZJ_ZhuJueNv02",
    "HT_ZJ_ShaoNian", "HT_ZJ_ShaoNv", "HT_ZJ_ZhengTai", "HT_ZJ_LuoLi",
    "HT_ZJ_XiaoZhi", "HT_NPC_XiaoMao"
}

MASTER_SUITS = {
    "HT_ZJ_ZhuLan", "HT_ZJ_ZhuLanSDZ", "HT_NPC_DaWu", "HT_ZJ_LongKui", "HT_NPC_KaLuNai",
    "HT_ZJ_BanMuLaoDa", "HT_ZhenYing_BanMu_SK", "HT_ZhenYing_ChiHong_SK", "HT_ZJ_ChuanQiChiHong",
    "HT_NPC_ChiRi", "HT_NPC_ChiYanSong", "HT_NPC_ShuiJianDuiShouLing", "HT_ZJ_FoLaDaLi",
    "HT_NPC_AKeLuoMa", "HT_ZJ_LuShaMiNai", "HT_ZJ_MiKeLi", "HT_NPC_KeNa", "HT_NPC_BaoDaBoss"
}

EVENT_SUITS = {
    "HT_ZJ_Serena", "HT_ZJ_XiaoCiLang", "HT_ZJ_WuZang", "HT_ZJ_LiLiAi",
    "HT_ZJ_YouShuHuaLiDaSai", "HT_ZJ_XiaoYaoHuaLiDaSai", "HT_NPC_GouHuo",
    "HT_NPC_ShuiQuan", "HT_NPC_XiJiaNa", "HT_ZJ_GeLaJiOu"
}

for e in entries:
    m = e["modelId"]
    c = e["category"]
    
    if m.startswith("DM_ZJ_") or "ChuYin" in m or "Histoire" in m:
        e["category"] = "Special Suits"
    elif m in DEFAULT_SUITS or "zhujue" in m.lower() or "shaonian" in m.lower() or "shaonv" in m.lower():
        e["category"] = "Default Suit"
    elif m in GYM_LEADERS or "guanzhang" in m.lower() or "daoguan" in m.lower():
        e["category"] = "Gym Leader Suit"
    elif m in MASTER_SUITS or "tianwang" in m.lower() or "boss" in m.lower() or "banmu" in m.lower():
        e["category"] = "Master Suit"
    elif m in EVENT_SUITS or "hualidasai" in m.lower() or "shengdan" in m.lower() or "泳" in e["desc"] or "swim" in e["desc"].lower():
        e["category"] = "Event Suits"
    elif c == "Special Suits" and not m.startswith("DM_"):
        e["category"] = "Ordinary Suit"

# Stats count
counts = {}
for e in entries:
    counts[e["category"]] = counts.get(e["category"], 0) + 1
print("Final 6 categories count:", counts)

# Generate C# array code
lines = []
for e in entries:
    name_esc = e["name"].replace('"', '\\"')
    desc_esc = e["desc"].replace('"', '\\"').replace('\n', '\\n')
    stat_esc = e["statSummary"].replace('"', '\\"')
    unlocked_str = "true" if e["unlocked"] else "false"
    lines.append(
        f'            new CostumeEntry {{ name = "{name_esc}", modelId = "{e["modelId"]}", iconKey = "{e["iconKey"]}", category = "{e["category"]}", description = "{desc_esc}", statSummary = "{stat_esc}", shardsHave = 0, shardsNeed = 200, unlocked = {unlocked_str} }},'
    )

with open("D:/SourcesPokeMaster/Tools/costumes_csharp_array.txt", "w", encoding="utf-8") as f:
    f.write("\n".join(lines))

print("Saved costumes_csharp_array.txt!")
