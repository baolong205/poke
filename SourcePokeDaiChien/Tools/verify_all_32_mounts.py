import json, os, re, struct
from pathlib import Path

PROJ = Path(r"D:\SourcesPokeMaster")
PCHAR_DIR = PROJ / "Tools" / "MapExportData" / "ProfileModels"
TEX_DIR = PROJ / "Assets" / "Game" / "Characters" / "ProfileModels" / "Textures"
HUD_DIR = PROJ / "Assets" / "Game" / "UI" / "MainHUD"

mounts = json.loads((PROJ / "Tools" / "MapExportData" / "mounts_manifest.json").read_text(encoding="utf-8"))
p_manifest = json.loads((PROJ / "Tools" / "MapExportData" / "profile_models_manifest.json").read_text(encoding="utf-8"))
manifest_map = {m["meshName"]: m for m in p_manifest["models"]}

cs_text = (PROJ / "Assets" / "Game" / "Scripts" / "UI" / "TrainerProfileWindow.cs").read_text(encoding="utf-8")
cs_mounts = re.findall(r'new MountEntry \{[^}]*modelId = "([^"]+)", iconKey = "([^"]+)"', cs_text)
cs_map = {m: ic for m, ic in cs_mounts}

print(f"=== Verifying all {len(mounts)} Mounts ===")
ok = 0
for m in mounts:
    mesh = m["meshName"]
    pchar = PCHAR_DIR / f"{mesh}.pchar"
    tex = TEX_DIR / f"{mesh}.png"
    icon = HUD_DIR / f"{m['iconKey']}.png"
    icon_meta = HUD_DIR / f"{m['iconKey']}.png.meta"

    assert pchar.exists(), f"Missing pchar: {pchar}"
    raw = pchar.read_bytes()
    assert raw[:4] == b"PCHR", f"Bad magic in {pchar}"
    assert tex.exists() and tex.stat().st_size > 1000, f"Missing/empty texture: {tex}"
    assert icon.exists() and icon_meta.exists(), f"Missing icon or meta: {icon}"
    assert mesh in manifest_map, f"Missing in profile_models_manifest.json: {mesh}"
    assert cs_map.get(mesh) == m["iconKey"], f"CS mismatch for {mesh}"
    ok += 1

print(f"[PASS] All {ok}/32 Mounts verified: .pchar + HD texture + Sprite icon (.meta) + Manifest + TrainerProfileWindow.cs!")
protag = PCHAR_DIR / "HT_ZJ_ZhuJueNan_Profile.pchar"
assert protag.exists(), "Missing HT_ZJ_ZhuJueNan_Profile.pchar"
print(f"[PASS] Rider HT_ZJ_ZhuJueNan_Profile.pchar clips={len(manifest_map['HT_ZJ_ZhuJueNan_Profile']['clips'])}")
