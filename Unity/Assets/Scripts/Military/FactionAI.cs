using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Intrigue;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;

namespace TokyoDominion.Military
{
    /// <summary>
    /// A simple computer player for every faction but the player's. Each turn a faction keeps a few
    /// months of troop pay in reserve, spends on a domestic, an economic and a local policy at its capital,
    /// raises troops where it borders enemies, and attacks the neighbour with the most to win where it
    /// expects a clear advantage. Now and then it plots against a neighbour that it cannot beat yet.
    /// </summary>
    internal sealed class FactionAI
    {
        private readonly MilitarySystem military;
        private readonly EconomySystem economy;
        private readonly Random random;

        public FactionAI(MilitarySystem military, EconomySystem economy, Random random)
        {
            this.military = military;
            this.economy = economy;
            this.random = random;
        }

        /// <summary>Lets every other faction act once, in random order.</summary>
        public void TakeTurns(int turn)
        {
            var order = new List<Faction>();
            foreach (Faction faction in military.Factions)
            {
                if (faction.IsAlive && !faction.IsPlayer)
                {
                    order.Add(faction);
                }
            }

            Shuffle(order);
            foreach (Faction faction in order)
            {
                // An earlier faction this turn may have taken its last territory.
                if (faction.IsAlive)
                {
                    TakeTurn(faction, turn);
                }
            }
        }

        private void TakeTurn(Faction faction, int turn)
        {
            MunicipalityState capital = military.GetCapital(faction.Id);
            if (capital == null)
            {
                return;
            }

            float reserve = military.GetUpkeep(faction.Id) * MilitaryBalance.AiReserveMonths;
            List<MunicipalityState> territories = military.GetTerritories(faction.Id);
            var frontier = new List<MunicipalityState>();
            foreach (MunicipalityState territory in territories)
            {
                if (military.GetEnemyLinks(territory).Count > 0)
                {
                    frontier.Add(territory);
                }
            }

            // A faction under threat raises troops first; a safe one builds its economy first.
            bool threatened = IsThreatened(frontier);
            if (threatened)
            {
                Recruit(faction, frontier, reserve);
                CarryOutPolicies(capital, reserve);
            }
            else
            {
                CarryOutPolicies(capital, reserve);
                Recruit(faction, frontier, reserve);
            }

            // Territories away from the front raise troops too, and send them forward.
            if (territories.Count > frontier.Count)
            {
                var interior = new List<MunicipalityState>();
                foreach (MunicipalityState territory in territories)
                {
                    if (!frontier.Contains(territory))
                    {
                        interior.Add(territory);
                    }
                }

                Recruit(faction, interior, reserve * 2.0f);
                MoveTowardFront(faction, territories, frontier);
            }

            Train(faction, frontier, reserve);

            bool mayAttackPlayer = turn >= MilitaryBalance.AiAttackPlayerStartTurn;
            if (turn >= MilitaryBalance.AiInvasionStartTurn && Plot(faction, frontier, reserve, mayAttackPlayer))
            {
                // The player reads of the plot and has a turn to prepare before this faction invades.
                return;
            }

            if (turn >= MilitaryBalance.AiInvasionStartTurn && random.NextDouble() < MilitaryBalance.AiAggression)
            {
                Invade(frontier, mayAttackPlayer);
            }
        }

        /// <summary>Moves troops from each territory away from the front one step closer to it.</summary>
        private void MoveTowardFront(Faction faction, List<MunicipalityState> territories,
            List<MunicipalityState> frontier)
        {
            // Distance (in borders) from each territory to the nearest front-line territory.
            var distance = new Dictionary<string, int>(StringComparer.Ordinal);
            var queue = new Queue<MunicipalityState>();
            foreach (MunicipalityState territory in frontier)
            {
                distance[territory.Id] = 0;
                queue.Enqueue(territory);
            }

            while (queue.Count > 0)
            {
                MunicipalityState current = queue.Dequeue();
                foreach (AdjacencyLink link in military.Adjacency.GetLinks(current.Id))
                {
                    if (economy.TryGetState(link.GetOther(current.Id), out MunicipalityState next) &&
                        next.OwnerId == faction.Id && !distance.ContainsKey(next.Id))
                    {
                        distance[next.Id] = distance[current.Id] + 1;
                        queue.Enqueue(next);
                    }
                }
            }

            foreach (MunicipalityState territory in territories)
            {
                if (!distance.TryGetValue(territory.Id, out int own) || own == 0)
                {
                    continue;
                }

                foreach (AdjacencyLink link in military.Adjacency.GetLinks(territory.Id))
                {
                    if (economy.TryGetState(link.GetOther(territory.Id), out MunicipalityState next) &&
                        distance.TryGetValue(next.Id, out int nextDistance) && nextDistance < own)
                    {
                        military.TryMoveTroops(territory, next, out _, out _);
                        break;
                    }
                }
            }
        }

