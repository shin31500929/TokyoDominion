using UnityEngine;

namespace TokyoDominion.UI
{
    /// <summary>
    /// Draws the pieces of an invasion: the arrow, the marching troops or ships, the clash, and the
    /// winner's flag or the defender's shield. Every picture depends only on its arguments, so the
    /// animation looks the same at any frame rate.
    /// </summary>
    internal static class InvasionEffects
    {
        private static readonly Color OutlineColor = new Color(0.03f, 0.05f, 0.09f);
        private static readonly Color FireColor = new Color(1.0f, 0.62f, 0.15f);
        private static readonly Color EmberColor = new Color(0.95f, 0.25f, 0.10f);
        private static readonly Color SparkColor = new Color(1.0f, 0.93f, 0.60f);
        private static readonly Color SmokeColor = new Color(0.30f, 0.28f, 0.30f);
        private static readonly Color SteelColor = new Color(0.90f, 0.94f, 1.0f);
        private static readonly Color HiltColor = new Color(0.80f, 0.60f, 0.25f);

        private const int ArrowSteps = 28;

        /// <summary>Draws the arrow as far as <paramref name="progress"/> (0-1) of the way.</summary>
        /// <param name="dashed">For a sea route.</param>
        public static void DrawArrow(EffectGraphic layer, InvasionPath path, float progress, float width, Color color,
            float alpha, float time, bool dashed)
        {
            if (progress <= 0.0f || alpha <= 0.0f)
            {
                return;
            }

            // On a short way the head must not be longer than the arrow.
            float headLength = Mathf.Min(width * 2.2f, path.Length * progress * 0.6f);
            float neck = Mathf.Max(0.0f, progress - headLength / path.Length);
            float outline = Mathf.Max(2.0f, width * 0.16f);
            DrawArrowBody(layer, path, neck, progress, width, outline, WithAlpha(OutlineColor, alpha * 0.85f), null, time,
                dashed);
            DrawArrowBody(layer, path, neck, progress, width, 0.0f, WithAlpha(color, alpha),
                WithAlpha(Color.Lerp(color, Color.white, 0.55f), alpha), time, dashed);
        }

        private static void DrawArrowBody(EffectGraphic layer, InvasionPath path, float neck, float tip, float width,
            float grow, Color color, Color? stripeColor, float time, bool dashed)
        {
            float stripeLength = width * 1.8f;
            for (int step = 0; step < ArrowSteps; step++)
            {
                float from = neck * step / ArrowSteps;
                float to = neck * (step + 1) / ArrowSteps;
                // Stripes run along the arrow towards the target.
                float phase = Mathf.Repeat((from + to) * 0.5f * path.Length / stripeLength - time * 2.6f, 1.0f);
                if (dashed && phase > 0.6f)
                {
                    continue;
                }

                Color stepColor = stripeColor.HasValue && phase < 0.25f ? stripeColor.Value : color;
                Vector2 fromSide = GetSide(path, from) * (width * Mathf.Lerp(0.25f, 0.5f, from / tip) + grow);
                Vector2 toSide = GetSide(path, to) * (width * Mathf.Lerp(0.25f, 0.5f, to / tip) + grow);
                Vector2 a = path.GetPoint(from);
                Vector2 b = path.GetPoint(to);
                layer.AddQuad(a - fromSide, a + fromSide, b + toSide, b - toSide, stepColor);
            }

            Vector2 neckPoint = path.GetPoint(neck);
            Vector2 forward = (path.GetPoint(tip) - neckPoint).normalized;
            Vector2 side = new Vector2(-forward.y, forward.x) * (width * 1.15f + grow * 1.6f);
            layer.AddTriangle(neckPoint - side - forward * grow, neckPoint + side - forward * grow,
                path.GetPoint(tip) + forward * (grow * 1.8f), color);
        }

