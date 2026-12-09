using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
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
        [SerializeField, Tooltip("Trigger covering the service window opening.")]
        private Collider returningCustomerTarget;
        [SerializeField, Min(0f)] private float cameraTurnSeconds = .45f;

        [Header("Shared dialogue UI")]
        [SerializeField] private RectTransform bubble;
        [SerializeField] private TMP_Text speaker;
        [SerializeField] private TMP_Text dialogue;
        [SerializeField] private TMP_Text continueHint;

        [Header("Play Mode test")]
        [Tooltip("After a job finishes, assign another customer asset and use Start Test Dialogue to test the next job.")]
        [SerializeField] private CustomerDialogueData testCustomer;
        [SerializeField] private Key testKey = Key.F8;

        [Header("Dialogue Events")]
        [Tooltip("Invoked when the introductory dialogue finishes.")]
        [SerializeField] private UnityEvent<CustomerDialogueData> onDialogueCompleted = new();
        [SerializeField] private UnityEvent<CustomerDialogueData> onCompletionDialogueFinished = new();

        private CustomerDialogueData currentCustomer;
        private CustomerDialogueData returningCustomer;
        private bool playingCompletion;
        private int lineIndex;
        private int startedFrame;
        private float turnElapsed;
        private Quaternion turnStart;
        private Quaternion turnTarget;
        private RectTransform canvasRect;
        private float preferredBubbleWidth;

        private bool CanStartConversation => isActiveAndEnabled && currentCustomer == null &&
            player.isActiveAndEnabled && interaction.CanStartDialogue;
        private bool CanStartCompletion => returningCustomer != null && returningCustomer.CompletionLineCount > 0 &&
            CanStartConversation;
        private int CurrentLineCount => playingCompletion ? currentCustomer.CompletionLineCount : currentCustomer.LineCount;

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
            UpdateReturningCustomerTarget();
        }

        [ContextMenu("Start Test Dialogue")]
        private void StartTestDialogue()
        {
            if (Application.isPlaying) StartDialogue(testCustomer);
        }

        public void StartDialogue(CustomerDialogueData customer)
        {
            if (!CanStartConversation || returningCustomer != null ||
                customer == null || customer.Portrait == null || customer.LineCount == 0) return;
            if (repairStation != null && !string.IsNullOrWhiteSpace(customer.RepairScenarioId) &&
                !repairStation.CanBeginCustomerRepair) return;

            BeginDialogue(customer, false);
        }

        internal bool CanTalkAt(Collider target) => target == returningCustomerTarget && CanStartCompletion;

        internal void StartCompletionDialogue()
        {
            if (CanStartCompletion) BeginDialogue(returningCustomer, true);
        }

        private void BeginDialogue(CustomerDialogueData customer, bool completion)
        {
            interaction.SetDialogueOpen(true);
            currentCustomer = customer;
            playingCompletion = completion;
            lineIndex = 0;
            startedFrame = Time.frameCount;
            UpdateReturningCustomerTarget();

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
            if (!isActiveAndEnabled || currentCustomer != null || returningCustomer != null ||
                customer == null || customer.Portrait == null) return;

            returningCustomer = customer;
            SetPortraitSprite(customer, customer.Portrait);
            PlacePortrait(customer);
            UpdateReturningCustomerTarget();
        }

        internal void ClearReturningCustomer(CustomerDialogueData customer)
        {
            if (customer == null || returningCustomer != customer) return;

            returningCustomer = null;
            if (playingCompletion) EndDialogue(false);
            else
            {
                portrait.enabled = false;
                UpdateReturningCustomerTarget();
            }
        }

        private void UpdateReturningCustomerTarget()
        {
            if (returningCustomerTarget != null)
                returningCustomerTarget.enabled = isActiveAndEnabled && currentCustomer == null &&
                    returningCustomer != null && returningCustomer.CompletionLineCount > 0;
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
            if (currentCustomer == null)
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

        private void ShowLine()
        {
            var line = playingCompletion ? currentCustomer.GetCompletionLine(lineIndex) : currentCustomer.GetLine(lineIndex);
            SetPortraitSprite(currentCustomer, line.Expression != null ? line.Expression : currentCustomer.Portrait);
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

            Vector3 screenPoint = viewCamera.WorldToScreenPoint(displayPoint.TransformPoint(currentCustomer.BubbleOffset));
            bool visible = screenPoint.z > viewCamera.nearClipPlane;
            if (bubble.gameObject.activeSelf != visible) bubble.gameObject.SetActive(visible);
            if (!visible) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out Vector2 position);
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
            returningCustomer = null;
            EndDialogue(false);
            if (portrait != null) portrait.enabled = false;
            UpdateReturningCustomerTarget();
        }

        private void EndDialogue(bool completed)
        {
            if (currentCustomer == null) return;

            CustomerDialogueData customer = currentCustomer;
            bool wasCompletion = playingCompletion;
            currentCustomer = null;
            playingCompletion = false;
            if (wasCompletion && completed) returningCustomer = null;

            if (portrait != null)
            {
                portrait.enabled = returningCustomer != null;
                if (portrait.enabled) SetPortraitSprite(returningCustomer, returningCustomer.Portrait);
            }
            if (bubble != null) bubble.gameObject.SetActive(false);
            UpdateReturningCustomerTarget();
            if (interaction != null) interaction.SetDialogueOpen(false);
            if (!completed) return;
            if (Application.isFocused) FirstPersonController.SetCursorCaptured(true);
            if (wasCompletion) onCompletionDialogueFinished.Invoke(customer);
            else onDialogueCompleted.Invoke(customer);
        }
    }
}
