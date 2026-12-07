using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PokeMaster.CameraSystem;
using PokeMaster.Map;
using PokeMaster.Player;
using PokeMaster.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PokeMaster.Editor
{
    [InitializeOnLoad]
    public static class PokeMasterPhase1Builder
    {
        private const string ManifestPath = "Tools/MapExportData/phase1_manifest.json";
        private const string ProfileModelsManifestPath = "Tools/MapExportData/profile_models_manifest.json";
        private const string SceneBuildVerPath = "Tools/MapExportData/.scene_build_ver";
        private const string CurrentSceneBuildVer = "v33";
        private const string SessionAutoBuiltKey = "PokeMaster_Phase1_AutoBuilt_v33";

        private static readonly string[] MapGroupsOrder =
        {
            "Ground_Walkable",
            "Buildings_Structures",
            "Foliage_Props",
            "Water",
            "Portals"
        };

        static PokeMasterPhase1Builder()
        {
            if (SessionState.GetBool(SessionAutoBuiltKey, false))
                return;

            bool needsBuild = !File.Exists("Assets/Game/Scenes/ResearchLab.unity")
                              || !File.Exists(SceneBuildVerPath)
                              || File.ReadAllText(SceneBuildVerPath).Trim() != CurrentSceneBuildVer;

            if (needsBuild && File.Exists(ManifestPath))
            {
                SessionState.SetBool(SessionAutoBuiltKey, true);
                EditorApplication.delayCall += ScheduleAutoBuildWhenInEditMode;
            }
        }

        private static void ScheduleAutoBuildWhenInEditMode()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying)
            {
                BuildAllPhase1();
                return;
            }

            void OnPlayModeChanged(PlayModeStateChange state)
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                    EditorApplication.delayCall += BuildAllPhase1;
                }
            }
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("PokeMaster/Build All Profile 3D Models (172 Costumes + Dolls)")]
        public static void BuildAllProfile3DModelsMenu()
        {
            if (!File.Exists(ProfileModelsManifestPath))
            {
                Debug.LogError($"[PokeMasterPhase1Builder] Manifest not found: {ProfileModelsManifestPath}");
                return;
            }
            var pManifest = JsonUtility.FromJson<ProfileModelsManifestDto>(File.ReadAllText(ProfileModelsManifestPath, Encoding.UTF8));
            if (pManifest?.models == null) return;

            int built = 0;
            for (int i = 0; i < pManifest.models.Length; i++)
            {
                var m = pManifest.models[i];
                if (m == null || string.IsNullOrEmpty(m.meshName) || !File.Exists(m.pcharPath)) continue;
                EditorUtility.DisplayProgressBar("PokeMaster 3D Models", $"Building ({i + 1}/{pManifest.models.Length}): {m.meshName}...", (float)i / pManifest.models.Length);
                string prefabPath = $"Assets/Game/Characters/ProfileModels/{m.meshName}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/NPCs/{m.meshName}.prefab");
                if (prefab == null)
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/Protagonist/{m.meshName}.prefab");
                if (prefab == null || m.category == "Mount" || m.meshName == "HT_ZJ_ZhuJueNan_Profile")
                {
                    prefab = BuildProfile3DPcharPrefab(m.meshName, m.pcharPath);
                    if (prefab != null) built++;
                }
            }
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PokeMasterPhase1Builder] Built {built} new 3D Profile models! Total models ready: {pManifest.models.Length}");
        }

        [MenuItem("PokeMaster/Build Phase 1 (Maps, Character & Camera)")]
        public static void BuildAllPhase1()
        {
            if (!File.Exists(ManifestPath))
            {
                Debug.LogError($"[PokeMasterPhase1Builder] Manifest not found: {ManifestPath}. Run Tools/extract_phase1_assets.py first.");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("PokeMaster Phase 1", "Refreshing assets & optimizing textures...", 0.05f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var manifest = JsonUtility.FromJson<ManifestDto>(File.ReadAllText(ManifestPath, Encoding.UTF8));

                ConfigureAllTextures("Assets/Game");

                EditorUtility.DisplayProgressBar("PokeMaster Phase 1", "Building Protagonist Prefabs & Animations...", 0.20f);
                GameObject maleProtagPrefab = null;
                if (manifest.protagonists != null)
                {
                    foreach (var p in manifest.protagonists)
                    {
                        var prefab = BuildProtagonistPrefab(p);
                        if (p.meshName == "HT_ZJ_ZhuJueNan" || maleProtagPrefab == null)
                            maleProtagPrefab = prefab;
                    }
                }

                EditorUtility.DisplayProgressBar("PokeMaster Phase 1", "Building Rigged Story NPC Prefabs & Animations...", 0.40f);
                var npcPrefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
                foreach (var map in manifest.maps)
                {
                    if (map.storyNpcs == null) continue;
                    foreach (var npc in map.storyNpcs)
                    {
                        if (!npcPrefabs.ContainsKey(npc.meshName))
                        {
                            string pcharRel = $"Tools/MapExportData/NPCs/{npc.meshName}.pchar";
                            string pmeshRel = $"Tools/MapExportData/NPCs/{npc.meshName}.pmesh";
                            if (File.Exists(pcharRel))
                                npcPrefabs[npc.meshName] = BuildRiggedNpcPrefab(npc.meshName, pcharRel);
                            else if (File.Exists(pmeshRel))
                                npcPrefabs[npc.meshName] = BuildNpcPrefab(npc.meshName, pmeshRel);
                        }
                    }
                }

                var scenePaths = new List<string>();
                var profile3DEntries = BuildAllProfile3DModelPrefabs(npcPrefabs);

                // Flush all newly created AnimatorControllers, AnimationClips, and Prefabs to disk
                // BEFORE instantiating them inside Map Prefabs so m_Controller references are never null!
                AssetDatabase.SaveAssets();

                for (int i = 0; i < manifest.maps.Length; i++)
                {
                    var map = manifest.maps[i];
                    EditorUtility.DisplayProgressBar("PokeMaster Phase 1", $"Building Map & Scene: {map.displayName}...", 0.55f + 0.20f * i);
                    GameObject mapPrefab = BuildMapPrefab(map, npcPrefabs);
                    string scenePath = BuildMapScene(map, mapPrefab, maleProtagPrefab, profile3DEntries);
                    scenePaths.Add(scenePath);
                }

                // Register scenes in Build Settings
                var buildScenes = new List<EditorBuildSettingsScene>();
                foreach (string sp in scenePaths)
                    buildScenes.Add(new EditorBuildSettingsScene(sp, true));
                EditorBuildSettings.scenes = buildScenes.ToArray();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (scenePaths.Count > 0)
                    EditorSceneManager.OpenScene(scenePaths[0], OpenSceneMode.Single);

                NormalizeEditorGameViewScaleAndAspect();

                File.WriteAllText(SceneBuildVerPath, CurrentSceneBuildVer, Encoding.UTF8);
                Debug.Log($"[PokeMasterPhase1Builder] Phase 1 build complete! Built {scenePaths.Count} scenes: {string.Join(", ", scenePaths)}");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("PokeMaster/Open Scene/1. Ngoại Vi & Viện Nghiên Cứu (ResearchLab)")]
        public static void OpenResearchLabScene()
        {
            const string path = "Assets/Game/Scenes/ResearchLab.unity";
            if (File.Exists(path) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        [MenuItem("PokeMaster/Open Scene/2. Trung Tâm Chủ Thành (CenterCity)")]
        public static void OpenCenterCityScene()
        {
            const string path = "Assets/Game/Scenes/CenterCity.unity";
            if (File.Exists(path) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        #region Texture & Material Helpers

        private static void NormalizeEditorGameViewScaleAndAspect()
        {
            try
            {
                QualitySettings.antiAliasing = 4;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.globalTextureMipmapLimit = 0;

                // Ensure all URP Pipeline Assets run at 100% native RenderScale = 1.0f and 4x MSAA (never 0.8x blurry downscale!)
                string[] rpGuids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
                foreach (string g in rpGuids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(p);
                    if (rp != null)
                    {
                        rp.renderScale = 1.0f;
                        rp.msaaSampleCount = 4;
                        EditorUtility.SetDirty(rp);
                    }
                }

                // Reset Unity Editor GameView zoom slider from 1.3x+ back to crisp 1.0x native pixel scale!
                var gvType = Type.GetType("UnityEditor.GameView,UnityEditor");
                if (gvType != null)
                {
                    var windows = Resources.FindObjectsOfTypeAll(gvType);
                    var zoomAreaField = gvType.GetField("m_ZoomArea", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var minScaleProp = gvType.GetProperty("minScale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var snapZoomMethod = gvType.GetMethod("SnapZoom", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

                    foreach (var w in windows)
                    {
                        float targetScale = 1.0f;
                        if (minScaleProp != null)
                        {
                            float minS = (float)minScaleProp.GetValue(w);
                            targetScale = Mathf.Min(1.0f, Mathf.Max(minS, 1.0f));
                        }
                        if (snapZoomMethod != null)
                        {
                            snapZoomMethod.Invoke(w, new object[] { targetScale });
                        }
                        else if (zoomAreaField != null)
                        {
                            var za = zoomAreaField.GetValue(w);
                            if (za != null)
                            {
                                var scaleField = za.GetType().GetField("m_Scale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                                if (scaleField != null)
                                    scaleField.SetValue(za, new Vector2(targetScale, targetScale));
                            }
                        }
                        if (w is EditorWindow ew)
                            ew.Repaint();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PokeMasterPhase1Builder] Could not normalize GameView scale: {ex.Message}");
            }
        }

        private static void ConfigureAllTextures(string rootFolder)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { rootFolder });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) continue;

                    bool isUiIcon = path.IndexOf("Assets/Game/UI/", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool dirty = false;
                    if (isUiIcon)
                    {
                        if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                        if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                        if (ti.textureCompression != TextureImporterCompression.Uncompressed)
                        {
                            ti.textureCompression = TextureImporterCompression.Uncompressed;
                            dirty = true;
                        }
                    }
                    else
                    {
                        if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                        if (ti.anisoLevel != 8) { ti.anisoLevel = 8; dirty = true; }
                        if (ti.textureCompression != TextureImporterCompression.Uncompressed)
                        {
                            ti.textureCompression = TextureImporterCompression.Uncompressed;
                            dirty = true;
                        }
                    }
                    if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                    if (ti.filterMode != (isUiIcon ? FilterMode.Bilinear : FilterMode.Trilinear)) { ti.filterMode = isUiIcon ? FilterMode.Bilinear : FilterMode.Trilinear; dirty = true; }
                    if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
                    if (ti.DoesSourceTextureHaveAlpha() && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }

                    var standaloneSettings = ti.GetPlatformTextureSettings("Standalone");
                    var wantStandaloneFmt = isUiIcon ? TextureImporterFormat.RGBA32 : TextureImporterFormat.Automatic;
                    if (!standaloneSettings.overridden || standaloneSettings.maxTextureSize != 2048 || standaloneSettings.format != wantStandaloneFmt || standaloneSettings.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        standaloneSettings.overridden = true;
                        standaloneSettings.maxTextureSize = 2048;
                        standaloneSettings.format = wantStandaloneFmt;
                        standaloneSettings.textureCompression = TextureImporterCompression.Uncompressed;
                        ti.SetPlatformTextureSettings(standaloneSettings);
                        dirty = true;
                    }

                    var androidSettings = ti.GetPlatformTextureSettings("Android");
                    var wantAndroidFmt = isUiIcon ? TextureImporterFormat.RGBA32 : TextureImporterFormat.ASTC_4x4;
                    if (!androidSettings.overridden || androidSettings.maxTextureSize != 2048 || androidSettings.format != wantAndroidFmt)
                    {
                        androidSettings.overridden = true;
                        androidSettings.maxTextureSize = 2048;
                        androidSettings.format = wantAndroidFmt;
                        ti.SetPlatformTextureSettings(androidSettings);
                        dirty = true;
                    }

                    if (dirty)
                        ti.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static Material CreateUrpMaterial(string matAssetPath, Texture2D tex, byte alphaMode, bool doubleSided, bool isWater)
        {
            EnsureFolderForAsset(matAssetPath);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
                urpLit = Shader.Find("Standard");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matAssetPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", isWater ? 0.65f : 0.12f);
            mat.SetFloat("_EnvironmentReflections", isWater ? 1f : 0f);
            mat.SetFloat("_Cull", (doubleSided || alphaMode == 1 || isWater) ? 0f : 2f);

            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");

            if (alphaMode == 1) // MASK
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.4f);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_ZWrite", 1f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else if (alphaMode == 2 || isWater) // BLEND
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetColor("_BaseColor", isWater ? Color.white : new Color(1f, 1f, 1f, 0.72f));
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else // OPAQUE
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateAdditiveFxMaterial(string matAssetPath, Texture2D tex, Color tintColor)
        {
            EnsureFolderForAsset(matAssetPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");

            // Prefer baked RGBA twin (alpha = luminance) so black backgrounds become transparent, edges stay soft
            if (tex != null)
            {
                string tp = AssetDatabase.GetAssetPath(tex);
                if (!string.IsNullOrEmpty(tp) && !tp.EndsWith("_FXA.png"))
                {
                    string twin = tp.Substring(0, tp.Length - 4) + "_FXA.png";
                    var tt = AssetDatabase.LoadAssetAtPath<Texture2D>(twin);
                    if (tt != null) tex = tt;
                }
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matAssetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tintColor);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent + 50;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh GetOrCreateUnitQuadMesh(string meshFolder)
        {
            string assetPath = $"{meshFolder}/FX_UnitQuad.asset";
            EnsureFolderForAsset(assetPath);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "FX_UnitQuad" };
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
            else
            {
                mesh.Clear();
            }

            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            mesh.normals = new[]
            {
                Vector3.back, Vector3.back, Vector3.back, Vector3.back
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static PortalGlowEffect.LayerAnim CreateFxQuadLayer(
            string name,
            Transform parent,
            Mesh quadMesh,
            Material mat,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Vector3 eulerSpeed,
            Vector2 uvScrollSpeed,
            float pulseAmp = 0f,
            float pulseFreq = 2f,
            float pulsePhase = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            return new PortalGlowEffect.LayerAnim
            {
                target = go.transform,
                renderer = mr,
                eulerSpeed = eulerSpeed,
                uvScrollSpeed = uvScrollSpeed,
                baseScale = localScale,
                pulseAmplitude = pulseAmp,
                pulseFrequency = pulseFreq,
                pulsePhase = pulsePhase,
            };
        }

        private static void BuildPortalLightEffects(MapMetaDto map, Transform mapRoot, string mapRootFolder, string texFolder, string matFolder, string meshFolder)
        {
            Mesh quadMesh = GetOrCreateUnitQuadMesh(meshFolder);

            if (string.Equals(map.mapId, "ResearchLab", StringComparison.OrdinalIgnoreCase))
            {
                // Original UE3 Emitter_2 (P_FX_chuansongmen_01) at (-28.46, 5.41, 5.91), Rotation=(0, -86.045, 0), Scale=(2, 2, 2)
                var fxRoot = new GameObject("Portal_VFX_P_FX_chuansongmen_01");
                fxRoot.transform.SetParent(mapRoot, false);
                fxRoot.transform.localPosition = new Vector3(-28.46f, 5.38f, 5.91f);
                fxRoot.transform.localRotation = Quaternion.Euler(0f, -86.045f, 0f);

                var texVortex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/T_FX_chuansongmen_01.png");
                var texGlow = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/FX_SoftGlow_FXA.png");

                var matGlow = CreateAdditiveFxMaterial($"{matFolder}/FX_Portal_Glow.mat", texGlow, new Color(0.30f, 0.80f, 1.0f, 0.80f));
                var matSwirl = CreateAdditiveFxMaterial($"{matFolder}/FX_Portal_Swirl.mat", texVortex, new Color(0.45f, 0.90f, 1.0f, 0.55f));
                var matCore = CreateAdditiveFxMaterial($"{matFolder}/FX_Portal_Core.mat", texGlow, new Color(0.85f, 1.0f, 1.0f, 0.95f));

                var layers = new List<PortalGlowEffect.LayerAnim>
                {
                    // Wide soft blue aura filling the arch (original: round glowing orb, no hard edges)
                    CreateFxQuadLayer("Portal_Aura", fxRoot.transform, quadMesh, matGlow,
                        new Vector3(0f, 0f, 0.10f), Vector3.zero, new Vector3(4.6f, 4.6f, 1f),
                        Vector3.zero, Vector2.zero, 0.04f, 1.8f, 0f),

                    // Soft swirling plasma inside the ring
                    CreateFxQuadLayer("Portal_Swirl", fxRoot.transform, quadMesh, matSwirl,
                        new Vector3(0f, 0f, 0.05f), Vector3.zero, new Vector3(3.4f, 3.4f, 1f),
                        new Vector3(0f, 0f, -55f), Vector2.zero, 0.03f, 2.0f, 0f),

                    // Bright white-cyan hot core slightly off-center like the original
                    CreateFxQuadLayer("Portal_Core", fxRoot.transform, quadMesh, matCore,
                        new Vector3(0f, -0.1f, -0.05f), Vector3.zero, new Vector3(1.7f, 1.7f, 1f),
                        Vector3.zero, Vector2.zero, 0.10f, 3.0f, 0f),
                };

                var lightGo = new GameObject("Portal_PointLight");
                lightGo.transform.SetParent(fxRoot.transform, false);
                lightGo.transform.localPosition = new Vector3(0.4f, -0.2f, -0.5f);
                var ptLight = lightGo.AddComponent<Light>();
                ptLight.type = LightType.Point;
                ptLight.color = new Color(0.20f, 0.80f, 1.0f);
                ptLight.range = 9f;
                ptLight.intensity = 2.6f;
                ptLight.shadows = LightShadows.None;

                var glowComp = fxRoot.AddComponent<PortalGlowEffect>();
                glowComp.Configure(layers.ToArray(), ptLight, 2.6f, 0.5f, 2.4f);
            }
            else if (string.Equals(map.mapId, "CenterCity", StringComparison.OrdinalIgnoreCase))
            {
                // Original UE3 Emitter_17 (P_FX_mijing) inside HT_CJ_ZhuCheng_MiJing at (-66.16, -0.57, -20.99), Scale=(1.3864, 1.3864, 1.3864)
                // Bones b_mijing_01..04 run along X=[-71.18..-65.25] at Y=2.79, Z=-20.80, so the tunnel axis is aligned with +X (Yaw = 90 deg)
                var fxRoot = new GameObject("Portal_VFX_P_FX_mijing");
                fxRoot.transform.SetParent(mapRoot, false);
                fxRoot.transform.localPosition = new Vector3(-66.2f, 2.79f, -20.80f);
                fxRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                var texStreak = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/T_FX_of_0200.png");
                var texNoise = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/fractalnoise_02.png");
                var texGlow = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/FX_SoftGlow_FXA.png");

                var matAura = CreateAdditiveFxMaterial($"{matFolder}/FX_MiJing_Aura.mat", texGlow, new Color(1.0f, 0.88f, 0.25f, 0.90f));
                var matPlasma = CreateAdditiveFxMaterial($"{matFolder}/FX_MiJing_Plasma.mat", texNoise, new Color(1.0f, 0.95f, 0.50f, 0.30f));
                var matCone = CreateAdditiveFxMaterial($"{matFolder}/FX_MiJing_Cone.mat", texStreak, new Color(1.0f, 0.92f, 0.45f, 0.30f));
                var matCore = CreateAdditiveFxMaterial($"{matFolder}/FX_MiJing_Core.mat", texGlow, new Color(1.0f, 1.0f, 0.85f, 1.0f));

                var layers = new List<PortalGlowEffect.LayerAnim>();

                // Soft spiral energy cone (original S_FX_luoxuan) kept faint inside the tunnel
                string luoxuanPmesh = $"Tools/MapExportData/Maps/{map.mapId}/S_FX_luoxuan.pmesh";
                if (File.Exists(luoxuanPmesh))
                {
                    var lxData = LoadPmeshToUnityMesh(luoxuanPmesh, $"{meshFolder}/S_FX_luoxuan.asset");
                    var cone = new GameObject("SpiralCone_S_FX_luoxuan");
                    cone.transform.SetParent(fxRoot.transform, false);
                    cone.transform.localPosition = new Vector3(0f, 0f, 0.6f);
                    cone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    cone.transform.localScale = new Vector3(3.4f, 2.6f, 3.4f);
                    cone.AddComponent<MeshFilter>().sharedMesh = lxData.mesh;
                    var mrc = cone.AddComponent<MeshRenderer>();
                    mrc.sharedMaterial = matCone;
                    mrc.shadowCastingMode = ShadowCastingMode.Off;
                    layers.Add(new PortalGlowEffect.LayerAnim
                    {
                        target = cone.transform,
                        renderer = mrc,
                        eulerSpeed = new Vector3(0f, 80f, 0f),
                        uvScrollSpeed = new Vector2(0.6f, -0.3f),
                        baseScale = cone.transform.localScale,
                        pulseAmplitude = 0.04f,
                        pulseFrequency = 2.0f,
                    });
                }

                // Wide soft teal aura filling the tunnel mouth (no hard rings)
                layers.Add(CreateFxQuadLayer("MiJing_Aura", fxRoot.transform, quadMesh, matAura,
                    new Vector3(0f, 0f, 0.1f), Vector3.zero, new Vector3(6.0f, 6.0f, 1f),
                    Vector3.zero, Vector2.zero, 0.05f, 1.8f, 0f));

                // Faint drifting plasma
                layers.Add(CreateFxQuadLayer("MiJing_Plasma", fxRoot.transform, quadMesh, matPlasma,
                    new Vector3(0f, 0f, 0.05f), Vector3.zero, new Vector3(3.6f, 3.6f, 1f),
                    new Vector3(0f, 0f, -35f), new Vector2(0.10f, 0.07f), 0.03f, 2.0f, 0f));

                // Small bright core
                layers.Add(CreateFxQuadLayer("MiJing_Core", fxRoot.transform, quadMesh, matCore,
                    new Vector3(0f, 0f, -0.05f), Vector3.zero, new Vector3(3.4f, 3.4f, 1f),
                    Vector3.zero, Vector2.zero, 0.10f, 2.8f, 0f));

                // Golden lens-flare streak across the tunnel mouth + light shaft streaming out onto the road (original look)
                var texFlare = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/T_FX_flareringshaft.png");
                var texRay = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/ray.png");
                var matFlare = CreateAdditiveFxMaterial($"{matFolder}/FX_MiJing_Flare.mat", texFlare, new Color(1.0f, 0.90f, 0.40f, 0.85f));
                var matRay = CreateAdditiveFxMaterial($"{matFolder}/FX_MiJing_Ray.mat", texRay, new Color(1.0f, 0.92f, 0.45f, 0.55f));
                layers.Add(CreateFxQuadLayer("MiJing_FlareStreak", fxRoot.transform, quadMesh, matFlare,
                    new Vector3(0f, 0f, -0.1f), Vector3.zero, new Vector3(9f, 3.2f, 1f),
                    Vector3.zero, Vector2.zero, 0.06f, 2.4f, 0.6f));
                layers.Add(CreateFxQuadLayer("MiJing_RoadShaft", fxRoot.transform, quadMesh, matRay,
                    new Vector3(0f, -2.3f, 4.5f), new Vector3(90f, 0f, 0f), new Vector3(3.6f, 9f, 1f),
                    Vector3.zero, Vector2.zero, 0.05f, 1.6f, 0f));
                layers.Add(CreateFxQuadLayer("MiJing_UpShaft", fxRoot.transform, quadMesh, matRay,
                    new Vector3(0f, 0.2f, 1.5f), new Vector3(0f, 0f, 0f), new Vector3(2.2f, 7f, 1f),
                    Vector3.zero, Vector2.zero, 0.05f, 2.0f, 1.0f));

                var lightGo = new GameObject("MiJing_PointLight");
                lightGo.transform.SetParent(fxRoot.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.2f, 1.2f);
                var ptLight = lightGo.AddComponent<Light>();
                ptLight.type = LightType.Point;
                ptLight.color = new Color(1.0f, 0.90f, 0.40f);
                ptLight.range = 12f;
                ptLight.intensity = 3.4f;
                ptLight.shadows = LightShadows.None;

                var glowComp = fxRoot.AddComponent<PortalGlowEffect>();
                glowComp.Configure(layers.ToArray(), ptLight, 3.4f, 0.6f, 2.2f);
            }
        }

        #endregion

        #region PMESH Binary Loader & Map Prefab Builder

        private class PmeshData
        {
            public Mesh mesh;
            public List<PmeshSubmeshMeta> submeshMetas = new List<PmeshSubmeshMeta>();
        }

        private class PmeshSubmeshMeta
        {
            public string matName;
            public string texName;
            public byte alphaMode;
            public bool doubleSided;
        }

        private static PmeshData LoadPmeshToUnityMesh(string pmeshFilePath, string meshAssetPath)
        {
            EnsureFolderForAsset(meshAssetPath);
            using var fs = File.OpenRead(pmeshFilePath);
            using var br = new BinaryReader(fs, Encoding.UTF8);

            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != "PMSH")
                throw new InvalidDataException($"Invalid PMESH magic in {pmeshFilePath}");

            uint version = br.ReadUInt32();
            uint subCount = br.ReadUInt32();

            var allPositions = new List<Vector3>();
            var allNormals = new List<Vector3>();
            var allUvs = new List<Vector2>();
            var subIndices = new List<int[]>();
            var metas = new List<PmeshSubmeshMeta>();

            for (int s = 0; s < subCount; s++)
            {
                string matName = ReadUtf8String(br);
                string texName = ReadUtf8String(br);
                byte alphaMode = br.ReadByte();
                bool doubleSided = br.ReadByte() != 0;
                int vCount = (int)br.ReadUInt32();
                int iCount = (int)br.ReadUInt32();

                int baseVert = allPositions.Count;
                for (int i = 0; i < vCount; i++)
                    allPositions.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                for (int i = 0; i < vCount; i++)
                    allNormals.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                for (int i = 0; i < vCount; i++)
                    allUvs.Add(new Vector2(br.ReadSingle(), br.ReadSingle()));

                int[] tris = new int[iCount];
                for (int i = 0; i < iCount; i++)
                    tris[i] = baseVert + (int)br.ReadUInt32();

                subIndices.Add(tris);
                metas.Add(new PmeshSubmeshMeta
                {
                    matName = matName,
                    texName = texName,
                    alphaMode = alphaMode,
                    doubleSided = doubleSided
                });
            }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
            }
            else
            {
                mesh.Clear();
            }

            mesh.name = Path.GetFileNameWithoutExtension(meshAssetPath);
            mesh.indexFormat = allPositions.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(allPositions);
            mesh.SetNormals(allNormals);
            mesh.SetUVs(0, allUvs);
            mesh.subMeshCount = subIndices.Count;
            for (int s = 0; s < subIndices.Count; s++)
                mesh.SetTriangles(subIndices[s], s, false);

            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            EditorUtility.SetDirty(mesh);

            return new PmeshData { mesh = mesh, submeshMetas = metas };
        }

        private static GameObject BuildMapPrefab(MapMetaDto map, Dictionary<string, GameObject> npcPrefabs)
        {
            string mapRootFolder = $"Assets/Game/Maps/{map.mapId}";
            string texFolder = $"{mapRootFolder}/Textures";
            string matFolder = $"{mapRootFolder}/Materials";
            string meshFolder = $"{mapRootFolder}/Meshes";

            var root = new GameObject($"{map.mapId}_Map");

            foreach (string grpName in MapGroupsOrder)
            {
                string pmeshPath = $"Tools/MapExportData/Maps/{map.mapId}/{grpName}.pmesh";
                if (!File.Exists(pmeshPath))
                    continue;

                var pdata = LoadPmeshToUnityMesh(pmeshPath, $"{meshFolder}/{grpName}.asset");
                var materials = new Material[pdata.submeshMetas.Count];
                bool isWater = grpName == "Water";

                for (int s = 0; s < pdata.submeshMetas.Count; s++)
                {
                    var sm = pdata.submeshMetas[s];
                    Texture2D tex = null;
                    if (!string.IsNullOrEmpty(sm.texName))
                    {
                        string tpath = $"{texFolder}/{sm.texName}";
                        tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tpath);
                    }
                    string safeMatName = SanitizeFileName(sm.matName);
                    string matPath = $"{matFolder}/{grpName}_{safeMatName}.mat";
                    materials[s] = CreateUrpMaterial(matPath, tex, sm.alphaMode, sm.doubleSided, isWater);
                }

                var child = new GameObject(grpName);
                child.transform.SetParent(root.transform, false);

                var mf = child.AddComponent<MeshFilter>();
                mf.sharedMesh = pdata.mesh;

                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterials = materials;
                mr.shadowCastingMode = isWater ? ShadowCastingMode.Off : ShadowCastingMode.On;

                if (grpName == "Ground_Walkable" || grpName == "Buildings_Structures" || grpName == "Portals")
                {
                    var mc = child.AddComponent<MeshCollider>();
                    mc.sharedMesh = pdata.mesh;
                    GameObjectUtility.SetStaticEditorFlags(child, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                }
                else if (grpName == "Foliage_Props")
                {
                    GameObjectUtility.SetStaticEditorFlags(child, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                }
                else if (isWater)
                {
                    child.AddComponent<WaterUVScroller>();
                }
            }

            // World-space static collider for animated SkeletalMesh3 buildings (avoids negative-scale MeshCollider warnings)
            string animColPmeshPath = $"Tools/MapExportData/Maps/{map.mapId}/AnimatedBuildings_Collider.pmesh";
            if (File.Exists(animColPmeshPath))
            {
                var colData = LoadPmeshToUnityMesh(animColPmeshPath, $"{meshFolder}/AnimatedBuildings_Collider.asset");
                var colGo = new GameObject("AnimatedBuildings_Collider");
                colGo.transform.SetParent(root.transform, false);
                var mc = colGo.AddComponent<MeshCollider>();
                mc.sharedMesh = colData.mesh;
                GameObjectUtility.SetStaticEditorFlags(colGo, StaticEditorFlags.BatchingStatic);
            }

            // Rigged & Animated SkeletalMesh3 Buildings (Steel Gym gears, Research Lab radar, Fire Gym, Secret Realm, Portal, Billboards, Crawdaunt)
            if (map.animatedBuildings != null && map.animatedBuildings.Length > 0)
            {
                var animBldgsRoot = new GameObject("Animated_Buildings");
                animBldgsRoot.transform.SetParent(root.transform, false);
                var builtBldgPrefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < map.animatedBuildings.Length; i++)
                {
                    var ab = map.animatedBuildings[i];
                    if (string.IsNullOrEmpty(ab.pcharPath) || !File.Exists(ab.pcharPath))
                        continue;
                    if (!builtBldgPrefabs.TryGetValue(ab.meshName, out var bldgPrefab))
                    {
                        bldgPrefab = BuildAnimatedBuildingPrefab(mapRootFolder, texFolder, ab.meshName, ab.pcharPath);
                        builtBldgPrefabs[ab.meshName] = bldgPrefab;
                    }
                    if (bldgPrefab == null)
                        continue;

                    // Outer holder applies UE3 world placement: pos=(tx,tz,-ty), rotY=rt[1], scale=(sx,sz,sy)
                    var holder = new GameObject($"AnimBldg_{i:D2}_{ab.meshName}");
                    holder.transform.SetParent(animBldgsRoot.transform, false);
                    holder.transform.localPosition = new Vector3(ab.position[0], ab.position[1], ab.position[2]);
                    holder.transform.localRotation = Quaternion.Euler(0f, ab.yaw, 0f);
                    holder.transform.localScale = new Vector3(ab.scale[0], ab.scale[1], ab.scale[2]);

                    // Inner child rotates -90 deg around Y to map glTF-Unity (xg,yg,-zg) to UE3-Unity (zg,yg,xg)
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(bldgPrefab, holder.transform);
                    inst.name = ab.meshName;
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                    inst.transform.localScale = Vector3.one;

                    var bldgAnim = inst.GetComponent<Animator>();
                    var prefabBldgAnim = bldgPrefab.GetComponent<Animator>();
                    if (bldgAnim != null && prefabBldgAnim != null && prefabBldgAnim.runtimeAnimatorController != null)
                    {
                        bldgAnim.runtimeAnimatorController = prefabBldgAnim.runtimeAnimatorController;
                        bldgAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                }
            }

            // Original UE3 Portal & MiJing (Secret Realm) Light & Vortex VFX (P_FX_chuansongmen_01 & P_FX_mijing)
            BuildPortalLightEffects(map, root.transform, mapRootFolder, texFolder, matFolder, meshFolder);

            // Original UE3 BlockingVolumes: invisible walls / fence lines / ramps over stairs / out-of-bounds
            if (map.blockingVolumes != null && map.blockingVolumes.Length > 0)
            {
                const int ignoreRaycastLayer = 2;
                var bvRoot = new GameObject("Collision_BlockingVolumes");
                bvRoot.layer = ignoreRaycastLayer;
                bvRoot.transform.SetParent(root.transform, false);
                string bvFolder = $"{meshFolder}/BlockingVolumes";
                EnsureFolderForAsset($"{bvFolder}/_placeholder.asset");
                for (int b = 0; b < map.blockingVolumes.Length; b++)
                {
                    var bv = map.blockingVolumes[b];
                    if (bv.verts == null || bv.tris == null || bv.verts.Length < 9 || bv.tris.Length < 3)
                        continue;
                    var vtx = new Vector3[bv.verts.Length / 3];
                    for (int v = 0; v < vtx.Length; v++)
                        vtx[v] = new Vector3(bv.verts[v * 3], bv.verts[v * 3 + 1], bv.verts[v * 3 + 2]);
                    var bvMesh = new Mesh { name = bv.name };
                    if (vtx.Length > 65000)
                        bvMesh.indexFormat = IndexFormat.UInt32;
                    bvMesh.vertices = vtx;
                    bvMesh.triangles = bv.tris;
                    bvMesh.RecalculateBounds();
                    string bvPath = $"{bvFolder}/{SanitizeFileName(bv.name)}.asset";
                    AssetDatabase.DeleteAsset(bvPath);
                    AssetDatabase.CreateAsset(bvMesh, bvPath);

                    var bvGo = new GameObject(bv.name);
                    bvGo.layer = ignoreRaycastLayer;
                    bvGo.transform.SetParent(bvRoot.transform, false);
                    var bvCol = bvGo.AddComponent<MeshCollider>();
                    bvCol.sharedMesh = bvMesh;
                    GameObjectUtility.SetStaticEditorFlags(bvGo, StaticEditorFlags.BatchingStatic);
                }
            }

            // Story NPCs placement at exact UPK coordinates
            if (map.storyNpcs != null && map.storyNpcs.Length > 0)
            {
                var npcsRoot = new GameObject("StoryNPCs");
                npcsRoot.transform.SetParent(root.transform, false);
                npcsRoot.AddComponent<StoryNpcAnimationGuarantor>();
                foreach (var npc in map.storyNpcs)
                {
                    if (!npcPrefabs.TryGetValue(npc.meshName, out var npcPrefab) || npcPrefab == null)
                        continue;

                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab, npcsRoot.transform);
                    inst.name = $"NPC_{npc.npcId}_{npc.meshName}";
                    inst.transform.localPosition = new Vector3(npc.position[0], npc.position[1], npc.position[2]);
                    // Story NPC .pmesh faces -Z_u locally, matching UE3 Yaw_ue = 0 (+Y_ue); Unity Euler Y = npc.yaw aligns exactly
                    inst.transform.localRotation = Quaternion.Euler(0f, npc.yaw, 0f);
                    float sc = npc.scale > 0.05f ? npc.scale : 0.72f;
                    inst.transform.localScale = Vector3.one * sc;

                    // Explicitly guarantee the instance Animator has its AnimatorController bound and never overridden to null!
                    var instAnim = inst.GetComponent<Animator>();
                    var prefabAnim = npcPrefab.GetComponent<Animator>();
                    if (instAnim != null)
                    {
                        RuntimeAnimatorController ctrl = (prefabAnim != null && prefabAnim.runtimeAnimatorController != null)
                            ? prefabAnim.runtimeAnimatorController
                            : AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"Assets/Game/Characters/NPCs/Animations/{npc.meshName}_Controller.controller");
                        instAnim.runtimeAnimatorController = ctrl;
                        instAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        instAnim.applyRootMotion = false;
                    }
                }
            }

            root.AddComponent<StoryNpcAnimationGuarantor>();

            string prefabPath = $"{mapRootFolder}/{map.mapId}_Map.prefab";
            EnsureFolderForAsset(prefabPath);
            var savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static GameObject BuildNpcPrefab(string meshName, string pmeshPath)
        {
            const string baseFolder = "Assets/Game/Characters/NPCs";
            var pdata = LoadPmeshToUnityMesh(pmeshPath, $"{baseFolder}/Meshes/{meshName}.asset");
            var materials = new Material[pdata.submeshMetas.Count];

            for (int s = 0; s < pdata.submeshMetas.Count; s++)
            {
                var sm = pdata.submeshMetas[s];
                Texture2D tex = string.IsNullOrEmpty(sm.texName)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<Texture2D>($"{baseFolder}/Textures/{sm.texName}");
                materials[s] = CreateUrpMaterial($"{baseFolder}/Materials/{meshName}_{s}.mat", tex, sm.alphaMode, true, false);
            }

            var go = new GameObject(meshName);
            go.AddComponent<MeshFilter>().sharedMesh = pdata.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            var cap = go.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.7f, 0f);
            cap.radius = 0.35f;
            cap.height = 1.4f;

            string prefabPath = $"{baseFolder}/{meshName}.prefab";
            EnsureFolderForAsset(prefabPath);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject BuildAnimatedBuildingPrefab(string mapRootFolder, string texFolder, string meshName, string pcharPath)
        {
            string baseFolder = $"{mapRootFolder}/AnimatedBuildings";
            using var fs = File.OpenRead(pcharPath);
            using var br = new BinaryReader(fs, Encoding.UTF8);

            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != "PCHR")
                throw new InvalidDataException($"Invalid PCHR magic in {pcharPath}");

            uint version = br.ReadUInt32();
            int nodeCount = (int)br.ReadUInt32();
            var nodes = new PcharNode[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                nodes[i] = new PcharNode
                {
                    name = ReadUtf8String(br),
                    parent = br.ReadInt32(),
                    t = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    r = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    s = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                };
            }

            int rootBoneIdx = br.ReadInt32();
            int jointCount = (int)br.ReadUInt32();
            int[] jointIndices = new int[jointCount];
            for (int i = 0; i < jointCount; i++)
                jointIndices[i] = br.ReadInt32();

            var bindPoses = new Matrix4x4[jointCount];
            for (int i = 0; i < jointCount; i++)
            {
                float[] m = new float[16];
                for (int k = 0; k < 16; k++) m[k] = br.ReadSingle();
                Matrix4x4 bindMat = Matrix4x4.identity;
                bindMat.SetColumn(0, new Vector4(m[0], m[1], m[2], m[3]));
                bindMat.SetColumn(1, new Vector4(m[4], m[5], m[6], m[7]));
                bindMat.SetColumn(2, new Vector4(m[8], m[9], m[10], m[11]));
                bindMat.SetColumn(3, new Vector4(m[12], m[13], m[14], m[15]));
                bindPoses[i] = bindMat;
            }

            int subMeshCount = (int)br.ReadUInt32();
            var allPositions = new List<Vector3>();
            var allNormals = new List<Vector3>();
            var allUvs = new List<Vector2>();
            var allBoneWeights = new List<BoneWeight>();
            var subTriangles = new List<int[]>();
            var materials = new Material[subMeshCount];

            for (int s = 0; s < subMeshCount; s++)
            {
                string texName = ReadUtf8String(br);
                int vertCount = (int)br.ReadUInt32();
                int baseVert = allPositions.Count;

                for (int i = 0; i < vertCount; i++)
                    allPositions.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                for (int i = 0; i < vertCount; i++)
                    allNormals.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                for (int i = 0; i < vertCount; i++)
                    allUvs.Add(new Vector2(br.ReadSingle(), br.ReadSingle()));

                int[] jBuf = new int[vertCount * 4];
                for (int i = 0; i < vertCount * 4; i++)
                    jBuf[i] = br.ReadInt32();

                for (int i = 0; i < vertCount; i++)
                {
                    allBoneWeights.Add(new BoneWeight
                    {
                        boneIndex0 = jBuf[i * 4 + 0],
                        boneIndex1 = jBuf[i * 4 + 1],
                        boneIndex2 = jBuf[i * 4 + 2],
                        boneIndex3 = jBuf[i * 4 + 3],
                        weight0 = br.ReadSingle(),
                        weight1 = br.ReadSingle(),
                        weight2 = br.ReadSingle(),
                        weight3 = br.ReadSingle(),
                    });
                }

                int idxCount = (int)br.ReadUInt32();
                int[] tris = new int[idxCount];
                for (int i = 0; i < idxCount; i++)
                    tris[i] = baseVert + (int)br.ReadUInt32();
                subTriangles.Add(tris);

                Texture2D tex = string.IsNullOrEmpty(texName)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/{texName}");
                materials[s] = CreateUrpMaterial($"{baseFolder}/Materials/{meshName}_{s}.mat", tex, 0, true, false);
            }

            string meshAssetPath = $"{baseFolder}/Meshes/{meshName}.asset";
            EnsureFolderForAsset(meshAssetPath);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
            }
            else
            {
                mesh.Clear();
            }

            mesh.name = meshName;
            mesh.indexFormat = allPositions.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(allPositions);
            mesh.SetNormals(allNormals);
            mesh.SetUVs(0, allUvs);
            mesh.boneWeights = allBoneWeights.ToArray();
            mesh.bindposes = bindPoses;
            mesh.subMeshCount = subMeshCount;
            for (int s = 0; s < subMeshCount; s++)
                mesh.SetTriangles(subTriangles[s], s, false);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var rootGo = new GameObject(meshName);
            var nodeTransforms = new Transform[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                var ngo = new GameObject(nodes[i].name);
                nodeTransforms[i] = ngo.transform;
            }
            for (int i = 0; i < nodeCount; i++)
            {
                Transform parentTf = (nodes[i].parent >= 0 && nodes[i].parent < nodeCount)
                    ? nodeTransforms[nodes[i].parent]
                    : rootGo.transform;
                nodeTransforms[i].SetParent(parentTf, false);
                nodeTransforms[i].localPosition = nodes[i].t;
                nodeTransforms[i].localRotation = nodes[i].r;
                nodeTransforms[i].localScale = nodes[i].s;
            }

            var bones = new Transform[jointCount];
            for (int i = 0; i < jointCount; i++)
                bones[i] = nodeTransforms[jointIndices[i]];

            var meshHolder = new GameObject($"{meshName}_Mesh");
            meshHolder.transform.SetParent(rootGo.transform, false);
            var smr = meshHolder.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = nodeTransforms[Mathf.Clamp(rootBoneIdx, 0, nodeCount - 1)];
            smr.sharedMaterials = materials;
            smr.updateWhenOffscreen = true;

            int clipCount = (int)br.ReadUInt32();
            AnimationClip defaultClip = null;
            for (int c = 0; c < clipCount; c++)
            {
                string clipName = ReadUtf8String(br);
                float duration = br.ReadSingle();
                int trackCount = (int)br.ReadUInt32();

                var clip = new AnimationClip { name = clipName, frameRate = 30f };
                for (int t = 0; t < trackCount; t++)
                {
                    int nodeIdx = br.ReadInt32();
                    byte pathType = br.ReadByte();
                    int keyCount = (int)br.ReadUInt32();

                    float[] times = new float[keyCount];
                    for (int k = 0; k < keyCount; k++)
                        times[k] = br.ReadSingle();

                    string relPath = AnimationUtility.CalculateTransformPath(nodeTransforms[nodeIdx], rootGo.transform);

                    if (pathType == 0)
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.z", new AnimationCurve(kz));
                    }
                    else if (pathType == 1)
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        var kw = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                            kw[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.z", new AnimationCurve(kz));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.w", new AnimationCurve(kw));
                    }
                    else
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        var cx = new AnimationCurve(kx);
                        var cy = new AnimationCurve(ky);
                        var cz = new AnimationCurve(kz);
                        for (int k = 0; k < keyCount; k++)
                        {
                            AnimationUtility.SetKeyLeftTangentMode(cx, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cx, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyLeftTangentMode(cy, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cy, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyLeftTangentMode(cz, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cz, k, AnimationUtility.TangentMode.Constant);
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localScale.x", cx);
                        clip.SetCurve(relPath, typeof(Transform), "localScale.y", cy);
                        clip.SetCurve(relPath, typeof(Transform), "localScale.z", cz);
                    }
                }

                clip.EnsureQuaternionContinuity();
                var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                clipSettings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

                string clipPath = $"{baseFolder}/Animations/{meshName}_{clipName}.anim";
                EnsureFolderForAsset(clipPath);
                var existingClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (existingClip != null)
                {
                    EditorUtility.CopySerialized(clip, existingClip);
                    EditorUtility.SetDirty(existingClip);
                    if (defaultClip == null || clipName == "Idle_A")
                        defaultClip = existingClip;
                }
                else
                {
                    AssetDatabase.CreateAsset(clip, clipPath);
                    var savedClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    if (defaultClip == null || clipName == "Idle_A")
                        defaultClip = savedClip;
                }
            }

            if (defaultClip != null)
            {
                string ctrlPath = $"{baseFolder}/Animations/{meshName}_Controller.controller";
                EnsureFolderForAsset(ctrlPath);
                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
                if (ctrl == null)
                {
                    ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                    var sm = ctrl.layers[0].stateMachine;
                    var idleState = sm.AddState("Idle_A");
                    idleState.motion = defaultClip;
                    sm.defaultState = idleState;
                    EditorUtility.SetDirty(ctrl);
                }
                else
                {
                    var sm = ctrl.layers[0].stateMachine;
                    foreach (var st in sm.states)
                    {
                        if (st.state.name == "Idle_A")
                            st.state.motion = defaultClip;
                    }
                    EditorUtility.SetDirty(ctrl);
                }

                var anim = rootGo.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            string prefabPath = $"{baseFolder}/{meshName}.prefab";
            EnsureFolderForAsset(prefabPath);
            var savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(rootGo);
            return savedPrefab;
        }

        private static GameObject BuildRiggedNpcPrefab(string meshName, string pcharPath)
        {
            const string baseFolder = "Assets/Game/Characters/NPCs";
            using var fs = File.OpenRead(pcharPath);
            using var br = new BinaryReader(fs, Encoding.UTF8);

            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != "PCHR")
                throw new InvalidDataException($"Invalid PCHR magic in {pcharPath}");

            uint version = br.ReadUInt32();
            int nodeCount = (int)br.ReadUInt32();
            var nodes = new PcharNode[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                nodes[i] = new PcharNode
                {
                    name = ReadUtf8String(br),
                    parent = br.ReadInt32(),
                    t = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    r = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    s = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                };
            }

            int rootBoneIdx = br.ReadInt32();
            int jointCount = (int)br.ReadUInt32();
            int[] jointIndices = new int[jointCount];
            for (int i = 0; i < jointCount; i++)
                jointIndices[i] = br.ReadInt32();

            var bindPoses = new Matrix4x4[jointCount];
            for (int i = 0; i < jointCount; i++)
            {
                float[] m = new float[16];
                for (int k = 0; k < 16; k++) m[k] = br.ReadSingle();
                Matrix4x4 bindMat = Matrix4x4.identity;
                bindMat.SetColumn(0, new Vector4(m[0], m[1], m[2], m[3]));
                bindMat.SetColumn(1, new Vector4(m[4], m[5], m[6], m[7]));
                bindMat.SetColumn(2, new Vector4(m[8], m[9], m[10], m[11]));
                bindMat.SetColumn(3, new Vector4(m[12], m[13], m[14], m[15]));
                bindPoses[i] = bindMat;
            }

            uint subMeshCount = br.ReadUInt32();
            string texName = ReadUtf8String(br);
            int vertCount = (int)br.ReadUInt32();

            var positions = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var boneWeights = new BoneWeight[vertCount];

            for (int i = 0; i < vertCount; i++)
                positions[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < vertCount; i++)
                normals[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < vertCount; i++)
                uvs[i] = new Vector2(br.ReadSingle(), br.ReadSingle());

            int[] jBuf = new int[vertCount * 4];
            for (int i = 0; i < vertCount * 4; i++)
                jBuf[i] = br.ReadInt32();

            for (int i = 0; i < vertCount; i++)
            {
                boneWeights[i] = new BoneWeight
                {
                    boneIndex0 = jBuf[i * 4 + 0],
                    boneIndex1 = jBuf[i * 4 + 1],
                    boneIndex2 = jBuf[i * 4 + 2],
                    boneIndex3 = jBuf[i * 4 + 3],
                    weight0 = br.ReadSingle(),
                    weight1 = br.ReadSingle(),
                    weight2 = br.ReadSingle(),
                    weight3 = br.ReadSingle(),
                };
            }

            int idxCount = (int)br.ReadUInt32();
            int[] triangles = new int[idxCount];
            for (int i = 0; i < idxCount; i++)
                triangles[i] = (int)br.ReadUInt32();

            string meshAssetPath = $"{baseFolder}/Meshes/{meshName}.asset";
            EnsureFolderForAsset(meshAssetPath);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
            }
            else
            {
                mesh.Clear();
            }

            mesh.name = meshName;
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.boneWeights = boneWeights;
            mesh.bindposes = bindPoses;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var rootGo = new GameObject(meshName);
            var cap = rootGo.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.95f, 0f);
            cap.radius = 0.38f;
            cap.height = 1.9f;

            var nodeTransforms = new Transform[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                var ngo = new GameObject(nodes[i].name);
                nodeTransforms[i] = ngo.transform;
            }
            for (int i = 0; i < nodeCount; i++)
            {
                Transform parentTf = (nodes[i].parent >= 0 && nodes[i].parent < nodeCount)
                    ? nodeTransforms[nodes[i].parent]
                    : rootGo.transform;
                nodeTransforms[i].SetParent(parentTf, false);
                nodeTransforms[i].localPosition = nodes[i].t;
                nodeTransforms[i].localRotation = nodes[i].r;
                nodeTransforms[i].localScale = nodes[i].s;
            }

            var bones = new Transform[jointCount];
            for (int i = 0; i < jointCount; i++)
                bones[i] = nodeTransforms[jointIndices[i]];

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{baseFolder}/Textures/{texName}");
            Material mat = CreateUrpMaterial($"{baseFolder}/Materials/{meshName}.mat", tex, 0, true, false);

            var meshHolder = new GameObject($"{meshName}_Mesh");
            meshHolder.transform.SetParent(rootGo.transform, false);
            var smr = meshHolder.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = nodeTransforms[Mathf.Clamp(rootBoneIdx, 0, nodeCount - 1)];
            smr.sharedMaterial = mat;
            smr.updateWhenOffscreen = true;

            int clipCount = (int)br.ReadUInt32();
            var clipsByName = new Dictionary<string, AnimationClip>();
            for (int c = 0; c < clipCount; c++)
            {
                string clipName = ReadUtf8String(br);
                float duration = br.ReadSingle();
                int trackCount = (int)br.ReadUInt32();

                var clip = new AnimationClip { name = clipName, frameRate = 30f };
                for (int t = 0; t < trackCount; t++)
                {
                    int nodeIdx = br.ReadInt32();
                    byte pathType = br.ReadByte();
                    int keyCount = (int)br.ReadUInt32();

                    float[] times = new float[keyCount];
                    for (int k = 0; k < keyCount; k++)
                        times[k] = br.ReadSingle();

                    string relPath = AnimationUtility.CalculateTransformPath(nodeTransforms[nodeIdx], rootGo.transform);

                    if (pathType == 0)
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.z", new AnimationCurve(kz));
                    }
                    else if (pathType == 1)
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        var kw = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                            kw[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.z", new AnimationCurve(kz));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.w", new AnimationCurve(kw));
                    }
                    else
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        var cx = new AnimationCurve(kx);
                        var cy = new AnimationCurve(ky);
                        var cz = new AnimationCurve(kz);
                        for (int k = 0; k < keyCount; k++)
                        {
                            AnimationUtility.SetKeyLeftTangentMode(cx, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cx, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyLeftTangentMode(cy, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cy, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyLeftTangentMode(cz, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cz, k, AnimationUtility.TangentMode.Constant);
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localScale.x", cx);
                        clip.SetCurve(relPath, typeof(Transform), "localScale.y", cy);
                        clip.SetCurve(relPath, typeof(Transform), "localScale.z", cz);
                    }
                }

                clip.EnsureQuaternionContinuity();
                var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                clipSettings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

                string clipPath = $"{baseFolder}/Animations/{meshName}_{clipName}.anim";
                EnsureFolderForAsset(clipPath);
                var existingClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (existingClip != null)
                {
                    EditorUtility.CopySerialized(clip, existingClip);
                    EditorUtility.SetDirty(existingClip);
                    clipsByName[clipName] = existingClip;
                }
                else
                {
                    AssetDatabase.CreateAsset(clip, clipPath);
                    clipsByName[clipName] = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                }
            }

            string ctrlPath = $"{baseFolder}/Animations/{meshName}_Controller.controller";
            EnsureFolderForAsset(ctrlPath);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl == null)
            {
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                var sm = ctrl.layers[0].stateMachine;

                var idleState = sm.AddState("Idle_A");
                if (clipsByName.TryGetValue("Idle_A", out var idleClip))
                    idleState.motion = idleClip;
                idleState.cycleOffset = ((meshName.GetHashCode() & 0x7FFFFFFF) % 97) / 97f;
                sm.defaultState = idleState;

                if (clipsByName.TryGetValue("Xiuxian_A", out var xiuAClip))
                {
                    var xiuAState = sm.AddState("Xiuxian_A");
                    xiuAState.motion = xiuAClip;

                    var toXiuA = idleState.AddTransition(xiuAState);
                    toXiuA.hasExitTime = true;
                    toXiuA.exitTime = 2.0f;
                    toXiuA.duration = 0.2f;

                    if (clipsByName.TryGetValue("Xiuxian_B", out var xiuBClip) && idleClip != null)
                    {
                        var idle2State = sm.AddState("Idle_A_2");
                        idle2State.motion = idleClip;
                        var xiuBState = sm.AddState("Xiuxian_B");
                        xiuBState.motion = xiuBClip;

                        var toIdle2 = xiuAState.AddTransition(idle2State);
                        toIdle2.hasExitTime = true;
                        toIdle2.exitTime = 1.0f;
                        toIdle2.duration = 0.2f;

                        var toXiuB = idle2State.AddTransition(xiuBState);
                        toXiuB.hasExitTime = true;
                        toXiuB.exitTime = 2.0f;
                        toXiuB.duration = 0.2f;

                        var toIdle1 = xiuBState.AddTransition(idleState);
                        toIdle1.hasExitTime = true;
                        toIdle1.exitTime = 1.0f;
                        toIdle1.duration = 0.2f;
                    }
                    else
                    {
                        var backToIdle = xiuAState.AddTransition(idleState);
                        backToIdle.hasExitTime = true;
                        backToIdle.exitTime = 1.0f;
                        backToIdle.duration = 0.2f;
                    }
                }

                if (clipsByName.TryGetValue("Talk", out var talkClip))
                {
                    ctrl.AddParameter("Talk", AnimatorControllerParameterType.Trigger);
                    var talkState = sm.AddState("Talk");
                    talkState.motion = talkClip;
                    var anyToTalk = sm.AddAnyStateTransition(talkState);
                    anyToTalk.hasExitTime = false;
                    anyToTalk.duration = 0.15f;
                    anyToTalk.AddCondition(AnimatorConditionMode.If, 0f, "Talk");
                    var talkToIdle = talkState.AddTransition(idleState);
                    talkToIdle.hasExitTime = true;
                    talkToIdle.exitTime = 1.0f;
                    talkToIdle.duration = 0.2f;
                }
                EditorUtility.SetDirty(ctrl);
            }
            else
            {
                var sm = ctrl.layers[0].stateMachine;
                foreach (var st in sm.states)
                {
                    if ((st.state.name == "Idle_A" || st.state.name == "Idle_A_2") && clipsByName.TryGetValue("Idle_A", out var ic))
                        st.state.motion = ic;
                    else if (st.state.name == "Xiuxian_A" && clipsByName.TryGetValue("Xiuxian_A", out var xa))
                        st.state.motion = xa;
                    else if (st.state.name == "Xiuxian_B" && clipsByName.TryGetValue("Xiuxian_B", out var xb))
                        st.state.motion = xb;
                    else if (st.state.name == "Talk" && clipsByName.TryGetValue("Talk", out var tc))
                        st.state.motion = tc;
                }
                EditorUtility.SetDirty(ctrl);
            }

            var anim = rootGo.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            string prefabPath = $"{baseFolder}/{meshName}.prefab";
            EnsureFolderForAsset(prefabPath);
            var savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(rootGo);
            return savedPrefab;
        }

        private static List<Profile3DCharacterManager.ModelPrefabEntry> BuildAllProfile3DModelPrefabs(Dictionary<string, GameObject> existingNpcPrefabs)
        {
            var list = new List<Profile3DCharacterManager.ModelPrefabEntry>();
            if (!File.Exists(ProfileModelsManifestPath))
                return list;

            var pManifest = JsonUtility.FromJson<ProfileModelsManifestDto>(File.ReadAllText(ProfileModelsManifestPath, Encoding.UTF8));
            if (pManifest?.models == null)
                return list;

            EditorUtility.DisplayProgressBar("PokeMaster Phase 1", "Building 3D Profile Prefabs (Gogoat, Costumes, Dolls)...", 0.48f);
            foreach (var m in pManifest.models)
            {
                if (m == null || string.IsNullOrEmpty(m.meshName) || !File.Exists(m.pcharPath))
                    continue;

                GameObject prefab;
                if (existingNpcPrefabs != null && existingNpcPrefabs.TryGetValue(m.meshName, out var cachedNpc) && cachedNpc != null)
                {
                    prefab = cachedNpc;
                }
                else
                {
                    string existingAssetPath = $"Assets/Game/Characters/ProfileModels/{m.meshName}.prefab";
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(existingAssetPath);
                    if (prefab == null)
                        prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/NPCs/{m.meshName}.prefab");
                    if (prefab == null)
                        prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Characters/Protagonist/{m.meshName}.prefab");
                    if (prefab == null || m.category == "Mount" || m.meshName == "HT_ZJ_ZhuJueNan_Profile")
                        prefab = BuildProfile3DPcharPrefab(m.meshName, m.pcharPath);
                }

                if (prefab != null)
                {
                    list.Add(new Profile3DCharacterManager.ModelPrefabEntry
                    {
                        modelId = m.meshName,
                        category = m.category,
                        prefab = prefab,
                    });
                }
            }
            return list;
        }

        private static GameObject BuildProfile3DPcharPrefab(string meshName, string pcharPath)
        {
            const string baseFolder = "Assets/Game/Characters/ProfileModels";
            using var fs = File.OpenRead(pcharPath);
            using var br = new BinaryReader(fs, Encoding.UTF8);

            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != "PCHR")
                return null;

            uint version = br.ReadUInt32();
            int nodeCount = (int)br.ReadUInt32();
            var nodes = new PcharNode[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                nodes[i] = new PcharNode
                {
                    name = ReadUtf8String(br),
                    parent = br.ReadInt32(),
                    t = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    r = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    s = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                };
            }

            int rootBoneIdx = br.ReadInt32();
            int jointCount = (int)br.ReadUInt32();
            int[] jointIndices = new int[jointCount];
            for (int i = 0; i < jointCount; i++)
                jointIndices[i] = br.ReadInt32();

            var bindPoses = new Matrix4x4[jointCount];
            for (int i = 0; i < jointCount; i++)
            {
                float[] m = new float[16];
                for (int k = 0; k < 16; k++) m[k] = br.ReadSingle();
                Matrix4x4 bindMat = Matrix4x4.identity;
                bindMat.SetColumn(0, new Vector4(m[0], m[1], m[2], m[3]));
                bindMat.SetColumn(1, new Vector4(m[4], m[5], m[6], m[7]));
                bindMat.SetColumn(2, new Vector4(m[8], m[9], m[10], m[11]));
                bindMat.SetColumn(3, new Vector4(m[12], m[13], m[14], m[15]));
                bindPoses[i] = bindMat;
            }

            uint subMeshCount = br.ReadUInt32();
            string texName = ReadUtf8String(br);
            int vertCount = (int)br.ReadUInt32();

            var positions = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var boneWeights = new BoneWeight[vertCount];

            for (int i = 0; i < vertCount; i++)
                positions[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < vertCount; i++)
                normals[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < vertCount; i++)
                uvs[i] = new Vector2(br.ReadSingle(), br.ReadSingle());

            int[] jBuf = new int[vertCount * 4];
            for (int i = 0; i < vertCount * 4; i++)
                jBuf[i] = br.ReadInt32();

            for (int i = 0; i < vertCount; i++)
            {
                boneWeights[i] = new BoneWeight
                {
                    boneIndex0 = jBuf[i * 4 + 0],
                    boneIndex1 = jBuf[i * 4 + 1],
                    boneIndex2 = jBuf[i * 4 + 2],
                    boneIndex3 = jBuf[i * 4 + 3],
                    weight0 = br.ReadSingle(),
                    weight1 = br.ReadSingle(),
                    weight2 = br.ReadSingle(),
                    weight3 = br.ReadSingle(),
                };
            }

            int idxCount = (int)br.ReadUInt32();
            int[] triangles = new int[idxCount];
            for (int i = 0; i < idxCount; i++)
                triangles[i] = (int)br.ReadUInt32();

            string meshAssetPath = $"{baseFolder}/Meshes/{meshName}.asset";
            EnsureFolderForAsset(meshAssetPath);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
            }
            else
            {
                mesh.Clear();
            }

            mesh.name = meshName;
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.boneWeights = boneWeights;
            mesh.bindposes = bindPoses;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var rootGo = new GameObject(meshName);
            var nodeTransforms = new Transform[nodeCount];
            for (int i = 0; i < nodeCount; i++)
                nodeTransforms[i] = new GameObject(nodes[i].name).transform;

            for (int i = 0; i < nodeCount; i++)
            {
                Transform parentTf = (nodes[i].parent >= 0 && nodes[i].parent < nodeCount)
                    ? nodeTransforms[nodes[i].parent]
                    : rootGo.transform;
                nodeTransforms[i].SetParent(parentTf, false);
                nodeTransforms[i].localPosition = nodes[i].t;
                nodeTransforms[i].localRotation = nodes[i].r;
                nodeTransforms[i].localScale = nodes[i].s;
            }

            var bones = new Transform[jointCount];
            for (int i = 0; i < jointCount; i++)
                bones[i] = nodeTransforms[jointIndices[i]];

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{baseFolder}/Textures/{texName}");
            if (tex == null)
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Characters/NPCs/Textures/{texName}");
            Material mat = CreateUrpMaterial($"{baseFolder}/Materials/{meshName}.mat", tex, 0, true, false);

            var meshHolder = new GameObject($"{meshName}_Mesh");
            meshHolder.transform.SetParent(rootGo.transform, false);
            var smr = meshHolder.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = nodeTransforms[Mathf.Clamp(rootBoneIdx, 0, nodeCount - 1)];
            smr.sharedMaterial = mat;
            smr.updateWhenOffscreen = true;

            int clipCount = (int)br.ReadUInt32();
            AnimationClip defaultClip = null;
            var savedClips = new List<(string name, AnimationClip clip)>();
            for (int c = 0; c < clipCount; c++)
            {
                string clipName = ReadUtf8String(br);
                float duration = br.ReadSingle();
                int trackCount = (int)br.ReadUInt32();

                var clip = new AnimationClip { name = clipName, frameRate = 30f };
                for (int t = 0; t < trackCount; t++)
                {
                    int nodeIdx = br.ReadInt32();
                    byte pathType = br.ReadByte();
                    int keyCount = (int)br.ReadUInt32();

                    float[] times = new float[keyCount];
                    for (int k = 0; k < keyCount; k++)
                        times[k] = br.ReadSingle();

                    string relPath = AnimationUtility.CalculateTransformPath(nodeTransforms[nodeIdx], rootGo.transform);

                    if (pathType == 0)
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.z", new AnimationCurve(kz));
                    }
                    else if (pathType == 1)
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        var kw = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                            kw[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.z", new AnimationCurve(kz));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.w", new AnimationCurve(kw));
                    }
                    else
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localScale.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localScale.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localScale.z", new AnimationCurve(kz));
                    }
                }

                clip.EnsureQuaternionContinuity();
                var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                clipSettings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

                string clipPath = $"{baseFolder}/Animations/{meshName}_{clipName}.anim";
                EnsureFolderForAsset(clipPath);
                if (File.Exists(clipPath))
                    AssetDatabase.DeleteAsset(clipPath);
                AssetDatabase.CreateAsset(clip, clipPath);
                var savedClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                savedClips.Add((clipName, savedClip));
                if (defaultClip == null || clipName == "Idle_A" || clipName == "Idle_ZuoQiShanYang")
                    defaultClip = savedClip;
            }

            if (defaultClip != null)
            {
                string ctrlPath = $"{baseFolder}/Animations/{meshName}_Controller.controller";
                EnsureFolderForAsset(ctrlPath);
                if (File.Exists(ctrlPath))
                    AssetDatabase.DeleteAsset(ctrlPath);
                var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                var sm = ctrl.layers[0].stateMachine;
                AnimatorState defaultState = null;
                foreach (var sc in savedClips)
                {
                    if (sc.clip == null) continue;
                    var st = sm.AddState(sc.name);
                    st.motion = sc.clip;
                    if (sc.clip == defaultClip && defaultState == null)
                        defaultState = st;
                }
                if (defaultState != null)
                    sm.defaultState = defaultState;

                var anim = rootGo.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            string prefabPath = $"{baseFolder}/{meshName}.prefab";
            EnsureFolderForAsset(prefabPath);
            var savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(rootGo);
            return savedPrefab;
        }

        #endregion

        #region Rigged Protagonist (.pchar) Builder

        private struct PcharNode
        {
            public string name;
            public int parent;
            public Vector3 t;
            public Quaternion r;
            public Vector3 s;
        }

        private static GameObject BuildProtagonistPrefab(ProtagonistDto dto)
        {
            const string baseFolder = "Assets/Game/Characters/Protagonist";
            string pcharPath = dto.pcharPath;
            using var fs = File.OpenRead(pcharPath);
            using var br = new BinaryReader(fs, Encoding.UTF8);

            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != "PCHR")
                throw new InvalidDataException($"Invalid PCHR magic in {pcharPath}");

            uint version = br.ReadUInt32();
            int nodeCount = (int)br.ReadUInt32();
            var nodes = new PcharNode[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                nodes[i] = new PcharNode
                {
                    name = ReadUtf8String(br),
                    parent = br.ReadInt32(),
                    t = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    r = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    s = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                };
            }

            int rootBoneIdx = br.ReadInt32();
            int jointCount = (int)br.ReadUInt32();
            int[] jointIndices = new int[jointCount];
            for (int i = 0; i < jointCount; i++)
                jointIndices[i] = br.ReadInt32();

            var bindPoses = new Matrix4x4[jointCount];
            for (int i = 0; i < jointCount; i++)
            {
                float[] m = new float[16];
                for (int k = 0; k < 16; k++) m[k] = br.ReadSingle();
                Matrix4x4 bindMat = Matrix4x4.identity;
                bindMat.SetColumn(0, new Vector4(m[0], m[1], m[2], m[3]));
                bindMat.SetColumn(1, new Vector4(m[4], m[5], m[6], m[7]));
                bindMat.SetColumn(2, new Vector4(m[8], m[9], m[10], m[11]));
                bindMat.SetColumn(3, new Vector4(m[12], m[13], m[14], m[15]));
                bindPoses[i] = bindMat;
            }

            uint subMeshCount = br.ReadUInt32();
            string texName = ReadUtf8String(br);
            int vertCount = (int)br.ReadUInt32();

            var positions = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var boneWeights = new BoneWeight[vertCount];

            for (int i = 0; i < vertCount; i++)
                positions[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < vertCount; i++)
                normals[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < vertCount; i++)
                uvs[i] = new Vector2(br.ReadSingle(), br.ReadSingle());

            int[] jBuf = new int[vertCount * 4];
            for (int i = 0; i < vertCount * 4; i++)
                jBuf[i] = br.ReadInt32();

            for (int i = 0; i < vertCount; i++)
            {
                boneWeights[i] = new BoneWeight
                {
                    boneIndex0 = jBuf[i * 4 + 0],
                    boneIndex1 = jBuf[i * 4 + 1],
                    boneIndex2 = jBuf[i * 4 + 2],
                    boneIndex3 = jBuf[i * 4 + 3],
                    weight0 = br.ReadSingle(),
                    weight1 = br.ReadSingle(),
                    weight2 = br.ReadSingle(),
                    weight3 = br.ReadSingle(),
                };
            }

            int idxCount = (int)br.ReadUInt32();
            int[] triangles = new int[idxCount];
            for (int i = 0; i < idxCount; i++)
                triangles[i] = (int)br.ReadUInt32();

            // Build Mesh asset
            string meshAssetPath = $"{baseFolder}/Meshes/{dto.meshName}.asset";
            EnsureFolderForAsset(meshAssetPath);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
            }
            else
            {
                mesh.Clear();
            }

            mesh.name = dto.meshName;
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.boneWeights = boneWeights;
            mesh.bindposes = bindPoses;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            // Create skeleton GameObject hierarchy
            var rootGo = new GameObject(dto.meshName);
            var nodeTransforms = new Transform[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                var ngo = new GameObject(nodes[i].name);
                nodeTransforms[i] = ngo.transform;
            }
            for (int i = 0; i < nodeCount; i++)
            {
                Transform parentTf = (nodes[i].parent >= 0 && nodes[i].parent < nodeCount)
                    ? nodeTransforms[nodes[i].parent]
                    : rootGo.transform;
                nodeTransforms[i].SetParent(parentTf, false);
                nodeTransforms[i].localPosition = nodes[i].t;
                nodeTransforms[i].localRotation = nodes[i].r;
                nodeTransforms[i].localScale = nodes[i].s;
            }

            var bones = new Transform[jointCount];
            for (int i = 0; i < jointCount; i++)
                bones[i] = nodeTransforms[jointIndices[i]];

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{baseFolder}/Textures/{texName}");
            Material mat = CreateUrpMaterial($"{baseFolder}/Materials/{dto.meshName}.mat", tex, 0, true, false);

            var meshHolder = new GameObject($"{dto.meshName}_Mesh");
            meshHolder.transform.SetParent(rootGo.transform, false);
            var smr = meshHolder.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = nodeTransforms[Mathf.Clamp(rootBoneIdx, 0, nodeCount - 1)];
            smr.sharedMaterial = mat;
            smr.updateWhenOffscreen = true;

            // Read & create animation clips
            int clipCount = (int)br.ReadUInt32();
            var clipsByName = new Dictionary<string, AnimationClip>();
            for (int c = 0; c < clipCount; c++)
            {
                string clipName = ReadUtf8String(br);
                float duration = br.ReadSingle();
                int trackCount = (int)br.ReadUInt32();

                var clip = new AnimationClip { name = clipName, frameRate = 30f };
                for (int t = 0; t < trackCount; t++)
                {
                    int nodeIdx = br.ReadInt32();
                    byte pathType = br.ReadByte();
                    int keyCount = (int)br.ReadUInt32();

                    float[] times = new float[keyCount];
                    for (int k = 0; k < keyCount; k++)
                        times[k] = br.ReadSingle();

                    string relPath = AnimationUtility.CalculateTransformPath(nodeTransforms[nodeIdx], rootGo.transform);

                    if (pathType == 0) // translation
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localPosition.z", new AnimationCurve(kz));
                    }
                    else if (pathType == 1) // rotation
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        var kw = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                            kw[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.x", new AnimationCurve(kx));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.y", new AnimationCurve(ky));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.z", new AnimationCurve(kz));
                        clip.SetCurve(relPath, typeof(Transform), "localRotation.w", new AnimationCurve(kw));
                    }
                    else // scale
                    {
                        var kx = new Keyframe[keyCount];
                        var ky = new Keyframe[keyCount];
                        var kz = new Keyframe[keyCount];
                        for (int k = 0; k < keyCount; k++)
                        {
                            kx[k] = new Keyframe(times[k], br.ReadSingle());
                            ky[k] = new Keyframe(times[k], br.ReadSingle());
                            kz[k] = new Keyframe(times[k], br.ReadSingle());
                        }
                        var cx = new AnimationCurve(kx);
                        var cy = new AnimationCurve(ky);
                        var cz = new AnimationCurve(kz);
                        for (int k = 0; k < keyCount; k++)
                        {
                            AnimationUtility.SetKeyLeftTangentMode(cx, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cx, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyLeftTangentMode(cy, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cy, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyLeftTangentMode(cz, k, AnimationUtility.TangentMode.Constant);
                            AnimationUtility.SetKeyRightTangentMode(cz, k, AnimationUtility.TangentMode.Constant);
                        }
                        clip.SetCurve(relPath, typeof(Transform), "localScale.x", cx);
                        clip.SetCurve(relPath, typeof(Transform), "localScale.y", cy);
                        clip.SetCurve(relPath, typeof(Transform), "localScale.z", cz);
                    }
                }

                clip.EnsureQuaternionContinuity();
                var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                clipSettings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

                string clipPath = $"{baseFolder}/Animations/{dto.meshName}_{clipName}.anim";
                EnsureFolderForAsset(clipPath);
                if (File.Exists(clipPath))
                    AssetDatabase.DeleteAsset(clipPath);
                AssetDatabase.CreateAsset(clip, clipPath);
                clipsByName[clipName] = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            }

            // Build AnimatorController
            string ctrlPath = $"{baseFolder}/Animations/{dto.meshName}_Controller.controller";
            EnsureFolderForAsset(ctrlPath);
            if (File.Exists(ctrlPath))
                AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var sm = ctrl.layers[0].stateMachine;
            var idleState = sm.AddState("Idle_A");
            if (clipsByName.TryGetValue("Idle_A", out var idleClip))
                idleState.motion = idleClip;
            sm.defaultState = idleState;

            var runState = sm.AddState("Run");
            if (clipsByName.TryGetValue("Run", out var runClip))
                runState.motion = runClip;

            var toRun = idleState.AddTransition(runState);
            toRun.hasExitTime = false;
            toRun.duration = 0.12f;
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            var toIdle = runState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.12f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            var anim = rootGo.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;

            string prefabPath = $"{baseFolder}/{dto.meshName}.prefab";
            EnsureFolderForAsset(prefabPath);
            var savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(rootGo);
            return savedPrefab;
        }

        #endregion

        #region Scene & HUD Builder

        private static string BuildMapScene(
            MapMetaDto map,
            GameObject mapPrefab,
            GameObject maleProtagPrefab,
            List<Profile3DCharacterManager.ModelPrefabEntry> profile3DEntries)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Lighting & Atmosphere
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.89f);
            light.intensity = 1.35f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.76f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.60f, 0.66f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.34f, 0.30f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.68f, 0.82f, 0.95f);
            RenderSettings.fogStartDistance = 65f;
            RenderSettings.fogEndDistance = 170f;

            // 2. Map Environment Prefab
            var mapInst = (GameObject)PrefabUtility.InstantiatePrefab(mapPrefab);
            mapInst.transform.position = Vector3.zero;
            mapInst.transform.rotation = Quaternion.identity;

            // 3. Portal Trigger
            if (map.portal != null && map.portal.position != null && map.portal.position.Length == 3)
            {
                var portalGo = new GameObject($"Portal_To_{map.portal.targetScene}");
                portalGo.transform.position = new Vector3(map.portal.position[0], map.portal.position[1] + 1.0f, map.portal.position[2]);
                var box = portalGo.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(3.2f, 3.0f, 3.2f);

                var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beacon.name = "PortalBeacon";
                UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
                beacon.transform.SetParent(portalGo.transform, false);
                beacon.transform.localScale = new Vector3(1.6f, 0.1f, 1.6f);
                beacon.transform.localPosition = new Vector3(0f, -0.85f, 0f);
                var beaconMat = CreateUrpMaterial($"Assets/Game/Maps/{map.mapId}/Materials/PortalBeacon.mat", null, 2, true, false);
                beaconMat.SetColor("_BaseColor", new Color(0.25f, 0.85f, 1f, 0.55f));
                beacon.GetComponent<MeshRenderer>().sharedMaterial = beaconMat;

                var trigger = portalGo.AddComponent<MapPortalTrigger>();
                trigger.Configure(map.portal.targetScene, beacon.transform);
            }

            // 4. Player Protagonist at exact UPK PlayerStart
            var playerGo = new GameObject("Player_Protagonist");
            playerGo.tag = "Player";
            Vector3 spawnPos = new Vector3(map.playerStart.x, map.playerStart.y + 0.05f, map.playerStart.z);
            playerGo.transform.position = spawnPos;
            playerGo.transform.rotation = Quaternion.Euler(0f, map.playerStart.yaw, 0f);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1.025f, 0f);
            cc.height = 2.05f;
            cc.radius = 0.42f;
            // UE3 Pawn defaults: MaxStepHeight = 35uu (0.35m), WalkableFloorZ = 0.7 (~45.6 deg)
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 46f;

            Animator playerAnim = null;
            if (maleProtagPrefab != null)
            {
                var modelInst = (GameObject)PrefabUtility.InstantiatePrefab(maleProtagPrefab, playerGo.transform);
                modelInst.transform.localPosition = Vector3.zero;
                // glTF-converted protagonist mesh faces -Z locally; rotate 180 deg so visual front matches Player_Protagonist +Z forward
                modelInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                // Normalize human height to ~2.05m matching original UE3 scale & stairs/doors/NPCs
                var smr = modelInst.GetComponentInChildren<SkinnedMeshRenderer>();
                float rawHeight = smr != null ? smr.bounds.size.y : 2.19f;
                float scaleFactor = (rawHeight > 0.2f) ? (2.05f / rawHeight) : 0.94f;
                modelInst.transform.localScale = Vector3.one * scaleFactor;

                // Ensure feet sit cleanly at local Y = 0
                if (smr != null)
                {
                    float minY = smr.bounds.min.y - playerGo.transform.position.y;
                    modelInst.transform.localPosition = new Vector3(0f, -minY, 0f);
                }
                playerAnim = modelInst.GetComponent<Animator>();
            }

            var playerCtrl = playerGo.AddComponent<PlayerMapController>();
            playerCtrl.SetSpawnPosition(spawnPos);

            // 5. Original UE3 HOMainPawnCameraActor Main Camera (4x MSAA + HDR + Native Resolution)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.78f, 0.96f);
            cam.allowMSAA = true;
            cam.allowHDR = true;
            var urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCamData.antialiasingQuality = AntialiasingQuality.High;
            camGo.AddComponent<AudioListener>();

            var gameCam = camGo.AddComponent<OriginalGameCamera>();
            gameCam.Target = playerGo.transform;
            gameCam.Config = new OriginalCameraConfig
            {
                horizontalFov = map.camera.horizontalFov,
                minOffset = ToVec3(map.camera.minOffset),
                maxOffset = ToVec3(map.camera.maxOffset),
                minPitch = map.camera.minPitch,
                maxPitch = map.camera.maxPitch,
                fixedYaw = map.camera.fixedYaw,
                defaultZoom = map.camera.defaultZoom,
                targetHeightOffset = 1.35f,
                followSmoothTime = 0.12f,
                zoomSmoothTime = 0.10f,
                clampToBounds = true,
                boundsMin = ToVec3(map.camera.boundsMin),
                boundsMax = ToVec3(map.camera.boundsMax),
            };
            gameCam.SnapToTarget();
            playerCtrl.SetReferences(gameCam, playerAnim);

            // 6. EventSystem (New Input System UI Input Module)
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 7. Phase 1 HUD & Mobile Virtual Joystick + 3D Profile Stage
            BuildPhase1HUD(map.displayName, gameCam, playerCtrl, maleProtagPrefab, profile3DEntries);

            string scenePath = $"Assets/Game/Scenes/{map.sceneName}.unity";
            EnsureFolderForAsset(scenePath);
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }

        private static void BuildPhase1HUD(
            string displayName,
            OriginalGameCamera gameCam,
            PlayerMapController playerCtrl,
            GameObject maleProtagPrefab,
            List<Profile3DCharacterManager.ModelPrefabEntry> profile3DEntries)
        {
            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null)
                uiFont = Font.CreateDynamicFontFromOSFont("Arial", 16);

            // Load all UI sprites from Assets/Game/UI/MainHUD
            // Ensure newly generated avatar_*.png sprites are imported as Sprite sub-assets
            foreach (string pngFile in Directory.GetFiles("Assets/Game/UI/MainHUD", "*.png"))
            {
                string normPath = pngFile.Replace('\\', '/');
                if (AssetDatabase.LoadAssetAtPath<Sprite>(normPath) == null)
                    AssetDatabase.ImportAsset(normPath, ImportAssetOptions.ForceUpdate);
            }

            var sKeys = new List<string>();
            var sVals = new List<Sprite>();
            var spriteMap = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            string[] uiGuids = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Game/UI/MainHUD" });
            foreach (string g in uiGuids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (sp == null) continue;
                string stem = Path.GetFileNameWithoutExtension(p);
                if (!spriteMap.ContainsKey(stem))
                {
                    spriteMap[stem] = sp;
                    sKeys.Add(stem);
                    sVals.Add(sp);
                }
            }

            Sprite GetSp(string name) => (!string.IsNullOrEmpty(name) && spriteMap.TryGetValue(name, out var s)) ? s : null;

            var canvasGo = new GameObject("Phase1_HUD_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.65f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var featureEntries = new List<MainGameHUDController.FeatureIconEntry>();

            // Helper to create an authentic original icon button with pressed (*touch) sprite, red dot, and optional caption label
            Button CreateOriginalIconBtn(
                string featureId,
                string titleEn,
                string titleVi,
                string category,
                string spriteStem,
                string touchStem,
                Transform parent,
                Vector2 anchor,
                Vector2 anchoredPos,
                Vector2 size,
                bool hasRedDot,
                bool showSubCaption = false)
            {
                var go = new GameObject($"Btn_{featureId}");
                go.transform.SetParent(parent, false);
                var rt = go.AddComponent<RectTransform>();
                rt.anchorMin = anchor;
                rt.anchorMax = anchor;
                rt.pivot = anchor;
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = size;

                var img = go.AddComponent<Image>();
                Sprite normSp = GetSp(spriteStem) ?? GetSp("icon_huodong");
                img.sprite = normSp;
                img.preserveAspect = true;

                var btn = go.AddComponent<Button>();
                btn.targetGraphic = img;
                Sprite touchSp = !string.IsNullOrEmpty(touchStem) ? GetSp(touchStem) : (GetSp(spriteStem + "touch") ?? GetSp(spriteStem + "light"));
                if (touchSp != null)
                {
                    btn.transition = Selectable.Transition.SpriteSwap;
                    btn.spriteState = new SpriteState
                    {
                        highlightedSprite = touchSp,
                        pressedSprite = touchSp,
                        selectedSprite = normSp,
                    };
                }

                GameObject dotGo = null;
                if (hasRedDot)
                {
                    dotGo = new GameObject("RedPoint");
                    dotGo.transform.SetParent(go.transform, false);
                    var drt = dotGo.AddComponent<RectTransform>();
                    drt.anchorMin = new Vector2(1f, 1f);
                    drt.anchorMax = new Vector2(1f, 1f);
                    drt.pivot = new Vector2(1f, 1f);
                    drt.anchoredPosition = new Vector2(-2f, -2f);
                    drt.sizeDelta = new Vector2(30f, 27f);
                    var dimg = dotGo.AddComponent<Image>();
                    dimg.sprite = GetSp("icon_redpoint");
                    dimg.raycastTarget = false;
                }

                if (showSubCaption && !string.IsNullOrEmpty(titleEn))
                {
                    var capTxt = CreateText("SubCaption", go.transform, uiFont, 14, TextAnchor.MiddleCenter, new Color(0.95f, 0.98f, 1f, 0.95f));
                    capTxt.fontStyle = FontStyle.Bold;
                    var crt = capTxt.rectTransform;
                    crt.anchorMin = new Vector2(0.5f, 0f);
                    crt.anchorMax = new Vector2(0.5f, 0f);
                    crt.pivot = new Vector2(0.5f, 1f);
                    crt.anchoredPosition = new Vector2(0f, 6f);
                    crt.sizeDelta = new Vector2(size.x + 28f, 34f);
                    capTxt.text = titleEn;
                    var sh = capTxt.gameObject.AddComponent<Shadow>();
                    sh.effectColor = new Color(0f, 0f, 0f, 0.92f);
                    sh.effectDistance = new Vector2(1.4f, -1.4f);
                }

                featureEntries.Add(new MainGameHUDController.FeatureIconEntry
                {
                    featureId = featureId,
                    titleEn = titleEn,
                    titleVi = titleVi,
                    category = category,
                    button = btn,
                    iconSprite = normSp,
                    redDot = dotGo,
                });
                return btn;
            }

            // =========================================================================
            // 1. TOP-LEFT PLAYER AVATAR, LEVEL 30, VIP 0 & 3 CURRENCY PILLS
            // =========================================================================
            var topLeftRoot = new GameObject("TopLeft_PlayerAndCurrencies").AddComponent<RectTransform>();
            topLeftRoot.SetParent(canvasGo.transform, false);
            topLeftRoot.anchorMin = new Vector2(0f, 1f);
            topLeftRoot.anchorMax = new Vector2(0f, 1f);
            topLeftRoot.pivot = new Vector2(0f, 1f);
            topLeftRoot.anchoredPosition = Vector2.zero;
            topLeftRoot.sizeDelta = new Vector2(1150f, 360f);

            // Player Avatar Circle (Authentic 125x114 kuang_touxiang_mask bezel + inner circular mask + built-in level recess)
            var avatarHolder = new GameObject("PlayerAvatarButton");
            avatarHolder.transform.SetParent(topLeftRoot, false);
            var avRt = avatarHolder.AddComponent<RectTransform>();
            avRt.anchorMin = new Vector2(0f, 1f);
            avRt.anchorMax = new Vector2(0f, 1f);
            avRt.pivot = new Vector2(0f, 1f);
            avRt.anchoredPosition = new Vector2(12f, -10f);
            avRt.sizeDelta = new Vector2(175f, 160f);

            var avBaseImg = avatarHolder.AddComponent<Image>();
            avBaseImg.color = new Color(0f, 0f, 0f, 0f);

            var avMaskGo = new GameObject("AvatarPortraitMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            avMaskGo.transform.SetParent(avatarHolder.transform, false);
            var avMaskRt = avMaskGo.GetComponent<RectTransform>();
            avMaskRt.anchorMin = new Vector2(0.13f, 0.14f);
            avMaskRt.anchorMax = new Vector2(0.85f, 0.87f);
            avMaskRt.offsetMin = Vector2.zero;
            avMaskRt.offsetMax = Vector2.zero;
            var avMaskImg = avMaskGo.GetComponent<Image>();
            avMaskImg.sprite = GetSp("kuang_touxiang");
            avMaskImg.raycastTarget = false;
            avMaskGo.GetComponent<Mask>().showMaskGraphic = false;

            var avPortraitGo = new GameObject("AvatarPortrait");
            avPortraitGo.transform.SetParent(avMaskGo.transform, false);
            var avPortRt = avPortraitGo.AddComponent<RectTransform>();
            StretchRect(avPortRt, 0f, 0f, 0f, 0f);
            var avPortImg = avPortraitGo.AddComponent<Image>();
            avPortImg.sprite = GetSp("avatar_player_ash") ?? GetSp("icon_zhujue");
            avPortImg.preserveAspect = false;
            avPortImg.raycastTarget = false;

            var avRingGo = new GameObject("AvatarRing");
            avRingGo.transform.SetParent(avatarHolder.transform, false);
            var avRingRt = avRingGo.AddComponent<RectTransform>();
            StretchRect(avRingRt, 0f, 0f, 0f, 0f);
            var avRingImg = avRingGo.AddComponent<Image>();
            avRingImg.sprite = GetSp("kuang_touxiang_mask") ?? GetSp("cube_2");
            avRingImg.preserveAspect = true;
            avRingImg.raycastTarget = false;

            // Red dot on Avatar
            var avDotGo = new GameObject("AvatarRedDot");
            avDotGo.transform.SetParent(avatarHolder.transform, false);
            var avDotRt = avDotGo.AddComponent<RectTransform>();
            avDotRt.anchorMin = new Vector2(1f, 1f);
            avDotRt.anchorMax = new Vector2(1f, 1f);
            avDotRt.pivot = new Vector2(1f, 1f);
            avDotRt.anchoredPosition = new Vector2(-10f, -2f);
            avDotRt.sizeDelta = new Vector2(32f, 28f);
            avDotGo.AddComponent<Image>().sprite = GetSp("icon_redpoint");

            // Level text centered inside kuang_touxiang_mask's built-in metallic level circle (no duplicate cube_2 ring!)
            var lvBadgeGo = new GameObject("LevelBadge");
            lvBadgeGo.transform.SetParent(avatarHolder.transform, false);
            var lvRt = lvBadgeGo.AddComponent<RectTransform>();
            lvRt.anchorMin = new Vector2(0.055f, 0.08f);
            lvRt.anchorMax = new Vector2(0.365f, 0.39f);
            lvRt.pivot = new Vector2(0.5f, 0.5f);
            lvRt.offsetMin = Vector2.zero;
            lvRt.offsetMax = Vector2.zero;
            var txtPlayerLevel = CreateText("TxtLevel", lvBadgeGo.transform, uiFont, 21, TextAnchor.MiddleCenter, Color.white);
            txtPlayerLevel.fontStyle = FontStyle.Bold;
            txtPlayerLevel.text = "30";
            StretchRect(txtPlayerLevel.rectTransform, 0f, 0f, 0f, 0f);

            var btnAvatar = avatarHolder.AddComponent<Button>();

            // VIP 0 Badge
            var vipGo = new GameObject("VipBadge");
            vipGo.transform.SetParent(topLeftRoot, false);
            var vipRt = vipGo.AddComponent<RectTransform>();
            vipRt.anchorMin = new Vector2(0f, 1f);
            vipRt.anchorMax = new Vector2(0f, 1f);
            vipRt.pivot = new Vector2(0f, 1f);
            vipRt.anchoredPosition = new Vector2(166f, -14f);
            vipRt.sizeDelta = new Vector2(165f, 46f);
            var vipBgImg = vipGo.AddComponent<Image>();
            vipBgImg.sprite = GetSp("kuang_vip");

            var vipWordGo = new GameObject("VipWord");
            vipWordGo.transform.SetParent(vipGo.transform, false);
            var vwRt = vipWordGo.AddComponent<RectTransform>();
            vwRt.anchorMin = new Vector2(0f, 0.5f);
            vwRt.anchorMax = new Vector2(0f, 0.5f);
            vwRt.pivot = new Vector2(0f, 0.5f);
            vwRt.anchoredPosition = new Vector2(22f, 0f);
            vwRt.sizeDelta = new Vector2(56f, 32f);
            var vwImg = vipWordGo.AddComponent<Image>();
            vwImg.sprite = GetSp("VIP");
            vwImg.preserveAspect = true;

            var txtVipLevel = CreateText("TxtVipNum", vipGo.transform, uiFont, 26, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.22f));
            txtVipLevel.fontStyle = FontStyle.Bold;
            txtVipLevel.text = "0";
            var vnumRt = txtVipLevel.rectTransform;
            vnumRt.anchorMin = new Vector2(0f, 0f);
            vnumRt.anchorMax = new Vector2(1f, 1f);
            vnumRt.offsetMin = new Vector2(84f, 2f);
            vnumRt.offsetMax = new Vector2(-10f, -2f);
            var btnVip = vipGo.AddComponent<Button>();

            // Helper for Top Currency Bar Pills (Diamond, Gold, Stamina)
            (Text valTxt, Button plusBtn) CreateCurrencyPill(string name, string iconStem, string initialText, float xPos, float width)
            {
                var pillGo = new GameObject(name);
                pillGo.transform.SetParent(topLeftRoot, false);
                var prt = pillGo.AddComponent<RectTransform>();
                prt.anchorMin = new Vector2(0f, 1f);
                prt.anchorMax = new Vector2(0f, 1f);
                prt.pivot = new Vector2(0f, 1f);
                prt.anchoredPosition = new Vector2(xPos, -12f);
                prt.sizeDelta = new Vector2(width, 50f);

                var pBg = pillGo.AddComponent<Image>();
                pBg.color = new Color(0.06f, 0.14f, 0.18f, 0.88f);
                var pOut = pillGo.AddComponent<Outline>();
                pOut.effectColor = new Color(0.22f, 0.88f, 0.76f, 0.85f);
                pOut.effectDistance = new Vector2(1.5f, -1.5f);

                var icGo = new GameObject("CurrencyIcon");
                icGo.transform.SetParent(pillGo.transform, false);
                var icRt = icGo.AddComponent<RectTransform>();
                icRt.anchorMin = new Vector2(0f, 0.5f);
                icRt.anchorMax = new Vector2(0f, 0.5f);
                icRt.pivot = new Vector2(0f, 0.5f);
                icRt.anchoredPosition = new Vector2(6f, 0f);
                icRt.sizeDelta = new Vector2(44f, 44f);
                var icImg = icGo.AddComponent<Image>();
                icImg.sprite = GetSp(iconStem);
                icImg.preserveAspect = true;

                var plusGo = new GameObject("PlusBtn");
                plusGo.transform.SetParent(pillGo.transform, false);
                var plRt = plusGo.AddComponent<RectTransform>();
                plRt.anchorMin = new Vector2(0f, 0.5f);
                plRt.anchorMax = new Vector2(0f, 0.5f);
                plRt.pivot = new Vector2(0f, 0.5f);
                plRt.anchoredPosition = new Vector2(48f, 0f);
                plRt.sizeDelta = new Vector2(22f, 22f);
                var plImg = plusGo.AddComponent<Image>();
                plImg.sprite = GetSp("plus");
                plImg.preserveAspect = true;

                var valLabel = CreateText("ValText", pillGo.transform, uiFont, 24, TextAnchor.MiddleLeft, Color.white);
                valLabel.fontStyle = FontStyle.Bold;
                valLabel.text = initialText;
                var vrt = valLabel.rectTransform;
                vrt.anchorMin = Vector2.zero;
                vrt.anchorMax = Vector2.one;
                vrt.offsetMin = new Vector2(74f, 2f);
                vrt.offsetMax = new Vector2(-10f, -2f);
                var sh = valLabel.gameObject.AddComponent<Shadow>();
                sh.effectColor = Color.black;

                var pBtn = pillGo.AddComponent<Button>();
                return (valLabel, pBtn);
            }

            var (txtDiamond, btnAddDia) = CreateCurrencyPill("Pill_Diamond", "icon_zuanshi", "10435", 358f, 210f);
            var (txtGold, btnAddGold) = CreateCurrencyPill("Pill_Gold", "icon_jinbi", "47420", 590f, 215f);
            var (txtStamina, btnAddSta) = CreateCurrencyPill("Pill_Stamina", "icon_xin", "<color=#38FF5A>189</color>/89", 826f, 225f);

            // Mount Circle Button below Player Avatar (Shiny Latias circular portrait)
            var mountHolder = new GameObject("MountAvatarButton");
            mountHolder.transform.SetParent(topLeftRoot, false);
            var mtRt = mountHolder.AddComponent<RectTransform>();
            mtRt.anchorMin = new Vector2(0f, 1f);
            mtRt.anchorMax = new Vector2(0f, 1f);
            mtRt.pivot = new Vector2(0f, 1f);
            mtRt.anchoredPosition = new Vector2(18f, -195f);
            mtRt.sizeDelta = new Vector2(142f, 142f);

            var mtBaseImg = mountHolder.AddComponent<Image>();
            mtBaseImg.sprite = GetSp("kuang_touxiang");

            var mtMaskGo = new GameObject("MountPortraitMask");
            mtMaskGo.transform.SetParent(mountHolder.transform, false);
            var mtMaskRt = mtMaskGo.AddComponent<RectTransform>();
            StretchRect(mtMaskRt, 12f, 12f, -12f, -12f);
            var mtMaskImg = mtMaskGo.AddComponent<Image>();
            mtMaskImg.sprite = GetSp("kuang_touxiang");
            mtMaskImg.raycastTarget = false;
            var mtMask = mtMaskGo.AddComponent<Mask>();
            mtMask.showMaskGraphic = false;

            var mtPortGo = new GameObject("MountPortrait");
            mtPortGo.transform.SetParent(mtMaskGo.transform, false);
            var mtPortRt = mtPortGo.AddComponent<RectTransform>();
            StretchRect(mtPortRt, 0f, 0f, 0f, 0f);
            var mtPortImg = mtPortGo.AddComponent<Image>();
            mtPortImg.sprite = GetSp("mount_avatar_HT_ZQ_ZuoQiShanYang") ?? GetSp("icon_jingling");
            mtPortImg.preserveAspect = false;
            mtPortImg.raycastTarget = false;

            var mtRingGo = new GameObject("MountRing");
            mtRingGo.transform.SetParent(mountHolder.transform, false);
            var mtRingRt = mtRingGo.AddComponent<RectTransform>();
            StretchRect(mtRingRt, 0f, 0f, 0f, 0f);
            var mtRingImg = mtRingGo.AddComponent<Image>();
            mtRingImg.sprite = GetSp("kuang_zuoqi") ?? GetSp("kuang_touxiang_mask") ?? GetSp("cube_2");
            mtRingImg.raycastTarget = false;

            var mtDotGo = new GameObject("MountRedDot");
            mtDotGo.transform.SetParent(mountHolder.transform, false);
            var mtDotRt = mtDotGo.AddComponent<RectTransform>();
            mtDotRt.anchorMin = new Vector2(1f, 1f);
            mtDotRt.anchorMax = new Vector2(1f, 1f);
            mtDotRt.pivot = new Vector2(1f, 1f);
            mtDotRt.anchoredPosition = new Vector2(-4f, -4f);
            mtDotRt.sizeDelta = new Vector2(32f, 28f);
            mtDotGo.AddComponent<Image>().sprite = GetSp("icon_redpoint");

            var btnMount = mountHolder.AddComponent<Button>();

            // =========================================================================
            // 2. THREE TOP-LEFT ACTIVITY / RECHARGE / EVENT ICON ROWS (21 ICONS)
            // =========================================================================
            var topRowsRoot = new GameObject("TopActivityIconRows").AddComponent<RectTransform>();
            topRowsRoot.SetParent(canvasGo.transform, false);
            topRowsRoot.anchorMin = new Vector2(0f, 1f);
            topRowsRoot.anchorMax = new Vector2(0f, 1f);
            topRowsRoot.pivot = new Vector2(0f, 1f);
            topRowsRoot.anchoredPosition = new Vector2(198f, -66f);
            topRowsRoot.sizeDelta = new Vector2(980f, 365f);

            const float cellStepX = 114f;
            const float rowStepY = 116f;
            Vector2 topIconSize = new Vector2(106f, 106f);

            // ROW 1 (7 icons): Ranking, Recharge, Event, Active Quest, Check-in, Auction, Growth Fund, M-Card
            (string id, string en, string vi, string sp, string touch, bool dot, bool cap)[] row1 =
            {
                ("Ranking",      "Ranking",      "Bảng Xếp Hạng",       "icon_paihang",         "icon_paihangtouch",        false, false),
                ("Recharge",     "Recharge",     "Nạp Thẻ",             "icon_chongzhi",        "icon_chongzhitouch",       false, false),
                ("Event",        "Event",        "Sự Kiện Lễ Hội",      "icon_fuli",            "icon_fulitouch",           true,  false),
                ("ActiveQuest",  "Active Quest", "Nhiệm Vụ Năng Động",  "icon_renwu",           "icon_renwulight",          true,  true),
                ("CheckIn",      "Check-in",     "Điểm Danh Hàng Ngày", "icon_qiandao",         "icon_qiandaotouch",        true,  false),
                ("Auction",      "Auction",      "Đấu Giá",             "icon_paimaihang",      "icon_paimaihangtouch",     false, false),
                ("GrowthFund",   "Growth Fund",  "Quỹ Trưởng Thành",    "icon_chengzhangjijin", "icon_chengzhangjijin_1",   true,  false),
                ("MCard",        "M-Card",       "Thẻ Tháng Phúc Lợi",  "icon_tanxianzhuan",    "icon_tanxianzhuantouch",   false, true),
            };
            for (int i = 0; i < row1.Length; i++)
            {
                var it = row1[i];
                CreateOriginalIconBtn(it.id, it.en, it.vi, "TopBar_Row1", it.sp, it.touch, topRowsRoot,
                    new Vector2(0f, 1f), new Vector2(i * cellStepX, 0f), topIconSize, it.dot, false);
            }

            // ROW 2 (7 icons): Claim Mew, VIP Welfare, Happy Wheel, Happy Exchange, Lucky Cup, Item Recycle, Golden Carp, Nature Reset
            (string id, string en, string vi, string sp, string touch, bool dot, bool cap)[] row2 =
            {
                ("ClaimMew",      "Claim Mew",      "Nhận Mew 7 Ngày",     "icon_qitiansong",     "icon_qitiansong_1",       true,  false),
                ("Welfare",       "VIP Welfare",    "Phúc Lợi VIP",        "icon_vipfuli",        "icon_vipfulitouch",       false, false),
                ("HappyWheel",    "Happy Wheel",    "Vòng Quay May Mắn",   "icon_zhuanzhuanle",   "icon_zhuanzhuanletouch",  false, false),
                ("HappyExchange", "Happy Exchange", "Đổi Quà Vui Vẻ",      "icon_duiduile",       "icon_duiduiletouch",      false, false),
                ("LuckyCup",      "Lucky Cup",      "Chén Thánh May Mắn",  "icon_fanfanle",       "icon_fanfanletouch",      false, false),
                ("ItemRecycle",   "Item Recycle",   "Tái Chế Vật Phẩm",    "icon_dalibao",        "icon_dalibaotouch",       true,  true),
                ("GoldenCarp",    "Golden Carp",    "Cá Chép Vàng",        "icon_zhaocaimao",     "icon_zhaocaimao",         false, true),
                ("NatureReset",   "Nature Reset",   "Đổi Tính Cách",       "icon_shouchong1",     "icon_shouchong2",         false, true),
            };
            for (int i = 0; i < row2.Length; i++)
            {
                var it = row2[i];
                CreateOriginalIconBtn(it.id, it.en, it.vi, "TopBar_Row2", it.sp, it.touch, topRowsRoot,
                    new Vector2(0f, 1f), new Vector2(i * cellStepX, -rowStepY), topIconSize, it.dot, false);
            }

            // ROW 3 (7 icons): Lucky Lot, Fox Land, Treasure Raid, Lily'Ai's Gift, Miracle Exchange, Time-limited Dropping, Pokemon War Token
            (string id, string en, string vi, string sp, string touch, bool dot, bool cap)[] row3 =
            {
                ("LuckyLot",            "Lucky Lot",             "Rút Quẻ Pokéball",     "icon_daoguanjineng",   "icon_daoguanjinengtouch",   true, true),
                ("FoxLand",             "Fox Land",              "Sòng Bài 777",         "icon_yaoyaole",        "icon_yaoyaoletouch",        false, true),
                ("TreasureRaid",        "Treasure Raid",         "Đảo Kho Báu Bí Cảnh",  "icon_yewaimaoxian",    "icon_mijinglight",          true, true),
                ("LilyAiGift",          "Lily'Ai's Gift",        "Quà Của Lillie",       "icon_xianshiqian",     "icon_xianshiqiantouch",     true, true),
                ("MiracleExchange",     "Miracle Exchange",      "Đổi Quà Kỳ Diệu",      "icon_shanguangduihuan","icon_shanguangduihuantouch",false, true),
                ("TimeLimitedDropping", "Time-limited dropping", "Rơi Đồ Giới Hạn",      "icon_songhaoli",       "icon_songhaoli_1",          false, true),
                ("PokemonWarToken",     "Pokemon War Token",     "Chiến Lệnh Pokémon",   "icon_songshenchong",   "icon_songshenchongtouch",   false, true),
            };
            for (int i = 0; i < row3.Length; i++)
            {
                var it = row3[i];
                CreateOriginalIconBtn(it.id, it.en, it.vi, "TopBar_Row3", it.sp, it.touch, topRowsRoot,
                    new Vector2(0f, 1f), new Vector2(i * cellStepX, -rowStepY * 2f), topIconSize, it.dot, false);
            }

            // =========================================================================
            // 3. TOP-RIGHT BATTLE & CAMPAIGN ENTRY ICONS (Champions League, Trial, Adventure)
            // =========================================================================
            var topRightRoot = new GameObject("TopRight_BattleModes").AddComponent<RectTransform>();
            topRightRoot.SetParent(canvasGo.transform, false);
            topRightRoot.anchorMin = new Vector2(1f, 1f);
            topRightRoot.anchorMax = new Vector2(1f, 1f);
            topRightRoot.pivot = new Vector2(1f, 1f);
            topRightRoot.anchoredPosition = new Vector2(-14f, -10f);
            topRightRoot.sizeDelta = new Vector2(420f, 145f);

            Vector2 trSize = new Vector2(128f, 128f);
            CreateOriginalIconBtn("ChampionsLeague", "Champions League", "Giải Đấu Quán Quân", "TopRight",
                "icon_guanjunlianmeng", "icon_guanjunlianmengtouch", topRightRoot,
                new Vector2(1f, 1f), new Vector2(-272f, 0f), trSize, false, false);

            CreateOriginalIconBtn("Trial", "Trial", "Thí Luyện & Boss", "TopRight",
                "icon_huodong", "icon_huodongtouch", topRightRoot,
                new Vector2(1f, 1f), new Vector2(-136f, 0f), trSize, true, false);

            CreateOriginalIconBtn("Adventure", "Adventure", "Mạo Hiểm & Bản Đồ", "TopRight",
                "font_maoxian", "font_maoxiantouch", topRightRoot,
                new Vector2(1f, 1f), new Vector2(0f, 0f), trSize, false, false);

            // =========================================================================
            // 4. LEFT SIDEBAR (Capsule, Backpack, Store) + VIRTUAL JOYSTICK + CHAT
            // =========================================================================
            var leftSideRoot = new GameObject("LeftSidebar_Icons").AddComponent<RectTransform>();
            leftSideRoot.SetParent(canvasGo.transform, false);
            leftSideRoot.anchorMin = new Vector2(0f, 1f);
            leftSideRoot.anchorMax = new Vector2(0f, 1f);
            leftSideRoot.pivot = new Vector2(0f, 1f);
            leftSideRoot.anchoredPosition = new Vector2(16f, -365f);
            leftSideRoot.sizeDelta = new Vector2(140f, 420f);

            Vector2 leftIconSz = new Vector2(122f, 122f);
            CreateOriginalIconBtn("Capsule", "Capsule", "Máy Gacha Trứng", "LeftSidebar",
                "icon_huode", "icon_huodetouch", leftSideRoot,
                new Vector2(0f, 1f), new Vector2(0f, 0f), leftIconSz, true, false);

            CreateOriginalIconBtn("Backpack", "Backpack", "Túi Đồ Vật Phẩm", "LeftSidebar",
                "icon_bag", "icon_bagtouch", leftSideRoot,
                new Vector2(0f, 1f), new Vector2(0f, -132f), leftIconSz, false, false);

            CreateOriginalIconBtn("Store", "Store", "Cửa Hàng Vật Phẩm", "LeftSidebar",
                "icon_shop", "icon_shoptouch", leftSideRoot,
                new Vector2(0f, 1f), new Vector2(0f, -264f), leftIconSz, false, false);

            // Golden Crescent Virtual Joystick (above Chat button, matching reference screenshot)
            var joyBgGo = CreatePanel("VirtualJoystick", canvasGo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 130f), new Vector2(138f, 138f), new Color(1f, 0.72f, 0.14f, 0.28f));
            var joyBgRect = joyBgGo.GetComponent<RectTransform>();
            joyBgRect.pivot = Vector2.zero;
            var joyBgImg = joyBgGo.GetComponent<Image>();
            joyBgImg.sprite = GetSp("cube_2");

            var joyKnobGo = CreatePanel("Knob", joyBgGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f), new Color(1f, 0.78f, 0.18f, 0.92f));
            var joyKnobRect = joyKnobGo.GetComponent<RectTransform>();
            joyKnobRect.pivot = new Vector2(0.5f, 0.5f);
            var joyKnobImg = joyKnobGo.GetComponent<Image>();
            joyKnobImg.sprite = GetSp("ring01") ?? GetSp("cube_2");
            joyKnobImg.raycastTarget = false;

            var joyComp = joyBgGo.AddComponent<VirtualJoystickUI>();
            joyComp.Configure(joyBgRect, joyKnobRect, playerCtrl);

            // Bottom-Left Chat Button
            CreateOriginalIconBtn("Chat", "Chat", "Kênh Trò Chuyện", "BottomLeft",
                "icon_talk", "icon_talklight", canvasGo.transform,
                new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(105f, 105f), false, false);

            // =========================================================================
            // 5. RIGHT-MIDDLE QUEST TRACKER PANEL ([Main] Searching files, [Sub] Elite.Chap 3-8, [Sub] Elite Volcano 1)
            // =========================================================================
            var questToggleGo = new GameObject("BtnQuestCollapse");
            questToggleGo.transform.SetParent(canvasGo.transform, false);
            var qtRt = questToggleGo.AddComponent<RectTransform>();
            qtRt.anchorMin = new Vector2(1f, 1f);
            qtRt.anchorMax = new Vector2(1f, 1f);
            qtRt.pivot = new Vector2(1f, 1f);
            qtRt.anchoredPosition = new Vector2(-10f, -184f);
            qtRt.sizeDelta = new Vector2(48f, 48f);
            var qtImg = questToggleGo.AddComponent<Image>();
            qtImg.sprite = GetSp("button_right");
            var btnQuestToggle = questToggleGo.AddComponent<Button>();

            var questPanelGo = CreatePanel("QuestTrackerPanel", canvasGo.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -242f), new Vector2(335f, 345f), new Color(0.04f, 0.09f, 0.16f, 0.78f));
            var questPanelRt = questPanelGo.GetComponent<RectTransform>();
            var qpOutline = questPanelGo.AddComponent<Outline>();
            qpOutline.effectColor = new Color(0.24f, 0.78f, 0.96f, 0.85f);

            // Top blue header bar on Quest Tracker
            var qHdrGo = CreatePanel("QuestHeaderBar", questPanelGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 26f), new Color(0.18f, 0.52f, 0.88f, 0.95f));
            qHdrGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);

            (string fId, string badgeSp, string line1, string line2)[] questCards =
            {
                ("QuestMain", "detail_zhuxian", "<color=#FFD94D>Searching files</color>", "<color=#58FF88>Pass  Chap 6-6</color>       <color=#D0E6FF>(In Progress)</color>"),
                ("QuestSub1", "detail_zhi",     "<color=#FFD94D>Elite.Chap 3-8</color>",  "<color=#58FF88>Pass  Elite.Chap 3-8</color> <color=#D0E6FF>(In Progress)</color>"),
                ("QuestSub2", "detail_zhi",     "<color=#FFD94D>Elite Volcano 1</color>", "<color=#58FF88>Pass  Elite.Chap 4-1</color> <color=#D0E6FF>(In Progress)</color>"),
            };

            for (int q = 0; q < questCards.Length; q++)
            {
                var qc = questCards[q];
                var qCardGo = CreatePanel($"QuestItem_{q}", questPanelGo.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -34f - q * 102f), new Vector2(319f, 94f), new Color(0.07f, 0.14f, 0.22f, 0.92f));
                qCardGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                var qOut = qCardGo.AddComponent<Outline>();
                qOut.effectColor = new Color(0.22f, 0.72f, 0.90f, 0.75f);

                var badgeGo = new GameObject("Badge");
                badgeGo.transform.SetParent(qCardGo.transform, false);
                var bRt = badgeGo.AddComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0f, 1f);
                bRt.anchorMax = new Vector2(0f, 1f);
                bRt.pivot = new Vector2(0f, 1f);
                bRt.anchoredPosition = new Vector2(10f, -12f);
                bRt.sizeDelta = new Vector2(34f, 34f);
                var bImg = badgeGo.AddComponent<Image>();
                bImg.sprite = GetSp(qc.badgeSp);
                bImg.preserveAspect = true;

                var l1 = CreateText("Title", qCardGo.transform, uiFont, 18, TextAnchor.MiddleLeft, Color.white);
                l1.fontStyle = FontStyle.Bold;
                l1.text = qc.line1;
                var l1Rt = l1.rectTransform;
                l1Rt.anchorMin = new Vector2(0f, 0.5f);
                l1Rt.anchorMax = new Vector2(1f, 1f);
                l1Rt.offsetMin = new Vector2(52f, 0f);
                l1Rt.offsetMax = new Vector2(-8f, -6f);

                var l2 = CreateText("Goal", qCardGo.transform, uiFont, 16, TextAnchor.MiddleLeft, Color.white);
                l2.text = qc.line2;
                var l2Rt = l2.rectTransform;
                l2Rt.anchorMin = new Vector2(0f, 0f);
                l2Rt.anchorMax = new Vector2(1f, 0.5f);
                l2Rt.offsetMin = new Vector2(12f, 6f);
                l2Rt.offsetMax = new Vector2(-8f, 0f);

                var qBtn = qCardGo.AddComponent<Button>();
                featureEntries.Add(new MainGameHUDController.FeatureIconEntry
                {
                    featureId = qc.fId,
                    titleEn = "Active Quest",
                    titleVi = "Nhiệm Vụ Chính Tuyến & Tinh Anh",
                    category = "QuestTracker",
                    button = qBtn,
                    iconSprite = GetSp("icon_renwu"),
                });
            }

            // =========================================================================
            // 6. BOTTOM-RIGHT CLUSTER & BOTTOM BAR (Cross Server, Cultivation, Team, Mailbox, Illustration, Shard, Monster, +)
            // =========================================================================
            var bottomRightRoot = new GameObject("BottomRight_SystemTray").AddComponent<RectTransform>();
            bottomRightRoot.SetParent(canvasGo.transform, false);
            bottomRightRoot.anchorMin = new Vector2(1f, 0f);
            bottomRightRoot.anchorMax = new Vector2(1f, 0f);
            bottomRightRoot.pivot = new Vector2(1f, 0f);
            bottomRightRoot.anchoredPosition = Vector2.zero;
            bottomRightRoot.sizeDelta = new Vector2(760f, 430f);

            // Vertical column above "+"
            CreateOriginalIconBtn("CrossServer", "Cross Server Feature", "Chiến Trường Liên Server", "BottomRight_Col",
                "kuafuwanfa", "kuafuwanfatouch", bottomRightRoot,
                new Vector2(1f, 0f), new Vector2(-14f, 290f), new Vector2(124f, 124f), true, false);

            CreateOriginalIconBtn("Cultivation", "Cultivation Feature", "Tính Năng Dưỡng Thành", "BottomRight_Col",
                "icon_yangchengwanfa", "icon_yangchengwanfatouch", bottomRightRoot,
                new Vector2(1f, 0f), new Vector2(-135f, 152f), new Vector2(120f, 120f), true, false);

            CreateOriginalIconBtn("Team", "Team", "Đội Hình Xuất Chiến", "BottomRight_Col",
                "icon_duiwu", "icon_duiwutouch", bottomRightRoot,
                new Vector2(1f, 0f), new Vector2(-12f, 152f), new Vector2(122f, 122f), false, false);

            // Bottom Horizontal Tray (Mailbox, Illustration, Inherit, Flash, Shard, Monster)
            var bottomHorizontalIcons = new GameObject("BottomHorizontalIcons").AddComponent<RectTransform>();
            bottomHorizontalIcons.SetParent(bottomRightRoot, false);
            bottomHorizontalIcons.anchorMin = new Vector2(1f, 0f);
            bottomHorizontalIcons.anchorMax = new Vector2(1f, 0f);
            bottomHorizontalIcons.pivot = new Vector2(1f, 0f);
            bottomHorizontalIcons.anchoredPosition = new Vector2(-138f, 10f);
            bottomHorizontalIcons.sizeDelta = new Vector2(740f, 124f);

            Vector2 botSz = new Vector2(114f, 114f);
            CreateOriginalIconBtn("Mailbox", "Mailbox", "Hộp Thư Hệ Thống", "BottomBar",
                "icon_xinxi", "icon_xinxitouch", bottomHorizontalIcons,
                new Vector2(1f, 0f), new Vector2(-590f, 0f), botSz, true, false);

            CreateOriginalIconBtn("Illustration", "Illustration", "Đồ Giám Pokédex", "BottomBar",
                "icon_tujian", "icon_tujiantouch", bottomHorizontalIcons,
                new Vector2(1f, 0f), new Vector2(-472f, 0f), botSz, false, false);

            CreateOriginalIconBtn("Inherit", "Inherit", "Kế Thừa Pokémon", "BottomBar",
                "icon_chuancheng", "icon_chuanchengtouch", bottomHorizontalIcons,
                new Vector2(1f, 0f), new Vector2(-354f, 0f), botSz, false, false);

            CreateOriginalIconBtn("Flash", "Flash", "Đổi Pokémon Shiny", "BottomBar",
                "icon_shanguangduihuan", "icon_shanguangduihuantouch", bottomHorizontalIcons,
                new Vector2(1f, 0f), new Vector2(-236f, 0f), botSz, false, false);

            CreateOriginalIconBtn("Shard", "Shard", "Mảnh Ghép & Sticker", "BottomBar",
                "icon_suipian", "icon_suipiantouch", bottomHorizontalIcons,
                new Vector2(1f, 0f), new Vector2(-118f, 0f), botSz, false, false);

            CreateOriginalIconBtn("Monster", "Monster", "Kho Pokémon & Tiến Hóa", "BottomBar",
                "icon_chongwu", "icon_chongwutouch", bottomHorizontalIcons,
                new Vector2(1f, 0f), new Vector2(0f, 0f), botSz, false, false);

            // Bottom-Right "+" Menu Button (icon_caidan / icon_caidanlight)
            var plusMenuGo = new GameObject("BtnBottomPlusMenu");
            plusMenuGo.transform.SetParent(bottomRightRoot, false);
            var pmRt = plusMenuGo.AddComponent<RectTransform>();
            pmRt.anchorMin = new Vector2(1f, 0f);
            pmRt.anchorMax = new Vector2(1f, 0f);
            pmRt.pivot = new Vector2(1f, 0f);
            pmRt.anchoredPosition = new Vector2(-12f, 10f);
            pmRt.sizeDelta = new Vector2(124f, 124f);
            var pmImg = plusMenuGo.AddComponent<Image>();
            pmImg.sprite = GetSp("icon_caidan");
            var btnBottomPlus = plusMenuGo.AddComponent<Button>();
            if (GetSp("icon_caidanlight") != null)
            {
                btnBottomPlus.transition = Selectable.Transition.SpriteSwap;
                btnBottomPlus.spriteState = new SpriteState
                {
                    highlightedSprite = GetSp("icon_caidanlight"),
                    pressedSprite = GetSp("icon_caidanlight"),
                };
            }

            // Expandable Extra Sub-Menu Drawer (opened by clicking "+", containing the remaining system icons!)
            var extraDrawerGo = CreatePanel("ExtraSystemMenuDrawer", canvasGo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-150f, 145f), new Vector2(650f, 250f), new Color(0.05f, 0.11f, 0.19f, 0.95f));
            var extraDrawerRt = extraDrawerGo.GetComponent<RectTransform>();
            extraDrawerRt.pivot = new Vector2(1f, 0f);
            var edOut = extraDrawerGo.AddComponent<Outline>();
            edOut.effectColor = new Color(0.28f, 0.85f, 0.98f, 0.9f);

            (string id, string en, string vi, string sp, string touch)[] drawerIcons =
            {
                ("Guild",         "Guild",         "Công Hội / Bang Hội",    "icon_shetuan",       "icon_shetuanlight"),
                ("Friends",       "Friends",       "Danh Sách Bạn Bè",       "icon_haoyou",        "icon_haoyoulight"),
                ("Title",         "Title",         "Danh Hiệu Nhân Vật",     "icon_chenghao",      "icon_chenghao"),
                ("Achievement",   "Achievement",   "Thành Tựu",              "icon_chengjiu",      "icon_chengjiulight"),
                ("Talent",        "Talent",        "Cây Thiên Phú",          "icon_tianfu",        "icon_tianfutouch"),
                ("Accessory",     "Accessory",     "Phụ Kiện & Trang Sức",   "icon_shipin",        "icon_shipintouch"),
                ("Medal",         "Medal",         "Huy Chương Đạo Quán",    "icon_huizhang",      "icon_huizhangtouch"),
                ("Evolution",     "Evolution",     "Tiến Hóa & Dung Hợp",    "icon_chongwujinhua", "icon_chongwuronghe"),
                ("Enhance",       "Enhance",       "Mạnh Hóa Chiến Lực",     "icon_bianqiang",     "icon_bianqiangtouch"),
                ("PlayerProfile", "Map & Camera",  "Chuyển Map & Camera",    "icon_mijing",        "icon_mijinglight"),
            };

            for (int d = 0; d < drawerIcons.Length; d++)
            {
                int col = d % 5;
                int row = d / 5;
                var di = drawerIcons[d];
                CreateOriginalIconBtn(di.id, di.en, di.vi, "ExtraDrawer", di.sp, di.touch, extraDrawerRt,
                    new Vector2(0f, 1f), new Vector2(16f + col * 124f, -14f - row * 116f), new Vector2(106f, 106f), false, false);
            }

            // =========================================================================
            // 7. FULL-SCREEN INTERACTIVE FEATURE MODAL WINDOW (WITH CLOSE BUTTON & TABS)
            // =========================================================================
            var modalOverlayGo = CreatePanel("FeatureModalOverlay", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.05f, 0.10f, 0.78f));
            StretchRect(modalOverlayGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            var backdropBtn = modalOverlayGo.AddComponent<Button>();

            var windowGo = CreatePanel("FeatureModalWindow", modalOverlayGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1420f, 860f), new Color(0.07f, 0.12f, 0.20f, 0.98f));
            var winRt = windowGo.GetComponent<RectTransform>();
            winRt.pivot = new Vector2(0.5f, 0.5f);
            var winOut = windowGo.AddComponent<Outline>();
            winOut.effectColor = new Color(0.26f, 0.82f, 0.96f, 0.95f);
            winOut.effectDistance = new Vector2(2.5f, -2.5f);

            // Header Bar
            var headerGo = CreatePanel("ModalHeader", windowGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 94f), new Color(0.10f, 0.22f, 0.38f, 0.98f));
            headerGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);

            var hdrIconGo = new GameObject("HeaderIcon");
            hdrIconGo.transform.SetParent(headerGo.transform, false);
            var hiRt = hdrIconGo.AddComponent<RectTransform>();
            hiRt.anchorMin = new Vector2(0f, 0.5f);
            hiRt.anchorMax = new Vector2(0f, 0.5f);
            hiRt.pivot = new Vector2(0f, 0.5f);
            hiRt.anchoredPosition = new Vector2(18f, 0f);
            hiRt.sizeDelta = new Vector2(76f, 76f);
            var hdrIconImg = hdrIconGo.AddComponent<Image>();
            hdrIconImg.preserveAspect = true;

            var modalTitleTxt = CreateText("ModalTitle", headerGo.transform, uiFont, 28, TextAnchor.LowerLeft, Color.white);
            modalTitleTxt.fontStyle = FontStyle.Bold;
            var mtTitleRt = modalTitleTxt.rectTransform;
            mtTitleRt.anchorMin = new Vector2(0f, 0.45f);
            mtTitleRt.anchorMax = new Vector2(1f, 1f);
            mtTitleRt.offsetMin = new Vector2(108f, 2f);
            mtTitleRt.offsetMax = new Vector2(-120f, -8f);

            var modalSubTxt = CreateText("ModalSubtitle", headerGo.transform, uiFont, 16, TextAnchor.UpperLeft, new Color(0.75f, 0.90f, 1f));
            var msRt = modalSubTxt.rectTransform;
            msRt.anchorMin = new Vector2(0f, 0f);
            msRt.anchorMax = new Vector2(1f, 0.45f);
            msRt.offsetMin = new Vector2(108f, 6f);
            msRt.offsetMax = new Vector2(-120f, -2f);

            // Close Button ("X" top-right)
            var closeBtnGo = CreatePanel("BtnCloseModal", headerGo.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(64f, 64f), new Color(0.85f, 0.22f, 0.26f, 0.96f));
            closeBtnGo.GetComponent<RectTransform>().pivot = new Vector2(1f, 0.5f);
            var closeOut = closeBtnGo.AddComponent<Outline>();
            closeOut.effectColor = new Color(1f, 0.78f, 0.78f, 0.9f);
            var modalCloseBtn = closeBtnGo.AddComponent<Button>();
            var closeTxt = CreateText("X", closeBtnGo.transform, uiFont, 32, TextAnchor.MiddleCenter, Color.white);
            closeTxt.fontStyle = FontStyle.Bold;
            closeTxt.text = "✕";
            StretchRect(closeTxt.rectTransform, 0f, 0f, 0f, 0f);

            // Tab Bar
            var tabBarGo = new GameObject("ModalTabBar");
            tabBarGo.transform.SetParent(windowGo.transform, false);
            var tabBarRt = tabBarGo.AddComponent<RectTransform>();
            tabBarRt.anchorMin = new Vector2(0f, 1f);
            tabBarRt.anchorMax = new Vector2(1f, 1f);
            tabBarRt.pivot = new Vector2(0.5f, 1f);
            tabBarRt.anchoredPosition = new Vector2(0f, -104f);
            tabBarRt.sizeDelta = new Vector2(-60f, 54f);

            // Content Area
            var contentGo = CreatePanel("ModalContentArea", windowGo.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.09f, 0.15f, 0.95f));
            var contentRt = contentGo.GetComponent<RectTransform>();
            StretchRect(contentRt, 28f, 70f, -28f, -168f);

            // Bottom Toast / Status Bar inside Modal
            var footerGo = CreatePanel("ModalFooter", windowGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 56f), new Color(0.08f, 0.16f, 0.28f, 0.96f));
            footerGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            var toastTxt = CreateText("ModalToastText", footerGo.transform, uiFont, 20, TextAnchor.MiddleCenter, new Color(0.45f, 1f, 0.62f));
            toastTxt.fontStyle = FontStyle.Bold;
            toastTxt.text = "Ready.";
            StretchRect(toastTxt.rectTransform, 20f, 4f, -20f, -4f);

            // Attach MainGameHUDController
            var hudCtrl = canvasGo.AddComponent<MainGameHUDController>();
            hudCtrl.SetReferences(
                displayName,
                gameCam,
                playerCtrl,
                txtPlayerLevel,
                txtVipLevel,
                txtDiamond,
                txtGold,
                txtStamina,
                btnAvatar,
                btnVip,
                btnAddDia,
                btnAddGold,
                btnAddSta,
                btnMount,
                topRowsRoot,
                questPanelRt,
                btnQuestToggle,
                bottomHorizontalIcons,
                btnBottomPlus,
                extraDrawerRt,
                modalOverlayGo,
                hdrIconImg,
                modalTitleTxt,
                modalSubTxt,
                toastTxt,
                tabBarRt,
                contentRt,
                modalCloseBtn,
                backdropBtn,
                featureEntries,
                sKeys,
                sVals,
                maleProtagPrefab,
                profile3DEntries);

            extraDrawerGo.SetActive(false);
            modalOverlayGo.SetActive(false);
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMax.x, anchorMax.y);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static Text CreateText(string name, Transform parent, Font font, int fontSize, TextAnchor alignment, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = color;
            txt.supportRichText = true;
            return txt;
        }

        private static Button CreateButton(string name, Transform parent, Font font, string label, Vector2 pos, Vector2 size, Color bgColor)
        {
            var go = CreatePanel(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, bgColor);
            var btn = go.AddComponent<Button>();
            var txt = CreateText("Label", go.transform, font, 18, TextAnchor.MiddleCenter, Color.white);
            StretchRect(txt.rectTransform, 4f, 2f, -4f, -2f);
            txt.text = label;
            return btn;
        }

        private static void StretchRect(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        #endregion

        #region Utilities & DTOs

        private static Vector3 ToVec3(float[] a)
        {
            if (a == null || a.Length < 3) return Vector3.zero;
            return new Vector3(a[0], a[1], a[2]);
        }

        private static string ReadUtf8String(BinaryReader br)
        {
            ushort len = br.ReadUInt16();
            if (len == 0) return string.Empty;
            return Encoding.UTF8.GetString(br.ReadBytes(len));
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }

        private static void EnsureFolderForAsset(string assetPath)
        {
            string dir = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(dir)) return;
            string[] parts = dir.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

#pragma warning disable CS0649
        [Serializable]
        private class ManifestDto
        {
            public int version;
            public MapMetaDto[] maps;
            public ProtagonistDto[] protagonists;
        }

        [Serializable]
        private class MapMetaDto
        {
            public string mapId;
            public string displayName;
            public string sceneName;
            public int cityId;
            public PlayerStartDto playerStart;
            public CameraMetaDto camera;
            public PortalMetaDto portal;
            public StoryNpcDto[] storyNpcs;
            public AnimatedBuildingDto[] animatedBuildings;
            public BlockingVolumeDto[] blockingVolumes;
        }

        [Serializable]
        private class AnimatedBuildingDto
        {
            public string meshName;
            public string pcharPath;
            public float[] position;
            public float yaw;
            public float[] scale;
        }

        [Serializable]
        private class BlockingVolumeDto
        {
            public string name;
            public float[] verts;
            public int[] tris;
        }

        [Serializable]
        private class PlayerStartDto
        {
            public float x;
            public float y;
            public float z;
            public float yaw;
        }

        [Serializable]
        private class CameraMetaDto
        {
            public float horizontalFov;
            public float[] minOffset;
            public float[] maxOffset;
            public float minPitch;
            public float maxPitch;
            public float fixedYaw;
            public float defaultZoom;
            public float[] boundsMin;
            public float[] boundsMax;
        }

        [Serializable]
        private class PortalMetaDto
        {
            public float[] position;
            public string targetScene;
        }

        [Serializable]
        private class StoryNpcDto
        {
            public int npcId;
            public string meshName;
            public string displayName;
            public float[] position;
            public float yaw;
            public float scale;
        }

        [Serializable]
        private class ProtagonistDto
        {
            public string meshName;
            public string pcharPath;
            public string textureName;
        }

        [Serializable]
        private class ProfileModelsManifestDto
        {
            public ProfileModelDto[] models;
        }

        [Serializable]
        private class ProfileModelDto
        {
            public string meshName;
            public string category;
            public string pcharPath;
            public string textureName;
        }
#pragma warning restore CS0649

        #endregion
    }
}
