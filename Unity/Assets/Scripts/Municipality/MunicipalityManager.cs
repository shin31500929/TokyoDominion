using System;
using System.Collections.Generic;
using UnityEngine;

namespace TokyoDominion.Municipality
{
    [Serializable]
    internal sealed class MunicipalityCatalog
    {
        [SerializeField] private string populationSource;
        [SerializeField] private string statsSource;
        [SerializeField] private List<MunicipalityData> municipalities;

        public string PopulationSource => populationSource;
        public string StatsSource => statsSource;
        public List<MunicipalityData> Municipalities => municipalities;
    }

    public sealed class MunicipalityManager
    {
        private readonly List<MunicipalityData> municipalities = new List<MunicipalityData>();
        private readonly Dictionary<string, MunicipalityData> municipalitiesById =
            new Dictionary<string, MunicipalityData>(StringComparer.Ordinal);

        public IReadOnlyList<MunicipalityData> AllMunicipalities => municipalities.AsReadOnly();
        public int Count => municipalities.Count;
        public string PopulationSource { get; private set; }
        public string StatsSource { get; private set; }

        public bool LoadFromJson(string json, out string error)
        {
            if (!JsonData.TryParse(json, "Municipality", out MunicipalityCatalog catalog, out error))
            {
                return false;
            }

            if (catalog == null || catalog.Municipalities == null)
            {
                error = "Municipality JSON must contain a 'municipalities' array.";
                return false;
            }

            if (catalog.Municipalities.Count == 0)
            {
                error = "Municipality JSON must contain at least one municipality.";
                return false;
            }

            var loadedMunicipalities = new List<MunicipalityData>(catalog.Municipalities.Count);
            var loadedById = new Dictionary<string, MunicipalityData>(StringComparer.Ordinal);
            var loadedCodes = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < catalog.Municipalities.Count; index++)
            {
                MunicipalityData municipality = catalog.Municipalities[index];
                if (municipality == null)
                {
                    error = $"Municipality entry at index {index} is null.";
                    return false;
                }

                if (!municipality.IsValid(out error))
                {
                    error = $"Invalid municipality at index {index}: {error}";
                    return false;
                }

                if (loadedById.ContainsKey(municipality.Id))
                {
                    error = $"Duplicate municipality id '{municipality.Id}'.";
                    return false;
                }

                if (!loadedCodes.Add(municipality.Code))
                {
                    error = $"Duplicate municipality code '{municipality.Code}'.";
                    return false;
                }

                loadedMunicipalities.Add(municipality);
                loadedById.Add(municipality.Id, municipality);
            }

            municipalities.Clear();
            municipalities.AddRange(loadedMunicipalities);
            municipalitiesById.Clear();
            foreach (KeyValuePair<string, MunicipalityData> entry in loadedById)
            {
                municipalitiesById.Add(entry.Key, entry.Value);
            }

            PopulationSource = catalog.PopulationSource;
            StatsSource = catalog.StatsSource;
            error = null;
            return true;
        }

        public List<MunicipalityData> GetByRegion(string region)
        {
            return municipalities.FindAll(municipality => municipality.Region == region);
        }

        public bool TryGetById(string id, out MunicipalityData municipality)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                municipality = null;
                return false;
            }

            return municipalitiesById.TryGetValue(id, out municipality);
        }
    }
}
