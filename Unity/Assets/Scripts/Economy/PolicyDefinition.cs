using System.Collections.Generic;

namespace TokyoDominion.Economy
{
    public enum PolicyCategory
    {
        Domestic,
        Economic,

        /// <summary>A policy that only one municipality has; see <see cref="LocalCatalog"/>.</summary>
        Local,
    }

    public enum PolicyStat
    {
        Economy,
        Industry,
        Infrastructure,
        Security,
        Military,
        Diplomacy,
        Stability,
    }

    public readonly struct PolicyEffect
    {
        public PolicyEffect(PolicyStat stat, float amount)
        {
            Stat = stat;
            Amount = amount;
        }

        public PolicyStat Stat { get; }

        /// <summary>Points added at a rating of 50. Lower ratings gain more, higher ones less.</summary>
        public float Amount { get; }
    }

    public sealed class PolicyDefinition
    {
        public PolicyDefinition(string id, PolicyCategory category, string name, string description,
            float costRate, float populationRate, params PolicyEffect[] effects)
        {
            Id = id;
            Category = category;
            Name = name;
            Description = description;
            CostRate = costRate;
            PopulationRate = populationRate;
            Effects = effects;
        }

        public string Id { get; }
        public PolicyCategory Category { get; }
        public string Name { get; }
        public string Description { get; }

        /// <summary>Cost as a share of the municipality's annual budget, so every size can afford it.</summary>
        public float CostRate { get; }

        /// <summary>Population added at once, as a share of the current population.</summary>
        public float PopulationRate { get; }

        public IReadOnlyList<PolicyEffect> Effects { get; }
    }

    public static class PolicyCatalog
    {
        public static readonly IReadOnlyList<PolicyDefinition> All = new[]
        {
            new PolicyDefinition("security_patrol", PolicyCategory.Domestic, "防犯パトロール強化",
                "警察と連携して見回りと防犯カメラを増やします。", 0.04f, 0.0f,
                new PolicyEffect(PolicyStat.Security, 3.0f),
                new PolicyEffect(PolicyStat.Stability, 1.0f)),
            new PolicyDefinition("welfare", PolicyCategory.Domestic, "福祉・医療の充実",
                "高齢者福祉と地域医療を手厚くし、住民の不安を減らします。", 0.05f, 0.0f,
                new PolicyEffect(PolicyStat.Stability, 3.0f)),
            new PolicyDefinition("childcare", PolicyCategory.Domestic, "子育て支援",
                "保育所の整備と子育て世帯への給付で、転入する家族を増やします。", 0.05f, 0.003f,
                new PolicyEffect(PolicyStat.Stability, 2.0f)),
            new PolicyDefinition("urban_development", PolicyCategory.Domestic, "都市基盤整備",
                "道路・駅前・公共施設を整備します。", 0.06f, 0.0f,
                new PolicyEffect(PolicyStat.Infrastructure, 3.0f),
                new PolicyEffect(PolicyStat.Economy, 1.0f)),
            new PolicyDefinition("commerce", PolicyCategory.Economic, "商店街・商業振興",
                "商店街の活性化と創業支援で、地域の稼ぐ力を高めます。", 0.04f, 0.0f,
                new PolicyEffect(PolicyStat.Economy, 3.0f)),
            new PolicyDefinition("industry", PolicyCategory.Economic, "企業誘致",
                "工場やオフィスの立地を補助し、雇用を生み出します。", 0.06f, 0.0f,
                new PolicyEffect(PolicyStat.Industry, 3.0f),
                new PolicyEffect(PolicyStat.Economy, 2.0f)),
            new PolicyDefinition("tourism", PolicyCategory.Economic, "観光PR",
                "名所やイベントを発信し、来訪者を呼び込みます。", 0.03f, 0.0f,
                new PolicyEffect(PolicyStat.Economy, 2.0f),
                new PolicyEffect(PolicyStat.Diplomacy, 2.0f)),
            new PolicyDefinition("tax_cut", PolicyCategory.Economic, "住民税の軽減",
                "一時的に住民の負担を軽くします。支持は上がりますが、財源を使います。", 0.05f, 0.001f,
                new PolicyEffect(PolicyStat.Stability, 3.0f),
                new PolicyEffect(PolicyStat.Economy, 1.0f)),
        };

        public static bool TryGet(string id, out PolicyDefinition policy)
        {
            foreach (PolicyDefinition candidate in All)
            {
                if (candidate.Id == id)
                {
                    policy = candidate;
                    return true;
                }
            }

            policy = null;
            return false;
        }

        public static List<PolicyDefinition> GetByCategory(PolicyCategory category)
        {
            var result = new List<PolicyDefinition>();
            foreach (PolicyDefinition policy in All)
            {
                if (policy.Category == category)
                {
                    result.Add(policy);
                }
            }

            return result;
        }
    }
}
