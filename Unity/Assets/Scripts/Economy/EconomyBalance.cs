using System;

namespace TokyoDominion.Economy
{
    /// <summary>
    /// The numbers that tune the domestic and economic rules. One turn is one month.
    /// Money is in 100 million yen (億円) and scales with each municipality's real budget,
    /// so a village and a ward play at the same pace.
    /// </summary>
    public static class EconomyBalance
    {
        /// <summary>The first turn is January 2027, just after the population data (Nov 2026).</summary>
        public const int StartYear = 2027;
        public const int StartMonth = 1;

        /// <summary>Money on hand at the start, as a share of the annual budget.</summary>
        public const float StartingTreasuryRate = 0.10f;

        /// <summary>Money left for policies each month, as a share of the annual budget, at stability 50.</summary>
        public const float MonthlyIncomeRate = 0.03f;

        /// <summary>Monthly population change at the best (100) and worst (0) living conditions.</summary>
        public const float MaxMonthlyPopulationGrowth = 0.002f;

        /// <summary>How much each rating weighs in the living conditions. The weights add up to 1.</summary>
        public const float LivingEconomyWeight = 0.30f;
        public const float LivingStabilityWeight = 0.30f;
        public const float LivingInfrastructureWeight = 0.20f;
        public const float LivingSecurityWeight = 0.20f;

        /// <summary>Living conditions at which the population neither grows nor shrinks.</summary>
        public const float SteadyLivingConditions = 45.0f;

        /// <summary>Share of the gap between a rating and its statistics baseline that closes each month.</summary>
        public const float MonthlyRatingDrift = 0.01f;

        /// <summary>Policies of each category that can be carried out in one turn.</summary>
        public const int PoliciesPerCategoryPerTurn = 1;

        /// <summary>How much the economy rating scales the budget: 0.7 at 0, 1.0 at 50, 1.3 at 100.</summary>
        public static float EconomyFactor(float economy)
        {
            return 0.7f + 0.6f * economy / 100.0f;
        }

        /// <summary>How much stability scales tax collection: 0.9 at 0, 1.1 at 100.</summary>
        public static float StabilityFactor(float stability)
        {
            return 0.9f + 0.2f * stability / 100.0f;
        }

        /// <summary>
        /// How much industry adds to tax collection: 1.0 at 0, 1.2 at 100. It only ever adds, so places
        /// with hardly any industry, such as small villages, are not made poorer.
        /// </summary>
        public static float IndustryFactor(float industry)
        {
            return 1.0f + 0.2f * industry / 100.0f;
        }

        /// <summary>
        /// Tax before the local ability and policy, which <see cref="EconomySystem.GetMonthlyIncome"/> adds.
        /// </summary>
        public static float MonthlyIncome(MunicipalityState state)
        {
            // The economy is already in the budget (see Revenue), so it is not applied twice.
            return state.Revenue * MonthlyIncomeRate * StabilityFactor(state.Stability) *
                   IndustryFactor(state.Industry);
        }

        /// <summary>
        /// How attractive a place is to live in (0-100). Economy and stability weigh most,
        /// then infrastructure and security.
        /// </summary>
        public static float LivingConditions(MunicipalityState state)
        {
            return state.Economy * LivingEconomyWeight + state.Stability * LivingStabilityWeight +
                   state.Infrastructure * LivingInfrastructureWeight + state.Security * LivingSecurityWeight;
        }

        /// <summary>Monthly population growth rate: 0 at living conditions 45, ± max at 95 / −5.</summary>
        public static float MonthlyPopulationGrowth(MunicipalityState state)
        {
            float rate = (LivingConditions(state) - SteadyLivingConditions) / 50.0f * MaxMonthlyPopulationGrowth;
            return Math.Max(-MaxMonthlyPopulationGrowth, Math.Min(MaxMonthlyPopulationGrowth, rate));
        }

        /// <summary>The budget grows with the population and the economy, from the real FY2022 revenue.</summary>
        public static float Revenue(MunicipalityState state)
        {
            float populationRatio = state.Data.Population > 0
                ? (float)state.Population / state.Data.Population
                : 1.0f;
            return state.Data.Finance * populationRatio * EconomyFactor(state.Economy) /
                   EconomyFactor(state.Data.Economy);
        }

        /// <summary>
        /// A price in whole steps of 0.1 億円 (10 million yen), and at least one, so that the smallest
        /// villages still pay something.
        /// </summary>
        public static float Price(float amount)
        {
            return Math.Max(0.1f, (float)Math.Round(amount, 1));
        }

        public static float PolicyCost(PolicyDefinition policy, MunicipalityState state)
        {
            return Price(state.Revenue * policy.CostRate);
        }

        /// <summary>
        /// Diminishing returns: the full amount at 50, up to 1.5 times below 25, nothing at 100.
        /// </summary>
        public static float PolicyGain(float amount, float currentRating)
        {
            float scale = (MunicipalityState.MaxRating - currentRating) / 50.0f;
            return amount * Math.Max(0.0f, Math.Min(1.5f, scale));
        }

        /// <summary>The calendar month (1-12) of a turn.</summary>
        public static int GetMonth(int turn)
        {
            return (StartMonth - 1 + Math.Max(0, turn - 1)) % 12 + 1;
        }

        public static string FormatTurnDate(int turn)
        {
            int monthIndex = StartMonth - 1 + Math.Max(0, turn - 1);
            return $"{StartYear + monthIndex / 12}年{monthIndex % 12 + 1}月";
        }
    }
}