        /// <summary>
        /// Draws a column of troops, or ships at sea, with its head at <paramref name="head"/> of the
        /// way (0-1). Those that have not set out yet are not drawn.
        /// </summary>
        /// <param name="returning">True when they go back to where they came from.</param>
        public static void DrawTroops(EffectGraphic layer, InvasionPath path, float head, int count, float scale,
            Color color, float alpha, float time, bool ships, bool returning)
        {
            float spacing = (ships ? 34.0f : 17.0f) * scale / path.Length;
            for (int index = count - 1; index >= 0; index--)
            {
                // Soldiers walk two abreast, ships in line.
                int row = ships ? index : index / 2;
                float share = head + (returning ? row : -row) * spacing;
                if (share < 0.0f || share > 1.0f)
                {
                    continue;
                }

                Vector2 side = ships ? Vector2.zero : GetSide(path, share) * ((index % 2 == 0 ? 8.0f : -8.0f) * scale);
                Vector2 position = path.GetPoint(share) + side;
                // Fade in at the start of the way.
                float shown = alpha * Mathf.Clamp01(share * path.Length / (12.0f * scale) + 0.2f);
                float step = time * 11.0f + index * 1.7f;
                bool faceRight = path.GetDirection(share).x >= 0.0f != returning;
                if (ships)
                {
                    DrawShip(layer, position + new Vector2(0.0f, Mathf.Sin(step * 0.5f) * 2.5f * scale), scale, color, shown,
                        faceRight);
                }
                else
                {
                    DrawSoldier(layer, position + new Vector2(0.0f, Mathf.Abs(Mathf.Sin(step)) * 4.0f * scale), scale, color,
                        shown, faceRight, index == 0, time);
                }
            }
        }

        private static void DrawSoldier(EffectGraphic layer, Vector2 foot, float scale, Color color, float alpha,
            bool faceRight, bool carriesFlag, float time)
        {
            float forward = faceRight ? scale : -scale;
            Color dark = WithAlpha(OutlineColor, alpha);
            Color body = WithAlpha(Color.Lerp(color, Color.white, 0.15f), alpha);
            Color helmet = WithAlpha(Color.Lerp(color, Color.white, 0.6f), alpha);

            if (carriesFlag)
            {
                DrawFlag(layer, foot + new Vector2(-3.0f * forward, 0.0f), scale * 0.62f, color, alpha, time);
            }
            else
            {
                Vector2 hand = foot + new Vector2(6.0f * forward, 4.0f * scale);
                layer.AddLine(hand, hand + new Vector2(3.0f * forward, 21.0f * scale), 3.4f * scale, dark);
                layer.AddLine(hand, hand + new Vector2(3.0f * forward, 21.0f * scale), 1.6f * scale,
                    WithAlpha(SteelColor, alpha));
            }

            DrawPawn(layer, foot, scale, 1.8f * scale, dark, dark);
            DrawPawn(layer, foot, scale, 0.0f, body, helmet);
        }

        private static void DrawPawn(EffectGraphic layer, Vector2 foot, float scale, float grow, Color body, Color head)
        {
            float bottom = 6.5f * scale + grow;
            float top = 3.5f * scale + grow;
            layer.AddQuad(foot + new Vector2(-bottom, -grow), foot + new Vector2(-top, 12.0f * scale),
                foot + new Vector2(top, 12.0f * scale), foot + new Vector2(bottom, -grow), body);
            layer.AddDisc(foot + new Vector2(0.0f, 14.5f * scale), 5.0f * scale + grow, head, head, 12);
        }

        private static void DrawShip(EffectGraphic layer, Vector2 water, float scale, Color color, float alpha,
            bool faceRight)
        {
            float forward = faceRight ? scale : -scale;
            Color dark = WithAlpha(OutlineColor, alpha);
            Color foam = new Color(0.75f, 0.90f, 1.0f, alpha * 0.55f);
            layer.AddLine(water + new Vector2(-24.0f * forward, -3.0f * scale), water + new Vector2(15.0f * forward, -3.0f * scale),
                3.0f * scale, foam);

            DrawHull(layer, water, forward, scale, 2.0f * scale, dark);
            DrawHull(layer, water, forward, scale, 0.0f, WithAlpha(Color.Lerp(color, Color.black, 0.25f), alpha));
            Vector2 mast = water + new Vector2(0.0f, 8.0f * scale);
            Vector2 top = mast + new Vector2(0.0f, 27.0f * scale);
            layer.AddLine(mast, top, 2.4f * scale, dark);
            layer.AddTriangle(mast + new Vector2(-3.0f * forward, 0.0f), top + new Vector2(0.0f, 3.0f * scale),
                mast + new Vector2(17.0f * forward, 1.0f * scale), dark);
            layer.AddTriangle(mast + new Vector2(0.0f, 2.5f * scale), top - new Vector2(0.0f, 1.5f * scale),
                mast + new Vector2(13.0f * forward, 2.5f * scale),
                WithAlpha(Color.Lerp(color, Color.white, 0.55f), alpha));
        }

