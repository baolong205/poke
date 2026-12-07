import json, sys
from pathlib import Path

d = json.load(open("D:/SourcesPokeMaster/Tools/MapExportData/mounts_raw_config.json", encoding="utf-8"))
print(f"=== ALL {len(d['mounts_config'])} rows in HT_MOUNT_CONFIG_List ===")
for r in d["mounts_config"]:
    print(f"{r.get('Id')} | {r.get('Name'):<22} | Q={r.get('Quality')} | Spd={r.get('RunSpeed')} | Rel={r.get('RelateMountID')} | Pawn={r.get('VehiclePawn')} | Icon={r.get('Icon')} (hash={r.get('icon_hash')}, exists={r.get('icon_exists')})")
    print(f"   HP={r.get('HP')} ATK={r.get('Attack')} DEF={r.get('Defend')} SpATK={r.get('TeAttack')} SpDEF={r.get('TeDefend')} SPD={r.get('Speed')} ZhanLi={r.get('ZhanLi')} Src={r.get('SourceDesc_clean')}")
    print(f"   Desc={r.get('SkinDesc_clean')}")

print(f"\n=== ALL {len(d['equips_config'])} rows in HT_ZUOQI_EQUIP_CONFIG_List ===")
for eq in d["equips_config"]:
    print(f"Id={eq.get('Id')} | Belong={eq.get('BelongRideID_A')} | Rank={eq.get('RideUnlockRank_A')} | Q={eq.get('EquipmentQuality_A')} | Name={eq.get('EquipmentName_A')} | Model={eq.get('EquipmentModel_A')} | Icon={eq.get('HeadXICON_A')}")
