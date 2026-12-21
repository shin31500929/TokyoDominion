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
