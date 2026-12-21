using System;
using System.Collections.Generic;
using System.Text;
using TokyoDominion.Economy;
using TokyoDominion.Roulette;
using UnityEngine;
using UnityEngine.UI;

namespace TokyoDominion.UI
{
    /// <summary>
    /// The 内政 / 経済 screen that replaces the map: the money on hand and this month's
    /// income, and a card for each policy with its predicted effect, cost and a button.
    /// </summary>
    public sealed class PolicyPanelView : MonoBehaviour
    {
        private static readonly Color CardColor = new Color(0.12f, 0.17f, 0.26f);
        private static readonly Color SubtleTextColor = new Color(0.70f, 0.76f, 0.85f);
        private static readonly Color DomesticColor = new Color(0.16f, 0.42f, 0.80f);
        private static readonly Color EconomicColor = new Color(0.80f, 0.55f, 0.15f);

        private const float HeaderHeight = 170.0f;
        private const float CardGap = 20.0f;
        private const int Columns = 2;

        private readonly List<GameObject> cards = new List<GameObject>();

        private EconomySystem economy;
        private Vector2 size;
        private RectTransform cardArea;
        private Text titleText;
        private Text summaryText;
        private Text resultText;
        private Image titleAccent;

        public PolicyCategory Category { get; private set; }

        /// <summary>Raised after a policy has been carried out, so the rest of the screen can refresh.</summary>
        public event Action<PolicyResult> PolicyExecuted;

        /// <summary>Raised when the player tries a policy, to open the roulette window.</summary>
        internal event Action<RouletteRequest> RouletteRequested;

        public static PolicyPanelView Create(Transform parent, Vector2 position, Vector2 size)
        {
            Image background = ScreenUIFactory.CreatePanel(parent, "PolicyPanel", position, size);
            PolicyPanelView view = background.gameObject.AddComponent<PolicyPanelView>();
            view.size = size;
            view.Build();
            return view;
        }

        public void Show(EconomySystem economySystem, PolicyCategory category)
        {
            economy = economySystem;
            Category = category;
            resultText.text = string.Empty;
            gameObject.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (economy == null || !gameObject.activeSelf)
            {
                return;
            }

            MunicipalityState player = economy.Player;
            titleText.text = $"{EconomyFormat.GetCategoryLabel(Category)}　—　{player.Name}";
            titleAccent.color = Category == PolicyCategory.Domestic ? DomesticColor : EconomicColor;
            summaryText.text =
                $"資金 <b>{EconomyFormat.Money(player.Treasury)}</b>　　" +
                $"毎ターンの税収 {EconomyFormat.SignedMoney(EconomyBalance.MonthlyIncome(player))}　　" +
                $"年間予算 {EconomyFormat.Money(player.Revenue)}\n" +
                $"<size=20>このターンに実行できる{EconomyFormat.GetCategoryLabel(Category)}政策: " +
                $"あと{economy.PoliciesLeft(Category)}回（内政・経済それぞれ1ターンに1回）。成否はルーレットで決まります</size>";
            RebuildCards();
        }

        private void Build()
        {
            float top = size.y * 0.5f;
            float innerWidth = size.x - 48.0f;

            titleAccent = ScreenUIFactory.CreateImage(transform, "PolicyTitleAccent",
                new Vector2(-innerWidth * 0.5f + 4.0f, top - 50.0f), new Vector2(8.0f, 48.0f), DomesticColor);
            titleText = ScreenUIFactory.CreateText(transform, "PolicyTitle", string.Empty,
                new Vector2(16.0f, top - 50.0f), new Vector2(innerWidth - 24.0f, 56.0f), 38, TextAnchor.MiddleLeft,
                true);
            summaryText = ScreenUIFactory.CreateText(transform, "PolicySummary", string.Empty,
                new Vector2(0.0f, top - 118.0f), new Vector2(innerWidth, 70.0f), 24, TextAnchor.MiddleLeft);
            resultText = ScreenUIFactory.CreateText(transform, "PolicyResult", string.Empty,
                new Vector2(0.0f, -size.y * 0.5f + 34.0f), new Vector2(innerWidth, 44.0f), 22,
                TextAnchor.MiddleLeft, true);

            GameObject area = ScreenUIFactory.CreateRectObject("PolicyCards", transform,
                new Vector2(0.0f, -HeaderHeight * 0.5f + 10.0f), new Vector2(innerWidth, size.y - HeaderHeight - 70.0f));
            cardArea = area.GetComponent<RectTransform>();
        }

        private void RebuildCards()
        {
            foreach (GameObject card in cards)
            {
                Destroy(card);
            }

            cards.Clear();

            List<PolicyDefinition> policies = PolicyCatalog.GetByCategory(Category);
            int rows = Mathf.Max(1, (policies.Count + Columns - 1) / Columns);
            Vector2 areaSize = cardArea.sizeDelta;
            var cardSize = new Vector2((areaSize.x - CardGap * (Columns - 1)) / Columns,
                (areaSize.y - CardGap * (rows - 1)) / rows);

            for (int index = 0; index < policies.Count; index++)
            {
                int column = index % Columns;
                int row = index / Columns;
                var position = new Vector2(
                    -areaSize.x * 0.5f + cardSize.x * (column + 0.5f) + CardGap * column,
                    areaSize.y * 0.5f - cardSize.y * (row + 0.5f) - CardGap * row);
                cards.Add(BuildCard(policies[index], position, cardSize));
            }
        }

