using System;
using System.Collections.Generic;
using TokyoDominion.Economy;
using TokyoDominion.Military;

namespace TokyoDominion.Roulette
{
    /// <summary>What a spin of the special assist roulette gave.</summary>
    public sealed class AssistResult
    {
        internal AssistResult(int slot, AssistDefinition assist, string effect)
        {
            Slot = slot;
            Assist = assist;
            Effect = effect;
        }

        /// <summary>Where the wheel stopped, counted clockwise from the top.</summary>
        public int Slot { get; }
        public AssistDefinition Assist { get; }

        /// <summary>What changed, e.g. "兵力 +809人".</summary>
        public string Effect { get; }
    }

    /// <summary>
    /// The special assist roulette (特別アシスト). Every turn each faction may get a spin; the weaker
    /// it is, the more strong assists are on its wheel. The player spins on screen, the others at once.
    /// </summary>
    public sealed class AssistSystem
    {
        private readonly MilitarySystem military;
        private readonly EconomySystem economy;
        private readonly HashSet<string> spunThisTurn = new HashSet<string>(StringComparer.Ordinal);
        private Random random;

        internal AssistSystem(MilitarySystem military, EconomySystem economy)
        {
            this.military = military;
            this.economy = economy;
        }

        /// <summary>True while the player has a spin waiting.</summary>
        public bool IsPlayerSpinPending { get; internal set; }

        public static string GetTierLabel(StrengthTier tier)
        {
            switch (tier)
            {
                case StrengthTier.VeryWeak: return "とても弱い";
                case StrengthTier.Weak: return "弱い";
                case StrengthTier.Average: return "ふつう";
                default: return "強い";
            }
        }

        /// <summary>
        /// Compares the troops a faction's territories can keep with the average living faction.
        /// The cap is used, not the troops at hand, so disbanding an army does not win better assists.
        /// </summary>
        public StrengthTier GetTier(string factionId)
        {
            int total = 0;
            int own = 0;
            foreach (MunicipalityState state in economy.AllStates)
            {
                int cap = MilitaryBalance.TroopCap(state);
                total += cap;
                if (state.OwnerId == factionId)
                {
                    own += cap;
                }
            }

            int living = 0;
            foreach (Faction faction in military.Factions)
            {
                living += faction.IsAlive ? 1 : 0;
            }

            float share = (float)own * living / Math.Max(1, total);
            if (share < RouletteBalance.VeryWeakShare)
            {
                return StrengthTier.VeryWeak;
            }

            if (share < RouletteBalance.WeakShare)
            {
                return StrengthTier.Weak;
            }

            return share < RouletteBalance.AverageShare ? StrengthTier.Average : StrengthTier.Strong;
        }

        /// <summary>The faction's wheel this turn.</summary>
        public IReadOnlyList<AssistDefinition> GetWheel(string factionId)
        {
            return AssistCatalog.BuildWheel(GetTier(factionId), military.Diplomacy.CurrentTurn);
        }

        /// <summary>Uses the player's waiting spin. False when there is none.</summary>
        public bool TrySpin(out AssistResult result)
        {
            if (!IsPlayerSpinPending || !military.PlayerFaction.IsAlive)
            {
                result = null;
                return false;
            }

            IsPlayerSpinPending = false;
            result = Spin(military.PlayerFaction);
            return true;
        }

        /// <summary>The other factions' spins, before they act.</summary>
        internal void SpinForOthers()
        {
            spunThisTurn.Clear();
            foreach (Faction faction in military.Factions)
            {
                if (!faction.IsAlive || faction.IsPlayer ||
                    random.NextDouble() >= RouletteBalance.AssistChance(GetTier(faction.Id)))
                {
                    continue;
                }

                spunThisTurn.Add(faction.Id);
                AssistResult result = Spin(faction);
                if (result.Assist.Grade == AssistGrade.Large)
                {
                    military.AddNews($"{faction.DisplayName}に特別アシスト「{result.Assist.Name}」");
                }
            }
        }

        /// <summary>Whether another faction had a spin in the turn that is being settled.</summary>
        internal bool HasSpunThisTurn(string factionId)
        {
            return spunThisTurn.Contains(factionId);
        }

        /// <summary>Decides whether the player gets a spin in the turn that begins.</summary>
        internal void OfferToPlayer()
        {
            if (military.PlayerFaction.IsAlive &&
                random.NextDouble() < RouletteBalance.AssistChance(GetTier(military.PlayerFaction.Id)))
            {
                IsPlayerSpinPending = true;
            }
        }

        internal void Reseed(Random newRandom)
        {
            random = newRandom;
        }

        private AssistResult Spin(Faction faction)
        {
            IReadOnlyList<AssistDefinition> wheel = GetWheel(faction.Id);
            int slot = random.Next(wheel.Count);
            return new AssistResult(slot, wheel[slot], Apply(faction, wheel[slot]));
        }

        private string Apply(Faction faction, AssistDefinition assist)
        {
            MunicipalityState capital = military.GetCapital(faction.Id);
            int until = military.Diplomacy.CurrentTurn + assist.Turns;
            switch (assist.Kind)
            {
                case AssistKind.Money:
                    float budget = 0.0f;
                    foreach (MunicipalityState territory in military.GetTerritories(faction.Id))
                    {
                        budget += territory.Revenue;
                    }

                    float money = Math.Max(0.1f, (float)Math.Round(budget * assist.Amount, 1));
                    capital.Treasury = (float)Math.Round(capital.Treasury + money, 1);
                    return $"資金 +{money:N1}億円";

                case AssistKind.Troops:
                    int troops = (int)Math.Round(Math.Max(MilitaryBalance.TroopCap(capital) * assist.Amount,
                        AverageTroopCap() * assist.AverageShare));
                    capital.Troops += troops;
                    return $"{capital.Name}の兵力 +{troops:N0}人";

                case AssistKind.Training:
                    float training = capital.Military;
                    capital.Military = MunicipalityState.Clamp(training + assist.Amount);
                    return $"{capital.Name}の練度 +{capital.Military - training:0.0}";

                case AssistKind.Stability:
                    float stability = capital.Stability;
                    capital.Stability = MunicipalityState.Clamp(stability + assist.Amount);
                    return $"{capital.Name}の安定 +{capital.Stability - stability:0.0}";

                case AssistKind.Guard:
                    // A weaker guard never replaces a stronger one that still holds.
                    if (!military.IsGuarded(faction) || assist.Amount >= faction.GuardFactor)
                    {
                        faction.GuardFactor = assist.Amount;
                        faction.GuardUntilTurn = until;
                    }

                    return $"{assist.Turns}か月間、全領土の防御力が{assist.Amount:0.0}倍";

                case AssistKind.Truce:
                    faction.TruceUntilTurn = Math.Max(faction.TruceUntilTurn, until);
                    return $"{assist.Turns}か月間、侵攻されない（自分から侵攻すると終了）";

                default:
                    return "今回は何も起こりませんでした";
            }
        }

        private float AverageTroopCap()
        {
            float total = 0.0f;
            foreach (MunicipalityState state in economy.AllStates)
            {
                total += MilitaryBalance.TroopCap(state);
            }

            return total / Math.Max(1, economy.AllStates.Count);
        }
    }
}
