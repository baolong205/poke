import struct

def parse_pchar(pchar_path):
    with open(pchar_path, 'rb') as f:
        def read_str():
            l = struct.unpack('<H', f.read(2))[0]
            if l == 0: return ""
            return f.read(l).decode('utf-8')

        magic = f.read(4).decode('ascii')
        ver = struct.unpack('<I', f.read(4))[0]
        node_cnt = struct.unpack('<I', f.read(4))[0]
        nodes = []
        for _ in range(node_cnt):
            name = read_str()
            parent = struct.unpack('<i', f.read(4))[0]
            t = struct.unpack('<3f', f.read(12))
            r = struct.unpack('<4f', f.read(16))
            s = struct.unpack('<3f', f.read(12))
            nodes.append((name, parent, t, r, s))

        root_bone = struct.unpack('<i', f.read(4))[0]
        joint_cnt = struct.unpack('<I', f.read(4))[0]
        joints = [struct.unpack('<i', f.read(4))[0] for _ in range(joint_cnt)]
        bindposes = [struct.unpack('<16f', f.read(64)) for _ in range(joint_cnt)]
        submesh_cnt = struct.unpack('<I', f.read(4))[0]
        tex_name = read_str()
        v_cnt = struct.unpack('<I', f.read(4))[0]

        positions = [struct.unpack('<3f', f.read(12)) for _ in range(v_cnt)]
        normals = [struct.unpack('<3f', f.read(12)) for _ in range(v_cnt)]
        uvs = [struct.unpack('<2f', f.read(8)) for _ in range(v_cnt)]
        j_buf = [struct.unpack('<4i', f.read(16)) for _ in range(v_cnt)]
        w_buf = [struct.unpack('<4f', f.read(16)) for _ in range(v_cnt)]
        idx_cnt = struct.unpack('<I', f.read(4))[0]
        indices = struct.unpack(f'<{idx_cnt}I', f.read(idx_cnt * 4))

        ys = [p[1] for p in positions]
        print(f"=== {pchar_path} ===")
        print(f"Nodes: {node_cnt}, Joints: {joint_cnt}, Verts: {v_cnt}, Tris: {idx_cnt//3}")
        print(f"Y bounds of mesh vertices: [{min(ys):.3f}, {max(ys):.3f}]")
        print(f"Tex: {tex_name}")

parse_pchar('Tools/MapExportData/ProfileModels/HT_ZJ_GeJiHua.pchar')
parse_pchar('Tools/MapExportData/ProfileModels/HT_ZJ_ZhuLan.pchar')
parse_pchar('Tools/MapExportData/ProfileModels/HT_ZJ_AJu.pchar')
parse_pchar('Tools/MapExportData/ProfileModels/HT_ZJ_BanMuLaoDa.pchar')
