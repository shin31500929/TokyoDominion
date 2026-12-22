using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>One coloured slice of the wheel. Positions run clockwise from the top, 0 to 1.</summary>
    internal readonly struct WheelSlice
    {
        public WheelSlice(float start, float end, Color color)
        {
            Start = start;
            End = end;
            Color = color;
        }

        public float Start { get; }
        public float End { get; }
        public Color Color { get; }
    }

    /// <summary>Draws a roulette wheel: the slices, thin lines between them, a rim and a hub.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class RouletteWheelGraphic : MaskableGraphic
    {
        private static readonly Color RimColor = new Color(0.80f, 0.82f, 0.90f);
        private static readonly Color HubColor = new Color(0.030f, 0.034f, 0.070f);
        private static readonly Color LineColor = new Color(0.030f, 0.034f, 0.070f);

        private const float RimWidth = 12.0f;
        private const float HubShare = 0.36f;
        private const float LineWidth = 3.0f;

        /// <summary>Arc of each quad: about 3 degrees, which looks round at this size.</summary>
        private const float ArcStep = 1.0f / 120.0f;

        private readonly List<WheelSlice> slices = new List<WheelSlice>();

        public void SetSlices(IEnumerable<WheelSlice> newSlices)
        {
            slices.Clear();
            slices.AddRange(newSlices);
            SetVerticesDirty();
        }

        /// <summary>The direction of a position on the wheel, from the centre.</summary>
        public static Vector2 GetDirection(float position)
        {
            float angle = position * Mathf.PI * 2.0f;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            float outer = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;
            float inner = outer - RimWidth;
            float hub = outer * HubShare;

            AddRing(vertices, 0.0f, 1.0f, inner, outer, RimColor);
            foreach (WheelSlice slice in slices)
            {
                AddRing(vertices, slice.Start, slice.End, hub, inner, slice.Color);
            }

            foreach (WheelSlice slice in slices)
            {
                AddLine(vertices, slice.Start, hub, inner);
            }

            AddRing(vertices, 0.0f, 1.0f, hub, hub + RimWidth * 0.5f, RimColor);
            AddRing(vertices, 0.0f, 1.0f, 0.0f, hub, HubColor);
        }

        private void AddRing(VertexHelper vertices, float start, float end, float inner, float outer, Color ringColor)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt((end - start) / ArcStep));
            for (int step = 0; step < steps; step++)
            {
                Vector2 from = GetDirection(Mathf.Lerp(start, end, (float)step / steps));
                Vector2 to = GetDirection(Mathf.Lerp(start, end, (float)(step + 1) / steps));
                AddQuad(vertices, from * inner, from * outer, to * outer, to * inner, ringColor);
            }
        }

        private void AddLine(VertexHelper vertices, float position, float inner, float outer)
        {
            Vector2 direction = GetDirection(position);
            Vector2 side = new Vector2(direction.y, -direction.x) * (LineWidth * 0.5f);
            AddQuad(vertices, direction * inner - side, direction * outer - side, direction * outer + side,
                direction * inner + side, LineColor);
        }

        private void AddQuad(VertexHelper vertices, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color quadColor)
        {
            int first = vertices.currentVertCount;
            Color32 vertexColor = quadColor * color;
            vertices.AddVert(a, vertexColor, Vector2.zero);
            vertices.AddVert(b, vertexColor, Vector2.zero);
            vertices.AddVert(c, vertexColor, Vector2.zero);
            vertices.AddVert(d, vertexColor, Vector2.zero);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first, first + 2, first + 3);
        }
    }
}
