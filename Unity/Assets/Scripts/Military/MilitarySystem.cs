using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;

namespace TokyoDominion.Military
{
    /// <summary>
    /// Factions, territories and troops: raising troops (部隊編成), training, invading a neighbouring
    /// municipality and taking it over when the attack wins. The other factions are run by
    /// <see cref="FactionAI"/> at the end of each turn.
    /// </summary>
    public sealed class MilitarySystem
    {
        private readonly EconomySystem economy;
        private readonly MunicipalityAdjacency adjacency;
        private Random random;
        private readonly List<Faction> factions = new List<Faction>();
        private readonly Dictionary<string, Faction> factionsById = new Dictionary<string, Faction>(StringComparer.Ordinal);
        private readonly HashSet<string> recruitedThisTurn = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> trainedThisTurn = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> movedThisTurn = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> newsLog = new List<string>();
        private readonly List<string> turnNews = new List<string>();
        private readonly List<BattleResult> turnEndBattles = new List<BattleResult>();
        private FactionAI ai;

        public MilitarySystem(EconomySystem economy, MunicipalityAdjacency adjacency, int seed)
        {
            this.economy = economy ?? throw new ArgumentNullException(nameof(economy));
            this.adjacency = adjacency;
            Diplomacy = new DiplomacySystem(this, economy);
            Assist = new AssistSystem(this, economy);
            Reseed(seed);

            for (int index = 0; index < economy.AllStates.Count; index++)
            {
                MunicipalityState state = economy.AllStates[index];
                state.OwnerId = state.Id;
                state.Troops = (int)Math.Round(MilitaryBalance.TroopCap(state) * MilitaryBalance.StartingTroopShare);
                var faction = new Faction(state.Id, state.Name, index, state == economy.Player);
                factions.Add(faction);
                factionsById[faction.Id] = faction;
            }

            PlayerFaction = factionsById[economy.Player.Id];
            economy.TreasuryHolder = GetTreasuryHolder;
            PlayerTroopsAtTurnStart = GetTotalTroops(PlayerFaction.Id);
        }

        public Faction PlayerFaction { get; }

        /// <summary>Alliances and non-aggression pacts between the factions.</summary>
        public DiplomacySystem Diplomacy { get; }

        /// <summary>The special assist roulette.</summary>
        public AssistSystem Assist { get; }
        public IReadOnlyList<Faction> Factions => factions;
        public MunicipalityAdjacency Adjacency => adjacency;

        /// <summary>The player's troops at the end of the last turn, for the status bar change.</summary>
        public int PlayerTroopsAtTurnStart { get; private set; }

        /// <summary>Battles of the last few turns, newest last.</summary>
        public IReadOnlyList<string> NewsLog => newsLog;

        /// <summary>
        /// The other factions' invasions at the last turn end, in the order they were fought, for the
        /// map to replay. Not saved.
        /// </summary>
        public IReadOnlyList<BattleResult> TurnEndBattles => turnEndBattles;

        public bool IsPlayerDefeated => !PlayerFaction.IsAlive;
        public bool HasPlayerWon => PlayerFaction.IsAlive && CountTerritories(PlayerFaction.Id) == economy.AllStates.Count;

        public bool TryGetFaction(string factionId, out Faction faction)
        {
            if (factionId == null)
            {
                faction = null;
                return false;
            }

            return factionsById.TryGetValue(factionId, out faction);
        }

        public Faction GetOwner(MunicipalityState state)
        {
            return state != null && factionsById.TryGetValue(state.OwnerId, out Faction faction) ? faction : null;
        }

        public bool IsPlayerTerritory(string municipalityId)
        {
            return economy.TryGetState(municipalityId, out MunicipalityState state) && state.OwnerId == PlayerFaction.Id;
        }

        public bool IsCapital(MunicipalityState state)
        {
            Faction owner = GetOwner(state);
            return owner != null && owner.CapitalId == state.Id;
        }

