using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Roulette;

namespace TokyoDominion.Military
{
    /// <summary>
    /// The end of a game with allies (統一ルーレット): once the player's allies are the only other factions left,
    /// a roulette decides whether each of them joins the player or turns into the last enemy.
    /// </summary>
    public sealed partial class MilitarySystem
    {
        /// <summary>
        /// The ally whose roulette has to be spun now: the likeliest to join when two are left. Null while
        /// anyone but the player's allies is still standing.
        /// </summary>
        public Faction FindUnionPartner()
        {
            Faction best = null;
            float bestChance = -1.0f;
            if (!PlayerFaction.IsAlive)
            {
                return null;
            }

            foreach (Faction other in factions)
            {
                if (other.IsPlayer || !other.IsAlive)
                {
                    continue;
                }

                if (Diplomacy.GetPact(PlayerFaction.Id, other.Id) != PactKind.Alliance)
                {
                    return null;
                }

                float chance = Diplomacy.EstimateUnion(other.Id).Chance;
                if (chance > bestChance)
                {
                    best = other;
                    bestChance = chance;
                }
            }

            return best;
        }

        /// <summary>Cost (億円) of the extra money for the union roulette. A plain spin is free.</summary>
        public float GetUnionCost(int boost)
        {
            float revenue = 0.0f;
            foreach (MunicipalityState territory in GetTerritories(PlayerFaction.Id))
            {
                revenue += territory.Revenue;
            }

            return RouletteBalance.UnionBoostCost(revenue, boost);
        }

        /// <summary>Why the roulette cannot be spun for this ally with this much extra money, or null when it can.</summary>
        public string GetUnionBlocker(string allyId, int boost)
        {
            if (FindUnionPartner()?.Id != allyId)
            {
                return "まだ統一を呼びかけられません";
            }

            float cost = GetUnionCost(boost);
            return cost > 0.0f && GetTreasury(PlayerFaction.Id) + 0.0001f < cost ? "資金が足りません" : null;
        }

        /// <summary>
        /// Spins the union roulette. On success the ally's territories, troops and money all become the
        /// player's; otherwise the alliance ends for good and the two are enemies.
        /// </summary>
        public bool TryUnite(string allyId, int boost, out RouletteRoll roll, out string error)
        {
            roll = default;
            error = GetUnionBlocker(allyId, boost);
            if (error != null)
            {
                return false;
            }

            Faction ally = factionsById[allyId];
            float chance = RouletteBalance.BoostedChance(Diplomacy.EstimateUnion(allyId).Chance, boost);
            Pay(PlayerFaction.Id, GetUnionCost(boost));
            roll = RouletteRoll.Spin(random, chance);
            if (roll.Success)
            {
                Join(ally);
                AddNews($"{ally.DisplayName}が{PlayerFaction.DisplayName}に加わりました");
            }
            else
            {
                Diplomacy.EndAllianceForGood(allyId);
                AddNews($"{ally.DisplayName}が統一を拒み、{PlayerFaction.DisplayName}との同盟が決裂");
            }

            return true;
        }

        /// <summary>Unlike a conquest, joining of its own will costs the ally nothing.</summary>
        private void Join(Faction ally)
        {
            MunicipalityState allyCapital = GetCapital(ally.Id);
            float treasury = allyCapital.Treasury;
            allyCapital.Treasury = 0.0f;
            Pay(PlayerFaction.Id, -treasury);
            List<MunicipalityState> territories = GetTerritories(ally.Id);
            foreach (MunicipalityState territory in territories)
            {
                territory.OwnerId = PlayerFaction.Id;
            }

            ally.CapitalId = null;
            Diplomacy.RemoveFaction(ally.Id);
        }
    }
}
