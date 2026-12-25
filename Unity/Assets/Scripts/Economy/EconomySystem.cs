using System;
using System.Collections.Generic;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;

namespace TokyoDominion.Economy
{
    /// <summary>A copy of the values shown in the status bar, used to show changes.</summary>
    public readonly struct MunicipalitySnapshot
    {
        public MunicipalitySnapshot(MunicipalityState state)
        {
            Id = state.Id;
            Population = state.Population;
            Treasury = state.Treasury;
            Revenue = state.Revenue;
            Economy = state.Economy;
            Industry = state.Industry;
            Infrastructure = state.Infrastructure;
            Security = state.Security;
            Diplomacy = state.Diplomacy;
            Stability = state.Stability;
        }

        /// <summary>Rebuilds a snapshot from saved values.</summary>
        internal MunicipalitySnapshot(string id, int population, float treasury, float revenue, float economy,
            float industry, float infrastructure, float security, float diplomacy, float stability)
        {
            Id = id;
            Population = population;
            Treasury = treasury;
            Revenue = revenue;
            Economy = economy;
            Industry = industry;
            Infrastructure = infrastructure;
            Security = security;
            Diplomacy = diplomacy;
            Stability = stability;
        }

        /// <summary>The municipality the values were taken from.</summary>
        public string Id { get; }
        public int Population { get; }
        public float Treasury { get; }
        public float Revenue { get; }
        public float Economy { get; }
        public float Industry { get; }
        public float Infrastructure { get; }
        public float Security { get; }
        public float Diplomacy { get; }
        public float Stability { get; }
    }

    /// <summary>What happened to the player's municipality when a turn ended.</summary>
    public sealed class TurnReport
    {
        public TurnReport(int newTurn, float income, MunicipalitySnapshot before, MunicipalitySnapshot after)
        {
            NewTurn = newTurn;
            Income = income;
            Before = before;
            After = after;
        }

        /// <summary>Upkeep paid for the player's troops this turn, in 億円.</summary>
        public float Upkeep { get; internal set; }

        /// <summary>Troops the player lost to the cost of governing its territories (統治コスト).</summary>
        public int GoverningLosses { get; internal set; }

        /// <summary>Troops the player got back through its local ability.</summary>
        public int RecoveredTroops { get; internal set; }

        /// <summary>Battles and other news of the turn, newest last.</summary>
        public List<string> News { get; } = new List<string>();

        /// <summary>What the player's neighbours decided in their events, in words.</summary>
        public List<string> NearbyEvents { get; } = new List<string>();

        /// <summary>The turn that has just begun.</summary>
        public int NewTurn { get; }
        public float Income { get; }
        public MunicipalitySnapshot Before { get; }
        public MunicipalitySnapshot After { get; }
        public int PopulationChange => After.Population - Before.Population;
    }

    public readonly struct PolicyResult
    {
        public PolicyResult(PolicyDefinition policy, RouletteRoll roll, float cost, int populationGain,
            IReadOnlyList<KeyValuePair<PolicyStat, float>> gains)
        {
            Policy = policy;
            Roll = roll;
            Cost = cost;
            PopulationGain = populationGain;
            Gains = gains;
        }

        public PolicyDefinition Policy { get; }

        /// <summary>The roulette that decided it. A 小成功 has a smaller effect, a failure none.</summary>
        public RouletteRoll Roll { get; }
        public float Cost { get; }
        public int PopulationGain { get; }
        public IReadOnlyList<KeyValuePair<PolicyStat, float>> Gains { get; }
    }

    /// <summary>
    /// Domestic affairs and the economy: monthly tax income, population change, budget growth,
    /// and policies that the player pays for to raise ratings.
    /// </summary>
    public sealed class EconomySystem
    {
        private readonly List<MunicipalityState> states = new List<MunicipalityState>();
        private readonly Dictionary<string, MunicipalityState> statesById =
            new Dictionary<string, MunicipalityState>(StringComparer.Ordinal);
        private readonly Dictionary<PolicyCategory, int> policiesUsedThisTurn =
            new Dictionary<PolicyCategory, int>();

        public EconomySystem(IEnumerable<MunicipalityData> municipalities, string playerMunicipalityId)
        {
            if (municipalities == null)
            {
                throw new ArgumentNullException(nameof(municipalities));
            }

            foreach (MunicipalityData data in municipalities)
            {
                var state = new MunicipalityState(data);
                states.Add(state);
                statesById[data.Id] = state;
            }

            if (!statesById.TryGetValue(playerMunicipalityId ?? string.Empty, out MunicipalityState player))
            {
                throw new ArgumentException($"Unknown player municipality id '{playerMunicipalityId}'.",
                    nameof(playerMunicipalityId));
            }

            Player = player;
            DeltaBase = new MunicipalitySnapshot(player);
        }