        private static void DrawHull(EffectGraphic layer, Vector2 water, float forward, float scale, float grow,
            Color color)
        {
            float side = Mathf.Sign(forward) * grow;
            layer.AddQuad(water + new Vector2(-11.0f * forward - side, -3.0f * scale - grow),
                water + new Vector2(-15.0f * forward - side, 8.0f * scale + grow),
                water + new Vector2(20.0f * forward + side * 1.5f, 8.0f * scale + grow),
                water + new Vector2(12.0f * forward + side, -3.0f * scale - grow), color);
        }

        /// <summary>Draws the fighting: explosions, sparks and crossing swords. Progress runs 0-1.</summary>
        /// <param name="bursts">How many explosions there are during the fight.</param>
        public static void DrawClash(EffectGraphic layer, Vector2 center, float progress, float scale, int bursts, int seed)
        {
            if (progress <= 0.0f || progress >= 1.0f)
            {
                return;
            }

            float fade = Mathf.Clamp01(progress * 8.0f) * Mathf.Clamp01((1.0f - progress) * 6.0f);
            layer.AddDisc(center, 90.0f * scale, WithAlpha(FireColor, 0.45f * fade), WithAlpha(EmberColor, 0.0f), 28);

            // Each explosion lasts a part of the fight, one starting after another.
            const float burstShare = 0.42f;
            for (int index = 0; index < bursts; index++)
            {
                float start = bursts == 1 ? 0.1f : (1.0f - burstShare) * index / (bursts - 1);
                float life = (progress - start) / burstShare;
                if (life > 0.0f && life < 1.0f)
                {
                    Vector2 offset = EffectGraphic.GetDirection(Noise(seed, index)) *
                                     ((18.0f + 30.0f * Noise(seed, index + 50)) * scale);
                    DrawBurst(layer, center + offset, life, scale * (0.7f + 0.5f * Noise(seed, index + 90)), seed + index);
                }
            }

            DrawSwords(layer, center, progress, scale, fade);
        }

        private static void DrawBurst(EffectGraphic layer, Vector2 center, float life, float scale, int seed)
        {
            float grown = 1.0f - (1.0f - life) * (1.0f - life);
            float fade = 1.0f - life;
            for (int puff = 0; puff < 4; puff++)
            {
                Vector2 drift = EffectGraphic.GetDirection(Noise(seed, puff + 10)) * (30.0f * grown * scale) +
                                new Vector2(0.0f, 22.0f * life * scale);
                layer.AddDisc(center + drift, (14.0f + 16.0f * grown) * scale, WithAlpha(SmokeColor, 0.5f * fade),
                    WithAlpha(SmokeColor, 0.0f), 14);
            }

            layer.AddRing(center, 58.0f * grown * scale, 6.0f * fade * scale, WithAlpha(SparkColor, 0.8f * fade));
            float size = Mathf.Sin(Mathf.Min(1.0f, life * 1.6f) * Mathf.PI) * scale;
            float turn = Noise(seed, 3);
            layer.AddStar(center, 9, 46.0f * size, 20.0f * size, turn, WithAlpha(EmberColor, 0.95f),
                WithAlpha(FireColor, 0.6f));
            layer.AddStar(center, 7, 30.0f * size, 13.0f * size, turn + 0.05f, SparkColor, FireColor);
            layer.AddDisc(center, 11.0f * size, Color.white, SparkColor, 12);

            for (int spark = 0; spark < 9; spark++)
            {
                Vector2 direction = EffectGraphic.GetDirection((spark + Noise(seed, spark + 20)) / 9.0f);
                float reach = (34.0f + 44.0f * Noise(seed, spark + 40)) * grown * scale;
                Vector2 tail = center + direction * reach;
                layer.AddSpike(tail, tail + direction * (18.0f * fade * scale), 4.0f * scale,
                    WithAlpha(FireColor, fade), WithAlpha(SparkColor, fade));
            }
        }

        private static void DrawSwords(EffectGraphic layer, Vector2 center, float progress, float scale, float alpha)
        {
            // The swords swing apart and meet twice.
            float swing = Mathf.Abs(Mathf.Cos(progress * Mathf.PI * 2.0f));
            float turn = Mathf.Lerp(0.125f, 0.05f, swing);
            DrawSword(layer, center + new Vector2(-24.0f * scale, -20.0f * scale), turn, scale, alpha);
            DrawSword(layer, center + new Vector2(24.0f * scale, -20.0f * scale), -turn, scale, alpha);
        }

