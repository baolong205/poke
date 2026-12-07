import os, json, struct
from io import BytesIO
from PIL import Image

src = r"C:\Users\Admin\Downloads\Pokedaichien"
with open(os.path.join(src, "thu_cuoi_viewer_data.json"), "r", encoding="utf-8") as f:
    mounts = json.load(f)

print("=== Checking texture quality & transform/bounds of all 32 Mount GLBs ===")
for m in mounts:
    glb_p = os.path.join(src, m["glb_rel"])
    raw = open(glb_p, "rb").read()
    jlen = struct.unpack_from("<I", raw, 12)[0]
    gltf = json.loads(raw[20:20+jlen].decode("utf-8"))
    bin_off = 20 + jlen + 8
    imgs = gltf.get("images", [])
    if not imgs:
        print(f"  {m['id']:2d}. {m['mesh']:32s} NO IMAGE!")
        continue
    bv = gltf["bufferViews"][imgs[0]["bufferView"]]
    off = bin_off + bv.get("byteOffset", 0)
    ibytes = raw[off:off+bv["byteLength"]]
    im = Image.open(BytesIO(ibytes))
    rgb = im.convert("RGB")
    px = list(rgb.getdata())[::max(1, (im.size[0]*im.size[1])//400)]
    lum = sum((r+g+b)/3 for r,g,b in px)/len(px)
    diff = sum(abs(r-g)+abs(g-b) for r,g,b in px)/len(px)
    has_alpha = "A" in im.mode
    
    # Also check node 0 rotation/scale
    n0 = gltf["nodes"][0]
    rot = n0.get("rotation")
    scl = n0.get("scale")
    print(f"  {m['id']:2d}. {m['mesh']:32s} sz={str(im.size):10s} mode={im.mode:4s} lum={lum:5.1f} diff={diff:5.1f} alpha={str(has_alpha):5s} n0_rot={rot} n0_scl={scl}")
