using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PokeMaster.UI
{
    /// <summary>
    /// Procedural 3D Space Stage & Glowing Cyan Holographic Pedestal in Unity 3D world space.
    /// Placed at an isolated world offset (e.g. (500, 500, 500)) and rendered live by Profile3DCameraController:
    /// - Curved 3D Hexagonal Force-Field Wall & Starry Space Dome with glowing cyan top/bottom rim rings
    /// - Double-ring rotating Cyan Holographic Pedestal with upward light beams and floating holographic cubes
    /// - Dedicated 3D Stage Directional + Rim Lighting for the 3D Trainer, Mount, Costume, and Doll models.
    /// </summary>
    public class Profile3DStageController : MonoBehaviour
    {
        private Transform _stageRoot;
        private Transform _pedestalRoot;
        private Transform _turntableRoot;
        private Transform _outerHoloRing;
        private Transform _innerHoloRing;
        private Transform _floatingParticlesRoot;
        private Material _nebulaMat;
        private Material _fogLayer1Mat;
        private Material _fogLayer2Mat;
        private Material _pedestalFlameMat;
        private Profile3DCameraController _cameraCtrl;
        private Profile3DCharacterManager _charMgr;

        public Profile3DCameraController CameraController => _cameraCtrl;
        public Profile3DCharacterManager CharacterManager => _charMgr;

        public void Initialize(
            List<Profile3DCharacterManager.ModelPrefabEntry> modelPrefabs,
            GameObject fallbackProtagPrefab,
            Func<string, Sprite> spriteGetter)
        {
            Build3DStageEnvironment(spriteGetter);

            var camGo = new GameObject("Profile3DStageCamera");
            camGo.transform.SetParent(_stageRoot, false);
            var cam = camGo.AddComponent<Camera>();
            _cameraCtrl = camGo.AddComponent<Profile3DCameraController>();
            _cameraCtrl.Initialize(cam, _pedestalRoot, _turntableRoot);

            _charMgr = gameObject.AddComponent<Profile3DCharacterManager>();
            _charMgr.Initialize(_turntableRoot, modelPrefabs, fallbackProtagPrefab);

            SetStageActive(false);
        }

        public void SetStageActive(bool active)
        {
            if (_stageRoot != null)
                _stageRoot.gameObject.SetActive(active);
        }

        private void Update()
        {
            if (_stageRoot == null || !_stageRoot.gameObject.activeSelf)
                return;

            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            // Rotate strictly around Vector3.up in World space
            if (_outerHoloRing != null)
                _outerHoloRing.Rotate(Vector3.up, 16f * dt, Space.World);
            if (_innerHoloRing != null)
                _innerHoloRing.Rotate(Vector3.up, -24f * dt, Space.World);
            if (_floatingParticlesRoot != null)
            {
                _floatingParticlesRoot.Rotate(Vector3.up, 12f * dt, Space.World);
                float bob = Mathf.Sin(t * 2.0f) * 0.03f;
                _floatingParticlesRoot.localPosition = new Vector3(0f, 0.14f + bob, 0f);
            }

            // Smooth authentic cosmic nebula fog drift behind the hexagonal wall
            ScrollMaterialUv(_nebulaMat, new Vector2(t * 0.008f, 0f));
            ScrollMaterialUv(_fogLayer1Mat, new Vector2(t * 0.018f, t * 0.004f));
            ScrollMaterialUv(_fogLayer2Mat, new Vector2(-t * 0.014f, -t * 0.003f));
            // Gently drift rising blue light plumes horizontally (keep V anchored 0..1 so plumes always rise cleanly from the rim!)
            ScrollMaterialUv(_pedestalFlameMat, new Vector2(t * 0.045f, 0f));
        }

        private static void ScrollMaterialUv(Material mat, Vector2 offset)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseMap")) mat.SetTextureOffset("_BaseMap", offset);
            if (mat.HasProperty("_MainTex")) mat.SetTextureOffset("_MainTex", offset);
        }

        private static Texture2D LoadStageTex(string key)
        {
            var tex = Resources.Load<Texture2D>($"GameData/ProfileStage/{key}");
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Bilinear;
            }
            return tex;
        }

        private void Build3DStageEnvironment(System.Func<string, Sprite> spriteGetter)
        {
            _stageRoot = new GameObject("Profile3DStage_WorldSpace").transform;
            _stageRoot.position = new Vector3(600f, 600f, 600f);

            // 1. Dedicated 3D Stage Lighting
            var keyLightGo = new GameObject("StageKeyLight");
            keyLightGo.transform.SetParent(_stageRoot, false);
            keyLightGo.transform.localRotation = Quaternion.Euler(28f, -25f, 0f);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.98f, 0.99f, 1f);
            keyLight.intensity = 1.15f;
            keyLight.shadows = LightShadows.None;

            var fillLightGo = new GameObject("StageFillLight");
            fillLightGo.transform.SetParent(_stageRoot, false);
            fillLightGo.transform.localRotation = Quaternion.Euler(12f, 35f, 0f);
            var fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.94f, 0.96f, 1f);
            fillLight.intensity = 0.45f;
            fillLight.shadows = LightShadows.None;

            var rimLightGo = new GameObject("PedestalCyanPointLight");
            rimLightGo.transform.SetParent(_stageRoot, false);
            rimLightGo.transform.localPosition = new Vector3(0f, 0.14f, 0.15f);
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.18f, 0.85f, 1f);
            rimLight.range = 4.2f;
            rimLight.intensity = 0.72f;

            // 2. Authentic 3D Curved Space Wall + Cosmic Purple-Blue Nebula Fog + Hexagonal Force-Field (100% Pokedaichien textures!)
            Texture2D starfieldTex = LoadStageTex("stage_starfield");
            Texture2D cosmicNebulaTex = LoadStageTex("stage_cosmic_nebula");
            Texture2D nebulaFogTex = LoadStageTex("stage_nebula_fog");
            Texture2D hexGridTex = LoadStageTex("stage_hex_grid");

            // Layer A: Deep Starry Cosmos Base Wall (TE_DaDiTu_XingKong) — lower height (2.95m) so dark starry ceiling shows above wall just like Reference Image 2!
            var wallGo = new GameObject("CurvedCosmicBaseWall");
            wallGo.transform.SetParent(_stageRoot, false);
            wallGo.transform.localPosition = new Vector3(0f, 0.96f, 2.8f);
            var baseWallMat = CreateUnlitStageMaterial(starfieldTex, new Color(0.45f, 0.58f, 1.0f, 1f), false);
            if (baseWallMat.HasProperty("_BaseMap")) baseWallMat.SetTextureScale("_BaseMap", new Vector2(2.0f, 1.0f));
            wallGo.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.25f, 2.95f, 150f, 64);
            var wallMr = wallGo.AddComponent<MeshRenderer>();
            wallMr.sharedMaterial = baseWallMat;
            wallMr.shadowCastingMode = ShadowCastingMode.Off;

            // Dark Starry Cosmos Ceiling above the Curved Wall (top 16% of screen where Title & Name Bar float!)
            var ceilGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ceilGo.name = "StarrySpaceCeiling";
            Destroy(ceilGo.GetComponent<Collider>());
            ceilGo.transform.SetParent(_stageRoot, false);
            ceilGo.transform.localPosition = new Vector3(0f, 3.6f, 4.2f);
            ceilGo.transform.localScale = new Vector3(26f, 6f, 1f);
            var ceilMat = CreateUnlitStageMaterial(starfieldTex, new Color(0.35f, 0.48f, 0.88f, 1f), false);
            if (ceilMat.HasProperty("_BaseMap")) ceilMat.SetTextureScale("_BaseMap", new Vector2(4f, 1.5f));
            ceilGo.GetComponent<MeshRenderer>().sharedMaterial = ceilMat;

            // Layer B: Cosmic Purple-Blue Nebula Clouds (aerzhousi_xingkong, Additive)
            if (cosmicNebulaTex != null)
            {
                _nebulaMat = CreateUnlitStageMaterial(cosmicNebulaTex, new Color(0.24f, 0.28f, 0.78f, 0.48f), true, true);
                if (_nebulaMat.HasProperty("_BaseMap")) _nebulaMat.SetTextureScale("_BaseMap", new Vector2(1.4f, 1.0f));
                var nebGo = new GameObject("CurvedCosmicNebulaLayer");
                nebGo.transform.SetParent(wallGo.transform, false);
                nebGo.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.18f, 2.92f, 150f, 64);
                var mr = nebGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _nebulaMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Layer C1 & C2: Drifting Purple-Blue Volumetric Mist/Fog behind the Hex Grid (fractalnoise_02, Additive)
            if (nebulaFogTex != null)
            {
                _fogLayer1Mat = CreateUnlitStageMaterial(nebulaFogTex, new Color(0.28f, 0.28f, 0.88f, 0.54f), true, true);
                if (_fogLayer1Mat.HasProperty("_BaseMap")) _fogLayer1Mat.SetTextureScale("_BaseMap", new Vector2(2.0f, 1.1f));
                var fog1Go = new GameObject("CurvedNebulaFogLayer1");
                fog1Go.transform.SetParent(wallGo.transform, false);
                fog1Go.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.12f, 2.90f, 150f, 64);
                fog1Go.AddComponent<MeshRenderer>().sharedMaterial = _fogLayer1Mat;

                _fogLayer2Mat = CreateUnlitStageMaterial(nebulaFogTex, new Color(0.14f, 0.56f, 1.0f, 0.44f), true, true);
                if (_fogLayer2Mat.HasProperty("_BaseMap")) _fogLayer2Mat.SetTextureScale("_BaseMap", new Vector2(1.6f, 1.0f));
                var fog2Go = new GameObject("CurvedNebulaFogLayer2");
                fog2Go.transform.SetParent(wallGo.transform, false);
                fog2Go.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.06f, 2.90f, 150f, 64);
                fog2Go.AddComponent<MeshRenderer>().sharedMaterial = _fogLayer2Mat;
            }

            // Layer D: Authentic Glowing Hexagonal Honeycomb Force-Field (T_FX_chongwujiemian_ca, Additive — soft & luminous like Image 2!)
            if (hexGridTex != null)
            {
                var hexMat = CreateUnlitStageMaterial(hexGridTex, new Color(0.20f, 0.68f, 1.0f, 0.30f), true, true);
                if (hexMat.HasProperty("_BaseMap")) hexMat.SetTextureScale("_BaseMap", new Vector2(4.5f, 1.6f));
                var hexGo = new GameObject("CurvedHexForceFieldOverlay");
                hexGo.transform.SetParent(wallGo.transform, false);
                hexGo.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(8.98f, 2.88f, 150f, 64);
                hexGo.AddComponent<MeshRenderer>().sharedMaterial = hexMat;
            }

            // Top & Bottom Glowing Horizon Rim Arcs on the Curved Wall
            Material rimLineMat = CreateUnlitStageMaterial(null, new Color(0.36f, 0.88f, 1f, 0.95f), true, true);
            var topRimGo = new GameObject("WallTopCyanRim");
            topRimGo.transform.SetParent(wallGo.transform, false);
            topRimGo.transform.localPosition = new Vector3(0f, 1.46f, -0.02f);
            topRimGo.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(8.94f, 0.055f, 150f, 64);
            topRimGo.AddComponent<MeshRenderer>().sharedMaterial = rimLineMat;

            var botRimGo = new GameObject("WallBottomCyanRim");
            botRimGo.transform.SetParent(wallGo.transform, false);
            botRimGo.transform.localPosition = new Vector3(0f, -1.46f, -0.02f);
            botRimGo.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(8.94f, 0.055f, 150f, 64);
            botRimGo.AddComponent<MeshRenderer>().sharedMaterial = rimLineMat;

            // Dark Starry Space Floor (authentic TE_DaDiTu_XingKong)
            var floorGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floorGo.name = "StarrySpaceFloor";
            Destroy(floorGo.GetComponent<Collider>());
            floorGo.transform.SetParent(_stageRoot, false);
            floorGo.transform.localPosition = new Vector3(0f, -0.24f, 1.8f);
            floorGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            floorGo.transform.localScale = new Vector3(24f, 20f, 1f);
            var floorMat = CreateUnlitStageMaterial(starfieldTex, new Color(0.55f, 0.68f, 1f, 1f), false);
            if (floorMat.HasProperty("_BaseMap")) floorMat.SetTextureScale("_BaseMap", new Vector2(4f, 4f));
            floorGo.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // 3. Authentic 3D Holographic Standing Pedestal — 1:1 Inverted-Cone Funnel + 3 Concentric Rings + Rising Blue Light Plumes!
            _pedestalRoot = new GameObject("HoloPedestalRoot").transform;
            _pedestalRoot.SetParent(_stageRoot, false);
            _pedestalRoot.localPosition = Vector3.zero;

            Texture2D pedBandTex = LoadStageTex("stage_pedestal_band");
            Texture2D pedShaftsTex = LoadStageTex("stage_pedestal_shafts");
            Texture2D coreOrbTex = LoadStageTex("stage_core_orb");
            Texture2D ringSharpTex = LoadStageTex("stage_ring_sharp");
            Texture2D ringGlowTex = LoadStageTex("stage_ring_glow");

            var sharpRingMat = CreateUnlitStageMaterial(ringSharpTex, new Color(0.68f, 0.96f, 1f, 1.0f), true, true);
            var glowRingMat = CreateUnlitStageMaterial(ringGlowTex, new Color(0.24f, 0.80f, 1f, 0.95f), true, true);
            var floorRingMat = CreateUnlitStageMaterial(ringSharpTex, new Color(0.32f, 0.74f, 1f, 0.76f), true, true);

            // 3a. Floor Base Plane (Y = -0.22m): outer & inner floor rings + SOLID bright cyan-white center core glow orb (Dot.png)
            CreateHoloDisc("FloorOuterRing", _pedestalRoot, new Vector3(0f, -0.22f, 0f), 2.58f, floorRingMat);
            CreateHoloDisc("FloorInnerRing", _pedestalRoot, new Vector3(0f, -0.215f, 0f), 1.32f, sharpRingMat);
            var coreOrbMat = CreateUnlitStageMaterial(coreOrbTex, new Color(0.42f, 0.90f, 1f, 0.96f), true, true);
            CreateHoloDisc("FloorCenterCoreOrb", _pedestalRoot, new Vector3(0f, -0.205f, 0f), 1.75f, coreOrbMat);
            var coreHotMat = CreateUnlitStageMaterial(coreOrbTex, new Color(0.82f, 0.98f, 1f, 0.85f), true, true);
            CreateHoloDisc("FloorCenterHotCore", _pedestalRoot, new Vector3(0f, -0.195f, 0f), 0.92f, coreHotMat);

            // 3b. SIGNATURE INVERTED TRUNCATED CONE (FUNNEL DISH) using smooth glowing band (T_FX_pingtai_a)
            var outerGroup = new GameObject("OuterHoloFunnelGroup").transform;
            outerGroup.SetParent(_pedestalRoot, false);
            outerGroup.localPosition = new Vector3(0f, -0.22f, 0f);
            _outerHoloRing = outerGroup;

            var funnelMat = CreateUnlitStageMaterial(pedBandTex, new Color(0.20f, 0.72f, 1f, 0.54f), true, true);
            var funnelGo = new GameObject("HoloInvertedConeDish");
            funnelGo.transform.SetParent(outerGroup, false);
            funnelGo.AddComponent<MeshFilter>().sharedMesh = BuildOpenCylinderMesh(0.64f, 1.30f, 0.27f, 64);
            funnelGo.AddComponent<MeshRenderer>().sharedMaterial = funnelMat;

            // Subtle outer vertical glass veil dropping from wide top rim (1.30m) down to outer floor ring (1.28m)
            var outerVeilMat = CreateUnlitStageMaterial(pedBandTex, new Color(0.16f, 0.62f, 1f, 0.30f), true, true);
            var outerVeilGo = new GameObject("HoloOuterVerticalVeil");
            outerVeilGo.transform.SetParent(outerGroup, false);
            outerVeilGo.AddComponent<MeshFilter>().sharedMesh = BuildOpenCylinderMesh(1.28f, 1.30f, 0.27f, 64);
            outerVeilGo.AddComponent<MeshRenderer>().sharedMaterial = outerVeilMat;

            // Wide Outer Top Rim Ring (Y = +0.05m) — luminous double cyan-white rim
            CreateHoloDisc("OuterTopRimSharp", outerGroup, new Vector3(0f, 0.270f, 0f), 2.62f, sharpRingMat);
            CreateHoloDisc("OuterTopRimGlow",  outerGroup, new Vector3(0f, 0.266f, 0f), 2.80f, glowRingMat);

            // 3c. Middle & Inner Concentric Translucent Cyan Glass Cylinders (T_FX_pingtai_a — smooth & luminous!)
            var innerGroup = new GameObject("InnerHoloRingsGroup").transform;
            innerGroup.SetParent(_pedestalRoot, false);
            innerGroup.localPosition = new Vector3(0f, -0.04f, 0f);
            _innerHoloRing = innerGroup;

            var midBandMat = CreateUnlitStageMaterial(pedBandTex, new Color(0.28f, 0.84f, 1f, 0.62f), true, true);
            var midCylGo = new GameObject("MiddleRingCylinder");
            midCylGo.transform.SetParent(innerGroup, false);
            midCylGo.AddComponent<MeshFilter>().sharedMesh = BuildOpenCylinderMesh(0.66f, 0.66f, 0.11f, 48);
            midCylGo.AddComponent<MeshRenderer>().sharedMaterial = midBandMat;
            CreateHoloDisc("MiddleTopRim", innerGroup, new Vector3(0f, 0.110f, 0f), 1.34f, sharpRingMat);
            CreateHoloDisc("MiddleBotRim", innerGroup, new Vector3(0f, 0.002f, 0f), 1.34f, glowRingMat);

            var coreBandMat = CreateUnlitStageMaterial(pedBandTex, new Color(0.46f, 0.94f, 1f, 0.74f), true, true);
            var coreCylGo = new GameObject("InnerCoreCylinder");
            coreCylGo.transform.SetParent(innerGroup, false);
            coreCylGo.AddComponent<MeshFilter>().sharedMesh = BuildOpenCylinderMesh(0.42f, 0.42f, 0.09f, 40);
            coreCylGo.AddComponent<MeshRenderer>().sharedMaterial = coreBandMat;
            CreateHoloDisc("InnerCoreTopRim", innerGroup, new Vector3(0f, 0.090f, 0f), 0.86f, sharpRingMat);
            CreateHoloDisc("InnerCoreGlow",   innerGroup, new Vector3(0f, 0.045f, 0f), 0.96f, glowRingMat);

            // 3d. Smooth Continuous Rising Royal-Blue Light Shafts shooting UP from the rim (T_FX_flareringshaft — ZERO blobby dots!)
            _pedestalFlameMat = CreateUnlitStageMaterial(pedShaftsTex, new Color(0.14f, 0.60f, 1f, 0.76f), true, true);
            if (_pedestalFlameMat.HasProperty("_BaseMap")) _pedestalFlameMat.SetTextureScale("_BaseMap", new Vector2(2.5f, 1.0f));
            var flameGo = new GameObject("HoloRisingFlamesCylinder");
            flameGo.transform.SetParent(_pedestalRoot, false);
            flameGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            flameGo.AddComponent<MeshFilter>().sharedMesh = BuildOpenCylinderMesh(1.24f, 1.40f, 0.62f, 56);
            flameGo.AddComponent<MeshRenderer>().sharedMaterial = _pedestalFlameMat;

            // 3e. Crisp Floating Cyan Square Pixels orbiting from floor to above rim (subtle count matching reference)
            _floatingParticlesRoot = new GameObject("HoloFloatingCubes").transform;
            _floatingParticlesRoot.SetParent(_pedestalRoot, false);
            _floatingParticlesRoot.localPosition = new Vector3(0f, 0.02f, 0f);
            Material cubeParticleMat = CreateUnlitStageMaterial(null, new Color(0.32f, 0.92f, 1f, 0.96f), true, true);

            for (int i = 0; i < 10; i++)
            {
                float ang = i * Mathf.PI * 2f / 10f;
                float rad = (i % 2 == 0) ? 1.28f : 0.78f;
                float h = -0.10f + (i % 4) * 0.10f;
                var pCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pCube.name = $"HoloPixel_{i}";
                Destroy(pCube.GetComponent<Collider>());
                pCube.transform.SetParent(_floatingParticlesRoot, false);
                pCube.transform.localPosition = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
                pCube.transform.localScale = new Vector3(0.044f, 0.048f, 0.010f);
                pCube.transform.LookAt(_pedestalRoot.position + new Vector3(0f, h, -6f));
                pCube.GetComponent<MeshRenderer>().sharedMaterial = cubeParticleMat;
            }

            // 4. 3D Character Turntable (sits cleanly at center of holographic pedestal)
            _turntableRoot = new GameObject("CharacterTurntableRoot").transform;
            _turntableRoot.SetParent(_pedestalRoot, false);
            _turntableRoot.localPosition = Vector3.zero;
        }

        private static Transform CreateHoloDisc(string name, Transform parent, Vector3 localPos, float diameter, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(diameter, diameter, 1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        private static Mesh BuildCurvedWallMesh(float radius, float height, float arcDegrees, int segments)
        {
            var mesh = new Mesh { name = "CurvedHexWall" };
            var verts = new Vector3[(segments + 1) * 2];
            var uvs = new Vector2[(segments + 1) * 2];
            var tris = new int[segments * 6];

            float halfArc = arcDegrees * 0.5f * Mathf.Deg2Rad;
            float halfH = height * 0.5f;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float a = Mathf.Lerp(-halfArc, halfArc, t);
                float x = Mathf.Sin(a) * radius;
                float z = Mathf.Cos(a) * radius - radius;

                verts[i * 2 + 0] = new Vector3(x, -halfH, z);
                verts[i * 2 + 1] = new Vector3(x, halfH, z);
                uvs[i * 2 + 0] = new Vector2(t * 3f, 0f);
                uvs[i * 2 + 1] = new Vector2(t * 3f, 1f);

                if (i < segments)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti + 0] = b;
                    tris[ti + 1] = b + 1;
                    tris[ti + 2] = b + 2;
                    tris[ti + 3] = b + 2;
                    tris[ti + 4] = b + 1;
                    tris[ti + 5] = b + 3;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh BuildOpenCylinderMesh(float bottomRadius, float topRadius, float height, int segments)
        {
            var mesh = new Mesh { name = "HoloLightCylinder" };
            var verts = new Vector3[(segments + 1) * 2];
            var uvs = new Vector2[(segments + 1) * 2];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float a = t * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);

                verts[i * 2 + 0] = new Vector3(c * bottomRadius, 0f, s * bottomRadius);
                verts[i * 2 + 1] = new Vector3(c * topRadius, height, s * topRadius);
                uvs[i * 2 + 0] = new Vector2(t * 4f, 0f);
                uvs[i * 2 + 1] = new Vector2(t * 4f, 1f);

                if (i < segments)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti + 0] = b;
                    tris[ti + 1] = b + 1;
                    tris[ti + 2] = b + 2;
                    tris[ti + 3] = b + 2;
                    tris[ti + 4] = b + 1;
                    tris[ti + 5] = b + 3;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Texture2D CreateHexSpaceWallTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                // Deep navy-indigo cosmos: #040818 at edges, rich deep blue/purple nebula in center
                // Noticeable glowing cyan horizon near the bottom (v ~ 0.15) and top (v ~ 0.88)
                float edgeRim = Mathf.Exp(-Mathf.Pow((v - 0.14f) * 16f, 2f)) * 0.45f +
                               Mathf.Exp(-Mathf.Pow((v - 0.88f) * 16f, 2f)) * 0.35f;

                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    // Cosmic space clouds / nebula
                    float n1 = 0.5f + 0.5f * Mathf.Sin(u * 8.28f + v * 3.4f) * Mathf.Cos(u * 4.14f - v * 2.8f);
                    float n2 = 0.5f + 0.5f * Mathf.Sin(u * 14.5f - v * 6.2f) * Mathf.Sin(u * 6.28f + v * 5.1f);
                    float nebula = (n1 * 0.65f + n2 * 0.35f);

                    // Authentic hex honeycomb grid (smaller, finer hexagons)
                    float hx = x * 0.082f;
                    float hy = y * 0.082f;
                    float hexLine = SampleHexGridBorder(hx, hy);

                    // Deep space colors matching Image 1:
                    // Dark navy #04091A -> Deep Royal Purple/Blue #0C1A4A -> Nebula Shimmer #183578
                    Color cosmosDark = new Color(0.015f, 0.04f, 0.11f, 1f);
                    Color cosmosMid  = new Color(0.04f, 0.10f, 0.28f, 1f);
                    Color cosmosHigh = new Color(0.08f, 0.22f, 0.52f, 1f);

                    Color baseCol = Color.Lerp(cosmosDark, cosmosMid, nebula);
                    baseCol = Color.Lerp(baseCol, cosmosHigh, nebula * nebula * 0.7f);

                    // Honeycomb grid shimmer - organic hex forcefield fading into the nebula
                    float hexAlpha = (0.06f + 0.16f * nebula + 0.35f * edgeRim);
                    Color hexCol = new Color(0.18f, 0.65f, 0.95f, 0f);
                    baseCol += hexCol * (hexLine * hexAlpha);

                    // Cyan horizon rim glow
                    baseCol += new Color(0.15f, 0.55f, 0.95f, 0f) * edgeRim;

                    // Fine twinkling stars in cosmos
                    int hash = ((x * 73856093) ^ (y * 19349663)) & 0xFFFF;
                    if (hash < 42)
                    {
                        float starBright = (hash < 12) ? 0.95f : 0.60f;
                        baseCol = Color.Lerp(baseCol, new Color(0.85f, 0.95f, 1f, 1f), starBright);
                    }

                    pixels[y * w + x] = baseCol;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static float SampleHexGridBorder(float u, float v)
        {
            const float s = 1.7320508f; // sqrt(3)
            float qx = Mathf.Abs((u % s) - s * 0.5f);
            float qy = Mathf.Abs((v % 1.5f) - 0.75f);
            float d = Mathf.Max(qx * 0.866025f + qy * 0.5f, qy) - 0.46f;
            return Mathf.Clamp01(1f - Mathf.Abs(d) * 22f);
        }

        private static Texture2D CreateStarryFloorTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y - h * 0.5f) / (h * 0.5f);
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - w * 0.5f) / (w * 0.5f);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float centerGlow = Mathf.Clamp01(1f - r * 1.05f);
                    // Deep starry cosmos floor
                    Color c = Color.Lerp(
                        new Color(0.008f, 0.02f, 0.06f, 1f),
                        new Color(0.025f, 0.08f, 0.22f, 1f),
                        centerGlow * centerGlow);
                    int hash = ((x * 19349663) ^ (y * 83492791)) & 0xFFFF;
                    if (hash < 32)
                        c += new Color(0.65f, 0.88f, 1f, 0f) * ((hash < 8) ? 0.9f : 0.55f);
                    pixels[y * w + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateHologramDiscTexture(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 1f)
                    {
                        pixels[y * sz + x] = Color.clear;
                        continue;
                    }

                    // Authentic double concentric glowing cyan rings from Image 1:
                    // 1. Crisp outer rim at r ~ 0.94
                    float outerRim = Mathf.Exp(-Mathf.Pow((r - 0.93f) * 36f, 2f)) * 1.0f;
                    // 2. Secondary sharp ring at r ~ 0.84
                    float midRim1 = Mathf.Exp(-Mathf.Pow((r - 0.83f) * 42f, 2f)) * 0.75f;
                    // 3. Inner glowing ring at r ~ 0.56
                    float midRim2 = Mathf.Exp(-Mathf.Pow((r - 0.55f) * 30f, 2f)) * 0.90f;
                    // 4. Soft inner halo at r ~ 0.35
                    float innerHalo = Mathf.Exp(-Mathf.Pow((r - 0.35f) * 20f, 2f)) * 0.45f;
                    // 5. Tech ticks along ring
                    float ang = Mathf.Atan2(dy, dx);
                    float tick = (r > 0.85f && r < 0.91f && Mathf.Sin(ang * 24f) > 0.45f) ? 0.40f : 0f;

                    float glow = outerRim + midRim1 + midRim2 + innerHalo + tick;
                    float a = Mathf.Clamp01(glow);

                    Color col = Color.Lerp(
                        new Color(0.15f, 0.68f, 1f, a),
                        new Color(0.75f, 0.98f, 1f, a),
                        outerRim * 0.8f + midRim2 * 0.6f);

                    pixels[y * sz + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateUpwardBeamTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                // Soft upward light rays fading out smoothly with height
                float verticalFade = Mathf.Pow(1f - v, 2.2f);
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float streak = 0.35f + 0.65f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(u * Mathf.PI * 12f)), 2.5f);
                    float a = verticalFade * streak * 0.55f;
                    pixels[y * w + x] = new Color(0.35f, 0.90f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Material CreateUnlitStageMaterial(Texture2D tex, Color color, bool transparent, bool additive = false)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided
            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (additive)
                {
                    // Additive blending: SrcAlpha + One for luminous glowing energy without darkening!
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
                }
                else
                {
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                }
                // Critical for RenderTexture: keep destination alpha = 1 (Zero*srcA + One*dstA)
                // so semi-transparent hologram rings NEVER punch holes in the RenderTexture alpha channel!
                if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
                if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (additive)
                    mat.EnableKeyword("_ALPHABLEND_ON");
            }
            return mat;
        }
    }
}
