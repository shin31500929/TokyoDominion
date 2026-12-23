using System;
using UnityEngine;

namespace TokyoDominion.Municipality
{
    [Serializable]
    public sealed class MunicipalityData
    {
        public const string TypeWard = "ward";
        public const string TypeCity = "city";
        public const string TypeTown = "town";
        public const string TypeVillage = "village";
        public const string RegionWards = "ku";
        public const string RegionTama = "tama";
        public const string RegionIslands = "islands";

        [SerializeField] private string id;
        [SerializeField] private string code;
        [SerializeField] private string name;
        [SerializeField] private string type;
        [SerializeField] private string region;
        [SerializeField] private int population;
        [SerializeField] private float economy;
        [SerializeField] private float industry;
        [SerializeField] private float finance;
        [SerializeField] private float infrastructure;
        [SerializeField] private float security;
        [SerializeField] private float military;
        [SerializeField] private int workingAgePopulation;
        [SerializeField] private float diplomacy;
        [SerializeField] private float stability;
        [SerializeField] private string ownerId;

        public string Id => id;
        public string Code => code;
        public string Name => name;
        public string Type => type;
        public bool IsTownOrVillage => type == TypeTown || type == TypeVillage;
        public string Region => region;
        public int Population => population;
        public float Economy => economy;
        public float Industry => industry;
        public float Finance => finance;
        public float Infrastructure => infrastructure;
        public float Security => security;
        public float Military => military;

        /// <summary>Population aged 15-64 (2020 census), the pool that troops are raised from.</summary>
        public int WorkingAgePopulation => workingAgePopulation;
        public float Diplomacy => diplomacy;
        public float Stability => stability;
        public string OwnerId => ownerId;

        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                error = "Municipality id is required.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                error = $"Municipality '{id}' must have a name.";
                return false;
            }

            if (!IsKnownType(type))
            {
                error = $"Municipality '{id}' has unknown type '{type}'.";
                return false;
            }

            if (!IsKnownRegion(region))
            {
                error = $"Municipality '{id}' has unknown region '{region}'.";
                return false;
            }

            if (!IsLocalGovernmentCode(code))
            {
                error = $"Municipality '{id}' must have a 5-digit local government code.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(ownerId))
            {
                error = $"Municipality '{id}' must have an ownerId.";
                return false;
            }

            if (population < 0 || workingAgePopulation < 0)
            {
                error = $"Municipality '{id}' has a negative population.";
                return false;
            }

            if (!IsRating(economy) || !IsRating(industry) || !IsFinite(finance) || finance < 0.0f ||
                !IsRating(infrastructure) || !IsRating(security) || !IsRating(military) ||
                !IsRating(diplomacy) || !IsRating(stability))
            {
                error = $"Municipality '{id}' has a rating outside 0-100 or invalid finance.";
                return false;
            }

            error = null;
            return true;
        }

        public static bool IsKnownType(string value)
        {
            return value == TypeWard || value == TypeCity || value == TypeTown || value == TypeVillage;
        }

        public static bool IsKnownRegion(string value)
        {
            return value == RegionWards || value == RegionTama || value == RegionIslands;
        }

        private static bool IsLocalGovernmentCode(string value)
        {
            if (value == null || value.Length != 5)
            {
                return false;
            }

            foreach (char character in value)
            {
                if (character < '0' || character > '9')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsRating(float value)
        {
            return IsFinite(value) && value >= 0.0f && value <= 100.0f;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
