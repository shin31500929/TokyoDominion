using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Events;
using TokyoDominion.Intrigue;
using TokyoDominion.Municipality;
using TokyoDominion.Roulette;

namespace TokyoDominion.Military
{
    /// <summary>
    /// Factions, territories and troops: raising troops (部隊編成), training and moving them. The rules of
    /// invasions are in MilitarySystem.Invasion.cs, those of holding many territories in
    /// MilitarySystem.Empire.cs, raising troops everywhere at once in MilitarySystem.Recruit.cs, and the
    /// roulette for the last allies in MilitarySystem.Union.cs. The other factions are run by
    /// <see cref="FactionAI"/> at the end of each turn.
    /// </summary>
    public sealed partial class MilitarySystem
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
        private readonly List<CollapseResult> turnEndCollapses = new List<CollapseResult>();
        private FactionAI ai;

        public MilitarySystem(EconomySystem economy, MunicipalityAdjacency adjacency, int seed)
        {
            this.economy = economy ?? throw new ArgumentNullException(nameof(economy));
            this.adjacency = adjacency;
            Diplomacy = new DiplomacySystem(this, economy);
            Assist = new AssistSystem(this, economy);
            Intrigue = new IntrigueSystem(this);
            Events = new ChoiceEventSystem(this);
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

        /// <summary>Intrigues (調略) between the factions.</summary>
        public IntrigueSystem Intrigue { get; }

        /// <summary>Events that ask the player to decide (選択イベント).</summary>
        public ChoiceEventSystem Events { get; }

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

        /// <summary>Empires that fell apart when the last turn was settled, after its battles. Not saved.</summary>
        public IReadOnlyList<CollapseResult> TurnEndCollapses => turnEndCollapses;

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
                    total += state.Troops * MilitaryBalance.TroopQuality(state);
                }
            }

            return total * (1.0f + GetAbility(factionId, LocalAbilityKind.Strength));
        }

        /// <summary>
        /// The size of the local ability (特殊能力) of the faction's capital if it is of this kind, or else 0.
        /// </summary>
        public float GetAbility(string factionId, LocalAbilityKind kind)
        {
            return LocalBalance.AbilityAmount(GetCapital(factionId), kind);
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

        /// <summary>The annual budget (億円) of all the faction's territories.</summary>
        public float GetBudget(string factionId)
        {
            float total = 0.0f;
            foreach (MunicipalityState state in economy.AllStates)
            {
                if (state.OwnerId == factionId)
                {
                    total += state.Revenue;
                }
            }

            return total;
        }

        /// <summary>The troops that all the faction's territories can keep.</summary>
        public int GetTroopCap(string factionId)
        {
            int total = 0;
            foreach (MunicipalityState state in economy.AllStates)
            {
                if (state.OwnerId == factionId)
                {
                    total += MilitaryBalance.TroopCap(state);
                }
            }

            return total;
        }

        /// <summary>Budget (億円 a year) behind each troop the faction can keep; soldiers' pay follows it.</summary>
        public float GetBudgetPerTroop(string factionId)
        {
            return MilitaryBalance.BudgetPerTroop(GetBudget(factionId), GetTroopCap(factionId));
        }

        /// <summary>Monthly troop upkeep of a faction, in 億円.</summary>
        public float GetUpkeep(string factionId)
        {
            return GetTotalTroops(factionId) * MilitaryBalance.UpkeepPerSoldier(GetBudgetPerTroop(factionId));
        }

        /// <summary>Cost (億円) of the next 部隊編成 in a territory, with extra money.</summary>
        public float GetRecruitCost(MunicipalityState territory, int boost = 0)
        {
            float budgetPerTroop = GetBudgetPerTroop(territory.OwnerId) *
                                   (1.0f - GetAbility(territory.OwnerId, LocalAbilityKind.RecruitCost));
            return RouletteBalance.BoostedCost(
                MilitaryBalance.RecruitCost(MilitaryBalance.RecruitAmount(territory), budgetPerTroop), boost);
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

        /// <summary>True while an intrigue weakens the faction's defence.</summary>
        public bool IsDisrupted(Faction faction)
        {
            return faction != null && faction.DisruptedUntilTurn > Diplomacy.CurrentTurn;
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
        /// territory per turn. Returns false when it cannot be tried; a 小成功 raises fewer, a failure nobody.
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

            roll = RouletteRoll.SpinWithPartial(random, RouletteBalance.BoostedChance(RouletteBalance.RecruitChance, boost));
            raised = RouletteBalance.Achieved(MilitaryBalance.RecruitAmount(territory), roll);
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
        /// troops fight. Returns false when it cannot be tried; a 小成功 gains less, a failure nothing.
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
            roll = RouletteRoll.SpinWithPartial(random, RouletteBalance.BoostedChance(RouletteBalance.TrainingChance, boost));
            float before = territory.Military;
            territory.Military = MunicipalityState.Clamp(
                before + EconomyBalance.PolicyGain(MilitaryBalance.TrainingGain, before) *
                RouletteBalance.EffectShare(roll));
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
            Intrigue.Reseed(random);
            Events.Reseed(random);
            economy.Dice = random;
        }

        internal bool HasMovedThisTurn(string municipalityId)
        {
            return movedThisTurn.Contains(municipalityId);
        }

        // ----- Turn end -----

        /// <summary>
        /// Ends the turn: the other factions act, then every municipality collects tax and grows,
        /// then each faction pays its troops and the cost of governing its territories. Diplomacy comes
        /// after the battles. Returns the player's report with this turn's news.
        /// </summary>
        public TurnReport ProcessTurnEnd(int newTurn)
        {
            var before = new MunicipalitySnapshot(economy.Player);
            int troopsBefore = GetTotalTroops(PlayerFaction.Id);
            turnNews.Clear();
            // Drops the player's own invasions, which were shown when they were made.
            turnEndBattles.Clear();
            turnEndCollapses.Clear();
            PendingInvasion = null;

            // The player has acted during the turn; now the others take theirs.
            Assist.SpinForOthers();
            List<string> nearbyEvents = Events.ResolveForOthers(newTurn - 1);
            ai.TakeTurns(newTurn - 1);
            Diplomacy.ProcessTurnEnd(newTurn);
            Intrigue.ProcessTurnEnd();
            Assist.OfferToPlayer();

            MunicipalitySnapshot reportBase = economy.Player.Id == before.Id ? before : new MunicipalitySnapshot(economy.Player);
            TurnReport report = economy.ProcessTurnEnd(newTurn, reportBase);
            report.Upkeep = PayUpkeep();
            report.GoverningLosses = PayGoverningCosts();
            report.RecoveredTroops = RecoverTroops();

            report.News.AddRange(turnNews);
            report.NearbyEvents.AddRange(nearbyEvents);

            recruitedThisTurn.Clear();
            trainedThisTurn.Clear();
            movedThisTurn.Clear();
            PlayerTroopsAtTurnStart = troopsBefore;
            Events.OfferToPlayer(newTurn);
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

                    CollapseResult collapse = CollapseIfTooWeak(faction);
                    if (collapse != null)
                    {
                        turnEndCollapses.Add(collapse);
                        AddNews(DescribeCollapse(collapse));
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
