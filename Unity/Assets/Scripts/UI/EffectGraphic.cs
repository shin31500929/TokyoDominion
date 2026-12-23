using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// A layer for moving effects, drawn anew each frame: <see cref="Clear"/>, add shapes, then
    /// <see cref="Apply"/>. Coordinates are this rect's own units, from its centre.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class EffectGraphic : MaskableGraphic
    {
        /// <summary>A UI mesh can hold 65,000 vertices; shapes beyond this are left out.</summary>
        private const int MaxVertices = 60000;

        private readonly List<Vector2> points = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        public void Clear()
        {
            points.Clear();
            colors.Clear();
            triangles.Clear();
        }

        public void Apply()
        {
            SetVerticesDirty();
        }

        public void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Color shapeColor)
        {
            AddTriangle(a, b, c, shapeColor, shapeColor, shapeColor);
        }

        public void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Color colorA, Color colorB, Color colorC)
        {
            if (points.Count + 3 > MaxVertices)
            {
                return;
            }

            int first = points.Count;
            AddPoint(a, colorA);
            AddPoint(b, colorB);
            AddPoint(c, colorC);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
        }

        /// <summary>A four-cornered shape, corners in order around it.</summary>
        public void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color shapeColor)
        {
            AddTriangle(a, b, c, shapeColor);
            AddTriangle(a, c, d, shapeColor);
        }

        /// <summary>A four-cornered shape, corners in order around it, each with its own colour.</summary>
        public void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colorA, Color colorB, Color colorC,
            Color colorD)
        {
            AddTriangle(a, b, c, colorA, colorB, colorC);
            AddTriangle(a, c, d, colorA, colorC, colorD);
        }

        /// <summary>A cut that is widest in the middle and pointed at both ends; a clear rim makes it glow.</summary>
        public void AddBlade(Vector2 from, Vector2 to, float width, Color middle, Color rim)
        {
            Vector2 center = (from + to) * 0.5f;
            Vector2 side = GetSide(from, to) * (width * 0.5f);
            AddTriangle(from, center + side, center, rim, rim, middle);
            AddTriangle(center + side, to, center, rim, rim, middle);
            AddTriangle(to, center - side, center, rim, rim, middle);
            AddTriangle(center - side, from, center, rim, rim, middle);
        }

        public void AddLine(Vector2 from, Vector2 to, float width, Color shapeColor)
        {
            Vector2 side = GetSide(from, to) * (width * 0.5f);
            AddQuad(from - side, from + side, to + side, to - side, shapeColor);
        }

        /// <summary>A line that narrows to a point at its end.</summary>
        public void AddSpike(Vector2 from, Vector2 to, float width, Color fromColor, Color toColor)
        {
            Vector2 side = GetSide(from, to) * (width * 0.5f);
            AddTriangle(from - side, from + side, to, fromColor, fromColor, toColor);
        }

        /// <summary>A disc shaded from its middle to its rim; a clear rim makes a soft glow.</summary>
        public void AddDisc(Vector2 center, float radius, Color middle, Color rim, int sides = 20)
        {
            for (int index = 0; index < sides; index++)
            {
                AddTriangle(center, center + GetDirection((float)index / sides) * radius,
                    center + GetDirection((index + 1.0f) / sides) * radius, middle, rim, rim);
            }
        }

        public void AddRing(Vector2 center, float radius, float width, Color ringColor, int sides = 32)
        {
            float inner = Mathf.Max(0.0f, radius - width);
            for (int index = 0; index < sides; index++)
            {
                Vector2 from = GetDirection((float)index / sides);
                Vector2 to = GetDirection((index + 1.0f) / sides);
                AddQuad(center + from * inner, center + from * radius, center + to * radius, center + to * inner,
                    ringColor);
            }
        }

        /// <summary>A ring of light, brightest at its radius and clear at both edges.</summary>
        public void AddGlowRing(Vector2 center, float radius, float width, Color ringColor, int sides = 40)
        {
            var clear = new Color(ringColor.r, ringColor.g, ringColor.b, 0.0f);
            float inner = Mathf.Max(0.0f, radius - width);
            float outer = radius + width;
            for (int index = 0; index < sides; index++)
            {
                Vector2 from = GetDirection((float)index / sides);
                Vector2 to = GetDirection((index + 1.0f) / sides);
                AddQuad(center + from * inner, center + from * radius, center + to * radius, center + to * inner,
                    clear, ringColor, ringColor, clear);
                AddQuad(center + from * radius, center + from * outer, center + to * outer, center + to * radius,
                    ringColor, clear, clear, ringColor);
            }
        }

        /// <summary>A star with sharp points, turned by a share of a full circle.</summary>
        public void AddStar(Vector2 center, int spikes, float outer, float inner, float turn, Color middle, Color tip)
        {
            for (int index = 0; index < spikes; index++)
            {
                Vector2 left = center + GetDirection(turn + (index - 0.5f) / spikes) * inner;
                Vector2 right = center + GetDirection(turn + (index + 0.5f) / spikes) * inner;
                AddTriangle(center, left, right, middle);
                AddTriangle(left, center + GetDirection(turn + (float)index / spikes) * outer, right, middle, tip,
                    middle);
            }
        }

        /// <summary>The direction at a share (0-1) of a full circle, clockwise from the top.</summary>
        public static Vector2 GetDirection(float turn)
        {
            float angle = turn * Mathf.PI * 2.0f;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            UIVertex vertex = UIVertex.simpleVert;
            for (int index = 0; index < points.Count; index++)
            {
                vertex.position = points[index];
                vertex.color = colors[index] * color;
                vertices.AddVert(vertex);
            }

            for (int index = 0; index < triangles.Count; index += 3)
            {
                vertices.AddTriangle(triangles[index], triangles[index + 1], triangles[index + 2]);
            }
        }

        private void AddPoint(Vector2 point, Color pointColor)
        {
            points.Add(point);
            colors.Add(pointColor);
        }

        private static Vector2 GetSide(Vector2 from, Vector2 to)
        {
            Vector2 direction = (to - from).normalized;
            return new Vector2(-direction.y, direction.x);
        }
    }
}
