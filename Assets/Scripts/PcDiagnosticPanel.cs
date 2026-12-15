using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ComputerRepairKiosk
{
    public sealed class PcDiagnosticPanel : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text summary;
        [SerializeField] private ScrollRect scroll;
        [SerializeField, Tooltip("An inactive row with component and status labels in that order.")]
        private GameObject rowTemplate;
        [SerializeField] private Button closeButton;
        [SerializeField] private Color workingColor = new(.66f, .9f, .77f);
        [SerializeField] private Color warningColor = new(1f, .77f, .55f);

        private readonly List<GameObject> rows = new();
        private RepairScenario scenario;

        public bool IsOpen => panel != null && panel.activeSelf;
        public bool HasCurrentResult => scenario != null && scenario.ActiveSetup != null && scenario.HasTestResult;

        private void Awake() => panel.SetActive(false);

        internal void Show(RepairScenario result)
        {
            ClearRows();
            scenario = result;
            summary.text = result.ResultMessage;
            summary.color = result.IsComplete ? workingColor : warningColor;
            foreach (var slot in result.TestedSockets)
            {
                var row = Instantiate(rowTemplate, scroll.content);
                var labels = row.GetComponentsInChildren<TMP_Text>(true);
                labels[0].text = slot.Socket != null ? slot.Socket.DisplayName.Replace(" socket", "") : "Required slot";
                labels[1].text = GetStatus(slot);
                labels[1].color = slot.IsWorking ? workingColor : warningColor;
                row.SetActive(true);
                rows.Add(row);
            }

            panel.SetActive(true);
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
            closeButton.Select();
        }

        internal void Hide()
        {
            panel.SetActive(false);
            scenario = null;
            summary.text = "";
            ClearRows();
        }

        private void ClearRows()
        {
            foreach (var row in rows)
            {
                row.SetActive(false);
                Destroy(row);
            }
            rows.Clear();
        }

        private static string GetStatus(RepairScenario.SocketResult slot)
        {
            if (slot.Socket == null) return "Error — slot not configured";
            if (!slot.Installed) return "Missing — install a compatible component";
            return slot.IsWorking ? "Installed / Working" : "Installed / Faulty — replace " + slot.Part.DisplayName;
        }
    }
}
