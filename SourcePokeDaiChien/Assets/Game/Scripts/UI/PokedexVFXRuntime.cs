using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace PokeMaster.UI
{
    /// <summary>
    /// Authentic Per-Pokémon 3D VFX Runtime for the PokéDex Stage.
    /// Reconstructs the original game's UE3 ParticleSystems, decoded VFX textures, and 3D VFX StaticMeshes
    /// attached to each Pokémon's exact animated skeletal bone & socket offset (no procedural substitutes).
    /// </summary>
    public static class PokedexVFXRuntime
    {
#pragma warning disable CS0649
        [Serializable]
        private class PokemonVfxRecord
        {
            public string modelKey;
            public List<VfxAttachmentDto> attachments;
        }

        [Serializable]
        private class VfxAttachmentDto
        {
            public string bone;
            public float[] pos;
            public float[] rot;
            public float scale;
            public string psys;
        }

        [Serializable]
        private class VfxEmitterFlatDto
        {
            public string type;
            public string mesh;
            public float meshExt;
            public float[] meshExt3;
            public string tex;
            public string mask;
            public string blend;
            public float[] pan;
            public float[] uvs;
            public int[] sub;
            public bool local;
            public float dur;
            public float rate;
            public int burst;
            public float[] bursts;
            public string sa;
            public string axLock;
            public float[] life;
            public float[] sMin;
            public float[] sMax;
            public float[] sCurv;
            public float[] sCurvX;
            public float[] sCurvY;
            public float[] sCurvZ;
            public float[] vMin;
            public float[] vMax;
            public float vRad;
            public float[] lMin;
            public float[] lMax;
            public float rad;
            public float rMin;
            public float rMax;
            public float rrMin;
            public float rrMax;
            public float[] mRot;
            public float[] mRotMax;
            public float[] mRotR;
            public float[] mRotRMax;
            public float[] orbOff;
            public float[] orbRate;
            public float[] colFlat;
            public float[] alp;
        }

        [Serializable]
        private class ParticleSystemFlatRecord
        {
            public string name;
            public List<VfxEmitterFlatDto> emitters;
        }

        [Serializable]
        private class VfxManifestFlatRoot
        {
            public List<PokemonVfxRecord> pokemonVfx;
            public List<ParticleSystemFlatRecord> particleSystems;
        }
#pragma warning restore CS0649

        private static bool _loaded;
        private static Dictionary<string, List<VfxAttachmentDto>> _pokemonVfxMap;
        private static Dictionary<string, List<VfxEmitterFlatDto>> _psysMap;

        private static readonly Dictionary<string, Texture2D> _texCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Mesh> _meshCache =
            new Dictionary<string, Mesh>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Material> _matCache =
            new Dictionary<string, Material>(StringComparer.Ordinal);

        private static Texture2D _fallbackSoftGlow;
        private static Shader _vfxShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetRuntimeCaches()
        {
            _loaded = false;
            _pokemonVfxMap = null;
            _psysMap = null;
            _texCache.Clear();
            _meshCache.Clear();
            _matCache.Clear();
            _vfxShader = null;
            _fallbackSoftGlow = null;
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _pokemonVfxMap = new Dictionary<string, List<VfxAttachmentDto>>(StringComparer.OrdinalIgnoreCase);
            _psysMap = new Dictionary<string, List<VfxEmitterFlatDto>>(StringComparer.OrdinalIgnoreCase);

            string jsonText = null;
#if UNITY_EDITOR
            string diskPath = Path.Combine(Application.dataPath, "Resources/Pokedex/VFX/pokedex_vfx_manifest.json");
            if (File.Exists(diskPath))
                jsonText = File.ReadAllText(diskPath);
#endif
            if (string.IsNullOrEmpty(jsonText))
            {
                var ta = Resources.Load<TextAsset>("Pokedex/VFX/pokedex_vfx_manifest");
                if (ta != null) jsonText = ta.text;
            }
            if (string.IsNullOrEmpty(jsonText))
                return;

            try
            {
                var root = JsonUtility.FromJson<VfxManifestFlatRoot>(jsonText);
                if (root == null) return;
                if (root.pokemonVfx != null)
                {
                    for (int i = 0; i < root.pokemonVfx.Count; i++)
                    {
                        var r = root.pokemonVfx[i];
                        if (r != null && !string.IsNullOrEmpty(r.modelKey) && r.attachments != null && r.attachments.Count > 0)
                            _pokemonVfxMap[r.modelKey] = r.attachments;
                    }
                }
                if (root.particleSystems != null)
                {
                    for (int i = 0; i < root.particleSystems.Count; i++)
                    {
                        var ps = root.particleSystems[i];
                        if (ps != null && !string.IsNullOrEmpty(ps.name) && ps.emitters != null && ps.emitters.Count > 0)
                            _psysMap[ps.name] = ps.emitters;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PokedexVFX] Failed parsing manifest: {ex.Message}");
            }
        }

        private enum GlobalAuraKind
        {
            None = 0,
            SynergyGround = 1,   // HT_FX_gongming_suishen_01 (golden/cyan/rainbow pedestal ring & magic disc)
            SynergyBody = 2,     // HT_FX_BUFF_GM_Big / Small (crimson roaring body aura)
            OverlordBody = 3,    // HT_FX_BUFF_BZ_Big / Big02 / Small (golden roaring body aura)
            DynamaxCyclone = 4,  // HT_FX_chongwuhuanrao* (swirling purple/crimson/magenta rings)
            GroundFireRing = 5,  // HT_FX_RiShiNaiKeLuoZiMa_suishen_02 (blazing fire ring + rising embers under feet)
        }

        private static float _currentBodyHeightFactor = 1f;

        // Ratio of the Pokémon's real height above the pedestal to the reference 1.85 m stage height,
        // so body flame auras hug the actual body instead of floating above short / horizontal models.
        private static float ComputeBodyHeightFactor(Transform modelRoot, Transform holderRoot)
        {
            if (modelRoot == null || holderRoot == null) return 1f;
            var smrs = modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool any = false;
            float topY = float.MinValue;
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i] == null || smrs[i].sharedMesh == null) continue;
                var bounds = smrs[i].bounds;
                if (bounds.size.sqrMagnitude < 1e-6f) continue;
                topY = Mathf.Max(topY, holderRoot.InverseTransformPoint(bounds.max).y);
                any = true;
            }
            if (!any) return 1f;
            float h = Mathf.Max(0.1f, topY);
            return Mathf.Clamp(h / 1.85f, 0.5f, 1f);
        }

        private static GlobalAuraKind ClassifyGlobalAura(string psysName)
        {
            if (string.IsNullOrEmpty(psysName)) return GlobalAuraKind.None;
            if (psysName.IndexOf("gongming_suishen", StringComparison.OrdinalIgnoreCase) >= 0)
                return GlobalAuraKind.SynergyGround;
            if (psysName.IndexOf("RiShiNaiKeLuoZiMa_suishen_02", StringComparison.OrdinalIgnoreCase) >= 0)
                return GlobalAuraKind.GroundFireRing;
            if (psysName.IndexOf("BUFF_GM", StringComparison.OrdinalIgnoreCase) >= 0)
                return GlobalAuraKind.SynergyBody;
            if (psysName.IndexOf("BUFF_BZ", StringComparison.OrdinalIgnoreCase) >= 0)
                return GlobalAuraKind.OverlordBody;
            if (psysName.IndexOf("chongwuhuanrao", StringComparison.OrdinalIgnoreCase) >= 0)
                return GlobalAuraKind.DynamaxCyclone;
            return GlobalAuraKind.None;
        }

        private static void AttachGlobalAuraInPedestalSpace(
            string psysName,
            GlobalAuraKind kind,
            List<VfxEmitterFlatDto> emitters,
            Transform holderRoot,
            float attScale,
            bool isDynamaxPokemon,
            bool isResonantPokemon,
            List<ParticleSystem> created)
        {
            // Spawn shared global auras in normalized holderRoot pedestal space (1 unit = 1 real stage meter,
            // pedestal diameter = 2.72m centered at (0,0,0), every Pokémon height ~1.85m) so every Synergy,
            // OverLoad, and Dynamax Pokémon has the exact prominent aura scale & placement of the original game!
            var auraGo = new GameObject($"VFX_Global_{psysName}");
            auraGo.transform.SetParent(holderRoot, false);
            auraGo.transform.localRotation = Quaternion.identity;

            float auraScale;
            float baseY;
            float targetRadius;
            float maxRiseHeight;
            float scMul = Mathf.Clamp(attScale > 0.01f ? attScale : 1f, 0.80f, 1.15f);
            switch (kind)
            {
                case GlobalAuraKind.SynergyGround:
                    // Authentic UE3 proportions of HT_FX_gongming_suishen_01 wrapping around the Pokémon's stance across the 2.72m pedestal
                    auraScale = 0.48f * scMul;
                    baseY = 0.03f;
                    targetRadius = 2.55f / auraScale; // preserves exact relative diameters of all authentic UPK emitters
                    maxRiseHeight = 0.65f / auraScale;
                    break;
                case GlobalAuraKind.GroundFireRing:
                    // Authentic blazing ground fire vortex (HT_FX_RiShiNaiKeLuoZiMa_suishen_02) right under & around the Pokémon's feet!
                    // On Dynamax Resonant, keep fire tightly framing the feet so the outer rainbow Synergy ring stays crisp & unbleached.
                    auraScale = isResonantPokemon ? 0.24f : 0.28f;
                    baseY = 0.015f;
                    targetRadius = (isResonantPokemon ? 1.12f : 1.24f) / auraScale;
                    maxRiseHeight = 0.90f / auraScale;
                    break;
                case GlobalAuraKind.DynamaxCyclone:
                    auraScale = 0.36f;
                    baseY = 0.08f;
                    targetRadius = 1.62f / auraScale; // bold wide orbital rings wrapping body
                    maxRiseHeight = 1.44f / auraScale; // dual staggered spiral rings across lower legs & torso
                    break;
                case GlobalAuraKind.SynergyBody:
                case GlobalAuraKind.OverlordBody:
                default:
                    auraScale = isDynamaxPokemon ? 0.45f : 0.42f;
                    baseY = isDynamaxPokemon ? 0.02f : 0.10f;
                    targetRadius = (isDynamaxPokemon ? 1.36f : 1.15f) / auraScale;
                    // Low / horizontal Pokémon (Reshiram, Kyurem, Raikou...) must not get a 1.85 m tall flame column
                    maxRiseHeight = 1.65f * _currentBodyHeightFactor / auraScale;
                    break;
            }

            auraGo.transform.localPosition = new Vector3(0f, baseY, 0f);
            auraGo.transform.localScale = Vector3.one * auraScale;

            bool isGround = (kind == GlobalAuraKind.SynergyGround ||
                             kind == GlobalAuraKind.DynamaxCyclone ||
                             kind == GlobalAuraKind.GroundFireRing);
            SpawnEmitters(
                emitters,
                auraGo.transform,
                holderRoot,
                targetRadius,
                0f,
                true,
                isGround,
                false,
                kind,
                isDynamaxPokemon,
                isResonantPokemon,
                maxRiseHeight,
                created);
        }

        public static List<ParticleSystem> AttachVfxToPokemon(
            string modelKey,
            string rarity,
            string[] elements,
            Transform holderRoot,
            Transform modelRoot,
            Dictionary<string, Transform> boneByNameLower,
            string baseTier = "")
        {
            EnsureLoaded();
            var created = new List<ParticleSystem>();
            if (modelRoot == null) return created;

            _currentBodyHeightFactor = ComputeBodyHeightFactor(modelRoot, holderRoot);
            float modelScale = Mathf.Max(0.05f, modelRoot.localScale.x);
            float modelRadius = 0.95f / modelScale;
            bool isDynamax = string.Equals(rarity, "Dynamax", StringComparison.OrdinalIgnoreCase);
            bool isResonantPokemon = string.Equals(rarity, "Synergy", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(baseTier, "synergy", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(modelKey) && modelKey.IndexOf("GM", StringComparison.OrdinalIgnoreCase) >= 0);

            bool hasSynergyGround = false;
            bool hasDynamax = false;
            bool hasBodyFire = false;
            bool hasGroundFireRing = false;

            if (!string.IsNullOrEmpty(modelKey) && _pokemonVfxMap.TryGetValue(modelKey, out var attachments))
            {
                for (int i = 0; i < attachments.Count; i++)
                {
                    var att = attachments[i];
                    if (att == null || string.IsNullOrEmpty(att.psys)) continue;
                    if (!_psysMap.TryGetValue(att.psys, out var emitters) || emitters == null || emitters.Count == 0)
                        continue;

                    GlobalAuraKind gKind = ClassifyGlobalAura(att.psys);
                    if (gKind != GlobalAuraKind.None && holderRoot != null)
                    {
                        if (gKind == GlobalAuraKind.SynergyGround && hasSynergyGround) continue;
                        if (gKind == GlobalAuraKind.DynamaxCyclone && hasDynamax) continue;
                        if (gKind == GlobalAuraKind.GroundFireRing && hasGroundFireRing) continue;

                        string psysToUse = att.psys;
                        List<VfxEmitterFlatDto> emittersToUse = emitters;
                        // Ensure Resonant ("GM") Dynamax Pokémon always use crimson HT_FX_BUFF_GM_Big rather than yellow BUFF_BZ
                        if (isResonantPokemon && gKind == GlobalAuraKind.OverlordBody &&
                            _psysMap.TryGetValue("HT_FX_BUFF_GM_Big", out var gmBodyOverride) && gmBodyOverride.Count > 0)
                        {
                            psysToUse = "HT_FX_BUFF_GM_Big";
                            emittersToUse = gmBodyOverride;
                            gKind = GlobalAuraKind.SynergyBody;
                        }

                        if (gKind == GlobalAuraKind.SynergyGround) hasSynergyGround = true;
                        if (gKind == GlobalAuraKind.DynamaxCyclone) hasDynamax = true;
                        if (gKind == GlobalAuraKind.GroundFireRing) hasGroundFireRing = true;
                        if (gKind == GlobalAuraKind.SynergyBody || gKind == GlobalAuraKind.OverlordBody) hasBodyFire = true;

                        AttachGlobalAuraInPedestalSpace(psysToUse, gKind, emittersToUse, holderRoot, att.scale, isDynamax, isResonantPokemon, created);
                        continue;
                    }

                    Transform targetBone = ResolveBone(att.bone, modelRoot, boneByNameLower);
                    Vector3 boneOffset = (att.pos != null && att.pos.Length >= 3)
                        ? new Vector3(att.pos[0], att.pos[1], att.pos[2])
                        : Vector3.zero;
                    float sc = Mathf.Clamp(att.scale > 0.01f ? att.scale : 1f, 0.2f, 2.2f);
                    bool anchorFloor = IsGroundAttachment(att.bone, att.psys, boneOffset);
                    bool isBodyAura = IsBodyAuraAttachment(att.bone, att.psys);
                    bool isMouthCorner = (!string.IsNullOrEmpty(att.bone) &&
                        (att.bone.IndexOf("mouth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         att.bone.IndexOf("zui", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                        (!string.IsNullOrEmpty(att.psys) &&
                         att.psys.EndsWith("_tail_z02", StringComparison.OrdinalIgnoreCase) &&
                         Mathf.Abs(boneOffset.y) >= 0.04f);
                    bool isMouthOrEye = isMouthCorner ||
                        (!string.IsNullOrEmpty(att.psys) &&
                         (att.psys.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          att.psys.IndexOf("bzheianFengWang_suishen01", StringComparison.OrdinalIgnoreCase) >= 0));

                    Quaternion emitterRot = Quaternion.identity;
                    if (isMouthCorner && Mathf.Abs(boneOffset.y) >= 0.04f)
                    {
                        // Stream left/right mouth-corner flames laterally outward away from the eyes/face
                        emitterRot = Quaternion.Euler(15f, 0f, boneOffset.y > 0f ? 58f : -58f);
                    }

                    // Parent to modelRoot (upright Y-up space) and track targetBone or pedestal floor every frame!
                    var attGo = new GameObject($"VFX_{att.psys}_{i}");
                    attGo.transform.SetParent(modelRoot, false);
                    attGo.transform.localScale = Vector3.one * sc;

                    var follower = attGo.AddComponent<PokedexVfxBoneFollower>();
                    follower.targetBone = targetBone;
                    follower.modelRoot = modelRoot;
                    follower.holderRoot = holderRoot;
                    follower.boneLocalOffset = isMouthCorner ? boneOffset * 0.65f : boneOffset;
                    follower.localEmitterRotation = emitterRot;
                    follower.anchorToPedestalFloor = anchorFloor;
                    follower.SyncNow();

                    float floorLocalY = (-modelRoot.localPosition.y / modelScale) - attGo.transform.localPosition.y;
                    SpawnEmitters(emitters, attGo.transform, modelRoot, modelRadius, floorLocalY, isBodyAura, anchorFloor, isMouthOrEye, GlobalAuraKind.None, isDynamax, isResonantPokemon, 0f, created);
                }
            }

            // OverLoad Pokémon always receive their authentic golden Overlord body aura (HT_FX_BUFF_BZ_Big) if not already attached
            if (!hasBodyFire && holderRoot != null && string.Equals(rarity, "OverLoad", StringComparison.OrdinalIgnoreCase))
            {
                if (_psysMap.TryGetValue("HT_FX_BUFF_BZ_Big", out var bzEmitters) && bzEmitters.Count > 0)
                {
                    AttachGlobalAuraInPedestalSpace("HT_FX_BUFF_BZ_Big", GlobalAuraKind.OverlordBody, bzEmitters, holderRoot, 1f, false, false, created);
                    hasBodyFire = true;
                }
            }

            // Synergy Pokémon always receive their authentic crimson Synergy body aura (HT_FX_BUFF_GM_Big) if not already attached
            if (!hasBodyFire && holderRoot != null && string.Equals(rarity, "Synergy", StringComparison.OrdinalIgnoreCase))
            {
                if (_psysMap.TryGetValue("HT_FX_BUFF_GM_Big", out var gmBodyEms) && gmBodyEms.Count > 0)
                {
                    AttachGlobalAuraInPedestalSpace("HT_FX_BUFF_GM_Big", GlobalAuraKind.SynergyBody, gmBodyEms, holderRoot, 1f, false, true, created);
                    hasBodyFire = true;
                }
            }

            // Synergy & Dynamax Resonant ("GM") Pokémon always receive the authentic rainbow Synergy ground ring
            if (!hasSynergyGround && holderRoot != null && isResonantPokemon)
            {
                if (_psysMap.TryGetValue("HT_FX_gongming_suishen_01", out var gmGround) && gmGround.Count > 0)
                {
                    AttachGlobalAuraInPedestalSpace("HT_FX_gongming_suishen_01", GlobalAuraKind.SynergyGround, gmGround, holderRoot, 1f, isDynamax, true, created);
                }
            }

            // All Dynamax & Dynamax Resonant Pokémon receive the complete authentic Dynamax ground fire + roaring fire aura + swirling cyclone!
            if (isDynamax && holderRoot != null)
            {
                if (!hasGroundFireRing && _psysMap.TryGetValue("HT_FX_RiShiNaiKeLuoZiMa_suishen_02", out var groundFire) && groundFire.Count > 0)
                {
                    AttachGlobalAuraInPedestalSpace("HT_FX_RiShiNaiKeLuoZiMa_suishen_02", GlobalAuraKind.GroundFireRing, groundFire, holderRoot, 1f, true, isResonantPokemon, created);
                    hasGroundFireRing = true;
                }

                if (!hasBodyFire)
                {
                    string bodyFireName = isResonantPokemon ? "HT_FX_BUFF_GM_Big" : "HT_FX_BUFF_BZ_Big";
                    GlobalAuraKind bodyFireKind = isResonantPokemon ? GlobalAuraKind.SynergyBody : GlobalAuraKind.OverlordBody;
                    if (_psysMap.TryGetValue(bodyFireName, out var bodyFireEmitters) && bodyFireEmitters.Count > 0)
                    {
                        AttachGlobalAuraInPedestalSpace(bodyFireName, bodyFireKind, bodyFireEmitters, holderRoot, 1f, true, isResonantPokemon, created);
                        hasBodyFire = true;
                    }
                }

                if (!hasDynamax && _psysMap.TryGetValue("HT_FX_chongwuhuanrao", out var dmaxEmitters) && dmaxEmitters.Count > 0)
                {
                    AttachGlobalAuraInPedestalSpace("HT_FX_chongwuhuanrao", GlobalAuraKind.DynamaxCyclone, dmaxEmitters, holderRoot, 1f, true, isResonantPokemon, created);
                    hasDynamax = true;
                }
            }

            return created;
        }

        private static bool IsGroundAttachment(string boneName, string psysName, Vector3 offset)
        {
            if (!string.IsNullOrEmpty(psysName) &&
                (psysName.IndexOf("chongwuhuanrao", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 psysName.IndexOf("gongming_suishen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 psysName.IndexOf("liyuwang_idle_smoke", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 psysName.IndexOf("LiLiAiDeLiuWei_s_1", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }
            if (!string.IsNullOrEmpty(boneName) &&
                string.Equals(boneName, "b_Root", StringComparison.OrdinalIgnoreCase) &&
                Mathf.Abs(offset.y) < 0.35f)
            {
                return true;
            }
            return false;
        }

        private static bool IsBodyAuraAttachment(string boneName, string psysName)
        {
            if (!string.IsNullOrEmpty(psysName) &&
                (psysName.IndexOf("BUFF_BZ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 psysName.IndexOf("BUFF_GM", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 psysName.IndexOf("huanrao", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 psysName.IndexOf("suishen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 psysName.IndexOf("changtai", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }
            if (!string.IsNullOrEmpty(boneName) &&
                (string.Equals(boneName, "b_Spine", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(boneName, "b_Spine1", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(boneName, "b_Pelvis", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(boneName, "b_Root", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
            return false;
        }

        public static void PrewarmAndPlay(GameObject pokemonRoot, List<ParticleSystem> systems)
        {
            if (pokemonRoot != null)
            {
                // Sync all bone followers to the evaluated frame-0 pose BEFORE prewarming particles!
                var followers = pokemonRoot.GetComponentsInChildren<PokedexVfxBoneFollower>(true);
                for (int i = 0; i < followers.Length; i++)
                    followers[i].SyncNow();
            }

            if (systems == null) return;
            for (int i = 0; i < systems.Count; i++)
            {
                var ps = systems[i];
                if (ps == null) continue;
                ps.Clear(true);
                bool isBurstDriven = ps.emission.rateOverTime.constantMax <= 0.05f;
                float dur = ps.main.duration;
                // Multi-wave 2.0s Dynamax cyclones simulate past 1 full loop (2.45s) so BOTH lower & upper spiral rings appear immediately!
                float simTime = (isBurstDriven && dur >= 1.8f)
                    ? 2.45f
                    : (isBurstDriven ? 0.42f : Mathf.Clamp(dur * 0.65f, 0.55f, 1.4f));
                ps.Simulate(simTime, true, true, false);
                ps.Play(true);
            }
        }

        private static Transform ResolveBone(string boneName, Transform modelRoot, Dictionary<string, Transform> boneMap)
        {
            if (!string.IsNullOrEmpty(boneName) && boneMap != null)
            {
                string key = boneName.ToLowerInvariant();
                if (boneMap.TryGetValue(key, out var tf) && tf != null)
                    return tf;
                foreach (var kv in boneMap)
                {
                    if (kv.Value != null &&
                        (kv.Key.StartsWith(key, StringComparison.OrdinalIgnoreCase) ||
                         kv.Key.EndsWith(key, StringComparison.OrdinalIgnoreCase)))
                    {
                        return kv.Value;
                    }
                }
            }
            if (boneMap != null && boneMap.TryGetValue("b_root", out var rootTf) && rootTf != null)
                return rootTf;
            return modelRoot;
        }

        private static Transform FindCenterBone(Transform modelRoot, Dictionary<string, Transform> boneMap)
        {
            if (boneMap != null)
            {
                string[] prefs = { "b_spine1", "b_spine", "b_pelvis", "b_root" };
                for (int i = 0; i < prefs.Length; i++)
                {
                    if (boneMap.TryGetValue(prefs[i], out var tf) && tf != null)
                        return tf;
                }
            }
            return modelRoot;
        }

        /// <summary>
        /// Safely configures VelocityOverLifetime with EVERY curve strictly in TwoConstants mode
        /// so Unity NEVER emits "Particle Velocity curves must all be in the same mode"!
        /// </summary>
        private static void ConfigureVelocitySafe(
            ParticleSystem ps,
            Vector3 vMin,
            Vector3 vMax,
            float orbitalY,
            float radial)
        {
            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.Local;

            var zero = new ParticleSystem.MinMaxCurve(0f, 0f);
            vol.x = new ParticleSystem.MinMaxCurve(Mathf.Min(vMin.x, vMax.x), Mathf.Max(vMin.x, vMax.x));
            vol.y = new ParticleSystem.MinMaxCurve(Mathf.Min(vMin.y, vMax.y), Mathf.Max(vMin.y, vMax.y));
            vol.z = new ParticleSystem.MinMaxCurve(Mathf.Min(vMin.z, vMax.z), Mathf.Max(vMin.z, vMax.z));
            vol.orbitalX = zero;
            vol.orbitalY = new ParticleSystem.MinMaxCurve(orbitalY, orbitalY);
            vol.orbitalZ = zero;
            vol.orbitalOffsetX = zero;
            vol.orbitalOffsetY = zero;
            vol.orbitalOffsetZ = zero;
            vol.radial = new ParticleSystem.MinMaxCurve(radial, radial);
            vol.speedModifier = new ParticleSystem.MinMaxCurve(1f, 1f);
        }

        private static void SpawnEmitters(
            List<VfxEmitterFlatDto> emitters,
            Transform attachTf,
            Transform simSpaceRoot,
            float modelRadius,
            float floorLocalY,
            bool isBodyAura,
            bool anchorFloor,
            bool isMouthOrEye,
            GlobalAuraKind globalKind,
            bool isDynamaxPokemon,
            bool isResonantPokemon,
            float maxRiseHeight,
            List<ParticleSystem> outList)
        {
            for (int i = 0; i < emitters.Count; i++)
            {
                var em = emitters[i];
                if (em == null) continue;

                // In 1010344432.upk + 2965902582.upk, HT_FX_GouHunYan_baoqi05 uses MAVS_MaskTextureRed with null MobileMaskTexture
                // (evaluates to 0 alpha on UE3 Mobile ES2; rendering it unmasked creates a hard-edged white saucer over the pedestal)
                bool isSynergyGround = (globalKind == GlobalAuraKind.SynergyGround);
                bool isGroundFireRing = (globalKind == GlobalAuraKind.GroundFireRing);
                bool isBodyFireAura = (globalKind == GlobalAuraKind.OverlordBody || globalKind == GlobalAuraKind.SynergyBody);
                bool isDynamaxCyclone = (globalKind == GlobalAuraKind.DynamaxCyclone);
                if (isSynergyGround &&
                    string.Equals(em.tex, "HT_FX_GouHunYan_gouhunyan01", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                // T_FX_move_001 in HT_FX_BUFF_GM_Big is a UE3 refraction normal sprite; rendering it as white alpha creates a grey smudge
                if (isBodyFireAura &&
                    string.Equals(em.tex, "T_FX_move_001", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool isMesh = string.Equals(em.type, "mesh", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(em.mesh);
                Mesh vfxMesh = isMesh ? LoadVfxMesh(em.mesh) : null;
                if (isMesh && vfxMesh == null)
                {
                    // NEVER convert a 3D ring/aura mesh emitter into a vertical 2D Billboard sprite!
                    continue;
                }

                // For 180-deg half-arc ground rings with 360-deg random yaw (e.g. huoqiuyuanhuan + keleiseliya_glow01, burst=3),
                // distribute into 3 symmetric 120-deg sectors around Y so the ring is ALWAYS 100% centered on the pedestal (never lopsided on one side!)
                bool isSymmetricGroundArc = isMesh && isSynergyGround &&
                    string.Equals(em.mesh, "huoqiuyuanhuan", StringComparison.OrdinalIgnoreCase);
                int sectorCount = isSymmetricGroundArc ? 3 : 1;

                for (int sectorIdx = 0; sectorIdx < sectorCount; sectorIdx++)
                {
                var go = new GameObject(sectorCount > 1 ? $"Em_{i}_S{sectorIdx}" : $"Em_{i}");
                go.transform.SetParent(attachTf, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = isSymmetricGroundArc
                    ? Quaternion.Euler(0f, sectorIdx * (360f / sectorCount), 0f)
                    : Quaternion.identity;
                go.transform.localScale = Vector3.one;

                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                float lMin = (em.life != null && em.life.Length >= 2) ? Mathf.Clamp(em.life[0], 0.1f, 6.0f) : 0.8f;
                float lMax = (em.life != null && em.life.Length >= 2) ? Mathf.Clamp(em.life[1], lMin, 6.0f) : 1.2f;
                float rawDur = Mathf.Clamp(em.dur > 0.05f ? em.dur : 1.0f, 0.25f, 8.0f);
                if (isSynergyGround)
                {
                    // Match original showroom idle dilation: seamless wave-to-wave flow with zero 1-second dead blank gap
                    rawDur = 1.05f;
                    main.simulationSpeed = 0.55f;
                }
                main.duration = rawDur;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.useUnscaledTime = true;
                main.maxParticles = isMesh ? (isBodyAura ? 16 : 8) : 40;

                if (em.local)
                {
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                }
                else
                {
                    main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                    main.customSimulationSpace = simSpaceRoot;
                }

                main.startLifetime = new ParticleSystem.MinMaxCurve(lMin, lMax);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0f);

                // Size configuration (true per-axis mesh bounds * per-axis peak visible sCurv)
                bool isHorizDisc = !isMesh && string.Equals(em.axLock, "Z", StringComparison.OrdinalIgnoreCase);
                bool isVelStretch = !isMesh && string.Equals(em.sa, "vel", StringComparison.OrdinalIgnoreCase);
                float peakSC = ComputePeakVisibleSizeCurve(em);
                float physSize;
                bool dimLargeGlow = false;
                bool isFlatGroundMesh = false;
                if (isMesh)
                {
                    float sx0 = GetArr(em.sMin, 0, 1f), sy0 = GetArr(em.sMin, 1, 1f), sz0 = GetArr(em.sMin, 2, 1f);
                    float sx1 = Mathf.Max(sx0, GetArr(em.sMax, 0, sx0));
                    float sy1 = Mathf.Max(sy0, GetArr(em.sMax, 1, sy0));
                    float sz1 = Mathf.Max(sz0, GetArr(em.sMax, 2, sz0));

                    float defExt = Mathf.Max(0.08f, em.meshExt > 0.001f ? em.meshExt : 0.50f);
                    float ex = (em.meshExt3 != null && em.meshExt3.Length >= 3 && em.meshExt3[0] > 0.001f) ? em.meshExt3[0] : defExt;
                    float ey = (em.meshExt3 != null && em.meshExt3.Length >= 3 && em.meshExt3[1] > 0.001f) ? em.meshExt3[1] : defExt;
                    float ez = (em.meshExt3 != null && em.meshExt3.Length >= 3 && em.meshExt3[2] > 0.001f) ? em.meshExt3[2] : defExt;
                    isFlatGroundMesh = isGroundFireRing || (anchorFloor && (ey < ex * 0.45f));

                    if (isGroundFireRing)
                    {
                        // Keep megaliekongzuo_ring_z01 ground fire circular on XZ and knee-height on Y so flames frame feet cleanly
                        float sHoriz0 = 0.5f * (sx0 + sz0);
                        float sHoriz1 = 0.5f * (sx1 + sz1);
                        sx0 = sz0 = sHoriz0;
                        sx1 = sz1 = sHoriz1;
                        sy0 *= 0.36f;
                        sy1 *= 0.36f;
                    }

                    float peakX = ComputePeakAxisSizeCurve(em.sCurvX, em.alp, peakSC);
                    float peakY = ComputePeakAxisSizeCurve(em.sCurvY, em.alp, peakSC);
                    float peakZ = ComputePeakAxisSizeCurve(em.sCurvZ, em.alp, peakSC);
                    float physMax = Mathf.Max(sx1 * ex * peakX, Mathf.Max(sy1 * ey * peakY, sz1 * ez * peakZ));
                    float maxAllowed = (globalKind != GlobalAuraKind.None)
                        ? modelRadius * 1.45f
                        : modelRadius * (isBodyAura ? 1.48f : (isMouthOrEye ? 0.36f : 1.15f));
                    if (physMax > maxAllowed && physMax > 0.001f)
                    {
                        float k = maxAllowed / physMax;
                        sx0 *= k; sy0 *= k; sz0 *= k;
                        sx1 *= k; sy1 *= k; sz1 *= k;
                        physMax = maxAllowed;
                    }
                    // Give Dynamax cyclone bands authentic ribbon thickness matching the original game reference
                    if (isDynamaxCyclone)
                    {
                        sy0 *= 1.75f;
                        sy1 *= 1.75f;
                    }
                    physSize = physMax;

                    main.startSize3D = true;
                    main.startSizeX = new ParticleSystem.MinMaxCurve(Mathf.Clamp(sx0, 0.03f, 26f), Mathf.Clamp(sx1, 0.03f, 26f));
                    main.startSizeY = new ParticleSystem.MinMaxCurve(Mathf.Clamp(sy0, 0.03f, 26f), Mathf.Clamp(sy1, 0.03f, 26f));
                    main.startSizeZ = new ParticleSystem.MinMaxCurve(Mathf.Clamp(sz0, 0.03f, 26f), Mathf.Clamp(sz1, 0.03f, 26f));

                    float rx0 = GetArr(em.mRot, 0, 0f) * Mathf.Deg2Rad;
                    float ry0 = GetArr(em.mRot, 1, 0f) * Mathf.Deg2Rad;
                    float rz0 = GetArr(em.mRot, 2, 0f) * Mathf.Deg2Rad;
                    float rx1 = GetArr(em.mRotMax, 0, rx0 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    float ry1 = GetArr(em.mRotMax, 1, ry0 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    float rz1 = GetArr(em.mRotMax, 2, rz0 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    if (isFlatGroundMesh)
                    {
                        // Lock flat ground ring meshes strictly horizontal (XZ plane, zero X/Z tilt!)
                        rx0 = rx1 = 0f;
                        rz0 = rz1 = 0f;
                        if (isSymmetricGroundArc)
                        {
                            // Sector yaw is already applied cleanly on go.transform.localRotation (0, 120, 240 deg)
                            ry0 = ry1 = 0f;
                        }
                    }
                    if (Mathf.Abs(rx0) + Mathf.Abs(ry0) + Mathf.Abs(rz0) + Mathf.Abs(rx1) + Mathf.Abs(ry1) + Mathf.Abs(rz1) > 0.001f)
                    {
                        main.startRotation3D = true;
                        main.startRotationX = new ParticleSystem.MinMaxCurve(Mathf.Min(rx0, rx1), Mathf.Max(rx0, rx1));
                        main.startRotationY = new ParticleSystem.MinMaxCurve(Mathf.Min(ry0, ry1), Mathf.Max(ry0, ry1));
                        main.startRotationZ = new ParticleSystem.MinMaxCurve(Mathf.Min(rz0, rz1), Mathf.Max(rz0, rz1));
                    }
                    else if (isBodyAura && ex < ez * 0.35f)
                    {
                        // Thin curved aura sheets (e.g. Mesh 5 in HT_FX_BUFF_BZ_* / HT_FX_BUFF_GM_*) face +X in UE3;
                        // wrap 360 deg around Y so the rising flame sheets surround the Pokémon from all angles!
                        main.startRotation3D = true;
                        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 0f);
                        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                    }
                }
                else
                {
                    // Sprite startSize is DIAMETER (2 * radius): allow horizontal pedestal discs & tail/wing sockets to span their authentic UPK size!
                    float maxSpriteAllowed = isHorizDisc
                        ? modelRadius * 2.15f
                        : (isGroundFireRing
                            ? 0.30f
                            : modelRadius * (isBodyAura ? 0.92f : (isMouthOrEye ? 0.36f : 0.82f)));
                    float minSpriteAllowed = isGroundFireRing ? 0.12f : 0.04f;
                    float s0 = Mathf.Clamp(GetArr(em.sMin, 0, 0.35f) * (isGroundFireRing ? 0.22f : 1f), minSpriteAllowed, maxSpriteAllowed);
                    float s1 = Mathf.Clamp(Mathf.Max(s0, GetArr(em.sMax, 0, s0) * (isGroundFireRing ? 0.24f : 1f)), s0, maxSpriteAllowed);
                    main.startSize = new ParticleSystem.MinMaxCurve(s0, s1);
                    physSize = s1;
                    dimLargeGlow = isBodyAura && !isGroundFireRing && !isHorizDisc && !isVelStretch && (s1 > modelRadius * 0.60f);

                    if (Mathf.Abs(em.rMin) + Mathf.Abs(em.rMax) > 0.01f)
                    {
                        float r0 = Mathf.Min(em.rMin, em.rMax) * Mathf.Deg2Rad;
                        float r1 = Mathf.Max(em.rMin, em.rMax) * Mathf.Deg2Rad;
                        main.startRotation = new ParticleSystem.MinMaxCurve(r0, r1);
                    }
                }

                // Size over lifetime curve (3D for mesh emitters, scalar for sprites; clamp flat ground ring Y height so it never extrudes vertically!)
                if (isMesh && em.sCurvX != null && em.sCurvX.Length >= 4 &&
                    em.sCurvY != null && em.sCurvY.Length >= 4 &&
                    em.sCurvZ != null && em.sCurvZ.Length >= 4)
                {
                    var sol = ps.sizeOverLifetime;
                    sol.enabled = true;
                    sol.separateAxes = true;
                    sol.x = BuildSizeCurve(em.sCurvX);
                    sol.y = BuildSizeCurve(em.sCurvY, isFlatGroundMesh ? 1.15f : 5.5f);
                    sol.z = BuildSizeCurve(em.sCurvZ);
                }
                else if (em.sCurv != null && em.sCurv.Length >= 4)
                {
                    var sol = ps.sizeOverLifetime;
                    sol.enabled = true;
                    sol.separateAxes = false;
                    sol.size = BuildSizeCurve(em.sCurv);
                }

                // 100% Authentic UE3 Color & Alpha over lifetime (supports 5-key curves at t=0, 0.25, 0.5, 0.75, 1.0)
                float peakHdr = 1.0f;
                {
                    var col = ps.colorOverLifetime;
                    col.enabled = true;
                    int nKeys = (em.alp != null && em.alp.Length >= 5 && em.colFlat != null && em.colFlat.Length >= 15) ? 5 : 4;
                    var grad = new Gradient();
                    var cKeys = new GradientColorKey[nKeys];
                    var aKeys = new GradientAlphaKey[nKeys];
                    float alphaMul = dimLargeGlow ? 0.55f : 1.0f;
                    if (isSynergyGround && string.Equals(em.mesh, "hupa_03", StringComparison.OrdinalIgnoreCase))
                    {
                        // Keep neutral white hupa_03 lightning subtle so it never bleaches the rainbow rings underneath
                        alphaMul = 0.16f;
                    }
                    else if (isSynergyGround && string.Equals(em.tex, "T_FX_dianbaobao_skd", StringComparison.OrdinalIgnoreCase))
                    {
                        alphaMul = 0.40f;
                    }
                    else if (isSynergyGround && string.Equals(em.tex, "glow_00159", StringComparison.OrdinalIgnoreCase))
                    {
                        alphaMul = 1.38f; // authentic 0.70 peak -> 0.97 vivid full-spectrum rainbow ring
                    }
                    else if (isSynergyGround && string.Equals(em.tex, "keleiseliya_glow01", StringComparison.OrdinalIgnoreCase))
                    {
                        alphaMul = 1.15f;
                    }
                    else if (isGroundFireRing)
                    {
                        alphaMul = 1.15f;
                    }
                    else if (isBodyFireAura && isDynamaxPokemon)
                    {
                        alphaMul = 1.50f;
                    }
                    else if (isDynamaxCyclone)
                    {
                        alphaMul = 1.10f;
                    }

                    for (int k = 0; k < nKeys; k++)
                    {
                        float t = (float)k / (nKeys - 1);
                        float r = (em.colFlat != null && em.colFlat.Length >= (k + 1) * 3) ? em.colFlat[k * 3 + 0] : 1f;
                        float g = (em.colFlat != null && em.colFlat.Length >= (k + 1) * 3) ? em.colFlat[k * 3 + 1] : 1f;
                        float b = (em.colFlat != null && em.colFlat.Length >= (k + 1) * 3) ? em.colFlat[k * 3 + 2] : 1f;
                        if (isGroundFireRing && !isMesh)
                        {
                            // Tint rising fire embers to match golden-orange (Dynamax) or crimson-orange (Dynamax Resonant) ground flames
                            r = 2.0f;
                            g = isResonantPokemon ? Mathf.Lerp(0.68f, 0.16f, t) : Mathf.Lerp(1.18f, 0.32f, t);
                            b = isResonantPokemon ? Mathf.Lerp(0.26f, 0.20f, t) : Mathf.Lerp(0.24f, 0.10f, t);
                        }
                        float mx = Mathf.Max(1f, Mathf.Max(r, Mathf.Max(g, b)));
                        if (mx > peakHdr) peakHdr = mx;
                        Color cKey = new Color(r / mx, g / mx, b / mx);
                        cKeys[k] = new GradientColorKey(cKey, t);

                        float a = (em.alp != null && em.alp.Length > k) ? Mathf.Clamp01(em.alp[k]) : (k == nKeys - 1 ? 0f : 0.9f);
                        aKeys[k] = new GradientAlphaKey(Mathf.Clamp01(a * alphaMul), t);
                    }
                    grad.SetKeys(cKeys, aKeys);
                    col.color = new ParticleSystem.MinMaxGradient(grad);
                }

                // Emission (authentic continuous rate and/or BurstList — cycleCount MUST be 1 per loop, NEVER 0!)
                {
                    var emis = ps.emission;
                    emis.enabled = true;
                    float maxMeshRate = isBodyAura ? 10.5f : 5.0f;
                    float rate = Mathf.Clamp(em.rate, 0f, isMesh ? maxMeshRate : 22f);
                    emis.rateOverTime = rate;
                    if (isSymmetricGroundArc)
                    {
                        // Each of the 3 symmetric 120-deg sector emitters fires 1 arc (3 total = authentic burst count 3)
                        emis.SetBursts(new[] { new ParticleSystem.Burst(0f, 1, 1, 1, main.duration) });
                    }
                    else if (isDynamaxCyclone && (em.bursts == null || em.bursts.Length < 4))
                    {
                        // Guarantee dual staggered waves (0.0s + 1.0s) even on single-burst _lkz variants so lower & upper bands coexist
                        emis.SetBursts(new[]
                        {
                            new ParticleSystem.Burst(0.0f, 1, 1, 1, main.duration),
                            new ParticleSystem.Burst(1.0f, 1, 1, 1, main.duration),
                        });
                    }
                    else if (em.bursts != null && em.bursts.Length >= 2)
                    {
                        int nB = Mathf.Min(em.bursts.Length / 2, 4);
                        var bArr = new ParticleSystem.Burst[nB];
                        for (int bi = 0; bi < nB; bi++)
                        {
                            float bt = Mathf.Clamp(em.bursts[bi * 2 + 0], 0f, Mathf.Max(0f, main.duration - 0.02f));
                            short bc = (short)Mathf.Clamp(Mathf.RoundToInt(em.bursts[bi * 2 + 1]), 1, isMesh ? 4 : 8);
                            bArr[bi] = new ParticleSystem.Burst(bt, bc, bc, 1, main.duration);
                        }
                        emis.SetBursts(bArr);
                    }
                    else if (em.burst > 0)
                    {
                        short bCnt = (short)Mathf.Clamp(em.burst, 1, isMesh ? 4 : 8);
                        emis.SetBursts(new[] { new ParticleSystem.Burst(0f, bCnt, bCnt, 1, main.duration) });
                    }
                    else if (rate <= 0.01f)
                    {
                        emis.rateOverTime = isMesh ? 2.0f : 2.5f;
                    }
                }

                // Shape / Initial Location (preserve exact [0,0,0] floor origin; anchor Dynamax fire rings around the feet!)
                {
                    var shape = ps.shape;
                    shape.enabled = true;
                    if (isBodyFireAura && isDynamaxPokemon)
                    {
                        // Anchor roaring BUFF_BZ / BUFF_GM flame arches in a ring right around the Pokémon's feet & legs on the pedestal!
                        shape.shapeType = ParticleSystemShapeType.Circle;
                        shape.rotation = new Vector3(90f, 0f, 0f);
                        shape.radius = 1.95f;
                        shape.radiusThickness = 0.55f;
                        shape.position = new Vector3(0f, 0.04f, 0f);
                    }
                    else if (isGroundFireRing && !isMesh)
                    {
                        // Spawn rising fire sparks directly from the blazing ground flame ring around the feet!
                        shape.shapeType = ParticleSystemShapeType.Circle;
                        shape.rotation = new Vector3(90f, 0f, 0f);
                        shape.radius = 2.40f;
                        shape.radiusThickness = 0.65f;
                        shape.position = new Vector3(0f, 0.06f, 0f);
                    }
                    else
                    {
                        float lx0 = GetArr(em.lMin, 0, 0f), ly0 = GetArr(em.lMin, 1, 0f), lz0 = GetArr(em.lMin, 2, 0f);
                        float lx1 = GetArr(em.lMax, 0, 0f), ly1 = GetArr(em.lMax, 1, 0f), lz1 = GetArr(em.lMax, 2, 0f);
                        // Align UE3 character-forward (+X_ue -> -Z_u) and character-side (Y_ue -> X_u) on per-Pokémon emitters
                        Vector3 pMin = (globalKind == GlobalAuraKind.None && !isMouthOrEye)
                            ? new Vector3(Mathf.Min(lz0, lz1), Mathf.Min(ly0, ly1), Mathf.Min(-lx0, -lx1))
                            : new Vector3(lx0, ly0, lz0);
                        Vector3 pMax = (globalKind == GlobalAuraKind.None && !isMouthOrEye)
                            ? new Vector3(Mathf.Max(lz0, lz1), Mathf.Max(ly0, ly1), Mathf.Max(-lx0, -lx1))
                            : new Vector3(lx1, ly1, lz1);

                        float maxHoriz = modelRadius * 1.10f;
                        pMin.x = Mathf.Clamp(pMin.x, -maxHoriz, maxHoriz);
                        pMax.x = Mathf.Clamp(pMax.x, -maxHoriz, maxHoriz);
                        pMin.z = Mathf.Clamp(pMin.z, -maxHoriz, maxHoriz);
                        pMax.z = Mathf.Clamp(pMax.z, -maxHoriz, maxHoriz);

                        if (pMin.y < floorLocalY - 0.01f)
                        {
                            float span = Mathf.Max(0f, pMax.y - pMin.y);
                            float newMinY = floorLocalY + 0.01f;
                            float newMaxY = Mathf.Clamp(newMinY + Mathf.Min(span, modelRadius * 1.15f), newMinY, floorLocalY + modelRadius * 1.25f);
                            pMin.y = newMinY;
                            pMax.y = newMaxY;
                        }

                        Vector3 center = (pMin + pMax) * 0.5f;
                        center = Vector3.ClampMagnitude(center, modelRadius * 1.35f);
                        Vector3 boxSize = new Vector3(
                            Mathf.Clamp(Mathf.Abs(pMax.x - pMin.x), 0f, maxHoriz * 2f),
                            Mathf.Clamp(Mathf.Abs(pMax.y - pMin.y), 0f, modelRadius * 1.6f),
                            Mathf.Clamp(Mathf.Abs(pMax.z - pMin.z), 0f, maxHoriz * 2f));

                        float clampedRad = Mathf.Clamp(em.rad, 0f, modelRadius * 0.95f);
                        float boxMaxDim = Mathf.Max(boxSize.x, Mathf.Max(boxSize.y, boxSize.z));
                        if (boxMaxDim > 0.03f && boxMaxDim >= clampedRad * 1.5f)
                        {
                            shape.shapeType = ParticleSystemShapeType.Box;
                            shape.position = center;
                            float pad = Mathf.Clamp(clampedRad * 0.5f, 0f, modelRadius * 0.45f);
                            shape.scale = new Vector3(
                                Mathf.Max(0.01f, boxSize.x + pad),
                                Mathf.Max(0.01f, boxSize.y + pad),
                                Mathf.Max(0.01f, boxSize.z + pad));
                        }
                        else if (clampedRad > 0.02f)
                        {
                            shape.shapeType = ParticleSystemShapeType.Sphere;
                            shape.radius = Mathf.Clamp(clampedRad, 0.03f, modelRadius * 0.95f);
                            shape.position = center;
                        }
                        else
                        {
                            shape.shapeType = ParticleSystemShapeType.Sphere;
                            shape.radius = 0.005f;
                            shape.position = center;
                        }
                    }
                }

                // Velocity + Orbit over lifetime (ALL curves strictly TwoConstants; clamp rise height on global auras!)
                {
                    float vx0 = Mathf.Clamp(GetArr(em.vMin, 0, 0f), -4.5f, 4.5f);
                    float vy0 = Mathf.Clamp(GetArr(em.vMin, 1, 0f), -4.5f, 4.5f);
                    float vz0 = Mathf.Clamp(GetArr(em.vMin, 2, 0f), -4.5f, 4.5f);
                    float vx1 = Mathf.Clamp(GetArr(em.vMax, 0, 0f), -4.5f, 4.5f);
                    float vy1 = Mathf.Clamp(GetArr(em.vMax, 1, 0f), -4.5f, 4.5f);
                    float vz1 = Mathf.Clamp(GetArr(em.vMax, 2, 0f), -4.5f, 4.5f);
                    // Align UE3 character-forward/backward velocity (-X_ue -> +Z_u backward stream) on per-Pokémon emitters
                    Vector3 v0 = (globalKind == GlobalAuraKind.None && !isMouthOrEye)
                        ? new Vector3(Mathf.Min(vz0, vz1), Mathf.Min(vy0, vy1), Mathf.Min(-vx0, -vx1))
                        : new Vector3(vx0, vy0, vz0);
                    Vector3 v1 = (globalKind == GlobalAuraKind.None && !isMouthOrEye)
                        ? new Vector3(Mathf.Max(vz0, vz1), Mathf.Max(vy0, vy1), Mathf.Max(-vx0, -vx1))
                        : new Vector3(vx1, vy1, vz1);
                    if (maxRiseHeight > 0.05f && lMax > 0.05f)
                    {
                        float maxVy = maxRiseHeight / lMax;
                        if (v1.y > maxVy)
                        {
                            float k = maxVy / v1.y;
                            v0.y *= k;
                            v1.y = maxVy;
                        }
                    }
                    float orbY = Mathf.Clamp(GetArr(em.orbRate, 1, 0f) * Mathf.PI * 2f, -8f, 8f);
                    float vRad = Mathf.Clamp(em.vRad, -3f, 3f);

                    if (v0.sqrMagnitude > 0.0004f || v1.sqrMagnitude > 0.0004f || Mathf.Abs(vRad) > 0.01f || Mathf.Abs(orbY) > 0.01f)
                    {
                        ConfigureVelocitySafe(ps, v0, v1, orbY, vRad);
                    }
                }

                // Rotation over lifetime (all axes strictly TwoConstants!)
                if (isMesh)
                {
                    float rx0 = GetArr(em.mRotR, 0, 0f) * Mathf.Deg2Rad;
                    float ry0 = GetArr(em.mRotR, 1, 0f) * Mathf.Deg2Rad;
                    float rz0 = GetArr(em.mRotR, 2, 0f) * Mathf.Deg2Rad;
                    float rx1 = GetArr(em.mRotRMax, 0, rx0 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    float ry1 = GetArr(em.mRotRMax, 1, ry0 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    float rz1 = GetArr(em.mRotRMax, 2, rz0 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    if (Mathf.Abs(rx0) + Mathf.Abs(ry0) + Mathf.Abs(rz0) + Mathf.Abs(rx1) + Mathf.Abs(ry1) + Mathf.Abs(rz1) > 0.001f)
                    {
                        var rol = ps.rotationOverLifetime;
                        rol.enabled = true;
                        rol.separateAxes = true;
                        rol.x = new ParticleSystem.MinMaxCurve(Mathf.Min(rx0, rx1), Mathf.Max(rx0, rx1));
                        rol.y = new ParticleSystem.MinMaxCurve(Mathf.Min(ry0, ry1), Mathf.Max(ry0, ry1));
                        rol.z = new ParticleSystem.MinMaxCurve(Mathf.Min(rz0, rz1), Mathf.Max(rz0, rz1));
                    }
                }
                else if (Mathf.Abs(em.rrMin) + Mathf.Abs(em.rrMax) > 0.01f)
                {
                    var rol = ps.rotationOverLifetime;
                    rol.enabled = true;
                    rol.separateAxes = false;
                    rol.z = new ParticleSystem.MinMaxCurve(Mathf.Min(em.rrMin, em.rrMax) * Mathf.Deg2Rad, Mathf.Max(em.rrMin, em.rrMax) * Mathf.Deg2Rad);
                }

                // SubUV Flipbook animation
                if (em.sub != null && em.sub.Length >= 2 && (em.sub[0] > 1 || em.sub[1] > 1))
                {
                    var tsa = ps.textureSheetAnimation;
                    tsa.enabled = true;
                    tsa.numTilesX = Mathf.Clamp(em.sub[0], 1, 16);
                    tsa.numTilesY = Mathf.Clamp(em.sub[1], 1, 16);
                    tsa.animation = ParticleSystemAnimationType.WholeSheet;
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                }

                // Renderer & Material (100% authentic UE3 Additive/Alpha blend + HorizontalBillboard for EPAL_Z + Stretch for PSA_Velocity)
                bool additive = !string.Equals(em.blend, "alpha", StringComparison.OrdinalIgnoreCase);
                var rend = go.GetComponent<ParticleSystemRenderer>();
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
                if (isDynamaxCyclone)
                    rend.sortingFudge = additive ? -0.30f : -0.24f;
                else if (isGroundFireRing)
                    rend.sortingFudge = -0.18f;
                else if (isBodyFireAura && isDynamaxPokemon)
                    rend.sortingFudge = -0.06f;
                else
                    rend.sortingFudge = (isHorizDisc || isFlatGroundMesh) ? -0.25f : (isBodyAura ? 0.40f : 0.15f);

                if (isMesh && vfxMesh != null)
                {
                    rend.renderMode = ParticleSystemRenderMode.Mesh;
                    rend.mesh = vfxMesh;
                    rend.alignment = ParticleSystemRenderSpace.Local;
                }
                else if (isHorizDisc)
                {
                    rend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                }
                else if (isVelStretch)
                {
                    rend.renderMode = ParticleSystemRenderMode.Stretch;
                    rend.velocityScale = 0.12f;
                    rend.lengthScale = 1.65f;
                }
                else
                {
                    rend.renderMode = ParticleSystemRenderMode.Billboard;
                }

                float panX = GetArr(em.pan, 0, 0f);
                float panY = GetArr(em.pan, 1, 0f);
                float uvSx = GetArr(em.uvs, 0, 1f);
                float uvSy = GetArr(em.uvs, 1, 1f);
                float intensity = Mathf.Clamp(peakHdr * (additive ? 1.38f : 1.20f), 1.25f, 2.35f);
                if (isSynergyGround)
                {
                    if (string.Equals(em.tex, "keleiseliya_glow01", StringComparison.OrdinalIgnoreCase))
                        intensity = 2.75f; // lift dark-authored keleiseliya_glow01 rainbow arcs so red/orange/green/violet shine vividly
                    else if (string.Equals(em.tex, "glow_00159", StringComparison.OrdinalIgnoreCase))
                        intensity = 2.15f; // crisp full-spectrum rainbow lightning ring
                    else if (string.Equals(em.mesh, "hupa_03", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(em.tex, "T_FX_dianbaobao_skd", StringComparison.OrdinalIgnoreCase))
                        intensity = 1.05f;
                }
                else if (isGroundFireRing)
                {
                    intensity = 2.30f;
                }
                else if (isBodyFireAura && isDynamaxPokemon)
                {
                    intensity = 2.25f;
                }
                else if (isDynamaxCyclone && additive)
                {
                    intensity = 2.30f;
                }
                int subX = (em.sub != null && em.sub.Length >= 1 && em.sub[0] > 0) ? em.sub[0] : 1;
                int subY = (em.sub != null && em.sub.Length >= 2 && em.sub[1] > 0) ? em.sub[1] : 1;
                rend.sharedMaterial = GetOrCreateVfxMaterial(em.tex, em.mask, additive, !isMesh, subX, subY, panX, panY, uvSx, uvSy, intensity);

                outList.Add(ps);
                }
            }
        }

        private static float ComputePeakAxisSizeCurve(float[] axisCurv, float[] alp, float fallback)
        {
            if (axisCurv == null || axisCurv.Length < 4)
                return fallback;
            int n = axisCurv.Length;
            float peak = 0f;
            for (int k = 0; k < n; k++)
            {
                float a = (alp != null && alp.Length > k) ? alp[k] : 1f;
                if (a >= 0.08f && axisCurv[k] > peak)
                    peak = axisCurv[k];
            }
            if (peak <= 0.01f)
            {
                for (int k = 0; k < n; k++)
                    if (axisCurv[k] > peak) peak = axisCurv[k];
            }
            return Mathf.Clamp(peak > 0.01f ? peak : fallback, 0.35f, 2.2f);
        }

        private static float ComputePeakVisibleSizeCurve(VfxEmitterFlatDto em)
        {
            if (em == null || em.sCurv == null || em.sCurv.Length < 4)
                return 1f;
            int n = em.sCurv.Length;
            float peak = 0f;
            for (int k = 0; k < n; k++)
            {
                float a = (em.alp != null && em.alp.Length > k) ? em.alp[k] : 1f;
                if (a >= 0.08f)
                {
                    float v = em.sCurv[k];
                    if (em.sCurvX != null && em.sCurvX.Length > k)
                        v = Mathf.Max(v, Mathf.Max(em.sCurvX[k], Mathf.Max(em.sCurvY[k], em.sCurvZ[k])));
                    if (v > peak) peak = v;
                }
            }
            if (peak <= 0.01f)
            {
                for (int k = 0; k < n; k++)
                    if (em.sCurv[k] > peak) peak = em.sCurv[k];
            }
            return Mathf.Clamp(peak > 0.01f ? peak : 1f, 0.35f, 2.0f);
        }

        private static ParticleSystem.MinMaxCurve BuildSizeCurve(float[] sc, float maxClamp = 5.5f)
        {
            int n = sc.Length;
            var keys = new Keyframe[n];
            for (int k = 0; k < n; k++)
            {
                float t = (float)k / (n - 1);
                keys[k] = new Keyframe(t, Mathf.Clamp(sc[k], 0.0f, maxClamp));
            }
            return new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys));
        }

        private static Material GetOrCreateVfxMaterial(
            string texKey,
            string maskKey,
            bool additive,
            bool isSprite,
            int subX,
            int subY,
            float panX,
            float panY,
            float uvSx,
            float uvSy,
            float intensity)
        {
            string key = $"{texKey}|{maskKey}|{(additive ? 1 : 0)}|{(isSprite ? 1 : 0)}|{subX}x{subY}|{panX:F2}|{panY:F2}|{uvSx:F2}|{uvSy:F2}|{intensity:F2}";
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            if (_vfxShader == null)
            {
                _vfxShader = Resources.Load<Shader>("Pokedex/VFX/PokedexVFX")
                             ?? Shader.Find("PokeMaster/PokedexVFX")
                             ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");
            }

            var mat = new Material(_vfxShader)
            {
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            Texture2D baseTex = LoadVfxTexture(texKey) ?? GetFallbackSoftGlow();
            Texture2D maskTex = !string.IsNullOrEmpty(maskKey) ? LoadVfxTexture(maskKey) : null;

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", baseTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
            if (mat.HasProperty("_UseMask")) mat.SetFloat("_UseMask", maskTex != null ? 1f : 0f);
            if (maskTex != null && mat.HasProperty("_MaskMap")) mat.SetTexture("_MaskMap", maskTex);
            if (mat.HasProperty("_IsAdditive")) mat.SetFloat("_IsAdditive", additive ? 1f : 0f);
            if (mat.HasProperty("_IsSprite")) mat.SetFloat("_IsSprite", isSprite ? 1f : 0f);
            if (mat.HasProperty("_SubTiles")) mat.SetVector("_SubTiles", new Vector4(Mathf.Max(1, subX), Mathf.Max(1, subY), 0f, 0f));
            if (mat.HasProperty("_PanSpeed")) mat.SetVector("_PanSpeed", new Vector4(panX, panY, 0f, 0f));
            if (mat.HasProperty("_UVScale")) mat.SetVector("_UVScale", new Vector4(Mathf.Abs(uvSx) > 0.05f ? uvSx : 1f, Mathf.Abs(uvSy) > 0.05f ? uvSy : 1f, 0f, 0f));
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.renderQueue = (int)RenderQueue.Transparent + 10;

            _matCache[key] = mat;
            return mat;
        }

        private static Texture2D LoadVfxTexture(string texKey)
        {
            if (string.IsNullOrEmpty(texKey)) return null;
            if (_texCache.TryGetValue(texKey, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>($"Pokedex/VFX/Textures/{texKey}");
#if UNITY_EDITOR
            if (tex == null)
            {
                string diskPath = Path.Combine(Application.dataPath, $"Resources/Pokedex/VFX/Textures/{texKey}.png");
                if (File.Exists(diskPath))
                {
                    byte[] pngBytes = File.ReadAllBytes(diskPath);
                    var diskTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        name = texKey,
                        hideFlags = HideFlags.DontUnloadUnusedAsset
                    };
                    if (diskTex.LoadImage(pngBytes, false))
                        tex = diskTex;
                    else
                        UnityEngine.Object.DestroyImmediate(diskTex);
                }
            }
#endif
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Bilinear;
                tex.anisoLevel = 4;
                _texCache[texKey] = tex;
            }
            return tex;
        }

        private static Texture2D GetFallbackSoftGlow()
        {
            if (_fallbackSoftGlow != null) return _fallbackSoftGlow;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "PdxVfxFallbackGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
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
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    px[y * sz + x] = new Color(a, a, a, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _fallbackSoftGlow = tex;
            return tex;
        }

        private static Mesh LoadVfxMesh(string meshKey)
        {
            if (string.IsNullOrEmpty(meshKey)) return null;
            if (_meshCache.TryGetValue(meshKey, out var cached) && cached != null)
                return cached;

            byte[] rawBytes = null;
#if UNITY_EDITOR
            string diskPath = Path.Combine(Application.dataPath, $"Resources/Pokedex/VFX/Meshes/{meshKey}.bytes");
            if (File.Exists(diskPath))
                rawBytes = File.ReadAllBytes(diskPath);
#endif
            if (rawBytes == null || rawBytes.Length < 12)
            {
                var ta = Resources.Load<TextAsset>($"Pokedex/VFX/Meshes/{meshKey}");
                if (ta != null) rawBytes = ta.bytes;
            }
            if (rawBytes == null || rawBytes.Length < 12)
                return null;

            try
            {
                using var ms = new MemoryStream(rawBytes);
                using var br = new BinaryReader(ms, Encoding.ASCII);
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "VMSH")
                    return null;
                int vCnt = (int)br.ReadUInt32();
                int iCnt = (int)br.ReadUInt32();
                var verts = new Vector3[vCnt];
                var nrms = new Vector3[vCnt];
                var uvs = new Vector2[vCnt];
                var tris = new int[iCnt];
                for (int i = 0; i < vCnt; i++)
                    verts[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < vCnt; i++)
                    nrms[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < vCnt; i++)
                    uvs[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < iCnt; i++)
                    tris[i] = (int)br.ReadUInt32();

                var mesh = new Mesh
                {
                    name = $"VfxMesh_{meshKey}",
                    indexFormat = vCnt > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                    hideFlags = HideFlags.DontUnloadUnusedAsset,
                };
                mesh.vertices = verts;
                mesh.normals = nrms;
                mesh.uv = uvs;
                mesh.triangles = tris;
                mesh.RecalculateBounds();
                _meshCache[meshKey] = mesh;
                return mesh;
            }
            catch
            {
                return null;
            }
        }

        private static float GetArr(float[] arr, int idx, float defVal)
        {
            return (arr != null && idx >= 0 && idx < arr.Length) ? arr[idx] : defVal;
        }
    }
}
