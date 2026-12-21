using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TokyoDominion.Map
{
    /// <summary>
    /// Draws one municipality's land and outline in a UI canvas. Only taps on the land itself
    /// hit it, so neighbouring municipalities can overlap in their rectangles.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MunicipalityShapeGraphic : MaskableGraphic, ICanvasRaycastFilter, IPointerClickHandler
    {
        private MunicipalityShape shape;
        private Vector2 mapCenter;
        private float pixelsPerKm = 1.0f;
        private Color fillColor = Color.gray;
        private Color outlineColor = Color.black;
        private float outlineWidth = 1.0f;

        // Effects for the invasion animation, drawn over the style above.
        private Color flashColor = Color.white;
        private float flashAmount;
        private bool isRevealing;
        private Color previousFill;
        private Vector2 revealCenter;
        private float revealRadius;
        private float revealEdge;

        public event Action<string> Clicked;

        public MunicipalityShape Shape => shape;
        public string MunicipalityId => shape?.Id;
        public Color FillColor => fillColor;

        /// <summary>
        /// Places the shape so that <paramref name="center"/> (map km) sits at this rect's pivot,
        /// at <paramref name="scale"/> canvas units per km.
        /// </summary>
        public void Setup(MunicipalityShape municipalityShape, Vector2 center, float scale)
        {
            shape = municipalityShape;
            mapCenter = center;
            pixelsPerKm = Mathf.Max(0.0001f, scale);
            SetVerticesDirty();
        }

        /// <param name="width">Outline width in this graphic's local units.</param>
        public void SetStyle(Color fill, Color outline, float width)
        {
            if (fill == fillColor && outline == outlineColor && Mathf.Approximately(width, outlineWidth))
            {
                return;
            }

            fillColor = fill;
            outlineColor = outline;
            outlineWidth = Mathf.Max(0.0f, width);
            SetVerticesDirty();
        }

        /// <summary>Tints the land towards a colour, 0 (not at all) to 1.</summary>
        public void SetFlash(Color flash, float amount)
        {
            flashColor = flash;
            flashAmount = Mathf.Clamp01(amount);
            SetVerticesDirty();
        }

        /// <summary>
        /// Shows the fill colour only within a circle, and <paramref name="previous"/> outside it, so
        /// that a new colour can spread over the land. The circle has a bright edge.
        /// </summary>
        /// <param name="center">Centre of the circle in map km.</param>
        /// <param name="radius">Radius in km.</param>
        /// <param name="edge">Width of the bright edge in km.</param>
        public void SetReveal(Color previous, Vector2 center, float radius, float edge)
        {
            isRevealing = true;
            previousFill = previous;
            revealCenter = center;
            revealRadius = Mathf.Max(0.0f, radius);
            revealEdge = Mathf.Max(0.0f, edge);
            SetVerticesDirty();
        }

        /// <summary>Ends the flash and the spreading colour, leaving the plain style.</summary>
        public void ClearEffects()
        {
            if (!isRevealing && flashAmount <= 0.0f)
            {
                return;
            }

            isRevealing = false;
            flashAmount = 0.0f;
            SetVerticesDirty();
        }

        public Vector2 MapToLocal(Vector2 mapPoint)
        {
            return (mapPoint - mapCenter) * pixelsPerKm;
        }

        public Vector2 LocalToMap(Vector2 localPoint)
        {
            return localPoint / pixelsPerKm + mapCenter;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (shape == null)
            {
                return;
            }

            UIVertex vertex = UIVertex.simpleVert;
            vertex.color = Color.Lerp(isRevealing ? previousFill : fillColor, flashColor, flashAmount);
            int vertexCount = shape.VertexCount;
            for (int index = 0; index < vertexCount; index++)
            {
                vertex.position = MapToLocal(shape.GetVertex(index));
                vh.AddVert(vertex);
            }

            int[] triangles = shape.Triangles;
            for (int index = 0; index + 2 < triangles.Length; index += 3)
            {
                vh.AddTriangle(triangles[index], triangles[index + 1], triangles[index + 2]);
            }

            if (isRevealing)
            {
                Vector2 center = MapToLocal(revealCenter);
                ShapeCircleFill.Add(vh, shape, this, center, (revealRadius + revealEdge) * pixelsPerKm,
                    Color.Lerp(fillColor, Color.white, 0.7f));
                ShapeCircleFill.Add(vh, shape, this, center, revealRadius * pixelsPerKm, fillColor);
            }

            if (outlineWidth <= 0.0f || outlineColor.a <= 0.0f)
            {
                return;
            }

            float halfWidth = outlineWidth * 0.5f;
            vertex.color = outlineColor;
            foreach (MapOutline outline in shape.Outlines)
            {
                int pointCount = outline.PointCount;
                for (int index = 0; index < pointCount; index++)
                {
                    Vector2 start = MapToLocal(outline.GetPoint(index));
                    Vector2 end = MapToLocal(outline.GetPoint((index + 1) % pointCount));
                    AddSegment(vh, ref vertex, start, end, halfWidth);
                }
            }
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (shape == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera,
                    out Vector2 localPoint))
            {
                return false;
            }

            return shape.ContainsPoint(LocalToMap(localPoint));
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (shape != null && eventData.button == PointerEventData.InputButton.Left)
            {
                Clicked?.Invoke(shape.Id);
            }
        }

        private static void AddSegment(VertexHelper vh, ref UIVertex vertex, Vector2 start, Vector2 end,
            float halfWidth)
        {
            Vector2 direction = end - start;
            float length = direction.magnitude;
            if (length <= 0.0001f)
            {
                return;
            }

            direction /= length;
            // Extend each end by half the width so that the corners between segments are filled.
            Vector2 along = direction * halfWidth;
            Vector2 normal = new Vector2(-direction.y, direction.x) * halfWidth;
            start -= along;
            end += along;

            int first = vh.currentVertCount;
            vertex.position = start + normal;
            vh.AddVert(vertex);
            vertex.position = start - normal;
            vh.AddVert(vertex);
            vertex.position = end - normal;
            vh.AddVert(vertex);
            vertex.position = end + normal;
            vh.AddVert(vertex);
            vh.AddTriangle(first, first + 1, first + 2);
            vh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