        public MunicipalityState GetCapital(string factionId)
        {
            return TryGetFaction(factionId, out Faction faction) && faction.CapitalId != null &&
                   economy.TryGetState(faction.CapitalId, out MunicipalityState capital)
                ? capital
                : null;
        }

        public List<MunicipalityState> GetTerritories(string factionId)
        {
            var result = new List<MunicipalityState>();
            foreach (MunicipalityState state in economy.AllStates)
            {
                if (state.OwnerId == factionId)
                {
                    result.Add(state);
                }
            }

            return result;
        }

        public int CountTerritories(string factionId)
        {
            int count = 0;
            foreach (MunicipalityState state in economy.AllStates)
            {
                if (state.OwnerId == factionId)
                {
                    count++;
                }
            }

            return count;
        }

        public int GetTotalTroops(string factionId)
        {
            int total = 0;
            foreach (MunicipalityState state in economy.AllStates)
            {
                if (state.OwnerId == factionId)
                {
                    total += state.Troops;
                }
            }

            return total;
        }

        /// <summary>A faction's whole army weighted by how well it fights, for comparing factions.</summary>
        public float GetStrength(string factionId)
        {
            float total = 0.0f;
            foreach (MunicipalityState state in economy.AllStates)
            {
                if (state.OwnerId == factionId)
                {
                    total += state.Troops * MilitaryBalance.Quality(state.Military);
                }
            }

            return total;
        }

        public long GetTotalPopulation(string factionId)
        {
            long total = 0;
            foreach (MunicipalityState state in economy.AllStates)
            {
                if (state.OwnerId == factionId)
                {
                    total += state.Population;
                }
            }

            return total;
        }

        /// <summary>Budget (億円 a year) behind each troop the faction can keep; soldiers' pay follows it.</summary>
        public float GetBudgetPerTroop(string factionId)
        {
            float revenue = 0.0f;
            int cap = 0;
            foreach (MunicipalityState state in economy.AllStates)
            {
                if (state.OwnerId == factionId)
                {
                    revenue += state.Revenue;
                    cap += MilitaryBalance.TroopCap(state);
                }
            }

            return MilitaryBalance.BudgetPerTroop(revenue, cap);
        }

        /// <summary>Monthly troop upkeep of a faction, in 億円.</summary>
        public float GetUpkeep(string factionId)
        {
            return GetTotalTroops(factionId) * MilitaryBalance.UpkeepPerSoldier(GetBudgetPerTroop(factionId));
        }

        /// <summary>Cost (億円) of the next 部隊編成 in a territory, with extra money.</summary>
        public float GetRecruitCost(MunicipalityState territory, int boost = 0)
        {
            return RouletteBalance.BoostedCost(MilitaryBalance.RecruitCost(MilitaryBalance.RecruitAmount(territory),
                GetBudgetPerTroop(territory.OwnerId)), boost);
        }

        /// <summary>Cost (億円) of 軍事訓練 in a territory, with extra money.</summary>
        public float GetTrainingCost(MunicipalityState territory, int boost = 0)
        {
            return RouletteBalance.BoostedCost(MilitaryBalance.TrainingCost(territory), boost);
        }

        /// <summary>
        /// What an invasion from a territory costs its faction (億円): the extra supplies, then a share
        /// of the money that is left, set by the type of municipality the troops set out from.
        /// </summary>
        public float GetSortieCost(MunicipalityState source, int boost = 0)
        {
            float supplies = RouletteBalance.InvasionBoostCost(source.Revenue, boost);
            float left = Math.Max(0.0f, GetTreasury(source.OwnerId) - supplies);
            return supplies + (float)Math.Round(left * RouletteBalance.SortieFinanceRate(source.Data.Type), 1);
        }

