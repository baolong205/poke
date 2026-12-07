using System;
using System.Collections.Generic;
using UnityEngine;

namespace PokeMaster.UI
{
    /// <summary>
    /// Spawns, caches, and animates real 3D Skeletal Models (SkinnedMeshRenderer + Animator)
    /// on the Profile 3D Stage Turntable:
    /// 1. Mount & Trainer Mode: 3D Gogoat (HT_ZQ_ZuoQiShanYang) + 3D Protagonist (HT_ZJ_ZhuJueNan) seated on the Saddle bone.
    /// 2. Costume Mode: 3D Character Costume models (HT_ZJ_ZhuLan Cynthia, HT_NPC_XiaoXia Misty, HT_NPC_XiaoCiLang James,
    ///    HT_NPC_WuZang Jessie, HT_NPC_LiLiAi Lillie, HT_NPC_DaWu Steven, HT_NPC_KaLuNai Diantha, HT_ZJ_ZhuJueNv, etc.).
    /// 3. Doll Mode: 3D Pokémon Doll models (HT_WO_PiKaQiu, HT_WO_DiAnXi, HT_WO_FengWang, HT_WO_GuLaDuo, HT_WO_PaLuQiYa,
    ///    HT_WO_XueLaBi, HT_WO_PenHuoLongX, etc.).
    /// </summary>
    public class Profile3DCharacterManager : MonoBehaviour
    {
        [Serializable]
        public class ModelPrefabEntry
        {
            public string modelId;
            public string category;
            public GameObject prefab;
        }

        private Transform _turntableRoot;
        private readonly Dictionary<string, GameObject> _prefabLookup = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GameObject> _spawnedInstances = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GameObject> _spawnedMountGroups = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        private GameObject _mountedGroupInstance;
        private GameObject _activeSingleInstance;
        private GameObject _activeMountGroupInstance;

        private Transform _activeMountSaddle;
        private Transform _activeMountRider;
        private Transform _activeMountRiderPelvis;
        private Transform _activeMountContainer;
        private Transform _activeMountModelTransform;
        private float _activeMountYawOffset = 0f;
        private Vector3 _activeRiderSeatOffset = Vector3.zero;

        // Equipped Mount state (defaults to Gogoat HT_ZQ_ZuoQiShanYang)
        private string _equippedMountId = "HT_ZQ_ZuoQiShanYang";
        private string _equippedMountIdle = "Idle_ZuoQiShanYang";
        private string _equippedMountRun = "Run_ZuoQiShanYang";
        private string _equippedRiderIdle = "Idle_ZuoQiShanYang";
        private string _equippedRiderRun = "Run_ZuoQiShanYang";
        private float _equippedYawOffset = 0f;
        private Vector3 _equippedSpan = new Vector3(1.012f, 2.239f, 2.468f);
        private float _equippedMinY = -0.02f;

        public string EquippedMountId => _equippedMountId;

        public void Initialize(Transform turntable, List<ModelPrefabEntry> entries, GameObject fallbackProtagPrefab)
        {
            _turntableRoot = turntable;
            _prefabLookup.Clear();

            if (entries != null)
            {
                foreach (var e in entries)
                {
                    if (e != null && !string.IsNullOrEmpty(e.modelId) && e.prefab != null)
                        _prefabLookup[e.modelId] = e.prefab;
                }
            }

            if (fallbackProtagPrefab != null && !_prefabLookup.ContainsKey("HT_ZJ_ZhuJueNan"))
                _prefabLookup["HT_ZJ_ZhuJueNan"] = fallbackProtagPrefab;

            BuildMountedTrainerRig();
        }

