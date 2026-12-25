using System;
using UnityEngine;

namespace TokyoDominion.Municipality
{
    /// <summary>Reads the data files under Resources/Data.</summary>
    internal static class JsonData
    {
        /// <param name="name">What the data is, for the error message.</param>
        public static bool TryParse<T>(string json, string name, out T data, out string error)
        {
            data = default;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = $"{name} JSON is empty.";
                return false;
            }

            try
            {
                data = JsonUtility.FromJson<T>(json);
            }
            catch (ArgumentException exception)
            {
                error = $"{name} JSON could not be parsed: {exception.Message}";
                return false;
            }

            error = null;
            return true;
        }
    }
}
