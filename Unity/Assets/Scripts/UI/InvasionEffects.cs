using UnityEngine;

namespace TokyoDominion.UI
{
    /// <summary>
    /// Draws the pieces of an invasion in the manner of the logo: a red sun in a black night, fine
    /// rings with cross marks, sharp white shapes, slanted cuts and embers. Every picture depends
    /// only on its arguments, so the animation looks the same at any frame rate.
    /// </summary>
    internal static class InvasionEffects
    {
        private static readonly Color NightColor = new Color(0.004f, 0.005f, 0.018f);
        private static readonly Color SunColor = new Color(0.93f, 0.09f, 0.12f);
        private static readonly Color GlowColor = new Color(1.0f, 0.12f, 0.14f);
        private static readonly Color EmberColor = new Color(1.0f, 0.36f, 0.22f);
        private static readonly Color HotColor = new Color(1.0f, 0.82f, 0.76f);

        /// <summary>The off-white of the letters in the logo, and its shaded side.</summary>
        private static readonly Color AshColor = new Color(0.95f, 0.93f, 0.92f);
        private static readonly Color AshShadeColor = new Color(0.70f, 0.68f, 0.71f);

        private const int ArrowSteps = 28;

        /// <summary>The lean of the red cut between the letters of the logo, as a share of a circle.</summary>
        private const float CutTurn = 0.128f;

        /// <summary>Radius of the sun at the size of a battle seen from close up or far away.</summary>
        private const float SunRadius = 56.0f;

        // ----- The night -----

        /// <summary>Darkens the map around a battle, with embers rising through it.</summary>
        /// <param name="size">Size of the layer, which is centred on zero.</param>
        public static void DrawNight(EffectGraphic layer, Vector2 center, Vector2 size, float amount, float time)
        {
            if (amount <= 0.0f)
            {
                return;
            }

            const int sides = 40;
            const float lit = 130.0f;
            const float dark = 460.0f;
            Color clear = WithAlpha(NightColor, 0.0f);
            Color night = WithAlpha(NightColor, 0.62f * amount);
            float far = size.x + size.y;
            for (int index = 0; index < sides; index++)
            {
                Vector2 from = EffectGraphic.GetDirection((float)index / sides);
                Vector2 to = EffectGraphic.GetDirection((index + 1.0f) / sides);
                layer.AddQuad(center + from * lit, center + from * dark, center + to * dark, center + to * lit,
                    clear, night, night, clear);
                layer.AddQuad(center + from * dark, center + from * far, center + to * far, center + to * dark, night);
            }

            for (int index = 0; index < 26; index++)
            {
                float life = Mathf.Repeat(time * (0.16f + 0.14f * Noise(7, index)) + Noise(11, index), 1.0f);
                var position = new Vector2(
                    (Noise(13, index) - 0.5f) * size.x + Mathf.Sin(time * 1.3f + index) * 14.0f,
                    (Noise(17, index) - 0.5f) * size.y + life * 190.0f);
                DrawEmber(layer, position, 2.0f + 2.5f * Noise(19, index), Mathf.Sin(life * Mathf.PI) * 0.8f * amount);
            }
        }

        // ----- The way there -----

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
            float headLength = Mathf.Min(width * 2.3f, path.Length * progress * 0.6f);
            float neck = Mathf.Max(0.0f, progress - headLength / path.Length);
            // The body runs on into the notch at the back of the head.
            float bodyEnd = Mathf.Lerp(neck, progress, 0.32f);
            DrawArrowBody(layer, path, bodyEnd, width * 1.5f, WithAlpha(NightColor, alpha * 0.75f), true, time, false);
            DrawArrowBody(layer, path, bodyEnd, width * 1.1f, WithAlpha(color, alpha * 0.55f), true, time, false);
            DrawArrowBody(layer, path, bodyEnd, width * 0.24f, WithAlpha(color, alpha), false, time, dashed);