        /// <summary>
        /// Attack strength of the troops a territory can send, after the loss that its type of
        /// municipality takes for a sortie and with any extra supplies.
        /// </summary>
        public float GetSortieStrength(MunicipalityState source, bool bySea, int boost = 0)
        {
            return MilitaryBalance.AttackStrength(MilitaryBalance.AttackForce(source), source, bySea) *
                   (1.0f - RouletteBalance.SortieMilitaryRate(source.Data.Type)) *
                   (1.0f + RouletteBalance.InvasionBoostStrength * RouletteBalance.ClampBoost(boost));
        }

        /// <summary>True while an assist keeps everyone from invading the faction.</summary>
        public bool IsUnderTruce(Faction faction)
        {
            return faction != null && faction.TruceUntilTurn > Diplomacy.CurrentTurn;
        }

        /// <summary>True while an assist strengthens the faction's defence.</summary>
        public bool IsGuarded(Faction faction)
        {
            return faction != null && faction.GuardUntilTurn > Diplomacy.CurrentTurn;
        }

        /// <summary>The faction's money: what its capital holds.</summary>
        public float GetTreasury(string factionId)
        {
            MunicipalityState capital = GetCapital(factionId);
            return capital == null ? 0.0f : capital.Treasury;
        }

        /// <summary>
        /// Municipalities next to <paramref name="source"/> ruled by another faction that has no pact
        /// with its owner.
        /// </summary>
        public List<AdjacencyLink> GetEnemyLinks(MunicipalityState source)
        {
            var result = new List<AdjacencyLink>();
            if (adjacency == null || source == null)
            {
                return result;
            }

            foreach (AdjacencyLink link in adjacency.GetLinks(source.Id))
            {
                if (economy.TryGetState(link.GetOther(source.Id), out MunicipalityState other) &&
                    other.OwnerId != source.OwnerId && !Diplomacy.HasPact(source.OwnerId, other.OwnerId))
                {
                    result.Add(link);
                }
            }

            return result;
        }

        /// <summary>
        /// The player's territory best placed to attack <paramref name="targetId"/>: the one with the
        /// strongest attack that can still move this turn. Null when none borders it or a pact forbids it.
        /// </summary>
        public MunicipalityState FindBestPlayerSource(string targetId)
        {
            MunicipalityState best = null;
            float bestStrength = -1.0f;
            if (adjacency == null || !economy.TryGetState(targetId, out MunicipalityState target) ||
                target.OwnerId == PlayerFaction.Id ||
                Diplomacy.GetInvasionBlocker(PlayerFaction.Id, target.OwnerId) != null)
            {
                return null;
            }

            foreach (AdjacencyLink link in adjacency.GetLinks(targetId))
            {
                if (!economy.TryGetState(link.GetOther(targetId), out MunicipalityState source) ||
                    source.OwnerId != PlayerFaction.Id)
                {
                    continue;
                }

                float strength = movedThisTurn.Contains(source.Id)
                    ? 0.0f
                    : GetSortieStrength(source, link.IsSea);
                if (strength > bestStrength)
                {
                    best = source;
                    bestStrength = strength;
                }
            }

            return best;
        }

        // ----- Raising and training troops -----

        public string GetRecruitBlocker(MunicipalityState territory, int boost = 0)
        {
            if (territory == null || territory.OwnerId == null)
            {
                return "自治体が見つかりません";
            }

            if (recruitedThisTurn.Contains(territory.Id))
            {
                return "このターンは編成済み";
            }

            int amount = MilitaryBalance.RecruitAmount(territory);
            if (amount <= 0)
            {
                return "兵力が上限です";
            }

            return GetTreasury(territory.OwnerId) + 0.0001f < GetRecruitCost(territory, boost)
                ? "資金が足りません"
                : null;
        }

