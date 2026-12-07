import json, sys, os
from pathlib import Path
sys.path.insert(0, r"C:\Users\Admin\Downloads\Pokedaichien")
from decrypt_ba_chu_stickers_and_shards import confused_hash

src = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
d = json.load(open("D:/SourcesPokeMaster/Tools/MapExportData/mounts_raw_config.json", encoding="utf-8"))
vdata = json.load(open(src / "thu_cuoi_viewer_data.json", encoding="utf-8"))

print(f"=== 25 rows in HT_MOUNT_CONFIG_List ===")
cfg_by_mesh = {}
for r in d["mounts_config"]:
    pawn = r.get("VehiclePawn", "")
    # e.g. HOPlayerPawn'zhujue_ZuoJi.ZuoJiShanYang' -> ZuoJiShanYang
    short = pawn.split(".")[-1].rstrip("'") if "." in pawn else pawn
    print(f"{r.get('Id'):6d} | {r.get('Name'):<24} | Rel={r.get('RelateMountID'):<5} | Q={r.get('Quality')} | Spd={r.get('RunSpeed'):<4} | short={short:<28} | icon={r.get('Icon')} (hash={r.get('icon_hash')}, {r.get('icon_exists')})")
    cfg_by_mesh[short.lower()] = r

tx_dir = src / "Giai_Ma_Assets" / "Avatar_Nhan_Vat_Touxiang"
bag_dir = src / "Giai_Ma_Assets" / "Bieu_Tuong_Tui_Do_Bags"

print(f"\n=== Reconciling all {len(vdata)} GLBs with HT_MOUNT_CONFIG_List & Touxiang ===")
for m in vdata:
    mesh = m["mesh"]
    stem = mesh.replace("HT_ZQ_", "")
    # Check match in cfg_by_mesh
    matched = cfg_by_mesh.get(stem.lower())
    if not matched and stem == "ZuoQiShanYang":
        matched = cfg_by_mesh.get("zuojishanyang")
    if not matched and stem == "JuQianTangLang":
        matched = cfg_by_mesh.get("juqiantangtang") # typo in original table JuQianTangTang!
    
    # Also try guessing Touxiang stem if not matched
    cand_hashes = []
    if matched:
        icon = matched.get("Icon", "")
        ist = os.path.splitext(os.path.basename(icon))[0] if icon else ""
        h = confused_hash(ist) if ist else 0
        cand_hashes.append((ist, h, (tx_dir / f"{h}.png").exists()))
    else:
        for prefix in ["HT_ZJ_", "HT_CW_", "HT_ZQ_", "HT_M_"]:
            ist = prefix + stem
            h = confused_hash(ist)
            if (tx_dir / f"{h}.png").exists():
                cand_hashes.append((ist, h, True))
    print(f"{m['id']:2d}. {mesh:<32} | cfg={matched['Name'] + ' (' + str(matched['Id']) + ')' if matched else 'NONE (Extra/Skin)':<28} | icons={cand_hashes}")
