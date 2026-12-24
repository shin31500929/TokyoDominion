using System;
using TokyoDominion.Economy;

namespace TokyoDominion.Military
{
    /// <summary>
    /// The numbers that tune the military rules. Troops are raised from the population aged 15-64
    /// (2020 census) and paid for from the same money as policies (億円), so the economy decides how
    /// large an army a faction can keep.
    /// </summary>
    public static class MilitaryBalance
    {
        /// <summary>
        /// Troops a municipality can keep per square root of its population aged 15-64. The square
        /// root keeps larger places stronger while letting a small town hold out against a ward
        /// 100 times its size (with a straight share it would have no chance at all).
        /// </summary>
        public const float TroopsPerSqrtWorkingAge = 10.0f;

        /// <summary>The smallest villages can still keep this many troops.</summary>
        public const int MinTroopCap = 50;

        /// <summary>Troops at the start of the game, as a share of the cap.</summary>
        public const float StartingTroopShare = 0.4f;

        /// <summary>Troops raised by one 部隊編成, as a share of the cap.</summary>
        public const float RecruitShare = 0.25f;

        /// <summary>
        /// Cost of one 部隊編成 as a share of the annual budget, like a policy. A faction's soldiers
        /// all cost the same, from its total budget per troop it can keep, so a village pays as
        /// much of its budget for its army as a ward does.
        /// </summary>
        public const float RecruitCostRate = 0.04f;

        /// <summary>Monthly upkeep of a full army as a share of the annual budget (about 20% of income).</summary>
        public const float UpkeepRate = 0.006f;

        /// <summary>Cost of 軍事訓練 as a share of the annual budget, and the training it adds at 50.</summary>
        public const float TrainingCostRate = 0.04f;
        public const float TrainingGain = 3.0f;

        /// <summary>Defenders fight from their own streets and buildings.</summary>
        public const float DefenseBonus = 1.2f;

        /// <summary>A faction's capital is defended harder still: its government and reserves are there.</summary>
        public const float CapitalDefenseFactor = 1.2f;

        // ----- A player who started as a town or village (町村). The other factions do not get these: with
        // them the wards and cities that a player may start as would hardly survive. -----

        /// <summary>地の利: mountains and islands. Its towns and villages defend this many times as well.</summary>
        public const float HomeGroundFactor = 2.0f;

        /// <summary>
        /// 奇襲: an enemy at least this many times stronger is caught by surprise, so its other
        /// territories send no help.
        /// </summary>
        public const float SurpriseStrengthRatio = 1.2f;

        /// <summary>Landing from the sea is harder than crossing a land border.</summary>
        public const float SeaAttackFactor = 0.75f;

        /// <summary>Battle luck: each side's strength varies by up to this share.</summary>
        public const float LuckSpread = 0.08f;

        /// <summary>Share of a territory's troops sent in an invasion. The rest stay as a garrison.</summary>
        public const float AttackShare = 0.8f;

        /// <summary>
        /// Share of each other territory's troops that joins an attack or a defence. With it a battle
        /// is between whole factions, as it has to be when the winner takes everything.
        /// </summary>
        public const float SupportShare = 0.5f;

        /// <summary>The winner loses this share of the loser's strength, so an even battle costs the most.</summary>
        public const float WinnerLossRate = 0.25f;

        /// <summary>Losses of an attacker that is beaten back.</summary>
        public const float BeatenAttackerLossRate = 0.6f;

        /// <summary>Losses of an attacker that turns back before the battle (撤退).</summary>
        public const float RetreatLossRate = 0.05f;

        /// <summary>Share of the troops in a beaten faction's other territories that joins the winner.</summary>
        public const float SurrenderShare = 0.5f;

        // ----- Coalition (連合軍): a neighbour that fears the attacker joins the defender -----

        public const float CoalitionBaseChance = 0.15f;
        public const float CoalitionChancePerTerritory = 0.05f;

        /// <summary>Added when the attacker is this many times stronger: nobody likes to see the weak swallowed.</summary>
        public const float CoalitionUnderdogRatio = 3.0f;
        public const float CoalitionUnderdogChance = 0.25f;
        public const float CoalitionMaxChance = 0.6f;

