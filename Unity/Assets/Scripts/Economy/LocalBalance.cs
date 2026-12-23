using System;

namespace TokyoDominion.Economy
{
    /// <summary>
    /// The numbers that tune the local abilities and policies. Industry carries both: every effect is
    /// multiplied by <see cref="IndustryScale"/>, so building it up makes a specialty stronger.
    /// </summary>
    public static class LocalBalance
    {
        /// <summary>Cost of a local policy as a share of the annual budget.</summary>
        public const float PolicyCostRate = 0.08f;

        /// <summary>A local policy lasts for a year. It cannot be repeated before it ends.</summary>
        public const int PolicyTurns = 12;

        /// <summary>Tax that the ability adds in the capital, at an industry rating of 50.</summary>
        public const float AbilityTaxBonus = 0.05f;

        /// <summary>Tax that a running local policy adds in its municipality, at an industry rating of 50.</summary>
        public const float PolicyTaxBonus = 0.20f;

        /// <summary>The most an ability can take off a cost or a loss, so that nothing becomes free.</summary>
        public const float MaxReduction = 0.8f;

        /// <summary>How much industry scales local effects: 0.5 at 0, 1.0 at 50, 1.5 at 100.</summary>
        public static float IndustryScale(float industry)
        {
            return 0.5f + industry / 100.0f;
        }

        public static float AbilityAmount(LocalSpecialty specialty, float industry)
        {
            float amount = specialty.AbilityAmount * IndustryScale(industry);
            return IsReduction(specialty.Ability) ? Math.Min(MaxReduction, amount) : amount;
        }

        /// <summary>
        /// The size of the ability of <paramref name="capital"/>'s faction if it is of this kind, or else 0.
        /// </summary>
        public static float AbilityAmount(MunicipalityState capital, LocalAbilityKind kind)
        {
            LocalSpecialty specialty = capital?.Specialty;
            return specialty != null && specialty.Ability == kind ? AbilityAmount(specialty, capital.Industry) : 0.0f;
        }

        /// <summary>Share of tax that the municipality's ability adds while it is a capital.</summary>
        public static float AbilityTax(MunicipalityState capital)
        {
            return capital.Specialty == null ? 0.0f : AbilityTaxBonus * IndustryScale(capital.Industry);
        }

        /// <summary>Share of tax that the municipality's local policy adds, running or not.</summary>
        public static float PolicyTax(MunicipalityState state)
        {
            return state.Specialty == null ? 0.0f : PolicyTaxBonus * IndustryScale(state.Industry);
        }

        /// <summary>Strength that the municipality's local policy adds to its troops, running or not.</summary>
        public static float PolicyStrength(MunicipalityState state)
        {
            return state.Specialty == null ? 0.0f : state.Specialty.PolicyStrength * IndustryScale(state.Industry);
        }

        /// <summary>Share of the population that moves in when the policy succeeds.</summary>
        public static float PopulationRate(PolicyDefinition policy, MunicipalityState state)
        {
            return policy.PopulationRate *
                   (policy.Category == PolicyCategory.Local ? IndustryScale(state.Industry) : 1.0f);
        }

        private static bool IsReduction(LocalAbilityKind kind)
        {
            switch (kind)
            {
                case LocalAbilityKind.BadEvents:
                case LocalAbilityKind.PolicyCost:
                case LocalAbilityKind.RecruitCost:
                case LocalAbilityKind.DefeatLosses:
                case LocalAbilityKind.GoverningCost:
                    return true;
                default:
                    return false;
            }
        }
    }
}
