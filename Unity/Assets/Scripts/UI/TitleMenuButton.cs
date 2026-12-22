using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// A title menu entry: a slanted plate cut like the letters of the logo. It lights up in red and
    /// nudges its label when pointed at or pressed.
    /// </summary>
    internal sealed class TitleMenuButton : Button
    {
        private const float LabelInset = 74.0f;
        private const float NoteLineHeight = 26.0f;
        private const float LabelNudge = 14.0f;
        private const float HighlightSpeed = 9.0f;
        private const float SelectedHighlight = 0.45f;

        private static readonly Color NoteColor = new Color(1.0f, 1.0f, 1.0f, 0.78f);
        private static readonly Color DisabledTextColor = new Color(0.72f, 0.74f, 0.82f, 0.68f);

        private TitleMenuButtonGraphic plate;
        private RectTransform content;
        private float highlight;
        private float targetHighlight;

        /// <param name="note">Small text under the label (one or more lines), or null for none.</param>
        public static TitleMenuButton Create(Transform parent, string label, string note, Vector2 position,
            Vector2 size, bool primary, bool isEnabled, UnityEngine.Events.UnityAction onClick)
        {
            GameObject buttonObject = ScreenUIFactory.CreateRectObject(label + "Button", parent, position, size);
            TitleMenuButtonGraphic plate = buttonObject.AddComponent<TitleMenuButtonGraphic>();
            plate.SetStyle(primary && isEnabled, !isEnabled);

            TitleMenuButton button = buttonObject.AddComponent<TitleMenuButton>();
            button.plate = plate;
            button.targetGraphic = plate;
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }

            GameObject contentObject = ScreenUIFactory.CreateRectObject("Content", buttonObject.transform,
                Vector2.zero, size);
            button.content = contentObject.GetComponent<RectTransform>();

            bool hasNote = !string.IsNullOrEmpty(note);
            float noteHeight = hasNote ? note.Split('\n').Length * NoteLineHeight : 0.0f;
            float textWidth = size.x - LabelInset * 2.0f;
            Text labelText = ScreenUIFactory.CreateText(button.content, "Label", label,
                new Vector2(0.0f, noteHeight * 0.5f + (hasNote ? 3.0f : 0.0f)), new Vector2(textWidth, 50.0f), primary ? 38 : 32,
                TextAnchor.MiddleLeft, true);
            labelText.raycastTarget = false;
            labelText.color = isEnabled ? Color.white : DisabledTextColor;

            if (hasNote)
            {
                Text noteText = ScreenUIFactory.CreateText(button.content, "Note", note,
                    new Vector2(0.0f, -23.0f), new Vector2(textWidth, noteHeight), 20, TextAnchor.MiddleLeft);
                noteText.raycastTarget = false;
                noteText.color = isEnabled ? NoteColor : DisabledTextColor;
            }

            button.interactable = isEnabled;
            return button;
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            switch (state)
            {
                case SelectionState.Highlighted:
                case SelectionState.Pressed:
                    targetHighlight = 1.0f;
                    break;
                case SelectionState.Selected:
                    targetHighlight = SelectedHighlight;
                    break;
                default:
                    targetHighlight = 0.0f;
                    break;
            }

            if (instant)
            {
                ApplyHighlight(targetHighlight);
            }
        }

        private void Update()
        {
            if (!Mathf.Approximately(highlight, targetHighlight))
            {
                ApplyHighlight(Mathf.MoveTowards(highlight, targetHighlight,
                    HighlightSpeed * Time.unscaledDeltaTime));
            }
        }

        private void ApplyHighlight(float amount)
        {
            highlight = amount;
            // Selectable reports its first state from OnEnable, before Create has set these.
            if (plate != null)
            {
                plate.SetHighlight(amount);
            }

            if (content != null)
            {
                content.anchoredPosition = new Vector2(LabelNudge * amount, 0.0f);
            }
        }
    }
}
