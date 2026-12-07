import os, json, struct, math
from pathlib import Path

SRC = Path(r"C:\Users\Admin\Downloads\Pokedaichien")
vdata = json.load(open(SRC / "thu_cuoi_viewer_data.json", encoding="utf-8"))

def trs_mat(t, r, s):
    x, y, z, w = r
    xx, yy, zz = x*x, y*y, z*z
    xy, xz, yz = x*y, x*z, y*z
    wx, wy, wz = w*x, w*y, w*z
    return [
        [(1 - 2*(yy+zz))*s[0], 2*(xy-wz)*s[1],     2*(xz+wy)*s[2],     t[0]],
        [2*(xy+wz)*s[0],       (1 - 2*(xx+zz))*s[1], 2*(yz-wx)*s[2],     t[1]],
        [2*(xz-wy)*s[0],       2*(yz+wx)*s[1],     (1 - 2*(xx+yy))*s[2], t[2]],
        [0.0,                  0.0,                0.0,                1.0]
    ]

def mat_mul(A, B):
    return [[sum(A[r][k]*B[k][c] for k in range(4)) for c in range(4)] for r in range(4)]

for m in vdata:
    glb_p = SRC / m["glb_rel"]
    raw = glb_p.read_bytes()
    jlen = struct.unpack_from("<I", raw, 12)[0]
    gltf = json.loads(raw[20:20+jlen].decode("utf-8"))
    bin_off = 20 + jlen + 8

    fmt_map = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
    ncomp_map = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
    def get_acc(idx):
        a = gltf["accessors"][idx]
        bv = gltf["bufferViews"][a["bufferView"]]
        off = bin_off + bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        fch, fsz = fmt_map[a["componentType"]]
        nc = ncomp_map[a["type"]]
        st = struct.Struct("<" + fch * nc)
        stride = bv.get("byteStride", 0) or (fsz * nc)
        return [st.unpack_from(raw, off + i * stride) for i in range(a["count"])]

    nodes = gltf["nodes"]
    parent_map = [-1] * len(nodes)
    for pi, nd in enumerate(nodes):
        for ci in nd.get("children", []):
            parent_map[ci] = pi

    # Find idle anim and sample frame 0
    anims = gltf.get("animations", [])
    idle_anim = None
    for a in anims:
        if "idle" in a.get("name", "").lower():
            if idle_anim is None or a["name"].endswith(m["mesh"].replace("HT_ZQ_", "")):
                idle_anim = a
    if not idle_anim and anims:
        idle_anim = anims[0]

    local_t = [list(n.get("translation", [0,0,0])) for n in nodes]
    local_r = [list(n.get("rotation", [0,0,0,1])) for n in nodes]
    local_s = [list(n.get("scale", [1,1,1])) for n in nodes]
    if idle_anim:
        samps = idle_anim.get("samplers", [])
        for ch in idle_anim.get("channels", []):
            ni = ch["target"]["node"]
            path = ch["target"]["path"]
            vals = get_acc(samps[ch["sampler"]]["output"])
            if not vals: continue
            if path == "translation": local_t[ni] = list(vals[0])
            elif path == "rotation": local_r[ni] = list(vals[0])
            elif path == "scale": local_s[ni] = list(vals[0])

    # Compute world matrices in Unity coordinates (Z negated!)
    world_mats = [None] * len(nodes)
    def get_world(i):
        if world_mats[i] is not None: return world_mats[i]
        t = local_t[i]
        r = local_r[i]
        s = local_s[i]
        t_u = (t[0], t[1], -t[2])
        r_u = (-r[0], -r[1], r[2], r[3])
        M = trs_mat(t_u, r_u, s)
        if parent_map[i] >= 0:
            M = mat_mul(get_world(parent_map[i]), M)
        world_mats[i] = M
        return M

    for i in range(len(nodes)):
        get_world(i)

    saddle_info = "NONE"
    head_info = "NONE"
    for i, n in enumerate(nodes):
        nm = n.get("name", "")
        nl = nm.lower()
        M = world_mats[i]
        if "saddle" in nl and saddle_info == "NONE":
            saddle_info = f"{nm}@({M[0][3]:.2f},{M[1][3]:.2f},{M[2][3]:.2f})"
        if ("head" in nl or "tou" in nl or "b_head" in nl or "jaw" in nl) and "toufa" not in nl and head_info == "NONE":
            head_info = f"{nm}@({M[0][3]:.2f},{M[1][3]:.2f},{M[2][3]:.2f})"

    # Also compute skinned posed vertex bounds at Idle frame 0
    skin = gltf["skins"][0]
    joints = skin["joints"]
    ibms = get_acc(skin["inverseBindMatrices"])
    skin_mats = []
    for ji, jnode in enumerate(joints):
        ibm_g = ibms[ji]
        # Convert glTF col-major IBM to Unity col-major -> row-major
        ibm_u = list(ibm_g)
        for idx in (2, 6, 8, 9, 11, 14):
            ibm_u[idx] = -ibm_u[idx]
        # col-major to row-major 4x4
        I_mat = [[ibm_u[c*4 + r] for c in range(4)] for r in range(4)]
        skin_mats.append(mat_mul(world_mats[jnode], I_mat))

    min_p = [999.0, 999.0, 999.0]
    max_p = [-999.0, -999.0, -999.0]
    for prim in gltf["meshes"][0]["primitives"]:
        attrs = prim["attributes"]
        pos = get_acc(attrs["POSITION"])
        jnt = get_acc(attrs["JOINTS_0"])
        wgt = get_acc(attrs["WEIGHTS_0"])
        for vi, (px, py, pz) in enumerate(pos):
            pu = (px, py, -pz)
            jj = jnt[vi]
            ww = wgt[vi]
            sw = sum(ww) or 1.0
            vx = vy = vz = 0.0
            for k in range(4):
                w = ww[k] / sw
                if w <= 1e-5: continue
                M = skin_mats[jj[k]]
                vx += w * (M[0][0]*pu[0] + M[0][1]*pu[1] + M[0][2]*pu[2] + M[0][3])
                vy += w * (M[1][0]*pu[0] + M[1][1]*pu[1] + M[1][2]*pu[2] + M[1][3])
                vz += w * (M[2][0]*pu[0] + M[2][1]*pu[1] + M[2][2]*pu[2] + M[2][3])
            min_p = [min(min_p[0], vx), min(min_p[1], vy), min(min_p[2], vz)]
            max_p = [max(max_p[0], vx), max(max_p[1], vy), max(max_p[2], vz)]

    span = [max_p[i] - min_p[i] for i in range(3)]
    print(f"{m['id']:2d}. {m['mesh']:<32} | X=[{min_p[0]:5.2f},{max_p[0]:5.2f}] Y=[{min_p[1]:5.2f},{max_p[1]:5.2f}] Z=[{min_p[2]:5.2f},{max_p[2]:5.2f}] | {saddle_info} | {head_info}")
