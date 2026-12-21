using System;
using System.Collections.Generic;
using TokyoDominion.Municipality;
using UnityEngine;

namespace TokyoDominion.Map
{
    [Serializable]
    public sealed class MapBounds
    {
        [SerializeField] private float xMin;
        [SerializeField] private float yMin;
        [SerializeField] private float xMax;
        [SerializeField] private float yMax;

        public float XMin => xMin;
        public float YMin => yMin;
        public float XMax => xMax;
        public float YMax => yMax;
        public float Width => xMax - xMin;
        public float Height => yMax - yMin;
        public Vector2 Center => new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
        public bool IsValid => xMax > xMin && yMax > yMin;

        public bool Contains(Vector2 point)
        {
            return point.x >= xMin && point.x <= xMax && point.y >= yMin && point.y <= yMax;
        }
    }

    [Serializable]
    public sealed class MapOutline
    {
        [SerializeField] private float[] points;

        /// <summary>Closed ring as x0, y0, x1, y1, ... (the last point connects back to the first).</summary>
        public float[] Points => points;
        public int PointCount => points == null ? 0 : points.Length / 2;

        public Vector2 GetPoint(int index)
        {
            return new Vector2(points[index * 2], points[index * 2 + 1]);
        }
    }

    /// <summary>
    /// The outline of one municipality in map kilometres (x east, y north), already split into
    /// triangles. Mainland shapes share one frame; each island municipality has its own frame.
    /// </summary>
    [Serializable]
    public sealed class MunicipalityShape
    {
        public const string AreaMainland = "mainland";
        public const string AreaIslands = "islands";

        [SerializeField] private string id;
        [SerializeField] private string code;
        [SerializeField] private string area;
        [SerializeField] private float labelX;
        [SerializeField] private float labelY;
        [SerializeField] private MapBounds bounds;
        [SerializeField] private float areaKm2;
        [SerializeField] private float[] vertices;
        [SerializeField] private int[] triangles;
        [SerializeField] private List<MapOutline> outlines;

        public string Id => id;
        public string Code => code;
        public string Area => area;
        public bool IsMainland => area == AreaMainland;
        public bool IsIslands => area == AreaIslands;
        public Vector2 LabelPoint => new Vector2(labelX, labelY);
        public MapBounds Bounds => bounds;

        /// <summary>Drawn land area in km² (small rocks and distant islands left out).</summary>
        public float AreaKm2 => areaKm2;

        public int VertexCount => vertices == null ? 0 : vertices.Length / 2;
        public int[] Triangles => triangles;
        public IReadOnlyList<MapOutline> Outlines => outlines;

        public Vector2 GetVertex(int index)
        {
            return new Vector2(vertices[index * 2], vertices[index * 2 + 1]);
        }

        /// <summary>True when the map point lies on this municipality's land.</summary>
        public bool ContainsPoint(Vector2 point)
        {
            if (!bounds.Contains(point))
            {
                return false;
            }

            for (int index = 0; index + 2 < triangles.Length; index += 3)
            {
                if (IsInTriangle(point, GetVertex(triangles[index]), GetVertex(triangles[index + 1]),
                        GetVertex(triangles[index + 2])))
                {
                    return true;
                }
            }

            return false;
        }

        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                error = "Map shape must have an id.";
                return false;
            }

            if (area != AreaMainland && area != AreaIslands)
            {
                error = $"Map shape '{id}' has unknown area '{area}'.";
                return false;
            }

            if (bounds == null || !bounds.IsValid)
            {
                error = $"Map shape '{id}' has invalid bounds.";
                return false;
            }

            if (vertices == null || vertices.Length < 6 || vertices.Length % 2 != 0)
            {
                error = $"Map shape '{id}' must have at least 3 vertices as x, y pairs.";
                return false;
            }

            if (triangles == null || triangles.Length < 3 || triangles.Length % 3 != 0)
            {
                error = $"Map shape '{id}' must have whole triangles.";
                return false;
            }

            int vertexCount = VertexCount;
            foreach (int index in triangles)
            {
                if (index < 0 || index >= vertexCount)
                {
                    error = $"Map shape '{id}' has triangle index {index} outside its {vertexCount} vertices.";
                    return false;
                }
            }

            if (outlines == null || outlines.Count == 0)
            {
                error = $"Map shape '{id}' must have an outline.";
                return false;
            }