            Vector2 back = path.GetPoint(neck);
            Vector2 tip = path.GetPoint(progress);
            Vector2 forward = (tip - back).normalized;
            float length = (tip - back).magnitude;
            Vector2 middle = back + forward * (length * 0.5f);
            layer.AddDisc(middle, width * 2.0f, WithAlpha(color, alpha * 0.5f), WithAlpha(color, 0.0f), 24);
            DrawDart(layer, tip + forward * (width * 0.22f), forward, length + width * 0.44f, width * 2.5f,
                WithAlpha(NightColor, alpha), WithAlpha(NightColor, alpha));
            DrawDart(layer, tip, forward, length, width * 2.0f, WithAlpha(Color.Lerp(color, Color.white, 0.22f), alpha),
                WithAlpha(Color.Lerp(color, Color.black, 0.18f), alpha));
        }

        /// <summary>A band along the way that grows wider and brighter towards the target.</summary>
        /// <param name="soft">Clear at both sides.</param>
        private static void DrawArrowBody(EffectGraphic layer, InvasionPath path, float end, float width, Color color,
            bool soft, float time, bool dashed)
        {
            Color hot = WithAlpha(Color.Lerp(color, Color.white, 0.75f), color.a);
            float dash = width * 9.0f;
            for (int step = 0; step < ArrowSteps; step++)
            {
                float from = end * step / ArrowSteps;
                float to = end * (step + 1) / ArrowSteps;
                // Light runs along the arrow towards the target.
                float phase = Mathf.Repeat((from + to) * 0.5f * path.Length / dash - time * 2.4f, 1.0f);
                if (dashed && phase > 0.62f)
                {
                    continue;
                }

                float fromShare = (float)step / ArrowSteps;
                float toShare = (step + 1.0f) / ArrowSteps;
                Color shade = soft ? color : Color.Lerp(color, hot, phase * phase);
                Color fromColor = WithAlpha(shade, shade.a * Mathf.Clamp01(fromShare * 1.6f));
                Color toColor = WithAlpha(shade, shade.a * Mathf.Clamp01(toShare * 1.6f));
                Vector2 fromSide = GetSide(path, from) * (width * Mathf.Lerp(0.3f, 1.0f, fromShare));
                Vector2 toSide = GetSide(path, to) * (width * Mathf.Lerp(0.3f, 1.0f, toShare));
                Vector2 a = path.GetPoint(from);
                Vector2 b = path.GetPoint(to);
                Color fromRim = soft ? WithAlpha(fromColor, 0.0f) : fromColor;
                Color toRim = soft ? WithAlpha(toColor, 0.0f) : toColor;
                layer.AddQuad(a - fromSide, a, b, b - toSide, fromRim, fromColor, toColor, toRim);
                layer.AddQuad(a, a + fromSide, b + toSide, b, fromColor, fromRim, toRim, toColor);
            }
        }

        /// <summary>
        /// Draws a wedge of troops, or ships at sea, with its head at <paramref name="head"/> of the
        /// way (0-1). Those that have not set out yet are not drawn.
        /// </summary>
        /// <param name="returning">True when they go back to where they came from.</param>
        public static void DrawTroops(EffectGraphic layer, InvasionPath path, float head, int count, float scale,
            Color color, float alpha, float time, bool ships, bool returning)
        {
            float spacing = (ships ? 36.0f : 19.0f) * scale / path.Length;
            for (int index = count - 1; index >= 0; index--)
            {
                // One leads, and the others follow two abreast. Ships go in line.
                int row = ships ? index : (index + 1) / 2;
                float share = head + (returning ? row : -row) * spacing;
                if (share < 0.0f || share > 1.0f)
                {
                    continue;
                }

                float across = ships || index == 0 ? 0.0f : (index % 2 == 0 ? 1.0f : -1.0f) * Mathf.Min(9.0f + 3.0f * row, 17.0f);
                float sway = Mathf.Sin(time * 7.0f + index * 1.9f) * (ships ? 1.6f : 0.9f);
                Vector2 position = path.GetPoint(share) + GetSide(path, share) * ((across + sway) * scale);
                Vector2 forward = returning ? -path.GetDirection(share) : path.GetDirection(share);
                // Fade in at the start of the way.
                float shown = alpha * Mathf.Clamp01(share * path.Length / (12.0f * scale) + 0.2f);
                DrawUnit(layer, position, forward, scale, color, shown, ships, index == 0 && !returning);
            }
        }

