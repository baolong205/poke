import json, struct

def inspect_glb(glb_path):
    with open(glb_path, 'rb') as f:
        magic, ver, length = struct.unpack('<4sII', f.read(12))
        chunk_len, chunk_type = struct.unpack('<II', f.read(8))
        json_data = json.loads(f.read(chunk_len).decode('utf-8'))
        print(f"=== {glb_path} ===")
        print("Nodes:", len(json_data.get('nodes', [])))
        print("Meshes:", len(json_data.get('meshes', [])))
        for mi, m in enumerate(json_data.get('meshes', [])):
            print(f"  Mesh {mi}: name={m.get('name')}, primitives={len(m.get('primitives', []))}")
            for pi, p in enumerate(m.get('primitives', [])):
                print(f"    Prim {pi}: attrs={list(p.get('attributes', {}).keys())}, mat={p.get('material')}")
        print("Skins:", len(json_data.get('skins', [])))
        print("Animations:", len(json_data.get('animations', [])))
        if 'materials' in json_data:
            print("Materials:", [mat.get('name') for mat in json_data['materials']])

inspect_glb('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0162_HT_ZJ_ZhuLan.glb')
inspect_glb('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0089_HT_ZJ_GeJiHua.glb')
inspect_glb('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0058_HT_ZJ_AJu.glb')
inspect_glb('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0063_HT_ZJ_BanMuLaoDa.glb')
