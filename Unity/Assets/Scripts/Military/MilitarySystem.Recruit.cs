using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Roulette;

namespace TokyoDominion.Military
{
    /// <summary>
    /// Raising troops in all of a faction's territories at once (一括編成). It is a shortcut for doing them one
    /// by one: each territory has the same price, the same chance and a spin of its own.
    /// </summary>
    public sealed partial class MilitarySystem
    {
        /// <summary>
        /// The territories that can raise troops this turn, in the order the money goes to them: those that
        /// border an enemy first, then those that raise the most. With too little money for all of them, the
        /// ones that cannot be paid for are left out.
        /// </summary>
        public List<MunicipalityState> GetBulkRecruitTargets(string factionId, int boost = 0)
        {
            return PlanBulkRecruit(factionId, boost, out _);
        }

        /// <summary>Cost (億円) of raising troops in all of <see cref="GetBulkRecruitTargets"/>.</summary>
        public float GetBulkRecruitCost(string factionId, int boost = 0)
        {
            PlanBulkRecruit(factionId, boost, out float cost);
            return cost;
        }

        /// <summary>How many territories could still raise troops this turn, whatever it costs.</summary>
        public int CountRecruitable(string factionId)
        {
            return GetTerritories(factionId).FindAll(CanStillRecruit).Count;
        }

        public string GetBulkRecruitBlocker(string factionId, int boost = 0)
        {
            if (GetBulkRecruitTargets(factionId, boost).Count > 0)
            {
                return null;
            }

            if (CountRecruitable(factionId) > 0)
            {
                return "資金が足りません";
            }

            return GetTerritories(factionId).Exists(territory => recruitedThisTurn.Contains(territory.Id))
                ? "このターンは編成済み"
                : "兵力が上限です";
        }

        /// <summary>
        /// Spins once for each of <see cref="GetBulkRecruitTargets"/>. Returns false when there are none.
        /// </summary>
        public bool TryRecruitAll(string factionId, int boost, out BulkRecruitResult result, out string error)
        {
            result = null;
            error = GetBulkRecruitBlocker(factionId, boost);
            if (error != null)
            {
                return false;
            }

            float cost = 0.0f;
            var recruits = new List<RecruitResult>();
            foreach (MunicipalityState territory in GetBulkRecruitTargets(factionId, boost))
            {
                float price = GetRecruitCost(territory, boost);
                if (TryRecruit(territory, boost, out int raised, out RouletteRoll roll, out _))
                {
                    cost += price;
                    recruits.Add(new RecruitResult(territory, raised, roll));
                }
            }

            result = new BulkRecruitResult(recruits, cost);
            return true;
        }

        private bool CanStillRecruit(MunicipalityState territory)
        {
            return !recruitedThisTurn.Contains(territory.Id) && MilitaryBalance.RecruitAmount(territory) > 0;
        }

        private List<MunicipalityState> PlanBulkRecruit(string factionId, int boost, out float cost)
        {
            var candidates = new List<(MunicipalityState Territory, bool Front, int Amount)>();
            foreach (MunicipalityState territory in GetTerritories(factionId))
            {
                if (CanStillRecruit(territory))
                {
                    candidates.Add((territory, GetEnemyLinks(territory).Count > 0,
                        MilitaryBalance.RecruitAmount(territory)));
                }
            }

            candidates.Sort((a, b) =>
            {
                int order = b.Front.CompareTo(a.Front);
                order = order != 0 ? order : b.Amount.CompareTo(a.Amount);
                return order != 0 ? order : string.CompareOrdinal(a.Territory.Id, b.Territory.Id);
            });

            cost = 0.0f;
            float treasury = GetTreasury(factionId);
            var targets = new List<MunicipalityState>();
            foreach ((MunicipalityState territory, _, _) in candidates)
            {
                float price = GetRecruitCost(territory, boost);
                // Rounded like the treasury when it pays, so that the plan and the payments agree.
                float total = (float)Math.Round(cost + price, 1);
                if (total <= treasury + 0.0001f)
                {
                    cost = total;
                    targets.Add(territory);
                }
            }

            return targets;
        }
    }

    /// <summary>How raising troops went in one territory of a 一括編成.</summary>
    public readonly struct RecruitResult
    {
        internal RecruitResult(MunicipalityState territory, int raised, RouletteRoll roll)
        {
            Territory = territory;
            Raised = raised;
            Roll = roll;
        }

        public MunicipalityState Territory { get; }
        public int Raised { get; }
        public RouletteRoll Roll { get; }
    }

    /// <summary>The outcome of a 一括編成.</summary>
    public sealed class BulkRecruitResult
    {
        internal BulkRecruitResult(IReadOnlyList<RecruitResult> recruits, float cost)
        {
            Recruits = recruits;
            Cost = cost;
            foreach (RecruitResult recruit in recruits)
            {
                Raised += recruit.Raised;
                Successes += recruit.Roll.Success ? 1 : 0;
            }
        }

        public IReadOnlyList<RecruitResult> Recruits { get; }

        /// <summary>Money paid, for the failed spins too (億円).</summary>
        public float Cost { get; }
        public int Raised { get; }
        public int Successes { get; }
    }
}
