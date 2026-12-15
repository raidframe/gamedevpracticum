using UnityEngine;
using UnityEngine.SceneManagement;

namespace ComputerRepairKiosk
{
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField, Tooltip("Project path of the gameplay scene in the build scene list.")]
        private string gameplayScenePath = "Assets/Scenes/RepairPrototype.unity";

        private bool loadingGameplay;

        private void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Play()
        {
            if (loadingGameplay) return;

            int sceneIndex = SceneUtility.GetBuildIndexByScenePath(gameplayScenePath);
            if (sceneIndex < 0)
            {
                Debug.LogError($"Enable '{gameplayScenePath}' in the build scene list to start the game.", this);
                return;
            }

            loadingGameplay = true;
            SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
        }

        public void Quit() => Application.Quit();
    }
}