        private void BuildMountedTrainerRig()
        {
            if (_turntableRoot == null) return;

            _mountedGroupInstance = new GameObject("MountedTrainer_Gogoat_3D");
            _mountedGroupInstance.transform.SetParent(_turntableRoot, false);
            _mountedGroupInstance.transform.localPosition = Vector3.zero;
            _mountedGroupInstance.transform.localRotation = Quaternion.identity;

            // 1. Spawn real 3D Gogoat mount (HT_ZQ_ZuoQiShanYang)
            Transform saddleTransform = null;
            if (_prefabLookup.TryGetValue("HT_ZQ_ZuoQiShanYang", out var gogoatPrefab) && gogoatPrefab != null)
            {
                var gogoatInst = Instantiate(gogoatPrefab, _mountedGroupInstance.transform);
                gogoatInst.name = "Mount_HT_ZQ_ZuoQiShanYang";
                gogoatInst.transform.localPosition = Vector3.zero;
                // Rotate 180 degrees so Gogoat faces the camera (matching Costumes/Dolls in UE3->Unity space)
                gogoatInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                // Proportions matching Image 1: Gogoat hooves fit cleanly within the inner ring of pedestal
                gogoatInst.transform.localScale = Vector3.one * 0.72f;
                DisableColliders(gogoatInst);
                saddleTransform = FindChildRecursive(gogoatInst.transform, "Saddle");
            }

            // 2. Spawn real 3D Protagonist (HT_ZJ_ZhuJueNan_Profile or HT_ZJ_ZhuJueNan) mounted on Gogoat's back
            if (!_prefabLookup.TryGetValue("HT_ZJ_ZhuJueNan_Profile", out var protagPrefab) || protagPrefab == null)
                _prefabLookup.TryGetValue("HT_ZJ_ZhuJueNan", out protagPrefab);

            if (protagPrefab != null)
            {
                var protagInst = Instantiate(protagPrefab, _mountedGroupInstance.transform);
                protagInst.name = "Rider_HT_ZJ_ZhuJueNan";
                DisableColliders(protagInst);

                // Ensure Rider plays Idle_ZuoQiShanYang
                var anim = protagInst.GetComponent<Animator>();
                if (anim != null && anim.runtimeAnimatorController != null)
                {
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    if (HasState(anim, "Idle_ZuoQiShanYang"))
                        anim.Play("Idle_ZuoQiShanYang", 0, 0f);
                }

                // Rider sits on the saddle facing the exact same forward direction as Gogoat
                protagInst.transform.localScale = Vector3.one * 0.62f;
                protagInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                if (saddleTransform != null)
                {
                    Vector3 saddleLocal = _mountedGroupInstance.transform.InverseTransformPoint(saddleTransform.position);
                    protagInst.transform.localPosition = saddleLocal;
                }
                else
                {
                    protagInst.transform.localPosition = new Vector3(0f, 0.65f, 0.04f);
                }

                PoseRiderLegs(protagInst.transform);
            }
        }

        private static bool HasState(Animator anim, string stateName)
        {
            if (anim == null) return false;
            int hash = Animator.StringToHash(stateName);
            return anim.HasState(0, hash);
        }

        private static void PoseRiderLegs(Transform root)
        {
            Transform thighL = FindChildRecursive(root, "b_L_Thigh") ?? FindChildRecursive(root, "Bip001 L Thigh");
            Transform thighR = FindChildRecursive(root, "b_R_Thigh") ?? FindChildRecursive(root, "Bip001 R Thigh");
            Transform calfL = FindChildRecursive(root, "b_L_Calf") ?? FindChildRecursive(root, "Bip001 L Calf");
            Transform calfR = FindChildRecursive(root, "b_R_Calf") ?? FindChildRecursive(root, "Bip001 R Calf");

            if (thighL != null)
                thighL.localRotation = Quaternion.Euler(-32f, -12f, -22f);
            if (thighR != null)
                thighR.localRotation = Quaternion.Euler(-32f, 12f, 22f);
            if (calfL != null)
                calfL.localRotation = Quaternion.Euler(45f, 0f, 0f);
            if (calfR != null)
                calfR.localRotation = Quaternion.Euler(45f, 0f, 0f);
        }

        public void SetEquippedMount(
            string mountModelId,
            string mountIdleClip,
            string mountRunClip,
            string riderIdleClip,
            string riderRunClip,
            float yawOffset,
            Vector3 posedSpan,
            float posedMinY)
        {
            _equippedMountId = string.IsNullOrEmpty(mountModelId) ? "HT_ZQ_ZuoQiShanYang" : mountModelId;
            _equippedMountIdle = mountIdleClip;
            _equippedMountRun = mountRunClip;
            _equippedRiderIdle = riderIdleClip;
            _equippedRiderRun = riderRunClip;
            _equippedYawOffset = yawOffset;
            _equippedSpan = posedSpan;
            _equippedMinY = posedMinY;
        }

        public void ClearEquippedMount()
        {
            _equippedMountId = string.Empty;
        }

