import json, struct

def inspect_zhulan():
    with open('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0162_HT_ZJ_ZhuLan.glb', 'rb') as f:
        f.seek(12)
        chunk_len, chunk_type = struct.unpack('<II', f.read(8))
        data = json.loads(f.read(chunk_len).decode('utf-8'))
        skins = data.get('skins', [])
        skin = skins[0]
        joints = skin['joints']
        nodes = data['nodes']
        print('ZhuLan joints count:', len(joints))
        for i, ji in enumerate(joints):
            n = nodes[ji]
            print(f"  Joint {i} -> Node {ji} ({n.get('name')})")

inspect_zhulan()
