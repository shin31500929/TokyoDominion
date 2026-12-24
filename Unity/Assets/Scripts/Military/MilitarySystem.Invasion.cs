using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;

namespace TokyoDominion.Military
{
    /// <summary>
    /// Invasions. A battle is between whole factions: the territory that attacks or is attacked fights
    /// with most of its troops, and the faction's other territories send a part of theirs. The winner
    /// of an invasion takes everything the loser had; a failed one can bring a counterattack.
    /// It goes in two steps, <see cref="TryPrepareInvasion"/> and then <see cref="TryInvade"/> or
    /// <see cref="Retreat"/>, because the attacker may turn back after seeing what awaits it.
    /// </summary>
    public sealed partial class MilitarySystem
    {
        /// <summary>Troops of one territory that take part in a battle.</summary>
        private readonly struct Contingent
        {
            public Contingent(MunicipalityState territory, int troops)
            {
                Territory = territory;
                Troops = troops;
            }

            public MunicipalityState Territory { get; }
            public int Troops { get; }
        }

        /// <summary>
        /// The player's invasion that has set out but not been fought. It is saved, so that
        /// loading does not give another spin of the event roulette. Null for none.
        /// </summary>
        public InvasionPlan PendingInvasion { get; private set; }

        // ----- Strength -----

        /// <summary>
        /// Strength of an attack from a territory with the help of the faction's others, after the
        /// loss that the type of municipality takes for a sortie and with any extra supplies.
        /// </summary>
        public float GetSortieStrength(MunicipalityState source, bool bySea, int boost = 0)
        {
            float total = 0.0f;
            foreach (Contingent contingent in GetAttackers(source))
            {
                total += MilitaryBalance.AttackStrength(contingent.Troops, contingent.Territory, bySea);
            }

            return total * (1.0f + GetAbility(source.OwnerId, LocalAbilityKind.Strength) +
                            GetAbility(source.OwnerId, LocalAbilityKind.Attack)) *
                   (1.0f - RouletteBalance.SortieMilitaryRate(source.Data.Type)) *
                   (1.0f + RouletteBalance.InvasionBoostStrength * RouletteBalance.ClampBoost(boost));
        }

        /// <summary>Attack on a certain faction, with the help of the attacker's allies.</summary>
        public float GetAttackStrength(MunicipalityState source, bool bySea, string defenderId, int boost = 0)
        {
            return GetSortieStrength(source, bySea, boost) + GetAttackSupport(source.OwnerId, defenderId, bySea);
        }

        /// <summary>Strength that the attacker's allies add. Landing from the sea is as hard for them.</summary>
        public float GetAttackSupport(string attackerId, string defenderId, bool bySea)
        {
            return Diplomacy.GetAllySupport(attackerId, defenderId) * (bySea ? MilitaryBalance.SeaAttackFactor : 1.0f);
        }

        /// <summary>Troops that would take part in an attack from a territory.</summary>
        public int GetAttackingTroops(MunicipalityState source)
        {
            return CountTroops(GetAttackers(source));
        }

        /// <summary>
        /// Troops that would defend a territory against a certain attacker: its own and the help from
        /// the faction's others.
        /// </summary>
        public int GetDefendingTroops(MunicipalityState target, string attackerId)
        {
            return CountTroops(GetDefenders(target, attackerId));
        }

        /// <summary>True when the player started as a town or village, which has 地の利 and 奇襲.</summary>
        public bool PlayerIsTownOrVillage => GetCapital(PlayerFaction.Id)?.Data.IsTownOrVillage == true;

        /// <summary>True when 地の利 strengthens the defence of a territory.</summary>
        public bool HasHomeGround(MunicipalityState territory)
        {
            return territory != null && territory.OwnerId == PlayerFaction.Id && territory.Data.IsTownOrVillage &&
                   PlayerIsTownOrVillage;
        }

