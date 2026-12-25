using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Military;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;

namespace TokyoDominion.Diplomacy
{
    /// <summary>
    /// Pacts between factions: proposing, accepting and breaking alliances (同盟) and non-aggression
    /// pacts (不可侵条約), and the trust (信用) that a faction loses by breaking its word.
    /// The other factions' own initiative is in <see cref="DiplomacyAI"/>.
    /// </summary>
    public sealed class DiplomacySystem
    {
        /// <summary>The <see cref="Relation.TalksResumeTurn"/> of two factions that will never talk again.</summary>
        private const int NoMoreTalks = int.MaxValue;

        private readonly MilitarySystem military;
        private readonly EconomySystem economy;
        private readonly Dictionary<string, Relation> relations = new Dictionary<string, Relation>(StringComparer.Ordinal);
        private readonly List<PactOffer> offers = new List<PactOffer>();
        private Random random;
        private DiplomacyAI ai;

        internal DiplomacySystem(MilitarySystem military, EconomySystem economy)
        {
            this.military = military;
            this.economy = economy;
        }

        /// <summary>The turn being played, which decides when pacts end and talks resume.</summary>
        public int CurrentTurn { get; private set; } = 1;

        /// <summary>Proposals from other factions that the player can answer this turn.</summary>
        public IReadOnlyList<PactOffer> Offers => offers;

        /// <summary>Proposals the player has made this turn.</summary>
        public int ProposalsUsed { get; private set; }
        public int ProposalsLeft => Math.Max(0, DiplomacyBalance.PlayerProposalsPerTurn - ProposalsUsed);

        private Faction Player => military.PlayerFaction;

        public static string GetPactLabel(PactKind pact)
        {
            switch (pact)
            {
                case PactKind.Alliance: return "同盟";
                case PactKind.NonAggression: return "不可侵条約";
                default: return "なし";
            }
        }

        // ----- Looking up relations -----

        public Relation GetRelation(string factionId, string otherId)
        {
            return factionId != null && otherId != null &&
                   relations.TryGetValue(Key(factionId, otherId), out Relation relation)
                ? relation
                : null;
        }

        public PactKind GetPact(string factionId, string otherId)
        {
            return GetRelation(factionId, otherId)?.Pact ?? PactKind.None;
        }

        public bool HasPact(string factionId, string otherId)
        {
            return GetPact(factionId, otherId) != PactKind.None;
        }

        /// <summary>Turns a non-aggression pact still holds, counting this one. 0 for anything else.</summary>
        public int GetTurnsLeft(string factionId, string otherId)
        {
            Relation relation = GetRelation(factionId, otherId);
            return relation != null && relation.Pact == PactKind.NonAggression
                ? Math.Max(0, relation.ExpiresTurn - CurrentTurn)
                : 0;
        }

        /// <summary>A faction's partners in the fixed faction order, so results do not depend on history.</summary>
        public List<Faction> GetPartners(string factionId, PactKind pact)
        {
            var result = new List<Faction>();
            foreach (Faction other in military.Factions)
            {
                if (other.Id != factionId && other.IsAlive && GetPact(factionId, other.Id) == pact)
                {
                    result.Add(other);
                }
            }

            return result;
        }

        public PactOffer GetOffer(string fromId)
        {
            return offers.Find(offer => offer.FromId == fromId);
        }

        /// <summary>True when any territories of the two factions are next to each other.</summary>
        public bool AreBordering(string factionId, string otherId)
        {
            return GetBorderingFactions(factionId).Exists(faction => faction.Id == otherId);
        }

        public List<Faction> GetBorderingFactions(string factionId)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (military.Adjacency != null)
            {
                foreach (MunicipalityState territory in military.GetTerritories(factionId))
                {
                    foreach (AdjacencyLink link in military.Adjacency.GetLinks(territory.Id))
                    {
                        if (economy.TryGetState(link.GetOther(territory.Id), out MunicipalityState other) &&
                            other.OwnerId != factionId)
                        {
                            ids.Add(other.OwnerId);
                        }
                    }
                }
            }

            var result = new List<Faction>();
            foreach (Faction faction in military.Factions)
            {
                if (ids.Contains(faction.Id))
                {
                    result.Add(faction);
                }
            }

            return result;
        }

        // ----- Military effects -----

