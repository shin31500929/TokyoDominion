using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The title key art and the light moving over it: the sun's glow, sparks, a sweep along the
    /// ring, the tower's beacon, a glint through the logo and ripples on the water. Positions are
    /// canvas units from the middle of the art, which is 1 unit per pixel.
    /// </summary>
    internal sealed class TitleBackdrop : MonoBehaviour
    {
        private const string ArtPath = "Title/TitleArt";
        private const int SparkCount = 46;
        private const int RippleCount = 16;
        private const int RingSteps = 40;

        /// <summary>The colour the art fades to at its edges, shown around it on other aspect ratios.</summary>
        public static readonly Color EdgeColor = new Color32(2, 3, 8, 255);

        private static readonly Vector2 SunCenter = new Vector2(505.0f, 127.0f);
        private static readonly Vector2 RingCenter = new Vector2(395.0f, 1.0f);
        private const float RingRadius = 495.0f;
        private static readonly Vector2 TowerTop = new Vector2(653.0f, 503.0f);
        private static readonly Vector2 SlashStart = new Vector2(140.0f, -164.0f);
        private static readonly Vector2 SlashEnd = new Vector2(577.0f, 239.0f);
        private static readonly Vector2 WaterCenter = new Vector2(430.0f, -410.0f);

        private static readonly Color GlowColor = new Color(1.0f, 0.12f, 0.12f);
        private static readonly Color SparkColor = new Color(1.0f, 0.36f, 0.22f);
        private static readonly Color HotColor = new Color(1.0f, 0.82f, 0.76f);

        private EffectGraphic effects;
        private float time;

        /// <summary>Adds the backdrop behind everything created after it.</summary>
        public static TitleBackdrop Create(Transform parent)
        {
            GameObject root = ScreenUIFactory.CreateRectObject("TitleBackdrop", parent, Vector2.zero, Vector2.zero);
            ScreenUIFactory.Stretch(root.GetComponent<RectTransform>());

            Texture2D art = Resources.Load<Texture2D>(ArtPath);
            if (art != null)
            {
                GameObject artObject = ScreenUIFactory.CreateRectObject("TitleArt", root.transform, Vector2.zero,
                    new Vector2(art.width, art.height));
                RawImage image = artObject.AddComponent<RawImage>();
                image.texture = art;
                image.raycastTarget = false;
            }
            else
            {
                Debug.LogError($"Title art 'Resources/{ArtPath}' is missing.");
                ScreenUIFactory.CreateText(root.transform, "GameTitle", "TOKYO\nDOMINION",
                    new Vector2(400.0f, 0.0f), new Vector2(900.0f, 300.0f), 96, TextAnchor.MiddleCenter, true);
            }

            GameObject effectsObject = ScreenUIFactory.CreateRectObject("TitleEffects", root.transform,
                Vector2.zero, Vector2.zero);
            ScreenUIFactory.Stretch(effectsObject.GetComponent<RectTransform>());
            TitleBackdrop backdrop = root.AddComponent<TitleBackdrop>();
            backdrop.effects = effectsObject.AddComponent<EffectGraphic>();
            backdrop.effects.raycastTarget = false;
            return backdrop;
        }

        private void Update()
        {
            time += Time.unscaledDeltaTime;
            effects.Clear();
            DrawSunGlow();
            DrawRingSweep();
            DrawBeacon();
            DrawSlashGlint();
            DrawRipples();
            DrawSparks();
            effects.Apply();
        }

        private void DrawSunGlow()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 0.9f);
            effects.AddDisc(SunCenter, 620.0f, WithAlpha(GlowColor, 0.05f + 0.07f * pulse),
                WithAlpha(GlowColor, 0.0f), 48);
        }

        /// <summary>A light with a fading tail running round the ring, dimmed where it would cross the name.</summary>
        private void DrawRingSweep()
        {
            const float tail = 0.16f;
            float head = Mathf.Repeat(time / 11.0f, 1.0f);
            for (int index = 0; index < RingSteps; index++)
            {
                float share = (index + 1.0f) / RingSteps;
                Vector2 from = GetRingPoint(head - tail * (1.0f - (float)index / RingSteps));
                Vector2 to = GetRingPoint(head - tail * (1.0f - share));
                float alpha = share * share * 0.75f * GetRingVisibility(to);
                effects.AddLine(from, to, 2.5f, WithAlpha(Color.Lerp(GlowColor, HotColor, share * share), alpha));
            }

            Vector2 tip = GetRingPoint(head);
            effects.AddDisc(tip, 22.0f, WithAlpha(HotColor, 0.6f * GetRingVisibility(tip)),
                WithAlpha(GlowColor, 0.0f));
        }

        private static Vector2 GetRingPoint(float turn)
        {
            return RingCenter + EffectGraphic.GetDirection(turn) * RingRadius;
        }

        private static float GetRingVisibility(Vector2 point)
        {
            return Mathf.Clamp01((point.y + 230.0f) / 160.0f);
        }

        private void DrawBeacon()
        {
            float blink = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(time * 2.6f), 3.0f);
            effects.AddDisc(TowerTop, 46.0f, WithAlpha(GlowColor, 0.75f * blink), WithAlpha(GlowColor, 0.0f));
            effects.AddDisc(TowerTop, 7.0f, WithAlpha(HotColor, blink), WithAlpha(GlowColor, 0.0f));
        }

        /// <summary>A flash that runs up the red cut between the T and the D every few seconds.</summary>
        private void DrawSlashGlint()
        {
            const float period = 6.0f;
            const float length = 0.9f;
            float share = (Mathf.Repeat(time + period - 1.2f, period)) / length;
            if (share >= 1.0f)
            {
                return;
            }

            float eased = share * share * (3.0f - 2.0f * share);
            float strength = Mathf.Sin(share * Mathf.PI);
            Vector2 head = Vector2.Lerp(SlashStart, SlashEnd, eased);
            Vector2 back = Vector2.Lerp(SlashStart, SlashEnd, Mathf.Max(0.0f, eased - 0.35f));
            effects.AddSpike(head, back, 8.0f, WithAlpha(HotColor, 0.9f * strength), WithAlpha(GlowColor, 0.0f));
            effects.AddDisc(head, 70.0f, WithAlpha(GlowColor, 0.55f * strength), WithAlpha(GlowColor, 0.0f));
            effects.AddStar(head, 4, 58.0f, 4.0f, 0.0f, WithAlpha(Color.white, strength),
                WithAlpha(HotColor, 0.0f));
        }

        private void DrawRipples()
        {
            for (int index = 0; index < RippleCount; index++)
            {
                float depth = (index + 0.5f) / RippleCount;
                float phase = time * (0.7f + Hash(index, 1)) + Hash(index, 2) * 20.0f;
                float strength = Mathf.Max(0.0f, Mathf.Sin(phase));
                float halfWidth = Mathf.Lerp(40.0f, 130.0f, Hash(index, 3));
                var middle = new Vector2(
                    WaterCenter.x + (Hash(index, 4) - 0.5f) * 220.0f + Mathf.Sin(phase * 0.5f) * 12.0f,
                    WaterCenter.y + 35.0f - depth * 75.0f);
                Color bright = WithAlpha(SparkColor, 0.42f * strength * (1.0f - depth * 0.5f));
                Color clear = WithAlpha(GlowColor, 0.0f);
                effects.AddSpike(middle, middle + new Vector2(halfWidth, 0.0f), 2.5f, bright, clear);
                effects.AddSpike(middle, middle - new Vector2(halfWidth, 0.0f), 2.5f, bright, clear);
            }
        }

        /// <summary>Sparks that drift up across the whole screen, twinkling as they go.</summary>
        private void DrawSparks()
        {
            Rect area = effects.rectTransform.rect;
            for (int index = 0; index < SparkCount; index++)
            {
                float life = Mathf.Repeat(time / Mathf.Lerp(9.0f, 20.0f, Hash(index, 5)) + Hash(index, 6), 1.0f);
                float x = area.xMin + Hash(index, 7) * area.width + life * 160.0f +
                    Mathf.Sin(time * 0.6f + index) * 24.0f;
                float y = Mathf.Lerp(area.yMin - 20.0f, area.yMax * 0.75f, life);
                float twinkle = 0.65f + 0.35f * Mathf.Sin(time * 3.0f + index * 1.7f);
                float alpha = Mathf.Sin(life * Mathf.PI) * twinkle * Mathf.Lerp(0.3f, 0.9f, Hash(index, 8));
                float size = Mathf.Lerp(1.6f, 3.6f, Hash(index, 9));
                var position = new Vector2(x, y);
                effects.AddDisc(position, size * 4.0f, WithAlpha(GlowColor, alpha * 0.35f),
                    WithAlpha(GlowColor, 0.0f), 12);
                effects.AddDisc(position, size, WithAlpha(SparkColor, alpha), WithAlpha(SparkColor, alpha * 0.3f), 8);
            }
        }

        /// <summary>A fixed pseudo-random value (0-1), so the game's own random numbers are left alone.</summary>
        private static float Hash(int index, int salt)
        {
            return Mathf.Repeat(Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.547f, 1.0f);
        }

        private static Color WithAlpha(Color source, float alpha)
        {
            source.a = alpha;
            return source;
        }
    }
}
