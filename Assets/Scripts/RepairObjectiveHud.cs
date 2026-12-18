using System;
using TMPro;
using UnityEngine;

namespace ComputerRepairKiosk
{
    [DefaultExecutionOrder(10)]
    public sealed class RepairObjectiveHud : MonoBehaviour
    {
        [SerializeField] private RepairScenario scenario;
        [SerializeField] private UiSounds sounds;
        [SerializeField] private PlayerInteraction player;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text description;
        [SerializeField] private RectTransform checklist;
        [SerializeField] private RepairChecklistItem checklistItemPrefab;
        [SerializeField] private TMP_Text result;
        [SerializeField] private Color successColor = new Color(.6f, .92f, .7f);
        [SerializeField] private Color warningColor = new Color(1f, .78f, .6f);

        private RepairSetup displayedSetup;
        private (RepairChecklistItem Item, RepairSetup.ObjectiveStep Definition)[] steps =
            Array.Empty<(RepairChecklistItem, RepairSetup.ObjectiveStep)>();

        private void LateUpdate()
        {
            var setup = scenario != null ? scenario.ActiveSetup : null;
            bool visible = setup != null && player != null && player.ShowRepairObjective;
            panel.SetActive(visible);
            if (setup != displayedSetup) DisplaySetup(setup);
            if (!visible) return;

            description.gameObject.SetActive(!scenario.IsComplete && description.text.Length > 0);
            bool completedStep = false;
            foreach (var step in steps)
                completedStep |= step.Item.SetComplete(scenario.IsObjectiveStepComplete(step.Definition));
            if (completedStep && sounds != null) sounds.CompleteStep();
            result.text = scenario.ResultMessage;
            result.color = scenario.IsComplete ? successColor : warningColor;
            result.gameObject.SetActive(result.text.Length > 0);
        }

        private void OnDisable()
        {
            if (panel != null) panel.SetActive(false);
        }

        private void DisplaySetup(RepairSetup setup)
        {
            displayedSetup = setup;
            title.text = setup?.Name ?? "";
            description.text = setup?.Instructions ?? "";
            foreach (var step in steps)
            {
                step.Item.gameObject.SetActive(false);
                Destroy(step.Item.gameObject);
            }

            if (setup == null)
            {
                steps = Array.Empty<(RepairChecklistItem, RepairSetup.ObjectiveStep)>();
                result.text = "";
                result.gameObject.SetActive(false);
                return;
            }

            var definitions = setup.ObjectiveSteps;
            steps = new (RepairChecklistItem, RepairSetup.ObjectiveStep)[definitions.Count];
            for (int i = 0; i < steps.Length; i++)
            {
                var step = definitions[i];
                var item = Instantiate(checklistItemPrefab, checklist);
                item.SetCaption(step.Description);
                item.SetComplete(scenario.IsObjectiveStepComplete(step));
                steps[i] = (item, step);
            }
        }
    }
}
