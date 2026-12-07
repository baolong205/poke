import json, struct

def inspect_mesh_details(glb_path):
    with open(glb_path, 'rb') as f:
        magic, ver, length = struct.unpack('<4sII', f.read(12))
        chunk_len, chunk_type = struct.unpack('<II', f.read(8))
        json_data = json.loads(f.read(chunk_len).decode('utf-8'))
        f.seek(12 + 8 + chunk_len)
        chunk2_len, chunk2_type = struct.unpack('<II', f.read(8))
        bin_data = f.read(chunk2_len)
        
        def get_acc(idx):
            acc = json_data['accessors'][idx]
            bv = json_data['bufferViews'][acc['bufferView']]
            off = bv.get('byteOffset', 0) + acc.get('byteOffset', 0)
            cnt = acc['count']
            ctype = acc['componentType']
            atype = acc['type']
            return cnt, ctype, atype, off

        mesh = json_data['meshes'][0]
        print(f"=== {glb_path} ===")
        for pi, prim in enumerate(mesh['primitives']):
            pos_acc = prim['attributes']['POSITION']
            cnt, ctype, atype, off = get_acc(pos_acc)
            vals = struct.unpack_from(f"<{cnt*3}f", bin_data, off)
            ys = [vals[i*3+1] for i in range(cnt)]
            xs = [vals[i*3] for i in range(cnt)]
            zs = [vals[i*3+2] for i in range(cnt)]
            print(f"  Prim {pi}: verts={cnt}, y_range=[{min(ys):.3f}, {max(ys):.3f}], x_range=[{min(xs):.3f}, {max(xs):.3f}], z_range=[{min(zs):.3f}, {max(zs):.3f}]")

inspect_mesh_details('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0162_HT_ZJ_ZhuLan.glb')
inspect_mesh_details('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0089_HT_ZJ_GeJiHua.glb')
