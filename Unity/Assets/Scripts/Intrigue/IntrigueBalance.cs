namespace TokyoDominion.Intrigue
{
    /// <summary>The numbers that tune the intrigues (調略).</summary>
    public static class IntrigueBalance
    {
        /// <summary>Intrigues a faction can try each turn.</summary>
        public const int IntriguesPerTurn = 1;

        /// <summary>After a failed intrigue the target is on its guard for this many turns.</summary>
        public const int WaryTurns = 3;

        // ----- Effects -----

        /// <summary>Share of the target's troops that changes sides...</summary>
        public const float DefectionShare = 0.15f;

        /// <summary>
        /// ...but no more than this share of the troops the plotter's territories can keep, so that a village
        /// does not win a ward's army in one night.
        /// </summary>
        public const float MaxDefectionCapShare = 0.15f;

        /// <summary>Share of its own defence that a disrupted faction loses, and for how many turns.</summary>
        public const float DisruptDefenseLoss = 0.30f;
        public const int DisruptTurns = 3;

        // ----- Cost, as a share of the annual budget of all the plotter's territories -----

        public const float EstrangeCostRate = 0.03f;
        public const float DefectionCostRate = 0.04f;
        public const float DisruptCostRate = 0.03f;

        // ----- Chance of success, in percentage points -----

        public const float EstrangeBaseChance = 45.0f;
        public const float DefectionBaseChance = 40.0f;
        public const float DisruptBaseChance = 50.0f;
        public const float MinChance = 10.0f;

        /// <summary>Points per diplomacy rating of the plotter's capital above or below the middle value.</summary>
        public const float DiplomacyWeight = 0.5f;
        public const float MaxDiplomacyBonus = 20.0f;

        /// <summary>
        /// Points per rating of the target's capital below or above 50: 安定 against defection, 治安 against
        /// disruption.
        /// </summary>
        public const float RatingMiddle = 50.0f;
        public const float RatingWeight = 0.4f;

        /// <summary>Points per point of trust (信用) that the target has lost: its ally believes the rumours.</summary>
        public const float EstrangeTrustWeight = 0.4f;

        // ----- When the plot comes to light -----

        public const float FailureTrustLoss = 10.0f;

        /// <summary>The target does not talk to the plotter for this many turns.</summary>
        public const int FailureTalksCooldownTurns = 6;

        // ----- The other factions' behaviour -----

        /// <summary>Chance each turn that a faction that cannot simply invade a neighbour plots against one.</summary>
        public const float AiChance = 0.30f;

        public static float BaseChance(IntrigueKind kind)
        {
            switch (kind)
            {
                case IntrigueKind.Estrange: return EstrangeBaseChance;
                case IntrigueKind.Defection: return DefectionBaseChance;
                default: return DisruptBaseChance;
            }
        }

        public static float CostRate(IntrigueKind kind)
        {
            switch (kind)
            {
                case IntrigueKind.Estrange: return EstrangeCostRate;
                case IntrigueKind.Defection: return DefectionCostRate;
                default: return DisruptCostRate;
            }
        }
    }
}