        private static void DrawSword(EffectGraphic layer, Vector2 hilt, float turn, float scale, float alpha)
        {
            Vector2 up = EffectGraphic.GetDirection(turn);
            var side = new Vector2(up.y, -up.x);
            Vector2 guard = hilt + up * (12.0f * scale);
            Vector2 shoulder = guard + up * (46.0f * scale);
            Vector2 tip = shoulder + up * (12.0f * scale);
            Color dark = WithAlpha(OutlineColor, alpha);

            layer.AddLine(hilt - up * (2.0f * scale), shoulder, 13.0f * scale, dark);
            layer.AddSpike(shoulder, tip + up * (5.0f * scale), 13.0f * scale, dark, dark);
            layer.AddLine(guard - side * (15.0f * scale), guard + side * (15.0f * scale), 9.0f * scale, dark);

            layer.AddLine(guard, shoulder, 8.0f * scale, WithAlpha(SteelColor, alpha));
            layer.AddSpike(shoulder, tip, 8.0f * scale, WithAlpha(SteelColor, alpha), WithAlpha(SteelColor, alpha));
            layer.AddLine(guard, shoulder, 2.0f * scale, WithAlpha(new Color(0.60f, 0.68f, 0.80f), alpha));
            layer.AddLine(hilt, guard, 5.0f * scale, WithAlpha(HiltColor, alpha));
            layer.AddLine(guard - side * (12.5f * scale), guard + side * (12.5f * scale), 5.0f * scale,
                WithAlpha(HiltColor, alpha));
        }

        /// <summary>The winner's flag going up, with light behind it. Progress runs 0-1.</summary>
        public static void DrawVictory(EffectGraphic layer, Vector2 foot, float progress, float scale, Color color,
            float alpha, float time)
        {
            if (progress <= 0.0f || alpha <= 0.0f)
            {
                return;
            }

            float grown = EaseOutBack(progress);
            Vector2 middle = foot + new Vector2(0.0f, 24.0f * scale);
            Color light = Color.Lerp(color, Color.white, 0.6f);
            for (int ray = 0; ray < 10; ray++)
            {
                float turn = ray / 10.0f + time * 0.04f;
                layer.AddTriangle(middle, middle + EffectGraphic.GetDirection(turn - 0.022f) * (105.0f * grown * scale),
                    middle + EffectGraphic.GetDirection(turn + 0.022f) * (105.0f * grown * scale),
                    WithAlpha(light, 0.55f * alpha), WithAlpha(light, 0.0f), WithAlpha(light, 0.0f));
            }

            float spread = 1.0f - (1.0f - progress) * (1.0f - progress);
            layer.AddRing(middle, 120.0f * spread * scale, 8.0f * (1.0f - progress) * scale,
                WithAlpha(light, alpha * (1.0f - progress)));
            DrawFlag(layer, foot, scale * 1.35f * grown, color, alpha, time);
        }

        /// <summary>Radius of the sight at its full size.</summary>
        public const float TargetRadius = 74.0f;

        /// <summary>A turning sight around a target, at a share of its full size.</summary>
        public static void DrawTarget(EffectGraphic layer, Vector2 center, float scale, Color color, float time)
        {
            float radius = TargetRadius * scale;
            // Small sights keep lines thick enough to see.
            float line = Mathf.Max(0.55f, scale);
            layer.AddRing(center, radius + 2.0f * line, 9.0f * line, WithAlpha(OutlineColor, 0.8f), 40);
            layer.AddRing(center, radius, 5.0f * line, color, 40);
            for (int index = 0; index < 4; index++)
            {
                Vector2 direction = EffectGraphic.GetDirection(index / 4.0f + time * 0.08f);
                layer.AddSpike(center + direction * (radius + 24.0f * scale), center + direction * (radius - 18.0f * scale), 26.0f * line,
                    WithAlpha(OutlineColor, 0.8f), WithAlpha(OutlineColor, 0.8f));
                layer.AddSpike(center + direction * (radius + 20.0f * scale), center + direction * (radius - 12.0f * scale), 17.0f * line,
                    color, color);
            }
        }

