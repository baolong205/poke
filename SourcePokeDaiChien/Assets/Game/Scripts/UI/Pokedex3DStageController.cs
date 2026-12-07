using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace PokeMaster.UI
{
    /// <summary>
    /// Dedicated 3D Holographic Space Stage & Runtime PMOD Skeletal Model Loader for the PokéDex UI.
    /// - Reproduces the exact indigo-purple hexagonal force-field wall, starry cosmos floor,
    ///   and double-ring cyan holographic pedestal on the left-center of the PokéDex screen.
    /// - Loads any Pokémon's rigged 3D model + embedded texture + Idle_A skeletal animation
    ///   from Assets/Resources/Pokedex/Models/<modelKey>.bytes on demand and caches it cleanly.
    /// </summary>
    public class Pokedex3DStageController : MonoBehaviour
    {
        private class AnimTrackData
        {
            public Transform target;
            public byte pathType; // 0 = pos, 1 = rot, 2 = scale
            public float[] times;
            public Vector3[] vecValues;
            public Quaternion[] quatValues;
        }

        private class SpawnedPokemon3D
        {
            public GameObject root;
            public float animDuration;
            public List<AnimTrackData> tracks = new List<AnimTrackData>();
            public List<ParticleSystem> vfxSystems = new List<ParticleSystem>();
        }

        private Transform _stageRoot;
        private Transform _pedestalRoot;
        private Transform _turntableRoot;
        private Transform _upperHoloDisc;
        private Transform _lowerHoloDisc;
        private Transform _floatingParticlesRoot;
        private Material _nebulaMat;
        private Material _fogLayer1Mat;
        private Material _fogLayer2Mat;
        private Material _pedestalShaftMat;
        private Light _pedestalLight;
        private Camera _stageCamera;
        private RenderTexture _renderTexture;

        private readonly Dictionary<string, SpawnedPokemon3D> _modelCache =
            new Dictionary<string, SpawnedPokemon3D>(StringComparer.OrdinalIgnoreCase);

        private SpawnedPokemon3D _activePokemon;
        private float _currentYaw = -28f;
        private float _animTime;

        // Camera framing matching media_1795685480522_76c42c11.jpg:
        // Camera is shifted +0.90m to the right so the Pedestal & 3D Pokémon appear at left-center!
        private Vector3 _camOffset = new Vector3(0.90f, 1.70f, -6.32f);
        private Vector3 _lookOffset = new Vector3(0.90f, 0.86f, 0f);
        private const float DefaultFov = 30f;

        public static Pokedex3DStageController Instance { get; private set; }
        public RenderTexture StageRenderTexture => _renderTexture;

        public void Initialize()
        {
            Instance = this;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnAnySceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnAnySceneLoaded;
            BuildStageEnvironment();
            EnsureRenderTexture();
            SetStageActive(false);
        }

        private void OnAnySceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            DestroyForeignStageRoots();
        }

        private void DestroyForeignStageRoots()
        {
            GameObject myRoot = _stageRoot != null ? _stageRoot.gameObject : null;
            int scnCount = UnityEngine.SceneManagement.SceneManager.sceneCount;
            for (int s = 0; s < scnCount; s++)
            {
                var scn = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
                if (!scn.IsValid() || !scn.isLoaded) continue;
                var roots = scn.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    var go = roots[i];
                    if (go != null && go != myRoot && go.name == "Pokedex3DStage_WorldSpace")
                        SafeDestroy(go);
                }
            }
        }

        public void SetStageActive(bool active)
        {
            if (_stageRoot != null)
                _stageRoot.gameObject.SetActive(active);
            if (active)
                EnsureRenderTexture();
        }

        public void ResetTurntableYaw(float yaw = -28f)
        {
            _currentYaw = yaw;
            ApplyTurntableRotation();
        }

        public void RotateTurntable(float deltaDegrees)
        {
            // Drag left (delta < 0) -> moves view/model left; drag right (delta > 0) -> moves right
            _currentYaw = (_currentYaw + deltaDegrees) % 360f;
            ApplyTurntableRotation();
        }

        private void ApplyTurntableRotation()
        {
            if (_turntableRoot != null)
                _turntableRoot.localRotation = Quaternion.Euler(0f, _currentYaw, 0f);
        }

        public bool ShowPokemonModel(string modelKey, string rarity = "", string[] elements = null, string baseTier = "")
        {
            if (_turntableRoot == null)
                return false;

            DestroyForeignStageRoots();

            // Guarantee EVERY previously spawned Pokémon on the turntable is deactivated so two models can NEVER overlap!
            for (int c = 0; c < _turntableRoot.childCount; c++)
            {
                Transform child = _turntableRoot.GetChild(c);
                if (child != null && child.gameObject.activeSelf)
                    child.gameObject.SetActive(false);
            }
            _activePokemon = null;

            if (string.IsNullOrEmpty(modelKey))
                return false;

            UpdateStagePedestalLighting(modelKey, rarity, baseTier);

            string cacheKey = $"{modelKey}|{rarity}|{baseTier}";
            if (!_modelCache.TryGetValue(cacheKey, out var entry) || entry == null || entry.root == null)
            {
                entry = LoadPmodFromResources(modelKey, rarity, elements, baseTier);
                if (entry != null)
                    _modelCache[cacheKey] = entry;
            }

            _activePokemon = entry;
            _animTime = 0f;

            if (_activePokemon != null && _activePokemon.root != null)
            {
                _activePokemon.root.SetActive(true);
                EvaluateAnimation(_activePokemon, 0f);
                PokedexVFXRuntime.PrewarmAndPlay(_activePokemon.root, _activePokemon.vfxSystems);
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (_stageRoot == null || !_stageRoot.gameObject.activeSelf)
                return;

            EnsureRenderTexture();
            float dt = Time.unscaledDeltaTime;

            if (_upperHoloDisc != null)
                _upperHoloDisc.Rotate(Vector3.up, 11f * dt, Space.World);
            if (_lowerHoloDisc != null)
                _lowerHoloDisc.Rotate(Vector3.up, -16f * dt, Space.World);
            float t = Time.unscaledTime;
            if (_floatingParticlesRoot != null)
            {
                _floatingParticlesRoot.Rotate(Vector3.up, 10f * dt, Space.World);
                _floatingParticlesRoot.localPosition = new Vector3(0f, 0.02f + Mathf.Sin(t * 2f) * 0.025f, 0f);
            }
            ScrollUv(_nebulaMat, new Vector2(t * 0.008f, 0f));
            ScrollUv(_fogLayer1Mat, new Vector2(t * 0.016f, t * 0.003f));
            ScrollUv(_fogLayer2Mat, new Vector2(-t * 0.013f, -t * 0.003f));
            ScrollUv(_pedestalShaftMat, new Vector2(t * 0.042f, 0f));
            if (_floatingParticlesRoot != null)
            {
                _floatingParticlesRoot.Rotate(Vector3.up, 14f * dt, Space.World);
                float bob = Mathf.Sin(Time.unscaledTime * 2.2f) * 0.025f;
                _floatingParticlesRoot.localPosition = new Vector3(0f, 0.12f + bob, 0f);
            }

            if (_activePokemon != null && _activePokemon.root != null && _activePokemon.animDuration > 0.01f)
            {
                _animTime = (_animTime + dt) % _activePokemon.animDuration;
                EvaluateAnimation(_activePokemon, _animTime);
            }
        }

        public GameObject LoadPokemonIntoExternalParent(string modelKey, Transform targetParent, int layer, string rarity = "", string[] elements = null, float scaleMul = 0.84f)
        {
            if (string.IsNullOrEmpty(modelKey) || targetParent == null)
                return null;

            var entry = LoadPmodFromResources(modelKey, rarity, elements, "");
            if (entry == null || entry.root == null)
                return null;

            entry.root.transform.SetParent(targetParent, false);
            entry.root.transform.localScale *= scaleMul;
            entry.root.transform.localPosition *= scaleMul;
            entry.root.SetActive(true);
            SetLayerRecursiveInternal(entry.root, layer);
            EvaluateAnimation(entry, 0f);
            PokedexVFXRuntime.PrewarmAndPlay(entry.root, entry.vfxSystems);

            if (entry.animDuration > 0.01f && entry.tracks != null && entry.tracks.Count > 0)
            {
                var driver = entry.root.AddComponent<ExternalPokemonAnimDriver>();
                driver.Bind(entry);
            }
            return entry.root;
        }

        private static void SetLayerRecursiveInternal(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursiveInternal(t.GetChild(i).gameObject, layer);
        }

        private class ExternalPokemonAnimDriver : MonoBehaviour
        {
            private SpawnedPokemon3D _entry;
            private float _t;

            public void Bind(SpawnedPokemon3D entry) { _entry = entry; _t = 0f; }

            private void Update()
            {
                if (_entry == null || _entry.animDuration <= 0.01f) return;
                _t = (_t + Time.unscaledDeltaTime) % _entry.animDuration;
                EvaluateAnimation(_entry, _t);
            }
        }

        private static void EvaluateAnimation(SpawnedPokemon3D p, float t)
        {
            if (p == null || p.tracks == null) return;
            for (int i = 0; i < p.tracks.Count; i++)
            {
                var tr = p.tracks[i];
                if (tr.target == null || tr.times == null || tr.times.Length == 0)
                    continue;

                int n = tr.times.Length;
                if (n == 1 || t <= tr.times[0])
                {
                    ApplyTrackSample(tr, 0, 0, 0f);
                    continue;
                }
                if (t >= tr.times[n - 1])
                {
                    ApplyTrackSample(tr, n - 1, n - 1, 0f);
                    continue;
                }

                int lo = 0;
                int hi = n - 1;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) >> 1;
                    if (tr.times[mid] <= t) lo = mid;
                    else hi = mid;
                }
                float span = tr.times[hi] - tr.times[lo];
                float frac = span > 1e-5f ? Mathf.Clamp01((t - tr.times[lo]) / span) : 0f;
                ApplyTrackSample(tr, lo, hi, frac);
            }
        }

        private static void ApplyTrackSample(AnimTrackData tr, int i0, int i1, float frac)
        {
            if (tr.pathType == 0)
            {
                tr.target.localPosition = frac <= 0f
                    ? tr.vecValues[i0]
                    : Vector3.LerpUnclamped(tr.vecValues[i0], tr.vecValues[i1], frac);
            }
            else if (tr.pathType == 1)
            {
                tr.target.localRotation = frac <= 0f
                    ? tr.quatValues[i0]
                    : Quaternion.SlerpUnclamped(tr.quatValues[i0], tr.quatValues[i1], frac);
            }
            else if (tr.pathType == 2)
            {
                tr.target.localScale = frac <= 0f
                    ? tr.vecValues[i0]
                    : Vector3.LerpUnclamped(tr.vecValues[i0], tr.vecValues[i1], frac);
            }
        }

        private void UpdateStagePedestalLighting(string modelKey, string rarity, string baseTier)
        {
            if (_pedestalLight == null) return;
            bool isDynamax = string.Equals(rarity, "Dynamax", StringComparison.OrdinalIgnoreCase);
            bool isSynergy = string.Equals(rarity, "Synergy", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(baseTier, "synergy", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(modelKey) && modelKey.IndexOf("GM", StringComparison.OrdinalIgnoreCase) >= 0);
            bool isOverlord = string.Equals(rarity, "OverLoad", StringComparison.OrdinalIgnoreCase);

            if (isDynamax && isSynergy)
            {
                _pedestalLight.color = new Color(1.00f, 0.28f, 0.36f);
                _pedestalLight.intensity = 1.20f;
            }
            else if (isDynamax)
            {
                _pedestalLight.color = new Color(1.00f, 0.54f, 0.18f);
                _pedestalLight.intensity = 1.15f;
            }
            else if (isOverlord)
            {
                _pedestalLight.color = new Color(1.00f, 0.72f, 0.28f);
                _pedestalLight.intensity = 0.85f;
            }
            else
            {
                _pedestalLight.color = new Color(0.22f, 0.88f, 1.00f);
                _pedestalLight.intensity = 0.72f;
            }
        }

        private SpawnedPokemon3D LoadPmodFromResources(string modelKey, string rarity = "", string[] elements = null, string baseTier = "")
        {
            byte[] rawBytes = null;
#if UNITY_EDITOR
            string diskPath = Path.Combine(Application.dataPath, $"Resources/Pokedex/Models/{modelKey}.bytes");
            if (File.Exists(diskPath))
                rawBytes = File.ReadAllBytes(diskPath);
#endif
            if (rawBytes == null || rawBytes.Length < 32)
            {
                var ta = Resources.Load<TextAsset>($"Pokedex/Models/{modelKey}");
                if (ta != null) rawBytes = ta.bytes;
            }
            if (rawBytes == null || rawBytes.Length < 32)
                return null;

            try
            {
                using var ms = new MemoryStream(rawBytes);
                using var br = new BinaryReader(ms, Encoding.UTF8);

                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "PMOD")
                    return null;

                uint version = br.ReadUInt32();
                int nodeCount = (int)br.ReadUInt32();

                var holderGo = new GameObject($"PdxPokemon_{modelKey}");
                holderGo.transform.SetParent(_turntableRoot, false);
                holderGo.transform.localPosition = Vector3.zero;
                holderGo.transform.localRotation = Quaternion.identity;
                holderGo.transform.localScale = Vector3.one;

                var modelGo = new GameObject("ModelRoot");
                modelGo.transform.SetParent(holderGo.transform, false);
                // PMOD vertices/bones already face -Z toward the stage camera; _turntableRoot applies _currentYaw
                modelGo.transform.localRotation = Quaternion.identity;

                var nodeTransforms = new Transform[nodeCount];
                var parentIndices = new int[nodeCount];
                var initPos = new Vector3[nodeCount];
                var initRot = new Quaternion[nodeCount];
                var initScl = new Vector3[nodeCount];

                for (int i = 0; i < nodeCount; i++)
                {
                    int slen = br.ReadUInt16();
                    string nname = slen > 0 ? Encoding.UTF8.GetString(br.ReadBytes(slen)) : $"Node_{i}";
                    parentIndices[i] = br.ReadInt32();
                    initPos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    initRot[i] = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    initScl[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

                    var ngo = new GameObject(nname);
                    nodeTransforms[i] = ngo.transform;
                }

                for (int i = 0; i < nodeCount; i++)
                {
                    Transform ptf = (parentIndices[i] >= 0 && parentIndices[i] < nodeCount)
                        ? nodeTransforms[parentIndices[i]]
                        : modelGo.transform;
                    nodeTransforms[i].SetParent(ptf, false);
                    nodeTransforms[i].localPosition = initPos[i];
                    nodeTransforms[i].localRotation = initRot[i];
                    nodeTransforms[i].localScale = initScl[i];
                }

                int jointCount = (int)br.ReadUInt32();
                int rootBoneIdx = br.ReadInt32();
                var bones = new Transform[jointCount];
                var bindPoses = new Matrix4x4[jointCount];
                for (int j = 0; j < jointCount; j++)
                {
                    int ni = br.ReadInt32();
                    bones[j] = (ni >= 0 && ni < nodeCount) ? nodeTransforms[ni] : modelGo.transform;
                    float[] m = new float[16];
                    for (int k = 0; k < 16; k++) m[k] = br.ReadSingle();
                    Matrix4x4 bindMat = Matrix4x4.identity;
                    bindMat.SetColumn(0, new Vector4(m[0], m[1], m[2], m[3]));
                    bindMat.SetColumn(1, new Vector4(m[4], m[5], m[6], m[7]));
                    bindMat.SetColumn(2, new Vector4(m[8], m[9], m[10], m[11]));
                    bindMat.SetColumn(3, new Vector4(m[12], m[13], m[14], m[15]));
                    bindPoses[j] = bindMat;
                }

                int subCount = (int)br.ReadUInt32();
                var allPos = new List<Vector3>();
                var allNrm = new List<Vector3>();
                var allUv = new List<Vector2>();
                var allBw = new List<BoneWeight>();
                var subTris = new List<int[]>();
                var materials = new Material[subCount];

                for (int s = 0; s < subCount; s++)
                {
                    byte alphaMode = br.ReadByte();
                    int pngLen = (int)br.ReadUInt32();
                    byte[] pngBytes = pngLen > 0 ? br.ReadBytes(pngLen) : null;

                    Texture2D tex = null;
                    if (pngBytes != null && pngBytes.Length > 16)
                    {
                        tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                        {
                            name = $"{modelKey}_Tex_{s}",
                            filterMode = FilterMode.Bilinear,
                            wrapMode = TextureWrapMode.Repeat,
                        };
                        tex.LoadImage(pngBytes, false);
                    }
                    materials[s] = CreatePokemonMaterial(tex, alphaMode, modelKey, rarity, baseTier);

                    int vCount = (int)br.ReadUInt32();
                    int baseV = allPos.Count;
                    for (int i = 0; i < vCount; i++)
                        allPos.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                    for (int i = 0; i < vCount; i++)
                        allNrm.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                    for (int i = 0; i < vCount; i++)
                        allUv.Add(new Vector2(br.ReadSingle(), br.ReadSingle()));

                    if (jointCount > 0)
                    {
                        int[] jb = new int[vCount * 4];
                        for (int i = 0; i < vCount * 4; i++)
                            jb[i] = br.ReadInt32();
                        for (int i = 0; i < vCount; i++)
                        {
                            allBw.Add(new BoneWeight
                            {
                                boneIndex0 = Mathf.Clamp(jb[i * 4 + 0], 0, jointCount - 1),
                                boneIndex1 = Mathf.Clamp(jb[i * 4 + 1], 0, jointCount - 1),
                                boneIndex2 = Mathf.Clamp(jb[i * 4 + 2], 0, jointCount - 1),
                                boneIndex3 = Mathf.Clamp(jb[i * 4 + 3], 0, jointCount - 1),
                                weight0 = br.ReadSingle(),
                                weight1 = br.ReadSingle(),
                                weight2 = br.ReadSingle(),
                                weight3 = br.ReadSingle(),
                            });
                        }
                    }

                    int iCount = (int)br.ReadUInt32();
                    int[] tris = new int[iCount];
                    for (int i = 0; i < iCount; i++)
                        tris[i] = baseV + (int)br.ReadUInt32();
                    subTris.Add(tris);
                }

                var mesh = new Mesh
                {
                    name = $"{modelKey}_Mesh",
                    indexFormat = allPos.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                mesh.SetVertices(allPos);
                mesh.SetNormals(allNrm);
                mesh.SetUVs(0, allUv);
                mesh.subMeshCount = subCount;
                for (int s = 0; s < subCount; s++)
                    mesh.SetTriangles(subTris[s], s, false);

                Renderer mainRenderer;
                if (jointCount > 0)
                {
                    mesh.boneWeights = allBw.ToArray();
                    mesh.bindposes = bindPoses;
                    mesh.RecalculateBounds();

                    var meshGo = new GameObject("SkinnedMesh");
                    meshGo.transform.SetParent(modelGo.transform, false);
                    var smr = meshGo.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = mesh;
                    smr.bones = bones;
                    smr.rootBone = (rootBoneIdx >= 0 && rootBoneIdx < nodeCount) ? nodeTransforms[rootBoneIdx] : bones[0];
                    smr.sharedMaterials = materials;
                    smr.updateWhenOffscreen = true;
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                    mainRenderer = smr;
                }
                else
                {
                    mesh.RecalculateBounds();
                    var meshGo = new GameObject("StaticMesh");
                    meshGo.transform.SetParent(modelGo.transform, false);
                    meshGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = meshGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = materials;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mainRenderer = mr;
                }

                float animDuration = br.ReadSingle();
                int trackCount = (int)br.ReadUInt32();
                var spawned = new SpawnedPokemon3D
                {
                    root = holderGo,
                    animDuration = animDuration,
                };

                for (int t = 0; t < trackCount; t++)
                {
                    int nodeIdx = br.ReadInt32();
                    byte ptype = br.ReadByte();
                    int kCount = (int)br.ReadUInt32();
                    float[] times = new float[kCount];
                    for (int k = 0; k < kCount; k++)
                        times[k] = br.ReadSingle();

                    var tr = new AnimTrackData
                    {
                        target = (nodeIdx >= 0 && nodeIdx < nodeCount) ? nodeTransforms[nodeIdx] : null,
                        pathType = ptype,
                        times = times,
                    };

                    if (ptype == 0 || ptype == 2)
                    {
                        tr.vecValues = new Vector3[kCount];
                        for (int k = 0; k < kCount; k++)
                            tr.vecValues[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

                        // Guard against UE3 hidden detachable prop bones translated >= 7.5m underground/away
                        if (ptype == 0 && kCount > 0 && tr.vecValues[0].sqrMagnitude >= 56f && tr.target != null)
                        {
                            for (int k = 0; k < kCount; k++)
                                tr.vecValues[k] = Vector3.zero;
                            tr.target.localPosition = Vector3.zero;
                            tr.target.localScale = Vector3.zero;
                        }
                    }
                    else
                    {
                        tr.quatValues = new Quaternion[kCount];
                        for (int k = 0; k < kCount; k++)
                            tr.quatValues[k] = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

                        // Root bone (nodeIdx == 1 / child of mesh root) in some umodel glTF+PSA pairs stores
                        // conjugated rest quaternion vs PSA track; align sign/conjugate to initRot so it never flips 180 deg.
                        if (kCount > 0 && nodeIdx >= 0 && nodeIdx < nodeCount &&
                            (nodeIdx == 1 || (parentIndices[nodeIdx] == 0 && nodeTransforms[nodeIdx].name.IndexOf("Root", StringComparison.OrdinalIgnoreCase) >= 0)))
                        {
                            Quaternion q0 = tr.quatValues[0];
                            Quaternion q0Conj = new Quaternion(-q0.x, -q0.y, -q0.z, q0.w);
                            float dotSame = Mathf.Abs(Quaternion.Dot(initRot[nodeIdx], q0));
                            float dotConj = Mathf.Abs(Quaternion.Dot(initRot[nodeIdx], q0Conj));
                            if (dotConj > dotSame + 0.05f)
                            {
                                for (int k = 0; k < kCount; k++)
                                {
                                    Quaternion q = tr.quatValues[k];
                                    tr.quatValues[k] = new Quaternion(-q.x, -q.y, -q.z, q.w);
                                }
                            }
                        }
                    }

                    if (tr.target != null)
                        spawned.tracks.Add(tr);
                }

                // Sample Frame 0 of Idle_A and normalize pedestal scale + foot height using exact posed skinned vertices!
                EvaluateAnimation(spawned, 0f);
                NormalizeModelOnPedestal(
                    modelGo.transform,
                    allPos,
                    allBw,
                    subTris,
                    jointCount > 0 ? bones : null,
                    jointCount > 0 ? bindPoses : null,
                    mainRenderer,
                    string.Equals(rarity, "Dynamax", StringComparison.OrdinalIgnoreCase));

                // Attach authentic per-Pokémon 3D VFX synced to exact animated skeletal bones & normalized scale!
                var boneByNameLower = new Dictionary<string, Transform>(nodeCount, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < nodeCount; i++)
                {
                    if (nodeTransforms[i] != null && !boneByNameLower.ContainsKey(nodeTransforms[i].name))
                        boneByNameLower[nodeTransforms[i].name] = nodeTransforms[i];
                }
                spawned.vfxSystems = PokedexVFXRuntime.AttachVfxToPokemon(
                    modelKey,
                    rarity,
                    elements,
                    holderGo.transform,
                    modelGo.transform,
                    boneByNameLower,
                    baseTier);

                return spawned;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Pokedex3DStage] Failed loading {modelKey}: {ex.Message}");
                return null;
            }
        }

        private void NormalizeModelOnPedestal(
            Transform modelTf,
            List<Vector3> restPos,
            List<BoneWeight> boneWeights,
            List<int[]> subTris,
            Transform[] bones,
            Matrix4x4[] bindPoses,
            Renderer fallbackRend,
            bool isDynamax = false)
        {
            if (modelTf == null || _turntableRoot == null)
                return;

            int vCount = restPos != null ? restPos.Count : 0;
            if (vCount == 0)
            {
                if (fallbackRend != null)
                {
                    Bounds fb = fallbackRend.bounds;
                    float fScale = Mathf.Clamp(1.62f / Mathf.Max(0.25f, Mathf.Sqrt(fb.size.y * Mathf.Max(fb.size.x, fb.size.z))), 0.04f, 3.20f);
                    modelTf.localScale = Vector3.one * fScale;
                }
                return;
            }

            bool hasSkin = bones != null && bindPoses != null && bones.Length > 0 && boneWeights != null && boneWeights.Count == vCount;
            Matrix4x4[] skinMats = null;
            if (hasSkin)
            {
                Matrix4x4 modelInv = modelTf.worldToLocalMatrix;
                skinMats = new Matrix4x4[bones.Length];
                for (int j = 0; j < bones.Length; j++)
                {
                    skinMats[j] = bones[j] != null
                        ? modelInv * bones[j].localToWorldMatrix * bindPoses[j]
                        : Matrix4x4.identity;
                }
            }

            var usedMask = new bool[vCount];
            if (subTris != null && subTris.Count > 0)
            {
                for (int s = 0; s < subTris.Count; s++)
                {
                    int[] tris = subTris[s];
                    if (tris == null) continue;
                    for (int k = 0; k < tris.Length; k++)
                    {
                        int idx = tris[k];
                        if ((uint)idx < (uint)vCount)
                            usedMask[idx] = true;
                    }
                }
            }
            else
            {
                for (int i = 0; i < vCount; i++)
                    usedMask[i] = true;
            }

            var xs = new List<float>(vCount);
            var ys = new List<float>(vCount);
            var zs = new List<float>(vCount);
            var posedPts = new List<Vector3>(vCount);

            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            for (int i = 0; i < vCount; i++)
            {
                if (!usedMask[i])
                    continue;

                Vector3 p = restPos[i];
                Vector3 sp;
                if (hasSkin)
                {
                    BoneWeight bw = boneWeights[i];
                    sp = Vector3.zero;
                    if (bw.weight0 > 0f && bw.boneIndex0 < skinMats.Length)
                        sp += skinMats[bw.boneIndex0].MultiplyPoint3x4(p) * bw.weight0;
                    if (bw.weight1 > 0f && bw.boneIndex1 < skinMats.Length)
                        sp += skinMats[bw.boneIndex1].MultiplyPoint3x4(p) * bw.weight1;
                    if (bw.weight2 > 0f && bw.boneIndex2 < skinMats.Length)
                        sp += skinMats[bw.boneIndex2].MultiplyPoint3x4(p) * bw.weight2;
                    if (bw.weight3 > 0f && bw.boneIndex3 < skinMats.Length)
                        sp += skinMats[bw.boneIndex3].MultiplyPoint3x4(p) * bw.weight3;
                }
                else
                {
                    sp = p;
                }

                if (sp.x < minX) minX = sp.x;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.y > maxY) maxY = sp.y;
                if (sp.z < minZ) minZ = sp.z;
                if (sp.z > maxZ) maxZ = sp.z;

                xs.Add(sp.x);
                ys.Add(sp.y);
                zs.Add(sp.z);
                posedPts.Add(sp);
            }

            if (xs.Count == 0)
                return;

            xs.Sort();
            ys.Sort();
            zs.Sort();

            int n = xs.Count;
            int lo = Mathf.Clamp((int)(n * 0.03f), 0, n - 1);
            int hi = Mathf.Clamp((int)(n * 0.97f), lo, n - 1);

            float fullH = Mathf.Max(0.20f, maxY - minY);
            float fullW = Mathf.Max(0.20f, Mathf.Max(maxX - minX, maxZ - minZ));
            float coreH = Mathf.Max(0.20f, ys[hi] - ys[lo]);
            float coreW = Mathf.Max(0.20f, Mathf.Max(xs[hi] - xs[lo], zs[hi] - zs[lo]));

            // Compute stance (lower 45% body/feet) X/Z center so long tails behind never push the body off-center!
            float stanceMaxY = minY + fullH * 0.45f;
            var stanceXs = new List<float>(posedPts.Count / 2 + 4);
            var stanceZs = new List<float>(posedPts.Count / 2 + 4);
            for (int i = 0; i < posedPts.Count; i++)
            {
                if (posedPts[i].y <= stanceMaxY)
                {
                    stanceXs.Add(posedPts[i].x);
                    stanceZs.Add(posedPts[i].z);
                }
            }
            float coreCenterX = 0.5f * (xs[lo] + xs[hi]);
            float coreCenterZ = 0.5f * (zs[lo] + zs[hi]);
            float centerX = coreCenterX;
            float centerZ = coreCenterZ;
            if (stanceXs.Count >= 8)
            {
                stanceXs.Sort();
                stanceZs.Sort();
                // Use interquartile stance center + median so outlier ground tentacles/tails (e.g. Blazing Zygarde) never push the body off-center!
                int q1 = Mathf.Clamp((int)(stanceXs.Count * 0.22f), 0, stanceXs.Count - 1);
                int q3 = Mathf.Clamp((int)(stanceXs.Count * 0.78f), q1, stanceXs.Count - 1);
                int med = stanceXs.Count / 2;
                float stanceCenterX = 0.5f * (0.5f * (stanceXs[q1] + stanceXs[q3]) + stanceXs[med]);
                float stanceCenterZ = 0.5f * (0.5f * (stanceZs[q1] + stanceZs[q3]) + stanceZs[med]);
                int cq1 = Mathf.Clamp((int)(n * 0.20f), 0, n - 1);
                int cq3 = Mathf.Clamp((int)(n * 0.80f), cq1, n - 1);
                float bodyCoreX = 0.5f * (xs[cq1] + xs[cq3]);
                float bodyCoreZ = 0.5f * (zs[cq1] + zs[cq3]);
                centerX = Mathf.Lerp(bodyCoreX, stanceCenterX, 0.80f);
                centerZ = Mathf.Lerp(bodyCoreZ, stanceCenterZ, 0.80f);
            }

            // Blend 94% core body bounds with full silhouette bounds so wispy tails/antennas never shrink small bodies,
            // and normalize by geometric silhouette area sqrt(H*W) so round/tall/wide Pokémon all appear evenly sized!
            float effH = Mathf.Lerp(coreH, fullH, 0.35f);
            float effW = Mathf.Lerp(coreW, fullW, 0.35f);
            float effArea = Mathf.Sqrt(effH * effW);

            float dmaxBoost = isDynamax ? 1.08f : 1.00f;
            float scaleByArea = (1.86f * dmaxBoost) / effArea;
            float scaleByCoreH = (1.90f * dmaxBoost) / effH;
            float scaleByCoreW = (2.50f * dmaxBoost) / effW;
            float scaleHardH = (isDynamax ? 2.38f : 2.28f) / fullH;
            float scaleHardW = (isDynamax ? 3.28f : 3.18f) / fullW;

            float targetScale = Mathf.Clamp(
                Mathf.Min(scaleByArea, Mathf.Min(scaleByCoreH, Mathf.Min(scaleByCoreW, Mathf.Min(scaleHardH, scaleHardW)))),
                0.04f,
                3.60f);

            modelTf.localScale = Vector3.one * targetScale;

            float scaledMinY = minY * targetScale;
            float scaledCenterX = centerX * targetScale;
            float scaledCenterZ = centerZ * targetScale;

            // Keep naturally airborne Pokémon slightly elevated above the pedestal; ground all others cleanly at Y = -0.02
            float desiredMinY = (scaledMinY > 0.22f) ? Mathf.Min(0.22f, scaledMinY * 0.35f) : -0.02f;
            modelTf.localPosition = new Vector3(-scaledCenterX, desiredMinY - scaledMinY, -scaledCenterZ);
        }

        private static Shader _pokemonLitShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticShaderCache()
        {
            _pokemonLitShader = null;
        }

        private static Material CreatePokemonMaterial(Texture2D tex, byte alphaMode, string modelKey = "", string rarity = "", string baseTier = "")
        {
            if (_pokemonLitShader == null)
            {
                _pokemonLitShader = Resources.Load<Shader>("Pokedex/PokedexPokemonLit")
                                    ?? Shader.Find("PokeMaster/PokedexPokemonLit")
                                    ?? Shader.Find("Universal Render Pipeline/Lit")
                                    ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                                    ?? Shader.Find("Standard");
            }
            var mat = new Material(_pokemonLitShader);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            // Authentic UPK state shading (HO_Base_Mat_2S_RimLight & HO_Base_Mat_2S_RimLight_Red for Dynamax / Overlord / Synergy!)
            bool isDynamax = string.Equals(rarity, "Dynamax", StringComparison.OrdinalIgnoreCase);
            bool isSynergy = string.Equals(rarity, "Synergy", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(baseTier, "synergy", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(modelKey) && modelKey.IndexOf("GM", StringComparison.OrdinalIgnoreCase) >= 0);
            bool isOverlord = string.Equals(rarity, "OverLoad", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(baseTier, "overlord", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(modelKey) && modelKey.IndexOf("BZ", StringComparison.OrdinalIgnoreCase) >= 0);

            Color baseTint = Color.white;
            Color rimCol = new Color(0.72f, 0.90f, 1.0f, 1.0f);
            float rimPow = 3.2f;
            float rimStr = 0.16f;
            Color groundGlowCol = Color.black;
            float groundGlowStr = 0f;

            if (isDynamax && isSynergy)
            {
                // Dynamax Resonant (Cộng Hưởng Dynamax): fierce crimson-magenta Dynamax rim + fiery crimson underglow
                baseTint = new Color(1.05f, 0.94f, 0.97f, 1f);
                rimCol = new Color(1.00f, 0.10f, 0.30f, 1f);
                rimPow = 2.25f;
                rimStr = 0.90f;
                groundGlowCol = new Color(1.00f, 0.24f, 0.18f, 1f);
                groundGlowStr = 0.52f;
            }
            else if (isDynamax)
            {
                // Dynamax Overlord: blazing Dynamax crimson-gold rim + warm golden-orange ground fire bounce
                baseTint = new Color(1.05f, 0.96f, 0.95f, 1f);
                rimCol = new Color(1.00f, 0.34f, 0.20f, 1f);
                rimPow = 2.30f;
                rimStr = 0.85f;
                groundGlowCol = new Color(1.00f, 0.54f, 0.10f, 1f);
                groundGlowStr = 0.50f;
            }
            else if (isSynergy)
            {
                // Synergy (Cộng Hưởng): authentic HO_Base_Mat_2S_RimLight_Red crimson rim
                rimCol = new Color(1.00f, 0.14f, 0.18f, 1f);
                rimPow = 3.0f;
                rimStr = 0.42f;
                groundGlowCol = new Color(1.00f, 0.20f, 0.22f, 1f);
                groundGlowStr = 0.22f;
            }
            else if (isOverlord)
            {
                // Overlord (Bá Chủ): authentic HO_Base_Mat_2S_RimLight golden-amber rim (1.0, 0.555, 0.0)
                rimCol = new Color(1.00f, 0.555f, 0.04f, 1f);
                rimPow = 3.0f;
                rimStr = 0.42f;
                groundGlowCol = new Color(1.00f, 0.55f, 0.08f, 1f);
                groundGlowStr = 0.25f;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseTint);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimCol);
            if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", rimPow);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", rimStr);
            if (mat.HasProperty("_GroundGlowColor")) mat.SetColor("_GroundGlowColor", groundGlowCol);
            if (mat.HasProperty("_GroundGlowStrength")) mat.SetFloat("_GroundGlowStrength", groundGlowStr);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);
            if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided for leaves/wings/petals!

            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");

            if (alphaMode == 1)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else if (alphaMode == 2)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
                if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else if (alphaMode == 3)
            {
                // Authentic UE3 Default_Add_2s / M_FX_Dif_Add_VC_2s additive submeshes (flaming manes/wings/streamers)
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
                if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1.30f, 1.30f, 1.30f, 1f));
                if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", 0f);
                if (mat.HasProperty("_GroundGlowStrength")) mat.SetFloat("_GroundGlowStrength", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent + 5;
            }
            else
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }
            return mat;
        }

        private void EnsureRenderTexture()
        {
            int w = Mathf.Clamp(Mathf.Max(Screen.width, 1920), 1920, 3840);
            int h = Mathf.Clamp(Mathf.Max(Screen.height, 1080), 1080, 2160);
            if (_renderTexture != null && (_renderTexture.width != w || _renderTexture.height != h))
            {
                if (_stageCamera != null) _stageCamera.targetTexture = null;
                _renderTexture.Release();
                SafeDestroy(_renderTexture);
                _renderTexture = null;
            }
            if (_renderTexture == null)
            {
                _renderTexture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Pokedex3DStage_RT",
                    antiAliasing = 4,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild,
                };
                _renderTexture.Create();
                if (_stageCamera != null)
                    _stageCamera.targetTexture = _renderTexture;
            }
        }

        private static void ScrollUv(Material mat, Vector2 offset)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseMap")) mat.SetTextureOffset("_BaseMap", offset);
            if (mat.HasProperty("_MainTex")) mat.SetTextureOffset("_MainTex", offset);
        }

        private static Texture2D LoadPdxStageTex(string key)
        {
            var tex = Resources.Load<Texture2D>($"GameData/ProfileStage/{key}");
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Bilinear;
            }
            return tex;
        }

        private void BuildStageEnvironment()
        {
            // Clean up any stale orphaned stage roots across ALL loaded scenes
            DestroyForeignStageRoots();

            var stageGo = new GameObject("Pokedex3DStage_WorldSpace")
            {
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            _stageRoot = stageGo.transform;
            _stageRoot.position = new Vector3(920f, 600f, 600f);

            // 1. Vibrant Studio Lighting for Pokémon Showcase
            var keyGo = new GameObject("PdxKeyLight");
            keyGo.transform.SetParent(_stageRoot, false);
            keyGo.transform.localRotation = Quaternion.Euler(26f, -22f, 0f);
            var keyL = keyGo.AddComponent<Light>();
            keyL.type = LightType.Directional;
            keyL.color = new Color(1f, 0.99f, 1f);
            keyL.intensity = 1.25f;
            keyL.shadows = LightShadows.None;

            var fillGo = new GameObject("PdxFillLight");
            fillGo.transform.SetParent(_stageRoot, false);
            fillGo.transform.localRotation = Quaternion.Euler(14f, 42f, 0f);
            var fillL = fillGo.AddComponent<Light>();
            fillL.type = LightType.Directional;
            fillL.color = new Color(0.84f, 0.93f, 1f);
            fillL.intensity = 0.65f;
            fillL.shadows = LightShadows.None;

            var frontRimGo = new GameObject("PdxFrontFillLight");
            frontRimGo.transform.SetParent(_stageRoot, false);
            frontRimGo.transform.localRotation = Quaternion.Euler(-12f, 180f, 0f);
            var frontL = frontRimGo.AddComponent<Light>();
            frontL.type = LightType.Directional;
            frontL.color = new Color(0.92f, 0.96f, 1f);
            frontL.intensity = 0.42f;
            frontL.shadows = LightShadows.None;

            var pedLightGo = new GameObject("PdxPedestalCyanLight");
            pedLightGo.transform.SetParent(_stageRoot, false);
            pedLightGo.transform.localPosition = new Vector3(0f, 0.18f, -0.25f);
            var pedL = pedLightGo.AddComponent<Light>();
            pedL.type = LightType.Point;
            pedL.color = new Color(0.22f, 0.88f, 1f);
            pedL.range = 4.2f;
            pedL.intensity = 0.72f;
            _pedestalLight = pedL;

            // 2. Authentic 3D Curved Space Wall + Cosmic Nebula Fog + Hexagonal Force-Field + Starry Ceiling (100% Pokedaichien textures!)
            Texture2D starfieldTex = LoadPdxStageTex("stage_starfield");
            Texture2D cosmicNebulaTex = LoadPdxStageTex("stage_cosmic_nebula");
            Texture2D nebulaFogTex = LoadPdxStageTex("stage_nebula_fog");
            Texture2D hexGridTex = LoadPdxStageTex("stage_hex_grid");

            var wallGo = new GameObject("PdxHexForceFieldWall");
            wallGo.transform.SetParent(_stageRoot, false);
            wallGo.transform.localPosition = new Vector3(0.92f, 0.96f, 2.9f);
            var baseWallMat = CreateStageUnlitMaterial(starfieldTex, new Color(0.45f, 0.58f, 1.0f, 1f), false, false);
            if (baseWallMat.HasProperty("_BaseMap")) baseWallMat.SetTextureScale("_BaseMap", new Vector2(2.0f, 1.0f));
            wallGo.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.6f, 2.98f, 152f, 64);
            var wallMr = wallGo.AddComponent<MeshRenderer>();
            wallMr.sharedMaterial = baseWallMat;
            wallMr.shadowCastingMode = ShadowCastingMode.Off;

            var ceilGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ceilGo.name = "PdxStarryCeiling";
            SafeDestroy(ceilGo.GetComponent<Collider>());
            ceilGo.transform.SetParent(_stageRoot, false);
            ceilGo.transform.localPosition = new Vector3(0.92f, 3.65f, 4.3f);
            ceilGo.transform.localScale = new Vector3(26f, 6f, 1f);
            var ceilMat = CreateStageUnlitMaterial(starfieldTex, new Color(0.35f, 0.48f, 0.88f, 1f), false, false);
            if (ceilMat.HasProperty("_BaseMap")) ceilMat.SetTextureScale("_BaseMap", new Vector2(4f, 1.5f));
            ceilGo.GetComponent<MeshRenderer>().sharedMaterial = ceilMat;

            if (cosmicNebulaTex != null)
            {
                _nebulaMat = CreateStageUnlitMaterial(cosmicNebulaTex, new Color(0.24f, 0.28f, 0.78f, 0.48f), true, true);
                if (_nebulaMat.HasProperty("_BaseMap")) _nebulaMat.SetTextureScale("_BaseMap", new Vector2(1.4f, 1.0f));
                var nebGo = new GameObject("PdxCosmicNebulaLayer");
                nebGo.transform.SetParent(wallGo.transform, false);
                nebGo.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.52f, 2.94f, 152f, 64);
                nebGo.AddComponent<MeshRenderer>().sharedMaterial = _nebulaMat;
            }
            if (nebulaFogTex != null)
            {
                _fogLayer1Mat = CreateStageUnlitMaterial(nebulaFogTex, new Color(0.28f, 0.28f, 0.88f, 0.54f), true, true);
                if (_fogLayer1Mat.HasProperty("_BaseMap")) _fogLayer1Mat.SetTextureScale("_BaseMap", new Vector2(2.0f, 1.1f));
                var f1Go = new GameObject("PdxNebulaFog1");
                f1Go.transform.SetParent(wallGo.transform, false);
                f1Go.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.46f, 2.92f, 152f, 64);
                f1Go.AddComponent<MeshRenderer>().sharedMaterial = _fogLayer1Mat;

                _fogLayer2Mat = CreateStageUnlitMaterial(nebulaFogTex, new Color(0.14f, 0.56f, 1.0f, 0.44f), true, true);
                if (_fogLayer2Mat.HasProperty("_BaseMap")) _fogLayer2Mat.SetTextureScale("_BaseMap", new Vector2(1.6f, 1.0f));
                var f2Go = new GameObject("PdxNebulaFog2");
                f2Go.transform.SetParent(wallGo.transform, false);
                f2Go.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.40f, 2.92f, 152f, 64);
                f2Go.AddComponent<MeshRenderer>().sharedMaterial = _fogLayer2Mat;
            }
            if (hexGridTex != null)
            {
                var hexMat = CreateStageUnlitMaterial(hexGridTex, new Color(0.20f, 0.68f, 1.0f, 0.30f), true, true);
                if (hexMat.HasProperty("_BaseMap")) hexMat.SetTextureScale("_BaseMap", new Vector2(4.5f, 1.6f));
                var hexGo = new GameObject("PdxHexGridOverlay");
                hexGo.transform.SetParent(wallGo.transform, false);
                hexGo.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.32f, 2.90f, 152f, 64);
                hexGo.AddComponent<MeshRenderer>().sharedMaterial = hexMat;
            }

            Material rimMat = CreateStageUnlitMaterial(null, new Color(0.36f, 0.88f, 1f, 0.96f), true, true);
            var topRim = new GameObject("WallTopCyanArc");
            topRim.transform.SetParent(wallGo.transform, false);
            topRim.transform.localPosition = new Vector3(0f, 1.48f, -0.02f);
            topRim.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.28f, 0.055f, 152f, 64);
            topRim.AddComponent<MeshRenderer>().sharedMaterial = rimMat;

            var botRim = new GameObject("WallBottomCyanArc");
            botRim.transform.SetParent(wallGo.transform, false);
            botRim.transform.localPosition = new Vector3(0f, -1.48f, -0.02f);
            botRim.AddComponent<MeshFilter>().sharedMesh = BuildCurvedWallMesh(9.28f, 0.055f, 152f, 64);
            botRim.AddComponent<MeshRenderer>().sharedMaterial = rimMat;

            // Deep Starry Space Floor (TE_DaDiTu_XingKong)
            var floorGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floorGo.name = "PdxStarryFloor";
            SafeDestroy(floorGo.GetComponent<Collider>());
            floorGo.transform.SetParent(_stageRoot, false);
            floorGo.transform.localPosition = new Vector3(0.92f, -0.24f, 1.8f);
            floorGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            floorGo.transform.localScale = new Vector3(24f, 18f, 1f);
            var floorMat = CreateStageUnlitMaterial(starfieldTex, new Color(0.55f, 0.68f, 1f, 1f), false, false);
            if (floorMat.HasProperty("_BaseMap")) floorMat.SetTextureScale("_BaseMap", new Vector2(4f, 4f));
            floorGo.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // 3. Authentic 3D Inverted-Cone 3-Ring Holographic Pedestal at (0, 0, 0)
            _pedestalRoot = new GameObject("PdxHoloPedestal").transform;
            _pedestalRoot.SetParent(_stageRoot, false);
            _pedestalRoot.localPosition = Vector3.zero;

            Texture2D pedBandTex = LoadPdxStageTex("stage_pedestal_band");
            Texture2D pedShaftsTex = LoadPdxStageTex("stage_pedestal_shafts");
            Texture2D coreOrbTex = LoadPdxStageTex("stage_core_orb");
            Texture2D ringSharpTex = LoadPdxStageTex("stage_ring_sharp");
            Texture2D ringGlowTex = LoadPdxStageTex("stage_ring_glow");

            var sharpRingMat = CreateStageUnlitMaterial(ringSharpTex, new Color(0.68f, 0.96f, 1f, 1.0f), true, true);
            var glowRingMat = CreateStageUnlitMaterial(ringGlowTex, new Color(0.24f, 0.80f, 1f, 0.95f), true, true);
            var floorRingMat = CreateStageUnlitMaterial(ringSharpTex, new Color(0.32f, 0.74f, 1f, 0.76f), true, true);

            CreateDisc("FloorOuterRing", _pedestalRoot, new Vector3(0f, -0.22f, 0f), 2.58f, floorRingMat);
            CreateDisc("FloorInnerRing", _pedestalRoot, new Vector3(0f, -0.215f, 0f), 1.32f, sharpRingMat);
            CreateDisc("FloorCenterCoreOrb", _pedestalRoot, new Vector3(0f, -0.205f, 0f), 1.75f, CreateStageUnlitMaterial(coreOrbTex, new Color(0.42f, 0.90f, 1f, 0.96f), true, true));
            CreateDisc("FloorCenterHotCore", _pedestalRoot, new Vector3(0f, -0.195f, 0f), 0.92f, CreateStageUnlitMaterial(coreOrbTex, new Color(0.82f, 0.98f, 1f, 0.85f), true, true));

            var outerGroup = new GameObject("PdxOuterFunnelGroup").transform;
            outerGroup.SetParent(_pedestalRoot, false);
            outerGroup.localPosition = new Vector3(0f, -0.22f, 0f);
            _upperHoloDisc = outerGroup;

            var funnelGo = new GameObject("PdxInvertedConeDish");
            funnelGo.transform.SetParent(outerGroup, false);
            funnelGo.AddComponent<MeshFilter>().sharedMesh = BuildCylinderMesh(0.64f, 1.30f, 0.27f, 64);
            funnelGo.AddComponent<MeshRenderer>().sharedMaterial = CreateStageUnlitMaterial(pedBandTex, new Color(0.20f, 0.72f, 1f, 0.54f), true, true);

            var veilGo = new GameObject("PdxOuterVerticalVeil");
            veilGo.transform.SetParent(outerGroup, false);
            veilGo.AddComponent<MeshFilter>().sharedMesh = BuildCylinderMesh(1.28f, 1.30f, 0.27f, 64);
            veilGo.AddComponent<MeshRenderer>().sharedMaterial = CreateStageUnlitMaterial(pedBandTex, new Color(0.16f, 0.62f, 1f, 0.30f), true, true);

            CreateDisc("OuterTopRimSharp", outerGroup, new Vector3(0f, 0.270f, 0f), 2.62f, sharpRingMat);
            CreateDisc("OuterTopRimGlow",  outerGroup, new Vector3(0f, 0.266f, 0f), 2.80f, glowRingMat);

            var innerGroup = new GameObject("PdxInnerRingsGroup").transform;
            innerGroup.SetParent(_pedestalRoot, false);
            innerGroup.localPosition = new Vector3(0f, -0.04f, 0f);
            _lowerHoloDisc = innerGroup;

            var midCylGo = new GameObject("PdxMidRingCyl");
            midCylGo.transform.SetParent(innerGroup, false);
            midCylGo.AddComponent<MeshFilter>().sharedMesh = BuildCylinderMesh(0.66f, 0.66f, 0.11f, 48);
            midCylGo.AddComponent<MeshRenderer>().sharedMaterial = CreateStageUnlitMaterial(pedBandTex, new Color(0.28f, 0.84f, 1f, 0.62f), true, true);
            CreateDisc("MidTopRim", innerGroup, new Vector3(0f, 0.110f, 0f), 1.34f, sharpRingMat);
            CreateDisc("MidBotRim", innerGroup, new Vector3(0f, 0.002f, 0f), 1.34f, glowRingMat);

            var coreCylGo = new GameObject("PdxCoreRingCyl");
            coreCylGo.transform.SetParent(innerGroup, false);
            coreCylGo.AddComponent<MeshFilter>().sharedMesh = BuildCylinderMesh(0.42f, 0.42f, 0.09f, 40);
            coreCylGo.AddComponent<MeshRenderer>().sharedMaterial = CreateStageUnlitMaterial(pedBandTex, new Color(0.46f, 0.94f, 1f, 0.74f), true, true);
            CreateDisc("CoreTopRim", innerGroup, new Vector3(0f, 0.090f, 0f), 0.86f, sharpRingMat);
            CreateDisc("CoreGlow",   innerGroup, new Vector3(0f, 0.045f, 0f), 0.96f, glowRingMat);

            _pedestalShaftMat = CreateStageUnlitMaterial(pedShaftsTex, new Color(0.14f, 0.60f, 1f, 0.76f), true, true);
            if (_pedestalShaftMat.HasProperty("_BaseMap")) _pedestalShaftMat.SetTextureScale("_BaseMap", new Vector2(2.5f, 1.0f));
            var beamGo = new GameObject("PedestalGlowCylinder");
            beamGo.transform.SetParent(_pedestalRoot, false);
            beamGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            beamGo.AddComponent<MeshFilter>().sharedMesh = BuildCylinderMesh(1.24f, 1.40f, 0.62f, 56);
            beamGo.AddComponent<MeshRenderer>().sharedMaterial = _pedestalShaftMat;

            _floatingParticlesRoot = new GameObject("PdxFloatingParticles").transform;
            _floatingParticlesRoot.SetParent(_pedestalRoot, false);
            _floatingParticlesRoot.localPosition = new Vector3(0f, 0.02f, 0f);
            var cubeMat = CreateStageUnlitMaterial(null, new Color(0.32f, 0.92f, 1f, 0.96f), true, true);
            for (int i = 0; i < 10; i++)
            {
                float ang = i * Mathf.PI * 2f / 10f;
                float rad = (i % 2 == 0) ? 1.28f : 0.78f;
                float h = -0.10f + (i % 4) * 0.10f;
                var pCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pCube.name = $"PdxHoloPixel_{i}";
                SafeDestroy(pCube.GetComponent<Collider>());
                pCube.transform.SetParent(_floatingParticlesRoot, false);
                pCube.transform.localPosition = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
                pCube.transform.localScale = new Vector3(0.044f, 0.048f, 0.010f);
                pCube.transform.LookAt(_pedestalRoot.position + new Vector3(0f, h, -6f));
                pCube.GetComponent<MeshRenderer>().sharedMaterial = cubeMat;
            }

            _turntableRoot = new GameObject("PokemonTurntable").transform;
            _turntableRoot.SetParent(_pedestalRoot, false);
            _turntableRoot.localPosition = Vector3.zero;
            ApplyTurntableRotation();

            // 4. Dedicated PokéDex 3D Camera
            var camGo = new GameObject("Pokedex3DStageCamera");
            camGo.transform.SetParent(_stageRoot, false);
            camGo.transform.localPosition = _camOffset;
            camGo.transform.LookAt(_stageRoot.position + _lookOffset);
            _stageCamera = camGo.AddComponent<Camera>();
            _stageCamera.clearFlags = CameraClearFlags.SolidColor;
            _stageCamera.backgroundColor = new Color(0.015f, 0.035f, 0.11f, 1f);
            _stageCamera.fieldOfView = DefaultFov;
            _stageCamera.nearClipPlane = 0.2f;
            _stageCamera.farClipPlane = 45f;
            _stageCamera.allowMSAA = true;
        }

        private static Transform CreateDisc(string name, Transform parent, Vector3 pos, float diameter, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            SafeDestroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(diameter, diameter, 1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void CleanupEditModeOrphanStages()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
                {
                    var scn = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
                    if (!scn.isLoaded) continue;
                    bool removedAny = false;
                    var roots = scn.GetRootGameObjects();
                    for (int i = 0; i < roots.Length; i++)
                    {
                        if (roots[i] != null && roots[i].name == "Pokedex3DStage_WorldSpace")
                        {
                            DestroyImmediate(roots[i]);
                            removedAny = true;
                        }
                    }
                    if (removedAny && !string.IsNullOrEmpty(scn.path))
                        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scn);
                }
            };
        }
