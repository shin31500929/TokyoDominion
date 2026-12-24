using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The window that explains an item such as 人口 or 経済 after a tap on it. Every item is also
    /// listed on the left, so the player can read on, or correct a tap on the wrong row.
    /// </summary>
    internal sealed class StatGuideDialogView : MonoBehaviour
    {
        private const float DialogWidth = 1320.0f;
        private const float DialogHeight = 745.0f;
        private const float Padding = 32.0f;
        private const float ListWidth = 330.0f;
        private const float ListTop = 262.0f;
        private const float ListBottom = -344.0f;
        private const float RowGap = 8.0f;
        private const int ListColumns = 2;

        private readonly Dictionary<StatTopic, Button> topicButtons = new Dictionary<StatTopic, Button>();

        private Text headingText;
        private Text summaryText;
        private Text bodyText;

        public static StatGuideDialogView Create(Transform parent, IReadOnlyList<StatTopic> topics)
        {
            GameObject root = ScreenUIFactory.CreateRectObject("StatGuideOverlay", parent, Vector2.zero,
                new Vector2(3840.0f, 2160.0f));
            StatGuideDialogView view = root.AddComponent<StatGuideDialogView>();
            view.Build(topics);
            root.SetActive(false);
            return view;
        }

        public void Show(StatTopic topic)
        {
            foreach (KeyValuePair<StatTopic, Button> entry in topicButtons)
            {
                ScreenUIFactory.SetButtonState(entry.Value, entry.Key == topic, true);
            }

            headingText.text = StatGuide.GetLabel(topic);
            summaryText.text = StatGuide.GetSummary(topic);
            var builder = new StringBuilder();
            AppendSection(builder, "効果", StatGuide.GetEffects(topic));
            AppendSection(builder, "変わり方", StatGuide.GetCauses(topic));
            bodyText.text = builder.ToString();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        private void Hide()
        {
            gameObject.SetActive(false);
        }

        private static void AppendSection(StringBuilder builder, string title, List<string> lines)
        {
            if (builder.Length > 0)
            {
                builder.Append("\n\n");
            }

            builder.Append(EconomyFormat.Colored($"<b>{title}</b>", UITheme.Notice));
            foreach (string line in lines)
            {
                builder.Append("\n・").Append(line);
            }
        }

        private void Build(IReadOnlyList<StatTopic> topics)
        {
            // The shade is beside the dialog, not around it: a tap inside the dialog must not close it.
            Image shade = ScreenUIFactory.CreateImage(transform, "Shade", Vector2.zero, Vector2.zero, UITheme.Shade,
                true);
            ScreenUIFactory.Stretch(shade.rectTransform);
            Button shadeButton = shade.gameObject.AddComponent<Button>();
            shadeButton.transition = Selectable.Transition.None;
            shadeButton.onClick.AddListener(Hide);

            Image dialog = ScreenUIFactory.CreatePanel(transform, "StatGuideDialog", Vector2.zero,
                new Vector2(DialogWidth, DialogHeight));
            dialog.raycastTarget = true;
            Transform dialogTransform = dialog.transform;
            float left = -DialogWidth * 0.5f + Padding;
            float right = DialogWidth * 0.5f - Padding;

            ScreenUIFactory.CreateImage(dialogTransform, "TitleAccent", new Vector2(left + 4.0f, 312.0f),
                new Vector2(8.0f, 44.0f), UITheme.Primary);
            ScreenUIFactory.CreateText(dialogTransform, "Title", "項目の説明", new Vector2(left + 270.0f, 312.0f),
                new Vector2(500.0f, 56.0f), 34, TextAnchor.MiddleLeft, true);
            ScreenUIFactory.CreateButton(dialogTransform, "閉じる", new Vector2(right - 90.0f, 312.0f),
                new Vector2(180.0f, 76.0f), Hide, 26);

            int rows = (topics.Count + ListColumns - 1) / ListColumns;
            float pitch = (ListTop - ListBottom + RowGap) / rows;
            float columnWidth = (ListWidth - RowGap * (ListColumns - 1)) / ListColumns;
            for (int index = 0; index < topics.Count; index++)
            {
                StatTopic topic = topics[index];
                float y = ListTop - (pitch - RowGap) * 0.5f - pitch * (index / ListColumns);
                float x = left + columnWidth * 0.5f + (columnWidth + RowGap) * (index % ListColumns);
                topicButtons[topic] = ScreenUIFactory.CreateButton(dialogTransform, StatGuide.GetLabel(topic),
                    new Vector2(x, y), new Vector2(columnWidth, pitch - RowGap),
                    () => Show(topic), 24);
            }

            float textLeft = left + ListWidth + 32.0f;
            float textWidth = right - textLeft;
            float textX = (textLeft + right) * 0.5f;
            headingText = ScreenUIFactory.CreateText(dialogTransform, "Heading", string.Empty,
                new Vector2(textX, 238.0f), new Vector2(textWidth, 60.0f), 42, TextAnchor.MiddleLeft, true);
            summaryText = ScreenUIFactory.CreateText(dialogTransform, "Summary", string.Empty,
                new Vector2(textX, 184.0f), new Vector2(textWidth, 40.0f), 24, TextAnchor.MiddleLeft);
            summaryText.color = UITheme.SubtleText;
            ScreenUIFactory.CreateImage(dialogTransform, "Divider", new Vector2(textX, 154.0f),
                new Vector2(textWidth, 2.0f), new Color(1.0f, 1.0f, 1.0f, 0.12f));
            const float bodyTop = 138.0f;
            bodyText = ScreenUIFactory.CreateText(dialogTransform, "Body", string.Empty,
                new Vector2(textX, (bodyTop + ListBottom) * 0.5f), new Vector2(textWidth, bodyTop - ListBottom), 23,
                TextAnchor.UpperLeft);
            bodyText.lineSpacing = 1.2f;
        }
    }
}
