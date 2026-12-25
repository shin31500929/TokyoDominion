using System;
using System.Collections.Generic;
using System.Text;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Intrigue;
using TokyoDominion.Military;
using TokyoDominion.Roulette;

namespace TokyoDominion.UI
{
    /// <summary>The items on the screens that the player can tap to read what they do.</summary>
    internal enum StatTopic
    {
        Population,
        Treasury,
        Troops,
        Budget,
        Economy,
        Industry,
        Infrastructure,
        Security,
        Training,
        Diplomacy,
        Stability,
        Difficulty,
    }

    /// <summary>
    /// Explains what each item does in the game. The numbers come from the balance classes and the
    /// policy list, so the texts follow when those are tuned. When a rule starts or stops using an
    /// item, its text here has to change too.
    /// </summary>
    internal static class StatGuide
    {
        /// <summary>Follows the label of an item that can be tapped.</summary>
        public const string TapMark = " <size=16><color=#8E9BE0>ⓘ</color></size>";

        /// <summary>The rating table's rows, in order.</summary>
        public static readonly StatTopic[] Ratings =
        {
            StatTopic.Economy, StatTopic.Industry, StatTopic.Infrastructure, StatTopic.Security,
            StatTopic.Training, StatTopic.Diplomacy, StatTopic.Stability,
        };

        /// <summary>The labels of the ratings, in the same order.</summary>
        public static readonly string[] RatingLabels = Array.ConvertAll(Ratings, GetLabel);

        public static readonly StatTopic[] GameTopics =
        {
            StatTopic.Population, StatTopic.Treasury, StatTopic.Troops, StatTopic.Budget,
            StatTopic.Economy, StatTopic.Industry, StatTopic.Infrastructure, StatTopic.Security,
            StatTopic.Training, StatTopic.Diplomacy, StatTopic.Stability,
        };

        public static readonly StatTopic[] SelectTopics =
        {
            StatTopic.Population, StatTopic.Treasury, StatTopic.Troops, StatTopic.Budget,
            StatTopic.Economy, StatTopic.Industry, StatTopic.Infrastructure, StatTopic.Security,
            StatTopic.Training, StatTopic.Diplomacy, StatTopic.Stability, StatTopic.Difficulty,
        };

        public static string GetLabel(StatTopic topic)
        {
            switch (topic)
            {
                case StatTopic.Population: return "人口";
                case StatTopic.Treasury: return "資金";
                case StatTopic.Troops: return "兵力";
                case StatTopic.Budget: return "予算";
                case StatTopic.Economy: return "経済";
                case StatTopic.Industry: return "産業";
                case StatTopic.Infrastructure: return "インフラ";
                case StatTopic.Security: return "治安";
                case StatTopic.Training: return "練度";
                case StatTopic.Diplomacy: return "外交";
                case StatTopic.Stability: return "安定";
                case StatTopic.Difficulty: return "難易度";
                default: throw new ArgumentOutOfRangeException(nameof(topic), topic, null);
            }
        }

        /// <summary>One sentence on what the item is.</summary>
        public static string GetSummary(StatTopic topic)
        {
            switch (topic)
            {
                case StatTopic.Population: return "自治体に住んでいる人の数です。";
                case StatTopic.Treasury: return "政策や軍事に使えるお金です。勢力全体の分が首都に集まります。";
                case StatTopic.Troops: return "自治体にいる兵の数です。画面上部の数字は勢力全体の合計です。";
                case StatTopic.Budget: return "自治体の1年間の予算です。手持ちのお金ではなく、財政の大きさを表します。";
                case StatTopic.Economy: return "地域の稼ぐ力です。お金と人口の両方に効きます。";
                case StatTopic.Industry: return "企業や工場の集まり具合です。お金と、ご当地の能力・政策に効きます。";
                case StatTopic.Infrastructure: return "道路や駅、公共施設の充実度です。";
                case StatTopic.Security: return "犯罪の少なさ、暮らしの安全さです。";
                case StatTopic.Training: return "兵の強さです。同じ人数でも、練度が高いほど強く戦えます。";
                case StatTopic.Diplomacy: return "他の勢力との交渉力です。自勢力では首都の値だけが使われます。";
                case StatTopic.Stability: return "住民の支持と暮らしの落ち着きです。お金と人口の両方に効きます。";
                case StatTopic.Difficulty: return "この自治体で始めたときの難しさの目安です。";
                default: throw new ArgumentOutOfRangeException(nameof(topic), topic, null);
            }
        }