        public void ShowMountedTrainer()
        {
            if (_activeSingleInstance != null)
                _activeSingleInstance.SetActive(false);

            if (string.IsNullOrEmpty(_equippedMountId))
            {
                // Dismounted: show trainer standing in normal Idle_A pose
                ShowSingleModel("HT_ZJ_ZhuJueNan_Profile", false);
                return;
            }

            if (string.Equals(_equippedMountId, "HT_ZQ_ZuoQiShanYang", StringComparison.OrdinalIgnoreCase))
            {
                if (_activeMountGroupInstance != null)
                    _activeMountGroupInstance.SetActive(false);

                if (_mountedGroupInstance != null)
                {
                    _mountedGroupInstance.SetActive(true);
                    PlayDefaultAnimation(_mountedGroupInstance);
                }
            }
            else
            {
                ShowMountShowcase(
                    _equippedMountId,
                    _equippedMountIdle,
                    _equippedMountRun,
                    _equippedRiderIdle,
                    _equippedRiderRun,
                    _equippedYawOffset,
                    _equippedSpan,
                    _equippedMinY,
                    false,
                    true);
            }
        }

        public void ShowMountShowcase(
            string mountModelId,
            string mountIdleClip,
            string mountRunClip,
            string riderIdleClip,
            string riderRunClip,
            float yawOffset,
            Vector3 posedSpan,
            float posedMinY,
            bool playRunAnim = false,
            bool showRider = true)
        {
            if (_mountedGroupInstance != null)
                _mountedGroupInstance.SetActive(false);
            if (_activeSingleInstance != null)
                _activeSingleInstance.SetActive(false);
            if (_activeMountGroupInstance != null)
                _activeMountGroupInstance.SetActive(false);

            if (string.IsNullOrEmpty(mountModelId))
                mountModelId = "HT_ZQ_ZuoQiShanYang";

            if (!_spawnedMountGroups.TryGetValue(mountModelId, out var group) || group == null)
            {
                group = BuildMountShowcaseGroup(mountModelId, yawOffset, posedSpan, posedMinY);
                if (group != null)
                    _spawnedMountGroups[mountModelId] = group;
            }

            _activeMountGroupInstance = group;
            _activeMountSaddle = null;
            _activeMountRider = null;
            _activeMountRiderPelvis = null;
            _activeMountContainer = null;
            _activeMountModelTransform = null;
            _activeMountYawOffset = yawOffset;
            _activeRiderSeatOffset = GetMountRiderSeatOffset(mountModelId);

            if (_activeMountGroupInstance == null)
                return;

            _activeMountGroupInstance.SetActive(true);
            _activeMountContainer = _activeMountGroupInstance.transform;

            var mountObj = _activeMountGroupInstance.transform.Find("MountModel");
            var riderObj = _activeMountGroupInstance.transform.Find("RiderModel");

            if (mountObj != null)
            {
                mountObj.gameObject.SetActive(true);
                _activeMountModelTransform = mountObj;
                foreach (var smr in mountObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.enabled = true;
                    smr.updateWhenOffscreen = true;
                }
                var mAnim = mountObj.GetComponent<Animator>();
                string targetMountClip = playRunAnim ? mountRunClip : mountIdleClip;
                PlayClipOnAnimator(mAnim, targetMountClip, playRunAnim ? "Run" : "Idle");
                _activeMountSaddle = FindChildRecursive(mountObj, "Saddle") ?? FindChildRecursive(mountObj, "b_saddle");
            }

            if (riderObj != null)
            {
                riderObj.gameObject.SetActive(showRider);
                if (showRider)
                {
                    _activeMountRider = riderObj;
                    _activeMountRiderPelvis = FindChildRecursive(riderObj, "b_Pelvis") ?? FindChildRecursive(riderObj, "Pelvis");
                    foreach (var smr in riderObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        smr.enabled = true;
                        smr.updateWhenOffscreen = true;
                    }
                    if (_activeMountModelTransform != null)
                        riderObj.localRotation = _activeMountModelTransform.localRotation * Quaternion.Euler(0f, -_activeMountYawOffset, 0f);
                    var rAnim = riderObj.GetComponent<Animator>();
                    string targetRiderClip = playRunAnim ? riderRunClip : riderIdleClip;
                    PlayClipOnAnimator(rAnim, targetRiderClip, "Idle_ZuoQiShanYang");
                    SyncRiderToSaddle();
                }
            }
        }

