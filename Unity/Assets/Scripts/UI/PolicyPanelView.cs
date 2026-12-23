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
    /// The 内政 / 経済 / ご当地 screen that replaces the map, for one of the player's territories: the money on
    /// hand, the territory's income and budget, and a card for each policy with its
    /// predicted effect, cost and a button. ご当地 also shows the territory's local ability.
    /// </summary>
    public sealed class PolicyPanelView : MonoBehaviour
    {
        private static readonly Color CardColor = UITheme.Card;
        private static readonly Color SubtleTextColor = UITheme.SubtleText;

        private const float HeaderHeight = 170.0f;
        private const float CardGap = 20.0f;
        private const int Columns = 2;

        private readonly List<GameObject> cards = new List<GameObject>();

        private EconomySystem economy;
        private MunicipalityState target;
        private Vector2 size;
        private RectTransform cardArea;
        private Text titleText;
        private Text summaryText;
        private Text resultText;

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

        /// <summary>Opens the screen for <paramref name="municipality"/>, one of the player's territories.</summary>
        public void Show(EconomySystem economySystem, PolicyCategory category, MunicipalityState municipality)
        {
            economy = economySystem;
            target = municipality;
            Category = category;
            resultText.text = string.Empty;
            gameObject.SetActive(true);
            Refresh();
        }

        /// <summary>Changes the municipality that the policies are for.</summary>
        public void SetTarget(MunicipalityState municipality)
        {
            if (target == municipality)
            {
                return;
            }

            target = municipality;
            resultText.text = string.Empty;
            Refresh();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (economy == null || target == null || !gameObject.activeSelf)
            {
                return;
            }

            titleText.text = $"{EconomyFormat.GetCategoryLabel(Category)}　—　{target.Name}";
            summaryText.text =
                $"資金 <b>{EconomyFormat.Money(economy.Player.Treasury)}</b>　　" +
                $"{target.Name}の税収 {EconomyFormat.SignedMoney(economy.GetMonthlyIncome(target))}　　" +
                $"年間予算 {EconomyFormat.Money(target.Revenue)}\n" +
                $"<size=20>対象はマップで選んだ領土。{EconomyFormat.GetCategoryLabel(Category)}政策は" +
                $"あと{economy.PoliciesLeft(Category)}回（勢力全体で毎ターン、分類ごとに1回）。成否はルーレットで決まります</size>";
            RebuildCards();
        }

        private void Build()
        {
            float top = size.y * 0.5f;
            float innerWidth = size.x - 48.0f;

            ScreenUIFactory.CreateImage(transform, "PolicyTitleAccent",
                new Vector2(-innerWidth * 0.5f + 4.0f, top - 50.0f), new Vector2(8.0f, 48.0f), UITheme.Primary);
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
            if (Category == PolicyCategory.Local)
            {
                BuildLocalCards();
                return;
            }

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
            Image card = ScreenUIFactory.CreateCard(cardArea, policy.Id + "Card", position, cardSize, CardColor);
            Transform cardTransform = card.transform;
            float innerWidth = cardSize.x - 40.0f;
            float top = cardSize.y * 0.5f;
            float bottom = -cardSize.y * 0.5f;

            ScreenUIFactory.CreateText(cardTransform, "Name", policy.Name, new Vector2(0.0f, top - 36.0f),
                new Vector2(innerWidth, 44.0f), 30, TextAnchor.MiddleLeft, true);
            Text description = ScreenUIFactory.CreateText(cardTransform, "Description", policy.Description,
                new Vector2(0.0f, top - 92.0f), new Vector2(innerWidth, 60.0f), 20, TextAnchor.UpperLeft);
            description.color = SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Effects", DescribeEffects(policy, target),
                new Vector2(0.0f, top - 160.0f), new Vector2(innerWidth, 70.0f), 22, TextAnchor.UpperLeft);

            BuildCostAndButton(cardTransform, policy, innerWidth, bottom);
            return card.gameObject;
        }

        private void BuildCostAndButton(Transform cardTransform, PolicyDefinition policy, float innerWidth, float bottom)
        {
            float cost = economy.GetPolicyCost(target, policy);
            ScreenUIFactory.CreateText(cardTransform, "Cost",
                $"費用 {EconomyFormat.Money(cost)}\n<size=20>成功率 {RouletteBalance.PolicyChance * 100.0f:0}%〜</size>",
                new Vector2(-innerWidth * 0.25f, bottom + 42.0f), new Vector2(innerWidth * 0.5f, 58.0f), 26,
                TextAnchor.MiddleLeft, true);

            string blocker = economy.GetPolicyBlocker(target, policy);
            Button button = ScreenUIFactory.CreateButton(cardTransform, blocker ?? "実行する",
                new Vector2(innerWidth * 0.25f, bottom + 42.0f), new Vector2(innerWidth * 0.5f, 58.0f),
                () => Execute(policy), 22);
            button.interactable = blocker == null;
            ((Image)button.targetGraphic).color = blocker == null
                ? GetCategoryColor(Category)
                : UITheme.MutedButton;
        }

        private static Color GetCategoryColor(PolicyCategory category)
        {
            switch (category)
            {
                case PolicyCategory.Domestic: return UITheme.Domestic;
                case PolicyCategory.Economic: return UITheme.Economic;
                default: return UITheme.Local;
            }
        }

        // ----- ご当地 -----

        private void BuildLocalCards()
        {
            Vector2 areaSize = cardArea.sizeDelta;
            LocalSpecialty specialty = target.Specialty;
            if (specialty == null)
            {
                cards.Add(BuildNoSpecialtyCard(areaSize));
                return;
            }

            var cardSize = new Vector2(areaSize.x, (areaSize.y - CardGap) * 0.5f);
            float y = (cardSize.y + CardGap) * 0.5f;
            cards.Add(BuildAbilityCard(specialty, new Vector2(0.0f, y), cardSize));
            cards.Add(BuildLocalPolicyCard(specialty, new Vector2(0.0f, -y), cardSize));
        }

        private GameObject BuildNoSpecialtyCard(Vector2 areaSize)
        {
            var names = new List<string>();
            foreach (LocalSpecialty specialty in LocalCatalog.All)
            {
                if (economy.TryGetState(specialty.MunicipalityId, out MunicipalityState state))
                {
                    names.Add(economy.IsPlayerTerritory(state)
                        ? EconomyFormat.Colored(state.Name, EconomyFormat.GainColor)
                        : state.Name);
                }
            }

            var cardSize = new Vector2(areaSize.x, 270.0f);
            Image card = ScreenUIFactory.CreateCard(cardArea, "NoSpecialtyCard",
                new Vector2(0.0f, (areaSize.y - cardSize.y) * 0.5f), cardSize, CardColor);
            float innerWidth = cardSize.x - 48.0f;
            ScreenUIFactory.CreateText(card.transform, "Name", $"{target.Name}には、特殊能力とご当地政策がありません",
                new Vector2(0.0f, 92.0f), new Vector2(innerWidth, 44.0f), 28, TextAnchor.MiddleLeft, true);
            ScreenUIFactory.CreateText(card.transform, "Names",
                "能力と政策がある自治体（緑は自勢力の領土）\n" + string.Join("、", names) +
                "\n\n領土にした自治体のご当地政策は実行できます。特殊能力は、首都のものだけが働きます。",
                new Vector2(0.0f, -30.0f), new Vector2(innerWidth, 180.0f), 22, TextAnchor.UpperLeft);
            return card.gameObject;
        }

        private GameObject BuildAbilityCard(LocalSpecialty specialty, Vector2 position, Vector2 cardSize)
        {
            Image card = ScreenUIFactory.CreateCard(cardArea, "AbilityCard", position, cardSize, CardColor);
            Transform cardTransform = card.transform;
            float innerWidth = cardSize.x - 48.0f;
            float top = cardSize.y * 0.5f;
            bool works = economy.Player == target;

            Text caption = ScreenUIFactory.CreateText(cardTransform, "Caption",
                works ? "特殊能力　発動中（勢力全体に効果）" : "特殊能力　首都ではないため働きません",
                new Vector2(0.0f, top - 32.0f), new Vector2(innerWidth, 30.0f), 20, TextAnchor.MiddleLeft);
            caption.color = works ? UITheme.Gain : SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Name", specialty.AbilityName, new Vector2(0.0f, top - 74.0f),
                new Vector2(innerWidth, 48.0f), 34, TextAnchor.MiddleLeft, true);
            Text effect = ScreenUIFactory.CreateText(cardTransform, "Effects",
                $"{LocalFormat.DescribeAbility(specialty, target.Industry)}　・　" +
                $"{target.Name}の税収 +{LocalFormat.Percent(LocalBalance.AbilityTax(target))}",
                new Vector2(0.0f, top - 124.0f), new Vector2(innerWidth, 40.0f), 27, TextAnchor.MiddleLeft, true);
            effect.color = works ? UITheme.Notice : SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Industry", DescribeIndustry(target),
                new Vector2(0.0f, top - 168.0f), new Vector2(innerWidth, 36.0f), 21, TextAnchor.MiddleLeft);
            Text basis = ScreenUIFactory.CreateText(cardTransform, "Basis",
                $"根拠　{specialty.Basis}（{specialty.Rank}）", new Vector2(0.0f, top - 212.0f),
                new Vector2(innerWidth, 36.0f), 21, TextAnchor.MiddleLeft);
            basis.color = SubtleTextColor;
            return card.gameObject;
        }

        private GameObject BuildLocalPolicyCard(LocalSpecialty specialty, Vector2 position, Vector2 cardSize)
        {
            Image card = ScreenUIFactory.CreateCard(cardArea, "LocalPolicyCard", position, cardSize, CardColor);
            Transform cardTransform = card.transform;
            float innerWidth = cardSize.x - 48.0f;
            float top = cardSize.y * 0.5f;

            ScreenUIFactory.CreateText(cardTransform, "Name", specialty.Policy.Name, new Vector2(0.0f, top - 38.0f),
                new Vector2(innerWidth, 48.0f), 34, TextAnchor.MiddleLeft, true);
            Text description = ScreenUIFactory.CreateText(cardTransform, "Description", specialty.Policy.Description,
                new Vector2(0.0f, top - 80.0f), new Vector2(innerWidth, 32.0f), 21, TextAnchor.MiddleLeft);
            description.color = SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Effects", DescribeEffects(specialty.Policy, target),
                new Vector2(0.0f, top - 122.0f), new Vector2(innerWidth, 40.0f), 23, TextAnchor.MiddleLeft);
            ScreenUIFactory.CreateText(cardTransform, "Fact",
                $"{specialty.FactLabel} <b>{EconomyFormat.Colored(specialty.Fact, UITheme.Notice)}</b>\n" +
                $"<size=20>{specialty.FactComment}。</size>",
                new Vector2(0.0f, top - 182.0f), new Vector2(innerWidth, 64.0f), 22, TextAnchor.MiddleLeft);
            BuildCostAndButton(cardTransform, specialty.Policy, innerWidth, -top);
            return card.gameObject;
        }

        private static string DescribeIndustry(MunicipalityState municipality)
        {
            return $"産業 {municipality.Industry:0} で、能力と政策の効果が " +
                   $"{EconomyFormat.Colored($"{LocalBalance.IndustryScale(municipality.Industry):0.00}倍", EconomyFormat.GainColor)}" +
                   "（経済の「企業誘致」で産業を上げると強くなる）";
        }

        private static string DescribeEffects(PolicyDefinition policy, MunicipalityState municipality)
        {
            if (policy.Category == PolicyCategory.Local)
            {
                int newcomers = Mathf.RoundToInt(municipality.Population *
                                                 LocalBalance.PopulationRate(policy, municipality));
                return $"{LocalBalance.PolicyTurns}か月間: 税収 " +
                       EconomyFormat.Colored($"+{LocalFormat.Percent(LocalBalance.PolicyTax(municipality))}",
                           EconomyFormat.GainColor) + "、この自治体の兵の戦闘力 " +
                       EconomyFormat.Colored($"+{LocalFormat.Percent(LocalBalance.PolicyStrength(municipality))}",
                           EconomyFormat.GainColor) + "　すぐに: 人口 " +
                       EconomyFormat.Colored(EconomyFormat.SignedPeople(newcomers), EconomyFormat.GainColor);
            }

            var builder = new StringBuilder("効果: ");
            bool first = true;
            foreach (PolicyEffect effect in policy.Effects)
            {
                if (!first)
                {
                    builder.Append("、");
                }

                first = false;
                float current = municipality.GetRating(effect.Stat);
                float gain = Mathf.Min(EconomyBalance.PolicyGain(effect.Amount, current),
                    MunicipalityState.MaxRating - current);
                builder.Append(
                    $"{EconomyFormat.GetStatLabel(effect.Stat)} {current:0}→" +
                    EconomyFormat.Colored($"{current + gain:0.0}", EconomyFormat.GainColor));
            }

            if (policy.PopulationRate > 0.0f)
            {
                int people = Mathf.RoundToInt(municipality.Population * policy.PopulationRate);
                builder.Append("、人口 " + EconomyFormat.Colored(EconomyFormat.SignedPeople(people), EconomyFormat.GainColor));
            }

            return builder.ToString();
        }

        private void Execute(PolicyDefinition policy)
        {
            if (economy == null || target == null)
            {
                return;
            }

            MunicipalityState municipality = target;
            PolicyResult result = default;
            RouletteRequested?.Invoke(new RouletteRequest
            {
                Title = $"{policy.Name}（{municipality.Name}）",
                Description = DescribeEffects(policy, municipality),
                BoostEffect = $"成功率 +{RouletteBalance.BoostChance * 100.0f:0}%",
                GetChance = boost => RouletteBalance.BoostedChance(RouletteBalance.PolicyChance, boost),
                GetCost = boost => economy.GetPolicyCost(municipality, policy, boost),
                GetBlocker = boost => economy.GetPolicyBlocker(municipality, policy, boost),
                Execute = boost =>
                {
                    if (!economy.TryExecutePolicy(municipality, policy, boost, out result, out string error))
                    {
                        resultText.text = EconomyFormat.Colored($"「{policy.Name}」は実行できません: {error}",
                            EconomyFormat.LossColor);
                        return null;
                    }

                    return new RouletteOutcome(result.Roll, result.Roll.Success ? "成功！" : "失敗…",
                        DescribeResult(result, municipality, "\n"));
                },
                Finished = () =>
                {
                    Refresh();
                    resultText.text = $"{municipality.Name}の「{policy.Name}」{(result.Roll.Success ? "が成功しました" : "は失敗しました")}　" +
                                      DescribeResult(result, municipality, "　");
                    PolicyExecuted?.Invoke(result);
                },
            });
        }

        private static string DescribeResult(PolicyResult result, MunicipalityState municipality,
            string separator)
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

            if (result.Policy.Category == PolicyCategory.Local && result.Roll.Success)
            {
                parts.Add(EconomyFormat.Colored(
                    $"{LocalBalance.PolicyTurns}か月間 税収 +{LocalFormat.Percent(LocalBalance.PolicyTax(municipality))}・" +
                    $"戦闘力 +{LocalFormat.Percent(LocalBalance.PolicyStrength(municipality))}", EconomyFormat.GainColor));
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