        /// <summary>True when an attack is a 奇襲, which keeps the defender's other territories from helping.</summary>
        public bool IsSurpriseAttack(string attackerId, string defenderId)
        {
            return attackerId == PlayerFaction.Id && PlayerIsTownOrVillage && CountTerritories(defenderId) > 1 &&
                   GetStrength(defenderId) >= GetStrength(attackerId) * MilitaryBalance.SurpriseStrengthRatio;
        }

        /// <summary>Defence against a certain attacker, without the defender's allies.</summary>
        private float GetOwnDefense(MunicipalityState target, string attackerId)
        {
            Faction owner = GetOwner(target);
            float total = MilitaryBalance.DefenseStrength(target, IsCapital(target)) *
                          (HasHomeGround(target) ? MilitaryBalance.HomeGroundFactor : 1.0f);
            foreach (Contingent contingent in GetDefenders(target, attackerId))
            {
                if (contingent.Territory != target)
                {
                    total += MilitaryBalance.AttackStrength(contingent.Troops, contingent.Territory, false);
                }
            }

            return total * (1.0f + GetAbility(target.OwnerId, LocalAbilityKind.Strength) +
                            GetAbility(target.OwnerId, LocalAbilityKind.Defense)) *
                   (IsGuarded(owner) ? owner.GuardFactor : 1.0f);
        }

        /// <summary>Defence against a certain attacker, with the help of the defender's allies.</summary>
        public float GetDefenseStrength(MunicipalityState target, string attackerId)
        {
            return GetOwnDefense(target, attackerId) + Diplomacy.GetAllySupport(target.OwnerId, attackerId);
        }

        /// <summary>
        /// Chance (0-1) that an attack from source on target now would win, before the event and a
        /// coalition are known.
        /// </summary>
        public float EstimateWinChance(MunicipalityState source, MunicipalityState target, int boost = 0)
        {
            return EstimateWinChance(source, target, boost, 0.0f, 0.0f);
        }

        /// <summary>
        /// Chance (0-1) that an invasion that has set out wins: the winning share of the roulette that
        /// decides the battle.
        /// </summary>
        public float EstimateWinChance(InvasionPlan plan, int boost = 0)
        {
            return plan != null && economy.TryGetState(plan.SourceId, out MunicipalityState source) &&
                   economy.TryGetState(plan.TargetId, out MunicipalityState target)
                ? EstimateWinChance(source, target, boost, GetEventChange(plan),
                    GetCoalitionSupport(plan.CoalitionFactionId))
                : 0.0f;
        }

        /// <summary>
        /// Change of the attack's strength from the event on the way, which the attacker's local ability may
        /// soften, e.g. -0.05 for −5%.
        /// </summary>
        public float GetEventChange(InvasionPlan plan)
        {
            float change = plan.Event.StrengthChange;
            return change < 0.0f && economy.TryGetState(plan.SourceId, out MunicipalityState source)
                ? change * (1.0f - GetAbility(source.OwnerId, LocalAbilityKind.BadEvents))
                : change;
        }

        private float EstimateWinChance(MunicipalityState source, MunicipalityState target, int boost,
            float eventChange, float coalitionSupport)
        {
            if (source == null || target == null || adjacency == null ||
                !adjacency.TryGetLink(source.Id, target.Id, out AdjacencyLink link))
            {
                return 0.0f;
            }

            float chance = Math.Min(RouletteBalance.MaxBattleChance, MilitaryBalance.WinChance(
                GetAttackStrength(source, link.IsSea, target.OwnerId, boost) * (1.0f + eventChange),
                GetDefenseStrength(target, source.OwnerId) + coalitionSupport));
            if (chance <= 0.0f)
            {
                // No ability turns a hopeless attack into a gamble.
                return 0.0f;
            }

            chance = Math.Max(0.0f, Math.Min(RouletteBalance.MaxBattleChance,
                chance + GetAbility(source.OwnerId, LocalAbilityKind.WinChance) -
                GetAbility(target.OwnerId, LocalAbilityKind.WinChance)));
            // What the screen rounds to 100% must not be lost.
            return chance >= 0.995f ? 1.0f : chance;
        }

