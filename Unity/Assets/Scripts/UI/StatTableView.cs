using System;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// A table of a municipality's figures: labels on the left, values lined up on the right and,
    /// for ratings, a gauge from 0 to 100 between them.
    /// </summary>
    internal sealed class StatTableView : MonoBehaviour
    {
        private const float ColumnGap = 28.0f;
        private const float GaugeHeight = 8.0f;
        private const float MaxRating = 100.0f;
        private const float HighRating = 70.0f;
        private const float LowRating = 30.0f;

        /// <summary>Widths as a multiple of the font size: room for インフラ with its mark, and for 100.</summary>
        private const float RatingLabelWidth = 5.6f;
        private const float RatingValueWidth = 2.4f;

        private static readonly Color LineColor = new Color(1.0f, 1.0f, 1.0f, 0.09f);
        private static readonly Color GaugeBackColor = new Color(1.0f, 1.0f, 1.0f, 0.10f);
        private static readonly Color MiddleColor = new Color(0.52f, 0.58f, 0.86f);

        /// <summary>Sizes in a tile, which has its value and gauge below its label.</summary>
        private const float TilePadding = 8.0f;
        private const float TileValueWidth = 64.0f;

        private string ratingFormat = "0";
        private Text[] captions;
        private Text[] values;
        private RectTransform[] gauges;
        private Image[] fills;

        /// <summary>A table of plain values, filled row by row over one or more columns.</summary>
        /// <param name="top">The middle of the table's top edge.</param>
        public static StatTableView CreateFacts(Transform parent, string name, Vector2 top, float width,
            float rowHeight, int fontSize, int columns, params string[] labels)
        {
            return Create(parent, name, top, width, rowHeight, fontSize, columns, false, labels);
        }

        /// <summary>A table of ratings from 0 to 100, each with a gauge.</summary>
        /// <param name="top">The middle of the table's top edge.</param>
        public static StatTableView CreateRatings(Transform parent, string name, Vector2 top, float width,
            float rowHeight, int fontSize, params string[] labels)
        {
            return Create(parent, name, top, width, rowHeight, fontSize, 1, true, labels);
        }

        /// <summary>One row of tiles, each with a rating from 0 to 100, to one decimal, and its gauge.</summary>
        /// <param name="top">The middle of the row's top edge.</param>
        public static StatTableView CreateRatingTiles(Transform parent, string name, Vector2 top, Vector2 size,
            float gap, params string[] labels)
        {
            StatTableView table = CreateEmpty(parent, name, top, size, labels.Length);
            table.ratingFormat = "0.0";
            var tileSize = new Vector2((size.x - gap * (labels.Length - 1)) / labels.Length, size.y);
            for (int index = 0; index < labels.Length; index++)
            {
                float x = -size.x * 0.5f + tileSize.x * 0.5f + index * (tileSize.x + gap);
                table.BuildTile(index, labels[index], new Vector2(x, 0.0f), tileSize);
            }

            return table;
        }

        /// <summary>Sets the values, in the order of the labels, and shows the table.</summary>
        public void ShowFacts(params string[] facts)
        {
            for (int index = 0; index < values.Length; index++)
            {
                values[index].text = facts[index];
            }

            gameObject.SetActive(true);
        }

        /// <summary>Sets the ratings, in the order of the labels, and shows the table.</summary>
        public void ShowRatings(params float[] ratings)
        {
            for (int index = 0; index < values.Length; index++)
            {
                float rating = ratings[index];
                values[index].text = rating.ToString(ratingFormat);

                float width = gauges[index].sizeDelta.x;
                float filled = width * Mathf.Clamp01(rating / MaxRating);
                RectTransform fill = fills[index].rectTransform;
                fill.sizeDelta = new Vector2(filled, GaugeHeight);
                fill.anchoredPosition = new Vector2((filled - width) * 0.5f, 0.0f);
                fills[index].color = rating >= HighRating ? UITheme.Gain
                    : rating < LowRating ? UITheme.Loss : MiddleColor;
            }

            gameObject.SetActive(true);
        }

        /// <summary>Makes each row open the explanation of its item.</summary>
        /// <param name="topics">What the rows show, in the order of the labels.</param>
        public void ExplainOnTap(Action<StatTopic> explain, params StatTopic[] topics)
        {
            for (int index = 0; index < captions.Length; index++)
            {
                StatTopic topic = topics[index];
                captions[index].text += StatGuide.TapMark;
                ScreenUIFactory.MakeTappable(captions[index].transform.parent.gameObject, () => explain(topic));
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private static StatTableView Create(Transform parent, string name, Vector2 top, float width, float rowHeight,
            int fontSize, int columns, bool hasGauges, string[] labels)
        {
            int rows = (labels.Length + columns - 1) / columns;
            float height = rows * rowHeight;
            StatTableView table = CreateEmpty(parent, name, top, new Vector2(width, height), labels.Length);
            float cellWidth = (width - ColumnGap * (columns - 1)) / columns;
            for (int index = 0; index < labels.Length; index++)
            {
                var center = new Vector2(
                    -width * 0.5f + cellWidth * 0.5f + index % columns * (cellWidth + ColumnGap),
                    height * 0.5f - rowHeight * (index / columns + 0.5f));
                table.BuildCell(index, labels[index], center, new Vector2(cellWidth, rowHeight), fontSize, hasGauges);
            }

            return table;
        }

        private static StatTableView CreateEmpty(Transform parent, string name, Vector2 top, Vector2 size, int count)
        {
            StatTableView table = ScreenUIFactory
                .CreateRectObject(name, parent, top - new Vector2(0.0f, size.y * 0.5f), size)
                .AddComponent<StatTableView>();
            table.captions = new Text[count];
            table.values = new Text[count];
            table.gauges = new RectTransform[count];
            table.fills = new Image[count];
            return table;
        }

        private void BuildTile(int index, string label, Vector2 center, Vector2 size)
        {
            Transform card = ScreenUIFactory.CreateCard(transform, label + "Card", center, size, UITheme.Card).transform;
            Transform tile = ScreenUIFactory.CreateRectObject(label + "Tile", card, Vector2.zero, size).transform;
            float left = -size.x * 0.5f + TilePadding;
            float right = size.x * 0.5f - TilePadding;
            Text caption = ScreenUIFactory.CreateText(tile, "Label", label, new Vector2(0.0f, size.y * 0.24f),
                new Vector2(right - left, 24.0f), 18, TextAnchor.MiddleLeft);
            caption.color = UITheme.SubtleText;
            captions[index] = caption;
            float valueY = -size.y * 0.2f;
            values[index] = ScreenUIFactory.CreateText(tile, "Value", string.Empty,
                new Vector2(left + TileValueWidth * 0.5f, valueY), new Vector2(TileValueWidth, 28.0f), 24,
                TextAnchor.MiddleLeft, true);
            values[index].horizontalOverflow = HorizontalWrapMode.Overflow;
            BuildGauge(index, tile, left + TileValueWidth + 6.0f, right, valueY);
        }

        private void BuildGauge(int index, Transform parent, float left, float right, float y)
        {
            Image back = ScreenUIFactory.CreateImage(parent, "Gauge", new Vector2((left + right) * 0.5f, y),
                new Vector2(right - left, GaugeHeight), GaugeBackColor);
            gauges[index] = back.rectTransform;
            fills[index] = ScreenUIFactory.CreateImage(back.transform, "Fill", Vector2.zero, Vector2.zero, MiddleColor);
        }

        private void BuildCell(int index, string label, Vector2 center, Vector2 size, int fontSize, bool hasGauge)
        {
            Transform cell = ScreenUIFactory.CreateRectObject(label + "Row", transform, center, size).transform;
            Text caption = ScreenUIFactory.CreateText(cell, "Label", label, Vector2.zero, size, fontSize,
                TextAnchor.MiddleLeft);
            caption.color = UITheme.SubtleText;
            captions[index] = caption;
            values[index] = ScreenUIFactory.CreateText(cell, "Value", string.Empty, Vector2.zero, size, fontSize,
                TextAnchor.MiddleRight, true);
            ScreenUIFactory.CreateImage(cell, "Line", new Vector2(0.0f, -size.y * 0.5f), new Vector2(size.x, 1.0f),
                LineColor);

            if (hasGauge)
            {
                BuildGauge(index, cell, -size.x * 0.5f + fontSize * RatingLabelWidth,
                    size.x * 0.5f - fontSize * RatingValueWidth, 0.0f);
            }
        }
    }
}
