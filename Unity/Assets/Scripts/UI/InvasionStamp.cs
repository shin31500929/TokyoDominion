using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The result of a battle in big letters, on a slanted plate like the buttons of the title screen.
    /// The plate is drawn open from the left, and a cut of light runs over it.
    /// </summary>
    internal sealed class InvasionStamp : MonoBehaviour
    {
        private const float Height = 112.0f;
        private const int FontSize = 70;
        private const float OpenSeconds = 0.2f;

        private static readonly Color TextColor = new Color(0.97f, 0.95f, 0.94f);
        private static readonly Color LostTextColor = new Color(0.74f, 0.75f, 0.84f);

        private InvasionStampGraphic plate;
        private Text label;

        public float Width { get; private set; }

        public static InvasionStamp Create(Transform parent)
        {
            GameObject stampObject = ScreenUIFactory.CreateRectObject("InvasionStamp", parent, Vector2.zero,
                new Vector2(100.0f, Height));
            InvasionStamp stamp = stampObject.AddComponent<InvasionStamp>();
            stamp.plate = stampObject.AddComponent<InvasionStampGraphic>();
            stamp.plate.raycastTarget = false;
            stamp.label = ScreenUIFactory.CreateText(stampObject.transform, "InvasionStampText", string.Empty,
                Vector2.zero, new Vector2(1000.0f, Height), FontSize, TextAnchor.MiddleCenter, true);
            stamp.label.raycastTarget = false;
            return stamp;
        }

        public void Show(string text, bool playerWon)
        {
            label.text = text;
            label.color = playerWon ? TextColor : LostTextColor;
            Width = MeasureText(text) + 150.0f;
            plate.rectTransform.sizeDelta = new Vector2(Width, Height);
            plate.SetStyle(playerWon);
            SetProgress(0.0f, 1.0f);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void SetPosition(Vector2 position)
        {
            plate.rectTransform.anchoredPosition = position;
        }

        /// <param name="time">Seconds since it was shown.</param>
        /// <param name="fade">1 while it stands, down to 0 as it goes.</param>
        public void SetProgress(float time, float fade)
        {
            float open = InvasionEffects.EaseOut(time / OpenSeconds);
            plate.SetProgress(open, Mathf.Clamp01((time - OpenSeconds * 0.5f) / 0.45f), fade);
            // The letters slide into place just behind the edge of the plate.
            float shown = Mathf.Clamp01((time - OpenSeconds * 0.15f) / OpenSeconds);
            label.rectTransform.anchoredPosition = new Vector2(-36.0f * (1.0f - InvasionEffects.EaseOut(shown)), 0.0f);
            Color color = label.color;
            color.a = shown * fade;
            label.color = color;
        }

        /// <summary>About how wide the text is: Latin letters take less room.</summary>
        private static float MeasureText(string text)
        {
            float width = 0.0f;
            foreach (char letter in text)
            {
                width += letter < 128 ? FontSize * 0.62f : FontSize;
            }

            return width;
        }
    }
}
