using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ComputerRepairKiosk
{
    public sealed class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private PhysicsGrabber grabber;
        [SerializeField] private CustomerDialogue customerDialogue;
        [SerializeField, Min(0.1f)] private float interactionDistance = 2f;
        [SerializeField] private LayerMask raycastLayers = Physics.DefaultRaycastLayers;

        [Header("Gameplay feedback")]
        [SerializeField] private GameObject crosshair;
        [SerializeField] private Image crosshairDot;
        [SerializeField] private RectTransform targetBrackets;
        [SerializeField] private GameObject feedbackPanel;
        [SerializeField] private GameObject partHeader;
        [SerializeField] private TMP_Text partName;
        [SerializeField] private TMP_Text partCondition;
        [SerializeField] private TMP_Text partDescription;
        [SerializeField] private TMP_Text actionPrompt;
        [SerializeField] private TMP_Text blockedHint;
        [SerializeField] private PcDiagnosticPanel diagnosticPanel;

        private PhysicalPart targetPart;
        private PartSocket targetSocket;
        private RepairScenario targetTestStation;
        private bool targetCustomer;
        private Collider targetCollider;
        private Image[] bracketImages;
        private bool wasActive;
        private static readonly Color ReadyColor = new Color(.66f, .9f, .77f);
        private static readonly Color BlockedColor = new Color(.98f, .75f, .48f);
        private bool ControlsActive => Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
        internal bool DiagnosticsOpen => diagnosticPanel != null && diagnosticPanel.IsOpen;
        internal bool DialogueOpen { get; private set; }
        internal bool CanStartDialogue => isActiveAndEnabled && !DiagnosticsOpen && !DialogueOpen &&
            grabber != null && grabber.HeldPart == null;
        private bool ShowGameplayFeedback => isActiveAndEnabled && ControlsActive && !DiagnosticsOpen && !DialogueOpen &&
            grabber != null && viewCamera != null;
        internal bool ShowRepairObjective => ShowGameplayFeedback && !grabber.IsInspecting;

        private void Awake()
        {
            bracketImages = targetBrackets.GetComponentsInChildren<Image>(true);
            HideFeedback();
        }

        internal void SetDialogueOpen(bool open)
        {
            DialogueOpen = open;
            wasActive = false;
            ClearTarget();
            if (open) HideFeedback();
        }

        private void LateUpdate()
        {
            UpdateInteraction();
            UpdateFeedback();
        }

        private void UpdateInteraction()
        {
            ClearTarget();
            if (DialogueOpen) return;
            var keyboard = Keyboard.current;
            bool escapePressed = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            if (DiagnosticsOpen)
            {
                if (escapePressed || !diagnosticPanel.HasCurrentResult) CloseDiagnostics();
                return;
            }

            bool inspectPressed = keyboard != null && keyboard.rKey.wasPressedThisFrame;
            if (grabber != null && grabber.IsInspecting)
            {
                if (inspectPressed || escapePressed || !ControlsActive || viewCamera == null)
                {
                    EndInspection();
                    if (escapePressed && Application.isFocused) FirstPersonController.SetCursorCaptured(true);
                }
                else if (Mouse.current != null)
                    grabber.HeldPart.RotateInspection(Mouse.current.delta.ReadValue());
                return;
            }

            bool active = ControlsActive && viewCamera != null && grabber != null && !escapePressed;
            // First click after focus loss captures the mouse instead of throwing.
            bool acceptInput = active && wasActive;
            wasActive = active;
            if (!active) return;
            if (acceptInput && inspectPressed && grabber.HeldPart != null &&
                grabber.HeldPart.TryBeginInspection(viewCamera)) return;

            FindTarget();
            if (!acceptInput) return;
            if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            {
                if (grabber.HeldPart != null)
                {
                    if (targetSocket != null && targetSocket.Accepts(grabber.HeldPart))
                    {
                        if (grabber.TryInstall(targetSocket)) ClearTarget();
                    }
                    else grabber.Drop(false);
                }
                else if (targetCustomer) customerDialogue.TalkToCustomer();
                else if (targetTestStation != null) OpenDiagnostics(targetTestStation);
                else if (targetPart != null && grabber.TryPickUp(targetPart)) ClearTarget();
            }
            else if (grabber.HeldPart != null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                grabber.Drop(true);
        }

        private void FindTarget()
        {
            Ray ray = viewCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            var hits = Physics.RaycastAll(ray, interactionDistance, raycastLayers, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform.root)) continue;
                if (customerDialogue != null && customerDialogue.CanTalkAt(hit.collider))
                {
                    targetCustomer = true;
                    break;
                }

                var part = hit.collider.GetComponentInParent<PhysicalPart>();
                if (part != null && part == grabber.HeldPart) continue;
                var socket = hit.collider.GetComponentInParent<PartSocket>();
                var testStation = hit.collider.GetComponentInParent<RepairScenario>();
                // Empty mount volumes must not hide components deeper in the case.
                // Select installed parts through their solid collider; only target
                // a socket trigger when carrying a compatible replacement.
                if (hit.collider.isTrigger && (socket == null || grabber.HeldPart == null ||
                    !socket.Accepts(grabber.HeldPart))) continue;
                targetCollider = hit.collider;
                if (testStation != null && testStation.ActiveSetup != null)
                    targetTestStation = testStation;
                else if (socket != null)
                {
                    targetSocket = socket;
                    if (grabber.HeldPart == null && socket.Occupant != null && socket.Occupant.isActiveAndEnabled)
                        targetPart = socket.Occupant;
                }
                else if (part != null && part.isActiveAndEnabled) targetPart = part;
                break; // Nearest non-ignored hit blocks everything behind it.
            }
        }

        private (string Action, string Hint, Color Accent, bool Highlight) GetFeedback()
        {
            const string heldActions = "[LMB] Throw   [R] Inspect";
            const string dropAction = "[E] Drop   " + heldActions;
            var heldPart = grabber.HeldPart;
            if (heldPart != null)
            {
                if (grabber.IsInspecting) return ("[Mouse] Rotate   [R / Esc] Exit", "", Color.white, false);
                if (targetSocket != null && targetSocket.Accepts(heldPart))
                {
                    if (targetSocket.CanInstall(heldPart))
                        return ("[E] Install   " + heldActions, "", ReadyColor, true);
                    string reason = targetSocket.RequirementMet ? "Move the part closer" : "Install the required component first";
                    return (heldActions, reason, BlockedColor, false);
                }

                var occupant = targetSocket != null ? targetSocket.Occupant : null;
                if (occupant != null && occupant.CompatibilityId == heldPart.CompatibilityId)
                    return (dropAction, "Socket occupied", BlockedColor, false);
                return (dropAction, "", Color.white, false);
            }

            if (targetCustomer) return ("[E] Talk", "", ReadyColor, false);
            if (targetTestStation != null) return ("[E] Test PC", "", ReadyColor, false);
            if (targetPart != null)
            {
                if (!targetPart.CanPickUp)
                {
                    var blocker = targetPart.Socket != null ? targetPart.Socket.RemovalBlocker : null;
                    string reason = blocker != null ? "Remove " + blocker.Occupant.DisplayName + " first" : "Cannot remove this part";
                    return ("", reason, BlockedColor, false);
                }
                return (targetPart.Socket != null ? "[E] Remove" : "[E] Pick Up", "", ReadyColor, true);
            }
            return ("", "", Color.white, false);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            wasActive = false;
            EndInspection();
            HideFeedback();
        }

        private void OnDisable()
        {
            wasActive = false;
            ClearTarget();
            EndInspection();
            if (DiagnosticsOpen) CloseDiagnostics();
            HideFeedback();
        }

        private void OpenDiagnostics(RepairScenario station)
        {
            station.TestComputer();
            if (!station.HasTestResult) return;
            diagnosticPanel.Show(station);
            ClearTarget();
            HideFeedback();
            wasActive = false;
            FirstPersonController.SetCursorCaptured(false);
        }

        public void CloseDiagnostics()
        {
            if (!DiagnosticsOpen) return;
            diagnosticPanel.Hide();
            wasActive = false;
            if (isActiveAndEnabled && Application.isFocused) FirstPersonController.SetCursorCaptured(true);
        }

        private void EndInspection()
        {
            if (grabber != null && grabber.IsInspecting) grabber.HeldPart.EndInspection();
        }

        private void ClearTarget()
        {
            targetPart = null;
            targetSocket = null;
            targetTestStation = null;
            targetCustomer = false;
            targetCollider = null;
        }

        private void HideFeedback()
        {
            if (crosshair != null) crosshair.SetActive(false);
            if (targetBrackets != null) targetBrackets.gameObject.SetActive(false);
            if (feedbackPanel != null) feedbackPanel.SetActive(false);
        }

        private void UpdateFeedback()
        {
            if (!ShowGameplayFeedback)
            {
                HideFeedback();
                return;
            }

            var feedback = GetFeedback();
            crosshair.SetActive(!grabber.IsInspecting);
            crosshairDot.color = feedback.Accent;
            bool highlight = !grabber.IsInspecting && feedback.Highlight && targetCollider != null;
            if (highlight) PositionTargetBrackets(targetCollider, feedback.Accent);
            else targetBrackets.gameObject.SetActive(false);

            var part = grabber.HeldPart != null ? grabber.HeldPart : targetPart;
            var information = part != null ? part.GetComponent<ComponentInformation>() : null;
            bool visible = part != null || feedback.Action.Length > 0 || feedback.Hint.Length > 0;
            feedbackPanel.SetActive(visible);
            if (!visible) return;

            partHeader.SetActive(part != null);
            partName.text = part != null ? part.DisplayName : "";
            bool working = information != null && information.Condition == ComponentCondition.Working;
            partCondition.color = working ? ReadyColor : BlockedColor;
            SetFeedbackText(partCondition, information == null ? "" : working ? "Working" : "Faulty");
            SetFeedbackText(partDescription, information != null ? information.Description : "");
            SetFeedbackText(actionPrompt, feedback.Action);
            SetFeedbackText(blockedHint, feedback.Hint);
        }

        private static void SetFeedbackText(TMP_Text label, string value)
        {
            label.text = value;
            label.gameObject.SetActive(!string.IsNullOrEmpty(value));
        }

        private void PositionTargetBrackets(Collider collider, Color color)
        {
            var box = collider as BoxCollider;
            Bounds bounds = box != null ? new Bounds(box.center, box.size) : collider.bounds;
            Vector3 localMin = bounds.min;
            Vector3 localMax = bounds.max;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3(
                    (corner & 1) == 0 ? localMin.x : localMax.x,
                    (corner & 2) == 0 ? localMin.y : localMax.y,
                    (corner & 4) == 0 ? localMin.z : localMax.z);
                Vector3 screen = viewCamera.WorldToScreenPoint(box != null ? box.transform.TransformPoint(point) : point);
                if (screen.z <= viewCamera.nearClipPlane)
                {
                    // Keep a small focus marker if the part crosses the near plane.
                    min = new Vector2(Screen.width, Screen.height) * .5f - Vector2.one * 9f;
                    max = min + Vector2.one * 18f;
                    break;
                }
                min = Vector2.Min(min, screen);
                max = Vector2.Max(max, screen);
            }

            var canvas = (RectTransform)targetBrackets.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, min, null, out Vector2 lower);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, max, null, out Vector2 upper);
            Vector2 center = (lower + upper) * .5f;
            Vector2 extents = Vector2.Max((upper - lower) * .5f + Vector2.one * 5f, Vector2.one * 11f);
            lower = Vector2.Max(center - extents, canvas.rect.min + Vector2.one * 8f);
            upper = Vector2.Min(center + extents, canvas.rect.max - Vector2.one * 8f);
            bool inView = upper.x - lower.x >= 16f && upper.y - lower.y >= 16f;
            targetBrackets.gameObject.SetActive(inView);
            if (!inView) return;

            targetBrackets.anchoredPosition = (lower + upper) * .5f - canvas.rect.center;
            targetBrackets.sizeDelta = upper - lower;
            foreach (var corner in bracketImages) corner.color = new Color(color.r, color.g, color.b, .85f);
        }

    }
}
