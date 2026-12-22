using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>The slanted plate, edge lines and arrow of a <see cref="TitleMenuButton"/>.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TitleMenuButtonGraphic : MaskableGraphic
    {
        /// <summary>How far the top edge leans to the right, as a share of the height.</summary>
        private const float Slant = 0.42f;

        /// <summary>Overlay canvases have no antialiasing, so edges fade out over this width.</summary>
        private const float Feather = 1.5f;

        private static readonly Color PrimaryLeft = new Color(0.86f, 0.09f, 0.13f, 0.96f);
        private static readonly Color PrimaryRight = new Color(0.42f, 0.03f, 0.08f, 0.90f);
        private static readonly Color PrimaryHotLeft = new Color(1.0f, 0.20f, 0.20f, 1.0f);
        private static readonly Color PrimaryHotRight = new Color(0.72f, 0.06f, 0.11f, 1.0f);
        private static readonly Color PlateLeft = new Color(0.045f, 0.05f, 0.095f, 0.90f);
        private static readonly Color PlateRight = new Color(0.045f, 0.05f, 0.095f, 0.62f);
        private static readonly Color PlateHotLeft = new Color(0.62f, 0.05f, 0.10f, 0.95f);
        private static readonly Color PlateHotRight = new Color(0.16f, 0.03f, 0.08f, 0.80f);
        private static readonly Color EdgeColor = new Color(0.80f, 0.82f, 0.92f, 0.26f);
        private static readonly Color EdgeHotColor = new Color(1.0f, 0.42f, 0.38f, 0.95f);
        private static readonly Color AccentColor = new Color(0.90f, 0.12f, 0.16f, 1.0f);

        private bool primary;
        private bool muted;
        private float highlight;

        public void SetStyle(bool isPrimary, bool isMuted)
        {
            primary = isPrimary;
            muted = isMuted;
            SetVerticesDirty();
        }

        /// <param name="amount">0 (at rest) to 1 (fully lit).</param>
        public void SetHighlight(float amount)
        {
            highlight = Mathf.Clamp01(amount);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            Rect rect = GetPixelAdjustedRect();
            float lean = rect.height * Slant;
            var bottomLeft = new Vector2(rect.xMin, rect.yMin);
            var topLeft = new Vector2(rect.xMin + lean, rect.yMax);
            var topRight = new Vector2(rect.xMax, rect.yMax);
            var bottomRight = new Vector2(rect.xMax - lean, rect.yMin);

            float fade = muted ? 0.55f : 1.0f;
            Color left = primary
                ? Color.Lerp(PrimaryLeft, PrimaryHotLeft, highlight)
                : Color.Lerp(PlateLeft, PlateHotLeft, highlight);
            Color right = primary
                ? Color.Lerp(PrimaryRight, PrimaryHotRight, highlight)
                : Color.Lerp(PlateRight, PlateHotRight, highlight);
            AddQuad(vertices, bottomLeft, topLeft, topRight, bottomRight, Fade(left, fade), Fade(left, fade),
                Fade(right, fade), Fade(right, fade));

            Color edge = Fade(Color.Lerp(EdgeColor, EdgeHotColor, primary ? 0.55f + highlight * 0.45f : highlight),
                fade);
            AddLine(vertices, topLeft, topRight, 1.5f, edge);
            AddLine(vertices, bottomLeft, bottomRight, 1.5f, edge);
            AddLine(vertices, bottomRight, topRight, 1.5f, edge);

            Color accent = muted ? Fade(EdgeColor, 0.8f) : (primary ? Color.white : AccentColor);
            AddLine(vertices, bottomLeft, topLeft, 6.0f, accent);

            if (!muted)
            {
                AddArrow(vertices, new Vector2(rect.xMax - lean * 0.5f - 46.0f + highlight * 8.0f, rect.center.y),
                    Fade(Color.white, primary ? 1.0f : 0.45f + highlight * 0.55f));
            }
        }

        private void AddArrow(VertexHelper vertices, Vector2 tip, Color arrowColor)
        {
            const float size = 11.0f;
            AddLine(vertices, tip + new Vector2(-size, size), tip, 3.0f, arrowColor);
            AddLine(vertices, tip + new Vector2(-size, -size), tip, 3.0f, arrowColor);
        }

        /// <summary>A line with soft sides.</summary>
        private void AddLine(VertexHelper vertices, Vector2 from, Vector2 to, float width, Color lineColor)
        {
            Vector2 direction = (to - from).normalized;
            var normal = new Vector2(-direction.y, direction.x);
            Vector2 inner = normal * (width * 0.5f);
            Vector2 outer = normal * (width * 0.5f + Feather);
            Color clear = Fade(lineColor, 0.0f);
            AddQuad(vertices, from - inner, from + inner, to + inner, to - inner, lineColor, lineColor, lineColor,
                lineColor);
            AddQuad(vertices, from + inner, from + outer, to + outer, to + inner, lineColor, clear, clear, lineColor);
            AddQuad(vertices, from - outer, from - inner, to - inner, to - outer, clear, lineColor, lineColor, clear);
        }

        private void AddQuad(VertexHelper vertices, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colorA,
            Color colorB, Color colorC, Color colorD)
        {
            int first = vertices.currentVertCount;
            AddVertex(vertices, a, colorA);
            AddVertex(vertices, b, colorB);
            AddVertex(vertices, c, colorC);
            AddVertex(vertices, d, colorD);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first, first + 2, first + 3);
        }

        private void AddVertex(VertexHelper vertices, Vector2 position, Color vertexColor)
        {
            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = position;
            vertex.color = vertexColor * color;
            vertices.AddVert(vertex);
        }

        private static Color Fade(Color source, float amount)
        {
            source.a *= amount;
            return source;
        }
    }
}
