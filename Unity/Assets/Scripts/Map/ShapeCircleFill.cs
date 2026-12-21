using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.Map
{
    /// <summary>
    /// Fills the part of a municipality that lies within a circle, by cutting the shape's triangles
    /// along the circle.
    /// </summary>
    internal static class ShapeCircleFill
    {
        /// <summary>The circle is cut as a polygon with this many sides.</summary>
        private const int Sides = 32;

        private static readonly Vector2[] Normals = CreateNormals();
        private static List<Vector2> polygon = new List<Vector2>();
        private static List<Vector2> clipped = new List<Vector2>();

        /// <param name="center">Centre in the graphic's local units.</param>
        /// <param name="radius">Radius in the graphic's local units.</param>
        public static void Add(VertexHelper vh, MunicipalityShape shape, MunicipalityShapeGraphic graphic,
            Vector2 center, float radius, Color color)
        {
            if (radius <= 0.0f)
            {
                return;
            }

            UIVertex vertex = UIVertex.simpleVert;
            vertex.color = color;
            int[] triangles = shape.Triangles;
            for (int index = 0; index + 2 < triangles.Length; index += 3)
            {
                polygon.Clear();
                for (int corner = 0; corner < 3; corner++)
                {
                    polygon.Add(graphic.MapToLocal(shape.GetVertex(triangles[index + corner])) - center);
                }

                for (int side = 0; side < Sides && polygon.Count > 0; side++)
                {
                    Clip(Normals[side], radius);
                }

                if (polygon.Count < 3)
                {
                    continue;
                }

                int first = vh.currentVertCount;
                foreach (Vector2 point in polygon)
                {
                    vertex.position = point + center;
                    vh.AddVert(vertex);
                }

                for (int corner = 1; corner + 1 < polygon.Count; corner++)
                {
                    vh.AddTriangle(first, first + corner, first + corner + 1);
                }
            }
        }

        /// <summary>Keeps the part of the polygon on the inner side of one side of the circle.</summary>
        private static void Clip(Vector2 normal, float distance)
        {
            clipped.Clear();
            for (int index = 0; index < polygon.Count; index++)
            {
                Vector2 from = polygon[index];
                Vector2 to = polygon[(index + 1) % polygon.Count];
                float fromOutside = Vector2.Dot(from, normal) - distance;
                float toOutside = Vector2.Dot(to, normal) - distance;
                if (fromOutside <= 0.0f)
                {
                    clipped.Add(from);
                }

                if (fromOutside <= 0.0f != toOutside <= 0.0f)
                {
                    clipped.Add(Vector2.Lerp(from, to, fromOutside / (fromOutside - toOutside)));
                }
            }

            (polygon, clipped) = (clipped, polygon);
        }

        private static Vector2[] CreateNormals()
        {
            var normals = new Vector2[Sides];
            for (int side = 0; side < Sides; side++)
            {
                float angle = side * Mathf.PI * 2.0f / Sides;
                normals[side] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            return normals;
        }
    }
}
