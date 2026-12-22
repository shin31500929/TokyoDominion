using System;
using System.Collections.Generic;

namespace TokyoDominion.Military
{
    /// <summary>The living factions in order of their 戦闘力, as they stood when it was made.</summary>
    public sealed class FactionRanking
    {
        private readonly List<Entry> entries = new List<Entry>();
        private readonly Dictionary<string, int> ranks = new Dictionary<string, int>(StringComparer.Ordinal);

        public FactionRanking(MilitarySystem military)
        {
            foreach (Faction faction in military.Factions)
            {
                if (faction.IsAlive)
                {
                    entries.Add(new Entry(faction, military.GetStrength(faction.Id),
                        military.CountTerritories(faction.Id)));
                }
            }

            entries.Sort((a, b) =>
            {
                int strength = b.Strength.CompareTo(a.Strength);
                return strength != 0 ? strength : a.Faction.Index.CompareTo(b.Faction.Index);
            });
            for (int index = 0; index < entries.Count; index++)
            {
                ranks[entries[index].Faction.Id] = index + 1;
            }
        }

        /// <summary>Strongest first.</summary>
        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>The faction's place from 1, or 0 when it is gone.</summary>
        public int GetRank(string factionId)
        {
            return factionId != null && ranks.TryGetValue(factionId, out int rank) ? rank : 0;
        }

        public readonly struct Entry
        {
            public Entry(Faction faction, float strength, int territories)
            {
                Faction = faction;
                Strength = strength;
                Territories = territories;
            }

            public Faction Faction { get; }
            public float Strength { get; }
            public int Territories { get; }
        }
    }
}
