import json

mounts = json.load(open("D:/SourcesPokeMaster/Tools/MapExportData/mounts_manifest.json", encoding="utf-8"))

def esc(s):
    return s.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n")

lines = []
for m in mounts:
    # Map category to clean UI group names
    ck = m["catKey"]
    if ck == "Huyen_Thoai":
        cat_ui = "Legendary Mounts"
    elif ck == "Bay":
        cat_ui = "Flying Mounts"
    elif ck == "Xe_Co_Khi":
        cat_ui = "Vehicle & Mecha"
    else:
        cat_ui = "Land Mounts"

    unlocked = "true" if m["meshName"] in ("HT_ZQ_ZuoQiShanYang", "HT_ZQ_ShanGuangLaDiYaSi", "HT_ZQ_GuLeDun", "HT_ZQ_MiLeDun", "HT_ZQ_GaiOuKa", "HT_ZQ_GuLaDuo") else "false"
    # Actually let's unlock all 32 or allow instant preview & ride?
    # Keep Gogoat + top mounts unlocked, and allow clicking Unlock -> instant unlock + Ride so user can test riding EVERY mount immediately!
    sx, sy, sz = m["span"]
    lines.append(
        f'            new MountEntry {{ mountId = {m["mountId"]}, name = "{esc(m["nameEn"])}", modelId = "{m["meshName"]}", iconKey = "{m["iconKey"]}", '
        f'category = "{cat_ui}", quality = {m["quality"]}, speedPct = {m["speedPct"]}, '
        f'idleClip = "{m["idleClip"]}", runClip = "{m["runClip"]}", '
        f'riderIdleClip = "{m["riderIdleClip"]}", riderRunClip = "{m["riderRunClip"]}", '
        f'yawOffset = {m["yawOffset"]}f, posedSpan = new Vector3({sx}f, {sy}f, {sz}f), posedMinY = {m["minY"]}f, '
        f'description = "{esc(m["desc"])}", sourceDesc = "{esc(m["sourceDesc"])}", unlocked = true }},'
    )

with open("D:/SourcesPokeMaster/Tools/mounts_csharp_array.txt", "w", encoding="utf-8") as f:
    f.write("\n".join(lines))

print(f"Generated {len(lines)} MountEntry lines!")
