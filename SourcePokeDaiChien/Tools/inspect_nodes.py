import json, struct

def list_nodes(glb_path):
    with open(glb_path, 'rb') as f:
        f.seek(12)
        chunk_len, chunk_type = struct.unpack('<II', f.read(8))
        data = json.loads(f.read(chunk_len).decode('utf-8'))
        print(f"=== {glb_path} ===")
        for i, n in enumerate(data.get('nodes', [])):
            print(f"{i}: {n.get('name')}")

list_nodes('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0089_HT_ZJ_GeJiHua.glb')
