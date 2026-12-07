import json, struct

def check_hide_nodes(glb_path):
    with open(glb_path, 'rb') as f:
        magic, ver, length = struct.unpack('<4sII', f.read(12))
        chunk_len, chunk_type = struct.unpack('<II', f.read(8))
        json_data = json.loads(f.read(chunk_len).decode('utf-8'))
        nodes = json_data.get('nodes', [])
        anims = json_data.get('animations', [])
        want = {'Idle_A', 'Idle'}
        chosen = [a for a in anims if a.get('name') in want] or anims[:1]
        
        # Buffer
        f.seek(12 + 8 + chunk_len)
        chunk2_len, chunk2_type = struct.unpack('<II', f.read(8))
        bin_data = f.read(chunk2_len)
        
        def get_acc(idx):
            acc = json_data['accessors'][idx]
            bv = json_data['bufferViews'][acc['bufferView']]
            off = bv.get('byteOffset', 0) + acc.get('byteOffset', 0)
            cnt = acc['count']
            fmt = f"<{cnt*3}f"
            vals = struct.unpack_from(fmt, bin_data, off)
            return [(vals[i*3], vals[i*3+1], vals[i*3+2]) for i in range(cnt)]

        for a in chosen:
            print(f"Anim: {a.get('name')}")
            for ch in a.get('channels', []):
                if ch['target']['path'] == 'translation':
                    vals = get_acc(a['samplers'][ch['sampler']]['output'])
                    min_y = min(v[1] for v in vals)
                    if min_y < -0.5:
                        ni = ch['target']['node']
                        nname = nodes[ni].get('name', str(ni))
                        print(f"  Node {ni} ({nname}) has min_y = {min_y:.3f}")

print("=== GeJiHua ===")
check_hide_nodes('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0089_HT_ZJ_GeJiHua.glb')
print("=== ZhuLan ===")
check_hide_nodes('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0162_HT_ZJ_ZhuLan.glb')
