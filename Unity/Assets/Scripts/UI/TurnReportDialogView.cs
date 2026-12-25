using System.Collections.Generic;
using System.Text;
using TokyoDominion.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The window with the last turn's report: the accounts on the left, the news on the right. It opens
    /// only when the player asks for it, so that it never covers the screen in use.
    /// </summary>
    internal sealed class TurnReportDialogView : MonoBehaviour
    {
        private const float DialogWidth = 1160.0f;
        private const float DialogHeight = 640.0f;
        private const float Padding = 32.0f;
        private const float AccountsWidth = 360.0f;
        private const float ColumnGap = 16.0f;
        private const float CardPadding = 20.0f;
        private const float HeaderHeight = 116.0f;
        private const int MaxNews = 5;
        private const int MaxNearbyEvents = 3;

        private Text titleText;
        private Text accountsText;
        private Text newsText;
        private RectTransform newsItems;

        public static TurnReportDialogView Create(Transform parent)
        {
            GameObject root = ScreenUIFactory.CreateRectObject("TurnReportOverlay", parent, Vector2.zero,
                new Vector2(ScreenUIFactory.LayoutWidth * 2.0f, ScreenUIFactory.LayoutHeight * 2.0f));
            TurnReportDialogView view = root.AddComponent<TurnReportDialogView>();
            view.Build();
            root.SetActive(false);
            return view;
        }

        /// <summary>Whether the report has something the player should not miss: news about them or a proposal.</summary>
        public static bool IsImportant(TurnReport report, int offerCount, string playerName)
        {
            return offerCount > 0 || report.News.Exists(item => item.Contains(playerName));
        }

        public void Show(TurnReport report, int offerCount, string playerName)
        {
            titleText.text = $"{EconomyBalance.FormatTurnDate(report.NewTurn)}の報告";
            accountsText.text = DescribeAccounts(report, offerCount);
            newsText.text = DescribeNews(report, playerName);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ScreenUIFactory.FitScrollText(newsItems, newsText, 0.0f, true);
        }

        private void Hide()
        {
            gameObject.SetActive(false);
        }

        private static string DescribeAccounts(TurnReport report, int offerCount)
        {
            var builder = new StringBuilder("<b>収支</b>");
            AppendAccount(builder, "税収", EconomyFormat.SignedMoney(report.Income), true);
            if (report.Upkeep > 0.0f)
            {
                AppendAccount(builder, "兵の維持", EconomyFormat.SignedMoney(-report.Upkeep), false);
            }

            if (report.GoverningLosses > 0)
            {
                AppendAccount(builder, "統治コスト", EconomyFormat.SignedPeople(-report.GoverningLosses), false);
            }

            if (report.RecoveredTroops > 0)
            {
                AppendAccount(builder, "兵の回復", EconomyFormat.SignedPeople(report.RecoveredTroops), true);
            }

            AppendAccount(builder, "人口", EconomyFormat.SignedPeople(report.PopulationChange),
                report.PopulationChange >= 0);
            if (offerCount > 0)
            {
                builder.Append("\n\n").Append(EconomyFormat.Colored($"外交の提案が{offerCount}件届いています",
                    UITheme.Notice));
            }

            return builder.ToString();
        }

        private static void AppendAccount(StringBuilder builder, string label, string value, bool isGain)
        {
            Color color = isGain ? EconomyFormat.GainColor : EconomyFormat.LossColor;
            builder.Append($"\n{label} {EconomyFormat.Colored(value, color)}");
        }

        /// <summary>
        /// The turn's battles and pacts, those involving the player first, then the neighbours' events.
        /// </summary>
        private static string DescribeNews(TurnReport report, string playerName)
        {
            var ordered = new List<string>();
            foreach (string item in report.News)
            {
                if (item.Contains(playerName))
                {
                    ordered.Add(EconomyFormat.Colored(item, UITheme.Notice));
                }
            }

            foreach (string item in report.News)
            {
                if (!item.Contains(playerName))
                {
                    ordered.Add(item);
                }
            }

            var builder = new StringBuilder($"<b>ニュース（{ordered.Count}件）</b>");
            AppendItems(builder, ordered, MaxNews);
            if (ordered.Count == 0)
            {
                builder.Append("\nこの月のニュースはありません");
            }

            if (report.NearbyEvents.Count > 0)
            {
                builder.Append("\n\n<b>隣の勢力の出来事</b>");
                AppendItems(builder, report.NearbyEvents, MaxNearbyEvents);
            }

            return builder.ToString();
        }

        private static void AppendItems(StringBuilder builder, List<string> items, int limit)
        {
            for (int index = 0; index < Mathf.Min(limit, items.Count); index++)
            {
                builder.Append("\n・").Append(items[index]);
            }
        }

        private void Build()
        {
            // The shade is beside the dialog, not around it: a tap inside the dialog must not close it.
            Image shade = ScreenUIFactory.CreateImage(transform, "Shade", Vector2.zero, Vector2.zero, UITheme.Shade,
                true);
            ScreenUIFactory.Stretch(shade.rectTransform);
            Button shadeButton = shade.gameObject.AddComponent<Button>();
            shadeButton.transition = Selectable.Transition.None;
            shadeButton.onClick.AddListener(Hide);

            Image dialog = ScreenUIFactory.CreatePanel(transform, "TurnReportDialog", Vector2.zero,
                new Vector2(DialogWidth, DialogHeight));
            dialog.raycastTarget = true;
            float left = -DialogWidth * 0.5f + Padding;
            float right = DialogWidth * 0.5f - Padding;
            float top = DialogHeight * 0.5f;
            float titleY = top - HeaderHeight * 0.5f;

            ScreenUIFactory.CreateImage(dialog.transform, "TitleAccent", new Vector2(left + 4.0f, titleY),
                new Vector2(8.0f, 44.0f), UITheme.Primary);
            titleText = ScreenUIFactory.CreateText(dialog.transform, "Title", string.Empty,
                new Vector2(left + 320.0f, titleY), new Vector2(600.0f, 56.0f), 34, TextAnchor.MiddleLeft, true);
            ScreenUIFactory.CreateButton(dialog.transform, "閉じる", new Vector2(right - 90.0f, titleY),
                new Vector2(180.0f, 76.0f), Hide, 26);

            float cardHeight = DialogHeight - HeaderHeight - Padding;
            float cardY = -top + Padding + cardHeight * 0.5f;
            float textHeight = cardHeight - CardPadding * 2.0f;
            Image accounts = ScreenUIFactory.CreateCard(dialog.transform, "AccountsCard",
                new Vector2(left + AccountsWidth * 0.5f, cardY), new Vector2(AccountsWidth, cardHeight), UITheme.Card);
            accountsText = ScreenUIFactory.CreateText(accounts.transform, "Accounts", string.Empty, Vector2.zero,
                new Vector2(AccountsWidth - CardPadding * 2.0f, textHeight), 24, TextAnchor.UpperLeft);
            accountsText.lineSpacing = 1.35f;

            float newsWidth = right - left - AccountsWidth - ColumnGap;
            float newsTextWidth = newsWidth - CardPadding * 2.0f;
            Image news = ScreenUIFactory.CreateCard(dialog.transform, "NewsCard",
                new Vector2(right - newsWidth * 0.5f, cardY), new Vector2(newsWidth, cardHeight), UITheme.Card);
            newsItems = ScreenUIFactory.CreateScrollArea(news.transform, "NewsScroll", Vector2.zero,
                new Vector2(newsTextWidth, textHeight));
            newsText = ScreenUIFactory.CreateText(newsItems, "News", string.Empty, Vector2.zero,
                new Vector2(newsTextWidth, 0.0f), 22, TextAnchor.UpperLeft);
            newsText.lineSpacing = 1.25f;
        }
    }
}
