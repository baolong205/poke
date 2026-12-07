import json

with open('Tools/MapExportData/fashion_raw_172.json', encoding='utf-8') as f:
    items = json.load(f)

special_meshes = {
    'DM_ZJ_DaYuanYangQiu', 'DM_ZJ_K', 'DM_ZJ_KongTai', 'DM_ZJ_LongSi', 'DM_ZJ_LuChe',
    'DM_ZJ_TuoRen', 'DM_ZJ_XiangYu_Nan', 'DM_ZJ_XiaoYe', 'DM_ZJ_You',
    'HT_NPC_ChuYin', 'HT_NPC_GuanJiaShuShu', 'HT_NPC_Histoire', 'HT_NPC_LaMu',
    'HT_NPC_LeiMu', 'HT_NPC_LiLiYa', 'HT_NPC_LuoTianYi', 'HT_NPC_PangHu', 'HT_NPC_YuanBanLin'
}

gym_leader_meshes = {
    'HT_NPC_GangXiGuanZhang', 'HT_NPC_HuoXiDaoZhang', 'HT_NPC_MaXiu', 'HT_NPC_QianLi',
    'HT_NPC_XiTeLong', 'HT_NPC_XiaoXia', 'HT_NPC_YaSha', 'HT_NPC_ZiLuoLan',
    'HT_ZJ_AJu', 'HT_ZJ_GeJiHua', 'HT_ZJ_LiJia', 'HT_ZJ_LunHuaShaoNv', 'HT_ZJ_MaXiu',
    'HT_ZJ_NaZi', 'HT_ZJ_QianLi', 'HT_ZJ_XiTeLong', 'HT_ZJ_XiaoJuEr', 'HT_ZJ_XiaoXia',
    'HT_ZJ_YaSha', 'HT_ZJ_ZiLuoLan', 'HT_NPC_Feng', 'HT_ZJ_Feng'
}

default_meshes = {
    'HT_ZJ_ZhuJueNan', 'HT_ZJ_ZhuJueNan02', 'HT_ZJ_ZhuJueNv', 'HT_ZJ_ZhuJueNv02',
    'HT_ZJ_Nan', 'HT_ZJ_ZhengTai', 'HT_ZJ_LuoLi', 'HT_ZJ_ShaoNian', 'HT_ZJ_ShaoNv',
    'HT_ZJ_XiaoQu', 'HT_ZJ_XiaoQuBaiChenShan', 'HT_ZJ_XiaoQuCaoYiBu', 'HT_ZJ_XiaoQuHuoJianDui',
    'HT_ZJ_XiaoQuHuoJianDuiBai', 'HT_ZJ_XiaoQuJingCha', 'HT_ZJ_XiaoQuMiCai', 'HT_ZJ_XiaoQuShuiShou',
    'HT_ZJ_XiaoQuXiFu',
    'HT_ZJ_BuMei', 'HT_ZJ_BuMeiBaiChenShan', 'HT_ZJ_BuMeiCaoYiBu', 'HT_ZJ_BuMeiHuoJianDui',
    'HT_ZJ_BuMeiHuoJianDuiBai', 'HT_ZJ_BuMeiJingCha', 'HT_ZJ_BuMeiMiCai', 'HT_ZJ_BuMeiShuiShou',
    'HT_ZJ_BuMeiXiFu', 'HT_ZJ_BuMeiYiBu', 'HT_ZJ_BuMeiYiBu02'
}

