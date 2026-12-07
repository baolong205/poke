using System;
using System.Collections.Generic;
using UnityEngine;

namespace PokeMaster.UI
{
    /// <summary>
    /// Live 3D Showcase Stage for the 1:1 Authentic Team Window (DuiWu):
    /// - Authentic DM_DuiWu_BeiJing futuristic dark blue grid backdrop
    /// - 3 side-by-side authentic holographic 3-ring inverted-cone blue pedestals
    /// - Live 3D Pokémon models on occupied slots
    /// - Golden vertical rising light beams & sparkles over the selected pedestal when adding/swapping (Reference Image 2)
    /// </summary>
    public class Team3DStageController : MonoBehaviour
    {
        public RenderTexture StageRenderTexture { get; private set; }

        private const int StageLayer = 30;
        private static readonly Vector3 StageOrigin = new Vector3(-260f, -60f, 0f);
        // Projects to exact screen X = -585, 0, +585 at FOV=34, z=-7.85 (1920x1080)
        private static readonly float[] PedestalX = { -2.60f, 0f, 2.60f };

        private Camera _stageCam;
        private Transform _stageRoot;
        private readonly Transform[] _pedestalRoots = new Transform[3];
        private readonly Transform[] _modelSlots = new Transform[3];
        private readonly GameObject[] _activeModels = new GameObject[3];
        private readonly string[] _activeModelKeys = new string[3];
        private readonly GameObject[] _goldBeamRoots = new GameObject[3];

        private readonly List<Transform> _rotatingRings = new List<Transform>();
        private readonly List<Material> _shaftMaterials = new List<Material>();
        private readonly List<Transform> _goldBeamStrips = new List<Transform>();
        private readonly List<(Transform tr, float baseX, float baseZ, float speed, float phase, float maxH)> _particles =
            new List<(Transform, float, float, float, float, float)>();
        private readonly List<(Transform tr, int slotIdx, float baseX, float baseZ, float speed, float phase)> _goldSparkles =
            new List<(Transform, int, float, float, float, float)>();

        private int _highlightedSlot = -1;
        private bool _initialized;

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            StageRenderTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 2,
                filterMode = FilterMode.Bilinear,
                name = "Team3DStageRT"
            };
            StageRenderTexture.Create();

            var rootGo = new GameObject("Team3DStageRoot");
            rootGo.transform.position = StageOrigin;
            _stageRoot = rootGo.transform;

