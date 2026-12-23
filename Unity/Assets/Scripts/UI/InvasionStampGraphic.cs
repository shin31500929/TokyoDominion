using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>The slanted plate of an <see cref="InvasionStamp"/>: red for a win, night for a loss.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class InvasionStampGraphic : MaskableGraphic
    {
        /// <summary>How far the top edge leans to the right, as a share of the height.</summary>
        private const float Slant = 0.42f;

        /// <summary>The fine lines on both sides, like those beside TOKYO in the logo.</summary>
        private const float WingLength = 110.0f;
        private const float GlintWidth = 70.0f;

        private static readonly Color WonLeft = new Color(0.88f, 0.09f, 0.13f, 0.98f);
        private static readonly Color WonRight = new Color(0.42f, 0.03f, 0.08f, 0.96f);
        private static readonly Color LostLeft = new Color(0.045f, 0.05f, 0.095f, 0.97f);
        private static readonly Color LostRight = new Color(0.020f, 0.022f, 0.050f, 0.95f);
        private static readonly Color WonEdge = new Color(1.0f, 0.62f, 0.58f, 0.75f);
        private static readonly Color LostEdge = new Color(0.80f, 0.82f, 0.92f, 0.32f);
        private static readonly Color Shadow = new Color(0.0f, 0.0f, 0.012f, 0.62f);

        private bool isWin;
        private float open;
        private float glint;
        private float fade;

        public void SetStyle(bool playerWon)
        {
            isWin = playerWon;
            SetVerticesDirty();
        }

        /// <param name="openAmount">How much of the plate is there, from the left, 0-1.</param>
        /// <param name="glintAmount">How far the light has run over it, 0-1.</param>
        /// <param name="alpha">The opacity of all of it.</param>
        public void SetProgress(float openAmount, float glintAmount, float alpha)
        {
            open = openAmount;
            glint = glintAmount;
            fade = alpha;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (open <= 0.0f || fade <= 0.0f)
            {
                return;
            }

            Rect rect = GetPixelAdjustedRect();
            float lean = rect.height * Slant;
            float width = (rect.width - lean) * open;
            var up = new Vector2(lean, rect.height);
            var bottomLeft = new Vector2(rect.xMin, rect.yMin);
            Vector2 topLeft = bottomLeft + up;
            Vector2 bottomRight = bottomLeft + new Vector2(width, 0.0f);
            Vector2 topRight = bottomRight + up;

            var drop = new Vector2(9.0f, -9.0f);
            Color shadow = PlateMesh.Fade(Shadow, fade);
            PlateMesh.AddQuad(vertices, bottomLeft + drop, topLeft + drop, topRight + drop, bottomRight + drop, shadow,
                shadow, shadow, shadow);

            Color left = PlateMesh.Fade(isWin ? WonLeft : LostLeft, fade);
            Color right = PlateMesh.Fade(isWin ? WonRight : LostRight, fade);
            PlateMesh.AddQuad(vertices, bottomLeft, topLeft, topRight, bottomRight, left, left, right, right);
            AddGlint(vertices, bottomLeft, width, up);

            Color edge = PlateMesh.Fade(isWin ? WonEdge : LostEdge, fade);
            PlateMesh.AddLine(vertices, topLeft, topRight, 1.5f, edge);
            PlateMesh.AddLine(vertices, bottomLeft, bottomRight, 1.5f, edge);
            PlateMesh.AddLine(vertices, bottomRight, topRight, 1.5f, edge);
            PlateMesh.AddLine(vertices, bottomLeft, topLeft, 7.0f,
                PlateMesh.Fade(isWin ? Color.white : UITheme.Primary, fade));

            Color wing = PlateMesh.Fade(isWin ? Color.white : UITheme.Primary, 0.85f * fade);
            AddWing(vertices, (bottomLeft + topLeft) * 0.5f, -1.0f, wing);
            AddWing(vertices, (bottomRight + topRight) * 0.5f, 1.0f, wing);
        }

        /// <summary>The light that runs over the plate once, at the plate's own slant.</summary>
        private void AddGlint(VertexHelper vertices, Vector2 bottomLeft, float width, Vector2 up)
        {
            if (glint <= 0.0f || glint >= 1.0f)
            {
                return;
            }

            float center = (width + GlintWidth * 2.0f) * glint - GlintWidth;
            float from = Mathf.Clamp(center - GlintWidth, 0.0f, width);
            float middle = Mathf.Clamp(center, 0.0f, width);
            float to = Mathf.Clamp(center + GlintWidth, 0.0f, width);
            Color light = PlateMesh.Fade(Color.white, (isWin ? 0.55f : 0.22f) * fade);
            Color clear = PlateMesh.Fade(light, 0.0f);
            Vector2 a = bottomLeft + new Vector2(from, 0.0f);
            Vector2 b = bottomLeft + new Vector2(middle, 0.0f);
            Vector2 c = bottomLeft + new Vector2(to, 0.0f);
            PlateMesh.AddQuad(vertices, a, a + up, b + up, b, clear, clear, light, light);
            PlateMesh.AddQuad(vertices, b, b + up, c + up, c, light, light, clear, clear);
        }

        private void AddWing(VertexHelper vertices, Vector2 start, float direction, Color wingColor)
        {
            Vector2 from = start + new Vector2(12.0f * direction, 0.0f);
            Vector2 to = from + new Vector2(WingLength * open * direction, 0.0f);
            var half = new Vector2(0.0f, 1.5f);
            Color clear = PlateMesh.Fade(wingColor, 0.0f);
            PlateMesh.AddQuad(vertices, from - half, from + half, to + half, to - half, wingColor, wingColor, clear,
                clear);
        }
    }
}