        /// <summary>
        /// Spins the roulette to raise troops in a territory, paid from its owner's money. Once per
        /// territory per turn. Returns false when it cannot be tried; a failed spin raises nobody.
        /// </summary>
        public bool TryRecruit(MunicipalityState territory, int boost, out int raised, out RouletteRoll roll,
            out string error)
        {
            raised = 0;
            roll = default;
            error = GetRecruitBlocker(territory, boost);
            if (error != null)
            {
                return false;
            }

            roll = RouletteRoll.Spin(random, RouletteBalance.BoostedChance(RouletteBalance.RecruitChance, boost));
            raised = roll.Success ? MilitaryBalance.RecruitAmount(territory) : 0;
            Pay(territory.OwnerId, GetRecruitCost(territory, boost));
            territory.Troops += raised;
            recruitedThisTurn.Add(territory.Id);
            return true;
        }

        public string GetTrainingBlocker(MunicipalityState territory, int boost = 0)
        {
            if (territory == null || territory.OwnerId == null)
            {
                return "自治体が見つかりません";
            }

            if (trainedThisTurn.Contains(territory.Id))
            {
                return "このターンは訓練済み";
            }

            if (territory.Military >= MunicipalityState.MaxRating - 0.05f)
            {
                return "練度が最大です";
            }

            return GetTreasury(territory.OwnerId) + 0.0001f < GetTrainingCost(territory, boost)
                ? "資金が足りません"
                : null;
        }

        /// <summary>
        /// Spins the roulette to raise the territory's military rating, which decides how well its
        /// troops fight. Returns false when it cannot be tried; a failed spin gains nothing.
        /// </summary>
        public bool TryTrain(MunicipalityState territory, int boost, out float gain, out RouletteRoll roll,
            out string error)
        {
            gain = 0.0f;
            roll = default;
            error = GetTrainingBlocker(territory, boost);
            if (error != null)
            {
                return false;
            }

            Pay(territory.OwnerId, GetTrainingCost(territory, boost));
            trainedThisTurn.Add(territory.Id);
            roll = RouletteRoll.Spin(random, RouletteBalance.BoostedChance(RouletteBalance.TrainingChance, boost));
            if (!roll.Success)
            {
                return true;
            }

            float before = territory.Military;
            territory.Military = MunicipalityState.Clamp(
                before + EconomyBalance.PolicyGain(MilitaryBalance.TrainingGain, before));
            gain = territory.Military - before;
            return true;
        }

        private void Pay(string factionId, float cost)
        {
            MunicipalityState capital = GetCapital(factionId);
            capital.Treasury = (float)Math.Round(capital.Treasury - cost, 1);
        }

        // ----- Moving troops -----

        public string GetMoveBlocker(MunicipalityState source, MunicipalityState destination)
        {
            if (source == null || destination == null)
            {
                return "自治体が見つかりません";
            }

            if (source.OwnerId != destination.OwnerId)
            {
                return "自勢力の領土ではありません";
            }

            if (adjacency == null || !adjacency.AreAdjacent(source.Id, destination.Id))
            {
                return "隣接していません";
            }

            if (movedThisTurn.Contains(source.Id))
            {
                return "このターンは移動済み";
            }

            return MilitaryBalance.AttackForce(source) <= 0 ? "兵力が足りません" : null;
        }

        /// <summary>
        /// Sends the movable share of a territory's troops to a neighbouring territory of the same
        /// faction. The troops that arrive can still attack this turn.
        /// </summary>
        public bool TryMoveTroops(MunicipalityState source, MunicipalityState destination, out int moved,
            out string error)
        {
            moved = 0;
            error = GetMoveBlocker(source, destination);
            if (error != null)
            {
                return false;
            }

            moved = MilitaryBalance.AttackForce(source);
            source.Troops -= moved;
            destination.Troops += moved;
            movedThisTurn.Add(source.Id);
            return true;
        }

