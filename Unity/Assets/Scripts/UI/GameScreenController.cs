using System.Collections.Generic;
using System.Text;
using TokyoDominion.Core;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Intrigue;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;
using TokyoDominion.Save;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The main game screen: a status bar on top, the command menu on the left, the map of
    /// Tokyo in the middle and the selected municipality's details on the right. The command screens
    /// cover the map and the details, so that their buttons are large enough for a finger.
    /// </summary>
    public sealed class GameScreenController : MonoBehaviour
    {
        private static readonly Color BarColor = new Color(0.024f, 0.026f, 0.054f, 0.97f);
        private static readonly Color SubtleTextColor = UITheme.SubtleText;

        private const float TopBarHeight = 88.0f;
        private const float Margin = 10.0f;
        private const float StatusWidth = 152.0f;
        private const float MenuWidth = 170.0f;
        private const float PanelWidth = 336.0f;
        private const int MaxNews = 5;
        private const int MaxNearbyEvents = 3;
        private const float ReferenceWidth = ScreenUIFactory.LayoutWidth;
        private const float ReferenceHeight = ScreenUIFactory.LayoutHeight;

        private readonly Dictionary<string, Text> statusValues = new Dictionary<string, Text>();
        private readonly Dictionary<string, Text> statusDeltas = new Dictionary<string, Text>();
        private readonly Dictionary<string, Button> menuButtons = new Dictionary<string, Button>();

        private Text turnText;
        private Text dateText;
        private Text selectedNameText;
        private Text badgeText;
        private StatTableView factTable;
        private StatTableView ratingTable;
        private Text detailText;
        private GameObject detailPanel;
        private RectTransform detailItems;
        private float detailTextTop;
        private GameObject reportPanel;
        private RectTransform reportItems;
        private Text reportText;
        private GameObject systemOverlay;
        private Text systemNoteText;
        private SettingsDialogView settingsDialog;
        private TokyoMapView mapView;
        private InvasionAnimator invasionAnimator;
        private PolicyPanelView policyPanel;
        private MilitaryPanelView militaryPanel;
        private DiplomacyPanelView diplomacyPanel;
        private RouletteDialogView rouletteDialog;
        private ChoiceEventDialogView choiceEventDialog;
        private StatGuideDialogView statGuideDialog;
        private GameObject rankingOverlay;
        private FactionRankingView rankingView;
        private FactionRanking rankingBeforeTurn;
        private GameObject resultOverlay;
        private Text resultTitleText;
        private Text resultBodyText;
        private string shownMunicipalityId;

        private static float ContentTop => ReferenceHeight * 0.5f - TopBarHeight - Margin;
        private static float ContentBottom => -ReferenceHeight * 0.5f + Margin;
        private static float ContentHeight => ContentTop - ContentBottom;
        private static float ContentCenterY => (ContentTop + ContentBottom) * 0.5f;

        private void Start()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.IsGameStarted ||
                !gameManager.TryGetPlayerMunicipality(out MunicipalityData player))
            {
                Debug.LogError("Game screen requires an active game and a valid player municipality.");
                return;
            }

            Canvas canvas = ScreenUIFactory.CreateCanvas("GameCanvas");
            ScreenUIFactory.CreateBackdrop(canvas.transform, 0.8f);
            BuildTopBar(canvas.transform);
            BuildMenu(canvas.transform);
            BuildMap(canvas.transform, gameManager, player);
            BuildDetailPanel(canvas.transform);
            BuildPolicyPanel(canvas.transform);
            BuildMilitaryPanel(canvas.transform);
            BuildDiplomacyPanel(canvas.transform);
            BuildReportPanel(canvas.transform);
            BuildSystemOverlay(canvas.transform, gameManager);
            BuildRankingOverlay(canvas.transform);
            BuildResultOverlay(canvas.transform, gameManager);
            BuildRouletteDialog(canvas.transform);
            choiceEventDialog = ChoiceEventDialogView.Create(canvas.transform);
            statGuideDialog = StatGuideDialogView.Create(canvas.transform, StatGuide.GameTopics);
            if (mapView != null)
            {
                invasionAnimator = InvasionAnimator.Create(canvas.transform, mapView);
            }

            UpdateStatusBar(gameManager);
            RefreshOfferBadge(gameManager);
            SelectMenu("マップ");
            SelectMunicipality(player.Id);
            // A loaded game may have been saved before the player spun.
            ShowPendingRoulettes(gameManager);
        }

        private void BuildTopBar(Transform parent)
        {
            // Twice the layout's width, so that the bar reaches the sides of wider screens too.
            Image bar = ScreenUIFactory.CreateImage(parent, "TopBar",
                new Vector2(0.0f, (ReferenceHeight - TopBarHeight) * 0.5f),
                new Vector2(ReferenceWidth * 2.0f, TopBarHeight), BarColor);
            Transform barTransform = bar.transform;
            float left = -ReferenceWidth * 0.5f;
            ScreenUIFactory.CreateImage(barTransform, "TopBarLine", new Vector2(0.0f, -TopBarHeight * 0.5f + 1.0f),
                new Vector2(ReferenceWidth * 2.0f, 2.0f), UITheme.Primary);

            // Each value shows its change since the end of the previous turn in green or red.
            var items = new (string Label, StatTopic Topic)[]
            {
                ("人口", StatTopic.Population),
                ("資金", StatTopic.Treasury),
                ("兵力", StatTopic.Troops),
                ("経済", StatTopic.Economy),
                ("治安", StatTopic.Security),
                ("安定", StatTopic.Stability),
            };
            float x = left + Margin + StatusWidth * 0.5f;
            foreach ((string label, StatTopic topic) in items)
            {
                GameObject item = ScreenUIFactory.CreateRectObject(label + "Status", barTransform,
                    new Vector2(x, 0.0f), new Vector2(StatusWidth, TopBarHeight - 4.0f));
                ScreenUIFactory.MakeTappable(item, () => ExplainStat(topic));
                Transform itemTransform = item.transform;
                Text caption = ScreenUIFactory.CreateText(itemTransform, label + "Caption",
                    label + StatGuide.TapMark, new Vector2(0.0f, 27.0f), new Vector2(StatusWidth, 24.0f), 18,
                    TextAnchor.MiddleLeft);
                caption.color = SubtleTextColor;
                Text value = ScreenUIFactory.CreateText(itemTransform, label + "Value", string.Empty,
                    new Vector2(0.0f, 1.0f), new Vector2(StatusWidth, 32.0f), 26, TextAnchor.MiddleLeft, true);
                value.horizontalOverflow = HorizontalWrapMode.Overflow;
                statusValues[label] = value;
                Text delta = ScreenUIFactory.CreateText(itemTransform, label + "Delta", string.Empty,
                    new Vector2(0.0f, -27.0f), new Vector2(StatusWidth, 24.0f), 18, TextAnchor.MiddleLeft, true);
                delta.horizontalOverflow = HorizontalWrapMode.Overflow;
                statusDeltas[label] = delta;
                x += StatusWidth;
            }

            dateText = ScreenUIFactory.CreateText(barTransform, "TurnCaption", "ターン",
                new Vector2(358.0f, 22.0f), new Vector2(200.0f, 28.0f), 19, TextAnchor.MiddleCenter);
            dateText.color = SubtleTextColor;
            turnText = ScreenUIFactory.CreateText(barTransform, "TurnValue", string.Empty,
                new Vector2(358.0f, -14.0f), new Vector2(160.0f, 42.0f), 34, TextAnchor.MiddleCenter, true);

            Button advance = ScreenUIFactory.CreateButton(barTransform, "次のターン ≫", new Vector2(565.0f, 1.0f),
                new Vector2(210.0f, 78.0f), AdvanceTurn, 27);
            ScreenUIFactory.SetButtonState(advance, true);
        }

        private void ExplainStat(StatTopic topic)
        {
            statGuideDialog.Show(topic);
        }

        private void BuildMenu(Transform parent)
        {
            float x = -ReferenceWidth * 0.5f + Margin + MenuWidth * 0.5f;
            Image menu = ScreenUIFactory.CreatePanel(parent, "CommandMenu", new Vector2(x, ContentCenterY),
                new Vector2(MenuWidth, ContentHeight));

            var entries = new (string Label, UnityEngine.Events.UnityAction Action)[]
            {
                ("内政", () => ShowPolicies(PolicyCategory.Domestic)),
                ("経済", () => ShowPolicies(PolicyCategory.Economic)),
                ("ご当地", () => ShowPolicies(PolicyCategory.Local)),
                ("外交", ShowDiplomacy),
                ("軍事", ShowMilitary),
                ("マップ", ShowMap),
                ("システム", ToggleSystemOverlay),
            };

            const float gap = 8.0f;
            float pitch = (ContentHeight - 24.0f + gap) / entries.Length;
            float buttonHeight = pitch - gap;
            float y = ContentHeight * 0.5f - 12.0f - buttonHeight * 0.5f;
            foreach ((string label, UnityEngine.Events.UnityAction action) in entries)
            {
                menuButtons[label] = ScreenUIFactory.CreateButton(menu.transform, label, new Vector2(0.0f, y),
                    new Vector2(MenuWidth - 20.0f, buttonHeight), action, 28);
                y -= pitch;
            }
        }

        private static void GetCenterArea(out Vector2 position, out Vector2 size)
        {
            float left = -ReferenceWidth * 0.5f + Margin * 2.0f + MenuWidth;
            float right = ReferenceWidth * 0.5f - Margin * 2.0f - PanelWidth;
            position = new Vector2((left + right) * 0.5f, ContentCenterY);
            size = new Vector2(right - left, ContentHeight);
        }

        /// <summary>The place of the command screens: everything to the right of the menu.</summary>
        private static void GetWideArea(out Vector2 position, out Vector2 size)
        {
            float left = -ReferenceWidth * 0.5f + Margin * 2.0f + MenuWidth;
            float right = ReferenceWidth * 0.5f - Margin;
            position = new Vector2((left + right) * 0.5f, ContentCenterY);
            size = new Vector2(right - left, ContentHeight);
        }

        private void BuildMap(Transform parent, GameManager gameManager, MunicipalityData player)
        {
            GetCenterArea(out Vector2 position, out Vector2 size);

            if (gameManager.MapShapes == null || gameManager.MapShapes.Count == 0)
            {
                ScreenUIFactory.CreateText(parent, "MapUnavailable", "地図データを読み込めませんでした",
                    position, new Vector2(size.x, 80.0f), 28, TextAnchor.MiddleCenter);
                return;
            }

            mapView = TokyoMapView.Create(parent, position, size, gameManager.MapShapes, gameManager.Municipalities);
            mapView.MunicipalitySelected += ShowMunicipality;
            mapView.MunicipalitySelected += _ => HideReport();
            mapView.RankingRequested += ShowRanking;
            mapView.ShowFactions(gameManager.Military, gameManager.Economy);
            mapView.FocusOn(player.Id);
        }

        private void BuildPolicyPanel(Transform parent)
        {
            GetWideArea(out Vector2 position, out Vector2 size);
            policyPanel = PolicyPanelView.Create(parent, position, size);
            policyPanel.PolicyExecuted += OnPolicyExecuted;
            policyPanel.ExplanationRequested += ExplainStat;
            policyPanel.Hide();
        }

        private void BuildMilitaryPanel(Transform parent)
        {
            GetWideArea(out Vector2 position, out Vector2 size);
            militaryPanel = MilitaryPanelView.Create(parent, position, size);
            militaryPanel.Changed += OnMilitaryChanged;
            militaryPanel.InvasionFought += PlayPlayerInvasion;
            militaryPanel.Hide();
        }

        private void BuildDiplomacyPanel(Transform parent)
        {
            GetWideArea(out Vector2 position, out Vector2 size);
            diplomacyPanel = DiplomacyPanelView.Create(parent, position, size);
            diplomacyPanel.Changed += OnDiplomacyChanged;
            diplomacyPanel.Hide();
        }

        private void BuildDetailPanel(Transform parent)
        {
            float x = ReferenceWidth * 0.5f - Margin - PanelWidth * 0.5f;
            Image panel = ScreenUIFactory.CreatePanel(parent, "DetailPanel", new Vector2(x, ContentCenterY),
                new Vector2(PanelWidth, ContentHeight));
            detailPanel = panel.gameObject;
            Transform panelTransform = panel.transform;
            float top = ContentHeight * 0.5f;
            float innerWidth = PanelWidth - 32.0f;

            selectedNameText = ScreenUIFactory.CreateText(panelTransform, "SelectedName", string.Empty,
                new Vector2(0.0f, top - 36.0f), new Vector2(innerWidth, 48.0f), 34, TextAnchor.MiddleLeft, true);
            badgeText = ScreenUIFactory.CreateText(panelTransform, "Badge", string.Empty,
                new Vector2(0.0f, top - 86.0f), new Vector2(innerWidth, 48.0f), 19, TextAnchor.MiddleLeft, true);
            ScreenUIFactory.CreateImage(panelTransform, "StatsDivider", new Vector2(0.0f, top - 114.0f),
                new Vector2(innerWidth, 2.0f), new Color(1.0f, 1.0f, 1.0f, 0.12f));

            const float buttonArea = 98.0f;
            float scrollHeight = ContentHeight - 116.0f - buttonArea;
            detailItems = ScreenUIFactory.CreateScrollArea(panelTransform, "DetailScroll",
                new Vector2(0.0f, top - 116.0f - scrollHeight * 0.5f), new Vector2(innerWidth, scrollHeight));
            const float rowHeight = 46.0f;
            const int factCount = 4;
            factTable = StatTableView.CreateFacts(detailItems, "Facts", Vector2.zero, innerWidth, rowHeight, 22, 1,
                "人口", "兵力", "資金", "予算");
            ratingTable = StatTableView.CreateRatings(detailItems, "Ratings", new Vector2(0.0f, -rowHeight * factCount),
                innerWidth, rowHeight, 22, "経済", "産業", "インフラ", "治安", "練度", "外交", "安定");
            factTable.ExplainOnTap(ExplainStat, StatTopic.Population, StatTopic.Troops, StatTopic.Treasury,
                StatTopic.Budget);
            ratingTable.ExplainOnTap(ExplainStat, StatGuide.Ratings);

            detailTextTop = rowHeight * (factCount + StatGuide.Ratings.Length) + 14.0f;
            detailText = ScreenUIFactory.CreateText(detailItems, "Detail", string.Empty, Vector2.zero,
                new Vector2(innerWidth, 0.0f), 20, TextAnchor.UpperLeft);
            detailText.lineSpacing = 1.15f;
            detailText.raycastTarget = false;

            ScreenUIFactory.CreateButton(panelTransform, "自分の自治体へ", new Vector2(0.0f, -top + 50.0f),
                new Vector2(innerWidth, 76.0f), ShowPlayerMunicipality, 25);
        }

        /// <summary>
        /// The turn's report, over the details. Closing it, picking a municipality or opening a screen
        /// brings back what is under it.
        /// </summary>
        private void BuildReportPanel(Transform parent)
        {
            float x = ReferenceWidth * 0.5f - Margin - PanelWidth * 0.5f;
            Image panel = ScreenUIFactory.CreatePanel(parent, "ReportPanel", new Vector2(x, ContentCenterY),
                new Vector2(PanelWidth, ContentHeight));
            panel.raycastTarget = true;
            reportPanel = panel.gameObject;
            float top = ContentHeight * 0.5f;
            float innerWidth = PanelWidth - 32.0f;
            const float buttonArea = 98.0f;
            float scrollHeight = ContentHeight - 16.0f - buttonArea;
            reportItems = ScreenUIFactory.CreateScrollArea(panel.transform, "ReportScroll",
                new Vector2(0.0f, top - 16.0f - scrollHeight * 0.5f), new Vector2(innerWidth, scrollHeight));
            reportText = ScreenUIFactory.CreateText(reportItems, "ReportText", string.Empty, Vector2.zero,
                new Vector2(innerWidth, 0.0f), 22, TextAnchor.UpperLeft);
            reportText.lineSpacing = 1.25f;
            reportText.raycastTarget = false;
            ScreenUIFactory.CreateButton(panel.transform, "閉じる", new Vector2(0.0f, -top + 50.0f),
                new Vector2(innerWidth, 76.0f), HideReport, 25);
            reportPanel.SetActive(false);
        }

        private void ShowReport(string report)
        {
            reportText.text = report;
            FitScrollText(reportItems, reportText, 0.0f, true);
            reportPanel.SetActive(true);
        }

        private void HideReport()
        {
            reportPanel.SetActive(false);
        }

        /// <summary>Puts a text this far below the top of a scroll area, which then ends with it.</summary>
        private static void FitScrollText(RectTransform items, Text text, float top, bool backToTop)
        {
            float height = text.preferredHeight;
            text.rectTransform.sizeDelta = new Vector2(text.rectTransform.sizeDelta.x, height);
            text.rectTransform.anchoredPosition = new Vector2(0.0f, -top - height * 0.5f);
            ScreenUIFactory.SetScrollHeight(items, top + height + 12.0f, backToTop);
        }

        private void BuildSystemOverlay(Transform parent, GameManager gameManager)
        {
            Image shade = ScreenUIFactory.CreateImage(parent, "SystemOverlay", Vector2.zero,
                new Vector2(ReferenceWidth * 2.0f, ReferenceHeight * 2.0f), UITheme.Shade, true);
            systemOverlay = shade.gameObject;

            Image dialog = ScreenUIFactory.CreatePanel(shade.transform, "SystemDialog", Vector2.zero,
                new Vector2(640.0f, 620.0f));
            ScreenUIFactory.CreateText(dialog.transform, "SystemTitle", "システム", new Vector2(0.0f, 258.0f),
                new Vector2(540.0f, 60.0f), 36, TextAnchor.MiddleCenter, true);
            systemNoteText = ScreenUIFactory.CreateText(dialog.transform, "SystemNote", string.Empty,
                new Vector2(0.0f, 188.0f), new Vector2(580.0f, 80.0f), 21, TextAnchor.MiddleCenter);
            systemNoteText.color = SubtleTextColor;
            Button saveButton = ScreenUIFactory.CreateButton(dialog.transform, "セーブ", new Vector2(0.0f, 88.0f),
                new Vector2(480.0f, 84.0f), SaveGame, 28);
            ScreenUIFactory.SetButtonState(saveButton, true);
            settingsDialog = SettingsDialogView.Create(parent);
            ScreenUIFactory.CreateButton(dialog.transform, "設定", new Vector2(0.0f, -10.0f),
                new Vector2(480.0f, 84.0f), settingsDialog.Show, 26);
            ScreenUIFactory.CreateButton(dialog.transform, "タイトルへ戻る", new Vector2(0.0f, -108.0f),
                new Vector2(480.0f, 84.0f), gameManager.ReturnToTitle, 26);
            ScreenUIFactory.CreateButton(dialog.transform, "閉じる", new Vector2(0.0f, -206.0f),
                new Vector2(480.0f, 84.0f), ToggleSystemOverlay, 26);
            systemOverlay.SetActive(false);
        }

        private void BuildRankingOverlay(Transform parent)
        {
            const int places = 10;
            Image shade = ScreenUIFactory.CreateImage(parent, "RankingOverlay", Vector2.zero,
                new Vector2(ReferenceWidth * 2.0f, ReferenceHeight * 2.0f), UITheme.Shade, true);
            rankingOverlay = shade.gameObject;
            rankingView = FactionRankingView.Create(shade.transform, Vector2.zero, places);
            ScreenUIFactory.CreateButton(rankingView.transform, "閉じる",
                new Vector2(FactionRankingView.Width * 0.5f - 114.0f, FactionRankingView.GetHeight(places) * 0.5f - 48.0f),
                new Vector2(180.0f, 76.0f), () => rankingOverlay.SetActive(false), 24);
            rankingOverlay.SetActive(false);
        }

        private void ShowRanking()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.Military == null)
            {
                return;
            }

            rankingView.Show(new FactionRanking(gameManager.Military), rankingBeforeTurn);
            rankingOverlay.SetActive(true);
            rankingOverlay.transform.SetAsLastSibling();
        }

        private void BuildResultOverlay(Transform parent, GameManager gameManager)
        {
            Image shade = ScreenUIFactory.CreateImage(parent, "ResultOverlay", Vector2.zero,
                new Vector2(ReferenceWidth * 2.0f, ReferenceHeight * 2.0f), UITheme.Shade, true);
            resultOverlay = shade.gameObject;

            Image dialog = ScreenUIFactory.CreatePanel(shade.transform, "ResultDialog", Vector2.zero,
                new Vector2(760.0f, 420.0f));
            resultTitleText = ScreenUIFactory.CreateText(dialog.transform, "ResultTitle", string.Empty,
                new Vector2(0.0f, 130.0f), new Vector2(700.0f, 80.0f), 52, TextAnchor.MiddleCenter, true);
            resultBodyText = ScreenUIFactory.CreateText(dialog.transform, "ResultBody", string.Empty,
                new Vector2(0.0f, 20.0f), new Vector2(680.0f, 120.0f), 24, TextAnchor.MiddleCenter);
            resultBodyText.color = SubtleTextColor;
            ScreenUIFactory.CreateButton(dialog.transform, "タイトルへ戻る", new Vector2(-170.0f, -130.0f),
                new Vector2(320.0f, 88.0f), gameManager.ReturnToTitle, 26);
            ScreenUIFactory.CreateButton(dialog.transform, "地図を見る", new Vector2(170.0f, -130.0f),
                new Vector2(320.0f, 88.0f), () => resultOverlay.SetActive(false), 26);
            resultOverlay.SetActive(false);
        }

        private void BuildRouletteDialog(Transform parent)
        {
            rouletteDialog = RouletteDialogView.Create(parent);
            policyPanel.RouletteRequested += rouletteDialog.ShowAction;
            militaryPanel.RouletteRequested += rouletteDialog.ShowAction;
            militaryPanel.InvasionEventRequested += rouletteDialog.ShowEvent;
            diplomacyPanel.RouletteRequested += rouletteDialog.ShowAction;
        }

        /// <summary>
        /// Opens what waits for the player, one after the other: an event to decide, the special assist, then
        /// the union with the last allies.
        /// </summary>
        private void ShowPendingRoulettes(GameManager gameManager)
        {
            if (gameManager.Military == null || gameManager.IsGameOver)
            {
                return;
            }

            if (gameManager.Military.Events.Pending != null)
            {
                choiceEventDialog.Show(gameManager.Military, gameManager.Economy, () =>
                {
                    RefreshAll(gameManager);
                    ShowPendingRoulettes(gameManager);
                });
                return;
            }

            if (gameManager.Military.Assist.IsPlayerSpinPending)
            {
                rouletteDialog.ShowAssist(gameManager.Military, () =>
                {
                    RefreshAll(gameManager);
                    ShowPendingUnion(gameManager);
                });
                return;
            }

            ShowPendingUnion(gameManager);
        }

        /// <summary>
        /// Opens the union roulette once the player's allies are the only other factions left. It cannot be
        /// put off. A second ally follows when the first one joins.
        /// </summary>
        private void ShowPendingUnion(GameManager gameManager)
        {
            MilitarySystem military = gameManager.Military;
            Faction ally = military == null || gameManager.IsGameOver ? null : military.FindUnionPartner();
            if (ally == null)
            {
                return;
            }

            int territories = military.CountTerritories(ally.Id);
            rouletteDialog.ShowAction(new RouletteRequest
            {
                Title = EconomyFormat.Colored($"統一ルーレット　—　同盟相手 {ally.DisplayName}", UITheme.Notice),
                Description = "残るは同盟相手だけ。成功すれば仲間に加わり、失敗すれば同盟が決裂して敵になります",
                GetChance = boost => RouletteBalance.BoostedChance(
                    military.Diplomacy.EstimateUnion(ally.Id).Chance, boost),
                GetCost = military.GetUnionCost,
                GetBlocker = boost => military.GetUnionBlocker(ally.Id, boost),
                CancelLabel = null,
                Execute = boost =>
                {
                    if (!military.TryUnite(ally.Id, boost, out RouletteRoll roll, out string error))
                    {
                        Debug.LogError($"Could not spin the union roulette: {error}");
                        return null;
                    }

                    return roll.Success
                        ? new RouletteOutcome(roll, "統一に賛同！",
                            $"{ally.DisplayName}の{territories}自治体が\n兵と資金ごと仲間に加わりました")
                        : new RouletteOutcome(roll, "同盟決裂…",
                            $"{ally.DisplayName}は敵になりました\n次のターンから侵攻できます\n（信用は下がりません）");
                },
                Finished = () =>
                {
                    RefreshAll(gameManager);
                    CheckGameOver(gameManager);
                    ShowPendingUnion(gameManager);
                },
            });
        }

        private void RefreshAll(GameManager gameManager)
        {
            UpdateStatusBar(gameManager);
            RefreshOfferBadge(gameManager);
            militaryPanel?.Refresh();
            diplomacyPanel?.RefreshForNewTurn();
            mapView?.ShowFactions(gameManager.Military, gameManager.Economy);
            ShowMunicipality(shownMunicipalityId);
            if (policyPanel != null && policyPanel.gameObject.activeSelf)
            {
                // The territory may have been lost since the last turn.
                EnsurePlayerTerritoryShown(gameManager);
                policyPanel.Refresh();
            }
        }

        /// <summary>Shows the victory or defeat screen once the game has ended.</summary>
        private void CheckGameOver(GameManager gameManager)
        {
            MilitarySystem military = gameManager.Military;
            if (military == null || resultOverlay == null || !gameManager.IsGameOver)
            {
                return;
            }

            string date = EconomyBalance.FormatTurnDate(gameManager.CurrentTurn);
            if (military.HasPlayerWon)
            {
                resultTitleText.text = EconomyFormat.Colored("東京統一！", UITheme.Notice);
                resultBodyText.text =
                    $"{date}、{military.PlayerFaction.DisplayName}は東京都の全62自治体を統一しました。\n" +
                    $"総人口 {EconomyFormat.Population((int)military.GetTotalPopulation(military.PlayerFaction.Id))}";
            }
            else
            {
                resultTitleText.text = EconomyFormat.Colored("滅亡", EconomyFormat.LossColor);
                resultBodyText.text = $"{date}、{military.PlayerFaction.DisplayName}は領土をすべて失いました。";
            }

            resultOverlay.SetActive(true);
            resultOverlay.transform.SetAsLastSibling();
        }

        /// <summary>
        /// Tells the player that its empire fell because it could not pay its troops. A fall in battle is
        /// shown on the map.
        /// </summary>
        private void ShowCollapse(MilitarySystem military)
        {
            foreach (CollapseResult collapse in military.TurnEndCollapses)
            {
                if (collapse.FactionId != military.PlayerFaction.Id || military.IsPlayerDefeated)
                {
                    continue;
                }

                resultTitleText.text = EconomyFormat.Colored("帝国崩壊", EconomyFormat.LossColor);
                resultBodyText.text =
                    $"兵の維持費を払えず、{collapse.FreedIds.Count}自治体が独立しました。\n" +
                    $"{military.GetCapital(collapse.FactionId).Name}だけで再出発します。" +
                    $"{MilitaryBalance.CollapseTruceTurns}か月は攻められません。";
                resultOverlay.SetActive(true);
                resultOverlay.transform.SetAsLastSibling();
            }
        }

        private void SelectMenu(string label)
        {
            foreach (KeyValuePair<string, Button> entry in menuButtons)
            {
                ScreenUIFactory.SetButtonState(entry.Value, entry.Key == label, true);
            }
        }

        private void ShowMap()
        {
            SelectMenu("マップ");
            HideReport();
            detailPanel.SetActive(true);
            policyPanel?.Hide();
            militaryPanel?.Hide();
            diplomacyPanel?.Hide();
            if (mapView != null)
            {
                mapView.gameObject.SetActive(true);
                mapView.ShowWholeMainland();
            }
        }

        /// <summary>
        /// Opens the 内政, 経済 or ご当地 screen for the municipality shown on the right. If it is not the
        /// player's, both change to the player's capital, so that they always show the same place.
        /// </summary>
        private void ShowPolicies(PolicyCategory category)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.Economy == null || policyPanel == null)
            {
                return;
            }

            SelectMenu(EconomyFormat.GetCategoryLabel(category));
            HideReport();
            detailPanel.SetActive(false);
            militaryPanel?.Hide();
            diplomacyPanel?.Hide();
            if (mapView != null)
            {
                mapView.gameObject.SetActive(false);
            }

            EnsurePlayerTerritoryShown(gameManager);
            gameManager.Economy.TryGetState(shownMunicipalityId, out MunicipalityState target);
            policyPanel.Show(gameManager.Economy, category, target ?? gameManager.Economy.Player);
        }

        private void EnsurePlayerTerritoryShown(GameManager gameManager)
        {
            EconomySystem economy = gameManager.Economy;
            if (!economy.TryGetState(shownMunicipalityId, out MunicipalityState shown) ||
                !economy.IsPlayerTerritory(shown))
            {
                SelectMunicipality(economy.Player.Id);
            }
        }

        /// <summary>
        /// Opens the 軍事 screen for the municipality shown on the right: from it if it is the player's,
        /// or ready to attack it if it borders the player's land. Otherwise the last base stays.
        /// </summary>
        private void ShowMilitary()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.Military == null || militaryPanel == null)
            {
                return;
            }

            SelectMenu("軍事");
            HideReport();
            detailPanel.SetActive(false);
            policyPanel?.Hide();
            diplomacyPanel?.Hide();
            if (mapView != null)
            {
                mapView.gameObject.SetActive(false);
            }

            militaryPanel.Show(gameManager.Military, gameManager.Economy, gameManager.Municipalities,
                shownMunicipalityId ?? gameManager.Economy.Player.Id);
        }

        /// <summary>
        /// Opens the 外交 screen with a waiting proposal chosen, or else the ruler of the municipality
        /// shown on the right.
        /// </summary>
        private void ShowDiplomacy()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.Military == null || diplomacyPanel == null)
            {
                return;
            }

            SelectMenu("外交");
            HideReport();
            detailPanel.SetActive(false);
            policyPanel?.Hide();
            militaryPanel?.Hide();
            if (mapView != null)
            {
                mapView.gameObject.SetActive(false);
            }

            string factionId = gameManager.Military.Diplomacy.Offers.Count == 0 && shownMunicipalityId != null &&
                               gameManager.Economy.TryGetState(shownMunicipalityId, out MunicipalityState shown)
                ? shown.OwnerId
                : null;
            diplomacyPanel.Show(gameManager.Military, gameManager.Economy, factionId);
        }

        private void OnDiplomacyChanged()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return;
            }

            // Gifts and intrigues cost money, and an intrigue can bring troops.
            UpdateStatusBar(gameManager);
            RefreshOfferBadge(gameManager);
            mapView?.ShowFactions(gameManager.Military, gameManager.Economy);
            ShowMunicipality(shownMunicipalityId);
            // The last enemy may just have become an ally.
            ShowPendingUnion(gameManager);
        }

        /// <summary>Shows on the 外交 menu button how many proposals wait for an answer.</summary>
        private void RefreshOfferBadge(GameManager gameManager)
        {
            int count = gameManager.Military == null ? 0 : gameManager.Military.Diplomacy.Offers.Count;
            menuButtons["外交"].GetComponentInChildren<Text>().text = count > 0 ? $"外交（{count}）" : "外交";
        }

        private void OnMilitaryChanged()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return;
            }

            UpdateStatusBar(gameManager);
            RefreshOfferBadge(gameManager);
            mapView?.ShowFactions(gameManager.Military, gameManager.Economy);
            ShowMunicipality(militaryPanel.BaseId);
            CheckGameOver(gameManager);
            ShowPendingUnion(gameManager);
        }

        private void OnPolicyExecuted(PolicyResult result)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return;
            }

            UpdateStatusBar(gameManager);
            ShowMunicipality(shownMunicipalityId);
        }

        private void ToggleSystemOverlay()
        {
            if (systemOverlay == null)
            {
                return;
            }

            bool show = !systemOverlay.activeSelf;
            systemOverlay.SetActive(show);
            if (show)
            {
                systemNoteText.text = DescribeManualSave(null);
                systemOverlay.transform.SetAsLastSibling();
            }
        }

        private void SaveGame()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.SaveGame(SaveSlot.Manual, out string error))
            {
                systemNoteText.text = EconomyFormat.Colored("保存に失敗しました", EconomyFormat.LossColor);
                return;
            }

            systemNoteText.text = DescribeManualSave("保存しました");
        }

        /// <summary>The system dialog's note: when the manual save was made, and how autosave works.</summary>
        private static string DescribeManualSave(string headline)
        {
            SaveSummary save = SaveManager.ReadSummary(SaveSlot.Manual);
            string saved = save == null
                ? "セーブデータはまだありません"
                : $"セーブ：{EconomyBalance.FormatTurnDate(save.Turn)}（{save.SavedAtLocal:MM/dd HH:mm}）";
            if (headline != null)
            {
                saved = EconomyFormat.Colored(headline, UITheme.Notice) + "　" + saved;
            }

            return saved + "\n毎ターンとタイトルへ戻る時に自動でも保存されます";
        }

        private void AdvanceTurn()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null && gameManager.IsGameOver)
            {
                CheckGameOver(gameManager);
                return;
            }

            // The next ranking shows how the places changed since now.
            FactionRanking ranking = gameManager != null && gameManager.Military != null
                ? new FactionRanking(gameManager.Military)
                : null;
            if (gameManager == null || !gameManager.AdvanceTurn())
            {
                Debug.LogError("Could not advance the turn because no game is active.");
                return;
            }

            rankingBeforeTurn = ranking;
            // The turn's news and values wait until the map has shown how they came about.
            PlayInvasions(gameManager, gameManager.Military.TurnEndBattles, ranking, () =>
            {
                RefreshAll(gameManager);
                ShowTurnReport(gameManager.Economy.LastReport, gameManager.Military.Diplomacy.Offers.Count);
                CheckGameOver(gameManager);
                ShowPendingRoulettes(gameManager);
                ShowCollapse(gameManager.Military);
            });
        }

        private void PlayPlayerInvasion(BattleResult battle, System.Action onFinished)
        {
            PlayInvasions(GameManager.Instance, new[] { battle }, null, onFinished);
        }

        /// <summary>
        /// Plays invasions on the map, which still shows how things stood before them. A panel that
        /// covers the map makes way and comes back before <paramref name="onFinished"/>.
        /// </summary>
        /// <param name="rankingBefore">The ranking before the turn, or null for the player's own invasion.</param>
        private void PlayInvasions(GameManager gameManager, IReadOnlyList<BattleResult> battles,
            FactionRanking rankingBefore, System.Action onFinished)
        {
            if (invasionAnimator == null || !InvasionAnimator.HasBattleToShow(gameManager.Military, battles))
            {
                onFinished();
                return;
            }

            HideReport();
            var covering = new List<GameObject>();
            foreach (Component panel in new Component[] { policyPanel, militaryPanel, diplomacyPanel })
            {
                if (panel != null && panel.gameObject.activeSelf)
                {
                    covering.Add(panel.gameObject);
                    panel.gameObject.SetActive(false);
                }
            }

            mapView.gameObject.SetActive(true);
            detailPanel.SetActive(true);
            invasionAnimator.Play(gameManager.Military, gameManager.Economy, battles, rankingBefore, () =>
            {
                foreach (GameObject panel in covering)
                {
                    panel.SetActive(true);
                }

                mapView.gameObject.SetActive(covering.Count == 0);
                detailPanel.SetActive(covering.Count == 0);
                onFinished();
            });
        }

        private void ShowTurnReport(TurnReport report, int offerCount)
        {
            if (report == null)
            {
                return;
            }

            Color populationColor = report.PopulationChange >= 0 ? EconomyFormat.GainColor : EconomyFormat.LossColor;
            var builder = new StringBuilder();
            builder.Append($"<b>{EconomyBalance.FormatTurnDate(report.NewTurn)}になりました</b>\n");
            builder.Append($"税収 {EconomyFormat.Colored(EconomyFormat.SignedMoney(report.Income), EconomyFormat.GainColor)}\n");
            if (report.Upkeep > 0.0f)
            {
                builder.Append($"兵の維持 {EconomyFormat.Colored(EconomyFormat.SignedMoney(-report.Upkeep), EconomyFormat.LossColor)}\n");
            }

            if (report.GoverningLosses > 0)
            {
                builder.Append($"統治コスト {EconomyFormat.Colored(EconomyFormat.SignedPeople(-report.GoverningLosses), EconomyFormat.LossColor)}\n");
            }

            if (report.RecoveredTroops > 0)
            {
                builder.Append($"兵の回復 {EconomyFormat.Colored(EconomyFormat.SignedPeople(report.RecoveredTroops), EconomyFormat.GainColor)}\n");
            }

            builder.Append($"人口 {EconomyFormat.Colored(EconomyFormat.SignedPeople(report.PopulationChange), populationColor)}");
            if (offerCount > 0)
            {
                builder.Append('\n').Append(EconomyFormat.Colored($"外交の提案が{offerCount}件届いています",
                    UITheme.Notice));
            }

            AppendNews(builder, report.News);
            AppendNearbyEvents(builder, report.NearbyEvents);
            ShowReport(builder.ToString());
        }

        /// <summary>The turn's battles and pacts: those involving the player first, at most MaxNews.</summary>
        private static void AppendNews(StringBuilder builder, List<string> news)
        {
            if (news == null || news.Count == 0)
            {
                return;
            }

            GameManager gameManager = GameManager.Instance;
            string playerName = gameManager?.Military?.PlayerFaction.DisplayName;
            var ordered = new List<string>();
            foreach (string item in news)
            {
                if (playerName != null && item.Contains(playerName))
                {
                    ordered.Add(EconomyFormat.Colored(item, UITheme.Notice));
                }
            }

            foreach (string item in news)
            {
                if (playerName == null || !item.Contains(playerName))
                {
                    ordered.Add(item);
                }
            }

            builder.Append($"\n\n<size=20>ニュース（{news.Count}件）");
            for (int index = 0; index < Mathf.Min(MaxNews, ordered.Count); index++)
            {
                builder.Append("\n・").Append(ordered[index]);
            }

            builder.Append("</size>");
        }

        private static void AppendNearbyEvents(StringBuilder builder, List<string> events)
        {
            if (events.Count == 0)
            {
                return;
            }

            builder.Append("\n\n<size=20>隣の勢力の出来事");
            for (int index = 0; index < Mathf.Min(MaxNearbyEvents, events.Count); index++)
            {
                builder.Append("\n・").Append(events[index]);
            }

            builder.Append("</size>");
        }

        private void ShowPlayerMunicipality()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                return;
            }

            // The capital, because the municipality chosen at the start may have been lost.
            string capitalId = gameManager.Economy?.Player.Id ?? gameManager.PlayerMunicipalityId;
            mapView?.FocusOn(capitalId);
            SelectMunicipality(capitalId);
        }

        private void SelectMunicipality(string municipalityId)
        {
            if (mapView != null)
            {
                // The map raises MunicipalitySelected, which updates the panel.
                mapView.Select(municipalityId);
            }
            else
            {
                ShowMunicipality(municipalityId);
            }
        }

        private void UpdateStatusBar(GameManager gameManager)
        {
            EconomySystem economy = gameManager.Economy;
            if (economy == null)
            {
                Debug.LogError("The economy has not been set up for this game.");
                return;
            }

            MunicipalityState player = economy.Player;
            MunicipalitySnapshot before = economy.DeltaBase;
            turnText.text = gameManager.CurrentTurn.ToString();
            dateText.text = $"ターン　{EconomyBalance.FormatTurnDate(gameManager.CurrentTurn)}";

            int people = player.Population - before.Population;
            SetStatus("人口", EconomyFormat.Population(player.Population),
                EconomyFormat.Delta(EconomyFormat.SignedPeople(people), people, 1.0f));
            float money = player.Treasury - before.Treasury;
            SetStatus("資金", EconomyFormat.Money(player.Treasury),
                EconomyFormat.Delta(EconomyFormat.SignedMoney(money), money, 0.05f));
            if (gameManager.Military != null)
            {
                int troops = gameManager.Military.GetTotalTroops(gameManager.Military.PlayerFaction.Id);
                int troopChange = troops - gameManager.Military.PlayerTroopsAtTurnStart;
                SetStatus("兵力", troops < 100000 ? $"{troops:N0}人" : EconomyFormat.Population(troops),
                    EconomyFormat.Delta(EconomyFormat.SignedPeople(troopChange), troopChange, 1.0f));
            }

            SetRatingStatus("経済", player.Economy, before.Economy);
            SetRatingStatus("治安", player.Security, before.Security);
            SetRatingStatus("安定", player.Stability, before.Stability);
        }

        private void SetStatus(string label, string value, string delta)
        {
            statusValues[label].text = value;
            statusDeltas[label].text = delta;
        }

        private void SetRatingStatus(string label, float value, float before)
        {
            float change = value - before;
            SetStatus(label, $"{value:0.0}",
                EconomyFormat.Delta(EconomyFormat.SignedRating(change), change, 0.05f));
        }

        private void ShowMunicipality(string municipalityId)
        {
            GameManager gameManager = GameManager.Instance;
            MunicipalityData municipality = null;
            MunicipalityState state = null;
            bool isOther = shownMunicipalityId != municipalityId;
            shownMunicipalityId = municipalityId;
            if (gameManager == null || municipalityId == null ||
                !gameManager.Municipalities.TryGetById(municipalityId, out municipality) ||
                gameManager.Economy == null || !gameManager.Economy.TryGetState(municipalityId, out state))
            {
                selectedNameText.text = "未選択";
                badgeText.text = string.Empty;
                factTable.Hide();
                ratingTable.Hide();
                detailText.text = "地図の自治体をタップしてください";
                FitScrollText(detailItems, detailText, 14.0f, true);
                return;
            }

            selectedNameText.text = municipality.Name;
            badgeText.text = DescribeRelation(gameManager, municipality.Id);
            bool holdsMoney = gameManager.Military == null || gameManager.Military.IsCapital(state);
            factTable.ShowFacts(
                EconomyFormat.Population(state.Population),
                $"{state.Troops:N0}人",
                holdsMoney ? EconomyFormat.Money(state.Treasury) : "首都に集約",
                EconomyFormat.Money(state.Revenue));
            ratingTable.ShowRatings(state.Economy, state.Industry, state.Infrastructure, state.Security, state.Military,
                state.Diplomacy, state.Stability);
            detailText.text =
                DescribeAssist(gameManager.Military, state) +
                DescribeSpecialty(gameManager.Military, state) +
                $"{MunicipalityLabels.GetRegionLabel(municipality.Region)}の{MunicipalityLabels.GetTypeLabel(municipality.Type)}・" +
                $"毎ターン税収 {EconomyFormat.Money(gameManager.Economy.GetMonthlyIncome(state))}\n" +
                DescribeSeaRoute(gameManager, municipality.Id) +
                DescribeNeighbors(gameManager, municipality.Id);
            FitScrollText(detailItems, detailText, detailTextTop, isOther);

            if (policyPanel != null && gameManager.Economy.IsPlayerTerritory(state))
            {
                policyPanel.SetTarget(state);
            }
        }

        private static string DescribeRelation(GameManager gameManager, string municipalityId)
        {
            MilitarySystem military = gameManager.Military;
            if (military == null || !gameManager.Economy.TryGetState(municipalityId, out MunicipalityState state))
            {
                return string.Empty;
            }

            Faction owner = military.GetOwner(state);
            // The map's colours are too deep for text on a dark panel.
            Color color = Color.Lerp(TokyoMapView.GetFactionColor(military, owner), Color.white, 0.4f);
            string label;
            if (owner != null && owner.IsPlayer)
            {
                label = military.IsCapital(state) ? "★ 自勢力の首都" : "自勢力の領土";
            }
            else
            {
                string ownerLabel = owner == null ? string.Empty
                    : owner.Id == municipalityId && military.CountTerritories(owner.Id) == 1 ? "独立自治体"
                    : military.IsCapital(state) ? $"{owner.DisplayName}の首都"
                    : $"{owner.DisplayName}の領土";
                MunicipalityState source = military.FindBestPlayerSource(municipalityId);
                string attack = source != null
                    ? $"\n{source.Name}から侵攻可（勝率{military.EstimateWinChance(source, state) * 100.0f:0}%）"
                    : string.Empty;
                label = ownerLabel + DescribePact(military, owner) + attack;
            }

            return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{label}</color>";
        }

        /// <summary>
        /// 地の利, and the truce or guard that the municipality's ruler got from a special assist with the
        /// time left, and a disruption by an intrigue, as a line of the detail text (empty for none).
        /// </summary>
        private static string DescribeAssist(MilitarySystem military, MunicipalityState state)
        {
            Faction owner = military?.GetOwner(state);
            if (owner == null)
            {
                return string.Empty;
            }

            int turn = military.Diplomacy.CurrentTurn;
            var effects = new List<string>();
            if (military.HasHomeGround(state))
            {
                effects.Add($"地の利 防御{MilitaryBalance.HomeGroundFactor:0}倍");
            }

            if (military.IsUnderTruce(owner))
            {
                effects.Add($"停戦（あと{owner.TruceUntilTurn - turn}か月）");
            }

            if (military.IsGuarded(owner))
            {
                effects.Add($"防御{owner.GuardFactor:0.0}倍（あと{owner.GuardUntilTurn - turn}か月）");
            }

            if (military.IsDisrupted(owner))
            {
                effects.Add($"かく乱 防御−{IntrigueBalance.DisruptDefenseLoss * 100.0f:0}%（あと{owner.DisruptedUntilTurn - turn}か月）");
            }

            return effects.Count == 0
                ? string.Empty
                : EconomyFormat.Colored(string.Join("・", effects), UITheme.Notice) + "\n";
        }

        /// <summary>
        /// The local ability while it works, and the running local policy, as lines of the detail text.
        /// </summary>
        private static string DescribeSpecialty(MilitarySystem military, MunicipalityState state)
        {
            if (state.Specialty == null)
            {
                return string.Empty;
            }

            string text = military == null || military.IsCapital(state)
                ? $"能力「{state.Specialty.AbilityName}」\n　{LocalFormat.DescribeAbility(state.Specialty, state.Industry)}\n"
                : string.Empty;
            if (state.LocalPolicyTurnsLeft > 0)
            {
                text += $"ご当地政策を実施中（あと{state.LocalPolicyTurnsLeft}か月）\n";
            }

            return text.Length == 0 ? text : EconomyFormat.Colored(text.TrimEnd('\n'), UITheme.Notice) + "\n";
        }

        private static string DescribePact(MilitarySystem military, Faction owner)
        {
            string playerId = military.PlayerFaction.Id;
            switch (military.Diplomacy.GetPact(playerId, owner?.Id))
            {
                case PactKind.Alliance:
                    return "・" + EconomyFormat.Colored("同盟中", TokyoMapView.AllyBorderColor);
                case PactKind.NonAggression:
                    return "・" + EconomyFormat.Colored(
                        $"不可侵条約（残り{military.Diplomacy.GetTurnsLeft(playerId, owner.Id)}か月）",
                        TokyoMapView.NonAggressionBorderColor);
                default:
                    return string.Empty;
            }
        }

        private static string DescribeSeaRoute(GameManager gameManager, string municipalityId)
        {
            string playerId = gameManager.PlayerMunicipalityId;
            if (municipalityId != playerId && gameManager.Adjacency != null &&
                gameManager.Adjacency.TryGetLink(playerId, municipalityId, out AdjacencyLink link) && link.IsSea)
            {
                return $"自分との航路: {link.Route}\n";
            }

            return string.Empty;
        }

        private static string DescribeNeighbors(GameManager gameManager, string municipalityId)
        {
            if (gameManager.Adjacency == null)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            AppendNeighbors(builder, gameManager, "陸の隣接",
                gameManager.Adjacency.GetNeighborIds(municipalityId, AdjacencyLink.KindLand));
            AppendNeighbors(builder, gameManager, "海路",
                gameManager.Adjacency.GetNeighborIds(municipalityId, AdjacencyLink.KindSea));
            return builder.ToString();
        }

        private static void AppendNeighbors(StringBuilder builder, GameManager gameManager, string title,
            List<string> neighborIds)
        {
            if (neighborIds == null || neighborIds.Count == 0)
            {
                return;
            }

            var names = new List<string>();
            foreach (string neighborId in neighborIds)
            {
                names.Add(gameManager.Municipalities.TryGetById(neighborId, out MunicipalityData neighbor)
                    ? neighbor.Name
                    : neighborId);
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append($"{title}（{names.Count}）: {string.Join("、", names)}");
        }
    }
}