        /// <summary>Share of its whole strength that the neighbour brings.</summary>
        public const float CoalitionSupportShare = 0.35f;

        // ----- Counterattack (反撃) after a failed invasion -----

        /// <summary>The chance follows both sides' remaining strength, within these limits.</summary>
        public const float CounterMinChance = 0.1f;
        public const float CounterMaxChance = 0.6f;

        /// <summary>Losses of all the attacker's territories when the counterattack succeeds.</summary>
        public const float CounterLossRate = 0.25f;

        /// <summary>Share of the defending territory's troops that occupies the land it takes.</summary>
        public const float CounterOccupyShare = 0.3f;

        // ----- Holding an empire -----

        /// <summary>
        /// 統治コスト: share of its troops a faction loses every turn for each territory beyond the first,
        /// up to a limit that still lets a well-run faction unite Tokyo.
        /// </summary>
        public const float GoverningRate = 0.03f;
        public const float MaxGoverningRate = 0.12f;

        /// <summary>
        /// 帝国崩壊: an empire falls apart when a failed invasion or unpaid soldiers leave it less than this
        /// share of the troops it can keep. Losses are shares, so troops never reach zero by themselves.
        /// </summary>
        public const float CollapseTroopShare = 0.25f;

        /// <summary>Share of the cap that the home municipality and those that break away have afterwards.</summary>
        public const float CollapseHomeTroopShare = 0.4f;
        public const float FreedTroopShare = 0.3f;

        /// <summary>Money of a municipality that breaks away, as a share of its annual budget.</summary>
        public const float FreedTreasuryRate = 0.05f;

        /// <summary>Nobody invades the pieces of a fallen empire for this long, unless they attack first.</summary>
        public const int CollapseTruceTurns = 4;

        /// <summary>Share of a beaten faction's money that the winner takes.</summary>
        public const float PlunderRate = 0.5f;

        /// <summary>Rating loss of a conquered territory: unrest and damage.</summary>
        public const float ConquestStabilityLoss = 15.0f;
        public const float ConquestEconomyLoss = 5.0f;

        /// <summary>Share of troops that leave when their faction cannot pay them.</summary>
        public const float DesertionRate = 0.1f;

        /// <summary>The other factions start invading from this turn, so the player has time to prepare.</summary>
        public const int AiInvasionStartTurn = 4;

        /// <summary>
        /// The other factions leave the player alone for the first year, so that a small
        /// municipality has time to raise troops before its large neighbours turn on it.
        /// </summary>
        public const int AiAttackPlayerStartTurn = 13;

        /// <summary>The other factions turn back when the event and a coalition leave them less chance than this.</summary>
        public const float AiRetreatChance = 0.4f;

        /// <summary>The other factions only attack when they expect at least this much advantage.</summary>
        public const float AiAttackMargin = 1.4f;

        /// <summary>Advantage beyond this makes a target no more attractive: it is as good as won.</summary>
        public const float AiSafeAdvantage = 1.6f;

        /// <summary>
        /// The other factions pass up a target smaller than this share of their own size the more often the
        /// smaller it is, down to the chance below. It gives towns and villages time to grow.
        /// </summary>
        public const float AiWorthwhileShare = 0.5f;
        public const float AiMinorTargetChance = 0.1f;

        /// <summary>Chance that a faction with a good target attacks in a turn.</summary>
        public const float AiAggression = 0.35f;

        /// <summary>The other factions keep this many months of upkeep in reserve before spending.</summary>
        public const float AiReserveMonths = 3.0f;

        public static int TroopCap(MunicipalityState state)
        {
            return TroopCap(state.WorkingAgePopulation);
        }

        public static int TroopCap(double workingAgePopulation)
        {
            double pool = Math.Sqrt(Math.Max(0.0, workingAgePopulation));
            return Math.Max(MinTroopCap, (int)Math.Round(pool * TroopsPerSqrtWorkingAge));
        }