        private GameObject BuildMountShowcaseGroup(string mountModelId, float yawOffset, Vector3 posedSpan, float posedMinY)
        {
            if (_turntableRoot == null) return null;

            GameObject mountPrefab = LoadModelPrefab(mountModelId);
            if (mountPrefab == null) return null;

            var group = new GameObject($"ShowcaseMount_{mountModelId}");
            group.transform.SetParent(_turntableRoot, false);
            group.transform.localPosition = Vector3.zero;
            group.transform.localRotation = Quaternion.identity;

            // 1. Compute balanced pedestal scale preserving exact 1:1 original Mount:Rider proportions
            float targetScale;
            if (string.Equals(mountModelId, "HT_ZQ_ZuoQiShanYang", StringComparison.OrdinalIgnoreCase))
            {
                targetScale = 0.72f;
            }
            else if (string.Equals(mountModelId, "HT_ZQ_JDPiKaQiu", StringComparison.OrdinalIgnoreCase))
            {
                // Pikachu-Dynamax has a 10.3m tail span; scale by body size so it looks authentically massive on the pedestal
                targetScale = 0.56f;
            }
            else if (string.Equals(mountModelId, "HT_ZQ_ZheErNiYaSi", StringComparison.OrdinalIgnoreCase))
            {
                // Xerneas has 4.7m antler span; scale so its stag body matches Koraidon/Cobalion while antlers fit below the card
                targetScale = 0.55f;
            }
            else
            {
                float spanX = posedSpan.x > 0.1f ? posedSpan.x : 2.2f;
                float spanY = posedSpan.y > 0.1f ? posedSpan.y : 2.0f;
                float spanZ = posedSpan.z > 0.1f ? posedSpan.z : 2.5f;
                float maxHoriz = Mathf.Max(spanX, spanZ);
                float scaleByH = 2.15f / spanY;
                float scaleByW = 3.85f / maxHoriz;
                targetScale = Mathf.Clamp(Mathf.Min(scaleByH, scaleByW), 0.42f, 0.90f);
            }

            // Ground / flying elevation alignment on hologram pedestal (Y=0)
            float desiredMinY = (posedMinY > 0.22f) ? 0.22f : 0f;
            float yOffset = desiredMinY - (posedMinY * targetScale);

            var mountInst = Instantiate(mountPrefab, group.transform);
            mountInst.name = "MountModel";
            mountInst.transform.localPosition = new Vector3(0f, yOffset, 0f);
            // UE3->Unity .pchar models face -Z; add 180 deg so Mounts face the camera like Costumes/Dolls
            mountInst.transform.localRotation = Quaternion.Euler(0f, 180f + yawOffset, 0f);
            mountInst.transform.localScale = Vector3.one * targetScale;
            DisableColliders(mountInst);

            // 2. Instantiate Protagonist Rider at exact 1:1 Mount proportion (matches original game)
            GameObject protagPrefab = LoadModelPrefab("HT_ZJ_ZhuJueNan_Profile") ?? LoadModelPrefab("HT_ZJ_ZhuJueNan");
            if (protagPrefab != null)
            {
                var riderInst = Instantiate(protagPrefab, group.transform);
                riderInst.name = "RiderModel";
                riderInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                riderInst.transform.localScale = Vector3.one * targetScale;
                DisableColliders(riderInst);
            }

            return group;
        }

        public GameObject GetModelPrefab(string modelId) => LoadModelPrefab(modelId);

        private GameObject LoadModelPrefab(string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return null;
            if (_prefabLookup.TryGetValue(modelId, out var prefab) && prefab != null)
                return prefab;

#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/ProfileModels/{modelId}.prefab");
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/NPCs/{modelId}.prefab");
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/Protagonist/{modelId}.prefab");
            if (prefab != null)
                _prefabLookup[modelId] = prefab;
#endif
            return prefab;
        }

        private static void PlayClipOnAnimator(Animator anim, string primaryClip, string fallbackPrefix)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.speed = 1f;
            anim.Rebind();
            anim.Update(0f);

