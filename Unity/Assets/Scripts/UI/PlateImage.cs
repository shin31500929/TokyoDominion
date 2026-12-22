using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    internal enum PlateStyle
    {
        /// <summary>A large surface with a red mark along its cut corner.</summary>
        Panel,

        /// <summary>A plain surface inside a panel.</summary>
        Card,

        /// <summary>Lit from the left, with a brighter edge.</summary>
        Button,

        /// <summary>Only the edge, to lay over something else.</summary>
        Frame,
    }

    /// <summary>
    /// A surface with its top left and bottom right corners cut off, like the letters of the logo.
    /// It is an <see cref="Image"/>, so its colour is set in the usual way.
    /// </summary>
    internal sealed class PlateImage : Image
    {
        private const float PanelCut = 20.0f;
        private const float SmallCut = 13.0f;
        private const float MarkLength = 90.0f;

        private static readonly Color EdgeLight = new Color(0.72f, 0.75f, 0.92f);

        private readonly Vector2[] corners = new Vector2[6];
        private PlateStyle style;

        public PlateStyle Style
        {
            get => style;
            set
            {
                style = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            Rect rect = GetPixelAdjustedRect();
            bool large = style == PlateStyle.Panel || style == PlateStyle.Frame;
            float cut = Mathf.Min(large ? PanelCut : SmallCut, Mathf.Min(rect.width, rect.height) * 0.3f);

            corners[0] = new Vector2(rect.xMin, rect.yMin);
            corners[1] = new Vector2(rect.xMin, rect.yMax - cut);
            corners[2] = new Vector2(rect.xMin + cut, rect.yMax);
            corners[3] = new Vector2(rect.xMax, rect.yMax);
            corners[4] = new Vector2(rect.xMax, rect.yMin + cut);
            corners[5] = new Vector2(rect.xMax - cut, rect.yMin);

            if (style != PlateStyle.Frame)
            {
                AddFill(vertices, rect);
            }

            AddEdge(vertices);
            if (large)
            {
                float length = Mathf.Min(MarkLength, rect.width * 0.25f);
                PlateMesh.AddLine(vertices, corners[1], corners[2], 3.0f, UITheme.Primary);
                PlateMesh.AddLine(vertices, corners[2], corners[2] + new Vector2(length, 0.0f), 3.0f, UITheme.Primary);
            }
        }

        private void AddFill(VertexHelper vertices, Rect rect)
        {
            int first = vertices.currentVertCount;
            foreach (Vector2 corner in corners)
            {
                Color shade = color;
                if (style == PlateStyle.Button)
                {
                    float across = (corner.x - rect.xMin) / Mathf.Max(1.0f, rect.width);
                    shade = Color.Lerp(Color.Lerp(color, Color.white, 0.07f), Color.Lerp(color, Color.black, 0.38f),
                        across);
                    shade.a = color.a;
                }

                PlateMesh.AddVertex(vertices, corner, shade);
            }

            for (int index = 1; index + 1 < corners.Length; index++)
            {
                vertices.AddTriangle(first, first + index, first + index + 1);
            }
        }

        private void AddEdge(VertexHelper vertices)
        {
            Color edge = style == PlateStyle.Button
                ? PlateMesh.Fade(Color.Lerp(color, EdgeLight, 0.42f), 0.85f)
                : PlateMesh.Fade(EdgeLight, style == PlateStyle.Card ? 0.13f : 0.20f);
            for (int index = 0; index < corners.Length; index++)
            {
                PlateMesh.AddLine(vertices, corners[index], corners[(index + 1) % corners.Length], 1.0f, edge);
            }
        }
    }
}