        /// <summary>Budget (億円 a year) behind each troop a faction can keep.</summary>
        public static float BudgetPerTroop(float totalRevenue, int totalCap)
        {
            return totalCap > 0 ? totalRevenue / totalCap : 0.0f;
        }

        /// <summary>Cost of raising one soldier, in 億円.</summary>
        public static float RecruitCostPerSoldier(float budgetPerTroop)
        {
            return budgetPerTroop * RecruitCostRate / RecruitShare;
        }

        /// <summary>Monthly upkeep of one soldier, in 億円.</summary>
        public static float UpkeepPerSoldier(float budgetPerTroop)
        {
            return budgetPerTroop * UpkeepRate;
        }

        /// <summary>How well troops fight, from the military rating: 0.6 at 0, 1.0 at 50, 1.4 at 100.</summary>
        public static float Quality(float military)
        {
            return 0.6f + 0.8f * military / 100.0f;
        }

        /// <summary>How well a territory's troops fight: its training and a running local policy.</summary>
        public static float TroopQuality(MunicipalityState territory)
        {
            return Quality(territory.Military) * (1.0f + territory.LocalStrengthBonus);
        }

        public static int RecruitAmount(MunicipalityState state)
        {
            int cap = TroopCap(state);
            int batch = Math.Max(1, (int)Math.Round(cap * RecruitShare));
            return Math.Max(0, Math.Min(batch, cap - state.Troops));
        }

        public static float RecruitCost(int soldiers, float budgetPerTroop)
        {
            return Math.Max(0.1f, (float)Math.Round(soldiers * RecruitCostPerSoldier(budgetPerTroop), 1));
        }

        public static float TrainingCost(MunicipalityState state)
        {
            return Math.Max(0.1f, (float)Math.Round(state.Revenue * TrainingCostRate, 1));
        }

        public static int AttackForce(MunicipalityState source)
        {
            return (int)Math.Floor(source.Troops * AttackShare);
        }

        /// <summary>Troops a territory sends to help another one of its faction in battle.</summary>
        public static int SupportForce(MunicipalityState territory)
        {
            return (int)Math.Floor(territory.Troops * SupportShare);
        }

        /// <summary>Share of its troops that a faction with this many territories loses every turn.</summary>
        public static float GoverningCost(int territories)
        {
            return Math.Min(MaxGoverningRate, Math.Max(0, territories - 1) * GoverningRate);
        }

        public static float AttackStrength(int troops, MunicipalityState source, bool bySea)
        {
            return troops * TroopQuality(source) * (bySea ? SeaAttackFactor : 1.0f);
        }

        public static float DefenseStrength(MunicipalityState target, bool isCapital)
        {
            // A territory with no troops left still puts up a little resistance.
            return Math.Max(1, target.Troops) * TroopQuality(target) * DefenseBonus *
                   (isCapital ? CapitalDefenseFactor : 1.0f);
        }

        /// <summary>A rough difficulty for starting as this municipality, from the troops it can keep.</summary>
        public static string GetDifficultyLabel(int troopCap)
        {
            if (troopCap >= 5000)
            {
                return "やさしい";
            }

            if (troopCap >= 3000)
            {
                return "ふつう";
            }

            return troopCap >= 1500 ? "むずかしい" : "とてもむずかしい";
        }

        /// <summary>
        /// Chance that the attack wins, with both sides' luck spread evenly: the share of a grid of
        /// luck values in which the attacker is stronger.
        /// </summary>
        public static float WinChance(float attack, float defense)
        {
            const int steps = 20;
            int wins = 0;
            int total = 0;
            for (int a = 0; a <= steps; a++)
            {
                float attackLuck = 1.0f - LuckSpread + 2.0f * LuckSpread * a / steps;
                for (int d = 0; d <= steps; d++)
                {
                    float defenseLuck = 1.0f - LuckSpread + 2.0f * LuckSpread * d / steps;
                    if (attack * attackLuck > defense * defenseLuck)
                    {
                        wins++;
                    }

                    total++;
                }
            }

            return (float)wins / total;
        }
    }
}
