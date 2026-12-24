using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The 軍事 screen that covers the map and the details: the base and its troops on the left, its
    /// neighbours on the right. It works on one of the player's territories at a time
    /// (the 拠点): raise troops there (部隊編成), train them, and send them into a neighbouring
    /// municipality (侵攻) or to a neighbouring territory of the player's own (移動). 一括編成 raises troops in
    /// all of the player's territories.
    /// </summary>
    public sealed class MilitaryPanelView : MonoBehaviour
    {
        private const string AllyMark = "<size=17>＋同盟</size>";
        private static readonly Color CardColor = UITheme.Card;
        private static readonly Color TargetRowColor = UITheme.SelectedCard;
        private static readonly Color SubtleTextColor = UITheme.SubtleText;
        private static readonly Color MilitaryColor = UITheme.Military;
        private static readonly Color InvadeColor = UITheme.Danger;
        private static readonly Color MoveColor = UITheme.Neutral;

        private const float RowHeight = 96.0f;
        private const float ButtonHeight = 80.0f;
        private const float ColumnWidth = 500.0f;
        private const float ColumnGap = 12.0f;

        /// <summary>How many failed territories the result of a 一括編成 names.</summary>
        private const int MaxNamedTerritories = 6;

        private readonly List<GameObject> rows = new List<GameObject>();

        private MilitarySystem military;
        private EconomySystem economy;
        private MunicipalityManager municipalities;
        private Vector2 size;
        private Vector2 rowSize;
        private Text titleText;
        private Text summaryText;
        private Text baseText;
        private Text recruitText;
        private Text trainingText;
        private Text resultText;
        private Button recruitButton;
        private Button bulkRecruitButton;
        private Button trainingButton;
        private RectTransform rowArea;
        private string baseId;
        private string targetId;

        /// <summary>Raised after any action that changes money, troops or territories.</summary>
        public event Action Changed;

        /// <summary>
        /// Raised when the player has seen how an invasion ended, to play it on the map. The receiver
        /// must call the action when it is done, with this panel showing again.
        /// </summary>
        public event Action<BattleResult, Action> InvasionFought;

        /// <summary>Raised when the player tries an action, to open the roulette window.</summary>
        internal event Action<RouletteRequest> RouletteRequested;

        /// <summary>Raised when the player sets out for an invasion, to open the event roulette.</summary>
        internal event Action<InvasionEventRequest> InvasionEventRequested;

        /// <summary>The territory the panel is working on.</summary>
        public string BaseId => baseId;

        public static MilitaryPanelView Create(Transform parent, Vector2 position, Vector2 size)
        {
            Image background = ScreenUIFactory.CreatePanel(parent, "MilitaryPanel", position, size);
            // Taps must not reach what the panel covers.
            background.raycastTarget = true;
            MilitaryPanelView view = background.gameObject.AddComponent<MilitaryPanelView>();
            view.size = size;
            view.Build();
            return view;
        }

        /// <summary>
        /// Shows the panel for <paramref name="selectedId"/>: the player's own territory becomes the
        /// base; an enemy municipality becomes the target, attacked from the best neighbouring territory.
        /// </summary>
        public void Show(MilitarySystem militarySystem, EconomySystem economySystem,
            MunicipalityManager municipalityManager, string selectedId)
        {
            military = militarySystem;
            economy = economySystem;
            municipalities = municipalityManager;
            targetId = null;
            resultText.text = string.Empty;

            if (military.IsPlayerTerritory(selectedId))
            {
                baseId = selectedId;
            }
            else
            {
                MunicipalityState source = military.FindBestPlayerSource(selectedId);
                if (source != null)
                {
                    baseId = source.Id;
                    targetId = selectedId;
                }
                else if (baseId == null || !military.IsPlayerTerritory(baseId))
                {
                    baseId = economy.Player.Id;
                }
            }

            gameObject.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (military == null || !gameObject.activeSelf)
            {
                return;
            }

            if (baseId == null || !military.IsPlayerTerritory(baseId))
            {
                baseId = economy.Player.Id;
            }

            Faction player = military.PlayerFaction;
            titleText.text = $"軍事　—　{player.DisplayName}";
            economy.TryGetState(baseId, out MunicipalityState territory);
            string type = territory.Data.Type;
            int governing = military.GetGoverningLosses(player.Id);
            string governingText = governing > 0
                ? "・統治コスト " + EconomyFormat.Colored($"−{governing:N0}人", EconomyFormat.LossColor)
                : string.Empty;
            summaryText.text =
                $"資金 <b>{EconomyFormat.Money(economy.Player.Treasury)}</b>　　" +
                $"総兵力 <b>{military.GetTotalTroops(player.Id):N0}人</b>　　" +
                $"領土 {military.CountTerritories(player.Id)}　　" +
                $"兵の維持費 {EconomyFormat.Money(military.GetUpkeep(player.Id))}{governingText}/ターン\n" +
                $"<size=18>侵攻では拠点の兵の{MilitaryBalance.AttackShare * 100.0f:0}%と、他の領土の兵の" +
                $"{MilitaryBalance.SupportShare * 100.0f:0}%が出撃します。" +
                $"{MunicipalityLabels.GetTypeLabel(type)}からの出陣は" +
                EconomyFormat.Colored($"戦力 −{RouletteBalance.SortieMilitaryRate(type) * 100.0f:0}%・" +
                                      $"資金 −{RouletteBalance.SortieFinanceRate(type) * 100.0f:0}%",
                    EconomyFormat.LossColor) + "</size>";

            string capitalMark = military.IsCapital(territory) ? "（首都）" : string.Empty;
            baseText.text =
                $"<size=26><b>{territory.Name}{capitalMark}</b></size>\n兵力 {territory.Troops:N0} / " +
                $"{MilitaryBalance.TroopCap(territory):N0}人　練度 {territory.Military:0}" +
                (military.HasHomeGround(territory)
                    ? "　" + EconomyFormat.Colored($"地の利 防御{MilitaryBalance.HomeGroundFactor:0}倍", UITheme.Notice)
                    : string.Empty);

            RefreshActionCards(territory);
            RebuildRows(territory);
        }

        private void Build()
        {
            float top = size.y * 0.5f;
            float innerWidth = size.x - 40.0f;

            ScreenUIFactory.CreateImage(transform, "MilitaryTitleAccent",
                new Vector2(-innerWidth * 0.5f + 4.0f, top - 32.0f), new Vector2(8.0f, 38.0f), UITheme.Primary);
            titleText = ScreenUIFactory.CreateText(transform, "MilitaryTitle", string.Empty,
                new Vector2(10.0f, top - 32.0f), new Vector2(innerWidth - 20.0f, 44.0f), 32, TextAnchor.MiddleLeft,
                true);
            summaryText = ScreenUIFactory.CreateText(transform, "MilitarySummary", string.Empty,
                new Vector2(0.0f, top - 82.0f), new Vector2(innerWidth, 56.0f), 21, TextAnchor.MiddleLeft);

            float areaTop = top - 116.0f;
            float areaBottom = -top + 42.0f;
            float columnX = (ColumnWidth - innerWidth) * 0.5f;

            // Base selector: the arrows step through the player's territories, front line first.
            const float baseHeight = 92.0f;
            Image baseRow = ScreenUIFactory.CreateCard(transform, "BaseRow",
                new Vector2(columnX, areaTop - baseHeight * 0.5f), new Vector2(ColumnWidth, baseHeight), CardColor);
            var arrowSize = new Vector2(80.0f, ButtonHeight);
            float arrowX = ColumnWidth * 0.5f - arrowSize.x * 0.5f - 6.0f;
            ScreenUIFactory.CreateButton(baseRow.transform, "◀", new Vector2(-arrowX, 0.0f), arrowSize,
                () => StepBase(-1), 30);
            ScreenUIFactory.CreateButton(baseRow.transform, "▶", new Vector2(arrowX, 0.0f), arrowSize,
                () => StepBase(1), 30);
            baseText = ScreenUIFactory.CreateText(baseRow.transform, "BaseText", string.Empty, Vector2.zero,
                new Vector2(ColumnWidth - 184.0f, baseHeight - 8.0f), 19, TextAnchor.MiddleCenter);

            const float gap = 8.0f;
            float cardHeight = (areaTop - areaBottom - baseHeight - gap * 2.0f) * 0.5f;
            var cardSize = new Vector2(ColumnWidth, cardHeight);
            float cardY = areaTop - baseHeight - gap - cardHeight * 0.5f;
            BuildActionCard("部隊編成", new Vector2(columnX, cardY), cardSize, Recruit, out recruitText, out recruitButton);
            BuildBulkRecruitButton();
            BuildActionCard("軍事訓練", new Vector2(columnX, cardY - cardHeight - gap), cardSize, Train,
                out trainingText, out trainingButton);

            float listWidth = innerWidth - ColumnWidth - ColumnGap;
            float listX = (innerWidth - listWidth) * 0.5f;
            const float captionHeight = 34.0f;
            ScreenUIFactory.CreateText(transform, "NeighborCaption", "隣接する自治体（侵攻・兵の移動）",
                new Vector2(listX, areaTop - captionHeight * 0.5f), new Vector2(listWidth, captionHeight), 22,
                TextAnchor.MiddleLeft, true);
            float listTop = areaTop - captionHeight - 4.0f;
            rowSize = new Vector2(listWidth - 32.0f, RowHeight);
            rowArea = ScreenUIFactory.CreateScrollGrid(transform, "NeighborList",
                new Vector2(listX, (listTop + areaBottom) * 0.5f), new Vector2(listWidth, listTop - areaBottom),
                rowSize, new Vector2(0.0f, 8.0f), 1);

            resultText = ScreenUIFactory.CreateText(transform, "MilitaryResult", string.Empty,
                new Vector2(0.0f, -top + 22.0f), new Vector2(innerWidth, 32.0f), 20, TextAnchor.MiddleLeft, true);
        }

        private void BuildActionCard(string title, Vector2 position, Vector2 cardSize,
            UnityEngine.Events.UnityAction action, out Text body, out Button button)
        {
            Image card = ScreenUIFactory.CreateCard(transform, title + "Card", position, cardSize, CardColor);
            const float padding = 14.0f;
            const float buttonWidth = 176.0f;
            float textWidth = cardSize.x - buttonWidth - padding * 3.0f;
            float textX = -cardSize.x * 0.5f + padding + textWidth * 0.5f;
            ScreenUIFactory.CreateText(card.transform, "Title", title, new Vector2(textX, cardSize.y * 0.5f - 26.0f),
                new Vector2(textWidth, 36.0f), 26, TextAnchor.MiddleLeft, true);
            body = ScreenUIFactory.CreateText(card.transform, "Body", string.Empty,
                new Vector2(textX, -20.0f), new Vector2(textWidth, cardSize.y - 56.0f), 20, TextAnchor.MiddleLeft);
            button = ScreenUIFactory.CreateButton(card.transform, title,
                new Vector2((cardSize.x - buttonWidth) * 0.5f - padding, 0.0f), new Vector2(buttonWidth, ButtonHeight),
                action, 24);
        }

        /// <summary>Puts 一括編成 above the card's own button, which makes room for it.</summary>
        private void BuildBulkRecruitButton()
        {
            const float offset = ButtonHeight * 0.5f + 5.0f;
            RectTransform single = (RectTransform)recruitButton.transform;
            float x = single.anchoredPosition.x;
            single.anchoredPosition = new Vector2(x, -offset);
            bulkRecruitButton = ScreenUIFactory.CreateButton(single.parent, "一括編成", new Vector2(x, offset),
                single.sizeDelta, RecruitAll, 24);
        }

        private void RefreshActionCards(MunicipalityState territory)
        {
            string playerId = military.PlayerFaction.Id;
            bulkRecruitButton.gameObject.SetActive(military.CountTerritories(playerId) > 1);
            string bulkBlocker = military.GetBulkRecruitBlocker(playerId);
            SetActionButton(bulkRecruitButton, bulkBlocker,
                $"一括編成\n<size=19>{military.GetBulkRecruitTargets(playerId).Count}か所</size>", MilitaryColor);

            int amount = MilitaryBalance.RecruitAmount(territory);
            recruitText.text =
                $"兵 {EconomyFormat.Colored($"+{amount:N0}人", EconomyFormat.GainColor)}（上限の25%）\n" +
                $"費用 {EconomyFormat.Money(military.GetRecruitCost(territory))}　" +
                $"成功率 {RouletteBalance.RecruitChance * 100.0f:0}%\n" +
                $"<size=18>{EconomyFormat.BoostHint(RouletteBalance.RecruitChance)}</size>\n" +
                $"<size=18>上限は15〜64歳人口から</size>";
            SetActionButton(recruitButton, military.GetRecruitBlocker(territory), "編成する", MilitaryColor);

            float current = territory.Military;
            float gain = Mathf.Min(EconomyBalance.PolicyGain(MilitaryBalance.TrainingGain, current),
                MunicipalityState.MaxRating - current);
            trainingText.text =
                $"練度 {current:0}→{EconomyFormat.Colored($"{current + gain:0.0}", EconomyFormat.GainColor)}" +
                $"\n<size=18>戦闘力 ×{MilitaryBalance.Quality(current):0.00}→×{MilitaryBalance.Quality(current + gain):0.00}</size>\n" +
                $"費用 {EconomyFormat.Money(military.GetTrainingCost(territory))}　" +
                $"成功率 {RouletteBalance.TrainingChance * 100.0f:0}%\n" +
                $"<size=18>{EconomyFormat.BoostHint(RouletteBalance.TrainingChance)}</size>";
            SetActionButton(trainingButton, military.GetTrainingBlocker(territory), "訓練する", MilitaryColor);
        }

        private static void SetActionButton(Button button, string blocker, string label, Color color)
        {
            button.interactable = blocker == null;
            ((Image)button.targetGraphic).color = blocker == null ? color : UITheme.MutedButton;
            button.GetComponentInChildren<Text>().text = blocker ?? label;
        }

        private void RebuildRows(MunicipalityState territory)
        {
            foreach (GameObject row in rows)
            {
                Destroy(row);
            }

            rows.Clear();
            if (military.Adjacency == null)
            {
                return;
            }

            // The chosen target first, then enemies, then the player's own territories.
            var links = new List<AdjacencyLink>(military.Adjacency.GetLinks(territory.Id));
            links.Sort((a, b) => RowOrder(territory, a).CompareTo(RowOrder(territory, b)));
            foreach (AdjacencyLink link in links)
            {
                if (economy.TryGetState(link.GetOther(territory.Id), out MunicipalityState neighbor))
                {
                    rows.Add(BuildRow(territory, neighbor, link));
                }
            }
        }

        private int RowOrder(MunicipalityState territory, AdjacencyLink link)
        {
            string otherId = link.GetOther(territory.Id);
            if (otherId == targetId)
            {
                return 0;
            }

            return military.IsPlayerTerritory(otherId) ? 2 : 1;
        }

        private GameObject BuildRow(MunicipalityState territory, MunicipalityState neighbor, AdjacencyLink link)
        {
            // The grid sets the row's position.
            float width = rowSize.x;

            GameObject row = ScreenUIFactory.CreateCard(rowArea, neighbor.Id + "Row", Vector2.zero,
                rowSize, neighbor.Id == targetId ? TargetRowColor : CardColor).gameObject;

            Faction owner = military.GetOwner(neighbor);
            bool own = owner != null && owner.IsPlayer;
            Color ownerColor = TokyoMapView.GetFactionColor(military, owner);
            int territories = owner == null ? 1 : military.CountTerritories(owner.Id);
            string route = link.IsSea ? "・海路" : string.Empty;

            ScreenUIFactory.CreateImage(row.transform, "OwnerSwatch", new Vector2(-width * 0.5f + 14.0f, 0.0f),
                new Vector2(10.0f, RowHeight - 16.0f), ownerColor);
            string ownerLabel = own ? "自勢力" : territories == 1 ? "独立"
                : $"{owner.DisplayName}・{territories}領土";
            const float buttonWidth = 150.0f;
            float textWidth = width - buttonWidth - 48.0f;
            float textX = -width * 0.5f + 28.0f + textWidth * 0.5f;
            ScreenUIFactory.CreateText(row.transform, "Name",
                $"<b>{neighbor.Name}</b> <size=18>{ownerLabel}{route}</size>",
                new Vector2(textX, RowHeight * 0.5f - 21.0f), new Vector2(textWidth, 32.0f), 24, TextAnchor.MiddleLeft);

            string info;
            string blocker;
            string buttonLabel;
            Color buttonColor;
            UnityEngine.Events.UnityAction action;
            if (own)
            {
                int moving = MilitaryBalance.AttackForce(territory);
                info = $"兵力 {neighbor.Troops:N0}人\n移動させる兵 {moving:N0}人";
                blocker = military.GetMoveBlocker(territory, neighbor);
                buttonLabel = "兵を移動";
                buttonColor = MoveColor;
                action = () => Move(neighbor.Id);
            }
            else
            {
                float chance = military.EstimateWinChance(territory, neighbor);
                Color chanceColor = chance >= 0.6f ? EconomyFormat.GainColor
                    : chance >= 0.3f ? UITheme.Warning : EconomyFormat.LossColor;
                string support = military.Diplomacy.GetAllySupport(neighbor.OwnerId, territory.OwnerId) > 0.0f ? AllyMark : string.Empty;
                string help = military.Diplomacy.GetAllySupport(territory.OwnerId, neighbor.OwnerId) > 0.0f ? AllyMark : string.Empty;
                string surprise = military.IsSurpriseAttack(territory.OwnerId, neighbor.OwnerId)
                    ? EconomyFormat.Colored("奇襲 ", UITheme.Notice)
                    : string.Empty;
                info = $"守備 {military.GetDefendingTroops(neighbor, territory.OwnerId):N0}人{support}　{surprise}" +
                       $"勝率 {EconomyFormat.Colored($"<b>{chance * 100.0f:0}%</b>", chanceColor)}\n" +
                       $"出撃 {military.GetAttackingTroops(territory):N0}人{help}";
                blocker = military.GetInvasionBlocker(territory, neighbor);
                buttonLabel = "侵攻";
                buttonColor = InvadeColor;
                action = () => Invade(neighbor.Id);
            }

            ScreenUIFactory.CreateText(row.transform, "Info", info, new Vector2(textX, -16.0f),
                new Vector2(textWidth, 52.0f), 20, TextAnchor.MiddleLeft);
            Button button = ScreenUIFactory.CreateButton(row.transform, buttonLabel,
                new Vector2((width - buttonWidth) * 0.5f - 8.0f, 0.0f), new Vector2(buttonWidth, ButtonHeight), action, 25);
            SetActionButton(button, blocker, buttonLabel, buttonColor);
            return row;
        }

        private void StepBase(int direction)
        {
            List<MunicipalityState> territories = military.GetTerritories(military.PlayerFaction.Id);
            if (territories.Count == 0)
            {
                return;
            }

            // Front-line territories first, so the arrows reach the useful bases quickly.
            territories.Sort((a, b) =>
            {
                int front = military.GetEnemyLinks(b).Count.CompareTo(military.GetEnemyLinks(a).Count);
                return front != 0 ? front : string.CompareOrdinal(a.Id, b.Id);
            });

            int index = territories.FindIndex(state => state.Id == baseId);
            index = (index + direction + territories.Count) % territories.Count;
            baseId = territories[index].Id;
            targetId = null;
            resultText.text = string.Empty;
            Refresh();
        }

        private bool TryGetBase(out MunicipalityState territory)
        {
            return economy.TryGetState(baseId, out territory) && military.IsPlayerTerritory(baseId);
        }

        private void Recruit()
        {
            if (!TryGetBase(out MunicipalityState territory))
            {
                return;
            }

            RequestRoulette(new RouletteRequest
            {
                Title = $"部隊編成　—　{territory.Name}",
                Description = $"成功すると兵力 +{MilitaryBalance.RecruitAmount(territory):N0}人",
                HasPartialEffect = true,
                GetChance = boost => RouletteBalance.BoostedChance(RouletteBalance.RecruitChance, boost),
                GetCost = boost => military.GetRecruitCost(territory, boost),
                GetBlocker = boost => military.GetRecruitBlocker(territory, boost),
                Execute = boost =>
                {
                    float cost = military.GetRecruitCost(territory, boost);
                    return military.TryRecruit(territory, boost, out int raised, out RouletteRoll roll, out string error)
                        ? DescribeOutcome(roll, $"兵力 +{raised:N0}人", cost)
                        : ShowError(error);
                },
            }, $"{territory.Name}の部隊編成");
        }

        /// <summary>Raises troops in every territory that can, or in as many as the money allows.</summary>
        private void RecruitAll()
        {
            string playerId = military.PlayerFaction.Id;
            List<MunicipalityState> targets = military.GetBulkRecruitTargets(playerId);
            int waiting = military.CountRecruitable(playerId);
            int most = 0;
            foreach (MunicipalityState target in targets)
            {
                most += MilitaryBalance.RecruitAmount(target);
            }

            RequestRoulette(new RouletteRequest
            {
                Title = $"一括編成　—　{targets.Count}か所",
                Description = $"全部成功すると兵力 +{most:N0}人　" +
                              (targets.Count < waiting
                                  ? $"資金が足りる{targets.Count}か所だけを、敵に接する領土から編成します"
                                  : "結果は領土ごとに決まります"),
                HasPartialEffect = true,
                GetBoostEffect = boost => CountTargets(boost) < targets.Count ? $"{CountTargets(boost)}か所だけ" : null,
                // With fewer territories the difference in cost says nothing, and can even be negative.
                GetPriceLabel = boost => CountTargets(boost) < targets.Count
                    ? $"合計 {EconomyFormat.Money(military.GetBulkRecruitCost(playerId, boost))}"
                    : null,
                GetChance = boost => RouletteBalance.BoostedChance(RouletteBalance.RecruitChance, boost),
                GetCost = boost => military.GetBulkRecruitCost(playerId, boost),
                GetCostNote = boost =>
                    $"残りの資金 {EconomyFormat.Money(military.GetTreasury(playerId) - military.GetBulkRecruitCost(playerId, boost))}・",
                GetBlocker = boost => military.GetBulkRecruitBlocker(playerId, boost),
                Execute = boost => military.TryRecruitAll(playerId, boost, out BulkRecruitResult result, out string error)
                    ? DescribeBulkResult(result)
                    : ShowError(error),
            }, "一括編成");

            int CountTargets(int boost) => military.GetBulkRecruitTargets(playerId, boost).Count;
        }

        /// <summary>A line with the first few names, or nothing when there are none.</summary>
        private static string NameTerritories(string label, List<string> names)
        {
            if (names.Count == 0)
            {
                return string.Empty;
            }

            string rest = names.Count > MaxNamedTerritories ? $" ほか{names.Count - MaxNamedTerritories}か所" : string.Empty;
            return $"\n<size=20>{label}: " +
                   $"{string.Join("・", names.GetRange(0, Mathf.Min(MaxNamedTerritories, names.Count)))}{rest}</size>";
        }

        private static RouletteOutcome DescribeBulkResult(BulkRecruitResult result)
        {
            var rolls = new List<RouletteRoll>();
            var partial = new List<string>();
            var failed = new List<string>();
            foreach (RecruitResult recruit in result.Recruits)
            {
                rolls.Add(recruit.Roll);
                if (!recruit.Roll.Success)
                {
                    (recruit.Roll.IsPartial ? partial : failed).Add(recruit.Territory.Name);
                }
            }

            string detail = result.Raised > 0
                ? EconomyFormat.Colored($"兵力 +{result.Raised:N0}人", EconomyFormat.GainColor) + "\n"
                : string.Empty;
            detail += EconomyFormat.Colored("資金 " + EconomyFormat.SignedMoney(-result.Cost), EconomyFormat.LossColor);
            detail += NameTerritories("小成功", partial) + NameTerritories("失敗", failed);
            return new RouletteOutcome(rolls, $"{result.Successes}/{rolls.Count}か所で成功", detail);
        }

        /// <summary>
        /// Opens the roulette. Once its result is closed, the panel shows it too and the screen refreshes.
        /// </summary>
        private void RequestRoulette(RouletteRequest request, string actionName, Action afterAction = null)
        {
            RouletteOutcome outcome = null;
            Func<int, RouletteOutcome> execute = request.Execute;
            request.Execute = boost => outcome = execute(boost);
            // Not before the window closes: the panel behind it would give the result away.
            request.Finished = () =>
            {
                resultText.text = $"{actionName}　" +
                                  EconomyFormat.Colored(outcome.Headline, outcome.Color) +
                                  "　" + outcome.Detail.Replace("\n", "　");
                (afterAction ?? AfterAction)();
            };
            RouletteRequested?.Invoke(request);
        }

        private static RouletteOutcome DescribeOutcome(RouletteRoll roll, string gain, float cost)
        {
            string paid = EconomyFormat.Colored("資金 " + EconomyFormat.SignedMoney(-cost), EconomyFormat.LossColor);
            return new RouletteOutcome(roll, EconomyFormat.PartialHeadline(roll),
                (roll.Success || roll.IsPartial ? EconomyFormat.Colored(gain, EconomyFormat.GainColor) + "\n" : string.Empty) + paid);
        }

        private void Train()
        {
            if (!TryGetBase(out MunicipalityState territory))
            {
                return;
            }

            RequestRoulette(new RouletteRequest
            {
                Title = $"軍事訓練　—　{territory.Name}",
                Description = "練度が上がり、兵が強くなります",
                HasPartialEffect = true,
                GetChance = boost => RouletteBalance.BoostedChance(RouletteBalance.TrainingChance, boost),
                GetCost = boost => military.GetTrainingCost(territory, boost),
                GetBlocker = boost => military.GetTrainingBlocker(territory, boost),
                Execute = boost =>
                {
                    float cost = military.GetTrainingCost(territory, boost);
                    return military.TryTrain(territory, boost, out float gain, out RouletteRoll roll, out string error)
                        ? DescribeOutcome(roll, $"練度 {EconomyFormat.SignedRating(gain)}", cost)
                        : ShowError(error);
                },
            }, $"{territory.Name}の軍事訓練");
        }

        private void Move(string destinationId)
        {
            if (!TryGetBase(out MunicipalityState territory) ||
                !economy.TryGetState(destinationId, out MunicipalityState destination))
            {
                return;
            }

            if (!military.TryMoveTroops(territory, destination, out int moved, out string error))
            {
                ShowError(error);
                return;
            }

            resultText.text = $"{territory.Name}から{destination.Name}へ兵 {moved:N0}人を移動しました";
            baseId = destination.Id;
            AfterAction();
        }

        /// <summary>
        /// Sets out for an invasion: first the event roulette, then the decision to fight or to turn back.
        /// </summary>
        private void Invade(string invadedId)
        {
            if (!TryGetBase(out MunicipalityState territory) ||
                !economy.TryGetState(invadedId, out MunicipalityState target))
            {
                return;
            }

            Faction defender = military.GetOwner(target);
            float before = military.EstimateWinChance(territory, target);
            float coalition = military.GetCoalitionChance(territory.OwnerId, defender.Id);
            int prize = military.CountTerritories(defender.Id);
            string surprise = military.IsSurpriseAttack(territory.OwnerId, defender.Id)
                ? EconomyFormat.Colored("奇襲！　敵は他の領土から援軍を呼べない", EconomyFormat.GainColor) + "\n"
                : string.Empty;
            InvasionEventRequested?.Invoke(new InvasionEventRequest
            {
                Title = $"{territory.Name}　→　{target.Name}へ侵攻",
                Description = "出陣するとイベントが起こり、敵に連合軍が加わることも。戦う前に資金の追加や撤退を選べます",
                Outlook = $"今の勝率 <b>{Percent(before)}</b>\n{surprise}{DescribeAllies(territory, target)}連合軍が敵に加わる見込み <b>{Percent(coalition)}</b>\n" +
                          EconomyFormat.Colored(prize > 1
                              ? $"勝つと{defender.DisplayName}の{prize}領土をまるごと吸収"
                              : $"勝つと{target.Name}を獲得", UITheme.Notice),
                Spin = () =>
                {
                    if (military.TryPrepareInvasion(territory, target, out InvasionPlan plan, out string error))
                    {
                        return plan;
                    }

                    ShowError(error);
                    return null;
                },
                Describe = plan => DescribePlan(plan, before),
                Finished = plan => DecideInvasion(plan, territory, target),
            });
        }

        /// <summary>One line for each side whose allies join the battle, with the strength they add.</summary>
        private string DescribeAllies(MunicipalityState territory, MunicipalityState target)
        {
            DiplomacySystem diplomacy = military.Diplomacy;
            military.Adjacency.TryGetLink(territory.Id, target.Id, out AdjacencyLink link);
            return DescribeAllies("味方", diplomacy.GetSupportingAllies(territory.OwnerId, target.OwnerId),
                       military.GetAttackSupport(territory.OwnerId, target.OwnerId, link.IsSea), EconomyFormat.GainColor) +
                   DescribeAllies("敵", diplomacy.GetSupportingAllies(target.OwnerId, territory.OwnerId),
                       diplomacy.GetAllySupport(target.OwnerId, territory.OwnerId), EconomyFormat.LossColor);
        }

        private static string DescribeAllies(string side, List<Faction> allies, float support, Color color)
        {
            return allies.Count == 0
                ? string.Empty
                : EconomyFormat.Colored($"{side}の同盟軍　{string.Join("・", allies.ConvertAll(ally => ally.Name))}" +
                                        $"　戦闘力 +{support:N0}", color) + "\n";
        }

        private string DescribePlan(InvasionPlan plan, float chanceBefore)
        {
            float change = military.GetEventChange(plan);
            string effect = change == 0.0f
                ? "戦闘力に変化なし"
                : EconomyFormat.Colored($"攻撃の戦闘力 {(change > 0.0f ? "+" : "−")}{EconomyFormat.Change(change)}",
                    change > 0.0f ? EconomyFormat.GainColor : EconomyFormat.LossColor);
            string coalition = military.TryGetFaction(plan.CoalitionFactionId, out Faction partner)
                ? EconomyFormat.Colored($"連合軍！　{partner.DisplayName}が敵に参戦\n守備の戦闘力 " +
                                        $"+{military.GetCoalitionSupport(partner.Id):N0}", EconomyFormat.LossColor)
                : "連合軍の参戦はなし";
            return $"{plan.Event.Description}\n{effect}\n{coalition}\n" +
                   $"勝率 {Percent(chanceBefore)} → <b>{Percent(military.EstimateWinChance(plan))}</b>";
        }

        private void DecideInvasion(InvasionPlan plan, MunicipalityState territory, MunicipalityState target)
        {
            string type = territory.Data.Type;
            BattleResult battle = null;
            string truce = military.IsUnderTruce(military.PlayerFaction) ? "　停戦は終わります" : string.Empty;
            RequestRoulette(new RouletteRequest
            {
                Title = $"{territory.Name}　→　{target.Name}へ侵攻",
                Description =
                    $"出撃 {military.GetAttackingTroops(territory):N0}人　守備 {military.GetDefendingTroops(target, territory.OwnerId):N0}人　　" +
                    $"{MunicipalityLabels.GetTypeLabel(type)}からの出陣: " +
                    $"戦力 −{RouletteBalance.SortieMilitaryRate(type) * 100.0f:0}%・" +
                    $"資金 −{RouletteBalance.SortieFinanceRate(type) * 100.0f:0}%{truce}",
                GetBoostEffect = boost => $"戦力 +{RouletteBalance.InvasionBoostStrength * boost * 100.0f:0}%",
                GetChance = boost => military.EstimateWinChance(plan, boost),
                GetCost = boost => military.GetSortieCost(territory, boost),
                GetBlocker = boost => military.GetInvasionBlocker(territory, target, boost),
                CancelLabel = $"撤退する（兵 −{MilitaryBalance.RetreatLossRate * 100.0f:0}%・費用なし）",
                Cancelled = () =>
                {
                    int losses = military.Retreat(plan);
                    resultText.text = $"{target.Name}を前に撤退しました　" +
                                      EconomyFormat.Colored($"兵 −{losses:N0}人", EconomyFormat.LossColor);
                    AfterAction();
                },
                Execute = boost =>
                {
                    if (!military.TryInvade(plan, boost, out BattleResult result, out string error))
                    {
                        return ShowError(error);
                    }

                    battle = result;
                    targetId = null;
                    if (result.AttackerWon)
                    {
                        // Carry on from the new territory: the troops there have moved this turn,
                        // but the panel then shows its new neighbours.
                        baseId = target.Id;
                    }

                    return DescribeBattle(result, target);
                },
            }, $"{target.Name}への侵攻", () =>
            {
                if (InvasionFought == null)
                {
                    AfterAction();
                }
                else
                {
                    InvasionFought(battle, AfterAction);
                }
            });
        }

        private RouletteOutcome DescribeBattle(BattleResult result, MunicipalityState target)
        {
            string detail =
                $"味方の損害 {result.AttackerLosses:N0}人・敵の損害 {result.DefenderLosses:N0}人\n" +
                EconomyFormat.Colored("出陣の費用 " + EconomyFormat.SignedMoney(-result.SortieCost), EconomyFormat.LossColor);
            if (result.Plunder > 0.0f)
            {
                detail += "\n" + EconomyFormat.Colored("獲得した資金 " + EconomyFormat.SignedMoney(result.Plunder),
                    EconomyFormat.GainColor);
            }

            if (result.CounterRoll.HasValue)
            {
                detail += "\n" + DescribeCounter(result);
            }

            if (result.Collapse != null)
            {
                detail += "\n" + EconomyFormat.Colored(
                    $"帝国崩壊… {result.Collapse.FreedIds.Count}自治体が独立", EconomyFormat.LossColor);
            }

            string headline = !result.AttackerWon ? "敗北… 撃退されました"
                : result.AbsorbedIds.Count > 0 ? $"勝利！ {result.AbsorbedIds.Count + 1}領土を吸収"
                : $"勝利！ {target.Name}を占領";
            return new RouletteOutcome(result.Roll, headline, detail);
        }

        private string DescribeCounter(BattleResult result)
        {
            string chance = $"敵の反撃（確率{Percent(result.CounterRoll.Value.Chance)}）";
            if (!result.CounterRoll.Value.Success)
            {
                return $"{chance}は食い止めた";
            }

            string lost = result.CounterTookSource && economy.TryGetState(result.SourceId, out MunicipalityState source)
                ? $"・{source.Name}を失った"
                : string.Empty;
            return EconomyFormat.Colored($"{chance}を受けた\n兵 −{result.CounterLosses:N0}人{lost}", EconomyFormat.LossColor);
        }

        private static string Percent(float share)
        {
            return $"{share * 100.0f:0}%";
        }

        /// <summary>Returns null, for a roulette that could not be spun.</summary>
        private RouletteOutcome ShowError(string error)
        {
            resultText.text = EconomyFormat.Colored($"実行できません: {error}", EconomyFormat.LossColor);
            return null;
        }

        private void AfterAction()
        {
            string keep = resultText.text;
            Refresh();
            resultText.text = keep;
            Changed?.Invoke();
        }
    }
}