        /// <summary>What the item changes in the game.</summary>
        public static List<string> GetEffects(StatTopic topic)
        {
            switch (topic)
            {
                case StatTopic.Population:
                    return new List<string>
                    {
                        "多いほど予算が増え、毎ターンの税収も増える",
                        "多いほど兵力の上限が上がる（15〜64歳の人口で決まる）",
                    };
                case StatTopic.Treasury:
                    return new List<string>
                    {
                        "政策、部隊編成、軍事訓練、調略の費用になる",
                        "ルーレットの前に追加で使うと、政策・部隊編成・訓練・外交の提案・調略は成功率が" +
                        $"1段階ごとに+{EconomyFormat.Percent(RouletteBalance.BoostChance)}、侵攻は攻撃力が" +
                        $"+{EconomyFormat.Percent(RouletteBalance.InvasionBoostStrength)}（{RouletteBalance.MaxBoost}段階まで）",
                        $"兵の維持費を払えないと、全領土で兵の{EconomyFormat.Percent(MilitaryBalance.DesertionRate)}が離脱する",
                    };
                case StatTopic.Troops:
                    return new List<string>
                    {
                        "多いほど侵攻の勝率が上がり、攻め込まれても守りやすくなる",
                        $"侵攻では、その自治体の兵の{EconomyFormat.Percent(MilitaryBalance.AttackShare)}と、他の領土の兵の" +
                        $"{EconomyFormat.Percent(MilitaryBalance.SupportShare)}が出撃する。守るときも他の領土から" +
                        $"{EconomyFormat.Percent(MilitaryBalance.SupportShare)}が駆けつける",
                        "同盟相手が敵に隣接していれば、攻めるときも守るときも同盟相手の戦闘力の" +
                        $"{EconomyFormat.Percent(DiplomacyBalance.AllySupportShare)}が加わる",
                        "勢力の戦力が大きいほど、同盟や不可侵条約の提案を受け入れてもらいやすい",
                        "多いほど毎ターンの維持費が増える",
                    };
                case StatTopic.Budget:
                    return new List<string>
                    {
                        $"毎ターン、予算の約{EconomyFormat.Percent(EconomyBalance.MonthlyIncomeRate)}が税収として資金に入る（安定、産業、ご当地の能力・政策で増減）",
                        "政策や軍事の費用も予算に合わせて高くなる",
                    };
                case StatTopic.Economy:
                    return new List<string>
                    {
                        "高いほど予算が増え、税収も増える（100なら50のときの" +
                        $"{EconomyBalance.EconomyFactor(100.0f) / EconomyBalance.EconomyFactor(50.0f):0.0}倍）",
                        LivingEffect(EconomyBalance.LivingEconomyWeight),
                    };
                case StatTopic.Industry:
                    return new List<string>
                    {
                        $"高いほど毎ターンの税収が増える（0で{EconomyBalance.IndustryFactor(0.0f):0.0}倍、" +
                        $"50で{EconomyBalance.IndustryFactor(50.0f):0.0}倍、" +
                        $"100で{EconomyBalance.IndustryFactor(100.0f):0.0}倍）",
                        "予算は変わらないので、政策や軍事の費用は高くならない",
                        $"ご当地の特殊能力と政策の効果が大きくなる（0で{LocalBalance.IndustryScale(0.0f):0.0}倍、" +
                        $"50で{LocalBalance.IndustryScale(50.0f):0.0}倍、100で{LocalBalance.IndustryScale(100.0f):0.0}倍）",
                    };
                case StatTopic.Infrastructure:
                    return new List<string> { LivingEffect(EconomyBalance.LivingInfrastructureWeight) };
                case StatTopic.Security:
                    return new List<string>
                    {
                        LivingEffect(EconomyBalance.LivingSecurityWeight),
                        "首都の治安が低い勢力ほど、調略の「かく乱工作」を受けやすい（自勢力も同じ）",
                    };
                case StatTopic.Training:
                    return new List<string>
                    {
                        "その自治体の兵の強さが、攻めるときも守るときも変わる（0で" +
                        $"{MilitaryBalance.Quality(0.0f):0.0}倍、50で{MilitaryBalance.Quality(50.0f):0.0}倍、" +
                        $"100で{MilitaryBalance.Quality(100.0f):0.0}倍）",
                    };
                case StatTopic.Diplomacy:
                    return new List<string>
                    {
                        "高いほど同盟や不可侵条約の提案を受け入れてもらいやすい",
                        $"受諾の見込みは、外交{DiplomacyBalance.DiplomacyMiddle:0}を基準に1上がるごとに" +
                        $"+{DiplomacyBalance.ProposerDiplomacyWeight:0.0}%（最大±{DiplomacyBalance.MaxDiplomacyBonus:0}%）",
                        "同盟相手だけが残ったときの「統一ルーレット」も、首都の外交が高いほど成功しやすい",
                        "首都の外交が高いほど、外交画面の「調略」が成功しやすい",
                        "他の勢力は、首都の外交が低いほど条約を破りやすい",
                    };
                case StatTopic.Stability:
                    return new List<string>
                    {
                        $"高いほど毎ターンの税収が増える（0で{EconomyBalance.StabilityFactor(0.0f):0.0}倍、" +
                        $"100で{EconomyBalance.StabilityFactor(100.0f):0.0}倍）",
                        LivingEffect(EconomyBalance.LivingStabilityWeight),
                        "首都の安定が低い勢力ほど、調略の「寝返り工作」を受けやすい（自勢力も同じ）",
                    };
                case StatTopic.Difficulty:
                    return new List<string>
                    {
                        "表示だけの目安で、難易度そのものではルールは変わらない",
                        $"町か村で始めると「地の利」が付き、自分の町村の防御力が{MilitaryBalance.HomeGroundFactor:0}倍になる",
                        $"町か村で始めると「奇襲」も使え、自分の{MilitaryBalance.SurpriseStrengthRatio:0.0}倍以上強い相手は、" +
                        "攻められても他の領土から援軍を呼べない",
                    };
                default: throw new ArgumentOutOfRangeException(nameof(topic), topic, null);
            }
        }

