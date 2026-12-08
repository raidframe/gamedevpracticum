using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace ComputerRepairKiosk
{
    [CreateAssetMenu(menuName = "Computer Repair Kiosk/Customer Dialogue")]
    public sealed class CustomerDialogueData : ScriptableObject
    {
        [SerializeField] private string characterName;
        [SerializeField] private Sprite portrait;

        [Header("Dialogue")]
        [SerializeField, FormerlySerializedAs("lines")]
        private DialogueLine[] introductoryLines = Array.Empty<DialogueLine>();
        [SerializeField] private DialogueLine[] completionLines = Array.Empty<DialogueLine>();

        [Header("Placement relative to CustomerDisplayPoint")]
        [SerializeField] private Vector3 portraitOffset;
        [SerializeField, Min(.01f)] private float portraitHeight = 1.9f;
        [SerializeField] private Vector3 portraitRotation;
        [SerializeField] private Vector3 bubbleOffset = new Vector3(0f, 2.03f, 0f);

        [Header("Repair")]
        [SerializeField, Tooltip("Optional. Match a Scenario Id on the PC Test Station.")]
        private string repairScenarioId;

        public string CharacterName => characterName;
        public Sprite Portrait => portrait;
        public int LineCount => introductoryLines.Length;
        public int CompletionLineCount => completionLines.Length;
        public Vector3 PortraitOffset => portraitOffset;
        public float PortraitHeight => portraitHeight;
        public Vector3 PortraitRotation => portraitRotation;
        public Vector3 BubbleOffset => bubbleOffset;
        public string RepairScenarioId => repairScenarioId;

        public DialogueLine GetLine(int index) => introductoryLines[index];
        public DialogueLine GetCompletionLine(int index) => completionLines[index];

        [Serializable]
        public struct DialogueLine
        {
            [SerializeField, TextArea(2, 5)] private string text;
            [SerializeField, Tooltip("Leave empty to use the customer's default portrait.")]
            private Sprite expression;

            public string Text => text;
            public Sprite Expression => expression;
        }
    }
}