        /// <summary>
        /// The player's capital. It holds the faction's money, which pays for policies in all its territories.
        /// It moves to another territory if the capital is taken.
        /// </summary>
        public MunicipalityState Player { get; internal set; }

        /// <summary>
        /// Where a municipality's tax goes: the capital of its owner. Set by the military system;
        /// without it every municipality keeps its own money.
        /// </summary>
        internal Func<MunicipalityState, MunicipalityState> TreasuryHolder { get; set; }

        /// <summary>The game's dice. The military system shares its own, which are saved with the game.</summary>
        internal Random Dice { get; set; } = new Random();

        public IReadOnlyList<MunicipalityState> AllStates => states;

        /// <summary>
        /// The player's values just before the last turn ended (or at the start of the game).
        /// The status bar shows changes from these: the turn's income and growth plus any policies since.
        /// </summary>
        public MunicipalitySnapshot DeltaBase { get; private set; }

        public TurnReport LastReport { get; private set; }

        public bool TryGetState(string municipalityId, out MunicipalityState state)
        {
            if (municipalityId == null)
            {
                state = null;
                return false;
            }

            return statesById.TryGetValue(municipalityId, out state);
        }

        public int PoliciesLeft(PolicyCategory category)
        {
            policiesUsedThisTurn.TryGetValue(category, out int used);
            return Math.Max(0, EconomyBalance.PoliciesPerCategoryPerTurn - used);
        }

        /// <summary>
        /// The policy's cost in <paramref name="target"/>, which follows that municipality's own budget,
        /// with <paramref name="boost"/> steps of extra money.
        /// </summary>
        public float GetPolicyCost(MunicipalityState target, PolicyDefinition policy, int boost = 0)
        {
            float cost = EconomyBalance.PolicyCost(policy, target);
            float discount = LocalBalance.AbilityAmount(GetTreasuryHolder(target), LocalAbilityKind.PolicyCost);
            if (discount > 0.0f)
            {
                cost = Math.Max(0.1f, (float)Math.Round(cost * (1.0f - discount), 1));
            }

            return RouletteBalance.BoostedCost(cost, boost);
        }

        /// <summary>The municipality's tax each turn, with what its local ability and policy add.</summary>
        public float GetMonthlyIncome(MunicipalityState state)
        {
            float bonus = state.LocalPolicyTurnsLeft > 0 ? LocalBalance.PolicyTax(state) : 0.0f;
            if (GetTreasuryHolder(state) == state)
            {
                bonus += LocalBalance.AbilityTax(state);
            }

            return EconomyBalance.MonthlyIncome(state) * (1.0f + bonus);
        }

        /// <summary>Whether policies there are the player's to decide: its money goes to their capital.</summary>
        public bool IsPlayerTerritory(MunicipalityState state)
        {
            return state != null && GetTreasuryHolder(state) == Player;
        }

        /// <summary>
        /// Why the player cannot carry out the policy in <paramref name="target"/> now, or null when they can.
        /// </summary>
        public string GetPolicyBlocker(MunicipalityState target, PolicyDefinition policy, int boost = 0)
        {
            if (!IsPlayerTerritory(target))
            {
                return "自勢力の領土ではありません";
            }

            if (policy == null)
            {
                return "政策が見つかりません";
            }

            if (policy.Category == PolicyCategory.Local)
            {
                if (target.Specialty?.Policy != policy)
                {
                    return "この自治体の政策ではありません";
                }

                if (target.LocalPolicyTurnsLeft > 0)
                {
                    return $"実施中（あと{target.LocalPolicyTurnsLeft}か月）";
                }
            }

            if (PoliciesLeft(policy.Category) <= 0)
            {
                return "このターンは実行済み";
            }

            if (Player.Treasury + 0.0001f < GetPolicyCost(target, policy, boost))
            {
                return "資金が足りません";
            }

            return null;
        }

        /// <summary>
        /// Spins the roulette for a policy in one of the player's territories. Returns false when
        /// it cannot be tried at all; otherwise the result tells how well it went. Either way it is
        /// paid for and used up this turn.
        /// </summary>
        public bool TryExecutePolicy(MunicipalityState target, PolicyDefinition policy, int boost,
            out PolicyResult result, out string error)
        {
            error = GetPolicyBlocker(target, policy, boost);
            if (error != null)
            {
                result = default;
                return false;
            }

            result = CarryOutPolicy(target, policy, boost);
            policiesUsedThisTurn.TryGetValue(policy.Category, out int used);
            policiesUsedThisTurn[policy.Category] = used + 1;
            return true;
        }

