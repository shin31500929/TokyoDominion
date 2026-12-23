using System;
using System.Collections.Generic;
using System.Text;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Military;
using TokyoDominion.Roulette;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The 外交 screen that replaces the map. The card at the top shows the chosen faction, how it
    /// would take a proposal and why, with buttons to propose, answer or break a pact. The list
    /// below holds every faction: proposals received first, then partners, neighbours and the rest.
    /// </summary>
    public sealed class DiplomacyPanelView : MonoBehaviour
    {
        private static readonly Color CardColor = UITheme.Card;
        private static readonly Color SelectedRowColor = UITheme.SelectedCard;
        private static readonly Color SubtleTextColor = UITheme.SubtleText;
        private static readonly Color AllianceColor = UITheme.Diplomacy;
        private static readonly Color NonAggressionColor = UITheme.Neutral;
        private static readonly Color AcceptColor = UITheme.Military;
        private static readonly Color BreakColor = UITheme.Danger;

        private const float RowHeight = 62.0f;
        private const float CardHeight = 270.0f;

        private readonly List<GameObject> rows = new List<GameObject>();

        private MilitarySystem military;
        private EconomySystem economy;
        private DiplomacySystem diplomacy;
        private Vector2 size;
        private Text titleText;
        private Text summaryText;
        private Text partnerText;
        private Text partnerInfoText;
        private Text allianceText;
        private Text nonAggressionText;
        private Text resultText;
        private Button leftButton;
        private Button rightButton;
        private Button breakButton;
        private RectTransform rowArea;
        private string selectedId;
        private bool confirmingBreak;

        /// <summary>Raised after a proposal, an answer or a broken pact.</summary>
        public event Action Changed;

        /// <summary>Raised when the player makes a proposal, to open the roulette window.</summary>
        internal event Action<RouletteRequest> RouletteRequested;

        public static DiplomacyPanelView Create(Transform parent, Vector2 position, Vector2 size)
        {
            Image background = ScreenUIFactory.CreatePanel(parent, "DiplomacyPanel", position, size);
            DiplomacyPanelView view = background.gameObject.AddComponent<DiplomacyPanelView>();
            view.size = size;
            view.Build();
            return view;
        }

        /// <summary>
        /// Shows the panel with <paramref name="factionId"/> chosen. Without one it keeps the last
        /// choice, or picks the first faction in the list (one with a proposal, if there is any).
        /// </summary>
        public void Show(MilitarySystem militarySystem, EconomySystem economySystem, string factionId)
        {
            military = militarySystem;
            economy = economySystem;
            diplomacy = militarySystem.Diplomacy;
            confirmingBreak = false;
            resultText.text = string.Empty;
            if (factionId != null && factionId != military.PlayerFaction.Id)
            {
                selectedId = factionId;
            }
            else if (diplomacy.Offers.Count > 0)
            {
                selectedId = diplomacy.Offers[0].FromId;
            }

            gameObject.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>Shows the values of a new turn; the last turn's result line no longer applies.</summary>
        public void RefreshForNewTurn()
        {
            confirmingBreak = false;
            resultText.text = string.Empty;
            Refresh();
        }

        private void Refresh()
        {
            if (military == null || !gameObject.activeSelf)
            {
                return;
            }

            List<Faction> factions = GetSortedFactions();
            if (!military.TryGetFaction(selectedId, out Faction selected) || !selected.IsAlive)
            {
                selected = factions.Count > 0 ? factions[0] : null;
                selectedId = selected?.Id;
            }

            Faction player = military.PlayerFaction;
            MunicipalityState capital = economy.Player;
            titleText.text = $"外交　—　{player.DisplayName}";
            summaryText.text =
                $"外交力 <b>{capital.Diplomacy:0}</b>　　信用 <b>{player.Trust:0}</b>　　" +
                $"同盟 <b>{diplomacy.GetPartners(player.Id, PactKind.Alliance).Count}</b>/{DiplomacyBalance.MaxAlliances}　　" +
                $"不可侵条約 <b>{diplomacy.GetPartners(player.Id, PactKind.NonAggression).Count}</b>/" +
                $"{DiplomacyBalance.MaxNonAggressionPacts}　　" +
                $"このターンの提案 残り <b>{diplomacy.ProposalsLeft}</b>回\n" +
                "<size=20>どちらも互いに侵攻できなくなります。同盟は期限がなく、敵に隣接する同盟相手が" +
                $"戦闘力の{DiplomacyBalance.AllySupportShare * 100.0f:0}%を貸し合います。不可侵条約は{DiplomacyBalance.NonAggressionTurns}か月。破棄すると信用が下がります。</size>";

            RefreshCard(selected);
            RebuildRows(factions);
        }

        private void Build()
        {
            float top = size.y * 0.5f;
            float innerWidth = size.x - 48.0f;

            ScreenUIFactory.CreateImage(transform, "DiplomacyTitleAccent",
                new Vector2(-innerWidth * 0.5f + 4.0f, top - 50.0f), new Vector2(8.0f, 48.0f), UITheme.Primary);
            titleText = ScreenUIFactory.CreateText(transform, "DiplomacyTitle", string.Empty,
                new Vector2(16.0f, top - 50.0f), new Vector2(innerWidth - 24.0f, 56.0f), 38, TextAnchor.MiddleLeft,
                true);
            summaryText = ScreenUIFactory.CreateText(transform, "DiplomacySummary", string.Empty,
                new Vector2(0.0f, top - 126.0f), new Vector2(innerWidth, 90.0f), 24, TextAnchor.MiddleLeft);

            float cardY = top - 186.0f - CardHeight * 0.5f;
            Image card = ScreenUIFactory.CreateCard(transform, "PartnerCard", new Vector2(0.0f, cardY),
                new Vector2(innerWidth, CardHeight), CardColor);
            BuildCard(card.transform, innerWidth - 40.0f);

            resultText = ScreenUIFactory.CreateText(transform, "DiplomacyResult", string.Empty,
                new Vector2(0.0f, cardY - CardHeight * 0.5f - 28.0f), new Vector2(innerWidth, 40.0f), 23,
                TextAnchor.MiddleLeft, true);

            float listTop = cardY - CardHeight * 0.5f - 54.0f;
            float listBottom = -size.y * 0.5f + 20.0f;
            rowArea = ScreenUIFactory.CreateScrollGrid(transform, "FactionList",
                new Vector2(0.0f, (listTop + listBottom) * 0.5f), new Vector2(innerWidth, listTop - listBottom),
                new Vector2(innerWidth - 32.0f, RowHeight), new Vector2(0.0f, 8.0f), 1);
        }

        private void BuildCard(Transform card, float width)
        {
            float top = CardHeight * 0.5f;
            partnerText = ScreenUIFactory.CreateText(card, "PartnerName", string.Empty,
                new Vector2(0.0f, top - 32.0f), new Vector2(width, 44.0f), 28, TextAnchor.MiddleLeft, true);
            partnerInfoText = ScreenUIFactory.CreateText(card, "PartnerInfo", string.Empty,
                new Vector2(0.0f, top - 72.0f), new Vector2(width, 34.0f), 22, TextAnchor.MiddleLeft);
            partnerInfoText.color = SubtleTextColor;

            float half = (width - 20.0f) * 0.5f;
            allianceText = ScreenUIFactory.CreateText(card, "AllianceEstimate", string.Empty,
                new Vector2(-half * 0.5f - 10.0f, top - 138.0f), new Vector2(half, 86.0f), 21, TextAnchor.UpperLeft);
            nonAggressionText = ScreenUIFactory.CreateText(card, "NonAggressionEstimate", string.Empty,
                new Vector2(half * 0.5f + 10.0f, top - 138.0f), new Vector2(half, 86.0f), 21, TextAnchor.UpperLeft);

            float buttonWidth = (width - 40.0f) / 3.0f;
            float buttonY = -top + 44.0f;
            leftButton = ScreenUIFactory.CreateButton(card, "同盟を提案", new Vector2(-buttonWidth - 20.0f, buttonY),
                new Vector2(buttonWidth, 60.0f), PressLeft, 22);
            rightButton = ScreenUIFactory.CreateButton(card, "不可侵条約を提案", new Vector2(0.0f, buttonY),
                new Vector2(buttonWidth, 60.0f), PressRight, 22);
            breakButton = ScreenUIFactory.CreateButton(card, "破棄", new Vector2(buttonWidth + 20.0f, buttonY),
                new Vector2(buttonWidth, 60.0f), PressBreak, 22);
        }

        private void RefreshCard(Faction partner)
        {
            bool any = partner != null;
            leftButton.gameObject.SetActive(any);
            rightButton.gameObject.SetActive(any);
            if (!any)
            {
                partnerText.text = "交渉できる勢力がありません";
                partnerInfoText.text = string.Empty;
                allianceText.text = string.Empty;
                nonAggressionText.text = string.Empty;
                breakButton.gameObject.SetActive(false);
                return;
            }

            string playerId = military.PlayerFaction.Id;
            PactKind pact = diplomacy.GetPact(playerId, partner.Id);
            PactOffer offer = diplomacy.GetOffer(partner.Id);
            MunicipalityState capital = military.GetCapital(partner.Id);
            partnerText.text = $"{partner.DisplayName}　<size=22>{DescribeRelation(partner)}</size>";
            partnerInfoText.text =
                $"首都 {capital.Name}　　領土 {military.CountTerritories(partner.Id)}　　" +
                $"兵力 {military.GetTotalTroops(partner.Id):N0}人　　戦力比 {DescribeStrength(partner)}　　" +
                $"外交力 {capital.Diplomacy:0}　　信用 {partner.Trust:0}";

            if (offer != null)
            {
                string blocker = diplomacy.GetOfferBlocker(offer);
                allianceText.text =
                    EconomyFormat.Colored($"{DiplomacySystem.GetPactLabel(offer.Pact)}の提案が届いています",
                        UITheme.Notice) + "\nこのターンのうちに返事をしてください";
                nonAggressionText.text = string.Empty;
                SetButton(leftButton, blocker, "受け入れる", AcceptColor);
                SetButton(rightButton, null, "断る", UITheme.MutedButton);
            }
            else
            {
                allianceText.text = DescribeEstimate(partner, PactKind.Alliance, pact);
                nonAggressionText.text = DescribeEstimate(partner, PactKind.NonAggression, pact);
                SetButton(leftButton, diplomacy.GetProposalBlocker(partner.Id, PactKind.Alliance),
                    "同盟を提案", AllianceColor);
                SetButton(rightButton, diplomacy.GetProposalBlocker(partner.Id, PactKind.NonAggression),
                    pact == PactKind.NonAggression ? "条約の延長を提案" : "不可侵条約を提案", NonAggressionColor);
            }

            breakButton.gameObject.SetActive(pact != PactKind.None);
            if (pact != PactKind.None)
            {
                string label = DiplomacySystem.GetPactLabel(pact);
                SetButton(breakButton, null,
                    confirmingBreak ? $"本当に破棄（信用−{DiplomacySystem.GetBreakTrustLoss(pact):0}）" : $"{label}を破棄",
                    confirmingBreak ? BreakColor : UITheme.MutedButton);
            }
        }

        /// <summary>The chance of acceptance and its reasons, the weightiest first.</summary>
        private string DescribeEstimate(Faction partner, PactKind pact, PactKind current)
        {
            string label = DiplomacySystem.GetPactLabel(pact);
            if (current == PactKind.Alliance)
            {
                return pact == PactKind.Alliance
                    ? $"同盟を結んでいます\n<size=18>{DescribeSupport(partner)}</size>"
                    : DescribeUnion(partner);
            }

            AcceptanceEstimate estimate = diplomacy.EstimateAcceptance(military.PlayerFaction.Id, partner.Id, pact);
            var factors = new List<AcceptanceFactor>(estimate.Factors);
            factors.Sort((a, b) => Mathf.Abs(b.Points).CompareTo(Mathf.Abs(a.Points)));
            var builder = new StringBuilder();
            builder.Append($"<b>{label}</b>　受諾の見込み ").Append(ColoredChance(estimate.Chance))
                .Append($"　<size=18>{EconomyFormat.BoostHint(estimate.Chance)}</size>\n<size=18>");
            for (int index = 0; index < Mathf.Min(4, factors.Count); index++)
            {
                AcceptanceFactor factor = factors[index];
                string points = (factor.Points > 0.0f ? "+" : "−") + $"{Mathf.Abs(factor.Points):0}";
                builder.Append(index == 0 ? string.Empty : "　").Append(factor.Label).Append(' ').Append(
                    EconomyFormat.Colored(points,
                        factor.Points > 0.0f ? EconomyFormat.GainColor : EconomyFormat.LossColor));
            }

            if (pact == PactKind.Alliance)
            {
                builder.Append('\n').Append(DescribeSupport(partner));
            }

            return builder.Append("</size>").ToString();
        }

        /// <summary>What becomes of the ally once everyone else is beaten.</summary>
        private string DescribeUnion(Faction partner)
        {
            float chance = diplomacy.EstimateUnion(partner.Id).Chance;
            return $"<b>統一ルーレット</b>　今の成功率 {ColoredChance(chance)}\n" +
                   "<size=18>同盟相手だけが残ると回ります\n成功すれば仲間に、失敗すれば敵になります</size>";
        }

        /// <summary>What the alliance is worth in battle, for both sides.</summary>
        private string DescribeSupport(Faction partner)
        {
            return "敵に隣接していれば合戦で戦闘力 " + EconomyFormat.Colored(
                $"+{diplomacy.GetAllyContribution(partner.Id):N0}", EconomyFormat.GainColor);
        }

        private static string ColoredChance(float chance)
        {
            Color color = chance >= 0.6f ? EconomyFormat.GainColor
                : chance >= 0.3f ? UITheme.Warning : EconomyFormat.LossColor;
            return EconomyFormat.Colored($"{chance * 100.0f:0}%", color);
        }

        private string DescribeRelation(Faction partner)
        {
            string playerId = military.PlayerFaction.Id;
            switch (diplomacy.GetPact(playerId, partner.Id))
            {
                case PactKind.Alliance:
                    return EconomyFormat.Colored("同盟", TokyoMapView.AllyBorderColor);
                case PactKind.NonAggression:
                    return EconomyFormat.Colored($"不可侵条約（残り{diplomacy.GetTurnsLeft(playerId, partner.Id)}か月）",
                        TokyoMapView.NonAggressionBorderColor);
                default:
                    return diplomacy.AreBordering(playerId, partner.Id) ? "隣接" : "隣接なし";
            }
        }

        /// <summary>The faction's strength against the player's: over 1 means it is stronger.</summary>
        private string DescribeStrength(Faction partner)
        {
            float ratio = military.GetStrength(partner.Id) /
                          Mathf.Max(1.0f, military.GetStrength(military.PlayerFaction.Id));
            return $"{ratio:0.0}倍";
        }

        private List<Faction> GetSortedFactions()
        {
            string playerId = military.PlayerFaction.Id;
            var bordering = new HashSet<Faction>(diplomacy.GetBorderingFactions(playerId));
            var result = new List<Faction>();
            foreach (Faction faction in military.Factions)
            {
                if (faction.IsAlive && !faction.IsPlayer)
                {
                    result.Add(faction);
                }
            }

            int Order(Faction faction)
            {
                if (diplomacy.GetOffer(faction.Id) != null)
                {
                    return 0;
                }

                switch (diplomacy.GetPact(playerId, faction.Id))
                {
                    case PactKind.Alliance: return 1;
                    case PactKind.NonAggression: return 2;
                    default: return bordering.Contains(faction) ? 3 : 4;
                }
            }

            result.Sort((a, b) =>
            {
                int order = Order(a).CompareTo(Order(b));
                return order != 0 ? order : a.Index.CompareTo(b.Index);
            });
            return result;
        }

        private void RebuildRows(List<Faction> factions)
        {
            foreach (GameObject row in rows)
            {
                Destroy(row);
            }

            rows.Clear();
            foreach (Faction faction in factions)
            {
                rows.Add(BuildRow(faction));
            }
        }

        private GameObject BuildRow(Faction faction)
        {
            // The list's cell width (see Build); the grid sets the row's size and position.
            float width = size.x - 80.0f;
            Image background = ScreenUIFactory.CreateCard(rowArea, faction.Id + "Row", Vector2.zero,
                new Vector2(width, RowHeight), faction.Id == selectedId ? SelectedRowColor : CardColor);
            background.raycastTarget = true;
            GameObject row = background.gameObject;
            Button button = row.AddComponent<Button>();
            button.targetGraphic = background;
            ScreenUIFactory.SetTints(button);
            string factionId = faction.Id;
            button.onClick.AddListener(() => Select(factionId));

            ScreenUIFactory.CreateImage(row.transform, "FactionSwatch", new Vector2(-width * 0.5f + 16.0f, 0.0f),
                new Vector2(10.0f, RowHeight - 16.0f), TokyoMapView.GetFactionColor(military, faction));
            PactOffer offer = diplomacy.GetOffer(faction.Id);
            string relation = offer != null
                ? EconomyFormat.Colored($"{DiplomacySystem.GetPactLabel(offer.Pact)}の提案あり", UITheme.Notice)
                : DescribeRelation(faction);
            AddRowText(row.transform, "Name", $"<b>{faction.DisplayName}</b>", -width * 0.5f + 36.0f, 280.0f, 24);
            AddRowText(row.transform, "Relation", relation, -width * 0.5f + 326.0f, 330.0f, 21);
            AddRowText(row.transform, "Info",
                $"領土 {military.CountTerritories(faction.Id)}　兵力 {military.GetTotalTroops(faction.Id):N0}人　" +
                $"戦力比 {DescribeStrength(faction)}",
                -width * 0.5f + 666.0f, width - 680.0f, 21);
            return row;
        }

        private static void AddRowText(Transform row, string name, string value, float left, float width, int fontSize)
        {
            Text text = ScreenUIFactory.CreateText(row, name, value, new Vector2(left + width * 0.5f, 0.0f),
                new Vector2(width, RowHeight), fontSize, TextAnchor.MiddleLeft);
            text.raycastTarget = false;
        }

        private static void SetButton(Button button, string blocker, string label, Color color)
        {
            button.interactable = blocker == null;
            ((Image)button.targetGraphic).color = blocker == null ? color : UITheme.MutedButton;
            button.GetComponentInChildren<Text>(true).text = blocker ?? label;
        }

        private void Select(string factionId)
        {
            selectedId = factionId;
            confirmingBreak = false;
            resultText.text = string.Empty;
            Refresh();
        }

        /// <summary>The left button: propose an alliance, or accept the proposal received.</summary>
        private void PressLeft()
        {
            PactOffer offer = diplomacy.GetOffer(selectedId);
            if (offer == null)
            {
                Propose(PactKind.Alliance);
                return;
            }

            if (!diplomacy.TryAcceptOffer(offer, out string error))
            {
                ShowResult($"実行できません: {error}", EconomyFormat.LossColor);
                return;
            }

            ShowResult($"{SelectedName()}と{DiplomacySystem.GetPactLabel(offer.Pact)}を結びました" +
                       (offer.Pact == PactKind.Alliance ? DescribeGain(offer.FromId) : string.Empty), EconomyFormat.GainColor);
            AfterAction();
        }

        /// <summary>The right button: propose a non-aggression pact, or decline the proposal received.</summary>
        private void PressRight()
        {
            PactOffer offer = diplomacy.GetOffer(selectedId);
            if (offer == null)
            {
                Propose(PactKind.NonAggression);
                return;
            }

            diplomacy.DeclineOffer(offer);
            ShowResult($"{SelectedName()}の提案を断りました", SubtleTextColor);
            AfterAction();
        }

        private void Propose(PactKind pact)
        {
            string playerId = military.PlayerFaction.Id;
            string targetId = selectedId;
            string label = DiplomacySystem.GetPactLabel(pact);
            RouletteOutcome outcome = null;
            RouletteRequested?.Invoke(new RouletteRequest
            {
                Title = $"{SelectedName()}に{label}を提案",
                Description = "追加資金で贈り物をすると、受け入れてもらいやすくなります",
                GetChance = boost => RouletteBalance.BoostedChance(
                    diplomacy.EstimateAcceptance(playerId, targetId, pact).Chance, boost),
                GetCost = boost => diplomacy.GetProposalCost(playerId, boost),
                GetBlocker = boost => diplomacy.GetProposalBlocker(targetId, pact, boost),
                Execute = boost =>
                {
                    if (!diplomacy.TryPropose(targetId, pact, boost, out RouletteRoll roll, out string error))
                    {
                        ShowResult($"実行できません: {error}", EconomyFormat.LossColor);
                        return null;
                    }

                    string answer = roll.Success
                        ? $"{SelectedName()}が{label}の提案を受け入れました" +
                          (pact == PactKind.Alliance ? DescribeGain(targetId) : string.Empty)
                        : $"{SelectedName()}に{label}の提案を断られました";
                    outcome = new RouletteOutcome(roll, roll.Success ? $"{label}成立！" : "お断り…", answer);
                    return outcome;
                },
                Finished = () =>
                {
                    ShowResult(outcome.Detail,
                        outcome.Roll.Success ? EconomyFormat.GainColor : EconomyFormat.LossColor);
                    AfterAction();
                },
            });
        }

        private string DescribeGain(string allyId)
        {
            return $"\n合戦で戦闘力 +{diplomacy.GetAllyContribution(allyId):N0} の加勢";
        }

        /// <summary>Breaking a pact cannot be taken back, so the button asks once more.</summary>
        private void PressBreak()
        {
            if (!confirmingBreak)
            {
                confirmingBreak = true;
                ShowResult("もう一度押すと破棄します。侵攻できるのは次のターンからです", UITheme.Notice);
                Refresh();
                return;
            }

            string label = DiplomacySystem.GetPactLabel(diplomacy.GetPact(military.PlayerFaction.Id, selectedId));
            if (!diplomacy.TryBreakPact(selectedId, out string error))
            {
                ShowResult($"実行できません: {error}", EconomyFormat.LossColor);
                return;
            }

            ShowResult($"{SelectedName()}との{label}を破棄しました。信用が下がりました", EconomyFormat.LossColor);
            AfterAction();
        }

        private string SelectedName()
        {
            return military.TryGetFaction(selectedId, out Faction faction) ? faction.DisplayName : string.Empty;
        }

        private void ShowResult(string text, Color color)
        {
            // The roulette shows the same text on several lines.
            resultText.text = EconomyFormat.Colored(text.Replace('\n', '　'), color);
        }

        private void AfterAction()
        {
            confirmingBreak = false;
            Refresh();
            Changed?.Invoke();
        }
    }
}