#endif

        private static Mesh BuildCurvedWallMesh(float radius, float height, float arcDeg, int segs)
        {
            var mesh = new Mesh { name = "PdxCurvedHexWall" };
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            float halfArc = arcDeg * 0.5f * Mathf.Deg2Rad;
            float halfH = height * 0.5f;

            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                float a = Mathf.Lerp(-halfArc, halfArc, t);
                float x = Mathf.Sin(a) * radius;
                float z = Mathf.Cos(a) * radius - radius;
                verts[i * 2 + 0] = new Vector3(x, -halfH, z);
                verts[i * 2 + 1] = new Vector3(x, halfH, z);
                uvs[i * 2 + 0] = new Vector2(t * 2.6f, 0f);
                uvs[i * 2 + 1] = new Vector2(t * 2.6f, 1f);
                if (i < segs)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti + 0] = b; tris[ti + 1] = b + 1; tris[ti + 2] = b + 2;
                    tris[ti + 3] = b + 2; tris[ti + 4] = b + 1; tris[ti + 5] = b + 3;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh BuildCylinderMesh(float rBot, float rTop, float h, int segs)
        {
            var mesh = new Mesh { name = "PdxBeamCyl" };
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                float a = t * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2 + 0] = new Vector3(c * rBot, -0.08f, s * rBot);
                verts[i * 2 + 1] = new Vector3(c * rTop, h, s * rTop);
                uvs[i * 2 + 0] = new Vector2(t * 4f, 0f);
                uvs[i * 2 + 1] = new Vector2(t * 4f, 1f);
                if (i < segs)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti + 0] = b; tris[ti + 1] = b + 1; tris[ti + 2] = b + 2;
                    tris[ti + 3] = b + 2; tris[ti + 4] = b + 1; tris[ti + 5] = b + 3;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            return mesh;
        }

        private static Texture2D CreatePurpleBlueHexWallTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                float edgeRim = Mathf.Exp(-Mathf.Pow((v - 0.13f) * 14f, 2f)) * 0.55f +
                                Mathf.Exp(-Mathf.Pow((v - 0.88f) * 14f, 2f)) * 0.45f;
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float n1 = 0.5f + 0.5f * Mathf.Sin(u * 6.283f * 2f + v * 4.2f) * Mathf.Cos(u * 6.283f - v * 3.1f);
                    float n2 = 0.5f + 0.5f * Mathf.Sin(u * 6.283f * 3f - v * 5.8f);
                    float neb = n1 * 0.65f + n2 * 0.35f;

                    // Larger crisp honeycomb hexagons matching media_1795685480522_76c42c11.jpg!
                    float hex = SampleHexBorder(x * 0.046f, y * 0.046f);

                    Color darkIndigo = new Color(0.05f, 0.07f, 0.24f, 1f);
                    Color midPurple = new Color(0.16f, 0.14f, 0.48f, 1f);
                    Color highViolet = new Color(0.24f, 0.24f, 0.68f, 1f);

                    Color c = Color.Lerp(darkIndigo, midPurple, neb);
                    c = Color.Lerp(c, highViolet, neb * neb * 0.72f);

                    float hexGlow = (0.14f + 0.28f * neb + 0.40f * edgeRim) * hex;
                    c += new Color(0.32f, 0.58f, 1.0f, 0f) * hexGlow;
                    c += new Color(0.18f, 0.65f, 1.0f, 0f) * edgeRim;

                    int starHash = ((x * 73856093) ^ (y * 19349663)) & 0xFFFF;
                    if (starHash < 38)
                        c = Color.Lerp(c, new Color(0.88f, 0.96f, 1f, 1f), starHash < 10 ? 0.92f : 0.52f);

                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static float SampleHexBorder(float u, float v)
        {
            const float s = 1.7320508f;
            float mu = ((u % s) + s) % s;
            float mv = ((v % 1.5f) + 1.5f) % 1.5f;
            float qx = Mathf.Abs(mu - s * 0.5f);
            float qy = Mathf.Abs(mv - 0.75f);
            float d = Mathf.Max(qx * 0.866025f + qy * 0.5f, qy) - 0.46f;
            return Mathf.Clamp01(1f - Mathf.Abs(d) * 20f);
        }

        private static Texture2D CreateStarryFloorTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y - h * 0.5f) / (h * 0.5f);
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - w * 0.5f) / (w * 0.5f);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float g = Mathf.Clamp01(1f - r * 1.05f);
                    Color c = Color.Lerp(new Color(0.01f, 0.025f, 0.08f, 1f), new Color(0.04f, 0.11f, 0.30f, 1f), g * g);
                    int hash = ((x * 19349663) ^ (y * 83492791)) & 0xFFFF;
                    if (hash < 34)
                        c += new Color(0.55f, 0.85f, 1f, 0f) * (hash < 9 ? 0.9f : 0.5f);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateHoloDiscTexture(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 1f) { px[y * sz + x] = Color.clear; continue; }

                    float outerRim = Mathf.Exp(-Mathf.Pow((r - 0.93f) * 36f, 2f));
                    float midRim1 = Mathf.Exp(-Mathf.Pow((r - 0.82f) * 40f, 2f)) * 0.80f;
                    float midRim2 = Mathf.Exp(-Mathf.Pow((r - 0.56f) * 28f, 2f)) * 0.92f;
                    float coreFill = Mathf.Clamp01(1f - r * 1.15f) * 0.32f;
                    float a = Mathf.Clamp01(outerRim + midRim1 + midRim2 + coreFill);
                    px[y * sz + x] = Color.Lerp(new Color(0.18f, 0.72f, 1f, a), new Color(0.82f, 0.98f, 1f, a), outerRim * 0.8f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateBeamTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                float fade = Mathf.Pow(1f - v, 1.8f);
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float streak = 0.65f + 0.35f * Mathf.Sin(u * Mathf.PI * 10f);
                    float a = fade * streak * 0.55f;
                    px[y * w + x] = new Color(0.35f, 0.88f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Material CreateStageUnlitMaterial(Texture2D tex, Color col, bool transparent, bool additive)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                // Keep destination alpha = 1 so semi-transparent hologram rings NEVER punch holes in RenderTexture alpha!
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

        private void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnAnySceneLoaded;
            if (_renderTexture != null)
            {
                if (_stageCamera != null) _stageCamera.targetTexture = null;
                _renderTexture.Release();
                SafeDestroy(_renderTexture);
            }
            if (_stageRoot != null)
                SafeDestroy(_stageRoot.gameObject);
        }
    }
}
