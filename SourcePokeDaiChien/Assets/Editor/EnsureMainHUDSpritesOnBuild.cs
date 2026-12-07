using System;
using System.Collections.Generic;
using System.IO;
using PokeMaster.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PokeMaster.Editor
{
    /// <summary>
    /// Ensures every Sprite in Assets/Game/UI/MainHUD (Fashion, Mount, Doll, HUD avatars)
    /// and every 3D character/mount/doll Prefab is baked into MainGameHUDController inside
    /// all build scenes right before Unity builds an APK or player.
    /// </summary>
    public class EnsureMainHUDSpritesOnBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            RefreshAllBuildScenes();
        }

        [MenuItem("PokeMaster/Refresh Build Scene Sprites & Models")]
        public static void RefreshAllBuildScenes()
        {
            EnsureSpritesImported("Assets/Game/UI/MainHUD");
            EnsureSpritesImported("Assets/Resources/Pokedex");
            EnsureSpritesImported("Assets/Resources/Pokedex/UI");

            CollectMainHUDSprites(out var sKeys, out var sVals);

            var p3dEntries = CollectProfile3DEntries();

            var scenePaths = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s != null && s.enabled && !string.IsNullOrEmpty(s.path) && File.Exists(s.path))
                    scenePaths.Add(s.path);
            }

            if (scenePaths.Count == 0)
            {
                foreach (string fallback in new[] { "Assets/Game/Scenes/CenterCity.unity", "Assets/Game/Scenes/ResearchLab.unity" })
                {
                    if (File.Exists(fallback))
                        scenePaths.Add(fallback);
                }
            }

            string prevActivePath = SceneManager.GetActiveScene().path;
            int updatedControllers = 0;

            foreach (string scenePath in scenePaths)
            {
                Scene loadedScene = SceneManager.GetSceneByPath(scenePath);
                bool wasAlreadyOpen = loadedScene.isLoaded;
                if (!wasAlreadyOpen)
                {
                    loadedScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                }

                bool sceneChanged = false;
                foreach (var root in loadedScene.GetRootGameObjects())
                {
                    var controllers = root.GetComponentsInChildren<MainGameHUDController>(true);
                    foreach (var ctrl in controllers)
                    {
                        ApplyToController(ctrl, sKeys, sVals, p3dEntries);
                        ctrl.SyncEditorHUDState();
                        EditorUtility.SetDirty(ctrl);
                        sceneChanged = true;
                        updatedControllers++;
                    }
                }

                if (sceneChanged)
                {
                    EditorSceneManager.MarkSceneDirty(loadedScene);
                    EditorSceneManager.SaveScene(loadedScene);
                }

                if (!wasAlreadyOpen && loadedScene.isLoaded && scenePath != prevActivePath)
                {
                    EditorSceneManager.CloseScene(loadedScene, true);
                }
            }

            Debug.Log($"[EnsureMainHUDSpritesOnBuild] Baked {sKeys.Count} MainHUD sprites and {p3dEntries.Count} 3D prefabs into {updatedControllers} MainGameHUDController(s) across {scenePaths.Count} scene(s).");
        }

        public static bool EnsureControllerHasAllMainHUDSprites(MainGameHUDController ctrl)
        {
            if (ctrl == null) return false;
            var so = new SerializedObject(ctrl);
            var propKeys = so.FindProperty("spriteKeys");
            if (propKeys != null)
            {
                for (int i = 0; i < propKeys.arraySize; i++)
                {
                    if (string.Equals(propKeys.GetArrayElementAtIndex(i).stringValue, "pdx_frame_orange", StringComparison.OrdinalIgnoreCase))
                        return false;
                }
            }
            EnsureSpritesImported("Assets/Game/UI/MainHUD");
            EnsureSpritesImported("Assets/Resources/Pokedex/UI");
            CollectMainHUDSprites(out var sKeys, out var sVals);
            if (sKeys.Count == 0) return false;
            ApplyToController(ctrl, sKeys, sVals, new List<Profile3DCharacterManager.ModelPrefabEntry>());
            EditorUtility.SetDirty(ctrl);
            return true;
        }

        private static void CollectMainHUDSprites(out List<string> sKeys, out List<Sprite> sVals)
        {
            sKeys = new List<string>();
            sVals = new List<Sprite>();
            var seenSprites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Game/UI/MainHUD" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp == null) continue;
                string stem = Path.GetFileNameWithoutExtension(path);
                if (seenSprites.Add(stem))
                {
                    sKeys.Add(stem);
                    sVals.Add(sp);
                }
            }
        }

        private static void EnsureSpritesImported(string folder)
        {
            if (!Directory.Exists(folder)) return;
            foreach (string pngFile in Directory.GetFiles(folder, "*.png"))
            {
                string normPath = pngFile.Replace('\\', '/');
                if (AssetDatabase.LoadAssetAtPath<Sprite>(normPath) == null)
                {
                    var importer = AssetImporter.GetAtPath(normPath) as TextureImporter;
                    if (importer != null && importer.textureType != TextureImporterType.Sprite)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.SaveAndReimport();
                    }
                    else
                    {
                        AssetDatabase.ImportAsset(normPath, ImportAssetOptions.ForceUpdate);
                    }
                }
            }
        }

        private static List<Profile3DCharacterManager.ModelPrefabEntry> CollectProfile3DEntries()
        {
            var result = new List<Profile3DCharacterManager.ModelPrefabEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] dirs =
            {
                "Assets/Game/Characters/ProfileModels",
                "Assets/Game/Characters/NPCs",
                "Assets/Game/Characters/Protagonist"
            };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string prefabFile in Directory.GetFiles(dir, "*.prefab"))
                {
                    string normPath = prefabFile.Replace('\\', '/');
                    string modelId = Path.GetFileNameWithoutExtension(normPath);
                    if (!seen.Add(modelId)) continue;
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(normPath);
                    if (go == null) continue;
                    string cat = modelId.StartsWith("HT_ZQ_", StringComparison.OrdinalIgnoreCase) ? "Mount"
                               : modelId.StartsWith("HT_WO_", StringComparison.OrdinalIgnoreCase) ? "Doll"
                               : "Costume";
                    result.Add(new Profile3DCharacterManager.ModelPrefabEntry
                    {
                        modelId = modelId,
                        category = cat,
                        prefab = go
                    });
                }
            }
            return result;
        }

        private static void ApplyToController(
            MainGameHUDController ctrl,
            List<string> sKeys,
            List<Sprite> sVals,
            List<Profile3DCharacterManager.ModelPrefabEntry> p3dEntries)
        {
            var so = new SerializedObject(ctrl);

            var propKeys = so.FindProperty("spriteKeys");
            var propVals = so.FindProperty("spriteValues");
            if (propKeys != null && propVals != null)
            {
                propKeys.arraySize = sKeys.Count;
                propVals.arraySize = sVals.Count;
                for (int i = 0; i < sKeys.Count; i++)
                {
                    propKeys.GetArrayElementAtIndex(i).stringValue = sKeys[i];
                    propVals.GetArrayElementAtIndex(i).objectReferenceValue = sVals[i];
                }
            }

            var propModels = so.FindProperty("profile3DModels");
            if (propModels != null && p3dEntries.Count > 0)
            {
                propModels.arraySize = p3dEntries.Count;
                for (int i = 0; i < p3dEntries.Count; i++)
                {
                    var elem = propModels.GetArrayElementAtIndex(i);
                    elem.FindPropertyRelative("modelId").stringValue = p3dEntries[i].modelId;
                    elem.FindPropertyRelative("category").stringValue = p3dEntries[i].category;
                    elem.FindPropertyRelative("prefab").objectReferenceValue = p3dEntries[i].prefab;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