        /// <summary>Why a faction may not invade another because of a pact or a truce, or null when it may.</summary>
        public string GetInvasionBlocker(string attackerId, string defenderId)
        {
            if (military.TryGetFaction(defenderId, out Faction defender) && military.IsUnderTruce(defender))
            {
                return $"停戦中（あと{defender.TruceUntilTurn - CurrentTurn}か月）";
            }

            Relation relation = GetRelation(attackerId, defenderId);
            if (relation == null)
            {
                return null;
            }

            switch (relation.Pact)
            {
                case PactKind.Alliance: return "同盟中です";
                case PactKind.NonAggression: return "不可侵条約中です";
                default: return relation.BrokenTurn == CurrentTurn ? "破棄した次のターンから" : null;
            }
        }

        /// <summary>
        /// Strength that a faction's allies lend it in a battle against this enemy, whether it attacks or
        /// defends. The allies have no losses.
        /// </summary>
        public float GetAllySupport(string factionId, string enemyId)
        {
            float support = 0.0f;
            foreach (Faction ally in GetSupportingAllies(factionId, enemyId))
            {
                support += GetAllyContribution(ally.Id);
            }

            return support;
        }

        /// <summary>Strength that one ally lends.</summary>
        public float GetAllyContribution(string allyId)
        {
            return military.GetStrength(allyId) * DiplomacyBalance.AllySupportShare;
        }

        /// <summary>
        /// The allies that fight for a faction against this enemy: those that border it. One that also has
        /// a pact with the enemy stays out, so nobody ever fights on both sides.
        /// </summary>
        public List<Faction> GetSupportingAllies(string factionId, string enemyId)
        {
            List<Faction> allies = GetPartners(factionId, PactKind.Alliance);
            allies.RemoveAll(ally => ally.Id == enemyId || HasPact(ally.Id, enemyId) ||
                                     !AreBordering(ally.Id, enemyId));
            return allies;
        }

        // ----- Proposing -----

        /// <summary>Why the player cannot propose this pact to a faction now, or null when they can.</summary>
        public string GetProposalBlocker(string targetId, PactKind pact, int boost = 0)
        {
            string blocker = GetPactBlocker(Player.Id, targetId, pact);
            if (blocker != null)
            {
                return blocker;
            }

            if (ProposalsLeft <= 0)
            {
                return "このターンは提案済み";
            }

            return military.GetTreasury(Player.Id) + 0.0001f < GetProposalCost(Player.Id, boost)
                ? "資金が足りません"
                : null;
        }

        /// <summary>Cost (億円) of gifts that raise the chance of acceptance. A plain proposal is free.</summary>
        public float GetProposalCost(string proposerId, int boost)
        {
            MunicipalityState capital = military.GetCapital(proposerId);
            return capital == null ? 0.0f : RouletteBalance.ProposalBoostCost(capital.Revenue, boost);
        }

        /// <summary>Why two factions cannot make this pact, whoever proposes it. Null when they can.</summary>
        internal string GetPactBlocker(string proposerId, string targetId, PactKind pact, bool ignoreTalks = false)
        {
            if (pact == PactKind.None || !military.TryGetFaction(proposerId, out Faction proposer) ||
                !military.TryGetFaction(targetId, out Faction target) || proposerId == targetId)
            {
                return "相手が見つかりません";
            }

            if (!proposer.IsAlive || !target.IsAlive)
            {
                return "滅亡した勢力です";
            }

            Relation relation = GetRelation(proposerId, targetId);
            PactKind current = relation?.Pact ?? PactKind.None;
            if (current == PactKind.Alliance)
            {
                return "同盟中です";
            }

            if (current == PactKind.NonAggression && pact == PactKind.NonAggression &&
                GetTurnsLeft(proposerId, targetId) > DiplomacyBalance.RenewalWindowTurns)
            {
                return "条約中です";
            }

            if (!ignoreTalks && relation != null && relation.TalksResumeTurn > CurrentTurn)
            {
                return relation.TalksResumeTurn == NoMoreTalks
                    ? "決裂した相手です"
                    : $"交渉拒否（あと{relation.TalksResumeTurn - CurrentTurn}か月）";
            }

            if (current != pact)
            {
                if (IsFull(proposerId, pact))
                {
                    return "自勢力の枠が上限";
                }

                if (IsFull(targetId, pact))
                {
                    return "相手の枠が上限";
                }
            }

            return null;
        }

