using TokyoDominion.Roulette;

namespace TokyoDominion.Military
{
    /// <summary>What happened in one invasion.</summary>
    public sealed class BattleResult
    {
        public string AttackerFactionId { get; internal set; }
        public string DefenderFactionId { get; internal set; }
        public string SourceId { get; internal set; }
        public string TargetId { get; internal set; }
        public bool BySea { get; internal set; }
        public int AttackingTroops { get; internal set; }
        public int DefendingTroops { get; internal set; }
        public int AttackerLosses { get; internal set; }
        public int DefenderLosses { get; internal set; }
        public bool AttackerWon { get; internal set; }

        /// <summary>
        /// Both sides' 戦闘力 in this battle, before the fight and with what was left of it after. The
        /// defender's counts its bonuses and its allies' help.
        /// </summary>
        public float AttackStrength { get; internal set; }
        public float AttackStrengthLeft { get; internal set; }
        public float DefenseStrength { get; internal set; }
        public float DefenseStrengthLeft { get; internal set; }

        /// <summary>The part of the defence that came from the defender's allies.</summary>
        public float AllySupport { get; internal set; }

        /// <summary>The whole 戦闘力 of each faction right after the battle, for replaying it on the map.</summary>
        public float AttackerTotalStrength { get; internal set; }
        public float DefenderTotalStrength { get; internal set; }

        /// <summary>The roulette that decided the battle.</summary>
        public RouletteRoll Roll { get; internal set; }

        /// <summary>Money (億円) the sortie took from the attacker, including any extra supplies.</summary>
        public float SortieCost { get; internal set; }

        /// <summary>Money (億円) the winner took from the captured territory.</summary>
        public float Plunder { get; internal set; }

        /// <summary>True when the defender lost its last territory.</summary>
        public bool DefenderEliminated { get; internal set; }

        /// <summary>The defender's new capital when its capital fell, or null.</summary>
        public string DefenderNewCapitalId { get; internal set; }

        /// <summary>One line for the news and the result display.</summary>
        public string Summary { get; internal set; }
    }
}
