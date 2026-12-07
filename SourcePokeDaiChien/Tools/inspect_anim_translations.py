import json, struct

def inspect_anim_translations(glb_path):
    with open(glb_path, 'rb') as f:
        f.seek(12)
        chunk_len, chunk_type = struct.unpack('<II', f.read(8))
        data = json.loads(f.read(chunk_len).decode('utf-8'))
        nodes = data.get('nodes', [])
        anims = data.get('animations', [])
        f.seek(12 + 8 + chunk_len)
        c2_len, c2_type = struct.unpack('<II', f.read(8))
        bin_data = f.read(c2_len)

        def get_acc(idx):
            acc = data['accessors'][idx]
            bv = data['bufferViews'][acc['bufferView']]
            off = bv.get('byteOffset', 0) + acc.get('byteOffset', 0)
            cnt = acc['count']
            vals = struct.unpack_from(f"<{cnt*3}f", bin_data, off)
            return [(vals[i*3], vals[i*3+1], vals[i*3+2]) for i in range(cnt)]

        print(f"=== {glb_path} ===")
        for a in anims:
            if a.get('name') in ('Idle_A', 'Idle'):
                print(f"Animation: {a.get('name')}")
                for ch in a.get('channels', []):
                    ni = ch['target']['node']
                    path = ch['target']['path']
                    if path == 'translation':
                        smp = a['samplers'][ch['sampler']]
                        vals = get_acc(smp['output'])
                        print(f"  Node {ni} ({nodes[ni].get('name')}): Y vals sample: {[round(v[1], 3) for v in vals[:5]]}")
                    elif path == 'scale':
                        smp = a['samplers'][ch['sampler']]
                        vals = get_acc(smp['output'])
                        print(f"  SCALE Node {ni} ({nodes[ni].get('name')}): vals: {[round(v[1], 3) for v in vals[:5]]}")

inspect_anim_translations('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0089_HT_ZJ_GeJiHua.glb')
inspect_anim_translations('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0162_HT_ZJ_ZhuLan.glb')
