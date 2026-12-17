using UnityEngine;
using UnityEngine.SceneManagement;

namespace ComputerRepairKiosk
{
    internal static class MenuSceneNavigation
    {
        internal const string MainMenuPath = "Assets/Scenes/MainMenu.unity";

        internal static bool TryLoad(string scenePath, Object context)
        {
            int sceneIndex = SceneUtility.GetBuildIndexByScenePath(scenePath);
            if (sceneIndex < 0)
            {
                Debug.LogError($"Enable '{scenePath}' in the build scene list before loading it.", context);
                return false;
            }

            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
            return true;
        }
    }
}
