using System;
using UnityEngine;

namespace TokyoDominion.Municipality
{
    [Serializable]
    public sealed class MunicipalityData
    {
        [SerializeField] private string id;
        [SerializeField] private string name;
        [SerializeField] private string type;
        [SerializeField] private int population;
        [SerializeField] private float economy;
        [SerializeField] private float industry;
        [SerializeField] private float finance;
        [SerializeField] private float infrastructure;
        [SerializeField] private float security;
        [SerializeField] private float military;
        [SerializeField] private float diplomacy;
        [SerializeField] private float stability;
        [SerializeField] private string ownerId;

        public string Id => id;
        public string Name => name;
        public string Type => type;
        public int Population => population;
        public float Economy => economy;
        public float Industry => industry;
        public float Finance => finance;
        public float Infrastructure => infrastructure;
        public float Security => security;
        public float Military => military;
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

            if (string.IsNullOrWhiteSpace(type))
            {
                error = $"Municipality '{id}' must have a type.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(ownerId))
            {
                error = $"Municipality '{id}' must have an ownerId.";
                return false;
            }

            if (population < 0)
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