            // Camera framing all 3 side-by-side pedestals exactly like Reference Images 1 & 2
            var camGo = new GameObject("TeamStageCamera");
            camGo.transform.SetParent(_stageRoot, false);
            camGo.transform.localPosition = new Vector3(0f, 2.15f, -7.85f);
            camGo.transform.localRotation = Quaternion.Euler(10.5f, 0f, 0f);
            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0.01f, 0.03f, 0.08f, 1f);
            _stageCam.fieldOfView = 34f;
            _stageCam.nearClipPlane = 0.2f;
            _stageCam.farClipPlane = 60f;
            _stageCam.cullingMask = 1 << StageLayer;
            _stageCam.targetTexture = StageRenderTexture;

            // Studio Lighting for 3D Pokémon
            var keyGo = new GameObject("TeamKeyLight");
            keyGo.transform.SetParent(_stageRoot, false);
            keyGo.transform.localRotation = Quaternion.Euler(34f, -24f, 0f);
            var keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.95f, 0.98f, 1f);
            keyLight.intensity = 1.25f;
            keyLight.cullingMask = 1 << StageLayer;

            var rimGo = new GameObject("TeamRimLight");
            rimGo.transform.SetParent(_stageRoot, false);
            rimGo.transform.localRotation = Quaternion.Euler(20f, 145f, 0f);
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.45f, 0.85f, 1f);
            rimLight.intensity = 0.85f;
            rimLight.cullingMask = 1 << StageLayer;

            BuildBackdrop();
            for (int i = 0; i < 3; i++)
                BuildPedestal(i, PedestalX[i]);

            SetStageActive(false);
        }

        public void SetStageActive(bool active)
        {
            if (_stageRoot != null)
                _stageRoot.gameObject.SetActive(active);
        }

        public void SetHighlightedSlot(int slotIdx)
        {
            _highlightedSlot = slotIdx;
            for (int i = 0; i < 3; i++)
            {
                if (_goldBeamRoots[i] != null)
                    _goldBeamRoots[i].SetActive(i == _highlightedSlot);
            }
        }

        public void SetSlotModel(int slotIdx, string modelKey, string rarity = "", string[] elements = null)
        {
            if (slotIdx < 0 || slotIdx >= 3) return;
            if (string.Equals(_activeModelKeys[slotIdx], modelKey, StringComparison.Ordinal))
                return;

            _activeModelKeys[slotIdx] = modelKey;
            if (_activeModels[slotIdx] != null)
            {
                Destroy(_activeModels[slotIdx]);
                _activeModels[slotIdx] = null;
            }

            if (string.IsNullOrEmpty(modelKey) || _modelSlots[slotIdx] == null)
                return;

            var pdxStage = Pokedex3DStageController.Instance ?? FindAnyObjectByType<Pokedex3DStageController>();
            if (pdxStage != null)
            {
                var inst = pdxStage.LoadPokemonIntoExternalParent(modelKey, _modelSlots[slotIdx], StageLayer, rarity, elements, 0.90f);
                if (inst != null)
                {
                    _modelSlots[slotIdx].localRotation = Quaternion.Euler(0f, -18f, 0f);
                    _activeModels[slotIdx] = inst;
                }
            }
        }

        private void Update()
        {
            if (!_initialized || _stageRoot == null || !_stageRoot.gameObject.activeSelf)
                return;

            float t = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < _rotatingRings.Count; i++)
            {
                if (_rotatingRings[i] != null)
                    _rotatingRings[i].Rotate(Vector3.up, (i % 2 == 0 ? 18f : -14f) * dt, Space.World);
            }

            for (int i = 0; i < _shaftMaterials.Count; i++)
            {
                if (_shaftMaterials[i] != null)
                    _shaftMaterials[i].mainTextureOffset = new Vector2(t * 0.08f, -t * 0.35f);
            }

            for (int i = 0; i < _particles.Count; i++)
            {
                var p = _particles[i];
                if (p.tr == null) continue;
                float frac = Mathf.Repeat(t * p.speed + p.phase, 1f);
                p.tr.localPosition = new Vector3(p.baseX, 0.06f + frac * p.maxH, p.baseZ);
                float sc = Mathf.Sin(frac * Mathf.PI) * 0.085f;
                p.tr.localScale = new Vector3(sc, sc * 1.4f, sc);
            }

            if (_highlightedSlot >= 0)
            {
                for (int i = 0; i < _goldSparkles.Count; i++)
                {
                    var sp = _goldSparkles[i];
                    if (sp.slotIdx != _highlightedSlot || sp.tr == null) continue;
                    float frac = Mathf.Repeat(t * sp.speed + sp.phase, 1f);
                    sp.tr.localPosition = new Vector3(sp.baseX, 0.25f + frac * 3.6f, sp.baseZ);
                    float sc = Mathf.Sin(frac * Mathf.PI) * 0.22f;
                    sp.tr.localScale = Vector3.one * sc;
                }
            }
        }

        private void BuildBackdrop()
        {
            // 100% Authentic Pokedaichien dark blue futuristic grid background (1570070444.jpg -> team_stage_grid_bg.png)
            var bgTex = LoadTex("GameData/Team/team_stage_grid_bg");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default");

            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.name = "TeamGridBackdrop";
            wall.transform.SetParent(_stageRoot, false);
            wall.transform.localPosition = new Vector3(0f, 1.45f, 4.8f);
            wall.transform.localScale = new Vector3(18.2f, 10.4f, 1f);
            Destroy(wall.GetComponent<Collider>());

            var wallMat = new Material(unlitShader);
            if (bgTex != null)
            {
                bgTex.wrapMode = TextureWrapMode.Clamp;
                if (wallMat.HasProperty("_BaseMap")) wallMat.SetTexture("_BaseMap", bgTex);
                if (wallMat.HasProperty("_MainTex")) wallMat.SetTexture("_MainTex", bgTex);
            }
            if (wallMat.HasProperty("_BaseColor")) wallMat.SetColor("_BaseColor", new Color(0.82f, 0.92f, 1f, 1f));
            if (wallMat.HasProperty("_Color")) wallMat.SetColor("_Color", new Color(0.82f, 0.92f, 1f, 1f));
            wall.GetComponent<Renderer>().sharedMaterial = wallMat;
            SetLayerRecursive(wall, StageLayer);
        }

        private void BuildPedestal(int idx, float posX)
        {
            var root = new GameObject($"TeamPedestal_{idx}");
            root.transform.SetParent(_stageRoot, false);
            root.transform.localPosition = new Vector3(posX, -0.06f, 0f);
            _pedestalRoots[idx] = root.transform;

            var bandTex = LoadTex("GameData/ProfileStage/stage_pedestal_band");
            var shaftTex = LoadTex("GameData/ProfileStage/stage_pedestal_shafts");
            var coreTex = LoadTex("GameData/ProfileStage/stage_core_orb");
            var ringSharpTex = LoadTex("GameData/ProfileStage/stage_ring_sharp");
            var ringGlowTex = LoadTex("GameData/ProfileStage/stage_ring_glow");
            var starTex = LoadTex("GameData/Activities/act_vfx_star");

            // 1. Bottom outer reflection ring (flat horizontal, crisp elliptical look matching Reference Image 1)
            CreateRingQuad(root.transform, "OuterBaseRing", ringSharpTex, new Vector3(0f, -0.10f, 0f), 2.18f, new Color(0.22f, 0.72f, 1f, 0.65f), false);
            CreateRingQuad(root.transform, "OuterBaseGlow", ringGlowTex, new Vector3(0f, -0.09f, 0f), 2.38f, new Color(0.10f, 0.48f, 1f, 0.38f), false);

            // 2. Translucent cyan glass rim dish (subtle & luminous, never heavy/dark)
            var coneMesh = CreateTaperedCylinderMesh(0.76f, 1.08f, 0.16f, 48);
            var coneGo = CreateMeshObject(root.transform, "GlassFunnel", coneMesh, new Vector3(0f, -0.01f, 0f), bandTex, new Color(0.32f, 0.88f, 1f, 0.58f));
            _rotatingRings.Add(coneGo.transform);

            // 3. Top outer sharp rim ring
            CreateRingQuad(root.transform, "OuterTopRim", ringSharpTex, new Vector3(0f, 0.08f, 0f), 2.22f, new Color(0.65f, 0.98f, 1f, 0.92f), true);

            // 4. Middle & Inner concentric glowing glass rims
            var midMesh = CreateTaperedCylinderMesh(0.62f, 0.65f, 0.10f, 40);
            CreateMeshObject(root.transform, "MidBand", midMesh, new Vector3(0f, 0.06f, 0f), bandTex, new Color(0.42f, 0.94f, 1f, 0.65f));
            CreateRingQuad(root.transform, "MidTopRim", ringSharpTex, new Vector3(0f, 0.11f, 0f), 1.34f, new Color(0.76f, 0.99f, 1f, 0.90f), true);

            // 5. Solid bright cyan-white core orb
            CreateRingQuad(root.transform, "CoreOrb", coreTex ?? ringGlowTex, new Vector3(0f, 0.04f, 0f), 1.68f, new Color(0.55f, 0.94f, 1f, 0.88f), false);

            // 6. Smooth rising blue light aura shafts around the rim (authentic T_FX_flareringshaft)
            var shaftMesh = CreateTaperedCylinderMesh(0.94f, 1.06f, 0.62f, 40);
            var shaftGo = CreateMeshObject(root.transform, "BlueLightShafts", shaftMesh, new Vector3(0f, 0.32f, 0f), shaftTex, new Color(0.20f, 0.68f, 1f, 0.45f));
            var shaftMat = shaftGo.GetComponent<Renderer>().sharedMaterial;
            if (shaftMat != null)
            {
                shaftMat.mainTextureScale = new Vector2(3f, 1f);
                _shaftMaterials.Add(shaftMat);
            }

            // 8. Golden vertical light beams & sparkles (active ONLY when pedestal is selected in Reference Image 2!)
            var goldRoot = new GameObject($"GoldSelectionBeams_{idx}");
            goldRoot.transform.SetParent(root.transform, false);
            _goldBeamRoots[idx] = goldRoot;

            var goldBeamMat = CreateAdditiveMat(shaftTex, new Color(1f, 0.68f, 0.24f, 0.78f));
            goldBeamMat.mainTextureScale = new Vector2(1f, 1f);
            float[] beamXs = { -0.78f, -0.42f, -0.10f, 0.22f, 0.56f, 0.82f };
            float[] beamWs = { 0.30f, 0.42f, 0.36f, 0.44f, 0.38f, 0.28f };
            for (int b = 0; b < beamXs.Length; b++)
            {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Quad);
                strip.name = $"GoldBeam_{b}";
                strip.transform.SetParent(goldRoot.transform, false);
                strip.transform.localPosition = new Vector3(beamXs[b], 2.35f, (b % 2 == 0) ? -0.15f : 0.15f);
                strip.transform.localScale = new Vector3(beamWs[b], 4.8f, 1f);
                Destroy(strip.GetComponent<Collider>());
                strip.GetComponent<Renderer>().sharedMaterial = goldBeamMat;
                SetLayerRecursive(strip, StageLayer);
                _goldBeamStrips.Add(strip.transform);
            }

            var goldStarMat = CreateAdditiveMat(starTex ?? coreTex, new Color(1f, 0.88f, 0.45f, 0.95f));
            for (int s = 0; s < 14; s++)
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sp.name = $"GoldStar_{s}";
                sp.transform.SetParent(goldRoot.transform, false);
                Destroy(sp.GetComponent<Collider>());
                sp.GetComponent<Renderer>().sharedMaterial = goldStarMat;
                SetLayerRecursive(sp, StageLayer);
                float bx = -0.82f + (s / 13f) * 1.64f;
                float bz = ((s % 3) - 1) * 0.24f;
                _goldSparkles.Add((sp.transform, idx, bx, bz, 0.28f + (s % 5) * 0.07f, s * 0.13f));
            }
            goldRoot.SetActive(false);

            // 9. Pokémon 3D Model Slot
            var slotGo = new GameObject($"PokemonModelSlot_{idx}");
            slotGo.transform.SetParent(root.transform, false);
            slotGo.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            _modelSlots[idx] = slotGo.transform;
        }

        private GameObject CreateRingQuad(Transform parent, string name, Texture2D tex, Vector3 localPos, float size, Color tint, bool rotate)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(size, size, 1f);
            Destroy(q.GetComponent<Collider>());
            q.GetComponent<Renderer>().sharedMaterial = CreateAdditiveMat(tex, tint);
            SetLayerRecursive(q, StageLayer);
            if (rotate) _rotatingRings.Add(q.transform);
            return q;
        }

        private GameObject CreateMeshObject(Transform parent, string name, Mesh mesh, Vector3 localPos, Texture2D tex, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = CreateAdditiveMat(tex, tint);
            SetLayerRecursive(go, StageLayer);
            return go;
        }

        private static Material CreateAdditiveMat(Texture2D tex, Color tint)
        {
            var sh = Shader.Find("PokeMaster/UIAdditive")
                ?? Shader.Find("Legacy Shaders/Particles/Additive")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                mat.mainTexture = tex;
            }
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            return mat;
        }

        private static Mesh CreateTaperedCylinderMesh(float bottomRadius, float topRadius, float height, int segments)
        {
            var mesh = new Mesh();
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segments * 12];
            float halfH = height * 0.5f;

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                verts[i * 2] = new Vector3(c * bottomRadius, -halfH, s * bottomRadius);
                verts[i * 2 + 1] = new Vector3(c * topRadius, halfH, s * topRadius);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
                tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i2;
                tris[ti++] = i1; tris[ti++] = i3; tris[ti++] = i2;
                // Backface for translucent glass visibility
                tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Texture2D LoadTex(string resPath)
        {
            var tex = Resources.Load<Texture2D>(resPath);
#if UNITY_EDITOR
            if (tex == null)
                tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/{resPath}.png");
#endif
            return tex;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }

        private void OnDestroy()
        {
            if (StageRenderTexture != null)
            {
                StageRenderTexture.Release();
                Destroy(StageRenderTexture);
            }
            if (_stageRoot != null)
                Destroy(_stageRoot.gameObject);
        }
    }
}
