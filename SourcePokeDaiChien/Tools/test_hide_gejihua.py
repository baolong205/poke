import json, struct

with open('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0089_HT_ZJ_GeJiHua.glb', 'rb') as f:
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

    want = {'Idle_A', 'Idle', 'Xiuxian_A', 'Run', 'Talk'}
    for a in anims:
        if a.get('name') in want:
            for ch in a.get('channels', []):
                if ch['target']['path'] == 'translation':
                    vals = get_acc(a['samplers'][ch['sampler']]['output'])
                    if any(v[1] < -1.0 for v in vals):
                        ni = ch['target']['node']
                        print(f"Anim {a.get('name')}: Node {ni} ({nodes[ni].get('name')}) has Y < -1.0! Min Y = {min(v[1] for v in vals):.3f}")