        /// <summary>
        /// The chance that <paramref name="targetId"/> accepts, from the proposer's diplomacy rating and
        /// trust, both sides' strength, whether they border, and enemies that threaten the target.
        /// </summary>
        public AcceptanceEstimate EstimateAcceptance(string proposerId, string targetId, PactKind pact)
        {
            var factors = new List<AcceptanceFactor>();
            float total = pact == PactKind.Alliance
                ? DiplomacyBalance.AllianceBaseChance
                : DiplomacyBalance.NonAggressionBaseChance;

            void Add(string label, float points)
            {
                if (Math.Abs(points) >= 0.5f)
                {
                    factors.Add(new AcceptanceFactor(label, points));
                    total += points;
                }
            }

            military.TryGetFaction(proposerId, out Faction proposer);
            MunicipalityState capital = military.GetCapital(proposerId);
            if (proposer == null || capital == null || military.GetCapital(targetId) == null)
            {
                return new AcceptanceEstimate(0.0f, factors);
            }

            Add("外交力", Clamp((capital.Diplomacy - DiplomacyBalance.DiplomacyMiddle) *
                             DiplomacyBalance.ProposerDiplomacyWeight, DiplomacyBalance.MaxDiplomacyBonus));

            float targetStrength = military.GetStrength(targetId);
            double ratio = military.GetStrength(proposerId) / Math.Max(1.0f, targetStrength);
            Add("力関係", Clamp((float)(Math.Log(Math.Max(0.01, ratio), 2.0) * DiplomacyBalance.StrengthWeight),
                DiplomacyBalance.MaxStrengthBonus));

            List<Faction> neighbors = GetBorderingFactions(targetId);
            Add(neighbors.Contains(proposer) ? "隣接" : "接点が少ない",
                neighbors.Contains(proposer) ? DiplomacyBalance.BorderBonus : -DiplomacyBalance.NoContactPenalty);

            // An enemy at the target's border that is stronger than the target makes friends welcome.
            bool threatened = false;
            bool common = false;
            foreach (Faction enemy in neighbors)
            {
                if (enemy == proposer || HasPact(enemy.Id, targetId) ||
                    military.GetStrength(enemy.Id) <= targetStrength)
                {
                    continue;
                }

                threatened = true;
                common |= !HasPact(enemy.Id, proposerId) && AreBordering(enemy.Id, proposerId);
            }

            Add("強敵の脅威", threatened ? DiplomacyBalance.StrongerEnemyBonus : 0.0f);
            Add("共通の敵", common ? DiplomacyBalance.CommonEnemyBonus : 0.0f);
            Add("条約の実績", HasPact(proposerId, targetId) ? DiplomacyBalance.ExistingPactBonus : 0.0f);
            Add("信用の低さ", (proposer.Trust - DiplomacyBalance.MaxTrust) * DiplomacyBalance.TrustWeight);

            float share = (float)military.CountTerritories(proposerId) / Math.Max(1, economy.AllStates.Count);
            Add("覇権への警戒", -Math.Min(DiplomacyBalance.MaxDominancePenalty,
                Math.Max(0.0f, share - DiplomacyBalance.DominanceStartShare) * DiplomacyBalance.DominanceWeight));

            float chance = Math.Max(DiplomacyBalance.MinChance, Math.Min(DiplomacyBalance.MaxChance, total));
            return new AcceptanceEstimate(chance / 100.0f, factors);
        }

