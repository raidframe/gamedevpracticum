using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ComputerRepairKiosk
{
    public sealed class ShiftCompletionScreen : MonoBehaviour
    {
        [SerializeField] private CustomerDialogue customerDialogue;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteraction interaction;
        [SerializeField] private GameObject panel;
        [SerializeField, Tooltip("Use {0} in the text for the completed job count.")]
        private TMP_Text completedJobs;
        [SerializeField] private Button restartButton;

        private string completedJobsFormat;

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
            restartButton.Select();
        }

        public void Restart()
        {
            if (!panel.activeSelf || !restartButton.interactable) return;

            int sceneIndex = gameObject.scene.buildIndex;
            if (sceneIndex < 0)
            {
                Debug.LogError("Add this scene to the build scene list to enable Restart.", this);
                return;
            }

            restartButton.interactable = false;
            SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
        }
    }
}
