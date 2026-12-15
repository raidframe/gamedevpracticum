using UnityEngine;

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
            if (!loadingGameplay) loadingGameplay = MenuSceneNavigation.TryLoad(gameplayScenePath, this);
        }

        public void Quit()
        {
            if (!loadingGameplay) Application.Quit();
        }
    }
}