        // ----- Invasion -----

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
        /// Chance (0-1) that an attack from source on target now would win: the winning share of the
        /// roulette that decides the battle.
        /// </summary>
        public float EstimateWinChance(MunicipalityState source, MunicipalityState target, int boost = 0)
        {
            if (source == null || target == null || adjacency == null ||
                !adjacency.TryGetLink(source.Id, target.Id, out AdjacencyLink link))
            {
                return 0.0f;
            }

            return Math.Min(RouletteBalance.MaxChance, MilitaryBalance.WinChance(
                GetSortieStrength(source, link.IsSea, boost), GetDefenseStrength(target, source.OwnerId)));
        }

        public float GetDefenseStrength(MunicipalityState target)
        {
            Faction owner = GetOwner(target);
            return MilitaryBalance.DefenseStrength(target, IsCapital(target)) *
                   (IsGuarded(owner) ? owner.GuardFactor : 1.0f);
        }

        /// <summary>Defence against a certain attacker, with the help of the defender's allies.</summary>
        public float GetDefenseStrength(MunicipalityState target, string attackerId)
        {
            return GetDefenseStrength(target) + Diplomacy.GetAllySupport(target, attackerId);
        }

        public bool TryInvade(MunicipalityState source, MunicipalityState target, int boost, out BattleResult result,
            out string error)
        {
            error = GetInvasionBlocker(source, target, boost);
            if (error != null)
            {
                result = null;
                return false;
            }

            result = ResolveBattle(source, target, boost);
            return true;
        }

        private BattleResult ResolveBattle(MunicipalityState source, MunicipalityState target, int boost)
        {
            adjacency.TryGetLink(source.Id, target.Id, out AdjacencyLink link);
            Faction attacker = GetOwner(source);
            Faction defender = GetOwner(target);
            int attackers = MilitaryBalance.AttackForce(source);
            int defenders = target.Troops;

            float attackStrength = GetSortieStrength(source, link.IsSea, boost);
            float ownDefense = GetDefenseStrength(target);
            float defenseStrength = GetDefenseStrength(target, attacker.Id);
            float advantage = attackStrength / Math.Max(0.0001f, defenseStrength);
            RouletteRoll roll = RouletteRoll.Spin(random, EstimateWinChance(source, target, boost));
            float ratio = DrawBattleRatio(advantage, roll.Success);

            // Setting out takes its toll on the attacker's finances, win or lose, and ends its truce.
            float sortieCost = GetSortieCost(source, boost);
            Pay(attacker.Id, sortieCost);
            attacker.TruceUntilTurn = 0;

            var result = new BattleResult
            {
                AttackerFactionId = attacker.Id,
                DefenderFactionId = defender.Id,
                SourceId = source.Id,
                TargetId = target.Id,
                BySea = link.IsSea,
                AttackingTroops = attackers,
                DefendingTroops = defenders,
                AttackerWon = roll.Success,
                AttackStrength = attackStrength,
                DefenseStrength = defenseStrength,
                AllySupport = defenseStrength - ownDefense,
                Roll = roll,
                SortieCost = sortieCost,
            };

            source.Troops -= attackers;
            movedThisTurn.Add(source.Id);
            if (result.AttackerWon)
            {
                result.AttackerLosses = Math.Min(attackers,
                    (int)Math.Round(attackers * MilitaryBalance.WinnerLossRate / ratio));
                result.DefenderLosses = defenders;
                Conquer(target, attacker, defender, attackers - result.AttackerLosses, result);
                movedThisTurn.Add(target.Id);
            }
            else
            {
                result.AttackerLosses = (int)Math.Round(attackers * MilitaryBalance.BeatenAttackerLossRate);
                result.DefenderLosses = Math.Min(defenders,
                    (int)Math.Round(defenders * MilitaryBalance.WinnerLossRate * ratio));
                source.Troops += attackers - result.AttackerLosses;
                target.Troops -= result.DefenderLosses;
            }

            // Allies only lend their strength, so the losses come out of the defender's own part.
            result.AttackStrengthLeft = attackStrength * (1.0f - (float)result.AttackerLosses / Math.Max(1, attackers));
            result.DefenseStrengthLeft = result.AttackerWon
                ? 0.0f
                : defenseStrength - ownDefense * result.DefenderLosses / Math.Max(1, defenders);
            result.AttackerTotalStrength = GetStrength(attacker.Id);
            result.DefenderTotalStrength = GetStrength(defender.Id);
            result.Summary = Describe(result, source, target, attacker, defender);
            AddNews(result.Summary);
            turnEndBattles.Add(result);
            return result;
        }

