using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Military;
using TokyoDominion.Roulette;

namespace TokyoDominion.Diplomacy
{
    /// <summary>
    /// The other factions' diplomacy. A faction seeks a pact with a strong neighbour it fears, or
    /// with any neighbour to keep its back safe, and turns on a partner that has become an easy
    /// target. Factions with a high diplomacy rating keep their word more often.
    /// </summary>
    internal sealed class DiplomacyAI
    {
        private readonly DiplomacySystem diplomacy;
        private readonly MilitarySystem military;
        private readonly Random random;

        public DiplomacyAI(DiplomacySystem diplomacy, MilitarySystem military, Random random)
        {
            this.diplomacy = diplomacy;
            this.military = military;
            this.random = random;
        }

        public void TakeTurns(int turn)
        {
            foreach (Faction faction in military.Factions)
            {
                if (!faction.IsAlive || faction.IsPlayer)
                {
                    continue;
                }

                List<Faction> neighbors = diplomacy.GetBorderingFactions(faction.Id);
                if (!ConsiderBetrayal(faction, neighbors, turn) && turn >= DiplomacyBalance.AiProposalStartTurn)
                {
                    ConsiderProposal(faction, neighbors);
                }
            }
        }

        private bool ConsiderBetrayal(Faction faction, List<Faction> neighbors, int turn)
        {
            // With a pact on every border there is nobody left to fight.
            bool hemmedIn = neighbors.Count > 0 &&
                            neighbors.TrueForAll(neighbor => diplomacy.HasPact(faction.Id, neighbor.Id));
            float strength = military.GetStrength(faction.Id);
            foreach (Faction partner in neighbors)
            {
                PactKind pact = diplomacy.GetPact(faction.Id, partner.Id);
                if (pact == PactKind.None ||
                    (partner.IsPlayer && turn < MilitaryBalance.AiAttackPlayerStartTurn))
                {
                    continue;
                }

                float ratio = strength / Math.Max(1.0f, military.GetStrength(partner.Id));
                if (ratio < (hemmedIn ? DiplomacyBalance.AiHemmedInStrengthRatio
                        : DiplomacyBalance.AiBetrayalStrengthRatio))
                {
                    continue;
                }

                if (random.NextDouble() < BetrayalChance(faction, partner, pact, ratio, hemmedIn))
                {
                    diplomacy.BreakPact(faction.Id, partner.Id);
                    return true;
                }
            }

            return false;
        }

        private float BetrayalChance(Faction faction, Faction partner, PactKind pact, float ratio, bool hemmedIn)
        {
            float chance = pact == PactKind.Alliance
                ? DiplomacyBalance.AiBreakAllianceChance
                : DiplomacyBalance.AiBreakNonAggressionChance;
            MunicipalityState capital = military.GetCapital(faction.Id);

            // The greater the advantage the greater the temptation, up to three times.
            chance *= Math.Max(1.0f, Math.Min(3.0f, ratio - 0.5f));
            chance *= 1.3f - capital.Diplomacy / 100.0f;
            // Nobody feels bound to a partner known for breaking its own word.
            chance *= 2.0f - partner.Trust / DiplomacyBalance.MaxTrust;
            return hemmedIn ? chance * DiplomacyBalance.AiHemmedInFactor : chance;
        }

        private void ConsiderProposal(Faction faction, List<Faction> neighbors)
        {
            if (neighbors.Count < 2 || random.NextDouble() >= DiplomacyBalance.AiProposalChance)
            {
                // With a single neighbour a pact would leave the faction nothing to do.
                return;
            }

            float strength = military.GetStrength(faction.Id);
            bool cautious = random.NextDouble() < 0.7;
            Faction best = null;
            float bestScore = float.MinValue;
            foreach (Faction neighbor in neighbors)
            {
                if (diplomacy.GetPact(faction.Id, neighbor.Id) == PactKind.Alliance)
                {
                    continue;
                }

                // A cautious faction turns to the strongest neighbour it fears, others to anyone.
                float ratio = military.GetStrength(neighbor.Id) / Math.Max(1.0f, strength);
                if (cautious && ratio < 0.9f)
                {
                    continue;
                }

                float score = (cautious ? ratio : 0.0f) + (float)random.NextDouble() * 0.5f;
                if (score > bestScore)
                {
                    best = neighbor;
                    bestScore = score;
                }
            }

            if (best == null)
            {
                return;
            }

            // A faction known for betrayal is trusted with a pact only as often as it is trusted.
            if (random.NextDouble() * DiplomacyBalance.MaxTrust > best.Trust)
            {
                return;
            }

            PactKind pact = random.NextDouble() < 0.4 ? PactKind.Alliance : PactKind.NonAggression;
            if (diplomacy.GetPactBlocker(faction.Id, best.Id, pact) != null)
            {
                pact = pact == PactKind.Alliance ? PactKind.NonAggression : PactKind.Alliance;
                if (diplomacy.GetPactBlocker(faction.Id, best.Id, pact) != null)
                {
                    return;
                }
            }

            if (best.IsPlayer)
            {
                diplomacy.AddOffer(faction.Id, pact);
            }
            else
            {
                // Gifts only from money that is not needed to pay the troops.
                float reserve = military.GetUpkeep(faction.Id) * MilitaryBalance.AiReserveMonths;
                int boost = RouletteBalance.MaxBoost;
                while (boost > 0 && military.GetTreasury(faction.Id) - diplomacy.GetProposalCost(faction.Id, boost) <
                       reserve * RouletteBalance.AiBoostReserveFactor)
                {
                    boost--;
                }

                diplomacy.Propose(faction.Id, best.Id, pact, boost);
            }
        }
    }
}