        /// <summary>The shield of a defender that held out. Progress runs 0-1.</summary>
        public static void DrawDefence(EffectGraphic layer, Vector2 center, float progress, float scale, Color color,
            float alpha)
        {
            if (progress <= 0.0f || alpha <= 0.0f)
            {
                return;
            }

            float size = EaseOutBack(progress) * scale;
            float spread = 1.0f - (1.0f - progress) * (1.0f - progress);
            layer.AddRing(center, 90.0f * spread * scale, 8.0f * (1.0f - progress) * scale,
                WithAlpha(SteelColor, alpha * (1.0f - progress)));
            DrawShield(layer, center, size * 1.18f, WithAlpha(OutlineColor, alpha), WithAlpha(OutlineColor, alpha));
            DrawShield(layer, center, size, WithAlpha(SteelColor, alpha), WithAlpha(new Color(0.70f, 0.76f, 0.86f), alpha));
            DrawShield(layer, center, size * 0.78f, WithAlpha(Color.Lerp(color, Color.white, 0.25f), alpha),
                WithAlpha(color, alpha));
        }

        private static void DrawShield(EffectGraphic layer, Vector2 center, float size, Color left, Color right)
        {
            DrawShieldHalf(layer, center, -size, size, left);
            DrawShieldHalf(layer, center, size, size, right);
        }

        private static void DrawShieldHalf(EffectGraphic layer, Vector2 center, float across, float size, Color color)
        {
            Vector2 top = center + new Vector2(0.0f, 34.0f * size);
            Vector2 corner = center + new Vector2(28.0f * across, 26.0f * size);
            Vector2 waist = center + new Vector2(26.0f * across, -4.0f * size);
            Vector2 low = center + new Vector2(15.0f * across, -24.0f * size);
            Vector2 bottom = center + new Vector2(0.0f, -36.0f * size);
            layer.AddTriangle(top, corner, waist, color);
            layer.AddTriangle(top, waist, low, color);
            layer.AddTriangle(top, low, bottom, color);
        }

        private static void DrawFlag(EffectGraphic layer, Vector2 foot, float scale, Color color, float alpha, float time)
        {
            const int strips = 7;
            const float width = 38.0f;
            const float height = 23.0f;
            Color dark = WithAlpha(OutlineColor, alpha);
            Vector2 top = foot + new Vector2(0.0f, 60.0f * scale);
            layer.AddLine(foot, top + new Vector2(0.0f, 2.0f * scale), 6.0f * scale, dark);
            for (int pass = 0; pass < 2; pass++)
            {
                float grow = pass == 0 ? 2.0f * scale : 0.0f;
                for (int strip = 0; strip < strips; strip++)
                {
                    float from = (float)strip / strips;
                    float to = (strip + 1.0f) / strips;
                    float fromWave = Mathf.Sin(from * 5.5f - time * 9.0f) * 4.0f * from * scale;
                    float toWave = Mathf.Sin(to * 5.5f - time * 9.0f) * 4.0f * to * scale;
                    float left = from * width * scale;
                    float right = to * width * scale + grow;
                    Color cloth = pass == 0
                        ? dark
                        : WithAlpha(Color.Lerp(color, Color.white, 0.18f + 0.18f * Mathf.Sin(from * 5.5f - time * 9.0f)),
                            alpha);
                    layer.AddQuad(top + new Vector2(left, fromWave - height * scale - grow),
                        top + new Vector2(left, fromWave + grow), top + new Vector2(right, toWave + grow),
                        top + new Vector2(right, toWave - height * scale - grow), cloth);
                }
            }

            layer.AddLine(foot, top, 2.8f * scale, WithAlpha(SteelColor, alpha));
            layer.AddDisc(top, 3.6f * scale, WithAlpha(HiltColor, alpha), WithAlpha(HiltColor, alpha), 10);
        }

        /// <summary>Grows a little too far and settles, 0-1.</summary>
        public static float EaseOutBack(float amount)
        {
            const float overshoot = 1.7f;
            float left = Mathf.Clamp01(amount) - 1.0f;
            return 1.0f + (overshoot + 1.0f) * left * left * left + overshoot * left * left;
        }

        private static Vector2 GetSide(InvasionPath path, float share)
        {
            Vector2 direction = path.GetDirection(share);
            return new Vector2(-direction.y, direction.x);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        /// <summary>A fixed "random" number (0-1) for a seed and an index.</summary>
        private static float Noise(int seed, int index)
        {
            unchecked
            {
                uint value = (uint)(seed * 374761393 + index * 668265263);
                value = (value ^ (value >> 13)) * 1274126177u;
                return ((value ^ (value >> 16)) & 0xFFFF) / 65536.0f;
            }
        }
    }
}