        /// <summary>
        /// The chance that an ally joins the player when only allies are left, before any extra money:
        /// from both sides' strength and the player's diplomacy rating and trust.
        /// </summary>
        public AcceptanceEstimate EstimateUnion(string allyId)
        {
            var factors = new List<AcceptanceFactor>();
            MunicipalityState capital = military.GetCapital(Player.Id);
            if (capital == null || military.GetCapital(allyId) == null)
            {
                return new AcceptanceEstimate(0.0f, factors);
            }

            double ratio = military.GetStrength(Player.Id) / Math.Max(1.0f, military.GetStrength(allyId));
            factors.Add(new AcceptanceFactor("力関係", Clamp(
                (float)(Math.Log(Math.Max(0.01, ratio), 2.0) * DiplomacyBalance.UnionStrengthWeight),
                DiplomacyBalance.UnionMaxStrengthBonus)));
            factors.Add(new AcceptanceFactor("外交力", Clamp(
                (capital.Diplomacy - DiplomacyBalance.DiplomacyMiddle) * DiplomacyBalance.UnionDiplomacyWeight,
                DiplomacyBalance.UnionMaxDiplomacyBonus)));
            factors.Add(new AcceptanceFactor("信用の低さ",
                (Player.Trust - DiplomacyBalance.MaxTrust) * DiplomacyBalance.UnionTrustWeight));
            factors.RemoveAll(factor => Math.Abs(factor.Points) < 0.5f);

            float total = DiplomacyBalance.UnionBaseChance;
            foreach (AcceptanceFactor factor in factors)
            {
                total += factor.Points;
            }

            return new AcceptanceEstimate(Math.Max(DiplomacyBalance.UnionMinChance, total) / 100.0f, factors);
        }

        /// <summary>
        /// The player's proposal. Returns false when it cannot be made; otherwise the roulette
        /// <paramref name="roll"/> tells the answer.
        /// </summary>
        public bool TryPropose(string targetId, PactKind pact, int boost, out RouletteRoll roll, out string error)
        {
            roll = default;
            error = GetProposalBlocker(targetId, pact, boost);
            if (error != null)
            {
                return false;
            }

            ProposalsUsed++;
            roll = Propose(Player.Id, targetId, pact, boost);
            return true;
        }

        /// <summary>
        /// Pays for the gifts, asks another computer faction and makes the pact or records the refusal.
        /// </summary>
        internal RouletteRoll Propose(string proposerId, string targetId, PactKind pact, int boost)
        {
            MunicipalityState capital = military.GetCapital(proposerId);
            capital.Treasury = (float)Math.Round(capital.Treasury - GetProposalCost(proposerId, boost), 1);

            RouletteRoll roll = RouletteRoll.Spin(random,
                RouletteBalance.BoostedChance(EstimateAcceptance(proposerId, targetId, pact).Chance, boost));
            if (roll.Success)
            {
                MakePact(proposerId, targetId, pact);
                return roll;
            }

            GetOrAddRelation(proposerId, targetId).TalksResumeTurn =
                CurrentTurn + DiplomacyBalance.RefusalCooldownTurns;
            return roll;
        }

        // ----- Offers to the player -----

        internal void AddOffer(string fromId, PactKind pact)
        {
            if (GetOffer(fromId) == null)
            {
                offers.Add(new PactOffer(fromId, pact));
            }
        }

        /// <summary>Why the player cannot accept an offer now, or null when they can.</summary>
        public string GetOfferBlocker(PactOffer offer)
        {
            // The other side asked for these talks, so an earlier refusal does not matter.
            return offer == null || !offers.Contains(offer)
                ? "提案がありません"
                : GetPactBlocker(offer.FromId, Player.Id, offer.Pact, true);
        }

        public bool TryAcceptOffer(PactOffer offer, out string error)
        {
            error = GetOfferBlocker(offer);
            if (error != null)
            {
                return false;
            }

            MakePact(offer.FromId, Player.Id, offer.Pact);
            return true;
        }

        public void DeclineOffer(PactOffer offer)
        {
            if (offers.Remove(offer))
            {
                GetOrAddRelation(offer.FromId, Player.Id).TalksResumeTurn =
                    CurrentTurn + DiplomacyBalance.RefusalCooldownTurns;
            }
        }

        // ----- Making and breaking pacts -----

        internal void MakePact(string proposerId, string targetId, PactKind pact)
        {
            Relation relation = GetOrAddRelation(proposerId, targetId);
            bool renewed = relation.Pact == pact;
            relation.Pact = pact;
            relation.ExpiresTurn = pact == PactKind.NonAggression
                ? CurrentTurn + DiplomacyBalance.NonAggressionTurns
                : 0;
            relation.TalksResumeTurn = 0;
            offers.RemoveAll(offer => IsPlayerPair(proposerId, targetId) &&
                                      (offer.FromId == proposerId || offer.FromId == targetId));

            // Pacts between others are common, so only their alliances make the news.
            if (pact == PactKind.Alliance || IsPlayerPair(proposerId, targetId))
            {
                military.AddNews($"{NameOf(proposerId)}と{NameOf(targetId)}が{GetPactLabel(pact)}を{(renewed ? "延長" : "締結")}");
            }
        }

