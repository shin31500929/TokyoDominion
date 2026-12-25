namespace TokyoDominion.Events
{
    /// <summary>
    /// The numbers that tune how often events come. What each choice does is in <see cref="ChoiceEventCatalog"/>.
    /// </summary>
    public static class ChoiceEventBalance
    {
        public const int FirstTurn = 2;

        /// <summary>Chance of an event each turn, once <see cref="MinGapTurns"/> have passed since the last one.</summary>
        public const float Chance = 0.35f;
        public const int MinGapTurns = 2;

        /// <summary>After this many turns without one, an event is certain.</summary>
        public const int MaxGapTurns = 5;

        /// <summary>The same event does not come back for this long.</summary>
        public const int RepeatTurns = 18;

        /// <summary>How much likelier an event of the season or of a certain place is than one that can always happen.</summary>
        public const int SpecialWeight = 3;

        // ----- The other factions' answers: what each effect is worth, in points of a rating -----

        /// <summary>For the whole annual budget, so 1% is worth 1.6 points.</summary>
        public const float AiMoneyWeight = 160.0f;
        public const float AiTroopWeight = 30.0f;
        public const float AiPopulationWeight = 300.0f;
        public const float AiTrustWeight = 0.05f;
        public const float AiPactWeight = 3.0f;
        public const float AiTrainingWeight = 1.3f;

        /// <summary>The largest random bonus of an option.</summary>
        public const float AiWhim = 1.5f;
    }
}