        private static void DrawUnit(EffectGraphic layer, Vector2 position, Vector2 forward, float scale, Color color,
            float alpha, bool ship, bool leads)
        {
            float length = (ship ? 36.0f : leads ? 27.0f : 21.0f) * scale;
            float width = (ship ? 14.0f : leads ? 20.0f : 15.0f) * scale;
            Vector2 tip = position + forward * (length * 0.5f);
            Vector2 stern = position - forward * (length * 0.3f);
            if (ship)
            {
                // The wake opens behind the bow.
                var side = new Vector2(-forward.y, forward.x);
                Color foam = WithAlpha(AshColor, 0.5f * alpha);
                Vector2 bow = tip - forward * (6.0f * scale);
                layer.AddSpike(bow, bow - forward * (46.0f * scale) + side * (17.0f * scale), 3.0f * scale, foam,
                    WithAlpha(foam, 0.0f));
                layer.AddSpike(bow, bow - forward * (46.0f * scale) - side * (17.0f * scale), 3.0f * scale, foam,
                    WithAlpha(foam, 0.0f));
            }

            Color trail = Color.Lerp(color, GlowColor, 0.35f);
            layer.AddSpike(stern, stern - forward * (length * 1.1f), width * 0.7f, WithAlpha(trail, 0.7f * alpha),
                WithAlpha(trail, 0.0f));
            Color dark = WithAlpha(NightColor, alpha);
            DrawDart(layer, tip + forward * (3.0f * scale), forward, length + 5.0f * scale, width + 5.5f * scale, dark, dark);
            DrawDart(layer, tip, forward, length, width,
                WithAlpha(leads ? AshColor : Color.Lerp(color, Color.white, 0.62f), alpha),
                WithAlpha(leads ? AshShadeColor : Color.Lerp(color, Color.white, 0.12f), alpha));
        }

        /// <summary>A sharp head with a notch at the back, lit on one side.</summary>
        private static void DrawDart(EffectGraphic layer, Vector2 tip, Vector2 forward, float length, float width,
            Color light, Color shade)
        {
            Vector2 side = new Vector2(-forward.y, forward.x) * (width * 0.5f);
            Vector2 back = tip - forward * length;
            Vector2 notch = tip - forward * (length * 0.68f);
            layer.AddTriangle(tip, back + side, notch, light);
            layer.AddTriangle(tip, notch, back - side, shade);
        }

        // ----- The fight -----

        /// <summary>Draws the fighting: cuts of light across a rising sun. Progress runs 0-1.</summary>
        /// <param name="cuts">How many cuts there are during the fight.</param>
        public static void DrawClash(EffectGraphic layer, Vector2 center, float progress, float scale, int cuts, int seed)
        {
            if (progress <= 0.0f || progress >= 1.0f)
            {
                return;
            }

            float grown = EaseOut(progress * 4.0f);
            DrawSun(layer, center, SunRadius * grown * (1.0f + 0.05f * Mathf.Sin(progress * 40.0f)) * scale, SunColor, grown);
            DrawSight(layer, center, SunRadius * 1.5f * scale * Mathf.Lerp(1.6f, 1.0f, grown), scale,
                WithAlpha(GlowColor, 0.75f * grown), progress * 0.25f);

            // Each cut lasts a part of the fight, one starting after another.
            const float cutShare = 0.3f;
            for (int index = 0; index < cuts; index++)
            {
                float start = cuts == 1 ? 0.1f : 0.04f + (0.96f - cutShare) * index / (cuts - 1);
                float life = (progress - start) / cutShare;
                if (life <= 0.0f || life >= 1.0f)
                {
                    continue;
                }

                // They come from both sides in turn, each at about the angle of the logo's cut.
                float turn = (index % 2 == 0 ? CutTurn : -CutTurn) + (Noise(seed, index) - 0.5f) * 0.09f;
                Vector2 offset = EffectGraphic.GetDirection(Noise(seed, index + 50)) * (16.0f * Noise(seed, index + 70) * scale);
                DrawCut(layer, center + offset, turn, 118.0f * scale, 13.0f * scale, life, index % 3 == 1 ? GlowColor : AshColor);
                DrawSparks(layer, center + offset, life, scale, seed + index);
            }
        }

