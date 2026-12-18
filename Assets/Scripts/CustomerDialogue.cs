using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace ComputerRepairKiosk
{
    [DefaultExecutionOrder(-10)]
    public sealed class CustomerDialogue : MonoBehaviour
    {
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteraction interaction;
        [SerializeField] private RepairScenario repairStation;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform displayPoint;
        [SerializeField] private SpriteRenderer portrait;
        [SerializeField] private AudioSource voice;
        private float nextMumbleTime;
        [SerializeField, FormerlySerializedAs("returningCustomerTarget"), Tooltip("Talk trigger for the service window.")]
        private Collider customerTarget;
        [SerializeField, Min(0f)] private float cameraTurnSeconds = .45f;

        [Header("Shared dialogue UI")]
        [SerializeField] private RectTransform bubble;
        [SerializeField] private TMP_Text speaker;
        [SerializeField] private TMP_Text dialogue;
        [SerializeField] private TMP_Text continueHint;

        [Header("Customer Queue")]
        [SerializeField, Tooltip("Customers appear in list order. Empty slots are skipped and assets can be reused.")]
        private CustomerDialogueData[] customerQueue = Array.Empty<CustomerDialogueData>();

        [Header("Play Mode test")]
        [Tooltip("Fallback for Start Test Dialogue when no queue entry is selected.")]
        [SerializeField] private CustomerDialogueData testCustomer;
        [SerializeField] private Key testKey = Key.F8;

        [Header("Dialogue Events")]
        [Tooltip("Invoked when the introductory dialogue finishes.")]
        [SerializeField] private UnityEvent<CustomerDialogueData> onDialogueCompleted = new();
        [SerializeField] private UnityEvent<CustomerDialogueData> onCompletionDialogueFinished = new();

        [Header("Shift Events")]
        [SerializeField, Tooltip("Invoked once after the final customer job is cleaned up.")]
        private UnityEvent onShiftCompleted = new();

        private CustomerDialogueData[] queuedCustomers = Array.Empty<CustomerDialogueData>();
        private int queueIndex = -1;
        private bool queuedIntroFinished;
        private CustomerDialogueData speakingCustomer;
        private CustomerDialogueData returningCustomer;
        private bool playingCompletion;
        private int lineIndex;
        private int startedFrame;
        private float turnElapsed;
        private Quaternion turnStart;
        private Quaternion turnTarget;
        private RectTransform canvasRect;
        private float preferredBubbleWidth;
        private CursorLockMode dialogueCursorLock;
        private bool dialogueCursorVisible;

        /// <summary>The zero-based position among valid entries, or -1 when no entry is selected.</summary>
        public int CurrentQueueIndex => queueIndex < TotalCustomers ? queueIndex : -1;
        public int TotalCustomers => queuedCustomers.Length;
        public CustomerDialogueData CurrentCustomer => CurrentQueueIndex >= 0 ? queuedCustomers[CurrentQueueIndex] : null;
        public int CompletedJobCount { get; private set; }
        public bool IsShiftCompleted { get; private set; }
        public UnityEvent ShiftCompleted => onShiftCompleted;

        private CustomerDialogueData WaitingCustomer => queuedIntroFinished ? null : CurrentCustomer;
        private bool CanStartConversation => isActiveAndEnabled && !IsShiftCompleted && speakingCustomer == null &&
            player.isActiveAndEnabled && interaction.CanStartDialogue;
        private int CurrentLineCount => playingCompletion ? speakingCustomer.CompletionLineCount : speakingCustomer.LineCount;

        private void Awake()
        {
            canvasRect = bubble != null ? bubble.parent as RectTransform : null;
            if (player == null || interaction == null || viewCamera == null || displayPoint == null ||
                portrait == null || canvasRect == null || speaker == null || dialogue == null || continueHint == null)
            {
                Debug.LogError("Assign the player, customer display, and shared bubble references.", this);
                enabled = false;
                return;
            }

            preferredBubbleWidth = bubble.rect.width;
            portrait.enabled = false;
            bubble.gameObject.SetActive(false);
            UpdateCustomerTarget();
        }

        private void Start()
        {
            queuedCustomers = Array.FindAll(customerQueue ?? Array.Empty<CustomerDialogueData>(), HasIntroduction);
            AdvanceToNextCustomer();
        }

        private void OnEnable() => RefreshWindow();

        [ContextMenu("Advance To Next Customer")]
        public void AdvanceToNextCustomer()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || IsShiftCompleted || TotalCustomers == 0 || queueIndex >= TotalCustomers ||
                speakingCustomer != null || returningCustomer != null ||
                (repairStation != null && !repairStation.CanBeginCustomerRepair)) return;

            queueIndex++;
            queuedIntroFinished = false;
            RefreshWindow();
        }

        // Job-completed listener. Wire this after CleanupCompletedJob.
        public void AdvanceAfterCompletedJob(CustomerDialogueData customer)
        {
            if (!isActiveAndEnabled || IsShiftCompleted || customer == null || customer != CurrentCustomer || !queuedIntroFinished ||
                repairStation == null || !repairStation.IsJobCompleted || !repairStation.CanBeginCustomerRepair) return;

            repairStation.ResetRepairBench();
            if (repairStation.IsJobCompleted) return;

            CompletedJobCount++;
            AdvanceToNextCustomer();
            if (queueIndex < TotalCustomers) return;

            IsShiftCompleted = true;
            onShiftCompleted.Invoke();
        }

        [ContextMenu("Start Test Dialogue")]
        private void StartTestDialogue()
        {
            if (Application.isPlaying) StartDialogue(CurrentCustomer ?? testCustomer);
        }

        public void StartDialogue(CustomerDialogueData customer)
        {
            if (!CanStartConversation || returningCustomer != null || !CanStartIntroduction(customer) ||
                (CurrentCustomer != null && customer != WaitingCustomer)) return;

            BeginDialogue(customer, false);
        }

        private static bool HasIntroduction(CustomerDialogueData customer) =>
            customer != null && customer.Portrait != null && customer.LineCount > 0;

        private bool CanStartIntroduction(CustomerDialogueData customer) => HasIntroduction(customer) &&
            (repairStation == null || string.IsNullOrWhiteSpace(customer.RepairScenarioId) || repairStation.CanBeginCustomerRepair);

        internal bool CanTalkAt(Collider target) => target != null && target == customerTarget && CanStartConversation &&
            (returningCustomer != null ? returningCustomer.CompletionLineCount > 0 : CanStartIntroduction(WaitingCustomer));

        internal void TalkToCustomer()
        {
            if (!CanTalkAt(customerTarget)) return;
            if (returningCustomer != null) BeginDialogue(returningCustomer, true);
            else StartDialogue(WaitingCustomer);
        }

        private void BeginDialogue(CustomerDialogueData customer, bool completion)
        {
            dialogueCursorLock = Cursor.lockState;
            dialogueCursorVisible = Cursor.visible;
            interaction.SetDialogueOpen(true);
            speakingCustomer = customer;
            playingCompletion = completion;
            lineIndex = 0;
            startedFrame = Time.frameCount;
            UpdateCustomerTarget();

            PlacePortrait(customer);

            Vector3 aimPoint = displayPoint.TransformPoint(customer.PortraitOffset + Vector3.up * (customer.PortraitHeight * .8f));
            turnStart = viewCamera.transform.rotation;
            turnTarget = Quaternion.LookRotation(aimPoint - viewCamera.transform.position, Vector3.up);
            turnElapsed = 0f;
            if (cameraTurnSeconds <= 0f) player.SetViewRotation(turnTarget);

            speaker.text = customer.CharacterName;
            speaker.gameObject.SetActive(!string.IsNullOrWhiteSpace(speaker.text));
            bubble.gameObject.SetActive(true);
            ShowLine();
            PositionBubble();
        }

        public void ShowReturningCustomer(CustomerDialogueData customer)
        {
            if (!isActiveAndEnabled || IsShiftCompleted || speakingCustomer != null || returningCustomer != null || WaitingCustomer != null ||
                customer == null || customer.Portrait == null) return;

            returningCustomer = customer;
            RefreshWindow();
        }

        internal void ClearReturningCustomer(CustomerDialogueData customer)
        {
            if (customer == null || returningCustomer != customer) return;

            returningCustomer = null;
            if (playingCompletion) EndDialogue(false);
            else RefreshWindow();
        }

        private void RefreshWindow()
        {
            var customer = returningCustomer != null ? returningCustomer : WaitingCustomer;
            if (isActiveAndEnabled && customer != null)
            {
                SetPortraitSprite(customer, customer.Portrait);
                PlacePortrait(customer);
            }
            else if (portrait != null) portrait.enabled = false;

            UpdateCustomerTarget();
        }

        private void UpdateCustomerTarget()
        {
            if (customerTarget != null)
                customerTarget.enabled = isActiveAndEnabled && speakingCustomer == null &&
                    (returningCustomer != null ? returningCustomer.CompletionLineCount > 0 : WaitingCustomer != null);
        }

        private void PlacePortrait(CustomerDialogueData customer)
        {
            Vector3 position = displayPoint.TransformPoint(customer.PortraitOffset);
            Vector3 awayFromPlayer = Vector3.ProjectOnPlane(position - viewCamera.transform.position, Vector3.up);
            // The sprite's front is local -Z. Limit the turn so it stays behind the window frame.
            float yaw = Vector3.SignedAngle(-displayPoint.forward, awayFromPlayer, Vector3.up);
            Quaternion facing = Quaternion.AngleAxis(Mathf.Clamp(yaw, -45f, 45f), Vector3.up)
                * displayPoint.rotation * Quaternion.Euler(0f, 180f, 0f);
            portrait.transform.SetPositionAndRotation(position, facing * Quaternion.Euler(customer.PortraitRotation));
            portrait.enabled = true;
        }

        private void LateUpdate()
        {
            Keyboard keyboard = Keyboard.current;
            if (speakingCustomer == null)
            {
                if (Application.isFocused && keyboard != null && testKey != Key.None && keyboard[testKey].wasPressedThisFrame)
                    StartTestDialogue();
                return;
            }

            if (!player.isActiveAndEnabled || !interaction.isActiveAndEnabled ||
                (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                EndDialogue(false);
                return;
            }

            if (turnElapsed < cameraTurnSeconds)
            {
                turnElapsed += Time.unscaledDeltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, turnElapsed / cameraTurnSeconds);
                player.SetViewRotation(Quaternion.Slerp(turnStart, turnTarget, progress));
            }

            bool advance = (keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            if (advance && Time.frameCount != startedFrame)
            {
                lineIndex++;
                if (lineIndex == CurrentLineCount)
                {
                    EndDialogue(true);
                    return;
                }
                ShowLine();
            }

            PositionBubble();
        }

        private void PlayLineVoice()
        {
            if (voice == null || speakingCustomer == null) return;
            voice.Stop();
            if (lineIndex > 0 && Time.unscaledTime < nextMumbleTime) return;
            voice.clip = speakingCustomer.PickMumble(voice.clip);
            if (voice.clip == null) return;
            voice.volume = speakingCustomer.VoiceVolume * .75f;
            voice.Play();
            nextMumbleTime = Time.unscaledTime + voice.clip.length + .45f;
        }

        private void ShowLine()
        {
            PlayLineVoice();
            var line = playingCompletion ? speakingCustomer.GetCompletionLine(lineIndex) : speakingCustomer.GetLine(lineIndex);
            SetPortraitSprite(speakingCustomer, line.Expression != null ? line.Expression : speakingCustomer.Portrait);
            dialogue.text = line.Text;
            continueHint.text = lineIndex + 1 < CurrentLineCount ? "E / Click   Next" : "E / Click   Finish";
            LayoutRebuilder.ForceRebuildLayoutImmediate(bubble);
        }

        private void SetPortraitSprite(CustomerDialogueData customer, Sprite sprite)
        {
            portrait.sprite = sprite;
            portrait.transform.localScale = Vector3.one * (customer.PortraitHeight / sprite.bounds.size.y);
        }

        private void PositionBubble()
        {
            const float margin = 12f;
            Rect canvas = canvasRect.rect;
            float width = Mathf.Max(1f, Mathf.Min(preferredBubbleWidth, canvas.width - 2f * margin));
            if (!Mathf.Approximately(width, bubble.rect.width))
            {
                bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                LayoutRebuilder.ForceRebuildLayoutImmediate(bubble);
            }

            Vector3 screenPoint = viewCamera.WorldToScreenPoint(displayPoint.TransformPoint(speakingCustomer.BubbleOffset));
            // Keep the text visible while the camera turns toward an off-screen customer.
            Vector2 position = new(canvas.center.x, canvas.yMax);
            if (screenPoint.z > viewCamera.nearClipPlane)
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out position);
            float inset = width * .5f + margin;
            position.x = Mathf.Clamp(position.x, canvas.xMin + inset, canvas.xMax - inset);
            position.y = Mathf.Clamp(position.y, canvas.yMin + margin, Mathf.Max(canvas.yMin + margin, canvas.yMax - bubble.rect.height - margin));
            bubble.anchoredPosition = position - canvas.center;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) EndDialogue(false);
        }

        private void OnDisable()
        {
            if (speakingCustomer != null) EndDialogue(false);
            else RefreshWindow();
        }

        private void EndDialogue(bool completed)
        {
            if (speakingCustomer == null) return;
            if (voice != null) voice.Stop();

            CustomerDialogueData customer = speakingCustomer;
            bool wasCompletion = playingCompletion;
            speakingCustomer = null;
            playingCompletion = false;
            if (completed)
            {
                if (wasCompletion) returningCustomer = null;
                else if (customer == CurrentCustomer) queuedIntroFinished = true;
            }

            if (bubble != null) bubble.gameObject.SetActive(false);
            RefreshWindow();
            if (interaction != null) interaction.SetDialogueOpen(false);
            if (Application.isFocused && player != null && player.isActiveAndEnabled &&
                interaction != null && interaction.isActiveAndEnabled)
            {
                Cursor.lockState = dialogueCursorLock;
                Cursor.visible = dialogueCursorVisible;
            }
            if (!completed) return;
            if (wasCompletion) onCompletionDialogueFinished.Invoke(customer);
            else onDialogueCompleted.Invoke(customer);
        }
    }
}
