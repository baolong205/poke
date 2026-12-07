using UnityEngine;
using UnityEngine.SceneManagement;

namespace PokeMaster.Map
{
    /// <summary>
    /// Centralized scene switcher for Phase 1 city maps (ResearchLab / CenterCity).
    /// </summary>
    public static class MapSceneLoader
    {
        public static void LoadMap(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return;

            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                PokeMaster.Player.PlayerMapController.MarkMapTransition();
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            }
            else
            {
                Debug.LogWarning($"[MapSceneLoader] Scene '{sceneName}' is not in Build Settings.");
            }
        }
    }
}
