using System;
using UnityEngine;

namespace TokyoDominion.Core
{
    /// <summary>
    /// The player's choices on the settings screen. They belong to the device, not to a saved game,
    /// and take effect as soon as they are set.
    /// </summary>
    public static class GameSettings
    {
        /// <summary>The volume goes from 0 (off) to this, in steps of one.</summary>
        public const int MaxBgmVolume = 10;

        private const int DefaultBgmVolume = 6;
        private const float DefaultEffectSpeed = 1.0f;
        private const bool DefaultShowOtherBattles = true;

        private const string BgmVolumeKey = "Settings.BgmVolume";
        private const string EffectSpeedKey = "Settings.EffectSpeed";
        private const string ShowOtherBattlesKey = "Settings.ShowOtherBattles";

        public static event Action BgmVolumeChanged;

        public static int BgmVolume
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(BgmVolumeKey, DefaultBgmVolume), 0, MaxBgmVolume);
            set
            {
                PlayerPrefs.SetInt(BgmVolumeKey, Mathf.Clamp(value, 0, MaxBgmVolume));
                BgmVolumeChanged?.Invoke();
            }
        }

        /// <summary>How many times faster than normal invasions and roulettes are played.</summary>
        public static float EffectSpeed
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(EffectSpeedKey, DefaultEffectSpeed), 1.0f, 3.0f);
            set => PlayerPrefs.SetFloat(EffectSpeedKey, value);
        }

        /// <summary>Whether the map also plays the invasions that the player has no part in.</summary>
        public static bool ShowOtherBattles
        {
            get => PlayerPrefs.GetInt(ShowOtherBattlesKey, DefaultShowOtherBattles ? 1 : 0) != 0;
            set => PlayerPrefs.SetInt(ShowOtherBattlesKey, value ? 1 : 0);
        }

        public static void ResetToDefaults()
        {
            BgmVolume = DefaultBgmVolume;
            EffectSpeed = DefaultEffectSpeed;
            ShowOtherBattles = DefaultShowOtherBattles;
        }

        /// <summary>Writes the settings to the device now, because phones may close the app without warning.</summary>
        public static void Save()
        {
            PlayerPrefs.Save();
        }
    }
}
