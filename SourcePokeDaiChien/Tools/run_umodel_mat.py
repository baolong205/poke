import subprocess, os

umodel_path = 'C:/Users/Admin/Downloads/Pokedaichien/umodel.exe'
if not os.path.exists(umodel_path):
    for root, dirs, files in os.walk('C:/Users/Admin/Downloads/Pokedaichien'):
        if 'umodel.exe' in files:
            umodel_path = os.path.join(root, 'umodel.exe')
            break

print('umodel path:', umodel_path)
for tfc in ['HT_ZJ_AJu_Mat.tfc', 'HT_ZJ_BanMuLaoDa_Mat.tfc']:
    p = f'C:/Users/Admin/Downloads/Pokedaichien/decrypted_effects/{tfc}'
    cmd = f'"{umodel_path}" -list "{p}"'
    res = subprocess.run(cmd, shell=True, capture_output=True, text=True)
    print(f'=== {tfc} ===')
    print(res.stdout)