        /// <summary>
        /// The territory's movable troops, and half of those in the others that have not moved this turn.
        /// If the territory itself cannot set out before the next turn, neither do the others count as moved.
        /// </summary>
        private List<Contingent> GetAttackers(MunicipalityState source)
        {
            bool isNextTurn = movedThisTurn.Contains(source.Id);
            var result = new List<Contingent> { new Contingent(source, MilitaryBalance.AttackForce(source)) };
            foreach (MunicipalityState territory in economy.AllStates)
            {
                if (territory.OwnerId == source.OwnerId && territory != source &&
                    (isNextTurn || !movedThisTurn.Contains(territory.Id)))
                {
                    result.Add(new Contingent(territory, MilitaryBalance.SupportForce(territory)));
                }
            }

            return result;
        }

        private List<Contingent> GetDefenders(MunicipalityState target, string attackerId)
        {
            var result = new List<Contingent> { new Contingent(target, target.Troops) };
            if (IsSurpriseAttack(attackerId, target.OwnerId))
            {
                return result;
            }

            foreach (MunicipalityState territory in economy.AllStates)
            {
                if (territory.OwnerId == target.OwnerId && territory != target)
                {
                    result.Add(new Contingent(territory, MilitaryBalance.SupportForce(territory)));
                }
            }

            return result;
        }

        private static int CountTroops(List<Contingent> contingents)
        {
            int total = 0;
            foreach (Contingent contingent in contingents)
            {
                total += contingent.Troops;
            }

            return total;
        }

        /// <summary>Takes the same share of losses from every contingent. Returns how many fell.</summary>
        private static int TakeLosses(List<Contingent> contingents, float rate)
        {
            int total = 0;
            foreach (Contingent contingent in contingents)
            {
                int losses = Math.Min(contingent.Troops, (int)Math.Round(contingent.Troops * rate));
                contingent.Territory.Troops -= losses;
                total += losses;
            }

            return total;
        }

        // ----- Coalition -----

        /// <summary>Chance (0-1) that a neighbour of the defender joins it against this attacker.</summary>
        public float GetCoalitionChance(string attackerId, string defenderId)
        {
            if (FindCoalitionPartner(attackerId, defenderId) == null)
            {
                return 0.0f;
            }

            float chance = MilitaryBalance.CoalitionBaseChance +
                           MilitaryBalance.CoalitionChancePerTerritory * (CountTerritories(attackerId) - 1);
            if (GetStrength(attackerId) >= GetStrength(defenderId) * MilitaryBalance.CoalitionUnderdogRatio)
            {
                chance += MilitaryBalance.CoalitionUnderdogChance;
            }

            return Math.Min(MilitaryBalance.CoalitionMaxChance, chance);
        }

        /// <summary>
        /// The strongest neighbour of the defender that is weaker than the attacker and so has to fear
        /// it. Those with a pact with the attacker stay out, the defender's allies help by the
        /// rules of the alliance, and the player is never drawn into a war without being asked.
        /// </summary>
        private Faction FindCoalitionPartner(string attackerId, string defenderId)
        {
            float limit = GetStrength(attackerId);
            Faction best = null;
            float bestStrength = 0.0f;
            foreach (Faction neighbor in Diplomacy.GetBorderingFactions(defenderId))
            {
                float strength = GetStrength(neighbor.Id);
                if (neighbor.Id != attackerId && !neighbor.IsPlayer && strength < limit && strength > bestStrength &&
                    !Diplomacy.HasPact(neighbor.Id, attackerId) &&
                    Diplomacy.GetPact(neighbor.Id, defenderId) != PactKind.Alliance)
                {
                    best = neighbor;
                    bestStrength = strength;
                }
            }

            return best;
        }