        private GameObject BuildCard(PolicyDefinition policy, Vector2 position, Vector2 cardSize)
        {
            MunicipalityState player = economy.Player;
            Image card = ScreenUIFactory.CreateImage(cardArea, policy.Id + "Card", position, cardSize, CardColor);
            Transform cardTransform = card.transform;
            float innerWidth = cardSize.x - 40.0f;
            float top = cardSize.y * 0.5f;
            float bottom = -cardSize.y * 0.5f;

            ScreenUIFactory.CreateText(cardTransform, "Name", policy.Name, new Vector2(0.0f, top - 36.0f),
                new Vector2(innerWidth, 44.0f), 30, TextAnchor.MiddleLeft, true);
            Text description = ScreenUIFactory.CreateText(cardTransform, "Description", policy.Description,
                new Vector2(0.0f, top - 92.0f), new Vector2(innerWidth, 60.0f), 20, TextAnchor.UpperLeft);
            description.color = SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Effects", DescribeEffects(policy, player),
                new Vector2(0.0f, top - 160.0f), new Vector2(innerWidth, 70.0f), 22, TextAnchor.UpperLeft);

            float cost = economy.GetPolicyCost(policy);
            ScreenUIFactory.CreateText(cardTransform, "Cost",
                $"費用 {EconomyFormat.Money(cost)}\n<size=20>成功率 {RouletteBalance.PolicyChance * 100.0f:0}%〜</size>",
                new Vector2(-innerWidth * 0.25f, bottom + 42.0f), new Vector2(innerWidth * 0.5f, 58.0f), 26,
                TextAnchor.MiddleLeft, true);

            string blocker = economy.GetPolicyBlocker(policy);
            Button button = ScreenUIFactory.CreateButton(cardTransform, blocker ?? "実行する",
                new Vector2(innerWidth * 0.25f, bottom + 42.0f), new Vector2(innerWidth * 0.5f, 58.0f),
                () => Execute(policy), 22);
            button.interactable = blocker == null;
            ((Image)button.targetGraphic).color = blocker == null
                ? (Category == PolicyCategory.Domestic ? DomesticColor : EconomicColor)
                : ScreenUIFactory.MutedButtonColor;
            return card.gameObject;
        }

        private static string DescribeEffects(PolicyDefinition policy, MunicipalityState player)
        {
            var builder = new StringBuilder("効果: ");
            bool first = true;
            foreach (PolicyEffect effect in policy.Effects)
            {
                if (!first)
                {
                    builder.Append("、");
                }

                first = false;
                float current = player.GetRating(effect.Stat);
                float gain = Mathf.Min(EconomyBalance.PolicyGain(effect.Amount, current),
                    MunicipalityState.MaxRating - current);
                builder.Append(
                    $"{EconomyFormat.GetStatLabel(effect.Stat)} {current:0}→" +
                    EconomyFormat.Colored($"{current + gain:0.0}", EconomyFormat.GainColor));
            }

            if (policy.PopulationRate > 0.0f)
            {
                int people = Mathf.RoundToInt(player.Population * policy.PopulationRate);
                builder.Append("、人口 " + EconomyFormat.Colored(EconomyFormat.SignedPeople(people), EconomyFormat.GainColor));
            }

            return builder.ToString();
        }

        private void Execute(PolicyDefinition policy)
        {
            if (economy == null)
            {
                return;
            }

            PolicyResult result = default;
            RouletteRequested?.Invoke(new RouletteRequest
            {
                Title = policy.Name,
                Description = DescribeEffects(policy, economy.Player),
                BoostEffect = $"成功率 +{RouletteBalance.BoostChance * 100.0f:0}%",
                GetChance = boost => RouletteBalance.BoostedChance(RouletteBalance.PolicyChance, boost),
                GetCost = boost => economy.GetPolicyCost(policy, boost),
                GetBlocker = boost => economy.GetPolicyBlocker(policy, boost),
                Execute = boost =>
                {
                    if (!economy.TryExecutePolicy(policy, boost, out result, out string error))
                    {
                        resultText.text = EconomyFormat.Colored($"「{policy.Name}」は実行できません: {error}",
                            EconomyFormat.LossColor);
                        return null;
                    }

                    return new RouletteOutcome(result.Roll, result.Roll.Success ? "成功！" : "失敗…",
                        DescribeResult(result, "\n"));
                },
                Finished = () =>
                {
                    Refresh();
                    resultText.text = $"「{policy.Name}」{(result.Roll.Success ? "が成功しました" : "は失敗しました")}　" +
                                      DescribeResult(result, "　");
                    PolicyExecuted?.Invoke(result);
                },
            });
        }

        private static string DescribeResult(PolicyResult result, string separator)
        {
            var parts = new List<string>
            {
                EconomyFormat.Colored("資金 " + EconomyFormat.SignedMoney(-result.Cost), EconomyFormat.LossColor),
            };
            foreach (KeyValuePair<PolicyStat, float> gain in result.Gains)
            {
                parts.Add(EconomyFormat.Colored(
                    $"{EconomyFormat.GetStatLabel(gain.Key)} {EconomyFormat.SignedRating(gain.Value)}",
                    EconomyFormat.GainColor));
            }

            if (result.PopulationGain != 0)
            {
                parts.Add(EconomyFormat.Colored("人口 " + EconomyFormat.SignedPeople(result.PopulationGain),
                    EconomyFormat.GainColor));
            }

            return string.Join(separator, parts);
        }
    }
}
