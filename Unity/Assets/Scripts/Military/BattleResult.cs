using System;
using System.Collections.Generic;
using TokyoDominion.Roulette;

namespace TokyoDominion.Military
{
    /// <summary>An empire that fell apart (帝国崩壊): its territories broke away and its home is all it has left.</summary>
    public sealed class CollapseResult
    {
        internal CollapseResult(string factionId, string homeId, IReadOnlyList<string> freedIds)
        {
            FactionId = factionId;
            HomeId = homeId;
            FreedIds = freedIds;
        }

        public string FactionId { get; }
        public string HomeId { get; }
        public IReadOnlyList<string> FreedIds { get; }
    }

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
        /// Both sides' 戦闘力 in this battle, before the fight and with what was left of it after, with
        /// the help of their allies. The defender's counts its bonuses.
        /// </summary>
        public float AttackStrength { get; internal set; }
        public float AttackStrengthLeft { get; internal set; }
        public float DefenseStrength { get; internal set; }
        public float DefenseStrengthLeft { get; internal set; }

        /// <summary>The parts of the attack and of the defence that came from each side's allies.</summary>
        public float AttackSupport { get; internal set; }
        public float AllySupport { get; internal set; }

        /// <summary>The allies that lent their strength to each side.</summary>
        public IReadOnlyList<string> AttackAllyIds { get; internal set; } = Array.Empty<string>();
        public IReadOnlyList<string> DefenseAllyIds { get; internal set; } = Array.Empty<string>();

        /// <summary>奇襲: the defender's other territories could not help.</summary>
        public bool IsSurprise { get; internal set; }

        /// <summary>地の利: the defender knew the land.</summary>
        public bool OnHomeGround { get; internal set; }

        /// <summary>What happened on the way to the battle.</summary>
        public BattleEventDefinition Event { get; internal set; }

        /// <summary>What the event did to the attack's strength, after the attacker's local ability.</summary>
        public float EventChange { get; internal set; }

        /// <summary>The neighbour that joined the defender (連合軍), or null, and the strength it brought.</summary>
        public string CoalitionFactionId { get; internal set; }
        public float CoalitionSupport { get; internal set; }

        /// <summary>The whole 戦闘力 of each faction right after the battle, for replaying it on the map.</summary>
        public float AttackerTotalStrength { get; internal set; }
        public float DefenderTotalStrength { get; internal set; }

        /// <summary>The roulette that decided the battle.</summary>
        public RouletteRoll Roll { get; internal set; }

        /// <summary>Money (億円) the sortie took from the attacker, including any extra supplies.</summary>
        public float SortieCost { get; internal set; }

        /// <summary>Money (億円) the winner took from the beaten faction.</summary>
        public float Plunder { get; internal set; }

        /// <summary>The beaten faction's other territories, which went to the winner with the target.</summary>
        public IReadOnlyList<string> AbsorbedIds { get; internal set; } = Array.Empty<string>();

        /// <summary>The roulette of the defender's counterattack after a failed invasion, or null for none.</summary>
        public RouletteRoll? CounterRoll { get; internal set; }

        /// <summary>Troops the attacker lost to the counterattack, on top of <see cref="AttackerLosses"/>.</summary>
        public int CounterLosses { get; internal set; }

        /// <summary>True when the counterattack took the territory that the attack set out from.</summary>
        public bool CounterTookSource { get; internal set; }

        /// <summary>The fall of the attacker's empire that this battle brought about, or null.</summary>
        public CollapseResult Collapse { get; internal set; }

        /// <summary>One line for the news and the result display.</summary>
        public string Summary { get; internal set; }
    }
}