        /// <summary>Strength that a coalition partner adds to the defence. It has no losses, like an ally.</summary>
        public float GetCoalitionSupport(string factionId)
        {
            return factionId == null ? 0.0f : GetStrength(factionId) * MilitaryBalance.CoalitionSupportShare;
        }

        // ----- Setting out -----

        public string GetInvasionBlocker(MunicipalityState source, MunicipalityState target, int boost = 0)
        {
            if (source == null || target == null)
            {
                return "自治体が見つかりません";
            }

            if (source.OwnerId == target.OwnerId)
            {
                return "自勢力の領土です";
            }

            if (adjacency == null || !adjacency.AreAdjacent(source.Id, target.Id))
            {
                return "隣接していません";
            }

            string pactBlocker = Diplomacy.GetInvasionBlocker(source.OwnerId, target.OwnerId);
            if (pactBlocker != null)
            {
                return pactBlocker;
            }

            if (movedThisTurn.Contains(source.Id))
            {
                return "このターンは出撃済み";
            }

            if (boost > 0 && GetTreasury(source.OwnerId) + 0.0001f <
                RouletteBalance.InvasionBoostCost(source.Revenue, boost))
            {
                return "資金が足りません";
            }

            return MilitaryBalance.AttackForce(source) <= 0 ? "兵力が足りません" : null;
        }

        /// <summary>
        /// Sets out for an invasion: spins the event roulette and decides whether a neighbour joins the
        /// defender. It then has to be fought with <see cref="TryInvade"/> or given up with
        /// <see cref="Retreat"/>.
        /// </summary>
        public bool TryPrepareInvasion(MunicipalityState source, MunicipalityState target, out InvasionPlan plan,
            out string error)
        {
            error = GetInvasionBlocker(source, target);
            if (error != null)
            {
                plan = null;
                return false;
            }

            bool isPlayer = source.OwnerId == PlayerFaction.Id;
            if (isPlayer && PendingInvasion != null && PendingInvasion.SourceId == source.Id &&
                PendingInvasion.TargetId == target.Id)
            {
                if (Diplomacy.HasPact(PendingInvasion.CoalitionFactionId, source.OwnerId))
                {
                    // The player came to terms with the coalition partner since, so it stays out.
                    PendingInvasion = new InvasionPlan(source.Id, target.Id, PendingInvasion.EventSlot, null);
                }

                plan = PendingInvasion;
                return true;
            }

            // An event that is already known stays, even if the player picks another target after loading.
            int slot = isPlayer && PendingInvasion != null
                ? PendingInvasion.EventSlot
                : random.Next(BattleEventCatalog.Wheel.Count);
            string coalitionId = random.NextDouble() < GetCoalitionChance(source.OwnerId, target.OwnerId)
                ? FindCoalitionPartner(source.OwnerId, target.OwnerId).Id
                : null;
            plan = new InvasionPlan(source.Id, target.Id, slot, coalitionId);
            if (isPlayer)
            {
                PendingInvasion = plan;
            }

            return true;
        }

        /// <summary>
        /// Turns back before the battle. It costs a few of the troops that had set out, but no money, and
        /// they cannot set out again this turn. Returns how many were lost.
        /// </summary>
        public int Retreat(InvasionPlan plan)
        {
            if (!economy.TryGetState(plan.SourceId, out MunicipalityState source) ||
                movedThisTurn.Contains(source.Id))
            {
                return 0;
            }

            List<Contingent> attackers = GetAttackers(source);
            MarkMoved(attackers);
            Faction attacker = GetOwner(source);
            ClearPending(attacker);
            int losses = TakeLosses(attackers, MilitaryBalance.RetreatLossRate);
            if (economy.TryGetState(plan.TargetId, out MunicipalityState target) &&
                (attacker.IsPlayer || target.OwnerId == PlayerFaction.Id))
            {
                AddNews($"{attacker.DisplayName}は{target.Name}を前に撤退");
            }

            return losses;
        }