        /// <summary>What raises and lowers the item.</summary>
        public static List<string> GetCauses(StatTopic topic)
        {
            switch (topic)
            {
                case StatTopic.Population:
                    return new List<string>
                    {
                        $"毎ターン、住みやすさが{EconomyBalance.SteadyLivingConditions:0}より高いと増え、低いと減る" +
                        $"（最大{EconomyBalance.MaxMonthlyPopulationGrowth * 100.0f:0.0}%）",
                        $"住みやすさは、経済{EconomyFormat.Percent(EconomyBalance.LivingEconomyWeight)}・" +
                        $"安定{EconomyFormat.Percent(EconomyBalance.LivingStabilityWeight)}・" +
                        $"インフラ{EconomyFormat.Percent(EconomyBalance.LivingInfrastructureWeight)}・" +
                        $"治安{EconomyFormat.Percent(EconomyBalance.LivingSecurityWeight)}の割合で決まる",
                        DescribePolicies(policy => policy.PopulationRate,
                            amount => $"+{amount * 100.0f:0.0}%") + "で増える",
                        "「ご当地」の政策が成功すると、移住者が増える",
                    };
                case StatTopic.Treasury:
                    return new List<string>
                    {
                        $"開始時は予算の{EconomyFormat.Percent(EconomyBalance.StartingTreasuryRate)}。毎ターン、全領土の税収で増え、兵の維持費で減る",
                        "侵攻すると出撃費がかかる（区から出るときが最も高い）",
                        $"他の勢力に勝つと、その資金の{EconomyFormat.Percent(MilitaryBalance.PlunderRate)}を奪える",
                        EventCause,
                    };
                case StatTopic.Troops:
                    return new List<string>
                    {
                        $"軍事の「部隊編成」で、上限の{EconomyFormat.Percent(MilitaryBalance.RecruitShare)}まで一度に増やせる。「一括編成」なら全領土をまとめて編成できる",
                        "隣り合う自分の領土から移動できる",
                        $"調略の「寝返り工作」が成功すると、相手の兵の最大{EconomyFormat.Percent(IntrigueBalance.DefectionShare)}が" +
                        "首都に加わる（上限を超えてもよい）。反対に、他の勢力に誘われて減ることもある",
                        EventCause,
                        "戦いで減る。攻めて敗れると、反撃を受けてさらに減ることがある",
                        $"領土が2つ以上あると、統治コストで毎ターン減る（1つ増えるごとに" +
                        $"{EconomyFormat.Percent(MilitaryBalance.GoverningRate)}、最大{EconomyFormat.Percent(MilitaryBalance.MaxGoverningRate)}）",
                        $"侵攻の失敗や維持費の不足で上限の{EconomyFormat.Percent(MilitaryBalance.CollapseTroopShare)}を下回ると" +
                        "帝国崩壊。領土が独立し、元の自治体だけで再出発する",
                    };
                case StatTopic.Budget:
                    return new List<string> { "人口と経済が上がると増え、下がると減る" };
                case StatTopic.Economy:
                    return RatingCauses(PolicyStat.Economy, MilitaryBalance.ConquestEconomyLoss);
                case StatTopic.Industry:
                    return RatingCauses(PolicyStat.Industry, 0.0f);
                case StatTopic.Infrastructure:
                    return RatingCauses(PolicyStat.Infrastructure, 0.0f);
                case StatTopic.Security:
                    return RatingCauses(PolicyStat.Security, 0.0f);
                case StatTopic.Training:
                    return new List<string>
                    {
                        $"軍事の「軍事訓練」で上がる（+{MilitaryBalance.TrainingGain:0}、高いほど上がりにくい）",
                        "時間がたっても下がらない",
                        EventCause,
                    };
                case StatTopic.Diplomacy:
                    return RatingCauses(PolicyStat.Diplomacy, 0.0f);
                case StatTopic.Stability:
                    return RatingCauses(PolicyStat.Stability, MilitaryBalance.ConquestStabilityLoss);
                case StatTopic.Difficulty:
                    return new List<string> { "兵力の上限が大きい自治体ほど「やさしい」に近づく" };
                default: throw new ArgumentOutOfRangeException(nameof(topic), topic, null);
            }
        }

