using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Map;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>What the mainland map shows: the content point in the middle, and the zoom.</summary>
    internal readonly struct MapCamera
    {
        public MapCamera(Vector2 center, float zoom)
        {
            Center = center;
            Zoom = zoom;
        }

        public Vector2 Center { get; }
        public float Zoom { get; }

        public bool IsSameAs(MapCamera other)
        {
            return Mathf.Approximately(Zoom, other.Zoom) && (Center - other.Center).sqrMagnitude < 1.0f;
        }

        public static MapCamera Lerp(MapCamera from, MapCamera to, float amount)
        {
            return new MapCamera(Vector2.Lerp(from.Center, to.Center, amount), Mathf.Lerp(from.Zoom, to.Zoom, amount));
        }
    }

    /// <summary>
    /// The map of Tokyo on the game screen: the mainland (wards and Tama) to scale with pan
    /// and zoom, and the 9 island municipalities in a strip below, each at its own scale.
    /// Municipalities are coloured by the faction that rules them and can be tapped; enemy
    /// territories that the player can attack have a teal outline, allies a green one and factions
    /// with a non-aggression pact a yellow one.
    /// </summary>
    public sealed class TokyoMapView : MonoBehaviour
    {
        public static readonly Color SeaColor = new Color(0.05f, 0.09f, 0.15f);
        public static readonly Color PlayerColor = ScreenUIFactory.HighlightColor;
        public static readonly Color LandNeighborColor = ScreenUIFactory.AccentColor;
        public static readonly Color SeaNeighborColor = new Color(0.40f, 0.50f, 0.90f);
        public static readonly Color OtherColor = new Color(0.25f, 0.32f, 0.43f);
        public static readonly Color AttackableBorderColor = new Color(0.35f, 0.90f, 0.95f);

        public static readonly Color AllyBorderColor = new Color(0.45f, 0.95f, 0.45f);
        public static readonly Color NonAggressionBorderColor = new Color(0.98f, 0.86f, 0.35f);

        /// <summary>Colours of the other factions once they rule two or more municipalities.</summary>
        private static readonly Color[] FactionPalette =
        {
            new Color(0.72f, 0.30f, 0.34f),
            new Color(0.30f, 0.55f, 0.82f),
            new Color(0.38f, 0.66f, 0.38f),
            new Color(0.62f, 0.42f, 0.78f),
            new Color(0.80f, 0.72f, 0.30f),
            new Color(0.25f, 0.65f, 0.62f),
            new Color(0.82f, 0.45f, 0.62f),
            new Color(0.55f, 0.48f, 0.30f),
            new Color(0.45f, 0.40f, 0.85f),
            new Color(0.66f, 0.62f, 0.58f),
            new Color(0.85f, 0.40f, 0.20f),
            new Color(0.30f, 0.45f, 0.55f),
        };

        private static readonly Color BorderColor = new Color(0.04f, 0.06f, 0.10f);
        private static readonly Color SelectedBorderColor = Color.white;
        private static readonly Color IslandCellColor = new Color(0.08f, 0.12f, 0.19f);
        private static readonly Color SelectedIslandCellColor = new Color(0.17f, 0.24f, 0.35f);

        private const float MapPadding = 24.0f;
        private const float MaxZoom = 10.0f;
        private const float BorderWidth = 1.5f;
        private const float SelectedBorderWidth = 4.5f;
        private const float IslandBorderWidth = 1.0f;
        private const float IslandStripHeight = 200.0f;
        private const float IslandCaptionHeight = 30.0f;
        private const float SectionGap = 12.0f;
        private const int LabelFontSize = 22;
        private const float FocusShapeSize = 280.0f;

        /// <summary>How much of the map the two sides of a battle fill in the close view.</summary>
        private const float BattleViewShare = 0.62f;
        private const float BattleViewDrop = 60.0f;
        private const float MaxBattleZoom = 5.0f;

        private readonly Dictionary<string, MunicipalityShapeGraphic> graphics =
            new Dictionary<string, MunicipalityShapeGraphic>(StringComparer.Ordinal);
        private readonly Dictionary<string, Text> labels = new Dictionary<string, Text>(StringComparer.Ordinal);
        private readonly Dictionary<string, Image> islandCells = new Dictionary<string, Image>(StringComparer.Ordinal);
        private readonly Dictionary<string, Color> fillColors = new Dictionary<string, Color>(StringComparer.Ordinal);
        /// <summary>Outlines that mark a municipality's standing with the player.</summary>
        private readonly Dictionary<string, Color> standingBorders = new Dictionary<string, Color>(StringComparer.Ordinal);

        /// <summary>The ruling faction of each municipality as the map shows it now.</summary>
        private readonly Dictionary<string, string> shownOwners = new Dictionary<string, string>(StringComparer.Ordinal);

        private MunicipalityMapShapes shapes;
        private MunicipalityManager municipalities;
        private MapPanZoom panZoom;
        private RectTransform mainlandContent;
        private RectTransform labelLayer;
        private Vector2 mainlandCenter;
        private float pixelsPerKm;
        private string selectedId;
        private string playerId;

        /// <summary>Raised with the municipality id when the player taps a municipality.</summary>
        public event Action<string> MunicipalitySelected;

        public string SelectedId => selectedId;

        public static TokyoMapView Create(Transform parent, Vector2 position, Vector2 size,
            MunicipalityMapShapes mapShapes, MunicipalityManager municipalityManager)
        {
            GameObject root = ScreenUIFactory.CreateRectObject("TokyoMap", parent, position, size);
            TokyoMapView view = root.AddComponent<TokyoMapView>();
            view.shapes = mapShapes;
            view.municipalities = municipalityManager;
            view.Build(size);
            return view;
        }

        /// <summary>
        /// Colours every municipality by the faction that rules it: the player orange, factions
        /// with two or more territories in their own colour, and lone municipalities slate.
        /// </summary>
        public void ShowFactions(MilitarySystem military, EconomySystem economy)
        {
            playerId = economy.Player.Id;
            fillColors.Clear();
            standingBorders.Clear();
            shownOwners.Clear();
            foreach (MunicipalityShape shape in shapes.AllShapes)
            {
                if (!economy.TryGetState(shape.Id, out MunicipalityState state))
                {
                    continue;
                }

                shownOwners[shape.Id] = state.OwnerId;
                fillColors[shape.Id] = GetFactionColor(military, military.GetOwner(state));
                PactKind pact = military.Diplomacy.GetPact(military.PlayerFaction.Id, state.OwnerId);
                if (pact != PactKind.None)
                {
                    standingBorders[shape.Id] = pact == PactKind.Alliance ? AllyBorderColor : NonAggressionBorderColor;
                }
                else if (military.FindBestPlayerSource(state.Id) != null)
                {
                    standingBorders[shape.Id] = AttackableBorderColor;
                }
            }

            RefreshStyles();
        }

        public static Color GetFactionColor(MilitarySystem military, Faction faction)
        {
            return faction != null && (faction.IsPlayer || military.CountTerritories(faction.Id) >= 2)
                ? GetArmyColor(faction)
                : OtherColor;
        }

        /// <summary>
        /// The faction's own colour, however few territories it has: its troops have to stand out
        /// even while its land is still slate.
        /// </summary>
        public static Color GetArmyColor(Faction faction)
        {
            return faction.IsPlayer ? PlayerColor : FactionPalette[faction.Index % FactionPalette.Length];
        }

        // ----- For the invasion animation -----

        /// <summary>Hands one municipality to a new ruler on the map only, as a step of a replay.</summary>
        internal void ShowConquest(MilitarySystem military, string municipalityId, string newOwnerId)
        {
            shownOwners[municipalityId] = newOwnerId;
            standingBorders.Remove(municipalityId);

            // One conquest can also change the colour of both factions' other land, which depends on
            // how many territories they have at this point of the replay.
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string ownerId in shownOwners.Values)
            {
                counts.TryGetValue(ownerId, out int count);
                counts[ownerId] = count + 1;
            }

            foreach (KeyValuePair<string, string> entry in shownOwners)
            {
                fillColors[entry.Key] = military.TryGetFaction(entry.Value, out Faction faction) &&
                                        (faction.IsPlayer || counts[entry.Value] >= 2)
                    ? GetArmyColor(faction)
                    : OtherColor;
            }

            RefreshStyles();
        }

        internal bool TryGetGraphic(string municipalityId, out MunicipalityShapeGraphic graphic)
        {
            return graphics.TryGetValue(municipalityId, out graphic);
        }

        /// <summary>Where a municipality is on screen now, in this view's own units.</summary>
        internal Vector2 GetPosition(string municipalityId)
        {
            MunicipalityShapeGraphic graphic = graphics[municipalityId];
            Vector2 point = graphic.MapToLocal(graphic.Shape.IsMainland
                ? graphic.Shape.LabelPoint
                : graphic.Shape.Bounds.Center);
            return transform.InverseTransformPoint(graphic.transform.TransformPoint(point));
        }

        internal MapCamera CurrentCamera
        {
            get => new MapCamera(panZoom.ViewCenter, panZoom.Zoom);
            set => panZoom.SetView(value.Center, value.Zoom);
        }

        internal MapCamera WholeMainlandCamera => new MapCamera(Vector2.zero, panZoom.MinZoom);

        /// <summary>
        /// A close view of two mainland municipalities. An island has its own frame below the
        /// mainland, so a battle there is shown with the whole map.
        /// </summary>
        internal MapCamera GetCameraFor(string firstId, string secondId)
        {
            MunicipalityShape first = graphics[firstId].Shape;
            MunicipalityShape second = graphics[secondId].Shape;
            if (!first.IsMainland || !second.IsMainland)
            {
                return WholeMainlandCamera;
            }

            var min = new Vector2(Mathf.Min(first.Bounds.XMin, second.Bounds.XMin),
                Mathf.Min(first.Bounds.YMin, second.Bounds.YMin));
            var max = new Vector2(Mathf.Max(first.Bounds.XMax, second.Bounds.XMax),
                Mathf.Max(first.Bounds.YMax, second.Bounds.YMax));
            Vector2 area = (max - min) * pixelsPerKm;
            Vector2 viewport = ((RectTransform)panZoom.transform).rect.size * BattleViewShare;
            float zoom = Mathf.Min(viewport.x / Mathf.Max(1.0f, area.x), viewport.y / Mathf.Max(1.0f, area.y));
            zoom = Mathf.Clamp(zoom, panZoom.MinZoom, MaxBattleZoom);
            // A little below the middle, clear of the banner at the top.
            return new MapCamera(((min + max) * 0.5f - mainlandCenter) * pixelsPerKm +
                                 new Vector2(0.0f, BattleViewDrop / zoom), zoom);
        }

        public void Select(string municipalityId)
        {
            selectedId = graphics.ContainsKey(municipalityId ?? string.Empty) ? municipalityId : null;
            if (selectedId != null && graphics[selectedId].Shape.IsMainland)
            {
                // Draw the selected outline above its neighbours.
                graphics[selectedId].transform.SetAsLastSibling();
            }

            RefreshStyles();
            MunicipalitySelected?.Invoke(selectedId);
        }

        /// <summary>Centres the mainland map on a municipality, zoomed so that it is easy to tap.</summary>
        public void FocusOn(string municipalityId)
        {
            if (panZoom == null || !shapes.TryGetShape(municipalityId, out MunicipalityShape shape) ||
                !shape.IsMainland)
            {
                ShowWholeMainland();
                return;
            }

            float shapeSize = Mathf.Max(shape.Bounds.Width, shape.Bounds.Height) * pixelsPerKm;
            float zoom = Mathf.Clamp(FocusShapeSize / Mathf.Max(1.0f, shapeSize), panZoom.MinZoom, 4.0f);
            panZoom.SetView((shape.Bounds.Center - mainlandCenter) * pixelsPerKm, zoom);
        }

        public void ShowWholeMainland()
        {
            panZoom?.SetView(Vector2.zero, panZoom.MinZoom);
        }

        private void Build(Vector2 size)
        {
            float mainlandHeight = size.y - IslandStripHeight - SectionGap;
            BuildMainland(new Vector2(0.0f, (size.y - mainlandHeight) * 0.5f), new Vector2(size.x, mainlandHeight));
            BuildIslandStrip(new Vector2(0.0f, (IslandStripHeight - size.y) * 0.5f),
                new Vector2(size.x, IslandStripHeight));
        }

        private void BuildMainland(Vector2 position, Vector2 size)
        {
            Image viewportImage = ScreenUIFactory.CreateImage(transform, "MainlandViewport", position, size,
                SeaColor, true);
            GameObject viewport = viewportImage.gameObject;
            viewport.AddComponent<RectMask2D>();

            MapBounds bounds = shapes.MainlandBounds;
            mainlandCenter = bounds.Center;
            pixelsPerKm = Mathf.Min((size.x - MapPadding * 2.0f) / bounds.Width,
                (size.y - MapPadding * 2.0f) / bounds.Height);

            mainlandContent = ScreenUIFactory.CreateRectObject("MainlandContent", viewport.transform, Vector2.zero,
                new Vector2(bounds.Width, bounds.Height) * pixelsPerKm).GetComponent<RectTransform>();

            RectTransform shapeLayer = ScreenUIFactory.CreateRectObject("Municipalities", mainlandContent,
                Vector2.zero, Vector2.zero).GetComponent<RectTransform>();
            ScreenUIFactory.Stretch(shapeLayer);
            labelLayer = ScreenUIFactory.CreateRectObject("Labels", mainlandContent, Vector2.zero, Vector2.zero)
                .GetComponent<RectTransform>();
            ScreenUIFactory.Stretch(labelLayer);

            foreach (MunicipalityShape shape in shapes.GetByArea(MunicipalityShape.AreaMainland))
            {
                MunicipalityShapeGraphic graphic = CreateShapeGraphic(shapeLayer, shape, mainlandCenter, pixelsPerKm);
                ScreenUIFactory.Stretch(graphic.rectTransform);
                graphic.Clicked += Select;

                if (municipalities.TryGetById(shape.Id, out MunicipalityData municipality))
                {
                    Text label = ScreenUIFactory.CreateText(labelLayer, shape.Id + "Label", municipality.Name,
                        (shape.LabelPoint - mainlandCenter) * pixelsPerKm, new Vector2(240.0f, 40.0f),
                        LabelFontSize, TextAnchor.MiddleCenter, true);
                    label.raycastTarget = false;
                    label.horizontalOverflow = HorizontalWrapMode.Overflow;
                    Outline outline = label.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.85f);
                    outline.effectDistance = new Vector2(1.5f, -1.5f);
                    labels[shape.Id] = label;
                }
            }

            panZoom = viewport.AddComponent<MapPanZoom>();
            panZoom.Initialize(mainlandContent, 1.0f, MaxZoom);
            panZoom.ZoomChanged += _ => RefreshStyles();

            BuildMapControls(viewport.transform, size);
            BuildLegend(viewport.transform, size);
        }

        private void BuildMapControls(Transform viewport, Vector2 size)
        {
            var buttonSize = new Vector2(72.0f, 64.0f);
            float x = size.x * 0.5f - 52.0f;
            float y = -size.y * 0.5f + 48.0f;
            ScreenUIFactory.CreateButton(viewport, "全体", new Vector2(x, y), buttonSize, ShowWholeMainland);
            ScreenUIFactory.CreateButton(viewport, "－", new Vector2(x, y + 76.0f), buttonSize,
                () => panZoom.ZoomAroundCenter(1.0f / 1.5f));
            ScreenUIFactory.CreateButton(viewport, "＋", new Vector2(x, y + 152.0f), buttonSize,
                () => panZoom.ZoomAroundCenter(1.5f));
        }

        private void BuildLegend(Transform viewport, Vector2 size)
        {
            var entries = new[]
            {
                (PlayerColor, "自勢力"),
                (FactionPalette[1], "他の勢力"),
                (OtherColor, "独立自治体"),
                (AttackableBorderColor, "侵攻できる"),
                (AllyBorderColor, "同盟"),
                (NonAggressionBorderColor, "不可侵条約"),
            };

            var legendSize = new Vector2(210.0f, 36.0f * entries.Length + 20.0f);
            Image legend = ScreenUIFactory.CreateImage(viewport, "Legend",
                new Vector2(-size.x * 0.5f + legendSize.x * 0.5f + 14.0f, -size.y * 0.5f + legendSize.y * 0.5f + 14.0f),
                legendSize, new Color(0.0f, 0.0f, 0.0f, 0.45f));
            float y = legendSize.y * 0.5f - 28.0f;
            foreach ((Color color, string label) in entries)
            {
                ScreenUIFactory.CreateImage(legend.transform, label + "Swatch", new Vector2(-75.0f, y),
                    new Vector2(24.0f, 24.0f), color);
                Text text = ScreenUIFactory.CreateText(legend.transform, label + "Text", label,
                    new Vector2(25.0f, y), new Vector2(150.0f, 34.0f), 20, TextAnchor.MiddleLeft);
                text.raycastTarget = false;
                y -= 36.0f;
            }
        }

        private void BuildIslandStrip(Vector2 position, Vector2 size)
        {
            Image strip = ScreenUIFactory.CreateImage(transform, "IslandStrip", position, size,
                ScreenUIFactory.PanelColor);
            Text caption = ScreenUIFactory.CreateText(strip.transform, "IslandCaption",
                "島しょ部（島ごとに縮尺が異なります。竹芝桟橋のある港区と航路で結ばれています）",
                new Vector2(0.0f, (size.y - IslandCaptionHeight) * 0.5f), new Vector2(size.x - 24.0f, IslandCaptionHeight),
                18, TextAnchor.MiddleLeft);
            caption.raycastTarget = false;

            List<MunicipalityShape> islands = shapes.GetByArea(MunicipalityShape.AreaIslands);
            if (islands.Count == 0)
            {
                return;
            }

            const float cellGap = 8.0f;
            float cellWidth = (size.x - cellGap * (islands.Count + 1)) / islands.Count;
            float cellHeight = size.y - IslandCaptionHeight - cellGap;
            float cellY = -IslandCaptionHeight * 0.5f;
            float x = -size.x * 0.5f + cellGap + cellWidth * 0.5f;
            foreach (MunicipalityShape shape in islands)
            {
                string municipalityId = shape.Id;
                municipalities.TryGetById(municipalityId, out MunicipalityData municipality);

                GameObject cellObject = ScreenUIFactory.CreateRectObject(municipalityId + "Cell", strip.transform,
                    new Vector2(x, cellY), new Vector2(cellWidth, cellHeight));
                Image cell = cellObject.AddComponent<Image>();
                cell.color = IslandCellColor;
                Button button = cellObject.AddComponent<Button>();
                button.targetGraphic = cell;
                button.onClick.AddListener(() => Select(municipalityId));
                islandCells[municipalityId] = cell;

                Text name = ScreenUIFactory.CreateText(cellObject.transform, municipalityId + "Name",
                    municipality != null ? municipality.Name : municipalityId,
                    new Vector2(0.0f, cellHeight * 0.5f - 18.0f), new Vector2(cellWidth, 30.0f), 18,
                    TextAnchor.MiddleCenter, true);
                name.raycastTarget = false;

                var shapeArea = new Vector2(cellWidth - 16.0f, cellHeight - 48.0f);
                float scale = Mathf.Min(shapeArea.x / shape.Bounds.Width, shapeArea.y / shape.Bounds.Height);
                GameObject shapeObject = ScreenUIFactory.CreateRectObject(municipalityId + "Shape", cellObject.transform,
                    new Vector2(0.0f, -16.0f), shapeArea);
                MunicipalityShapeGraphic graphic = AddShapeGraphic(shapeObject, shape, shape.Bounds.Center, scale);
                graphic.raycastTarget = false;
                x += cellWidth + cellGap;
            }
        }

        private MunicipalityShapeGraphic CreateShapeGraphic(Transform parent, MunicipalityShape shape, Vector2 center,
            float scale)
        {
            GameObject shapeObject = ScreenUIFactory.CreateRectObject(shape.Id + "Shape", parent, Vector2.zero,
                Vector2.zero);
            return AddShapeGraphic(shapeObject, shape, center, scale);
        }

        private MunicipalityShapeGraphic AddShapeGraphic(GameObject shapeObject, MunicipalityShape shape, Vector2 center,
            float scale)
        {
            MunicipalityShapeGraphic graphic = shapeObject.AddComponent<MunicipalityShapeGraphic>();
            graphic.Setup(shape, center, scale);
            graphics[shape.Id] = graphic;
            return graphic;
        }

        private void RefreshStyles()
        {
            float zoom = panZoom == null ? 1.0f : panZoom.Zoom;
            foreach (KeyValuePair<string, MunicipalityShapeGraphic> entry in graphics)
            {
                bool selected = entry.Key == selectedId;
                Color fill = fillColors.TryGetValue(entry.Key, out Color relationColor) ? relationColor : OtherColor;
                if (selected)
                {
                    fill = Color.Lerp(fill, Color.white, 0.25f);
                }

                bool mainland = entry.Value.Shape.IsMainland;
                float width = mainland
                    ? (selected ? SelectedBorderWidth : BorderWidth) / zoom
                    : (selected ? SelectedBorderWidth * 0.5f : IslandBorderWidth);
                Color border = BorderColor;
                if (selected)
                {
                    border = SelectedBorderColor;
                }
                else if (standingBorders.TryGetValue(entry.Key, out Color standing))
                {
                    border = standing;
                    width = mainland ? SelectedBorderWidth * 0.6f / zoom : SelectedBorderWidth * 0.4f;
                }

                entry.Value.SetStyle(fill, border, width);

                if (islandCells.TryGetValue(entry.Key, out Image cell))
                {
                    cell.color = selected ? SelectedIslandCellColor : IslandCellColor;
                }
            }

            RefreshLabels(zoom);
        }

        private void RefreshLabels(float zoom)
        {
            foreach (KeyValuePair<string, Text> entry in labels)
            {
                Text label = entry.Value;
                // Keep the label the same size on screen at any zoom.
                label.rectTransform.localScale = new Vector3(1.0f / zoom, 1.0f / zoom, 1.0f);

                bool visible = entry.Key == selectedId || entry.Key == playerId;
                if (!visible && shapes.TryGetShape(entry.Key, out MunicipalityShape shape))
                {
                    float shapeWidth = shape.Bounds.Width * pixelsPerKm * zoom;
                    float shapeHeight = shape.Bounds.Height * pixelsPerKm * zoom;
                    float labelWidth = label.text.Length * LabelFontSize * 1.05f;
                    visible = shapeWidth >= labelWidth && shapeHeight >= LabelFontSize * 1.6f;
                }

                label.enabled = visible;
            }
        }
    }
}