        private void MarkMoved(List<Contingent> contingents)
        {
            foreach (Contingent contingent in contingents)
            {
                movedThisTurn.Add(contingent.Territory.Id);
            }
        }

        private void ClearPending(Faction attacker)
        {
            if (attacker.IsPlayer)
            {
                PendingInvasion = null;
            }
        }

        /// <summary>Puts back an invasion that had set out when the game was saved.</summary>
        internal void RestorePendingInvasion(string sourceId, string targetId, int eventSlot, string coalitionFactionId)
        {
            bool isValid = IsPlayerTerritory(sourceId) && economy.TryGetState(targetId, out _) && eventSlot >= 0 &&
                           eventSlot < BattleEventCatalog.Wheel.Count;
            PendingInvasion = isValid
                ? new InvasionPlan(sourceId, targetId, eventSlot,
                    TryGetFaction(coalitionFactionId, out Faction partner) && partner.IsAlive ? partner.Id : null)
                : null;
        }

        // ----- The battle -----

        /// <summary>Fights an invasion that has set out, with extra money for supplies.</summary>
        public bool TryInvade(InvasionPlan plan, int boost, out BattleResult result, out string error)
        {
            economy.TryGetState(plan.SourceId, out MunicipalityState source);
            economy.TryGetState(plan.TargetId, out MunicipalityState target);
            error = GetInvasionBlocker(source, target, boost);
            if (error != null)
            {
                result = null;
                return false;
            }

            result = ResolveBattle(plan, source, target, boost);
            return true;
        }

        private BattleResult ResolveBattle(InvasionPlan plan, MunicipalityState source, MunicipalityState target,
            int boost)
        {
            adjacency.TryGetLink(source.Id, target.Id, out AdjacencyLink link);
            Faction attacker = GetOwner(source);
            Faction defender = GetOwner(target);
            List<Contingent> attackers = GetAttackers(source);
            List<Contingent> defenders = GetDefenders(target, attacker.Id);

            float coalitionSupport = GetCoalitionSupport(plan.CoalitionFactionId);
            float eventChange = GetEventChange(plan);
            float eventFactor = 1.0f + eventChange;
            float ownAttack = GetSortieStrength(source, link.IsSea, boost) * eventFactor;
            float attackSupport = GetAttackSupport(attacker.Id, defender.Id, link.IsSea) * eventFactor;
            float attackStrength = ownAttack + attackSupport;
            float ownDefense = GetOwnDefense(target, attacker.Id);
            float defenseStrength = GetDefenseStrength(target, attacker.Id) + coalitionSupport;
            float advantage = attackStrength / Math.Max(0.0001f, defenseStrength);
            RouletteRoll roll = RouletteRoll.Spin(random, EstimateWinChance(plan, boost));
            float ratio = DrawBattleRatio(advantage, roll.Success);

            // Setting out takes its toll on the attacker's finances, win or lose, and ends its truce.
            float sortieCost = GetSortieCost(source, boost);
            Pay(attacker.Id, sortieCost);
            attacker.TruceUntilTurn = 0;
            MarkMoved(attackers);
            ClearPending(attacker);

            var result = new BattleResult
            {
                AttackerFactionId = attacker.Id,
                DefenderFactionId = defender.Id,
                SourceId = source.Id,
                TargetId = target.Id,
                BySea = link.IsSea,
                AttackingTroops = CountTroops(attackers),
                DefendingTroops = CountTroops(defenders),
                AttackerWon = roll.Success,
                AttackStrength = attackStrength,
                DefenseStrength = defenseStrength,
                AttackSupport = attackSupport,
                AttackAllyIds = GetAllyIds(attacker.Id, defender.Id),
                DefenseAllyIds = GetAllyIds(defender.Id, attacker.Id),
                AllySupport = defenseStrength - ownDefense - coalitionSupport,
                IsSurprise = IsSurpriseAttack(attacker.Id, defender.Id),
                OnHomeGround = HasHomeGround(target),
                Event = plan.Event,
                EventChange = eventChange,
                CoalitionFactionId = plan.CoalitionFactionId,
                CoalitionSupport = coalitionSupport,
                Roll = roll,
                SortieCost = sortieCost,
            };

            if (result.AttackerWon)
            {
                result.AttackerLosses = TakeLosses(attackers, MilitaryBalance.WinnerLossRate / ratio);
                result.DefenderLosses = target.Troops;
                target.Troops = 0;
                Absorb(source, target, attacker, defender, result);
            }
            else
            {
                result.AttackerLosses = TakeLosses(attackers,
                    MilitaryBalance.BeatenAttackerLossRate * GetDefeatFactor(attacker.Id));
                result.DefenderLosses = TakeLosses(defenders, MilitaryBalance.WinnerLossRate * ratio);
            }

            // Allies and coalitions only lend their strength, so the losses come out of each side's own part.
            result.AttackStrengthLeft = attackStrength -
                                        ownAttack * result.AttackerLosses / Math.Max(1, result.AttackingTroops);
            result.DefenseStrengthLeft = result.AttackerWon
                ? 0.0f
                : defenseStrength - ownDefense * result.DefenderLosses / Math.Max(1, result.DefendingTroops);
            if (!result.AttackerWon)
            {
                CounterAttack(source, target, attacker, defender, link.IsSea, result);
                result.Collapse = CollapseIfTooWeak(attacker);
            }

            result.AttackerTotalStrength = GetStrength(attacker.Id);
            result.DefenderTotalStrength = GetStrength(defender.Id);
            result.Summary = Describe(result, source, target, attacker, defender);
            AddNews(result.Summary);
            if (result.Collapse != null)
            {
                AddNews(DescribeCollapse(result.Collapse));
            }

            turnEndBattles.Add(result);
            return result;
        }

