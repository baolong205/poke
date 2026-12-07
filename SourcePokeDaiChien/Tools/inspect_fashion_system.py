import os, re, glob
from PIL import Image

# 1. Check TrainerProfileWindow icon keys
with open('D:/SourcesPokeMaster/Assets/Game/Scripts/UI/TrainerProfileWindow.cs', 'r', encoding='utf-8') as f:
    code = f.read()

costume_matches = re.findall(r'name\s*=\s*"([^"]+)",\s*modelId\s*=\s*"([^"]+)",\s*iconKey\s*=\s*"([^"]+)"', code)
print(f"Found {len(costume_matches)} costumes in TrainerProfileWindow")
for i in range(min(10, len(costume_matches))):
    print(f"  [{i}] {costume_matches[i]}")

# Check sprites in Assets
avatars_in_hud = sorted(glob.glob('D:/SourcesPokeMaster/Assets/Game/UI/MainHUD/fashion_avatar_*.png'))
previews_in_hud = sorted(glob.glob('D:/SourcesPokeMaster/Assets/Game/UI/MainHUD/fashion_preview_*.png'))
print(f"HUD fashion_avatar count: {len(avatars_in_hud)}")
print(f"HUD fashion_preview count: {len(previews_in_hud)}")

# Check image size and visual characteristics of fashion_preview
if previews_in_hud:
    for p in previews_in_hud[:5]:
        im = Image.open(p)
        print(f"  Preview {os.path.basename(p)}: size={im.size}, mode={im.mode}")

# Check sprite assignment line in TrainerProfileWindow
for line in code.splitlines():
    if 'fashion_avatar' in line or 'fashion_preview' in line or ('iconImg' in line and 'Costume' in line) or 'iconImg.sprite = _getSprite(c.iconKey)' in line:
        print("Line:", line.strip())