        /// <summary>A quick cut through a point: it shoots across and then thins out. Life runs 0-1.</summary>
        private static void DrawCut(EffectGraphic layer, Vector2 center, float turn, float reach, float width, float life,
            Color color)
        {
            Vector2 direction = EffectGraphic.GetDirection(turn);
            float across = EaseOut(life / 0.35f);
            float trail = EaseOut((life - 0.35f) / 0.65f);
            Vector2 from = center + direction * (reach * Mathf.Lerp(-1.0f, 0.7f, trail));
            Vector2 to = center + direction * (reach * Mathf.Lerp(-1.0f, 1.0f, across));
            // Short pieces are thin, so that they stay slivers.
            float thick = width * Mathf.Min(1.0f, (to - from).magnitude / reach);
            float alpha = 1.0f - trail * trail;
            layer.AddBlade(from, to, thick * 5.0f, WithAlpha(GlowColor, 0.6f * alpha), WithAlpha(GlowColor, 0.0f));
            layer.AddBlade(from, to, thick * 1.5f, WithAlpha(NightColor, 0.8f * alpha), WithAlpha(NightColor, 0.8f * alpha));
            layer.AddBlade(from, to, thick, WithAlpha(color, alpha), WithAlpha(color, alpha));
        }

        private static void DrawSparks(EffectGraphic layer, Vector2 center, float life, float scale, int seed)
        {
            float grown = EaseOut(life);
            float fade = 1.0f - life;
            for (int spark = 0; spark < 10; spark++)
            {
                Vector2 direction = EffectGraphic.GetDirection((spark + Noise(seed, spark + 20)) / 10.0f);
                float reach = (22.0f + 78.0f * Noise(seed, spark + 40)) * grown * scale;
                Vector2 position = center + direction * reach + new Vector2(0.0f, 14.0f * life * scale);
                layer.AddBlade(position - direction * (9.0f * fade * scale), position + direction * (9.0f * fade * scale),
                    2.6f * scale, WithAlpha(HotColor, fade), WithAlpha(EmberColor, fade));
            }
        }

        // ----- The outcome -----

