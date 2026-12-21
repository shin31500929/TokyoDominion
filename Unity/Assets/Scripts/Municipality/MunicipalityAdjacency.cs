using System;
using System.Collections.Generic;
using UnityEngine;

namespace TokyoDominion.Municipality
{
    [Serializable]
    public sealed class AdjacencyLink
    {
        public const string KindLand = "land";
        public const string KindSea = "sea";

        [SerializeField] private string a;
        [SerializeField] private string b;
        [SerializeField] private string kind;
        [SerializeField] private int boundaryMeters;
        [SerializeField] private string route;

        public string A => a;
        public string B => b;
        public string Kind => kind;
        public bool IsLand => kind == KindLand;
        public bool IsSea => kind == KindSea;

        /// <summary>Approximate length of the shared land boundary; 0 for sea links.</summary>
        public int BoundaryMeters => boundaryMeters;

        /// <summary>Operator and route name of a sea link; empty for land links.</summary>
        public string Route => route;

        public string GetOther(string municipalityId)
        {
            if (municipalityId == a)
            {
                return b;
            }

            return municipalityId == b ? a : null;
        }

        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            {
                error = "Adjacency link must name both municipalities.";
                return false;
            }

            if (a == b)
            {
                error = $"Adjacency link cannot connect '{a}' to itself.";
                return false;
            }

            if (kind == KindLand)
            {
                if (boundaryMeters <= 0)
                {
                    error = $"Land link {a}-{b} must have a positive boundaryMeters.";
                    return false;
                }
            }
            else if (kind == KindSea)
            {
                if (string.IsNullOrWhiteSpace(route))
                {
                    error = $"Sea link {a}-{b} must name its route.";
                    return false;
                }
            }
            else
            {
                error = $"Adjacency link {a}-{b} has unknown kind '{kind}'.";
                return false;
            }

            error = null;
            return true;
        }
    }

    [Serializable]
    internal sealed class AdjacencyCatalog
    {
        [SerializeField] private string landSource;
        [SerializeField] private string seaSource;
        [SerializeField] private List<AdjacencyLink> links;

        public string LandSource => landSource;
        public string SeaSource => seaSource;
        public List<AdjacencyLink> Links => links;
    }

    /// <summary>
    /// Which municipalities border each other: land borders from official boundary data,
    /// plus sea routes that connect the islands.
    /// </summary>
    public sealed class MunicipalityAdjacency
    {
        private static readonly IReadOnlyList<AdjacencyLink> NoLinks = new List<AdjacencyLink>().AsReadOnly();

        private readonly List<AdjacencyLink> links = new List<AdjacencyLink>();
        private readonly Dictionary<string, List<AdjacencyLink>> linksById =
            new Dictionary<string, List<AdjacencyLink>>(StringComparer.Ordinal);

        public IReadOnlyList<AdjacencyLink> AllLinks => links.AsReadOnly();
        public int Count => links.Count;
        public string LandSource { get; private set; }
        public string SeaSource { get; private set; }

        /// <summary>
        /// Loads links and checks them against the loaded municipalities: known ids, no
        /// duplicates, and every municipality reachable from every other.
        /// </summary>
        public bool LoadFromJson(string json, MunicipalityManager municipalities, out string error)
        {
            if (municipalities == null || municipalities.Count == 0)
            {
                error = "Municipalities must be loaded before adjacency.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Adjacency JSON is empty.";
                return false;
            }

            AdjacencyCatalog catalog;
            try
            {
                catalog = JsonUtility.FromJson<AdjacencyCatalog>(json);
            }
            catch (ArgumentException exception)
            {
                error = $"Adjacency JSON could not be parsed: {exception.Message}";
                return false;
            }

            if (catalog == null || catalog.Links == null || catalog.Links.Count == 0)
            {
                error = "Adjacency JSON must contain a non-empty 'links' array.";
                return false;
            }

            var loadedById = new Dictionary<string, List<AdjacencyLink>>(StringComparer.Ordinal);
            foreach (MunicipalityData municipality in municipalities.AllMunicipalities)
            {
                loadedById.Add(municipality.Id, new List<AdjacencyLink>());
            }

            var pairs = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < catalog.Links.Count; index++)
            {
                AdjacencyLink link = catalog.Links[index];
                if (link == null)
                {
                    error = $"Adjacency link at index {index} is null.";
                    return false;
                }

                if (!link.IsValid(out error))
                {
                    error = $"Invalid adjacency link at index {index}: {error}";
                    return false;
                }

                if (!loadedById.ContainsKey(link.A) || !loadedById.ContainsKey(link.B))
                {
                    error = $"Adjacency link {link.A}-{link.B} names an unknown municipality.";
                    return false;
                }

                if (!pairs.Add(PairKey(link.A, link.B)))
                {
                    error = $"Duplicate adjacency link {link.A}-{link.B}.";
                    return false;
                }

                loadedById[link.A].Add(link);
                loadedById[link.B].Add(link);
            }

            string unreachable = FindUnreachable(municipalities, loadedById);
            if (unreachable != null)
            {
                error = $"Municipality '{unreachable}' cannot be reached through adjacency links.";
                return false;
            }

            links.Clear();
            links.AddRange(catalog.Links);
            linksById.Clear();
            foreach (KeyValuePair<string, List<AdjacencyLink>> entry in loadedById)
            {
                linksById.Add(entry.Key, entry.Value);
            }

            LandSource = catalog.LandSource;
            SeaSource = catalog.SeaSource;
            error = null;
            return true;
        }

        public IReadOnlyList<AdjacencyLink> GetLinks(string municipalityId)
        {
            if (municipalityId != null && linksById.TryGetValue(municipalityId, out List<AdjacencyLink> found))
            {
                return found.AsReadOnly();
            }

            return NoLinks;
        }

        /// <summary>Ids of neighbouring municipalities, optionally only by land or by sea.</summary>
        public List<string> GetNeighborIds(string municipalityId, string kind = null)
        {
            var result = new List<string>();
            foreach (AdjacencyLink link in GetLinks(municipalityId))
            {
                if (kind == null || link.Kind == kind)
                {
                    result.Add(link.GetOther(municipalityId));
                }
            }

            return result;
        }

        public bool TryGetLink(string firstId, string secondId, out AdjacencyLink link)
        {
            foreach (AdjacencyLink candidate in GetLinks(firstId))
            {
                if (candidate.GetOther(firstId) == secondId)
                {
                    link = candidate;
                    return true;
                }
            }

            link = null;
            return false;
        }

        public bool AreAdjacent(string firstId, string secondId)
        {
            return TryGetLink(firstId, secondId, out _);
        }

        private static string PairKey(string first, string second)
        {
            return string.CompareOrdinal(first, second) < 0 ? first + "|" + second : second + "|" + first;
        }

        private static string FindUnreachable(
            MunicipalityManager municipalities, Dictionary<string, List<AdjacencyLink>> loadedById)
        {
            string start = municipalities.AllMunicipalities[0].Id;
            var reached = new HashSet<string>(StringComparer.Ordinal) { start };
            var pending = new Stack<string>();
            pending.Push(start);
            while (pending.Count > 0)
            {
                string current = pending.Pop();
                foreach (AdjacencyLink link in loadedById[current])
                {
                    string neighbor = link.GetOther(current);
                    if (reached.Add(neighbor))
                    {
                        pending.Push(neighbor);
                    }
                }
            }

            foreach (MunicipalityData municipality in municipalities.AllMunicipalities)
            {
                if (!reached.Contains(municipality.Id))
                {
                    return municipality.Id;
                }
            }

            return null;
        }
    }
}
