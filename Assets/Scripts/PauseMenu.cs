using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ComputerRepairKiosk
{
    // Let dialogue, diagnostics, and inspection handle Escape when they are open.
    [DefaultExecutionOrder(-20)]
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteraction interaction;
        [SerializeField] private PhysicsGrabber grabber;
        [SerializeField] private CustomerDialogue customerDialogue;
        [SerializeField] private string mainMenuScenePath = "Assets/Scenes/MainMenu.unity";

        private bool paused;
        private bool loadingScene;
        private float previousTimeScale;
        private bool playerWasEnabled;
        private bool interactionWasEnabled;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;

        private void Awake() => panel.SetActive(false);

        private void Update()
        {
            if (loadingScene || customerDialogue.IsShiftCompleted || Keyboard.current?.escapeKey.wasPressedThisFrame != true)
                return;

            if (paused) Resume();
            else if (!interaction.DialogueOpen && !interaction.DiagnosticsOpen && !grabber.IsInspecting) Open();
        }

        private void Open()
        {
            paused = true;
            previousTimeScale = Time.timeScale;
            playerWasEnabled = player.enabled;
            interactionWasEnabled = interaction.enabled;
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;

            Time.timeScale = 0f;
            player.enabled = false;
            interaction.enabled = false;
            FirstPersonController.SetCursorCaptured(false);
            panel.SetActive(true);
            resumeButton.Select();
        }

        public void Resume()
        {
            if (paused && !loadingScene && !customerDialogue.IsShiftCompleted) Close(true);
        }

        public void CloseForShiftCompletion()
        {
            if (paused && !loadingScene) Close(false);
        }

        public void Restart() => LoadScene(gameObject.scene.buildIndex);

        public void ReturnToMainMenu() => LoadScene(SceneUtility.GetBuildIndexByScenePath(mainMenuScenePath));

        private void LoadScene(int sceneIndex)
        {
            if (!paused || loadingScene || customerDialogue.IsShiftCompleted) return;
            if (sceneIndex < 0)
            {
                Debug.LogError("Enable the destination scene in the build scene list before using the pause menu.", this);
                return;
            }

            loadingScene = true;
            Time.timeScale = 1f;
            SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
        }

        private void Close(bool restorePlayer)
        {
            paused = false;
            Time.timeScale = previousTimeScale;
            if (panel != null) panel.SetActive(false);
            if (!restorePlayer) return;

            if (player != null) player.enabled = playerWasEnabled;
            if (interaction != null) interaction.enabled = interactionWasEnabled;
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
        }

        private void OnDisable()
        {
            if (paused && !loadingScene) Close(customerDialogue == null || !customerDialogue.IsShiftCompleted);
        }
    }
}