        /// <summary>
        /// The sun rises in the winner's colour behind a white standard, and one great cut goes
        /// through it. Progress runs 0-1.
        /// </summary>
        public static void DrawVictory(EffectGraphic layer, Vector2 foot, float progress, float scale, Color color,
            float alpha, float time)
        {
            if (progress <= 0.0f || alpha <= 0.0f)
            {
                return;
            }

            float grown = EaseOut(progress * 1.6f);
            Vector2 middle = foot + new Vector2(0.0f, 26.0f * scale);
            DrawSun(layer, middle, SunRadius * Mathf.Lerp(0.7f, 1.08f, grown) * scale, color, alpha);
            Color light = Color.Lerp(color, Color.white, 0.25f);
            DrawSight(layer, middle, SunRadius * Mathf.Lerp(0.9f, 1.55f, grown) * scale, scale,
                WithAlpha(light, 0.85f * alpha), time * 0.03f);
            float spread = EaseOut(progress);
            layer.AddGlowRing(middle, 150.0f * spread * scale, 9.0f * scale, WithAlpha(light, 0.8f * alpha * (1.0f - progress)));

            DrawStandard(layer, foot, scale * grown, color, alpha);
            DrawCut(layer, middle, CutTurn, 175.0f * scale, 15.0f * scale, Mathf.Clamp01(progress * 1.3f), AshColor);
            for (int index = 0; index < 9; index++)
            {
                float life = Mathf.Repeat(time * (0.35f + 0.25f * Noise(23, index)) + Noise(29, index), 1.0f);
                DrawEmber(layer, middle + new Vector2((Noise(31, index) - 0.5f) * 150.0f, -40.0f + 130.0f * life) * scale,
                    (1.6f + 1.6f * Noise(37, index)) * scale, Mathf.Sin(life * Mathf.PI) * grown * alpha);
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

            float grown = EaseOut(progress * 2.0f);
            float size = Mathf.Lerp(1.5f, 1.0f, grown) * scale;
            float shown = grown * alpha;
            DrawSun(layer, center, SunRadius * scale * grown, color, shown);
            DrawSight(layer, center, SunRadius * 1.5f * size, scale, WithAlpha(AshColor, 0.7f * shown), 0.0f);
            layer.AddGlowRing(center, 130.0f * EaseOut(progress) * scale, 9.0f * scale,
                WithAlpha(AshColor, 0.7f * alpha * (1.0f - progress)));
            DrawShield(layer, center, size * 1.14f, WithAlpha(NightColor, shown), WithAlpha(NightColor, shown));
            DrawShield(layer, center, size, WithAlpha(AshColor, shown), WithAlpha(AshShadeColor, shown));
            DrawShield(layer, center, size * 0.74f, WithAlpha(NightColor, shown), WithAlpha(NightColor, shown));
            DrawShield(layer, center, size * 0.60f, WithAlpha(Color.Lerp(color, Color.white, 0.12f), shown),
                WithAlpha(Color.Lerp(color, NightColor, 0.35f), shown));
        }

        /// <summary>A shield with cut corners, one half in the light.</summary>
        private static void DrawShield(EffectGraphic layer, Vector2 center, float size, Color left, Color right)
        {
            DrawShieldHalf(layer, center, -size, size, left);
            DrawShieldHalf(layer, center, size, size, right);
        }

        private static void DrawShieldHalf(EffectGraphic layer, Vector2 center, float across, float size, Color color)
        {
            Vector2 top = center + new Vector2(0.0f, 34.0f * size);
            Vector2 corner = center + new Vector2(18.0f * across, 34.0f * size);
            Vector2 shoulder = center + new Vector2(30.0f * across, 22.0f * size);
            Vector2 waist = center + new Vector2(30.0f * across, -8.0f * size);
            Vector2 bottom = center + new Vector2(0.0f, -38.0f * size);
            layer.AddTriangle(top, corner, shoulder, color);
            layer.AddTriangle(top, shoulder, waist, color);
            layer.AddTriangle(top, waist, bottom, color);
        }

        /// <summary>A stiff white standard with a slanted end, and a cut in the winner's colour.</summary>
        private static void DrawStandard(EffectGraphic layer, Vector2 foot, float scale, Color color, float alpha)
        {
            Color dark = WithAlpha(NightColor, alpha);
            var top = foot + new Vector2(0.0f, 66.0f * scale);
            layer.AddLine(foot + new Vector2(0.0f, -3.0f * scale), top + new Vector2(0.0f, 4.0f * scale), 7.0f * scale, dark);
            DrawCloth(layer, top, 0.0f, 47.0f, 3.0f, scale, dark, dark);
            layer.AddLine(foot, top, 3.0f * scale, WithAlpha(AshColor, alpha));
            DrawCloth(layer, top, 0.0f, 24.0f, 0.0f, scale, WithAlpha(AshColor, alpha), WithAlpha(AshColor, alpha));
            DrawCloth(layer, top, 24.0f, 30.0f, 0.0f, scale, WithAlpha(color, alpha), WithAlpha(color, alpha));
            DrawCloth(layer, top, 30.0f, 47.0f, 0.0f, scale, WithAlpha(AshColor, alpha), WithAlpha(AshShadeColor, alpha));
        }

        /// <summary>A part of the standard between two distances from the pole. All but the pole's side lean.</summary>
        private static void DrawCloth(EffectGraphic layer, Vector2 top, float from, float to, float grow, float scale,
            Color fromColor, Color toColor)
        {
            const float height = 27.0f;
            const float lean = 13.0f;
            float fromLean = from > 0.0f ? lean : 0.0f;
            layer.AddQuad(top + new Vector2(from - fromLean, -height - grow) * scale, top + new Vector2(from, grow) * scale,
                top + new Vector2(to + grow * 1.6f, grow) * scale, top + new Vector2(to - lean + grow * 0.8f, -height - grow) * scale,
                fromColor, fromColor, toColor, toColor);
        }

        // ----- The next targets -----

        /// <summary>Radius of the sight at its full size.</summary>
        public const float TargetRadius = 74.0f;

        /// <summary>A sight around a target, at a share of its full size.</summary>
        public static void DrawTarget(EffectGraphic layer, Vector2 center, float scale, Color color, float time)
        {
            float radius = TargetRadius * scale;
            // Small sights keep lines thick enough to see.
            float line = Mathf.Max(0.6f, scale);
            layer.AddRing(center, radius + 2.5f * line, 8.0f * line, WithAlpha(NightColor, 0.75f), 40);
            layer.AddGlowRing(center, radius, 11.0f * line, WithAlpha(color, 0.45f));
            layer.AddRing(center, radius, 3.0f * line, color, 40);
            for (int index = 0; index < 4; index++)
            {
                Vector2 direction = EffectGraphic.GetDirection(index / 4.0f);
                Vector2 outer = center + direction * (radius + 24.0f * scale);
                Vector2 inner = center + direction * (radius - 22.0f * scale);
                layer.AddBlade(outer, inner, 9.0f * line, WithAlpha(NightColor, 0.8f), WithAlpha(NightColor, 0.8f));
                layer.AddBlade(outer, inner, 5.0f * line, Color.white, AshColor);
            }

            // Two arcs run around it, like the light on the ring of the title screen.
            for (int arc = 0; arc < 2; arc++)
            {
                for (int step = 0; step < 7; step++)
                {
                    float turn = arc * 0.5f + time * 0.22f + step * 0.013f;
                    layer.AddLine(center + EffectGraphic.GetDirection(turn) * (radius - 1.5f * line),
                        center + EffectGraphic.GetDirection(turn + 0.0135f) * (radius - 1.5f * line), 4.5f * line,
                        WithAlpha(Color.white, (step + 1.0f) / 7.0f));
                }
            }
        }

        // ----- Pieces -----

        /// <summary>A flat disc lit from above, in a dark halo so that it stands out on any land.</summary>
        private static void DrawSun(EffectGraphic layer, Vector2 center, float radius, Color color, float alpha)
        {
            const int sides = 40;
            layer.AddDisc(center, radius * 2.1f, WithAlpha(NightColor, 0.95f * alpha), WithAlpha(NightColor, 0.0f), sides);
            layer.AddGlowRing(center, radius, radius * 0.4f, WithAlpha(color, 0.55f * alpha), sides);
            Color high = WithAlpha(Color.Lerp(color, GlowColor, 0.2f), alpha);
            Color low = WithAlpha(Color.Lerp(color, NightColor, 0.62f), alpha);
            Color middle = Color.Lerp(low, high, 0.6f);
            for (int index = 0; index < sides; index++)
            {
                Vector2 from = EffectGraphic.GetDirection((float)index / sides);
                Vector2 to = EffectGraphic.GetDirection((index + 1.0f) / sides);
                layer.AddTriangle(center, center + from * radius, center + to * radius, middle,
                    Color.Lerp(low, high, from.y * 0.6f + 0.6f), Color.Lerp(low, high, to.y * 0.6f + 0.6f));
            }
        }

        /// <summary>The fine ring around the logo, with its four cross marks.</summary>
        private static void DrawSight(EffectGraphic layer, Vector2 center, float radius, float scale, Color color, float turn)
        {
            layer.AddGlowRing(center, radius, 5.0f * scale, WithAlpha(color, color.a * 0.45f));
            layer.AddRing(center, radius + 0.8f * scale, 1.6f * scale, color, 48);
            for (int index = 0; index < 4; index++)
            {
                Vector2 direction = EffectGraphic.GetDirection(index / 4.0f + turn);
                layer.AddBlade(center + direction * (radius - 15.0f * scale), center + direction * (radius + 15.0f * scale),
                    3.6f * scale, WithAlpha(HotColor, color.a), color);
            }
        }

        private static void DrawEmber(EffectGraphic layer, Vector2 center, float size, float alpha)
        {
            layer.AddDisc(center, size * 3.0f, WithAlpha(GlowColor, 0.35f * alpha), WithAlpha(GlowColor, 0.0f), 10);
            layer.AddDisc(center, size, WithAlpha(HotColor, alpha), WithAlpha(EmberColor, alpha), 6);
        }

        /// <summary>Quick at first and then settling, 0-1.</summary>
        public static float EaseOut(float amount)
        {
            float left = 1.0f - Mathf.Clamp01(amount);
            return 1.0f - left * left * left;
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
