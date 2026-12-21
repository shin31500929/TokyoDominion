namespace TokyoDominion.Military
{
    /// <summary>
    /// A power that rules one or more municipalities. Every municipality starts as its own faction;
    /// the faction keeps its founding municipality's id and name even if that municipality is lost.
    /// </summary>
    public sealed class Faction
    {
        public Faction(string id, string name, int index, bool isPlayer)
        {
            Id = id;
            Name = name;
            Index = index;
            IsPlayer = isPlayer;
            CapitalId = id;
        }

        public string Id { get; }

        /// <summary>The founding municipality's name, e.g. 練馬区.</summary>
        public string Name { get; }

        /// <summary>Stable position in the municipality list, used to pick the faction's map colour.</summary>
        public int Index { get; }

        public bool IsPlayer { get; }

        /// <summary>The territory that holds the faction's money. Null once the faction is gone.</summary>
        public string CapitalId { get; internal set; }

        public bool IsAlive => CapitalId != null;

        public string DisplayName => Name + "勢力";
    }
}
