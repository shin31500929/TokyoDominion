using System.Collections.Generic;

namespace TokyoDominion.Diplomacy
{
    public enum PactKind
    {
        None,

        /// <summary>不可侵条約: neither side invades the other for a year.</summary>
        NonAggression,

        /// <summary>同盟: neither side invades, and allies lend each other strength in battle, until it is broken.</summary>
        Alliance,
    }

    /// <summary>What stands between two factions. A pair with no history has no relation object.</summary>
    public sealed class Relation
    {
        internal Relation(string firstId, string secondId)
        {
            FirstId = firstId;
            SecondId = secondId;
        }

        public string FirstId { get; }
        public string SecondId { get; }
        public PactKind Pact { get; internal set; }

        /// <summary>The first turn on which a non-aggression pact no longer holds. 0 for an alliance.</summary>
        public int ExpiresTurn { get; internal set; }

        /// <summary>The turn a pact was last broken, or 0. No invasion is possible on that same turn.</summary>
        public int BrokenTurn { get; internal set; }

        /// <summary>The first turn on which the two talk again after a refusal or a broken pact.</summary>
        public int TalksResumeTurn { get; internal set; }

        /// <summary>
        /// The first turn on which each side can be plotted against by the other again, after an intrigue of
        /// the other's came to light. 0 for none.
        /// </summary>
        public int FirstWaryUntilTurn { get; internal set; }
        public int SecondWaryUntilTurn { get; internal set; }

        /// <summary>Until when a faction is on its guard against the other.</summary>
        public int GetWaryUntilTurn(string factionId)
        {
            return factionId == FirstId ? FirstWaryUntilTurn : SecondWaryUntilTurn;
        }

        public string GetOther(string factionId)
        {
            return factionId == FirstId ? SecondId : FirstId;
        }
    }

    /// <summary>A proposal from another faction that waits for the player's answer during one turn.</summary>
    public sealed class PactOffer
    {
        internal PactOffer(string fromId, PactKind pact)
        {
            FromId = fromId;
            Pact = pact;
        }

        public string FromId { get; }
        public PactKind Pact { get; }
    }

    /// <summary>One reason for or against accepting a proposal, in percentage points.</summary>
    public readonly struct AcceptanceFactor
    {
        public AcceptanceFactor(string label, float points)
        {
            Label = label;
            Points = points;
        }

        public string Label { get; }
        public float Points { get; }
    }

    /// <summary>How likely a faction is to accept a proposal (0-1), and why.</summary>
    public sealed class AcceptanceEstimate
    {
        internal AcceptanceEstimate(float chance, List<AcceptanceFactor> factors)
        {
            Chance = chance;
            Factors = factors;
        }

        public float Chance { get; }
        public IReadOnlyList<AcceptanceFactor> Factors { get; }
    }
}
