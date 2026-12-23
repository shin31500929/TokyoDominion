using TokyoDominion.Core;
using UnityEngine;

namespace TokyoDominion.Audio
{
    /// <summary>
    /// Loops the background music from launch to exit, without a break between scenes.
    /// The audio file is not in the repository (see README), so the game stays silent without it.
    /// </summary>
    public sealed class BgmPlayer : MonoBehaviour
    {
        private const string BgmResourcePath = "Audio/Bgm";

        private AudioSource source;

        /// <summary>False when the audio file is missing.</summary>
        public static bool IsPlaying { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartBgm()
        {
            IsPlaying = false;
            AudioClip clip = Resources.Load<AudioClip>(BgmResourcePath);
            if (clip == null)
            {
                Debug.LogWarning($"No BGM: place the audio file at Assets/Resources/{BgmResourcePath}.ogg (see README).");
                return;
            }

            var playerObject = new GameObject("BgmPlayer");
            DontDestroyOnLoad(playerObject);

            // The scenes and the runtime UICamera have no listener, and nothing is heard without one.
            if (FindFirstObjectByType<AudioListener>() == null)
            {
                playerObject.AddComponent<AudioListener>();
            }

            playerObject.AddComponent<BgmPlayer>().Play(clip);
            IsPlaying = true;
        }

        private void Play(AudioClip clip)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 0.0f;
            ApplyVolume();
            source.Play();
            GameSettings.BgmVolumeChanged += ApplyVolume;
        }

        private void OnDestroy()
        {
            GameSettings.BgmVolumeChanged -= ApplyVolume;
        }

        private void ApplyVolume()
        {
            source.volume = (float)GameSettings.BgmVolume / GameSettings.MaxBgmVolume;
        }
    }
}