event_meshes = {
    'HT_ZJ_ZhuLan', 'HT_ZJ_ZhuLanSDZ', 'HT_ZJ_Serena', 'HT_ZJ_XiaoCiLang', 'HT_NPC_XiaoCiLang',
    'HT_ZJ_WuZang', 'HT_NPC_WuZang', 'HT_ZJ_LongKui', 'HT_ZJ_ChuanQiChiHong', 'HT_ZJ_BanMuLaoDa',
    'HT_ZhenYing_BanMu_SK', 'HT_ZhenYing_ChiHong_SK', 'HT_ZJ_XiaoYao', 'HT_ZJ_XiaoYaoHuaLiDaSai',
    'HT_ZJ_YouShuHuaLiDaSai', 'HT_ZJ_DaWu', 'HT_NPC_DaWu', 'HT_ZJ_HuoXing', 'HT_NPC_HuoXing',
    'HT_ZJ_ShuiLian', 'HT_ZJ_LuShaMiNai', 'HT_ZJ_BiLan', 'HT_ZJ_MaAo_YongZhuang',
    'HT_ZJ_AiLiSi_YongZhuang', 'HT_NPC_XiaoXia_YZ', 'HT_ZJ_MoLiXinChun', 'HT_ZJ_XinNianShiZhuangNv'
}

master_meshes = {
    'HT_NPC_AKeLuoMa', 'HT_NPC_ChiRi', 'HT_NPC_ChiYanSong', 'HT_NPC_KaLuNai', 'HT_NPC_KuiQiSi',
    'HT_NPC_LiLiAi', 'HT_NPC_MaRuiYin', 'HT_NPC_ShuiWuTong', 'HT_NPC_XiaoMao',
    'HT_ZJ_AKeLuoMa', 'HT_ZJ_ASaiLuoLa', 'HT_ZJ_AiLan', 'HT_ZJ_GuZhaMa', 'HT_ZJ_KaXiLi',
    'HT_ZJ_LiLiAi', 'HT_ZJ_LuLiNa', 'HT_ZJ_MaRuiYin', 'HT_ZJ_MiKeLi', 'HT_ZJ_MoLi',
    'HT_ZJ_N', 'HT_ZJ_ShuiWuTong', 'HT_ZJ_TianWangYuanZhi', 'HT_ZJ_XiaoMao', 'HT_ZJ_ZhiMi',
    'HT_ZJ_XiaoSheng', 'HT_ZJ_XiaoShengFangKeMeng', 'HT_ZJ_XiaoSheng_DuiZhanTa',
    'HT_ZJ_XiaoYou', 'HT_ZJ_XiaoYouFangKeMeng', 'HT_ZJ_XiaoYou_DuiZhanTa',
    'HT_ZJ_XiaoQuYiBu', 'HT_ZJ_XiaoQuYiBu02', 'HT_ZJ_FoLaDaLi'
}

lines = []
for item in items:
    mesh = item['mesh']
    name = item['name_en'].replace('"', '\\"')
    vn = item['name_vn'].replace('"', '\\"')
    
    if mesh in special_meshes:
        cat = 'Special Suits'
    elif mesh in default_meshes:
        cat = 'Default Suit'
    elif mesh in gym_leader_meshes:
        cat = 'Gym Leader Suit'
    elif mesh in event_meshes:
        cat = 'Event Suits'
    elif mesh in master_meshes or item['tier'] == 'Master':
        cat = 'Master Suit'
    else:
        cat = 'Ordinary Suit'
    
    desc = f'Authentic {cat} - {vn}.\\n<color=#4CE6FF>Max HP, ATK & DEF +5%</color>'
    icon = f'fashion_preview_{mesh}'
    unlocked = 'true' if mesh in ('HT_ZJ_ZhuJueNan', 'HT_ZJ_ZhuJueNan02') else 'false'
    
    line = f'            new CostumeEntry {{ name = "{name}", modelId = "{mesh}", iconKey = "{icon}", category = "{cat}", description = "{desc}", statSummary = "{cat} Stat Bonus", shardsHave = 0, shardsNeed = 200, unlocked = {unlocked} }},'
    lines.append(line)

print(f'Generated {len(lines)} costume entries.')
with open('Tools/MapExportData/costume_entries_generated.cs', 'w', encoding='utf-8') as f:
    f.write('\n'.join(lines))