            foreach (MapOutline outline in outlines)
            {
                if (outline == null || outline.Points == null || outline.Points.Length < 6 ||
                    outline.Points.Length % 2 != 0)
                {
                    error = $"Map shape '{id}' has an outline with fewer than 3 points.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        private static bool IsInTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
        {
            float first = Cross(b - a, point - a);
            float second = Cross(c - b, point - b);
            float third = Cross(a - c, point - c);
            bool hasNegative = first < 0.0f || second < 0.0f || third < 0.0f;
            bool hasPositive = first > 0.0f || second > 0.0f || third > 0.0f;
            return !(hasNegative && hasPositive);
        }

        private static float Cross(Vector2 first, Vector2 second)
        {
            return first.x * second.y - first.y * second.x;
        }
    }

    [Serializable]
    internal sealed class MapShapeCatalog
    {
        [SerializeField] private string source;
        [SerializeField] private string unit;
        [SerializeField] private MapBounds mainlandBounds;
        [SerializeField] private List<MunicipalityShape> shapes;

        public string Source => source;
        public string Unit => unit;
        public MapBounds MainlandBounds => mainlandBounds;
        public List<MunicipalityShape> Shapes => shapes;
    }

    /// <summary>
    /// Map shapes of every municipality, made from the official administrative boundaries.
    /// </summary>
    public sealed class MunicipalityMapShapes
    {
        private const string ExpectedUnit = "km";

        private readonly List<MunicipalityShape> shapes = new List<MunicipalityShape>();
        private readonly Dictionary<string, MunicipalityShape> shapesById =
            new Dictionary<string, MunicipalityShape>(StringComparer.Ordinal);

        public IReadOnlyList<MunicipalityShape> AllShapes => shapes.AsReadOnly();
        public int Count => shapes.Count;
        public string Source { get; private set; }
        public MapBounds MainlandBounds { get; private set; }

        /// <summary>
        /// Loads shapes and checks them against the loaded municipalities: one shape per
        /// municipality, matching code, and islands drawn apart from the mainland.
        /// </summary>
        public bool LoadFromJson(string json, MunicipalityManager municipalities, out string error)
        {
            shapes.Clear();
            shapesById.Clear();
            Source = null;
            MainlandBounds = null;

            if (municipalities == null || municipalities.Count == 0)
            {
                error = "Municipalities must be loaded before map shapes.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Map shape JSON is empty.";
                return false;
            }

            MapShapeCatalog catalog;
            try
            {
                catalog = JsonUtility.FromJson<MapShapeCatalog>(json);
            }
            catch (ArgumentException exception)
            {
                error = $"Map shape JSON could not be parsed: {exception.Message}";
                return false;
            }

            if (catalog == null || catalog.Shapes == null || catalog.Shapes.Count == 0)
            {
                error = "Map shape JSON must contain a non-empty 'shapes' array.";
                return false;
            }

            if (catalog.Unit != ExpectedUnit)
            {
                error = $"Map shapes must be in '{ExpectedUnit}', not '{catalog.Unit}'.";
                return false;
            }

            if (catalog.MainlandBounds == null || !catalog.MainlandBounds.IsValid)
            {
                error = "Map shape JSON must have valid mainlandBounds.";
                return false;
            }

            var loaded = new Dictionary<string, MunicipalityShape>(StringComparer.Ordinal);
            foreach (MunicipalityShape shape in catalog.Shapes)
            {
                if (shape == null)
                {
                    error = "Map shape entry is empty.";
                    return false;
                }

                if (!shape.IsValid(out error))
                {
                    return false;
                }

                if (!municipalities.TryGetById(shape.Id, out MunicipalityData municipality))
                {
                    error = $"Map shape '{shape.Id}' does not match any municipality.";
                    return false;
                }

                if (shape.Code != municipality.Code)
                {
                    error = $"Map shape '{shape.Id}' has code {shape.Code}, municipality has {municipality.Code}.";
                    return false;
                }

                bool isIsland = municipality.Region == MunicipalityData.RegionIslands;
                if (shape.IsIslands != isIsland)
                {
                    error = $"Map shape '{shape.Id}' is in area '{shape.Area}' but the municipality is in region '{municipality.Region}'.";
                    return false;
                }

                if (loaded.ContainsKey(shape.Id))
                {
                    error = $"Duplicate map shape '{shape.Id}'.";
                    return false;
                }

                loaded.Add(shape.Id, shape);
            }

            foreach (MunicipalityData municipality in municipalities.AllMunicipalities)
            {
                if (!loaded.ContainsKey(municipality.Id))
                {
                    error = $"Municipality '{municipality.Id}' has no map shape.";
                    return false;
                }
            }

            foreach (MunicipalityData municipality in municipalities.AllMunicipalities)
            {
                MunicipalityShape shape = loaded[municipality.Id];
                shapes.Add(shape);
                shapesById.Add(shape.Id, shape);
            }

            Source = catalog.Source;
            MainlandBounds = catalog.MainlandBounds;
            error = null;
            return true;
        }

        public bool TryGetShape(string municipalityId, out MunicipalityShape shape)
        {
            if (municipalityId == null)
            {
                shape = null;
                return false;
            }

            return shapesById.TryGetValue(municipalityId, out shape);
        }

        public List<MunicipalityShape> GetByArea(string area)
        {
            return shapes.FindAll(shape => shape.Area == area);
        }
    }
}