        private void Conquer(MunicipalityState target, Faction attacker, Faction defender, int occupyingTroops,
            BattleResult result)
        {
            MunicipalityState attackerCapital = GetCapital(attacker.Id);
            bool capitalFell = defender.CapitalId == target.Id;

            // The winner takes part of the money; a fallen capital's remaining money goes with the government.
            float plunder = (float)Math.Round(target.Treasury * MilitaryBalance.PlunderRate, 1);
            float remaining = target.Treasury - plunder;
            attackerCapital.Treasury = (float)Math.Round(attackerCapital.Treasury + plunder, 1);
            target.Treasury = 0.0f;
            result.Plunder = plunder;

            target.OwnerId = attacker.Id;
            target.Troops = occupyingTroops;
            target.Stability = MunicipalityState.Clamp(target.Stability - MilitaryBalance.ConquestStabilityLoss);
            target.Economy = MunicipalityState.Clamp(target.Economy - MilitaryBalance.ConquestEconomyLoss);

            if (!capitalFell)
            {
                return;
            }

            MunicipalityState newCapital = null;
            foreach (MunicipalityState state in GetTerritories(defender.Id))
            {
                if (newCapital == null || state.Population > newCapital.Population)
                {
                    newCapital = state;
                }
            }

            if (newCapital == null)
            {
                defender.CapitalId = null;
                result.DefenderEliminated = true;
                Diplomacy.RemoveFaction(defender.Id);
                return;
            }

            defender.CapitalId = newCapital.Id;
            newCapital.Treasury = (float)Math.Round(newCapital.Treasury + remaining, 1);
            result.DefenderNewCapitalId = newCapital.Id;
            if (defender.IsPlayer)
            {
                economy.Player = newCapital;
                economy.ResetDeltaBase();
            }
        }

