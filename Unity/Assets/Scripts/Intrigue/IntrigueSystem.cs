using System;
using System.Collections.Generic;
using TokyoDominion.Diplomacy;
using TokyoDominion.Economy;
using TokyoDominion.Military;
using TokyoDominion.Roulette;

namespace TokyoDominion.Intrigue
{
    /// <summary>
    /// Intrigues (調略): a faction spends money to weaken a neighbour without a battle, by breaking its
    /// alliance, winning over its troops or disrupting its defence. A failed one comes to light and costs
    /// trust. The same rules hold for the player and the others, whose choices are in
    /// <see cref="FactionAI"/>.
    /// </summary>
    public sealed class IntrigueSystem
    {
        private readonly MilitarySystem military;
        private readonly EconomySystem economy;
        private Random random;

        internal IntrigueSystem(MilitarySystem military, EconomySystem economy)
        {
            this.military = military;
            this.economy = economy;
        }

        /// <summary>Intrigues the player has tried this turn.</summary>
        public int Used { get; private set; }
        public int Left => Math.Max(0, IntrigueBalance.IntriguesPerTurn - Used);

        private Faction Player => military.PlayerFaction;
        private int CurrentTurn => military.Diplomacy.CurrentTurn;

        public static string GetLabel(IntrigueKind kind)
        {
            switch (kind)
            {
                case IntrigueKind.Estrange: return "離間工作";
                case IntrigueKind.Defection: return "寝返り工作";
                default: return "かく乱工作";
            }
        }

        /// <summary>Why no intrigue at all is possible against a faction now, or null when one may be.</summary>
        public string GetTargetBlocker(string plotterId, string targetId)
        {
            if (plotterId == targetId || !military.TryGetFaction(targetId, out Faction target) || !target.IsAlive ||
                !military.TryGetFaction(plotterId, out Faction plotter) || !plotter.IsAlive)
            {
                return "相手が見つかりません";
            }

            switch (military.Diplomacy.GetPact(plotterId, targetId))
            {
                case PactKind.Alliance: return "同盟中です";
                case PactKind.NonAggression: return "不可侵条約中です";
            }

            if (!military.Diplomacy.AreBordering(plotterId, targetId))
            {
                return "隣接していません";
            }

            int waryUntil = military.Diplomacy.GetRelation(plotterId, targetId)?.GetWaryUntilTurn(targetId) ?? 0;
            return waryUntil > CurrentTurn ? $"警戒中（あと{waryUntil - CurrentTurn}か月）" : null;
        }

        /// <summary>Why a faction cannot try this intrigue now, or null when it can.</summary>
        public string GetBlocker(string plotterId, string targetId, IntrigueKind kind, int boost = 0)
        {
            string blocker = GetTargetBlocker(plotterId, targetId);
            if (blocker != null)
            {
                return blocker;
            }

            if (plotterId == Player.Id && Left <= 0)
            {
                return "実行済み";
            }

            if (kind == IntrigueKind.Estrange && FindAllyToEstrange(targetId) == null)
            {
                return "同盟相手がいません";
            }

            if (kind == IntrigueKind.Defection && GetDefectors(plotterId, targetId) <= 0)
            {
                return "誘える兵がいません";
            }

            return military.GetTreasury(plotterId) + 0.0001f < GetCost(plotterId, kind, boost)
                ? "資金が足りません"
                : null;
        }

        /// <summary>Cost (億円) of an intrigue with extra money.</summary>
        public float GetCost(string plotterId, IntrigueKind kind, int boost = 0)
        {
            float budget = 0.0f;
            foreach (MunicipalityState territory in military.GetTerritories(plotterId))
            {
                budget += territory.Revenue;
            }

            return RouletteBalance.BoostedCost(
                Math.Max(0.1f, (float)Math.Round(budget * IntrigueBalance.CostRate(kind), 1)), boost);
        }

        /// <summary>The ally that an estrangement would take from a faction: its strongest. Null for none.</summary>
        public Faction FindAllyToEstrange(string targetId)
        {
            Faction best = null;
            float bestStrength = -1.0f;
            foreach (Faction ally in military.Diplomacy.GetPartners(targetId, PactKind.Alliance))
            {
                float strength = military.GetStrength(ally.Id);
                if (strength > bestStrength)
                {
                    best = ally;
                    bestStrength = strength;
                }
            }

            return best;
        }

        /// <summary>Troops that would change sides.</summary>
        public int GetDefectors(string plotterId, string targetId)
        {
            float rate = GetDefectionRate(plotterId, targetId);
            int total = 0;
            foreach (MunicipalityState territory in military.GetTerritories(targetId))
            {
                total += Defectors(territory, rate);
            }

            return total;
        }

        private float GetDefectionRate(string plotterId, string targetId)
        {
            int cap = 0;
            foreach (MunicipalityState territory in military.GetTerritories(plotterId))
            {
                cap += MilitaryBalance.TroopCap(territory);
            }

            return Math.Min(IntrigueBalance.DefectionShare,
                cap * IntrigueBalance.MaxDefectionCapShare / Math.Max(1, military.GetTotalTroops(targetId)));
        }

        private static int Defectors(MunicipalityState territory, float rate)
        {
            return (int)Math.Round(territory.Troops * rate);
        }

