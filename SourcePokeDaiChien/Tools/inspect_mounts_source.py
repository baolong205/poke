import os, json, struct, glob

SRC = r"C:\Users\Admin\Downloads\Pokedaichien"

def inspect_glbs():
    with open(os.path.join(SRC, "thu_cuoi_viewer_data.json"), "r", encoding="utf-8") as f:
        mounts = json.load(f)

    print(f"=== Inspecting {len(mounts)} Mount GLBs ===")
    for m in mounts:
        glb_p = os.path.join(SRC, m["glb_rel"])
        with open(glb_p, "rb") as fp:
            raw = fp.read()
        jlen = struct.unpack_from("<I", raw, 12)[0]
        gltf = json.loads(raw[20 : 20 + jlen].decode("utf-8"))
        bin_off = 20 + jlen + 8

        imgs = gltf.get("images", [])
        img_sizes = []
        for im in imgs:
            bv = gltf["bufferViews"][im["bufferView"]]
            img_sizes.append(bv["byteLength"])
        mats = [mat.get("name") for mat in gltf.get("materials", [])]
        meshes = gltf.get("meshes", [])
        prim_cnt = sum(len(ms.get("primitives", [])) for ms in meshes)
        anims = [a.get("name") for a in gltf.get("animations", [])]
        nodes = [n.get("name") for n in gltf.get("nodes", [])]
        saddle_nodes = [n for n in nodes if n and any(k in n.lower() for k in ["saddle", "zuo", "ren", "point", "ride", "seat", "b_point"])]
        has_skins = len(gltf.get("skins", [])) > 0

        # Also get vertex Y bounds of prim 0
        min_y, max_y = 999.0, -999.0
        if meshes and meshes[0]["primitives"]:
            acc_idx = meshes[0]["primitives"][0]["attributes"]["POSITION"]
            acc = gltf["accessors"][acc_idx]
            mn = acc.get("min")
            mx = acc.get("max")
            if mn and mx:
                min_y, max_y = mn[1], mx[1]

        print(f"{m['id']:2d}. {m['mesh']:32s} | skins={has_skins} | prims={prim_cnt} | imgs={len(imgs)}({img_sizes}) | y=[{min_y:.2f},{max_y:.2f}] | anims={anims} | saddle={saddle_nodes}")

def inspect_mount_ui_and_configs():
    print("\n=== Checking configs ===")
    cfg_dir = os.path.join(SRC, "decrypted_assets", "configs")
    if os.path.exists(cfg_dir):
        for fn in os.listdir(cfg_dir):
            p = os.path.join(cfg_dir, fn)
            txt = open(p, "r", encoding="utf-8", errors="ignore").read()
            has_zq = ("ZuoQi" in txt or "Mount" in txt or "zuoqi" in txt or "1457681642" in txt or "GuLeDun" in txt)
            print(f"  {fn}: size={len(txt)}, has_mount_ref={has_zq}")

    print("\n=== Checking Xuat_Giao_Dien_UI / Giao_Dien_Misc / Avatar_Nhan_Vat_Touxiang for Mount icons ===")
    for sub in ["Xuat_Giao_Dien_UI", "Giai_Ma_Assets/Giao_Dien_Misc", "Giai_Ma_Assets/Avatar_Nhan_Vat_Touxiang", "Giai_Ma_Assets/Bieu_Tuong_Tui_Do_Bags"]:
        p = os.path.join(SRC, sub)
        if not os.path.exists(p): continue
        all_files = []
        for r, d, fs in os.walk(p):
            for fn in fs:
                all_files.append(os.path.relpath(os.path.join(r, fn), p))
        print(f"  {sub}: total={len(all_files)}, sample={sorted(all_files)[:10]}")

if __name__ == "__main__":
    inspect_glbs()
    inspect_mount_ui_and_configs()
