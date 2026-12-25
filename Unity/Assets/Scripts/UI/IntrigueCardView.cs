using System;
using System.Collections.Generic;
using System.Text;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Intrigue;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The 調略 card of the 外交 screen, which takes the place of the talks with the chosen faction: what each
    /// intrigue would do to it, the chance and the reasons, and a button to try it.
    /// </summary>
    internal sealed class IntrigueCardView : MonoBehaviour
    {
        /// <summary>One intrigue: its text, and the button that opens its roulette.</summary>
        private sealed class Row
        {
            public IntrigueKind Kind;
            public Text Text;
            public Button Button;
        }

        private const float HeaderHeight = 96.0f;
        private const float RowGap = 8.0f;
        private const float ActionWidth = 160.0f;

        private readonly List<Row> rows = new List<Row>();
        private MilitarySystem military;
        private IntrigueSystem intrigue;
        private string targetId;
        private Text titleText;
        private Text infoText;

        private string PlayerId => military.PlayerFaction.Id;

        /// <summary>Raised when the player goes back to the talks.</summary>
        public event Action Closed;

        /// <summary>Raised when the player picks an intrigue, to open the roulette window.</summary>
        public event Action<RouletteRequest> RouletteRequested;

        /// <summary>Raised once an intrigue is over, with its result.</summary>
        public event Action<RouletteOutcome> Finished;

        public static IntrigueCardView Create(Transform parent, Vector2 position, Vector2 size)
        {
            Image card = ScreenUIFactory.CreateCard(parent, "IntrigueCard", position, size, UITheme.Card);
            card.raycastTarget = true;
            IntrigueCardView view = card.gameObject.AddComponent<IntrigueCardView>();
            view.Build(size);
            card.gameObject.SetActive(false);
            return view;
        }

        public void Show(MilitarySystem militarySystem, string factionId)
        {
            military = militarySystem;
            intrigue = militarySystem.Intrigue;
            targetId = factionId;
            gameObject.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void Build(Vector2 size)
        {
            float width = size.x - 32.0f;
            float top = size.y * 0.5f;
            const float backWidth = 150.0f;
            float textWidth = width - backWidth - 12.0f;
            titleText = ScreenUIFactory.CreateText(transform, "IntrigueTitle", string.Empty,
                new Vector2((textWidth - width) * 0.5f, top - 30.0f), new Vector2(textWidth, 40.0f), 28,
                TextAnchor.MiddleLeft, true);
            infoText = ScreenUIFactory.CreateText(transform, "IntrigueInfo", string.Empty,
                new Vector2((textWidth - width) * 0.5f, top - 69.0f), new Vector2(textWidth, 30.0f), 20,
                TextAnchor.MiddleLeft);
            infoText.color = UITheme.SubtleText;
            ScreenUIFactory.CreateButton(transform, "交渉へ戻る", new Vector2((width - backWidth) * 0.5f, top - 50.0f),
                new Vector2(backWidth, 76.0f), () => Closed?.Invoke(), 22);

            var kinds = (IntrigueKind[])Enum.GetValues(typeof(IntrigueKind));
            float rowHeight = (size.y - HeaderHeight - 12.0f) / kinds.Length - RowGap;
            float y = top - HeaderHeight - rowHeight * 0.5f;
            foreach (IntrigueKind kind in kinds)
            {
                rows.Add(BuildRow(kind, new Vector2(0.0f, y), new Vector2(width, rowHeight)));
                y -= rowHeight + RowGap;
            }
        }

        private Row BuildRow(IntrigueKind kind, Vector2 position, Vector2 size)
        {
            Image background = ScreenUIFactory.CreateCard(transform, kind + "Row", position, size, UITheme.Inset);
            float textWidth = size.x - ActionWidth - 40.0f;
            return new Row
            {
                Kind = kind,
                Text = ScreenUIFactory.CreateText(background.transform, kind + "Text", string.Empty,
                    new Vector2((textWidth - size.x) * 0.5f + 16.0f, 0.0f), new Vector2(textWidth, size.y - 12.0f), 20,
                    TextAnchor.MiddleLeft),
                Button = ScreenUIFactory.CreateButton(background.transform, "実行する",
                    new Vector2((size.x - ActionWidth) * 0.5f - 12.0f, 0.0f), new Vector2(ActionWidth, 84.0f),
                    () => Press(kind), 22),
            };
        }

        private void Refresh()
        {
            bool any = military.TryGetFaction(targetId, out Faction target);
            titleText.text = any ? $"調略　—　{target.DisplayName}" : "調略";
            infoText.text = any
                ? $"攻撃力は相手の守りの{DescribeOdds()}　残り{intrigue.Left}回"
                : string.Empty;
            foreach (Row row in rows)
            {
                string blocker = intrigue.GetBlocker(PlayerId, targetId, row.Kind);
                row.Button.interactable = blocker == null;
                ((Image)row.Button.targetGraphic).color = blocker == null ? UITheme.Diplomacy : UITheme.MutedButton;
                row.Button.GetComponentInChildren<Text>(true).text =
                    blocker?.Replace("（", "\n（") ?? $"実行する\n<size=18>{EconomyFormat.Money(intrigue.GetCost(PlayerId, row.Kind))}</size>";
                row.Text.text = any ? Describe(row.Kind) : string.Empty;
            }
        }

        private string Describe(IntrigueKind kind)
        {
            AcceptanceEstimate estimate = intrigue.Estimate(PlayerId, targetId, kind);
            var builder = new StringBuilder();
            builder.Append($"<size=23><b>{IntrigueSystem.GetLabel(kind)}</b></size>　成功率 ")
                .Append(EconomyFormat.ColoredChance(estimate.Chance))
                .Append($"\n{DescribeEffect(kind)}\n<size=18>").Append(EconomyFormat.BoostHint(estimate.Chance));
            for (int index = 0; index < estimate.Factors.Count; index++)
            {
                builder.Append(index == 0 ? '\n' : '　').Append(EconomyFormat.Factor(estimate.Factors[index]));
            }

            return builder.Append("</size>").ToString();
        }

        private string DescribeEffect(IntrigueKind kind)
        {
            switch (kind)
            {
                case IntrigueKind.Estrange:
                    Faction ally = intrigue.FindAllyToEstrange(targetId);
                    return ally == null ? "相手の同盟を1つ壊す" : $"{ally.DisplayName}との同盟を壊す";
                case IntrigueKind.Defection:
                    return $"兵 約{intrigue.GetDefectors(PlayerId, targetId):N0}人が自分の首都へ移る";
                default:
                    return $"{IntrigueBalance.DisruptTurns}か月間、相手の防御力 −{IntrigueBalance.DisruptDefenseLoss * 100.0f:0}%";
            }
        }

        private void Press(IntrigueKind kind)
        {
            military.TryGetFaction(targetId, out Faction target);
            RouletteOutcome outcome = null;
            RouletteRequested?.Invoke(new RouletteRequest
            {
                Title = $"{target.DisplayName}に{IntrigueSystem.GetLabel(kind)}",
                Description = $"失敗すると発覚し、信用が{IntrigueBalance.FailureTrustLoss:0}下がって" +
                              $"{IntrigueBalance.WaryTurns}か月警戒されます",
                GetChance = boost => RouletteBalance.BoostedChance(intrigue.Estimate(PlayerId, targetId, kind).Chance, boost),
                GetCost = boost => intrigue.GetCost(PlayerId, kind, boost),
                GetBlocker = boost => intrigue.GetBlocker(PlayerId, targetId, kind, boost),
                Execute = boost =>
                {
                    string before = DescribeOdds();
                    if (!intrigue.TryCarryOut(targetId, kind, boost, out IntrigueResult result, out string error))
                    {
                        Debug.LogError($"Could not carry out the intrigue: {error}");
                        return null;
                    }

                    outcome = new RouletteOutcome(result.Roll, result.Roll.Success ? "調略成功！" : "発覚…",
                        DescribeResult(result, target, before));
                    return outcome;
                },
                Finished = () => Finished?.Invoke(outcome),
            });
        }

        private string DescribeResult(IntrigueResult result, Faction target, string oddsBefore)
        {
            if (!result.Roll.Success)
            {
                return $"信用 −{result.TrustLoss:0}\n{target.DisplayName}は{IntrigueBalance.WaryTurns}か月間警戒し、\n" +
                       $"{IntrigueBalance.FailureTalksCooldownTurns}か月間は交渉にも応じません";
            }

            string effect;
            switch (result.Kind)
            {
                case IntrigueKind.Estrange:
                    military.TryGetFaction(result.LostAllyId, out Faction ally);
                    effect = $"{target.DisplayName}と{ally.DisplayName}の\n同盟が決裂しました";
                    break;
                case IntrigueKind.Defection:
                    effect = $"兵{result.Defectors:N0}人が寝返り、\n自分の首都に加わりました";
                    break;
                default:
                    effect = $"{IntrigueBalance.DisruptTurns}か月間、{target.DisplayName}の\n防御力が" +
                             $"{IntrigueBalance.DisruptDefenseLoss * 100.0f:0}%下がります";
                    break;
            }

            return $"{effect}\n相手の守りに対する自分の攻撃力\n{oddsBefore} → <b>{DescribeOdds()}</b>";
        }

        /// <summary>
        /// How the player's best attack on the faction this turn compares with the defence, and its chance to win.
        /// The comparison also shows progress while the chance is still zero.
        /// </summary>
        private string DescribeOdds()
        {
            float ratio = 0.0f;
            float chance = 0.0f;
            foreach (MunicipalityState territory in military.GetTerritories(targetId))
            {
                MunicipalityState source = military.FindBestPlayerSource(territory.Id);
                if (source == null || !military.Adjacency.TryGetLink(source.Id, territory.Id, out AdjacencyLink link))
                {
                    continue;
                }

                ratio = Mathf.Max(ratio, military.GetAttackStrength(source, link.IsSea, targetId) /
                                         Mathf.Max(1.0f, military.GetDefenseStrength(territory, source.OwnerId)));
                chance = Mathf.Max(chance, military.EstimateWinChance(source, territory));
            }

            return $"{ratio * 100.0f:0}%（勝率{chance * 100.0f:0}%）";
        }
    }
}