        private bool IsThreatened(List<MunicipalityState> frontier)
        {
            foreach (MunicipalityState territory in frontier)
            {
                foreach (AdjacencyLink link in military.GetEnemyLinks(territory))
                {
                    if (economy.TryGetState(link.GetOther(territory.Id), out MunicipalityState enemy) &&
                        military.GetAttackStrength(enemy, link.IsSea, territory.OwnerId) >
                        military.GetDefenseStrength(territory, enemy.OwnerId) * 0.8f)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void CarryOutPolicies(MunicipalityState capital, float reserve)
        {
            CarryOutLocalPolicy(capital, reserve);
            foreach (PolicyCategory category in new[] { PolicyCategory.Domestic, PolicyCategory.Economic })
            {
                if (random.NextDouble() < 0.4)
                {
                    continue;
                }

                // Prefer the policy that raises the capital's weakest rating.
                PolicyDefinition best = null;
                float bestScore = float.MaxValue;
                foreach (PolicyDefinition policy in PolicyCatalog.GetByCategory(category))
                {
                    if (capital.Treasury - economy.GetPolicyCost(capital, policy) < reserve)
                    {
                        continue;
                    }

                    float score = capital.GetRating(policy.Effects[0].Stat) + (float)random.NextDouble() * 15.0f;
                    if (score < bestScore)
                    {
                        best = policy;
                        bestScore = score;
                    }
                }

                if (best != null)
                {
                    float cost = economy.GetPolicyCost(capital, best);
                    economy.CarryOutPolicy(capital, best, ChooseBoost(capital.Treasury, cost, reserve));
                }
            }
        }

        /// <summary>Carries out the capital's own policy (ご当地政策) when it has one that is not running.</summary>
        private void CarryOutLocalPolicy(MunicipalityState capital, float reserve)
        {
            PolicyDefinition policy = capital.Specialty?.Policy;
            if (policy == null || capital.LocalPolicyTurnsLeft > 0)
            {
                return;
            }

            float cost = economy.GetPolicyCost(capital, policy);
            if (capital.Treasury - cost >= reserve)
            {
                economy.CarryOutPolicy(capital, policy, ChooseBoost(capital.Treasury, cost, reserve));
            }
        }

        private void Recruit(Faction faction, List<MunicipalityState> frontier, float reserve)
        {
            // The weakest border territories first.
            frontier.Sort((a, b) => TroopShare(a).CompareTo(TroopShare(b)));
            foreach (MunicipalityState territory in frontier)
            {
                if (TroopShare(territory) >= 0.85f)
                {
                    continue;
                }

                int amount = MilitaryBalance.RecruitAmount(territory);
                if (amount <= 0 ||
                    military.GetTreasury(faction.Id) - military.GetRecruitCost(territory) < reserve)
                {
                    continue;
                }

                int boost = ChooseBoost(military.GetTreasury(faction.Id), military.GetRecruitCost(territory), reserve);
                military.TryRecruit(territory, boost, out _, out _, out _);
            }
        }

        /// <summary>Spends money left over after troops and policies on training the front line.</summary>
        private void Train(Faction faction, List<MunicipalityState> frontier, float reserve)
        {
            foreach (MunicipalityState territory in frontier)
            {
                float cost = MilitaryBalance.TrainingCost(territory);
                if (military.GetTreasury(faction.Id) - cost * 2.0f >= reserve)
                {
                    int boost = ChooseBoost(military.GetTreasury(faction.Id), cost, reserve);
                    military.TryTrain(territory, boost, out _, out _, out _);
                }
            }
        }

        /// <summary>The most extra money for an action that still leaves a comfortable reserve.</summary>
        private static int ChooseBoost(float treasury, float cost, float reserve)
        {
            int boost = RouletteBalance.MaxBoost;
            while (boost > 0 && treasury - RouletteBalance.BoostedCost(cost, boost) <
                   reserve * RouletteBalance.AiBoostReserveFactor)
            {
                boost--;
            }

            return boost;
        }

        /// <summary>
        /// Plots against one of the neighbours that are not an easy target yet, more often one that is close
        /// to it. Returns true when that was the player.
        /// </summary>
        private bool Plot(Faction faction, List<MunicipalityState> frontier, float reserve, bool mayTargetPlayer)
        {
            if (random.NextDouble() >= IntrigueBalance.AiChance)
            {
                return false;
            }

            string targetId = null;
            float targetRatio = 0.0f;
            float bestScore = 0.0f;
            foreach (MunicipalityState source in frontier)
            {
                foreach (AdjacencyLink link in military.GetEnemyLinks(source))
                {
                    if (!economy.TryGetState(link.GetOther(source.Id), out MunicipalityState target) ||
                        (!mayTargetPlayer && target.OwnerId == military.PlayerFaction.Id) ||
                        military.Diplomacy.GetInvasionBlocker(faction.Id, target.OwnerId) != null)
                    {
                        continue;
                    }

                    float ratio = GetAdvantage(source, target, link.IsSea);
                    if (ratio >= MilitaryBalance.AiAttackMargin)
                    {
                        // There is a neighbour to invade without any tricks.
                        return false;
                    }

                    float score = ratio * (float)random.NextDouble();
                    if (score > bestScore && military.Intrigue.GetTargetBlocker(faction.Id, target.OwnerId) == null)
                    {
                        targetId = target.OwnerId;
                        targetRatio = ratio;
                        bestScore = score;
                    }
                }
            }

            if (targetId == null || !IsWorthTheEffort(faction.Id, targetId))
            {
                return false;
            }

            IntrigueKind kind = ChooseIntrigue(faction.Id, targetId, targetRatio);
            float cost = military.Intrigue.GetCost(faction.Id, kind);
            float treasury = military.GetTreasury(faction.Id);
            if (treasury - cost < reserve || military.Intrigue.GetBlocker(faction.Id, targetId, kind) != null)
            {
                return false;
            }

            military.Intrigue.CarryOut(faction.Id, targetId, kind, ChooseBoost(treasury, cost, reserve));
            return targetId == military.PlayerFaction.Id;
        }

        /// <summary>
        /// Disrupts a target that this would make easy to invade; otherwise takes away an ally that fights for it, or
        /// else its troops.
        /// </summary>
        private IntrigueKind ChooseIntrigue(string factionId, string targetId, float ratio)
        {
            military.TryGetFaction(targetId, out Faction target);
            if (!military.IsDisrupted(target) &&
                ratio >= MilitaryBalance.AiAttackMargin * (1.0f - IntrigueBalance.DisruptDefenseLoss))
            {
                return IntrigueKind.Disrupt;
            }

            return military.Diplomacy.GetSupportingAllies(targetId, factionId)
                .Contains(military.Intrigue.FindAllyToEstrange(targetId))
                ? IntrigueKind.Estrange
                : IntrigueKind.Defection;
        }

        /// <summary>
        /// A faction's own strength against a target's defence. Counting on allies would let the strong
        /// swallow the weak much faster.
        /// </summary>
        private float GetAdvantage(MunicipalityState source, MunicipalityState target, bool bySea)
        {
            return military.GetSortieStrength(source, bySea) / military.GetDefenseStrength(target, source.OwnerId);
        }

        /// <summary>
        /// Sets out for the target with the most to win among those where the advantage is clear, and
        /// turns back if the event or a coalition spoils it.
        /// </summary>
        private void Invade(List<MunicipalityState> frontier, bool mayAttackPlayer)
        {
            MunicipalityState bestSource = null;
            MunicipalityState bestTarget = null;
            float bestScore = 0.0f;
            foreach (MunicipalityState source in frontier)
            {
                if (military.HasMovedThisTurn(source.Id))
                {
                    continue;
                }

                foreach (AdjacencyLink link in military.GetEnemyLinks(source))
                {
                    if (!economy.TryGetState(link.GetOther(source.Id), out MunicipalityState target) ||
                        (!mayAttackPlayer && target.OwnerId == military.PlayerFaction.Id) ||
                        military.Diplomacy.GetInvasionBlocker(source.OwnerId, target.OwnerId) != null)
                    {
                        continue;
                    }

                    float ratio = GetAdvantage(source, target, link.IsSea);
                    float score = Math.Min(ratio, MilitaryBalance.AiSafeAdvantage) * GetPrize(target.OwnerId);
                    if (ratio >= MilitaryBalance.AiAttackMargin && score > bestScore)
                    {
                        bestSource = source;
                        bestTarget = target;
                        bestScore = score;
                    }
                }
            }

            if (bestSource == null || !IsWorthTheEffort(bestSource.OwnerId, bestTarget.OwnerId) ||
                !military.TryPrepareInvasion(bestSource, bestTarget, out InvasionPlan plan, out _))
            {
                return;
            }

            if (military.EstimateWinChance(plan) < MilitaryBalance.AiRetreatChance)
            {
                military.Retreat(plan);
            }
            else
            {
                military.TryInvade(plan, 0, out _, out _);
            }
        }

        /// <summary>A large faction seldom bothers with one far smaller than itself.</summary>
        private bool IsWorthTheEffort(string attackerId, string targetId)
        {
            float share = (float)GetPrize(targetId) / Math.Max(1, GetPrize(attackerId));
            return random.NextDouble() < Math.Max(MilitaryBalance.AiMinorTargetChance,
                share / MilitaryBalance.AiWorthwhileShare);
        }

        /// <summary>
        /// How much there is to win from a faction: all its territories, by the troops they can keep. A tiny
        /// neighbour is therefore only attacked when there is nothing better.
        /// </summary>
        private int GetPrize(string factionId)
        {
            int cap = 0;
            foreach (MunicipalityState territory in military.GetTerritories(factionId))
            {
                cap += MilitaryBalance.TroopCap(territory);
            }

            return cap;
        }

        private static float TroopShare(MunicipalityState territory)
        {
            return (float)territory.Troops / MilitaryBalance.TroopCap(territory);
        }

        private void Shuffle(List<Faction> list)
        {
            for (int index = list.Count - 1; index > 0; index--)
            {
                int other = random.Next(index + 1);
                (list[index], list[other]) = (list[other], list[index]);
            }
        }
    }
}
