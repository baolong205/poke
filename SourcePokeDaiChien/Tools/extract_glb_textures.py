import json, struct

def extract_embedded_tex(glb_path, out_png):
    with open(glb_path, 'rb') as f:
        magic, ver, length = struct.unpack('<4sII', f.read(12))
        chunk_len, chunk_type = struct.unpack('<II', f.read(8))
        json_data = json.loads(f.read(chunk_len).decode('utf-8'))
        
        # Buffer chunk
        chunk2_len, chunk2_type = struct.unpack('<II', f.read(8))
        bin_data = f.read(chunk2_len)
        
        images = json_data.get('images', [])
        print(f"{glb_path}: {len(images)} images")
        for i, img in enumerate(images):
            bv = json_data['bufferViews'][img['bufferView']]
            off = bv.get('byteOffset', 0)
            blen = bv['byteLength']
            img_bytes = bin_data[off:off+blen]
            print(f"  Img {i}: {img.get('name')}, size={blen}")
            with open(f"{out_png}_{i}.png", 'wb') as out_f:
                out_f.write(img_bytes)

extract_embedded_tex('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0058_HT_ZJ_AJu.glb', 'Tools/aju_emb')
extract_embedded_tex('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0063_HT_ZJ_BanMuLaoDa.glb', 'Tools/banmu_emb')
extract_embedded_tex('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0162_HT_ZJ_ZhuLan.glb', 'Tools/zhulan_emb')
extract_embedded_tex('C:/Users/Admin/Downloads/Pokedaichien/Fashion_3D_Web/glb/0089_HT_ZJ_GeJiHua.glb', 'Tools/gejihua_emb')
