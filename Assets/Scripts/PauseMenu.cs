using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ComputerRepairKiosk
{
    // Let dialogue, diagnostics, and inspection handle Escape when they are open.
    [DefaultExecutionOrder(-20)]
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private UiSounds sounds;
        [SerializeField] private Button resumeButton;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteraction interaction;
        [SerializeField] private PhysicsGrabber grabber;
        [SerializeField] private CustomerDialogue customerDialogue;
        [SerializeField] private string mainMenuScenePath = MenuSceneNavigation.MainMenuPath;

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

            if (paused)
            {
                Close(true);
                if (sounds != null) sounds.Close();
            }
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
            AudioListener.pause = true;
            player.enabled = false;
            interaction.enabled = false;
            FirstPersonController.SetCursorCaptured(false);
            panel.SetActive(true);
            if (sounds != null) sounds.Open();
            resumeButton.Select();
        }

        public void Resume()
        {
            if (!paused || loadingScene || customerDialogue.IsShiftCompleted) return;
            Close(true);
            if (sounds != null) sounds.Click();
        }

        public void CloseForShiftCompletion()
        {
            if (paused && !loadingScene) Close(false);
        }

        public void Restart() => LoadScene(gameObject.scene.path);

        public void ReturnToMainMenu() => LoadScene(mainMenuScenePath);

        private void LoadScene(string scenePath)
        {
            if (!paused || loadingScene || customerDialogue.IsShiftCompleted) return;
            loadingScene = MenuSceneNavigation.TryLoad(scenePath, this);
        }

        private void Close(bool restorePlayer)
        {
            paused = false;
            Time.timeScale = previousTimeScale;
            AudioListener.pause = false;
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
