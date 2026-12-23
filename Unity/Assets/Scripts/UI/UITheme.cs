using UnityEngine;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The colours shared by every screen, taken from the emblem on the title screen: a black and
    /// indigo night, with red for the player and for what matters most.
    /// </summary>
    internal static class UITheme
    {
        // Surfaces, from the back to the front.
        /// <summary>Also the colour that the title art fades to at its edges.</summary>
        public static readonly Color Background = new Color32(2, 3, 8, 255);
        public static readonly Color Panel = new Color(0.040f, 0.044f, 0.082f);
        public static readonly Color Inset = new Color(0.016f, 0.018f, 0.040f, 0.90f);
        public static readonly Color Card = new Color(0.080f, 0.086f, 0.150f);
        public static readonly Color SelectedCard = new Color(0.27f, 0.075f, 0.125f);
        public static readonly Color Shade = new Color(0.0f, 0.0f, 0.012f, 0.76f);

        // Text.
        public static readonly Color SubtleText = new Color(0.70f, 0.71f, 0.81f);
        public static readonly Color Notice = new Color(1.0f, 0.78f, 0.42f);
        public static readonly Color Gain = new Color(0.45f, 0.86f, 0.62f);
        public static readonly Color Loss = new Color(1.0f, 0.47f, 0.43f);
        public static readonly Color Warning = new Color(0.97f, 0.80f, 0.40f);

        // Buttons.
        public static readonly Color Primary = new Color(0.80f, 0.085f, 0.13f);
        public static readonly Color Button = new Color(0.165f, 0.180f, 0.310f);
        public static readonly Color MutedButton = new Color(0.085f, 0.092f, 0.160f);

        // Kinds of command, deep enough to sit together in the night.
        public static readonly Color Domestic = new Color(0.13f, 0.27f, 0.53f);
        public static readonly Color Economic = new Color(0.55f, 0.33f, 0.10f);
        public static readonly Color Local = new Color(0.56f, 0.16f, 0.34f);
        public static readonly Color Military = new Color(0.09f, 0.37f, 0.31f);
        public static readonly Color Diplomacy = new Color(0.34f, 0.20f, 0.52f);
        public static readonly Color Neutral = new Color(0.20f, 0.29f, 0.48f);
        public static readonly Color Danger = new Color(0.72f, 0.10f, 0.13f);
    }
}
