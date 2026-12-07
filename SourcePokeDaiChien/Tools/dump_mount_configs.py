import sys, os, json
from pathlib import Path
sys.path.insert(0, r"C:\Users\Admin\Downloads\Pokedaichien")
from decrypt_story_and_quests import parse_upk_exports, scan_top_tables, load_table, clean_ue3_plain
from decrypt_ba_chu_stickers_and_shards import confused_hash

upk = Path(r"C:\Users\Admin\Downloads\Pokedaichien\decrypted_effects\2665312836.upk")
names, _imp, exports = parse_upk_exports(upk)
data = [e for e in exports if len(e["data"]) > 50_000_000][0]["data"]
tables = scan_top_tables(data, names)

print("=== ALL tables in 2665312836.upk matching mount/zuoqi/ride/vehicle/skin/jinjie/up ===")
for k in sorted(tables.keys()):
    kl = k.lower()
    if any(w in kl for w in ["mount", "zuoqi", "zuoji", "ride", "vehicle"]):
        r = load_table(data, names, tables, k)
        print(f"  {k}: {len(r)} rows")
        if r:
            print("    sample:", r[0])

tx_dir = Path(r"C:\Users\Admin\Downloads\Pokedaichien\Giai_Ma_Assets\Avatar_Nhan_Vat_Touxiang")
rows = load_table(data, names, tables, "HT_MOUNT_CONFIG_List")
print(f"\n=== HT_MOUNT_CONFIG_List ({len(rows)} rows) ===")
out_rows = []
for r in rows:
    icon = r.get("Icon", "")
    stem = os.path.splitext(os.path.basename(icon))[0] if icon else ""
    h = confused_hash(stem) if stem else 0
    png_exists = (tx_dir / f"{h}.png").exists()
    desc_clean = clean_ue3_plain(r.get("SkinDesc", ""))
    src_clean = clean_ue3_plain(r.get("SourceDesc", ""))
    print(f"Id={r.get('Id')} | Name={r.get('Name')} | Q={r.get('Quality')} | Spd={r.get('RunSpeed')} | Rel={r.get('RelateMountID')} | Pawn={r.get('VehiclePawn')} | Icon={stem} -> {h}.png ({png_exists})")
    print(f"   HP={r.get('HP')} ATK={r.get('Attack')} DEF={r.get('Defend')} SpATK={r.get('TeAttack')} SpDEF={r.get('TeDefend')} SPD={r.get('Speed')} ZhanLi={r.get('ZhanLi')} | Src={src_clean}")
    print(f"   Desc={desc_clean}")
    r_copy = dict(r)
    r_copy["icon_hash"] = h
    r_copy["icon_exists"] = png_exists
    r_copy["SkinDesc_clean"] = desc_clean
    r_copy["SourceDesc_clean"] = src_clean
    out_rows.append(r_copy)

equips = load_table(data, names, tables, "HT_ZUOQI_EQUIP_CONFIG_List")
print(f"\n=== HT_ZUOQI_EQUIP_CONFIG_List ({len(equips)} rows) ===")
for eq in equips[:10]:
    print(" ", eq)

with open("D:/SourcesPokeMaster/Tools/MapExportData/mounts_raw_config.json", "w", encoding="utf-8") as f:
    json.dump({"mounts_config": out_rows, "equips_config": equips}, f, indent=2, ensure_ascii=False)
print("\nSaved mounts_raw_config.json!")
