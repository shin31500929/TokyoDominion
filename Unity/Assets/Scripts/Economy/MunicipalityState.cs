using System;
using TokyoDominion.Municipality;

namespace TokyoDominion.Economy
{
    /// <summary>
    /// The values of one municipality that change while a game is played. It starts from the
    /// public-statistics values in <see cref="MunicipalityData"/>, which stay unchanged as the baseline.
    /// </summary>
    public sealed class MunicipalityState
    {
        public const float MinRating = 0.0f;
        public const float MaxRating = 100.0f;

        public MunicipalityState(MunicipalityData data)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            ExactPopulation = data.Population;
            Revenue = data.Finance;
            Economy = data.Economy;
            Industry = data.Industry;
            Infrastructure = data.Infrastructure;
            Security = data.Security;
            Military = data.Military;
            Diplomacy = data.Diplomacy;
            Stability = data.Stability;
            Treasury = (float)Math.Round(data.Finance * EconomyBalance.StartingTreasuryRate, 1);
            OwnerId = data.OwnerId;
            Specialty = LocalCatalog.Find(data.Id);
        }

        /// <summary>The municipality's fixed data, loaded from JSON.</summary>
        public MunicipalityData Data { get; }

        /// <summary>The municipality's local ability and policy, or null when it has none.</summary>
        public LocalSpecialty Specialty { get; }

        /// <summary>Months that the local policy still works for; 0 when it is not running.</summary>
        public int LocalPolicyTurnsLeft { get; internal set; }

        /// <summary>Share of strength that the running local policy adds to the troops here.</summary>
        public float LocalStrengthBonus => LocalPolicyTurnsLeft > 0 ? LocalBalance.PolicyStrength(this) : 0.0f;

        public string Id => Data.Id;
        public string Name => Data.Name;

        public int Population => (int)Math.Round(ExactPopulation);

        /// <summary>Population with the fractions kept, so small villages still change over time.</summary>
        internal double ExactPopulation { get; set; }

        /// <summary>Annual budget size in 100 million yen (億円). Starts from the FY2022 revenue.</summary>
        public float Revenue { get; internal set; }

        /// <summary>Money the player can spend on policies, in 100 million yen (億円).</summary>
        public float Treasury { get; internal set; }

        public float Economy { get; internal set; }
        public float Industry { get; internal set; }
        public float Infrastructure { get; internal set; }
        public float Security { get; internal set; }
        public float Military { get; internal set; }
        public float Diplomacy { get; internal set; }
        public float Stability { get; internal set; }

        /// <summary>The faction that rules this municipality. A faction's id is its founding municipality's id.</summary>
        public string OwnerId { get; internal set; }

        /// <summary>Soldiers stationed here.</summary>
        public int Troops { get; internal set; }

        /// <summary>Population aged 15-64, following the current population from the 2020 census share.</summary>
        public double WorkingAgePopulation => Data.Population > 0
            ? ExactPopulation * Data.WorkingAgePopulation / Data.Population
            : Data.WorkingAgePopulation;

        public float GetRating(PolicyStat stat)
        {
            switch (stat)
            {
                case PolicyStat.Economy: return Economy;
                case PolicyStat.Industry: return Industry;
                case PolicyStat.Infrastructure: return Infrastructure;
                case PolicyStat.Security: return Security;
                case PolicyStat.Military: return Military;
                case PolicyStat.Diplomacy: return Diplomacy;
                case PolicyStat.Stability: return Stability;
                default: throw new ArgumentOutOfRangeException(nameof(stat), stat, null);
            }
        }

        internal void SetRating(PolicyStat stat, float value)
        {
            value = Clamp(value);
            switch (stat)
            {
                case PolicyStat.Economy: Economy = value; break;
                case PolicyStat.Industry: Industry = value; break;
                case PolicyStat.Infrastructure: Infrastructure = value; break;
                case PolicyStat.Security: Security = value; break;
                case PolicyStat.Military: Military = value; break;
                case PolicyStat.Diplomacy: Diplomacy = value; break;
                case PolicyStat.Stability: Stability = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(stat), stat, null);
            }
        }

        internal static float Clamp(float value)
        {
            if (float.IsNaN(value))
            {
                return MinRating;
            }

            return Math.Max(MinRating, Math.Min(MaxRating, value));
        }
    }
}
