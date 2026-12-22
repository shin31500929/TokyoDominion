using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// Mesh pieces for the angular plates of the interface. Overlay canvases have no antialiasing,
    /// so lines fade out softly at their sides.
    /// </summary>
    internal static class PlateMesh
    {
        private const float Feather = 1.5f;

        public static void AddLine(VertexHelper vertices, Vector2 from, Vector2 to, float width, Color color)
        {
            Vector2 direction = (to - from).normalized;
            var normal = new Vector2(-direction.y, direction.x);
            Vector2 inner = normal * (width * 0.5f);
            Vector2 outer = normal * (width * 0.5f + Feather);
            Color clear = Fade(color, 0.0f);
            AddQuad(vertices, from - inner, from + inner, to + inner, to - inner, color, color, color, color);
            AddQuad(vertices, from + inner, from + outer, to + outer, to + inner, color, clear, clear, color);
            AddQuad(vertices, from - outer, from - inner, to - inner, to - outer, clear, color, color, clear);
        }

        /// <summary>A four-cornered shape, corners in order around it, each with its own colour.</summary>
        public static void AddQuad(VertexHelper vertices, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colorA,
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

        public static void AddVertex(VertexHelper vertices, Vector2 position, Color color)
        {
            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = position;
            vertex.color = color;
            vertices.AddVert(vertex);
        }

        public static Color Fade(Color color, float amount)
        {
            color.a *= amount;
            return color;
        }
    }
}
