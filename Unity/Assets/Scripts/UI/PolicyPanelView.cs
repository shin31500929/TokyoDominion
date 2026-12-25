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
    /// The 内政 / 経済 / ご当地 screen that covers the map and the details, for one of the player's territories: the money on
    /// hand, the territory's income and budget, and a card for each policy with its
    /// predicted effect, cost and a button. 内政 and 経済 show the territory's ratings above the cards. ご当地 also shows the territory's local ability.
    /// </summary>
    public sealed class PolicyPanelView : MonoBehaviour
    {
        private static readonly Color CardColor = UITheme.Card;
        private static readonly Color SubtleTextColor = UITheme.SubtleText;

        private const float HeaderHeight = 114.0f;
        private const float RatingsHeight = 64.0f;
        private const float CardGap = 10.0f;
        private const float FooterHeight = 40.0f;
        private const float ButtonHeight = 80.0f;
        private const int Columns = 2;

        private readonly List<GameObject> cards = new List<GameObject>();

        private EconomySystem economy;
        private MunicipalityState target;
        private Vector2 size;
        private RectTransform cardArea;
        private Text titleText;
        private Text summaryText;
        private StatTableView ratingTiles;
        private Text resultText;

        public PolicyCategory Category { get; private set; }

        /// <summary>Raised after a policy has been carried out, so the rest of the screen can refresh.</summary>
        public event Action<PolicyResult> PolicyExecuted;

        /// <summary>Raised when the player tries a policy, to open the roulette window.</summary>
        internal event Action<RouletteRequest> RouletteRequested;

        /// <summary>Raised when the player taps a rating, to explain it.</summary>
        internal event Action<StatTopic> ExplanationRequested;

        public static PolicyPanelView Create(Transform parent, Vector2 position, Vector2 size)
        {
            Image background = ScreenUIFactory.CreatePanel(parent, "PolicyPanel", position, size);
            // Taps must not reach what the panel covers.
            background.raycastTarget = true;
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
                $"<size=19>対象はマップで選んだ領土。{EconomyFormat.GetCategoryLabel(Category)}政策は" +
                $"あと{economy.PoliciesLeft(Category)}回（勢力全体で毎ターン、分類ごとに1回）。成否はルーレットで決まります</size>";
            RefreshRatings();
            RebuildCards();
        }

        /// <summary>Shows the target's ratings, except on ご当地, whose cards need the height.</summary>
        private void RefreshRatings()
        {
            float used = HeaderHeight;
            if (Category == PolicyCategory.Local)
            {
                ratingTiles.Hide();
            }
            else
            {
                ratingTiles.ShowRatings(target.Economy, target.Industry, target.Infrastructure, target.Security,
                    target.Military, target.Diplomacy, target.Stability);
                used += RatingsHeight + CardGap;
            }

            cardArea.anchoredPosition = new Vector2(0.0f, (FooterHeight - used) * 0.5f);
            cardArea.sizeDelta = new Vector2(size.x - 40.0f, size.y - used - FooterHeight);
        }

        private void Build()
        {
            float top = size.y * 0.5f;
            float innerWidth = size.x - 40.0f;

            ScreenUIFactory.CreateImage(transform, "PolicyTitleAccent",
                new Vector2(-innerWidth * 0.5f + 4.0f, top - 32.0f), new Vector2(8.0f, 38.0f), UITheme.Primary);
            titleText = ScreenUIFactory.CreateText(transform, "PolicyTitle", string.Empty,
                new Vector2(10.0f, top - 32.0f), new Vector2(innerWidth - 20.0f, 44.0f), 32, TextAnchor.MiddleLeft,
                true);
            summaryText = ScreenUIFactory.CreateText(transform, "PolicySummary", string.Empty,
                new Vector2(0.0f, top - 82.0f), new Vector2(innerWidth, 56.0f), 22, TextAnchor.MiddleLeft);
            resultText = ScreenUIFactory.CreateText(transform, "PolicyResult", string.Empty,
                new Vector2(0.0f, -size.y * 0.5f + 22.0f), new Vector2(innerWidth, 32.0f), 20,
                TextAnchor.MiddleLeft, true);

            ratingTiles = StatTableView.CreateRatingTiles(transform, "PolicyRatings",
                new Vector2(0.0f, top - HeaderHeight), new Vector2(innerWidth, RatingsHeight), 6.0f,
                Array.ConvertAll(StatGuide.Ratings, StatGuide.GetLabel));
            ratingTiles.ExplainOnTap(topic => ExplanationRequested?.Invoke(topic), StatGuide.Ratings);

            // RefreshRatings gives it its size.
            cardArea = ScreenUIFactory.CreateRectObject("PolicyCards", transform, Vector2.zero, Vector2.zero)
                .GetComponent<RectTransform>();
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
            float innerWidth = cardSize.x - 26.0f;
            float top = cardSize.y * 0.5f;
            float bottom = -cardSize.y * 0.5f;

            ScreenUIFactory.CreateText(cardTransform, "Name", policy.Name, new Vector2(0.0f, top - 24.0f),
                new Vector2(innerWidth, 36.0f), 26, TextAnchor.MiddleLeft, true);
            Text description = ScreenUIFactory.CreateText(cardTransform, "Description", policy.Description,
                new Vector2(0.0f, top - 65.0f), new Vector2(innerWidth, 44.0f), 18, TextAnchor.UpperLeft);
            description.color = SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Effects", DescribeEffects(policy, target),
                new Vector2(0.0f, top - 101.0f), new Vector2(innerWidth, 26.0f), 20, TextAnchor.UpperLeft);

            BuildCostAndButton(cardTransform, policy, new Vector2(0.0f, bottom + ButtonHeight * 0.5f + 12.0f), innerWidth);
            return card.gameObject;
        }

        /// <summary>The cost on the left and the button on the right of a row.</summary>
        private void BuildCostAndButton(Transform cardTransform, PolicyDefinition policy, Vector2 center, float width)
        {
            float cost = economy.GetPolicyCost(target, policy);
            ScreenUIFactory.CreateText(cardTransform, "Cost",
                $"費用 {EconomyFormat.Money(cost)}\n<size=19>成功率 {RouletteBalance.PolicyChance * 100.0f:0}%</size>\n" +
                $"<size=18>{EconomyFormat.BoostHint(RouletteBalance.PolicyChance)}</size>",
                center - new Vector2(width * 0.25f, 0.0f), new Vector2(width * 0.5f, ButtonHeight), 25,
                TextAnchor.MiddleLeft, true);

            string blocker = economy.GetPolicyBlocker(target, policy);
            Button button = ScreenUIFactory.CreateButton(cardTransform, blocker ?? "実行する",
                center + new Vector2(width * 0.25f, 0.0f), new Vector2(width * 0.5f, ButtonHeight),
                () => Execute(policy), 25);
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
            var cardSize = new Vector2(areaSize.x, 120.0f);
            Image card = ScreenUIFactory.CreateCard(cardArea, "NoSpecialtyCard",
                new Vector2(0.0f, (areaSize.y - cardSize.y) * 0.5f), cardSize, CardColor);
            ScreenUIFactory.CreateText(card.transform, "Name", $"{target.Name}には、特殊能力とご当地政策がありません",
                Vector2.zero, new Vector2(cardSize.x - 48.0f, 44.0f), 28, TextAnchor.MiddleLeft, true);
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
                new Vector2(0.0f, top - 26.0f), new Vector2(innerWidth, 28.0f), 19, TextAnchor.MiddleLeft);
            caption.color = works ? UITheme.Gain : SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Name", specialty.AbilityName, new Vector2(0.0f, top - 64.0f),
                new Vector2(innerWidth, 44.0f), 32, TextAnchor.MiddleLeft, true);
            Text effect = ScreenUIFactory.CreateText(cardTransform, "Effects",
                $"{LocalFormat.DescribeAbility(specialty, target.Industry)}　・　" +
                $"{target.Name}の税収 +{LocalFormat.Percent(LocalBalance.AbilityTax(target))}",
                new Vector2(0.0f, top - 110.0f), new Vector2(innerWidth, 36.0f), 25, TextAnchor.MiddleLeft, true);
            effect.color = works ? UITheme.Notice : SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Industry", DescribeIndustry(target),
                new Vector2(0.0f, top - 154.0f), new Vector2(innerWidth, 32.0f), 20, TextAnchor.MiddleLeft);
            Text basis = ScreenUIFactory.CreateText(cardTransform, "Basis",
                $"由来　{specialty.Basis}（{specialty.Rank}）", new Vector2(0.0f, top - 192.0f),
                new Vector2(innerWidth, 32.0f), 20, TextAnchor.MiddleLeft);
            basis.color = SubtleTextColor;
            return card.gameObject;
        }

        private GameObject BuildLocalPolicyCard(LocalSpecialty specialty, Vector2 position, Vector2 cardSize)
        {
            Image card = ScreenUIFactory.CreateCard(cardArea, "LocalPolicyCard", position, cardSize, CardColor);
            Transform cardTransform = card.transform;
            float top = cardSize.y * 0.5f;
            // The texts beside the cost and the button, which take the right end.
            const float actionWidth = 420.0f;
            float textWidth = cardSize.x - actionWidth - 64.0f;
            float x = -cardSize.x * 0.5f + 24.0f + textWidth * 0.5f;

            ScreenUIFactory.CreateText(cardTransform, "Name", specialty.Policy.Name, new Vector2(x, top - 34.0f),
                new Vector2(textWidth, 44.0f), 30, TextAnchor.MiddleLeft, true);
            Text description = ScreenUIFactory.CreateText(cardTransform, "Description", specialty.Policy.Description,
                new Vector2(x, top - 82.0f), new Vector2(textWidth, 48.0f), 19, TextAnchor.MiddleLeft);
            description.color = SubtleTextColor;
            ScreenUIFactory.CreateText(cardTransform, "Effects",
                DescribeEffects(specialty.Policy, target).Replace("　すぐに", "\nすぐに"),
                new Vector2(x, top - 138.0f), new Vector2(textWidth, 52.0f), 20, TextAnchor.MiddleLeft);
            ScreenUIFactory.CreateText(cardTransform, "Fact",
                $"{specialty.FactLabel} <b>{EconomyFormat.Colored(specialty.Fact, UITheme.Notice)}</b>\n" +
                $"<size=18>{specialty.FactComment}。</size>",
                new Vector2(x, top - 200.0f), new Vector2(textWidth, 56.0f), 20, TextAnchor.MiddleLeft);
            BuildCostAndButton(cardTransform, specialty.Policy,
                new Vector2(cardSize.x * 0.5f - 20.0f - actionWidth * 0.5f, 0.0f), actionWidth);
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
                HasPartialEffect = true,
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

                    return new RouletteOutcome(result.Roll, EconomyFormat.PartialHeadline(result.Roll),
                        DescribeResult(result, municipality, "\n"));
                },
                Finished = () =>
                {
                    Refresh();
                    resultText.text = $"{municipality.Name}の「{policy.Name}」{(result.Roll.Success ? "が成功しました" : result.Roll.IsPartial ? "は小成功でした" : "は失敗しました")}　" +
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

            if (result.Policy.Category == PolicyCategory.Local && RouletteBalance.EffectShare(result.Roll) > 0.0f)
            {
                parts.Add(EconomyFormat.Colored(
                    $"{municipality.LocalPolicyTurnsLeft}か月間 税収 +{LocalFormat.Percent(LocalBalance.PolicyTax(municipality))}・" +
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
