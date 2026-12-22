using System;
using System.Collections.Generic;
using TokyoDominion.Map;
using TokyoDominion.Municipality;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The small map on the municipality selection screen that shows where the selected
    /// municipality is: the mainland to scale on the left and the islands, each at its own scale,
    /// on the right. The region of the open tab is lighter. Tapping a municipality picks it.
    /// </summary>
    public sealed class MunicipalityLocatorMap : MonoBehaviour
    {
        private static readonly Color LandColor = new Color(0.150f, 0.158f, 0.250f);
        private static readonly Color RegionLandColor = new Color(0.275f, 0.290f, 0.450f);
        private static readonly Color SelectedLandColor = new Color(0.90f, 0.11f, 0.16f);

        private const float Padding = 20.0f;
        private const float IslandColumnShare = 0.29f;
        private const float CaptionHeight = 30.0f;
        private const int IslandColumns = 3;
        private const float CellGap = 6.0f;
        private const float BorderWidth = 1.2f;
        private const float SelectedBorderWidth = 3.0f;
        private const int LabelFontSize = 26;

        private readonly Dictionary<string, MunicipalityShapeGraphic> graphics =
            new Dictionary<string, MunicipalityShapeGraphic>(StringComparer.Ordinal);
        private readonly Dictionary<string, Image> islandCells = new Dictionary<string, Image>(StringComparer.Ordinal);

        private MunicipalityManager municipalities;
        private RectTransform mainland;
        private Text selectedLabel;
        private string region;
        private string selectedId;

        /// <summary>Raised with the municipality id when the player taps a municipality.</summary>
        public event Action<string> MunicipalityTapped;

        public static MunicipalityLocatorMap Create(Transform parent, Vector2 position, Vector2 size,
            MunicipalityMapShapes shapes, MunicipalityManager municipalityManager)
        {
            Image panel = ScreenUIFactory.CreateCard(parent, "LocatorMap", position, size, UITheme.Inset);
            MunicipalityLocatorMap map = panel.gameObject.AddComponent<MunicipalityLocatorMap>();
            map.municipalities = municipalityManager;
            float islandWidth = size.x * IslandColumnShare;
            map.BuildMainland(shapes, new Vector2(-islandWidth * 0.5f, 0.0f),
                new Vector2(size.x - islandWidth, size.y));
            map.BuildIslands(shapes, new Vector2((size.x - islandWidth) * 0.5f, 0.0f),
                new Vector2(islandWidth, size.y));
            return map;
        }

        /// <summary>Marks the selected municipality (null for none) and the region of the open tab.</summary>
        public void Show(string shownRegion, string municipalityId)
        {
            region = shownRegion;
            selectedId = municipalityId;
            foreach (KeyValuePair<string, MunicipalityShapeGraphic> entry in graphics)
            {
                bool selected = entry.Key == selectedId;
                bool inRegion = municipalities.TryGetById(entry.Key, out MunicipalityData municipality) &&
                                municipality.Region == region;
                Color fill = selected ? SelectedLandColor : inRegion ? RegionLandColor : LandColor;
                entry.Value.SetStyle(fill, selected ? Color.white : TokyoMapView.SeaColor,
                    selected ? SelectedBorderWidth : BorderWidth);
                if (islandCells.TryGetValue(entry.Key, out Image cell))
                {
                    cell.color = selected ? UITheme.SelectedCard : UITheme.Card;
                }
            }

            ShowSelectedLabel();
        }

        /// <summary>Names the selected mainland municipality just above it, so that its shape stays in view.</summary>
        private void ShowSelectedLabel()
        {
            selectedLabel.enabled = false;
            if (selectedId == null || !graphics.TryGetValue(selectedId, out MunicipalityShapeGraphic graphic) ||
                !graphic.Shape.IsMainland || !municipalities.TryGetById(selectedId, out MunicipalityData municipality))
            {
                return;
            }

            // Draw the selected outline above its neighbours.
            graphic.transform.SetAsLastSibling();
            MapBounds bounds = graphic.Shape.Bounds;
            Vector2 top = graphic.MapToLocal(new Vector2(bounds.Center.x, bounds.YMax));
            Vector2 half = mainland.rect.size * 0.5f;
            float halfWidth = municipality.Name.Length * LabelFontSize * 0.5f + 8.0f;
            selectedLabel.text = municipality.Name;
            selectedLabel.rectTransform.anchoredPosition = new Vector2(
                Mathf.Clamp(top.x, -half.x + halfWidth, half.x - halfWidth),
                Mathf.Min(top.y + LabelFontSize * 0.75f, half.y - LabelFontSize * 0.75f));
            selectedLabel.enabled = true;
        }

        private void BuildMainland(MunicipalityMapShapes shapes, Vector2 position, Vector2 size)
        {
            mainland = ScreenUIFactory.CreateRectObject("Mainland", transform, position, size)
                .GetComponent<RectTransform>();
            RectTransform shapeLayer = ScreenUIFactory.CreateRectObject("Municipalities", mainland, Vector2.zero,
                Vector2.zero).GetComponent<RectTransform>();
            ScreenUIFactory.Stretch(shapeLayer);

            MapBounds bounds = shapes.MainlandBounds;
            float scale = Mathf.Min((size.x - Padding * 2.0f) / bounds.Width, (size.y - Padding * 2.0f) / bounds.Height);
            foreach (MunicipalityShape shape in shapes.GetByArea(MunicipalityShape.AreaMainland))
            {
                MunicipalityShapeGraphic graphic = AddShape(shapeLayer, shape, bounds.Center, scale, Vector2.zero,
                    Vector2.zero);
                ScreenUIFactory.Stretch(graphic.rectTransform);
                graphic.Clicked += Tap;
            }

            selectedLabel = ScreenUIFactory.CreateText(mainland, "SelectedLabel", string.Empty, Vector2.zero,
                new Vector2(240.0f, 40.0f), LabelFontSize, TextAnchor.MiddleCenter, true);
            selectedLabel.raycastTarget = false;
            selectedLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            Outline outline = selectedLabel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.9f);
            outline.effectDistance = new Vector2(2.0f, -2.0f);
        }

        private void BuildIslands(MunicipalityMapShapes shapes, Vector2 position, Vector2 size)
        {
            Transform column = ScreenUIFactory.CreateRectObject("Islands", transform, position, size).transform;
            Text caption = ScreenUIFactory.CreateText(column, "IslandCaption", "南の海上の島（縮尺は島ごと）",
                new Vector2(0.0f, size.y * 0.5f - 12.0f - CaptionHeight * 0.5f), new Vector2(size.x, CaptionHeight), 18,
                TextAnchor.MiddleCenter);
            caption.color = UITheme.SubtleText;
            caption.raycastTarget = false;

            List<MunicipalityShape> islands = shapes.GetByArea(MunicipalityShape.AreaIslands);
            int rows = Mathf.Max(1, (islands.Count + IslandColumns - 1) / IslandColumns);
            float gridTop = size.y * 0.5f - 16.0f - CaptionHeight;
            float gridHeight = size.y - 16.0f - CaptionHeight - 14.0f;
            var cellSize = new Vector2((size.x - 14.0f - CellGap * (IslandColumns - 1)) / IslandColumns,
                (gridHeight - CellGap * (rows - 1)) / rows);
            for (int index = 0; index < islands.Count; index++)
            {
                var cellPosition = new Vector2(
                    -size.x * 0.5f + cellSize.x * 0.5f + index % IslandColumns * (cellSize.x + CellGap),
                    gridTop - cellSize.y * 0.5f - index / IslandColumns * (cellSize.y + CellGap));
                BuildIslandCell(column, islands[index], cellPosition, cellSize);
            }
        }

        private void BuildIslandCell(Transform parent, MunicipalityShape shape, Vector2 position, Vector2 size)
        {
            string municipalityId = shape.Id;
            Image cell = ScreenUIFactory.CreateCard(parent, municipalityId + "Cell", position, size, UITheme.Card);
            cell.raycastTarget = true;
            Button button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = cell;
            ScreenUIFactory.SetTints(button);
            button.onClick.AddListener(() => Tap(municipalityId));
            islandCells[municipalityId] = cell;

            municipalities.TryGetById(municipalityId, out MunicipalityData municipality);
            Text name = ScreenUIFactory.CreateText(cell.transform, municipalityId + "Name",
                municipality != null ? municipality.Name : municipalityId,
                new Vector2(0.0f, size.y * 0.5f - 17.0f), new Vector2(size.x, 26.0f), 17, TextAnchor.MiddleCenter, true);
            name.raycastTarget = false;

            var area = new Vector2(size.x - 16.0f, size.y - 42.0f);
            float scale = Mathf.Min(area.x / shape.Bounds.Width, area.y / shape.Bounds.Height);
            AddShape(cell.transform, shape, shape.Bounds.Center, scale, new Vector2(0.0f, -13.0f), area)
                .raycastTarget = false;
        }

        private MunicipalityShapeGraphic AddShape(Transform parent, MunicipalityShape shape, Vector2 center, float scale,
            Vector2 position, Vector2 size)
        {
            MunicipalityShapeGraphic graphic = ScreenUIFactory
                .CreateRectObject(shape.Id + "Shape", parent, position, size)
                .AddComponent<MunicipalityShapeGraphic>();
            graphic.Setup(shape, center, scale);
            graphics[shape.Id] = graphic;
            return graphic;
        }

        private void Tap(string municipalityId)
        {
            MunicipalityTapped?.Invoke(municipalityId);
        }
    }
}
