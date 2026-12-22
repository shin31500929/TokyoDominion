namespace TokyoDominion.Military
{
    /// <summary>
    /// An invasion that has set out but not fought yet: the event on the way and the neighbour that
    /// joined the defender are known, and the attacker can still turn back.
    /// </summary>
    public sealed class InvasionPlan
    {
        internal InvasionPlan(string sourceId, string targetId, int eventSlot, string coalitionFactionId)
        {
            SourceId = sourceId;
            TargetId = targetId;
            EventSlot = eventSlot;
            CoalitionFactionId = coalitionFactionId;
        }

        public string SourceId { get; }
        public string TargetId { get; }

        /// <summary>Where the event roulette stopped, counted clockwise from the top.</summary>
        public int EventSlot { get; }
        public BattleEventDefinition Event => BattleEventCatalog.Wheel[EventSlot];

        /// <summary>The faction that joined the defender, or null.</summary>
        public string CoalitionFactionId { get; }
    }
}
