# PokeMaster — Kiến Trúc Tổng Thể & Lộ Trình Xây Dựng Lại Game

Tài liệu này tổng hợp kết quả phân tích source game gốc (`C:\Users\Admin\Downloads\Pokedaichien`) và thiết kế kiến trúc hệ thống mới tại `D:\SourcesPokeMaster` gồm 4 thành phần: **GAME CLIENT (Unity + C#)**, **GAME SERVER (Node.js + Express + WebSocket)**, **DATABASE (MongoDB)**, và **WEB ADMIN (React + Tailwind CSS)**.

---

## 1. Phân Tích Source Game Gốc (`Pokedaichien`)

- **Engine gốc**: Unreal Engine 3 (Mobile APK, native library `libHOGame.so`, hệ tọa độ Left-Handed Z-up, đơn vị `cm`).
- **Tài nguyên đã giải mã sẵn trong thư mục gốc**:
  - **Bản đồ 3D (`decrypted_maps/`, `exported_city/`, `exported_maps/`)**: 23 bản đồ (Trung Tâm Chủ Thành `2788425833.upk` + `1770845037.upk`, Ngoại Vi & Viện Nghiên Cứu `3757292458.upk` + `4060150713.upk`, Đại bản đồ thế giới, Gia viên, Đấu trường PvP...).
  - **Nhân vật & Thời trang (`Fashion_3D_Web/`, `Giai_Ma_Fashion/`)**: 172 model nhân vật 3D có xương & animation (`Idle_A`, `Run`, `CallPet`, `Idle_Motor`, `Run_Motor`, `Idle_Bike`, `Run_Bike`, v.v.), gồm 6 nhân vật chính khởi đầu (`HT_ZJ_ZhuJueNan`, `HT_ZJ_ZhuJueNv`, `HT_ZJ_ShaoNian`, `HT_ZJ_ShaoNv`, `HT_ZJ_ZhengTai`, `HT_ZJ_LuoLi`) và hệ thống NPC cốt truyện (`HOQuestNPCPawn`).
  - **Pokemon 3D (`Pokemon_3D_Web/`, `Mo_Hinh_Pokemon_3D/`)** & **Thú cưỡi (`Thu_Cuoi_3D_Web/`)**: đầy đủ model `.glb`, texture, và animation chiến đấu / di chuyển.
  - **Âm thanh & Nhạc nền (`decrypted_assets/Audio/`, `decrypted_assets/Music/`, `Giai_Ma_Assets/`)**: file `.ogg` hiệu ứng & nhạc nền.
  - **Cốt truyện & Nhiệm vụ (`Giai_Ma_Cot_Truyen/`)**: 557 nhiệm vụ chính/nhánh (`quests_557_main_branch.json`), 28 chương bản đồ (`chapters_28_maps.json`), NPC & thành tựu (`missions_achievements_npcs.json`), cốt truyện truyền thuyết (`legend_trip_26_stories.json`).
  - **Giao diện, Skill & Pokedex (`Giai_Ma_Ky_Nang/`, `Giai_Ma_Pokedex_Dac_Biet/`, `Giai_Ma_PRO/`, `Xuat_Giao_Dien_UI/`)**: icon kỹ năng, sticker, hiệu ứng VFX (`Effects_3D_Web/`).

---

## 2. Quy Chuẩn Chuyển Đổi Bản Đồ & Camera Gốc (UE3 → Unity 6 URP)

1. **Chuyển đổi tọa độ (`det = +1`, không đảo gương)**:
   - `Unity.x =  UE3.x / 100f`
   - `Unity.y =  UE3.z / 100f`
   - `Unity.z = -UE3.y / 100f`
   - UV glTF (gốc trên-trái) → UV Unity (gốc dưới-trái): `(u, 1 - v)`.
   - Góc Euler: `UnityPitch = -UE3Pitch`, `UnityYaw = UE3Yaw + 90°`.

2. **Camera Gốc (`HOMainPawnCameraActor`)**:
   - **Horizontal FOV**: `36°` → quy đổi động sang Vertical FOV của Unity theo `Camera.HorizontalToVerticalFieldOfView(36f, aspect)` để khung hình khớp 100% trên cả màn hình PC (16:9 / 21:9) và Android.
   - **Hướng nhìn cố định**: `Yaw = -45°` (tương ứng `UE3 Yaw = -135°`), `Pitch` nội suy tuyến tính từ `15°` (zoom gần) → `30°` (zoom xa).
   - **Ngoại Vi & Viện Nghiên Cứu (`ResearchLab`, City ID `201`)**:
     - `PlayerStart`: `(-8.04, 2.681, 10.32)`, `Yaw = 135°`
     - `MinOffset`: `(15, 6, -15)` | `MaxOffset`: `(23, 18, -23)`
     - Cổng dịch chuyển `HT_ZhuCheng_ChuanSongMen`: `(-29.06, 2.68, 5.96)` → sang `CenterCity`
     - 8 NPC cốt truyện (`1002`–`1009`) đứng đúng vị trí `HOQuestNPCPawn`.
   - **Trung Tâm Chủ Thành (`CenterCity`, City ID `202`)**:
     - `PlayerStart`: `(-5.32, -1.070, -7.44)`, `Yaw = 90°`
     - `MinOffset`: `(15, 6, -15)` | `MaxOffset`: `(28, 23, -28)`
     - Cổng dịch chuyển `HT_DaZhuChengChuanSong`: `(-2.46, -0.74, 3.83)` → về `ResearchLab`
     - 23 NPC cốt truyện (`2001`–`2023`) đứng đúng vị trí `HOQuestNPCPawn`.

---

## 3. Kiến Trúc Dự Án Mới (`D:\SourcesPokeMaster`)

```text
D:\SourcesPokeMaster\
├── Assets\                         # Unity 6000.6.10f1 URP Client (Android / PC)
│   ├── Editor\
│   │   └── PokeMasterPhase1Builder.cs
│   └── Game\
│       ├── Characters\             # Protagonist (rigged + anims) & Story NPCs
│       ├── Maps\                   # ResearchLab & CenterCity (Meshes, Materials, Textures, Prefabs)
│       ├── Scenes\                 # ResearchLab.unity, CenterCity.unity
│       └── Scripts\
│           ├── Camera\             # OriginalGameCamera.cs
│           ├── Map\                # MapPortalTrigger.cs, MapSceneLoader.cs, WaterUVScroller.cs
│           ├── Player\             # PlayerMapController.cs
│           └── UI\                 # VirtualJoystickUI.cs, Phase1MapHUD.cs
├── Tools\                          # Pipeline trích xuất tài nguyên (không đóng gói vào APK/PC build)
│   ├── extract_phase1_assets.py
│   └── MapExportData\
├── Server\                         # [Giai đoạn sau] Node.js + Express + WebSocket + MongoDB
└── WebAdmin\                       # [Giai đoạn sau] React + Tailwind CSS Admin Dashboard
```

### Kết nối Database (cho Giai đoạn Server & Web Admin)
- **MongoDB**: `mongodb://127.0.0.1:27017/poke_local_demo`
- **Collections dự kiến**: `users`, `characters`, `pokemons`, `mounts`, `items`, `quests`, `events`, `giftcodes`, `battle_logs`, `reward_histories`.

---

## 4. Trạng Thái & Lộ Trình Các Giai Đoạn

- **Giai đoạn 1 (Đã triển khai)**: Bản đồ `ResearchLab` & `CenterCity`, NPC cốt truyện tại đúng tọa độ, nhân vật chính có xương & animation `Idle_A`/`Run`, Camera `HOMainPawnCameraActor` theo dõi & zoom PC/Android, cổng dịch chuyển 2 chiều.
- **Giai đoạn 2 (Tiếp theo)**: Hệ thống nhân vật, chọn nhân vật khởi đầu (`HT_XuanRenJieMian`), đồng hành Pokemon & Thú cưỡi trên bản đồ.
- **Giai đoạn 3**: Hệ thống chiến đấu theo lượt (Pokemon, kỹ năng, hiệu ứng VFX, âm thanh).
- **Giai đoạn 4**: Hệ thống nhiệm vụ cốt truyện (557 quests), NPC đối thoại, túi đồ.
- **Giai đoạn 5**: Game Server (`Node.js + Express + WebSocket`), MongoDB persistence, và Web Admin (`React + Tailwind CSS`).
