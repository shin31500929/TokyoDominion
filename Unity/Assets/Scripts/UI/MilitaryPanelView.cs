using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The 軍事 screen that replaces the map. It works on one of the player's territories at a time
    /// (the 拠点): raise troops there (部隊編成), train them, and send them into a neighbouring
    /// municipality (侵攻) or to a neighbouring territory of the player's own (移動).
    /// </summary>
    public sealed class MilitaryPanelView : MonoBehaviour
    {
        private static readonly Color CardColor = new Color(0.12f, 0.17f, 0.26f);
        private static readonly Color TargetRowColor = new Color(0.20f, 0.27f, 0.38f);
        private static readonly Color SubtleTextColor = new Color(0.70f, 0.76f, 0.85f);
        private static readonly Color MilitaryColor = new Color(0.20f, 0.55f, 0.32f);
        private static readonly Color InvadeColor = new Color(0.78f, 0.30f, 0.28f);
        private static readonly Color MoveColor = new Color(0.30f, 0.45f, 0.70f);

        private const float RowHeight = 66.0f;

        private readonly List<GameObject> rows = new List<GameObject>();

        private MilitarySystem military;
        private EconomySystem economy;
        private MunicipalityManager municipalities;
        private Vector2 size;
        private Text titleText;
        private Text summaryText;
        private Text baseText;
        private Text recruitText;
        private Text trainingText;
        private Text resultText;
        private Button recruitButton;
        private Button trainingButton;
        private RectTransform rowArea;
        private string baseId;
        private string targetId;

        /// <summary>Raised after any action that changes money, troops or territories.</summary>
        public event Action Changed;

        /// <summary>The territory the panel is working on.</summary>
        public string BaseId => baseId;

        public static MilitaryPanelView Create(Transform parent, Vector2 position, Vector2 size)
        {
            Image background = ScreenUIFactory.CreatePanel(parent, "MilitaryPanel", position, size);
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
            summaryText.text =
                $"資金 <b>{EconomyFormat.Money(economy.Player.Treasury)}</b>　　" +
                $"総兵力 <b>{military.GetTotalTroops(player.Id):N0}人</b>　　" +
                $"領土 {military.CountTerritories(player.Id)}　　" +
                $"兵の維持費 {EconomyFormat.Money(military.GetUpkeep(player.Id))}/ターン\n" +
                "<size=20>部隊編成・訓練・出撃は拠点ごとに1ターン1回。侵攻では拠点の兵の8割が出撃し、" +
                "勝てばその自治体を占領します。</size>";

            economy.TryGetState(baseId, out MunicipalityState territory);
            string capitalMark = military.IsCapital(territory) ? "（首都）" : string.Empty;
            baseText.text =
                $"拠点　<b>{territory.Name}{capitalMark}</b>　　兵力 {territory.Troops:N0} / " +
                $"{MilitaryBalance.TroopCap(territory):N0}人　　練度 {territory.Military:0}";

            RefreshActionCards(territory);
            RebuildRows(territory);
        }

        private void Build()
        {
            float top = size.y * 0.5f;
            float innerWidth = size.x - 48.0f;

            ScreenUIFactory.CreateImage(transform, "MilitaryTitleAccent",
                new Vector2(-innerWidth * 0.5f + 4.0f, top - 50.0f), new Vector2(8.0f, 48.0f), MilitaryColor);
            titleText = ScreenUIFactory.CreateText(transform, "MilitaryTitle", string.Empty,
                new Vector2(16.0f, top - 50.0f), new Vector2(innerWidth - 24.0f, 56.0f), 38, TextAnchor.MiddleLeft,
                true);
            summaryText = ScreenUIFactory.CreateText(transform, "MilitarySummary", string.Empty,
                new Vector2(0.0f, top - 118.0f), new Vector2(innerWidth, 70.0f), 24, TextAnchor.MiddleLeft);

            // Base selector: the arrows step through the player's territories, front line first.
            Image baseRow = ScreenUIFactory.CreateImage(transform, "BaseRow", new Vector2(0.0f, top - 192.0f),
                new Vector2(innerWidth, 60.0f), CardColor);
            ScreenUIFactory.CreateButton(baseRow.transform, "◀", new Vector2(-innerWidth * 0.5f + 40.0f, 0.0f),
                new Vector2(64.0f, 52.0f), () => StepBase(-1), 26);
            ScreenUIFactory.CreateButton(baseRow.transform, "▶", new Vector2(innerWidth * 0.5f - 40.0f, 0.0f),
                new Vector2(64.0f, 52.0f), () => StepBase(1), 26);
            baseText = ScreenUIFactory.CreateText(baseRow.transform, "BaseText", string.Empty, Vector2.zero,
                new Vector2(innerWidth - 180.0f, 56.0f), 26, TextAnchor.MiddleCenter);

            float cardWidth = (innerWidth - 20.0f) * 0.5f;
            float cardY = top - 310.0f;
            BuildActionCard("部隊編成", new Vector2(-cardWidth * 0.5f - 10.0f, cardY), new Vector2(cardWidth, 150.0f),
                Recruit, out recruitText, out recruitButton);
            BuildActionCard("軍事訓練", new Vector2(cardWidth * 0.5f + 10.0f, cardY), new Vector2(cardWidth, 150.0f),
                Train, out trainingText, out trainingButton);

            ScreenUIFactory.CreateText(transform, "NeighborCaption", "隣接する自治体（侵攻・兵の移動）",
                new Vector2(0.0f, top - 412.0f), new Vector2(innerWidth, 36.0f), 24, TextAnchor.MiddleLeft, true);

            float listTop = top - 436.0f;
            float listBottom = -size.y * 0.5f + 76.0f;
            rowArea = ScreenUIFactory.CreateScrollGrid(transform, "NeighborList",
                new Vector2(0.0f, (listTop + listBottom) * 0.5f), new Vector2(innerWidth, listTop - listBottom),
                new Vector2(innerWidth - 32.0f, RowHeight), new Vector2(0.0f, 8.0f), 1);

            resultText = ScreenUIFactory.CreateText(transform, "MilitaryResult", string.Empty,
                new Vector2(0.0f, -size.y * 0.5f + 38.0f), new Vector2(innerWidth, 60.0f), 22,
                TextAnchor.MiddleLeft, true);
        }

        private void BuildActionCard(string title, Vector2 position, Vector2 cardSize,
            UnityEngine.Events.UnityAction action, out Text body, out Button button)
        {
            Image card = ScreenUIFactory.CreateImage(transform, title + "Card", position, cardSize, CardColor);
            float innerWidth = cardSize.x - 32.0f;
            ScreenUIFactory.CreateText(card.transform, "Title", title, new Vector2(0.0f, cardSize.y * 0.5f - 30.0f),
                new Vector2(innerWidth, 40.0f), 28, TextAnchor.MiddleLeft, true);
            body = ScreenUIFactory.CreateText(card.transform, "Body", string.Empty,
                new Vector2(-innerWidth * 0.2f, -18.0f), new Vector2(innerWidth * 0.6f, 90.0f), 21,
                TextAnchor.MiddleLeft);
            button = ScreenUIFactory.CreateButton(card.transform, title, new Vector2(innerWidth * 0.32f, -22.0f),
                new Vector2(innerWidth * 0.36f, 64.0f), action, 22);
        }

        private void RefreshActionCards(MunicipalityState territory)
        {
            int amount = MilitaryBalance.RecruitAmount(territory);
            recruitText.text =
                $"兵 {EconomyFormat.Colored($"+{amount:N0}人", EconomyFormat.GainColor)}（上限の25%）\n" +
                $"費用 {EconomyFormat.Money(military.GetRecruitCost(territory))}\n" +
                $"<size=18>上限は15〜64歳人口から</size>";
            SetActionButton(recruitButton, military.GetRecruitBlocker(territory), "編成する", MilitaryColor);

            float current = territory.Military;
            float gain = Mathf.Min(EconomyBalance.PolicyGain(MilitaryBalance.TrainingGain, current),
                MunicipalityState.MaxRating - current);
            trainingText.text =
                $"練度 {current:0}→{EconomyFormat.Colored($"{current + gain:0.0}", EconomyFormat.GainColor)}" +
                $"（戦闘力 ×{MilitaryBalance.Quality(current):0.00}→×{MilitaryBalance.Quality(current + gain):0.00}）\n" +
                $"費用 {EconomyFormat.Money(MilitaryBalance.TrainingCost(territory))}";
            SetActionButton(trainingButton, military.GetTrainingBlocker(territory), "訓練する", MilitaryColor);
        }

        private static void SetActionButton(Button button, string blocker, string label, Color color)
        {
            button.interactable = blocker == null;
            ((Image)button.targetGraphic).color = blocker == null ? color : ScreenUIFactory.MutedButtonColor;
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
            // The list's cell width (see Build); the grid sets the row's size and position.
            float width = size.x - 80.0f;

            GameObject row = ScreenUIFactory.CreateRectObject(neighbor.Id + "Row", rowArea, Vector2.zero,
                new Vector2(width, RowHeight));
            Image background = row.AddComponent<Image>();
            background.color = neighbor.Id == targetId ? TargetRowColor : CardColor;

            Faction owner = military.GetOwner(neighbor);
            bool own = owner != null && owner.IsPlayer;
            Color ownerColor = TokyoMapView.GetFactionColor(military, owner);
            string route = link.IsSea ? "海路" : "陸";

            ScreenUIFactory.CreateImage(row.transform, "OwnerSwatch", new Vector2(-width * 0.5f + 16.0f, 0.0f),
                new Vector2(10.0f, RowHeight - 16.0f), ownerColor);
            string ownerLabel = own ? "自勢力" : (owner != null && owner.Id == neighbor.Id ? "独立" : owner?.DisplayName);
            ScreenUIFactory.CreateText(row.transform, "Name",
                $"<b>{neighbor.Name}</b>　<size=19>{ownerLabel}・{route}</size>",
                new Vector2(-width * 0.5f + 200.0f, 0.0f), new Vector2(340.0f, RowHeight), 24, TextAnchor.MiddleLeft);

            string info;
            string blocker;
            string buttonLabel;
            Color buttonColor;
            UnityEngine.Events.UnityAction action;
            if (own)
            {
                int moving = MilitaryBalance.AttackForce(territory);
                info = $"兵力 {neighbor.Troops:N0}人　→ 移動 {moving:N0}人";
                blocker = military.GetMoveBlocker(territory, neighbor);
                buttonLabel = "兵を移動";
                buttonColor = MoveColor;
                action = () => Move(neighbor.Id);
            }
            else
            {
                float chance = military.EstimateWinChance(territory, neighbor);
                Color chanceColor = chance >= 0.6f ? EconomyFormat.GainColor
                    : chance >= 0.3f ? new Color(0.95f, 0.80f, 0.35f) : EconomyFormat.LossColor;
                string capital = military.IsCapital(neighbor) ? "首都・" : string.Empty;
                string support = military.Diplomacy.GetAllySupport(neighbor, territory.OwnerId) > 0.0f ? "＋同盟軍" : string.Empty;
                info = $"{capital}守備 {neighbor.Troops:N0}人{support}　出撃 {MilitaryBalance.AttackForce(territory):N0}人　" +
                       $"勝率 {EconomyFormat.Colored($"{chance * 100.0f:0}%", chanceColor)}";
                blocker = military.GetInvasionBlocker(territory, neighbor);
                buttonLabel = "侵攻";
                buttonColor = InvadeColor;
                action = () => Invade(neighbor.Id);
            }

            ScreenUIFactory.CreateText(row.transform, "Info", info, new Vector2(width * 0.12f, 0.0f),
                new Vector2(width * 0.42f, RowHeight), 22, TextAnchor.MiddleLeft);
            Button button = ScreenUIFactory.CreateButton(row.transform, buttonLabel,
                new Vector2(width * 0.5f - 105.0f, 0.0f), new Vector2(190.0f, RowHeight - 14.0f), action, 22);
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

            float cost = military.GetRecruitCost(territory);
            if (!military.TryRecruit(territory, out int raised, out string error))
            {
                ShowError(error);
                return;
            }

            resultText.text = $"{territory.Name}で部隊を編成しました　" +
                              EconomyFormat.Colored($"兵力 +{raised:N0}人", EconomyFormat.GainColor) + "　" +
                              EconomyFormat.Colored("資金 " + EconomyFormat.SignedMoney(-cost), EconomyFormat.LossColor);
            AfterAction();
        }

        private void Train()
        {
            if (!TryGetBase(out MunicipalityState territory))
            {
                return;
            }

            float cost = MilitaryBalance.TrainingCost(territory);
            if (!military.TryTrain(territory, out float gain, out string error))
            {
                ShowError(error);
                return;
            }

            resultText.text = $"{territory.Name}で軍事訓練を行いました　" +
                              EconomyFormat.Colored($"練度 {EconomyFormat.SignedRating(gain)}", EconomyFormat.GainColor) +
                              "　" + EconomyFormat.Colored("資金 " + EconomyFormat.SignedMoney(-cost), EconomyFormat.LossColor);
            AfterAction();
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

        private void Invade(string invadedId)
        {
            if (!TryGetBase(out MunicipalityState territory) ||
                !economy.TryGetState(invadedId, out MunicipalityState target))
            {
                return;
            }

            if (!military.TryInvade(territory, target, out BattleResult result, out string error))
            {
                ShowError(error);
                return;
            }

            string losses = $"（味方の損害 {result.AttackerLosses:N0}人・敵の損害 {result.DefenderLosses:N0}人）";
            if (result.AttackerWon)
            {
                string plunder = result.Plunder > 0.0f
                    ? "　" + EconomyFormat.Colored("資金 " + EconomyFormat.SignedMoney(result.Plunder), EconomyFormat.GainColor)
                    : string.Empty;
                resultText.text = EconomyFormat.Colored($"勝利！ {target.Name}を占領しました", EconomyFormat.GainColor) +
                                  losses + plunder;
                // Carry on from the new territory: the troops there have moved this turn,
                // but the panel then shows its new neighbours.
                baseId = target.Id;
            }
            else
            {
                resultText.text = EconomyFormat.Colored($"敗北… {target.Name}への侵攻は撃退されました", EconomyFormat.LossColor) +
                                  losses;
            }

            targetId = null;
            AfterAction();
        }

        private void ShowError(string error)
        {
            resultText.text = EconomyFormat.Colored($"実行できません: {error}", EconomyFormat.LossColor);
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