            if (!string.IsNullOrEmpty(primaryClip) && HasState(anim, primaryClip))
            {
                anim.Play(primaryClip, 0, 0f);
                anim.Update(0f);
                return;
            }
            if (!string.IsNullOrEmpty(fallbackPrefix) && HasState(anim, fallbackPrefix))
            {
                anim.Play(fallbackPrefix, 0, 0f);
                anim.Update(0f);
                return;
            }
            if (HasState(anim, "Idle_A"))
            {
                anim.Play("Idle_A", 0, 0f);
                anim.Update(0f);
            }
        }

        private void LateUpdate()
        {
            SyncRiderToSaddle();
        }

        private void SyncRiderToSaddle()
        {
            if (_activeMountGroupInstance == null || !_activeMountGroupInstance.activeInHierarchy)
                return;
            if (_activeMountRider == null || !_activeMountRider.gameObject.activeSelf || _activeMountContainer == null)
                return;

            if (_activeMountModelTransform != null)
                _activeMountRider.localRotation = _activeMountModelTransform.localRotation * Quaternion.Euler(0f, -_activeMountYawOffset, 0f);

            if (_activeMountSaddle != null)
            {
                Vector3 saddleLocal = _activeMountContainer.InverseTransformPoint(_activeMountSaddle.position);
                if (_activeMountRiderPelvis != null && _activeMountRider.localScale.y > 0.001f && _activeMountModelTransform != null)
                {
                    // Compensate for stage scale difference (mountScale vs riderScale) so the rider's pelvis
                    // lands at the exact authored 1:1 seat position on the Mount's back instead of sinking or floating.
                    Vector3 pelvisWorldDelta = _activeMountRiderPelvis.position - _activeMountRider.position;
                    Vector3 pelvisContainerDelta = _activeMountContainer.InverseTransformVector(pelvisWorldDelta);
                    float scaleRatioMinusOne = (_activeMountModelTransform.localScale.y / _activeMountRider.localScale.y) - 1f;
                    saddleLocal += pelvisContainerDelta * scaleRatioMinusOne;
                }
                float mountScale = _activeMountModelTransform != null ? _activeMountModelTransform.localScale.y : _activeMountRider.localScale.y;
                Vector3 seatOffsetContainer = _activeMountModelTransform != null
                    ? _activeMountContainer.InverseTransformVector(_activeMountModelTransform.TransformVector(_activeRiderSeatOffset))
                    : _activeRiderSeatOffset * mountScale;
                _activeMountRider.localPosition = saddleLocal + seatOffsetContainer;
            }
            else
            {
                _activeMountRider.localPosition = new Vector3(0f, 0.95f, 0f);
            }
        }

        private static Vector3 GetMountRiderSeatOffset(string mountModelId)
        {
            if (string.IsNullOrEmpty(mountModelId)) return Vector3.zero;
            if (string.Equals(mountModelId, "HT_ZQ_DaiLaJiWeng", StringComparison.OrdinalIgnoreCase))
                return new Vector3(0f, -0.12f, 0f);
            if (string.Equals(mountModelId, "HT_ZQ_MoTuoXi", StringComparison.OrdinalIgnoreCase))
                return new Vector3(0f, 0.10f, 0.28f);
            if (string.Equals(mountModelId, "HT_ZQ_GuLeDun", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mountModelId, "HT_ZQ_MiLeDun", StringComparison.OrdinalIgnoreCase))
                return new Vector3(0f, 0.08f, 0.14f);
            return Vector3.zero;
        }