        /// <summary>Trust the breaker of a pact loses.</summary>
        public static float GetBreakTrustLoss(PactKind pact)
        {
            return pact == PactKind.Alliance
                ? DiplomacyBalance.BreakAllianceTrustLoss
                : DiplomacyBalance.BreakNonAggressionTrustLoss;
        }

        public bool TryBreakPact(string targetId, out string error)
        {
            if (!HasPact(Player.Id, targetId))
            {
                error = "破棄する同盟・条約がありません";
                return false;
            }

            BreakPact(Player.Id, targetId);
            error = null;
            return true;
        }

        internal void BreakPact(string breakerId, string partnerId)
        {
            Relation relation = GetRelation(breakerId, partnerId);
            if (relation == null || relation.Pact == PactKind.None ||
                !military.TryGetFaction(breakerId, out Faction breaker))
            {
                return;
            }

            PactKind pact = relation.Pact;
            relation.Pact = PactKind.None;
            relation.ExpiresTurn = 0;
            relation.BrokenTurn = CurrentTurn;
            relation.TalksResumeTurn = CurrentTurn + DiplomacyBalance.BrokenPactCooldownTurns;
            breaker.Trust = Math.Max(0.0f, breaker.Trust - GetBreakTrustLoss(pact));
            offers.RemoveAll(offer => IsPlayerPair(breakerId, partnerId) &&
                                      (offer.FromId == breakerId || offer.FromId == partnerId));
            military.AddNews($"{NameOf(breakerId)}が{NameOf(partnerId)}との{GetPactLabel(pact)}を破棄");
        }

        /// <summary>
        /// Ends the player's alliance with an ally that refused to join. Nobody broke their word, so no
        /// trust is lost, but the two never make a pact again. As after any broken pact, neither can invade
        /// the other until the next turn.
        /// </summary>
        internal void EndAllianceForGood(string allyId)
        {
            Relation relation = GetOrAddRelation(Player.Id, allyId);
            relation.Pact = PactKind.None;
            relation.ExpiresTurn = 0;
            relation.BrokenTurn = CurrentTurn;
            relation.TalksResumeTurn = NoMoreTalks;
            offers.RemoveAll(offer => offer.FromId == allyId);
        }

        /// <summary>
        /// Ends the alliance of two factions because of another's intrigue. Neither broke its word, so
        /// no trust is lost. As after any broken pact, they do not talk for a while.
        /// </summary>
        internal void EstrangeAllies(string factionId, string allyId)
        {
            Relation relation = GetOrAddRelation(factionId, allyId);
            relation.Pact = PactKind.None;
            relation.ExpiresTurn = 0;
            relation.BrokenTurn = CurrentTurn;
            relation.TalksResumeTurn = CurrentTurn + DiplomacyBalance.BrokenPactCooldownTurns;
        }

        /// <summary>
        /// After a plot came to light: the target is on its guard against the plotter, and refuses to talk to
        /// it. If the target is the player, talks stay open, because that is for the player to decide.
        /// </summary>
        internal void ExposePlot(string plotterId, string targetId, int waryTurns, int silentTurns)
        {
            Relation relation = GetOrAddRelation(plotterId, targetId);
            if (targetId == relation.FirstId)
            {
                relation.FirstWaryUntilTurn = CurrentTurn + waryTurns;
            }
            else
            {
                relation.SecondWaryUntilTurn = CurrentTurn + waryTurns;
            }

            if (targetId == Player.Id)
            {
                return;
            }

            // Never shortens a refusal that lasts longer.
            relation.TalksResumeTurn = Math.Max(relation.TalksResumeTurn, CurrentTurn + silentTurns);
            offers.RemoveAll(offer => plotterId == Player.Id && offer.FromId == targetId);
        }

        /// <summary>Drops everything that involves a destroyed faction.</summary>
        internal void RemoveFaction(string factionId)
        {
            foreach (Faction other in military.Factions)
            {
                relations.Remove(Key(factionId, other.Id));
            }

            offers.RemoveAll(offer => offer.FromId == factionId);
        }

        // ----- Turn end -----