        /// <summary>What the faction's local ability leaves of its losses from a failed invasion.</summary>
        private float GetDefeatFactor(string attackerId)
        {
            return 1.0f - GetAbility(attackerId, LocalAbilityKind.DefeatLosses);
        }

        private List<string> GetAllyIds(string factionId, string enemyId)
        {
            return Diplomacy.GetSupportingAllies(factionId, enemyId).ConvertAll(ally => ally.Id);
        }

        /// <summary>The winner takes every territory of the beaten faction, which is gone.</summary>
        private void Absorb(MunicipalityState source, MunicipalityState target, Faction attacker, Faction defender,
            BattleResult result)
        {
            // The money that is not taken goes with the government.
            MunicipalityState attackerCapital = GetCapital(attacker.Id);
            MunicipalityState defenderCapital = GetCapital(defender.Id);
            result.Plunder = (float)Math.Round(defenderCapital.Treasury * MilitaryBalance.PlunderRate, 1);
            attackerCapital.Treasury = (float)Math.Round(attackerCapital.Treasury + result.Plunder, 1);
            defenderCapital.Treasury = 0.0f;

            var absorbed = new List<string>();
            foreach (MunicipalityState territory in GetTerritories(defender.Id))
            {
                territory.OwnerId = attacker.Id;
                territory.Stability = MunicipalityState.Clamp(territory.Stability -
                                                              MilitaryBalance.ConquestStabilityLoss);
                // Newly won troops do not fight on in the same turn.
                movedThisTurn.Add(territory.Id);
                if (territory != target)
                {
                    territory.Troops = (int)Math.Round(territory.Troops * MilitaryBalance.SurrenderShare);
                    absorbed.Add(territory.Id);
                }
            }

            result.AbsorbedIds = absorbed;
            target.Economy = MunicipalityState.Clamp(target.Economy - MilitaryBalance.ConquestEconomyLoss);
            // Those who marched from the source stay in the target; the helpers go home.
            int occupying = MilitaryBalance.AttackForce(source);
            source.Troops -= occupying;
            target.Troops = occupying;

            defender.CapitalId = null;
            Diplomacy.RemoveFaction(defender.Id);
        }

