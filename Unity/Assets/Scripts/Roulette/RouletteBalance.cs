using System;
using TokyoDominion.Economy;
using TokyoDominion.Municipality;

namespace TokyoDominion.Roulette
{
    /// <summary>
    /// The numbers that tune the roulettes: how often actions succeed, what extra money buys, how
    /// often the special assist roulette appears, and what a sortie costs.
    /// </summary>
    public static class RouletteBalance
    {
        // ----- Action roulette (0-1 chances) -----

        public const float PolicyChance = 0.70f;
        public const float RecruitChance = 0.80f;
        public const float TrainingChance = 0.75f;

        /// <summary>
        /// What a policy, 部隊編成 or 軍事訓練 achieves with a 小成功, as a share of the full effect.
        /// </summary>
        public const float PartialEffect = 0.5f;

        /// <summary>
        /// Share of the misses of those actions that achieve nothing at all. The rest are a 小成功.
        /// </summary>
        public const float FailureShare = 1.0f / 3.0f;

        /// <summary>Every action can fail: at least this often, however much money or strength is behind it.</summary>
        public const float MinFailureChance = 0.05f;
        public const float MaxChance = 1.0f - MinFailureChance;

        /// <summary>How many times extra money can be added to one action.</summary>
        public const int MaxBoost = 3;

        /// <summary>Chance added by each step of extra money for policies, troops and proposals.</summary>
        public const float BoostChance = 0.10f;

        /// <summary>Price of each step, as a share of the action's own cost.</summary>
        public const float BoostCostShare = 0.30f;

        /// <summary>
        /// Extra money for an invasion buys supplies: each step makes the attack this much stronger,
        /// which raises the chance of winning without letting money alone beat a far larger army.
        /// </summary>
        public const float InvasionBoostStrength = 0.10f;

        /// <summary>
        /// Price of each step for an invasion or a proposal, which cost nothing themselves, as a
        /// share of the annual budget of the attacking municipality or the proposer's capital.
        /// </summary>
        public const float InvasionBoostBudgetRate = 0.02f;
        public const float ProposalBoostBudgetRate = 0.015f;

        /// <summary>
        /// Price of each step for the union roulette, as a share of the annual budget of all the player's
        /// territories: by then the capital's own budget is small change.
        /// </summary>
        public const float UnionBoostBudgetRate = 0.005f;

        /// <summary>The other factions keep this many times their reserve before paying for a boost.</summary>
        public const float AiBoostReserveFactor = 1.5f;

        public static int ClampBoost(int boost)
        {
            return Math.Max(0, Math.Min(MaxBoost, boost));
        }

        public static float BoostedChance(float chance, int boost)
        {
            return Math.Max(0.0f, Math.Min(MaxChance, chance + ClampBoost(boost) * BoostChance));
        }

        /// <summary>Chance that a policy, 部隊編成 or 軍事訓練 with this chance of success achieves nothing.</summary>
        public static float FailureChance(float chance)
        {
            float miss = 1.0f - chance;
            float failure = Math.Max(MinFailureChance, miss * FailureShare);
            // Rounding must not leave a sliver of 小成功.
            return miss - failure < 0.001f ? miss : failure;
        }

        /// <summary>Share of its full effect that a policy, 部隊編成 or 軍事訓練 has after this spin.</summary>
        public static float EffectShare(RouletteRoll roll)
        {
            return roll.Success ? 1.0f : roll.IsPartial ? PartialEffect : 0.0f;
        }

        /// <summary>
        /// What is left of a whole number, e.g. of troops, after this spin: at least 1 unless it failed.
        /// </summary>
        public static int Achieved(int amount, RouletteRoll roll)
        {
            return roll.Success ? amount
                : roll.IsPartial ? Math.Min(amount, Math.Max(1, (int)Math.Round(amount * PartialEffect)))
                : 0;
        }

        /// <summary>An action's cost with extra money. Each step costs at least 0.1 億円.</summary>
        public static float BoostedCost(float cost, int boost)
        {
            return cost + BoostPrice(cost * BoostCostShare, boost);
        }

        public static float InvasionBoostCost(float revenue, int boost)
        {
            return BoostPrice(revenue * InvasionBoostBudgetRate, boost);
        }

        public static float ProposalBoostCost(float revenue, int boost)
        {
            return BoostPrice(revenue * ProposalBoostBudgetRate, boost);
        }

        public static float UnionBoostCost(float revenue, int boost)
        {
            return BoostPrice(revenue * UnionBoostBudgetRate, boost);
        }

        private static float BoostPrice(float step, int boost)
        {
            return ClampBoost(boost) * EconomyBalance.Price(step);
        }

        // ----- Limits on a sortie -----

        /// <summary>Share of attack strength lost when troops set out from this type of municipality.</summary>
        public static float SortieMilitaryRate(string municipalityType)
        {
            switch (municipalityType)
            {
                case MunicipalityData.TypeWard: return 0.10f;
                case MunicipalityData.TypeCity: return 0.05f;
                case MunicipalityData.TypeTown: return 0.03f;
                default: return 0.01f;
            }
        }

        /// <summary>Share of the faction's money spent when troops set out from this type of municipality.</summary>
        public static float SortieFinanceRate(string municipalityType)
        {
            switch (municipalityType)
            {
                case MunicipalityData.TypeWard: return 0.20f;
                case MunicipalityData.TypeCity: return 0.10f;
                case MunicipalityData.TypeTown: return 0.08f;
                default: return 0.05f;
            }
        }

        // ----- Special assist roulette -----

        /// <summary>
        /// Chance each turn that a faction gets a spin. Help is for those who need it: the stronger the
        /// faction, the more it has to rely on its own decisions.
        /// </summary>
        public static float AssistChance(StrengthTier tier)
        {
            switch (tier)
            {
                case StrengthTier.VeryWeak: return 0.25f;
                case StrengthTier.Weak: return 0.20f;
                case StrengthTier.Average: return 0.12f;
                default: return 0.08f;
            }
        }

        /// <summary>
        /// A faction's size (the troops its territories can keep) against the average living faction
        /// decides its tier. Below these shares it is very weak, weak or average; above, strong.
        /// </summary>
        public const float VeryWeakShare = 0.25f;
        public const float WeakShare = 0.70f;
        public const float AverageShare = 1.30f;
    }
}