        /// <summary>
        /// The other factions' diplomacy, after the turn's battles. A pact broken here leaves the
        /// player a full turn to prepare before the betrayer can invade.
        /// </summary>
        internal void ProcessTurnEnd(int newTurn)
        {
            // Offers that the player did not answer lapse without hard feelings.
            offers.Clear();
            ai.TakeTurns(CurrentTurn);

            CurrentTurn = newTurn;
            ProposalsUsed = 0;
            foreach (Faction faction in military.Factions)
            {
                faction.Trust = Math.Min(DiplomacyBalance.MaxTrust,
                    faction.Trust + DiplomacyBalance.MonthlyTrustRecovery);
            }

            foreach (Relation relation in relations.Values)
            {
                if (relation.Pact != PactKind.NonAggression || relation.ExpiresTurn > newTurn)
                {
                    continue;
                }

                relation.Pact = PactKind.None;
                relation.ExpiresTurn = 0;
                if (IsPlayerPair(relation.FirstId, relation.SecondId))
                {
                    military.AddNews($"{Player.DisplayName}と{NameOf(relation.GetOther(Player.Id))}の不可侵条約が満了");
                }
            }
        }

        // ----- Save and load -----

        internal IEnumerable<Relation> Relations => relations.Values;

        internal void Reseed(Random newRandom)
        {
            random = newRandom;
            ai = new DiplomacyAI(this, military, newRandom);
        }

        internal void BeginRestore(int currentTurn, int proposalsUsed)
        {
            relations.Clear();
            offers.Clear();
            CurrentTurn = Math.Max(1, currentTurn);
            ProposalsUsed = Math.Max(0, proposalsUsed);
        }

        /// <summary>Puts back one saved relation. Unknown or destroyed factions are skipped.</summary>
        internal void RestoreRelation(string firstId, string secondId, PactKind pact, int expiresTurn,
            int brokenTurn, int talksResumeTurn, int firstWaryUntilTurn, int secondWaryUntilTurn)
        {
            if (firstId == secondId || !IsAlive(firstId) || !IsAlive(secondId))
            {
                return;
            }

            // A pact that has already ended is not brought back.
            if (pact == PactKind.NonAggression && expiresTurn <= CurrentTurn)
            {
                pact = PactKind.None;
            }

            Relation relation = GetOrAddRelation(firstId, secondId);
            relation.Pact = pact;
            relation.ExpiresTurn = pact == PactKind.NonAggression ? expiresTurn : 0;
            relation.BrokenTurn = brokenTurn;
            relation.TalksResumeTurn = talksResumeTurn;
            // The relation may hold the two in the other order.
            bool sameOrder = relation.FirstId == firstId;
            relation.FirstWaryUntilTurn = Math.Max(0, sameOrder ? firstWaryUntilTurn : secondWaryUntilTurn);
            relation.SecondWaryUntilTurn = Math.Max(0, sameOrder ? secondWaryUntilTurn : firstWaryUntilTurn);
        }

        internal void RestoreOffer(string fromId, PactKind pact)
        {
            if (pact != PactKind.None && fromId != Player.Id && IsAlive(fromId))
            {
                AddOffer(fromId, pact);
            }
        }

        // ----- Helpers -----

        internal bool IsFull(string factionId, PactKind pact)
        {
            int limit = pact == PactKind.Alliance
                ? DiplomacyBalance.MaxAlliances
                : DiplomacyBalance.MaxNonAggressionPacts;
            return GetPartners(factionId, pact).Count >= limit;
        }

        private bool IsAlive(string factionId)
        {
            return military.TryGetFaction(factionId, out Faction faction) && faction.IsAlive;
        }

        private bool IsPlayerPair(string firstId, string secondId)
        {
            return firstId == Player.Id || secondId == Player.Id;
        }

        private string NameOf(string factionId)
        {
            return military.TryGetFaction(factionId, out Faction faction) ? faction.DisplayName : factionId;
        }

        private Relation GetOrAddRelation(string factionId, string otherId)
        {
            string key = Key(factionId, otherId);
            if (!relations.TryGetValue(key, out Relation relation))
            {
                relation = new Relation(factionId, otherId);
                relations[key] = relation;
            }

            return relation;
        }

        private static string Key(string a, string b)
        {
            return string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
        }

        private static float Clamp(float value, float limit)
        {
            return Math.Max(-limit, Math.Min(limit, value));
        }
    }
}