        /// <summary>
        /// The defender strikes back at the territory that the failed attack came from. If the roulette
        /// allows, all the attacker's territories lose troops, and that one is taken unless it is the capital.
        /// </summary>
        private void CounterAttack(MunicipalityState source, MunicipalityState target, Faction attacker,
            Faction defender, bool bySea, BattleResult result)
        {
            float chance = MilitaryBalance.WinChance(GetAttackStrength(target, bySea, attacker.Id),
                GetDefenseStrength(source, defender.Id));
            RouletteRoll roll = RouletteRoll.Spin(random, Math.Max(MilitaryBalance.CounterMinChance,
                Math.Min(MilitaryBalance.CounterMaxChance, chance)));
            result.CounterRoll = roll;
            if (!roll.Success)
            {
                return;
            }

            var army = new List<Contingent>();
            foreach (MunicipalityState territory in GetTerritories(attacker.Id))
            {
                army.Add(new Contingent(territory, territory.Troops));
            }

            result.CounterLosses = TakeLosses(army, MilitaryBalance.CounterLossRate * GetDefeatFactor(attacker.Id));
            if (attacker.CapitalId == source.Id)
            {
                return;
            }

            result.CounterTookSource = true;
            GetCapital(attacker.Id).Troops += source.Troops;
            source.OwnerId = defender.Id;
            source.Troops = (int)Math.Round(target.Troops * MilitaryBalance.CounterOccupyShare);
            target.Troops -= source.Troops;
            source.Stability = MunicipalityState.Clamp(source.Stability - MilitaryBalance.ConquestStabilityLoss);
            source.Economy = MunicipalityState.Clamp(source.Economy - MilitaryBalance.ConquestEconomyLoss);
        }

        private string Describe(BattleResult result, MunicipalityState source, MunicipalityState target,
            Faction attacker, Faction defender)
        {
            string route = result.BySea ? "海路で" : string.Empty;
            if (!result.AttackerWon)
            {
                string text = $"{attacker.DisplayName}の{route}{target.Name}侵攻を" +
                              (TryGetFaction(result.CoalitionFactionId, out Faction partner)
                                  ? $"{defender.DisplayName}と{partner.DisplayName}の連合軍が撃退"
                                  : $"{defender.DisplayName}が撃退");
                return !result.CounterRoll.Value.Success ? text
                    : result.CounterTookSource ? $"{text}し、反撃で{source.Name}を奪取"
                    : $"{text}し、反撃にも成功";
            }

            return result.AbsorbedIds.Count > 0
                ? $"{attacker.DisplayName}が{target.Name}で勝ち、{defender.DisplayName}の{result.AbsorbedIds.Count + 1}自治体をすべて吸収"
                : $"{attacker.DisplayName}が{source.Name}から{route}{target.Name}を占領。{defender.DisplayName}は滅亡";
        }

        /// <summary>
        /// How one-sided a battle was, which sets the losses: both sides' luck is drawn until it
        /// agrees with what the roulette decided. Above 1 the attacker was stronger.
        /// </summary>
        private float DrawBattleRatio(float advantage, bool attackerWon)
        {
            const int tries = 30;
            for (int attempt = 0; attempt < tries; attempt++)
            {
                float ratio = advantage * Luck() / Luck();
                if (ratio > 1.0f == attackerWon)
                {
                    return ratio;
                }
            }

            // The roulette chose the all but impossible, so call it a close battle.
            return attackerWon ? 1.01f : 0.99f;
        }

        private float Luck()
        {
            return 1.0f - MilitaryBalance.LuckSpread + 2.0f * MilitaryBalance.LuckSpread * (float)random.NextDouble();
        }
    }
}