        private string Describe(BattleResult result, MunicipalityState source, MunicipalityState target,
            Faction attacker, Faction defender)
        {
            string route = result.BySea ? "海路で" : string.Empty;
            string text = result.AttackerWon
                ? $"{attacker.DisplayName}が{source.Name}から{route}{target.Name}を占領"
                : $"{attacker.DisplayName}の{route}{target.Name}侵攻を{defender.DisplayName}が撃退";
            if (result.DefenderEliminated)
            {
                text += $"。{defender.DisplayName}は滅亡";
            }
            else if (result.DefenderNewCapitalId != null &&
                     economy.TryGetState(result.DefenderNewCapitalId, out MunicipalityState capital))
            {
                text += $"。{defender.DisplayName}は{capital.Name}へ移転";
            }

            return text;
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

        internal void AddNews(string text)
        {
            turnNews.Add(text);
            newsLog.Add(text);
            const int maxNews = 40;
            if (newsLog.Count > maxNews)
            {
                newsLog.RemoveRange(0, newsLog.Count - maxNews);
            }
        }

        // ----- Save and load -----

        internal IEnumerable<string> RecruitedThisTurn => recruitedThisTurn;
        internal IEnumerable<string> TrainedThisTurn => trainedThisTurn;
        internal IEnumerable<string> MovedThisTurn => movedThisTurn;

        /// <summary>
        /// Picks a new random seed and restarts the dice from it, so that playing on after saving
        /// gives the same results as loading that save. Returns the seed to store.
        /// </summary>
        internal int ReseedForSave()
        {
            int seed = random.Next();
            Reseed(seed);
            return seed;
        }

        /// <summary>Puts back the turn's progress and the news from a saved game.</summary>
        internal void RestoreTurnProgress(int seed, IEnumerable<string> recruited, IEnumerable<string> trained,
            IEnumerable<string> moved, IEnumerable<string> news, int playerTroopsAtTurnStart)
        {
            Reseed(seed);
            Refill(recruitedThisTurn, recruited);
            Refill(trainedThisTurn, trained);
            Refill(movedThisTurn, moved);
            newsLog.Clear();
            foreach (string text in news)
            {
                if (!string.IsNullOrEmpty(text))
                {
                    AddNews(text);
                }
            }

            PlayerTroopsAtTurnStart = playerTroopsAtTurnStart;
        }

        private void Refill(HashSet<string> set, IEnumerable<string> ids)
        {
            set.Clear();
            foreach (string id in ids)
            {
                if (economy.TryGetState(id, out _))
                {
                    set.Add(id);
                }
            }
        }

        private void Reseed(int seed)
        {
            random = new Random(seed);
            ai = new FactionAI(this, economy, random);
            Diplomacy.Reseed(random);
            Assist.Reseed(random);
            economy.Dice = random;
        }

        internal bool HasMovedThisTurn(string municipalityId)
        {
            return movedThisTurn.Contains(municipalityId);
        }

        // ----- Turn end -----

        /// <summary>
        /// Ends the turn: the other factions act, then every municipality collects tax and grows,
        /// then each faction pays its troops. Diplomacy comes after the battles. Returns the player's report with this turn's news.
        /// </summary>
        public TurnReport ProcessTurnEnd(int newTurn)
        {
            var before = new MunicipalitySnapshot(economy.Player);
            int troopsBefore = GetTotalTroops(PlayerFaction.Id);
            turnNews.Clear();
            // Drops the player's own invasions, which were shown when they were made.
            turnEndBattles.Clear();

            // The player has acted during the turn; now the others take theirs.
            Assist.SpinForOthers();
            ai.TakeTurns(newTurn - 1);
            Diplomacy.ProcessTurnEnd(newTurn);
            Assist.OfferToPlayer();

            MunicipalitySnapshot reportBase = economy.Player.Id == before.Id ? before : new MunicipalitySnapshot(economy.Player);
            TurnReport report = economy.ProcessTurnEnd(newTurn, reportBase);
            report.Upkeep = PayUpkeep();

            report.News.AddRange(turnNews);

            recruitedThisTurn.Clear();
            trainedThisTurn.Clear();
            movedThisTurn.Clear();
            PlayerTroopsAtTurnStart = troopsBefore;
            return report;
        }

        /// <summary>Pays every faction's troops. Unpaid troops partly desert. Returns the player's upkeep.</summary>
        private float PayUpkeep()
        {
            float playerUpkeep = 0.0f;
            foreach (Faction faction in factions)
            {
                MunicipalityState capital = GetCapital(faction.Id);
                if (capital == null)
                {
                    continue;
                }

                float upkeep = (float)Math.Round(GetUpkeep(faction.Id), 1);
                capital.Treasury = (float)Math.Round(capital.Treasury - upkeep, 1);
                if (faction.IsPlayer)
                {
                    playerUpkeep = upkeep;
                }

                if (capital.Treasury < 0.0f)
                {
                    capital.Treasury = 0.0f;
                    foreach (MunicipalityState territory in GetTerritories(faction.Id))
                    {
                        territory.Troops -= (int)Math.Ceiling(territory.Troops * MilitaryBalance.DesertionRate);
                    }

                    if (faction.IsPlayer)
                    {
                        AddNews("資金不足で兵の一部が離脱しました");
                    }
                }
            }

            return playerUpkeep;
        }

        private MunicipalityState GetTreasuryHolder(MunicipalityState state)
        {
            return GetCapital(state.OwnerId) ?? state;
        }
    }
}
