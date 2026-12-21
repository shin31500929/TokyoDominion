using System;
using System.Collections.Generic;
using UnityEngine;

namespace TokyoDominion.Municipality
{
    [Serializable]
    internal sealed class MunicipalityCatalog
    {
        [SerializeField] private string populationAsOf;
        [SerializeField] private string populationSource;
        [SerializeField] private string statsSource;
        [SerializeField] private List<MunicipalityData> municipalities;

        public string PopulationAsOf => populationAsOf;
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
        public string PopulationAsOf { get; private set; }
        public string PopulationSource { get; private set; }
        public string StatsSource { get; private set; }

        public bool LoadFromJson(string json, out string error)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Municipality JSON is empty.";
                return false;
            }

            MunicipalityCatalog catalog;
            try
            {
                catalog = JsonUtility.FromJson<MunicipalityCatalog>(json);
            }
            catch (ArgumentException exception)
            {
                error = $"Municipality JSON could not be parsed: {exception.Message}";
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

            PopulationAsOf = catalog.PopulationAsOf;
            PopulationSource = catalog.PopulationSource;
            StatsSource = catalog.StatsSource;
            error = null;
            return true;
        }

        public List<MunicipalityData> GetByRegion(string region)
        {
            var result = new List<MunicipalityData>();
            foreach (MunicipalityData municipality in municipalities)
            {
                if (municipality.Region == region)
                {
                    result.Add(municipality);
                }
            }

            return result;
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
