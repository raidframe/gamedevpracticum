using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace ComputerRepairKiosk
{
    // Initialize the repair bench before the individual sockets run Start.
    [DefaultExecutionOrder(-10)]
    public sealed class RepairScenario : MonoBehaviour
    {
        [SerializeField, Tooltip("Initially inactive group containing the PC, sockets, test station, and spares.")]
        private GameObject repairBench;
        [SerializeField] private PhysicsGrabber playerGrabber;
        [SerializeField] private CustomerDialogue customerDialogue;
        [SerializeField] private PartSocket[] requiredSockets = new PartSocket[0];
        [SerializeField, Min(0), Tooltip("Default scenario at startup. Use Apply Selected Scenario to test another during Play Mode.")]
        private int scenarioIndex;
        [SerializeField] private RepairSetup[] scenarios = System.Array.Empty<RepairSetup>();
        [SerializeField] private UnityEvent<CustomerDialogueData> onCustomerRepairSucceeded = new();
        [SerializeField] private UnityEvent<CustomerDialogueData> onCustomerJobCompleted = new();
        private RepairSetup activeSetup;
        private RepairSetup customerSetup;
        private CustomerDialogueData repairCustomer;
        private readonly Dictionary<PartSocket, PhysicalPart> startingFaults = new();
        private readonly Dictionary<PhysicalPart, (ComponentCondition Condition, bool Active)> initialParts = new();
        private readonly Dictionary<PhysicalPart, SparePlacement> sparePlacements = new();
        private bool assemblyRecorded;

        private readonly struct SparePlacement
        {
            public readonly Transform Parent;
            public readonly Vector3 LocalPosition;
            public readonly Quaternion LocalRotation;

            public SparePlacement(PhysicalPart spare)
            {
                Parent = spare.transform.parent;
                LocalPosition = spare.transform.localPosition;
                LocalRotation = spare.transform.localRotation;
            }
        }

        internal RepairSetup ActiveSetup => isActiveAndEnabled && !IsJobCompleted ? activeSetup : null;
        internal bool CanBeginCustomerRepair => !IsShiftCompleted && repairBench != null && !repairBench.activeSelf;
        private bool IsShiftCompleted => customerDialogue != null && customerDialogue.IsShiftCompleted;

        internal bool IsObjectiveStepComplete(RepairSetup.ObjectiveStep step)
        {
            return step.CompletionCondition switch
            {
                RepairSetup.StepCondition.FaultyPartRemoved => step.Socket != null &&
                    startingFaults.TryGetValue(step.Socket, out var originalFaultyPart) && IsFaultCleared(originalFaultyPart),
                RepairSetup.StepCondition.WorkingPartInstalled => new SocketResult(step.Socket).IsWorking,
                RepairSetup.StepCondition.DiagnosticsPassed => IsComplete,
                _ => false
            };
        }

        private bool IsFaultCleared(PhysicalPart originalFaultyPart)
        {
            var socket = originalFaultyPart != null ? originalFaultyPart.Socket : null;
            if (socket == null || System.Array.IndexOf(requiredSockets, socket) < 0) return true;

            var current = new SocketResult(socket);
            return !current.Installed || current.Condition != ComponentCondition.Faulty;
        }

        private void Start()
        {
            if (assemblyRecorded) return;
            if (scenarios.Length == 0) RecordAssembly();
            else ApplySelectedScenario();
        }

        [ContextMenu("Apply Selected Scenario")]
        private void ApplySelectedScenario()
        {
            if (!Application.isPlaying || scenarios.Length == 0) return;
            ActivateSetup(scenarios[Mathf.Clamp(scenarioIndex, 0, scenarios.Length - 1)]);
        }

        /// <summary>Starts a configured scenario on this bench using its stable Inspector ID.</summary>
        public bool InitializeScenario(string scenarioId)
        {
            if (!Application.isPlaying) return false;
            var setup = FindSetup(scenarioId);
            return setup != null && ActivateSetup(setup);
        }

        // UnityEvent listener. The test station itself is inside the inactive bench.
        public void BeginCustomerRepair(CustomerDialogueData customer)
        {
            if (!Application.isPlaying || customer == null || !CanBeginCustomerRepair) return;
            var setup = FindSetup(customer.RepairScenarioId);
            if (setup == null || !ActivateSetup(setup)) return;

            customerSetup = setup;
            repairCustomer = customer;
        }

        // UnityEvent listener for the final line of the returning customer's dialogue.
        public void CompleteCustomerJob(CustomerDialogueData customer)
        {
            if (!Application.isPlaying || customer == null || customer != repairCustomer ||
                !IsJobRepaired || !IsComplete || IsJobCompleted) return;

            IsJobCompleted = true;
            onCustomerJobCompleted.Invoke(customer);
        }

        // UnityEvent listener. Parts can be unparented when picked up or placed on the workbench.
        public void CleanupCompletedJob()
        {
            if (!IsJobCompleted || repairBench == null) return;

            ReleaseHeldBenchPart();
            foreach (var part in initialParts.Keys)
                if (part != null && !part.transform.IsChildOf(repairBench.transform))
                    part.gameObject.SetActive(false);

            ClearActiveRepair();
            repairBench.SetActive(false);
        }

        [ContextMenu("Reset Repair Bench")]
        public void ResetRepairBench()
        {
            if (!Application.isPlaying || !RestoreAssembly()) return;

            ClearActiveRepair();
            IsJobRepaired = false;
            IsJobCompleted = false;
            if (repairBench != null) repairBench.SetActive(false);
        }

        private void ClearActiveRepair()
        {
            ClearScenarioResults();
            activeSetup = null;
            if (customerDialogue != null) customerDialogue.ClearReturningCustomer(repairCustomer);
            customerSetup = null;
            repairCustomer = null;
        }

        private bool ActivateSetup(RepairSetup setup)
        {
            bool revealBench = CanBeginCustomerRepair;
            if (!enabled || IsShiftCompleted || (!revealBench && (!isActiveAndEnabled || IsJobCompleted))) return false;
            if (!RestoreAssembly()) return false;

            if (revealBench) repairBench.SetActive(true);
            if (!isActiveAndEnabled)
            {
                if (revealBench) repairBench.SetActive(false);
                return false;
            }

            ClearScenarioResults();
            if (revealBench)
            {
                IsJobRepaired = false;
                IsJobCompleted = false;
            }
            setup?.Apply(requiredSockets, startingFaults);
            activeSetup = setup;
            return true;
        }

        private RepairSetup FindSetup(string scenarioId)
        {
            if (string.IsNullOrWhiteSpace(scenarioId)) return null;
            RepairSetup setup = null;
            foreach (var candidate in scenarios)
            {
                if (candidate == null || !string.Equals(candidate.ScenarioId, scenarioId, StringComparison.Ordinal)) continue;
                if (setup != null)
                {
                    Debug.LogWarning($"Repair scenario ID '{scenarioId}' is assigned more than once.", this);
                    return null;
                }
                setup = candidate;
            }

            if (setup == null) Debug.LogWarning($"Repair scenario ID '{scenarioId}' was not found on this station.", this);
            return setup;
        }

        private void RecordAssembly()
        {
            foreach (var socket in requiredSockets)
            {
                if (socket == null) continue;
                socket.SetAssembly(requiredSockets);
                RecordPart(socket.InitialPart);
            }

            foreach (var setup in scenarios)
            {
                if (setup == null) continue;
                foreach (var spare in setup.SpareParts)
                {
                    if (initialParts.ContainsKey(spare)) continue;
                    RecordPart(spare);
                    sparePlacements.Add(spare, new SparePlacement(spare));
                }
            }
            assemblyRecorded = true;
        }

        private void RecordPart(PhysicalPart part)
        {
            if (part == null) return;
            var condition = part.TryGetComponent<ComponentInformation>(out var information)
                ? information.Condition : ComponentCondition.Working;
            initialParts.TryAdd(part, (condition, part.gameObject.activeSelf));
        }

        private bool RestoreAssembly()
        {
            if (!assemblyRecorded) RecordAssembly();

            var heldPart = playerGrabber != null ? playerGrabber.HeldPart : null;
            foreach (var part in initialParts.Keys)
            {
                if (part == null) continue;
                if ((part.IsHeld && part != heldPart) || (part.Socket != null && Array.IndexOf(requiredSockets, part.Socket) < 0))
                {
                    Debug.LogWarning("Return held or borrowed assembly parts before starting a repair scenario.", this);
                    return false;
                }
            }
            foreach (var socket in requiredSockets)
            {
                if (socket == null || socket.Occupant == null || initialParts.ContainsKey(socket.Occupant)) continue;
                Debug.LogWarning("Remove parts from outside this assembly before starting a repair scenario.", socket);
                return false;
            }

            ReleaseHeldBenchPart();
            // Clear replacements before reseating the originals. RAM may be swapped between slots.
            foreach (var socket in requiredSockets)
                if (socket != null && socket.Occupant != null && socket.Occupant != socket.InitialPart)
                    socket.Occupant.UnseatForSetup();
            foreach (var socket in requiredSockets)
                if (socket != null) socket.RestoreInitialPart();

            foreach (var (part, initial) in initialParts)
            {
                if (part == null) continue;
                if (part.TryGetComponent<ComponentInformation>(out var information))
                    information.SetCondition(initial.Condition);

                if (sparePlacements.TryGetValue(part, out var placement))
                {
                    part.PlaceLooseForSetup(placement.Parent, placement.LocalPosition, placement.LocalRotation);
                    part.gameObject.SetActive(false);
                }
                else part.gameObject.SetActive(initial.Active);
            }
            return true;
        }

        private void ReleaseHeldBenchPart()
        {
            var heldPart = playerGrabber != null ? playerGrabber.HeldPart : null;
            if (heldPart == null || !initialParts.ContainsKey(heldPart)) return;
            heldPart.EndInspection();
            playerGrabber.DropSilently();
        }

        private void ClearScenarioResults()
        {
            startingFaults.Clear();
            testedSockets = Array.Empty<SocketResult>();
            HasTestResult = false;
            IsComplete = false;
            ResultMessage = "";
        }

        internal readonly struct SocketResult
        {
            public readonly PartSocket Socket;
            public readonly PhysicalPart Part;
            public readonly bool Installed;
            public readonly ComponentCondition Condition;
            public bool IsWorking => Installed && Condition == ComponentCondition.Working;

            public SocketResult(PartSocket socket)
            {
                Socket = socket;
                Part = socket != null ? socket.Occupant : null;
                Installed = Part != null && Part.isActiveAndEnabled;
                var information = Part != null ? Part.GetComponent<ComponentInformation>() : null;
                Condition = information != null ? information.Condition : ComponentCondition.Working;
            }
        }

        private SocketResult[] testedSockets = System.Array.Empty<SocketResult>();
        internal IReadOnlyList<SocketResult> TestedSockets => testedSockets;
        public bool HasTestResult { get; private set; }
        public bool IsComplete { get; private set; }
        public bool IsJobRepaired { get; private set; }
        public bool IsJobCompleted { get; private set; }
        public string ResultMessage { get; private set; } = "";

        public void TestComputer()
        {
            if (ActiveSetup == null) return;

            HasTestResult = true;
            testedSockets = new SocketResult[requiredSockets.Length];
            for (int i = 0; i < requiredSockets.Length; i++)
                testedSockets[i] = new SocketResult(requiredSockets[i]);
            if (requiredSockets.Length == 0)
            {
                InvalidateRepair("Unable to run the test.");
                return;
            }
            foreach (var result in testedSockets)
            {
                if (result.Socket == null)
                {
                    InvalidateRepair("Unable to run the test.");
                    return;
                }
                if (!result.Installed)
                {
                    InvalidateRepair("Test failed: install " + result.Socket.DisplayName.Replace(" socket", "") + ".");
                    return;
                }
                if (!result.IsWorking)
                {
                    InvalidateRepair("Test failed: " + result.Part.DisplayName + " is faulty.");
                    return;
                }
            }
            IsComplete = true;
            ResultMessage = "Repair Complete";

            if (IsJobRepaired || repairCustomer == null || activeSetup != customerSetup) return;
            IsJobRepaired = true;
            onCustomerRepairSucceeded.Invoke(repairCustomer);
        }

        private void InvalidateRepair(string message)
        {
            IsComplete = false;
            ResultMessage = message;
            if (!IsJobRepaired) return;

            IsJobRepaired = false;
            if (customerDialogue != null) customerDialogue.ClearReturningCustomer(repairCustomer);
        }

        private void LateUpdate()
        {
            if (!HasTestResult) return;
            for (int i = 0; i < requiredSockets.Length; i++)
            {
                var current = new SocketResult(requiredSockets[i]);
                var tested = testedSockets[i];
                if (current.Socket == tested.Socket && current.Part == tested.Part &&
                    current.Condition == tested.Condition && current.Installed == tested.Installed) continue;
                HasTestResult = false;
                InvalidateRepair("Assembly changed. Test the PC again.");
                return;
            }
        }
    }
}
