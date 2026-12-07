using PokeMaster.CameraSystem;
using PokeMaster.Player;
using PokeMaster.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PokeMaster.Editor
{
    /// <summary>
    /// Automatically keeps Scene View (Edit Mode) and Game View (Play Mode) 100% synchronized:
    /// - Exiting Play Mode -> updates Scene View with active 3D Mount/Pet (e.g. Groudon), Rider pose,
    ///   HUD MountPortrait icon, closed Modal/ExtraDrawer state, Player position/rotation, and Camera framing.
    /// - Entering Play Mode -> adopts any Scene View edits made to Main Camera angle/offset or Player position
    ///   so Game View starts from the exact state shown in Scene View.
    /// </summary>
    [InitializeOnLoad]
    public static class SceneGameViewSynchronizer
    {
        static SceneGameViewSynchronizer()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;

            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SyncActiveSceneToGameState(syncPlayerTransformFromPrefs: false);
                }
            };
        }

        [MenuItem("PokeMaster/Sync Scene View With Game State")]
        public static void SyncActiveSceneMenu()
        {
            SyncActiveSceneToGameState(syncPlayerTransformFromPrefs: true);
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            SyncSceneToGameState(scene, syncPlayerTransformFromPrefs: true);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                CaptureSceneEditsBeforePlay();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                PlayerMapController.ReloadPersistedStateFromPrefs();
                SyncActiveSceneToGameState(syncPlayerTransformFromPrefs: true);
            }
        }

        private static void CaptureSceneEditsBeforePlay()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isLoaded)
                return;

            bool dirty = false;
            foreach (var root in active.GetRootGameObjects())
            {
                var player = root.GetComponentInChildren<PlayerMapController>(true);
                if (player != null)
                {
                    PlayerMapController.SyncPrefsToScenePlayerTransform(active.name, player.transform);
                }

                var cam = root.GetComponentInChildren<OriginalGameCamera>(true);
                if (cam != null && cam.AdoptSceneTransformIfCustomized())
                {
                    EditorUtility.SetDirty(cam);
                    dirty = true;
                }
            }

            if (dirty)
            {
                EditorSceneManager.MarkSceneDirty(active);
            }
        }

        public static void SyncActiveSceneToGameState(bool syncPlayerTransformFromPrefs)
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isLoaded)
                return;
            SyncSceneToGameState(active, syncPlayerTransformFromPrefs);
        }

        public static void SyncSceneToGameState(Scene scene, bool syncPlayerTransformFromPrefs)
        {
            if (!scene.IsValid() || !scene.isLoaded || Application.isPlaying)
                return;

            PlayerMapController.ReloadPersistedStateFromPrefs();

            PlayerMapController player = null;
            OriginalGameCamera gameCam = null;
            MainGameHUDController hud = null;

            foreach (var root in scene.GetRootGameObjects())
            {
                if (player == null) player = root.GetComponentInChildren<PlayerMapController>(true);
                if (gameCam == null) gameCam = root.GetComponentInChildren<OriginalGameCamera>(true);
                if (hud == null) hud = root.GetComponentInChildren<MainGameHUDController>(true);
            }

            if (player == null && hud == null)
                return;

            bool changed = false;

            // 1. Sync Player position/rotation after exiting Play Mode or opening scene
            if (syncPlayerTransformFromPrefs && player != null)
            {
                if (PlayerMapController.TryGetSavedTransformForScene(scene.name, out Vector3 savedPos, out float savedYaw))
                {
                    if (Vector3.Distance(player.transform.position, savedPos) > 0.02f ||
                        Mathf.Abs(Mathf.DeltaAngle(player.transform.eulerAngles.y, savedYaw)) > 0.25f)
                    {
                        player.transform.position = savedPos;
                        player.transform.rotation = Quaternion.Euler(0f, savedYaw, 0f);
                        EditorUtility.SetDirty(player.transform);
                        changed = true;
                    }
                }
            }

            // 2. Sync 3D Mount / Pet on Player_Protagonist in Scene View
            if (player != null)
            {
                GameObject mountPrefab = null;
                GameObject riderPrefab = null;
                if (PlayerMapController.HasPersistedMount)
                {
                    var pm = PlayerMapController.CurrentPersistedMount;
                    mountPrefab = LoadCharacterPrefab(pm.mountModelId);
                    riderPrefab = LoadCharacterPrefab("HT_ZJ_ZhuJueNan_Profile") ?? LoadCharacterPrefab("HT_ZJ_ZhuJueNan");
                }

                if (player.ApplyEditorSceneSync(mountPrefab, riderPrefab))
                {
                    EditorUtility.SetDirty(player.gameObject);
                    changed = true;
                }
            }

            // 3. Sync HUD (MountPortrait icon, hide ModalOverlay & ExtraSystemMenuDrawer, ensure Pokédex sprites)
            if (hud != null)
            {
                if (EnsureMainHUDSpritesOnBuild.EnsureControllerHasAllMainHUDSprites(hud))
                    changed = true;
                if (hud.SyncEditorHUDState())
                {
                    EditorUtility.SetDirty(hud.gameObject);
                    changed = true;
                }
            }

            // 4. Sync Main Camera framing when player position was updated from Play Mode
            if (syncPlayerTransformFromPrefs && gameCam != null && player != null)
            {
                Vector3 prevCamPos = gameCam.transform.position;
                Quaternion prevCamRot = gameCam.transform.rotation;
                gameCam.SnapToTarget();
                if (Vector3.Distance(prevCamPos, gameCam.transform.position) > 0.02f ||
                    Quaternion.Angle(prevCamRot, gameCam.transform.rotation) > 0.1f)
                {
                    EditorUtility.SetDirty(gameCam.transform);
                    changed = true;
                }
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                SceneView.RepaintAll();
            }
        }

        private static GameObject LoadCharacterPrefab(string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return null;
            string[] paths =
            {
                $"Assets/Game/Characters/ProfileModels/{modelId}.prefab",
                $"Assets/Game/Characters/NPCs/{modelId}.prefab",
                $"Assets/Game/Characters/Protagonist/{modelId}.prefab"
            };
            foreach (string p in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) return go;
            }
            return null;
        }
    }
}
