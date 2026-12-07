import os, json

manifest = json.load(open('Tools/MapExportData/profile_models_manifest.json'))
existing = set(os.listdir('Assets/Game/Characters/ProfileModels'))

missing = []
for m in manifest['models']:
    pname = m['meshName'] + '.prefab'
    if pname not in existing:
        missing.append(m)

prefabs = [f for f in existing if f.endswith('.prefab')]
print(f'Total manifest models: {len(manifest["models"])}')
print(f'Existing prefabs: {len(prefabs)}')
print(f'Missing prefabs: {len(missing)}')
if missing:
    print('Sample missing:', [m['meshName'] for m in missing[:20]])