        /// <summary>The chance of success before any extra money, and why.</summary>
        public AcceptanceEstimate Estimate(string plotterId, string targetId, IntrigueKind kind)
        {
            var factors = new List<AcceptanceFactor>();
            MunicipalityState own = military.GetCapital(plotterId);
            MunicipalityState capital = military.GetCapital(targetId);
            if (own == null || capital == null || !military.TryGetFaction(targetId, out Faction target))
            {
                return new AcceptanceEstimate(0.0f, factors);
            }

            float diplomacy = (own.Diplomacy - DiplomacyBalance.DiplomacyMiddle) * IntrigueBalance.DiplomacyWeight;
            factors.Add(new AcceptanceFactor("外交力", Math.Max(-IntrigueBalance.MaxDiplomacyBonus,
                Math.Min(IntrigueBalance.MaxDiplomacyBonus, diplomacy))));
            switch (kind)
            {
                case IntrigueKind.Estrange:
                    factors.Add(new AcceptanceFactor("相手の信用の低さ",
                        (DiplomacyBalance.MaxTrust - target.Trust) * IntrigueBalance.EstrangeTrustWeight));
                    break;
                case IntrigueKind.Defection:
                    factors.Add(new AcceptanceFactor("相手の安定", RatingPoints(capital.Stability)));
                    break;
                default:
                    factors.Add(new AcceptanceFactor("相手の治安", RatingPoints(capital.Security)));
                    break;
            }

            factors.RemoveAll(factor => Math.Abs(factor.Points) < 0.5f);
            float total = IntrigueBalance.BaseChance(kind);
            foreach (AcceptanceFactor factor in factors)
            {
                total += factor.Points;
            }

            return new AcceptanceEstimate(RouletteBalance.BoostedChance(
                Math.Max(IntrigueBalance.MinChance, total) / 100.0f, 0), factors);
        }

        private static float RatingPoints(float rating)
        {
            return (IntrigueBalance.RatingMiddle - rating) * IntrigueBalance.RatingWeight;
        }

        /// <summary>The player's intrigue. Returns false when it cannot be tried.</summary>
        public bool TryCarryOut(string targetId, IntrigueKind kind, int boost, out IntrigueResult result,
            out string error)
        {
            error = GetBlocker(Player.Id, targetId, kind, boost);
            if (error != null)
            {
                result = null;
                return false;
            }

            Used++;
            result = CarryOut(Player.Id, targetId, kind, boost);
            return true;
        }

        /// <summary>
        /// Pays for an intrigue that nothing blocks and spins its roulette. After a failure the target is
        /// on its guard against the plotter for a while.
        /// </summary>
        internal IntrigueResult CarryOut(string plotterId, string targetId, IntrigueKind kind, int boost)
        {
            military.TryGetFaction(plotterId, out Faction plotter);
            military.TryGetFaction(targetId, out Faction target);
            float chance = RouletteBalance.BoostedChance(Estimate(plotterId, targetId, kind).Chance, boost);
            MunicipalityState capital = military.GetCapital(plotterId);
            capital.Treasury = (float)Math.Round(capital.Treasury - GetCost(plotterId, kind, boost), 1);

            var result = new IntrigueResult(kind, RouletteRoll.Spin(random, chance));
            if (!result.Roll.Success)
            {
                result.TrustLoss = Math.Min(plotter.Trust, IntrigueBalance.FailureTrustLoss);
                plotter.Trust -= result.TrustLoss;
                military.Diplomacy.ExposePlot(plotterId, targetId, IntrigueBalance.WaryTurns,
                    IntrigueBalance.FailureTalksCooldownTurns);
                Report(plotter, target, $"{plotter.DisplayName}の{target.DisplayName}への{GetLabel(kind)}が発覚");
                return result;
            }

            switch (kind)
            {
                case IntrigueKind.Estrange:
                    Faction ally = FindAllyToEstrange(targetId);
                    result.LostAllyId = ally.Id;
                    military.Diplomacy.EstrangeAllies(targetId, ally.Id);
                    // The end of an alliance is news, like its beginning.
                    military.AddNews($"{plotter.DisplayName}の離間工作で{target.DisplayName}と{ally.DisplayName}の同盟が決裂");
                    break;
                case IntrigueKind.Defection:
                    result.Defectors = TakeDefectors(plotterId, targetId);
                    capital.Troops += result.Defectors;
                    Report(plotter, target,
                        $"{target.DisplayName}の兵{result.Defectors:N0}人が{plotter.DisplayName}に寝返り");
                    break;
                default:
                    target.DisruptedUntilTurn = CurrentTurn + IntrigueBalance.DisruptTurns;
                    Report(plotter, target, $"{plotter.DisplayName}のかく乱で{target.DisplayName}の守りが弱体化");
                    break;
            }

            return result;
        }

        /// <summary>Intrigues are too common to report those between two others.</summary>
        private void Report(Faction plotter, Faction target, string text)
        {
            if (plotter.IsPlayer || target.IsPlayer)
            {
                military.AddNews(text);
            }
        }

        private int TakeDefectors(string plotterId, string targetId)
        {
            float rate = GetDefectionRate(plotterId, targetId);
            int total = 0;
            foreach (MunicipalityState territory in military.GetTerritories(targetId))
            {
                int defectors = Defectors(territory, rate);
                territory.Troops -= defectors;
                total += defectors;
            }

            return total;
        }

        // ----- Turn end, save and load -----

        internal void ProcessTurnEnd()
        {
            Used = 0;
        }

        internal void Restore(int used)
        {
            Used = Math.Max(0, used);
        }

        internal void Reseed(Random newRandom)
        {
            random = newRandom;
        }
    }
}
