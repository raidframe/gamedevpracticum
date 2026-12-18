using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ComputerRepairKiosk
{
    public sealed class ShiftCompletionScreen : MonoBehaviour
    {
        [SerializeField] private CustomerDialogue customerDialogue;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteraction interaction;
        [SerializeField] private GameObject panel;
        [SerializeField] private UiSounds sounds;
        [SerializeField, Tooltip("Use {0} in the text for the completed job count.")]
        private TMP_Text completedJobs;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private string mainMenuScenePath = MenuSceneNavigation.MainMenuPath;

        private string completedJobsFormat;
        private bool loadingScene;

        private void Awake()
        {
            completedJobsFormat = completedJobs.text;
            panel.SetActive(false);
        }

        public void Show()
        {
            if (!customerDialogue.IsShiftCompleted || panel.activeSelf) return;

            completedJobs.SetText(completedJobsFormat, customerDialogue.CompletedJobCount);
            player.enabled = false;
            interaction.enabled = false;
            FirstPersonController.SetCursorCaptured(false);
            panel.SetActive(true);
            if (sounds != null) sounds.Open();
            restartButton.Select();
        }

        public void Restart() => LoadScene(gameObject.scene.path);

        public void ReturnToMainMenu() => LoadScene(mainMenuScenePath);

        private void LoadScene(string scenePath)
        {
            if (loadingScene || !panel.activeSelf || !customerDialogue.IsShiftCompleted) return;
            loadingScene = MenuSceneNavigation.TryLoad(scenePath, this);
            if (!loadingScene) return;

            restartButton.interactable = false;
            mainMenuButton.interactable = false;
        }
    }
}
