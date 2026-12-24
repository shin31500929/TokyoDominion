namespace TokyoDominion.Diplomacy
{
    /// <summary>The numbers that tune the diplomacy rules.</summary>
    public static class DiplomacyBalance
    {
        /// <summary>How many partners of each kind a faction can have at once, so pacts never freeze the map.</summary>
        public const int MaxAlliances = 2;
        public const int MaxNonAggressionPacts = 2;

        /// <summary>Length of a non-aggression pact, and how long before its end it can be renewed.</summary>
        public const int NonAggressionTurns = 12;
        public const int RenewalWindowTurns = 3;

        /// <summary>Proposals the player can make each turn.</summary>
        public const int PlayerProposalsPerTurn = 1;

        /// <summary>A faction that refused, or whose pact was broken, does not listen for this long.</summary>
        public const int RefusalCooldownTurns = 3;
        public const int BrokenPactCooldownTurns = 12;

        // ----- Trust (信用, 0-100) -----

        public const float MaxTrust = 100.0f;
        public const float BreakAllianceTrustLoss = 40.0f;
        public const float BreakNonAggressionTrustLoss = 25.0f;
        public const float MonthlyTrustRecovery = 1.0f;

        // ----- Chance of acceptance, in percentage points -----

        public const float NonAggressionBaseChance = 35.0f;
        public const float AllianceBaseChance = 10.0f;
        public const float MinChance = 0.0f;
        public const float MaxChance = 95.0f;

        /// <summary>
        /// Points per diplomacy rating above or below the middle value. The rating comes from the
        /// day/night population ratio; most municipalities lie between 10 and 30.
        /// </summary>
        public const float ProposerDiplomacyWeight = 0.6f;
        public const float DiplomacyMiddle = 20.0f;
        public const float MaxDiplomacyBonus = 30.0f;

        /// <summary>Points each time the proposer's strength doubles against the other side's.</summary>
        public const float StrengthWeight = 12.0f;
        public const float MaxStrengthBonus = 24.0f;

        public const float BorderBonus = 10.0f;
        public const float NoContactPenalty = 20.0f;
        public const float StrongerEnemyBonus = 15.0f;
        public const float CommonEnemyBonus = 10.0f;
        public const float ExistingPactBonus = 15.0f;
        public const float TrustWeight = 0.6f;

        /// <summary>Others grow wary of a faction that rules a large share of Tokyo.</summary>
        public const float DominanceStartShare = 0.1f;
        public const float DominanceWeight = 200.0f;
        public const float MaxDominancePenalty = 50.0f;

        // ----- Chance that the last ally joins the player (統一ルーレット), in percentage points -----

        public const float UnionBaseChance = 55.0f;
        public const float UnionMinChance = 10.0f;

        /// <summary>Points each time the player's strength doubles against the ally's.</summary>
        public const float UnionStrengthWeight = 5.0f;
        public const float UnionMaxStrengthBonus = 15.0f;
        public const float UnionDiplomacyWeight = 0.5f;
        public const float UnionMaxDiplomacyBonus = 10.0f;
        public const float UnionTrustWeight = 0.3f;

        // ----- Military effects -----

        /// <summary>
        /// Share of its whole strength that an ally lends in attack and in defence: the same share that a
        /// faction's own other territories send.
        /// </summary>
        public const float AllySupportShare = 0.5f;

        // ----- The other factions' behaviour -----

        /// <summary>Chance each turn that a faction looks for a pact.</summary>
        public const float AiProposalChance = 0.12f;
        public const int AiProposalStartTurn = 3;

        /// <summary>Base chance each turn of betraying a much weaker neighbour.</summary>
        public const float AiBreakAllianceChance = 0.02f;
        public const float AiBreakNonAggressionChance = 0.012f;

        /// <summary>A faction only betrays a partner when it is at least this many times stronger...</summary>
        public const float AiBetrayalStrengthRatio = 1.5f;

        /// <summary>...or, when pacts leave it nobody to fight, about as strong and far more willing.</summary>
        public const float AiHemmedInStrengthRatio = 0.9f;
        public const float AiHemmedInFactor = 4.0f;
    }
}
