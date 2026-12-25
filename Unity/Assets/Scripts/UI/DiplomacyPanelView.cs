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
    /// The 外交 screen that covers the map and the details. The card on the right shows the chosen faction, how it
    /// would take a proposal and why, with buttons to propose, answer or break a pact. The list
    /// or, without a pact, to open the intrigues (<see cref="IntrigueCardView"/>) in its place. The list
    /// on the left holds every faction: proposals received first, then partners, neighbours and the rest.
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

        private const float RowHeight = 88.0f;
        private const float ButtonHeight = 84.0f;
        private const float ListWidth = 460.0f;
        private const float ColumnGap = 12.0f;

        private readonly List<GameObject> rows = new List<GameObject>();

        private MilitarySystem military;
        private EconomySystem economy;
        private DiplomacySystem diplomacy;
        private Vector2 size;
        private Vector2 rowSize;
        private Text titleText;
        private Text summaryText;
        private Text partnerText;
        private Text partnerInfoText;
        private Text allianceText;
        private Text nonAggressionText;
        private Text resultText;
        private Button leftButton;
        private Button rightButton;
        private float proposalWidth;
        private float cardWidth;
        private Button breakButton;
        private Button intrigueButton;
        private IntrigueCardView intrigueCard;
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
            // Taps must not reach what the panel covers.
            background.raycastTarget = true;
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
            intrigueCard.Hide();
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
                "<size=18>どちらも互いに侵攻できなくなります。同盟は期限がなく、敵に隣接する同盟相手が" +
                $"戦闘力の{DiplomacyBalance.AllySupportShare * 100.0f:0}%を貸し合います。不可侵条約は{DiplomacyBalance.NonAggressionTurns}か月。破棄すると信用が下がります。</size>";

            RefreshCard(selected);
            if (intrigueCard.gameObject.activeSelf)
            {
                intrigueCard.Show(military, selectedId);
            }

            RebuildRows(factions);
        }

        private void Build()
        {
            float top = size.y * 0.5f;
            float innerWidth = size.x - 40.0f;

            ScreenUIFactory.CreateImage(transform, "DiplomacyTitleAccent",
                new Vector2(-innerWidth * 0.5f + 4.0f, top - 32.0f), new Vector2(8.0f, 38.0f), UITheme.Primary);
            titleText = ScreenUIFactory.CreateText(transform, "DiplomacyTitle", string.Empty,
                new Vector2(10.0f, top - 32.0f), new Vector2(innerWidth - 20.0f, 44.0f), 32, TextAnchor.MiddleLeft,
                true);
            summaryText = ScreenUIFactory.CreateText(transform, "DiplomacySummary", string.Empty,
                new Vector2(0.0f, top - 94.0f), new Vector2(innerWidth, 76.0f), 21, TextAnchor.MiddleLeft);

            float areaTop = top - 140.0f;
            float areaBottom = -top + 42.0f;
            float height = areaTop - areaBottom;
            float centerY = (areaTop + areaBottom) * 0.5f;
            rowSize = new Vector2(ListWidth - 32.0f, RowHeight);
            rowArea = ScreenUIFactory.CreateScrollGrid(transform, "FactionList",
                new Vector2((ListWidth - innerWidth) * 0.5f, centerY), new Vector2(ListWidth, height), rowSize,
                new Vector2(0.0f, 8.0f), 1);

            var cardSize = new Vector2(innerWidth - ListWidth - ColumnGap, height);
            Image card = ScreenUIFactory.CreateCard(transform, "PartnerCard",
                new Vector2((innerWidth - cardSize.x) * 0.5f, centerY), cardSize, CardColor);
            BuildCard(card.transform, cardSize);
            intrigueCard = IntrigueCardView.Create(transform, new Vector2((innerWidth - cardSize.x) * 0.5f, centerY),
                cardSize);
            intrigueCard.Closed += intrigueCard.Hide;
            intrigueCard.RouletteRequested += request => RouletteRequested?.Invoke(request);
            intrigueCard.Finished += FinishIntrigue;

            resultText = ScreenUIFactory.CreateText(transform, "DiplomacyResult", string.Empty,
                new Vector2(0.0f, -top + 22.0f), new Vector2(innerWidth, 32.0f), 20, TextAnchor.MiddleLeft, true);
        }

        private void BuildCard(Transform card, Vector2 cardSize)
        {
            float width = cardSize.x - 32.0f;
            float top = cardSize.y * 0.5f;
            partnerText = ScreenUIFactory.CreateText(card, "PartnerName", string.Empty,
                new Vector2(0.0f, top - 28.0f), new Vector2(width, 40.0f), 28, TextAnchor.MiddleLeft, true);
            partnerInfoText = ScreenUIFactory.CreateText(card, "PartnerInfo", string.Empty,
                new Vector2(0.0f, top - 78.0f), new Vector2(width, 52.0f), 20, TextAnchor.MiddleLeft);
            partnerInfoText.color = SubtleTextColor;

            // Two rows of buttons: the proposals, and below them the way out of a pact or the intrigues.
            const float gap = 10.0f;
            float buttonWidth = (width - gap) * 0.5f;
            proposalWidth = buttonWidth;
            cardWidth = width;
            float lowerY = -top + ButtonHeight * 0.5f + 14.0f;
            float upperY = lowerY + ButtonHeight + gap;
            leftButton = ScreenUIFactory.CreateButton(card, "同盟を提案",
                new Vector2(-(buttonWidth + gap) * 0.5f, upperY), new Vector2(buttonWidth, ButtonHeight), PressLeft, 24);
            rightButton = ScreenUIFactory.CreateButton(card, "不可侵条約を提案",
                new Vector2((buttonWidth + gap) * 0.5f, upperY), new Vector2(buttonWidth, ButtonHeight), PressRight, 24);
            breakButton = ScreenUIFactory.CreateButton(card, "破棄", new Vector2(0.0f, lowerY),
                new Vector2(width, ButtonHeight), PressBreak, 24);
            // In the same place, because only a faction without a pact can be plotted against.
            intrigueButton = ScreenUIFactory.CreateButton(card, "調略", new Vector2(0.0f, lowerY),
                new Vector2(width, ButtonHeight), OpenIntrigues, 24);

            float textTop = top - 112.0f;
            float textHeight = textTop - (upperY + ButtonHeight * 0.5f) - 8.0f;
            allianceText = ScreenUIFactory.CreateText(card, "AllianceEstimate", string.Empty,
                new Vector2(-(buttonWidth + gap) * 0.5f, textTop - textHeight * 0.5f),
                new Vector2(buttonWidth, textHeight), 20, TextAnchor.UpperLeft);
            nonAggressionText = ScreenUIFactory.CreateText(card, "NonAggressionEstimate", string.Empty,
                new Vector2((buttonWidth + gap) * 0.5f, textTop - textHeight * 0.5f),
                new Vector2(buttonWidth, textHeight), 20, TextAnchor.UpperLeft);
        }

        private void RefreshCard(Faction partner)
        {
            bool any = partner != null;
            leftButton.gameObject.SetActive(any);
            rightButton.gameObject.SetActive(any);
            WidenLeftButton(false);
            if (!any)
            {
                partnerText.text = "交渉できる勢力がありません";
                partnerInfoText.text = string.Empty;
                allianceText.text = string.Empty;
                nonAggressionText.text = string.Empty;
                breakButton.gameObject.SetActive(false);
                intrigueButton.gameObject.SetActive(false);
                return;
            }

            string playerId = military.PlayerFaction.Id;
            PactKind pact = diplomacy.GetPact(playerId, partner.Id);
            PactOffer offer = diplomacy.GetOffer(partner.Id);
            MunicipalityState capital = military.GetCapital(partner.Id);
            partnerText.text = $"{partner.DisplayName}　<size=22>{DescribeRelation(partner)}</size>";
            partnerInfoText.text =
                $"首都 {capital.Name}　　領土 {military.CountTerritories(partner.Id)}　　" +
                $"兵力 {military.GetTotalTroops(partner.Id):N0}人\n戦力比 {DescribeStrength(partner)}　　" +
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
                string allianceBlocker = diplomacy.GetProposalBlocker(partner.Id, PactKind.Alliance);
                string nonAggressionBlocker = diplomacy.GetProposalBlocker(partner.Id, PactKind.NonAggression);
                SetButton(leftButton, allianceBlocker, "同盟を提案", AllianceColor);
                SetButton(rightButton, nonAggressionBlocker,
                    pact == PactKind.NonAggression ? "条約の延長を提案" : "不可侵条約を提案", NonAggressionColor);
                if (allianceBlocker != null && allianceBlocker == nonAggressionBlocker)
                {
                    // The same reason stops both, so say it once.
                    rightButton.gameObject.SetActive(false);
                    WidenLeftButton(true);
                }
            }

            breakButton.gameObject.SetActive(pact != PactKind.None);
            intrigueButton.gameObject.SetActive(pact == PactKind.None);
            if (pact != PactKind.None)
            {
                string label = DiplomacySystem.GetPactLabel(pact);
                SetButton(breakButton, null,
                    confirmingBreak ? $"本当に破棄（信用−{DiplomacySystem.GetBreakTrustLoss(pact):0}）" : $"{label}を破棄",
                    confirmingBreak ? BreakColor : UITheme.MutedButton);
            }
            else
            {
                string blocker = military.Intrigue.GetTargetBlocker(playerId, partner.Id);
                SetButton(intrigueButton, blocker == null ? null : $"調略：{blocker}",
                    "調略を仕掛ける　<size=19>同盟を壊す・寝返り・かく乱</size>", UITheme.Local);
            }
        }

        /// <summary>Gives the left button the whole row, or puts it back beside the right one.</summary>
        private void WidenLeftButton(bool wide)
        {
            var rect = (RectTransform)leftButton.transform;
            float width = wide ? cardWidth : proposalWidth;
            rect.sizeDelta = new Vector2(width, ButtonHeight);
            rect.anchoredPosition = new Vector2((width - cardWidth) * 0.5f, rect.anchoredPosition.y);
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
            builder.Append($"<b>{label}</b>　見込み ").Append(EconomyFormat.ColoredChance(estimate.Chance))
                .Append($"\n<size=18>{EconomyFormat.BoostHint(estimate.Chance)}</size>\n<size=18>");
            for (int index = 0; index < Mathf.Min(4, factors.Count); index++)
            {
                builder.Append(index == 0 ? string.Empty : index % 2 == 0 ? "\n" : "　")
                    .Append(EconomyFormat.Factor(factors[index]));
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
            return $"<b>統一ルーレット</b>　今の成功率 {EconomyFormat.ColoredChance(chance)}\n" +
                   "<size=18>同盟相手だけが残ると回ります\n成功すれば仲間に、失敗すれば敵になります</size>";
        }

        /// <summary>What the alliance is worth in battle, for both sides.</summary>
        private string DescribeSupport(Faction partner)
        {
            return "敵に隣接なら合戦で " + EconomyFormat.Colored(
                $"+{diplomacy.GetAllyContribution(partner.Id):N0}", EconomyFormat.GainColor);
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
            // The grid sets the row's position.
            float width = rowSize.x;
            Image background = ScreenUIFactory.CreateCard(rowArea, faction.Id + "Row", Vector2.zero,
                rowSize, faction.Id == selectedId ? SelectedRowColor : CardColor);
            background.raycastTarget = true;
            GameObject row = background.gameObject;
            Button button = row.AddComponent<Button>();
            button.targetGraphic = background;
            ScreenUIFactory.SetTints(button);
            string factionId = faction.Id;
            button.onClick.AddListener(() => Select(factionId));

            ScreenUIFactory.CreateImage(row.transform, "FactionSwatch", new Vector2(-width * 0.5f + 14.0f, 0.0f),
                new Vector2(10.0f, RowHeight - 16.0f), TokyoMapView.GetFactionColor(military, faction));
            PactOffer offer = diplomacy.GetOffer(faction.Id);
            string relation = offer != null
                ? EconomyFormat.Colored($"{DiplomacySystem.GetPactLabel(offer.Pact)}の提案あり", UITheme.Notice)
                : DescribeRelation(faction);
            AddRowText(row.transform, "Name", $"<b>{faction.DisplayName}</b>　<size=18>{relation}</size>", 18.0f, 24);
            AddRowText(row.transform, "Info",
                $"領土 {military.CountTerritories(faction.Id)}　兵力 {military.GetTotalTroops(faction.Id):N0}人　" +
                $"戦力比 {DescribeStrength(faction)}", -20.0f, 19);
            return row;
        }

        private void AddRowText(Transform row, string name, string value, float y, int fontSize)
        {
            float width = rowSize.x - 40.0f;
            Text text = ScreenUIFactory.CreateText(row, name, value, new Vector2(12.0f, y), new Vector2(width, 34.0f),
                fontSize, TextAnchor.MiddleLeft);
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

        private void OpenIntrigues()
        {
            resultText.text = string.Empty;
            intrigueCard.Show(military, selectedId);
        }

        private void FinishIntrigue(RouletteOutcome outcome)
        {
            ShowResult(outcome.Detail, outcome.Color);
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