        private const string EventCause = "ときどき起こる選択イベントで、選んだ答えによって増えたり減ったりする";

        private static string LivingEffect(float weight)
        {
            return $"住みやすさの{EconomyFormat.Percent(weight)}を占め、高いほど人口が増えやすく、低いと減りやすい";
        }

        private static List<string> RatingCauses(PolicyStat stat, float conquestLoss)
        {
            var causes = new List<string>
            {
                DescribePolicies(policy => GetAmount(policy, stat), amount => $"+{amount:0}") +
                "で上がる。高いほど上がりにくい",
                $"毎ターン、元の統計値との差の{EconomyFormat.Percent(EconomyBalance.MonthlyRatingDrift)}ずつ元の値へ戻る",
                EventCause,
            };
            if (conquestLoss > 0.0f)
            {
                causes.Add($"占領された自治体では{conquestLoss:0}下がる");
            }

            return causes;
        }

        private static float GetAmount(PolicyDefinition policy, PolicyStat stat)
        {
            foreach (PolicyEffect effect in policy.Effects)
            {
                if (effect.Stat == stat)
                {
                    return effect.Amount;
                }
            }

            return 0.0f;
        }

        /// <summary>The policies that raise an item, e.g. "内政の「子育て支援」（+2）".</summary>
        private static string DescribePolicies(Func<PolicyDefinition, float> getAmount, Func<float, string> format)
        {
            var builder = new StringBuilder();
            foreach (PolicyCategory category in new[] { PolicyCategory.Domestic, PolicyCategory.Economic })
            {
                bool first = true;
                foreach (PolicyDefinition policy in PolicyCatalog.GetByCategory(category))
                {
                    float amount = getAmount(policy);
                    if (amount <= 0.0f)
                    {
                        continue;
                    }

                    if (first)
                    {
                        builder.Append(builder.Length > 0 ? "、" : string.Empty)
                            .Append(EconomyFormat.GetCategoryLabel(category)).Append("の");
                        first = false;
                    }

                    builder.Append($"「{policy.Name}」（{format(amount)}）");
                }
            }

            return builder.ToString();
        }
    }
}
