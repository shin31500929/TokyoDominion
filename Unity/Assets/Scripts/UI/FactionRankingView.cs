using System.Collections.Generic;
using TokyoDominion.Military;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The 勢力ランキング: the strongest factions with their territories and 戦闘力, and the player's own
    /// place below when it is not among them.
    /// </summary>
    internal sealed class FactionRankingView : MonoBehaviour
    {
        public const float Width = 760.0f;

        private const float RowHeight = 50.0f;
        private const float RowGap = 5.0f;
        private const float HeaderHeight = 110.0f;
        private const float BottomPadding = 16.0f;

        private readonly List<Row> rows = new List<Row>();

        private sealed class Row
        {
            public Image Card;
            public Image Swatch;
            public Text Rank;
            public Text Change;
            public Text Name;
            public Text Territories;
            public Text Strength;
        }

        /// <summary>The height of a ranking of the first <paramref name="places"/> factions.</summary>
        public static float GetHeight(int places)
        {
            // One more row for the player.
            return HeaderHeight + (places + 1) * (RowHeight + RowGap) - RowGap + BottomPadding;
        }

        public static FactionRankingView Create(Transform parent, Vector2 position, int places)
        {
            float height = GetHeight(places);
            Image panel = ScreenUIFactory.CreatePanel(parent, "FactionRanking", position, new Vector2(Width, height));
            FactionRankingView view = panel.gameObject.AddComponent<FactionRankingView>();
            view.Build(places, height);
            return view;
        }

        /// <param name="before">An earlier ranking to show the changes since, or null.</param>
        public void Show(FactionRanking ranking, FactionRanking before)
        {
            int places = rows.Count - 1;
            int playerIndex = -1;
            for (int index = 0; index < ranking.Entries.Count; index++)
            {
                if (ranking.Entries[index].Faction.IsPlayer)
                {
                    playerIndex = index;
                }
            }

            for (int index = 0; index < places; index++)
            {
                ShowRow(rows[index], ranking, before, index < ranking.Entries.Count ? index : -1);
            }

            // With the player already listed, the last row goes to the next place.
            int last = Mathf.Max(places, playerIndex);
            ShowRow(rows[places], ranking, before, last < ranking.Entries.Count ? last : -1);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private static void ShowRow(Row row, FactionRanking ranking, FactionRanking before, int index)
        {
            row.Card.gameObject.SetActive(index >= 0);
            if (index < 0)
            {
                return;
            }

            FactionRanking.Entry entry = ranking.Entries[index];
            row.Card.color = entry.Faction.IsPlayer ? UITheme.SelectedCard : UITheme.Card;
            row.Swatch.color = TokyoMapView.GetArmyColor(entry.Faction);
            row.Rank.text = $"{index + 1}位";
            row.Rank.color = index == 0 ? UITheme.Notice : Color.white;
            row.Change.text = DescribeChange(before == null ? 0 : before.GetRank(entry.Faction.Id), index + 1);
            row.Name.text = entry.Faction.DisplayName;
            row.Territories.text = $"領土 {entry.Territories}";
            row.Strength.text = $"{entry.Strength:N0}";
        }

        private static string DescribeChange(int before, int now)
        {
            if (before == 0 || before == now)
            {
                return string.Empty;
            }

            return now < before
                ? EconomyFormat.Colored($"▲{before - now}", EconomyFormat.GainColor)
                : EconomyFormat.Colored($"▼{now - before}", EconomyFormat.LossColor);
        }

        private void Build(int places, float height)
        {
            float top = height * 0.5f;
            float innerWidth = Width - 48.0f;
            ScreenUIFactory.CreateText(transform, "RankingTitle", "勢力ランキング", new Vector2(0.0f, top - 40.0f),
                new Vector2(innerWidth, 48.0f), 32, TextAnchor.MiddleLeft, true);
            Text caption = ScreenUIFactory.CreateText(transform, "RankingCaption", "右の数字は戦闘力",
                new Vector2(0.0f, top - 84.0f), new Vector2(innerWidth, 28.0f), 19, TextAnchor.MiddleLeft);
            caption.color = UITheme.SubtleText;

            float y = top - HeaderHeight - RowHeight * 0.5f;
            for (int index = 0; index <= places; index++)
            {
                rows.Add(CreateRow(new Vector2(0.0f, y), innerWidth));
                y -= RowHeight + RowGap;
            }
        }

        private Row CreateRow(Vector2 position, float width)
        {
            Image card = ScreenUIFactory.CreateCard(transform, "RankingRow", position, new Vector2(width, RowHeight),
                UITheme.Card);
            float left = -width * 0.5f;
            var row = new Row
            {
                Card = card,
                Swatch = ScreenUIFactory.CreateImage(card.transform, "Swatch", new Vector2(left + 190.0f, 0.0f),
                    new Vector2(22.0f, 22.0f), Color.white),
                Rank = CreateCell(card.transform, "Rank", left + 56.0f, 80.0f, TextAnchor.MiddleLeft),
                Change = CreateCell(card.transform, "Change", left + 135.0f, 70.0f, TextAnchor.MiddleLeft),
                Name = CreateCell(card.transform, "Name", left + 320.0f, 216.0f, TextAnchor.MiddleLeft),
                Territories = CreateCell(card.transform, "Territories", left + 475.0f, 110.0f, TextAnchor.MiddleLeft),
                Strength = CreateCell(card.transform, "Strength", -left - 76.0f, 120.0f, TextAnchor.MiddleRight),
            };
            row.Change.fontSize = 19;
            row.Territories.fontSize = 20;
            row.Territories.color = UITheme.SubtleText;
            return row;
        }

        private static Text CreateCell(Transform card, string cellName, float x, float width, TextAnchor alignment)
        {
            return ScreenUIFactory.CreateText(card, cellName, string.Empty, new Vector2(x, 0.0f),
                new Vector2(width, RowHeight - 8.0f), 24, alignment, true);
        }
    }
}