        /// <summary>
        /// Pays for a policy from the money of the municipality's faction and applies as much of it as
        /// the roulette allows. No checks.
        /// </summary>
        internal PolicyResult CarryOutPolicy(MunicipalityState state, PolicyDefinition policy, int boost)
        {
            float cost = GetPolicyCost(state, policy, boost);
            MunicipalityState holder = GetTreasuryHolder(state);
            holder.Treasury = (float)Math.Round(holder.Treasury - cost, 1);

            var gains = new List<KeyValuePair<PolicyStat, float>>();
            RouletteRoll roll = RouletteRoll.SpinWithPartial(Dice,
                RouletteBalance.BoostedChance(RouletteBalance.PolicyChance, boost));
            float share = RouletteBalance.EffectShare(roll);
            if (share <= 0.0f)
            {
                return new PolicyResult(policy, roll, cost, 0, gains);
            }

            foreach (PolicyEffect effect in policy.Effects)
            {
                float before = state.GetRating(effect.Stat);
                state.SetRating(effect.Stat, before + EconomyBalance.PolicyGain(effect.Amount, before) * share);
                gains.Add(new KeyValuePair<PolicyStat, float>(effect.Stat, state.GetRating(effect.Stat) - before));
            }

            int populationBefore = state.Population;
            state.ExactPopulation *= 1.0 + LocalBalance.PopulationRate(policy, state) * share;
            if (policy.Category == PolicyCategory.Local)
            {
                state.LocalPolicyTurnsLeft = RouletteBalance.Achieved(LocalBalance.PolicyTurns, roll);
            }

            state.Revenue = EconomyBalance.Revenue(state);
            return new PolicyResult(policy, roll, cost, state.Population - populationBefore, gains);
        }

        /// <summary>Ends the turn for every municipality and returns what happened to the player.</summary>
        public TurnReport ProcessTurnEnd(int newTurn)
        {
            return ProcessTurnEnd(newTurn, new MunicipalitySnapshot(Player));
        }

        /// <summary>
        /// Ends the turn. <paramref name="before"/> is the player's values before the other factions
        /// acted, so that their attacks also show as changes in the status bar.
        /// </summary>
        internal TurnReport ProcessTurnEnd(int newTurn, MunicipalitySnapshot before)
        {
            float playerIncome = 0.0f;

            foreach (MunicipalityState state in states)
            {
                float income = GetMonthlyIncome(state);
                MunicipalityState holder = GetTreasuryHolder(state);
                holder.Treasury = (float)Math.Round(holder.Treasury + income, 1);
                if (holder == Player)
                {
                    playerIncome += income;
                }

                state.ExactPopulation *= 1.0 + EconomyBalance.MonthlyPopulationGrowth(state);
                DriftTowardBaseline(state);
                state.LocalPolicyTurnsLeft = Math.Max(0, state.LocalPolicyTurnsLeft - 1);
                state.Revenue = EconomyBalance.Revenue(state);
            }

            policiesUsedThisTurn.Clear();
            DeltaBase = before;
            LastReport = new TurnReport(newTurn, playerIncome, before, new MunicipalitySnapshot(Player));
            return LastReport;
        }

        /// <summary>How many policies of each category the player has carried out this turn.</summary>
        internal IReadOnlyDictionary<PolicyCategory, int> PoliciesUsedThisTurn => policiesUsedThisTurn;

        /// <summary>Puts back the progress of the current turn from a saved game.</summary>
        internal void RestoreTurnProgress(MunicipalityState player, MunicipalitySnapshot deltaBase,
            IEnumerable<KeyValuePair<PolicyCategory, int>> policiesUsed)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
            DeltaBase = deltaBase;
            LastReport = null;
            policiesUsedThisTurn.Clear();
            foreach (KeyValuePair<PolicyCategory, int> entry in policiesUsed)
            {
                if (entry.Value > 0)
                {
                    policiesUsedThisTurn[entry.Key] = entry.Value;
                }
            }
        }

        /// <summary>Starts the change display again, e.g. after the player's capital has moved.</summary>
        internal void ResetDeltaBase()
        {
            DeltaBase = new MunicipalitySnapshot(Player);
        }

        private MunicipalityState GetTreasuryHolder(MunicipalityState state)
        {
            return TreasuryHolder?.Invoke(state) ?? state;
        }

        /// <summary>Ratings slowly return toward the public-statistics values unless policies keep them up.</summary>
        private static void DriftTowardBaseline(MunicipalityState state)
        {
            MunicipalityData data = state.Data;
            state.Economy = Drift(state.Economy, data.Economy);
            state.Industry = Drift(state.Industry, data.Industry);
            state.Infrastructure = Drift(state.Infrastructure, data.Infrastructure);
            state.Security = Drift(state.Security, data.Security);
            state.Diplomacy = Drift(state.Diplomacy, data.Diplomacy);
            state.Stability = Drift(state.Stability, data.Stability);
        }

        private static float Drift(float value, float baseline)
        {
            return value + (baseline - value) * EconomyBalance.MonthlyRatingDrift;
        }
    }
}