        public void ShowSingleModel(string modelId, bool isDoll)
        {
            if (_mountedGroupInstance != null)
                _mountedGroupInstance.SetActive(false);

            if (_activeMountGroupInstance != null)
                _activeMountGroupInstance.SetActive(false);

            if (_activeSingleInstance != null)
                _activeSingleInstance.SetActive(false);

            if (string.IsNullOrEmpty(modelId))
                modelId = isDoll ? "HT_WO_PiKaQiu" : "HT_ZJ_ZhuLan";

            if (!_spawnedInstances.TryGetValue(modelId, out var inst) || inst == null)
            {
                if (!_prefabLookup.TryGetValue(modelId, out var prefab) || prefab == null)
                {
#if UNITY_EDITOR
                    string assetPath = $"Assets/Game/Characters/ProfileModels/{modelId}.prefab";
                    prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                    if (prefab == null)
                        prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/NPCs/{modelId}.prefab");
                    if (prefab == null)
                        prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/Protagonist/{modelId}.prefab");
#endif
                    if (prefab != null)
                        _prefabLookup[modelId] = prefab;
                }

                if (prefab == null)
                {
                    // Fallback to Cynthia for Costume or Pikachu Doll for Doll
                    string fallbackKey = isDoll ? "HT_WO_PiKaQiu" : "HT_ZJ_ZhuLan";
                    if (!_prefabLookup.TryGetValue(fallbackKey, out prefab) || prefab == null)
                        _prefabLookup.TryGetValue("HT_ZJ_ZhuJueNan", out prefab);
                }

                if (prefab != null && _turntableRoot != null)
                {
                    inst = Instantiate(prefab, _turntableRoot);
                    inst.name = $"Showcase3D_{modelId}";
                    inst.transform.localPosition = Vector3.zero;
                    // Fix facing direction: Character models in UE3/glTF face opposite or forward
                    // Rotate 180 degrees so they face the camera directly towards the front!
                    inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                    // Normalize model height & ground contact cleanly on the pedestal
                    float targetScale = isDoll ? 0.45f : 0.78f;
                    float yOffset = 0f;
                    var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (smr != null && smr.sharedMesh != null)
                    {
                        var verts = smr.sharedMesh.vertices;
                        float minY = float.MaxValue;
                        float maxY = float.MinValue;
                        for (int v = 0; v < verts.Length; v++)
                        {
                            float vy = verts[v].y;
                            if (vy < minY) minY = vy;
                            if (vy > maxY) maxY = vy;
                        }
                        float bodySpanY = (maxY > minY) ? (maxY - minY) : 2.2f;
                        if (bodySpanY > 0.25f)
                        {
                            // Original game proportions: Costumes stand ~1.65m tall on pedestal; Dolls stand ~1.05m tall
                            float wantH = isDoll ? 1.05f : 1.65f;
                            targetScale = Mathf.Clamp(wantH / bodySpanY, 0.30f, 0.95f);
                        }
                        if (minY < -0.01f && minY > -3.0f)
                        {
                            yOffset = -minY * targetScale;
                        }
                    }

                    inst.transform.localPosition = new Vector3(0f, yOffset, 0f);
                    inst.transform.localScale = Vector3.one * targetScale;
                    DisableColliders(inst);
                    _spawnedInstances[modelId] = inst;
                }
            }

            _activeSingleInstance = inst;
            if (_activeSingleInstance != null)
            {
                _activeSingleInstance.SetActive(true);
                PlayDefaultAnimation(_activeSingleInstance);

                // Ground-align using posed SkinnedMeshRenderer bounds so sitting/floating animations (e.g. Olympia) don't sink into the pedestal
                var posedSmr = _activeSingleInstance.GetComponentInChildren<SkinnedMeshRenderer>();
                if (posedSmr != null && _turntableRoot != null)
                {
                    float minWorldY = posedSmr.bounds.min.y - _turntableRoot.position.y;
                    if (minWorldY < -0.02f || minWorldY > 0.35f)
                    {
                        var lp = _activeSingleInstance.transform.localPosition;
                        _activeSingleInstance.transform.localPosition = new Vector3(lp.x, lp.y - minWorldY, lp.z);
                    }
                }
            }
        }

        private static void PlayDefaultAnimation(GameObject go)
        {
            if (go == null) return;
            var animators = go.GetComponentsInChildren<Animator>(true);
            foreach (var anim in animators)
            {
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.speed = 1f;
                anim.Rebind();
                anim.Update(0f);
                if (HasState(anim, "Idle_A"))
                    anim.Play("Idle_A", 0, 0f);
                else if (HasState(anim, "Idle"))
                    anim.Play("Idle", 0, 0f);
                anim.Update(0f);
            }
        }

        private static void DisableColliders(GameObject go)
        {
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                col.enabled = false;
        }

        private static Transform FindChildRecursive(Transform parent, string exactOrPartialName)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (string.Equals(c.name, exactOrPartialName, StringComparison.OrdinalIgnoreCase) ||
                    c.name.IndexOf(exactOrPartialName, StringComparison.OrdinalIgnoreCase) >= 0)
                    return c;
                var hit = FindChildRecursive(c, exactOrPartialName);
                if (hit != null) return hit;
            }
            return null;
        }
    }
}
