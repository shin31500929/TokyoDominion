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
        private const float Volume = 0.6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartBgm()
        {
            AudioClip clip = Resources.Load<AudioClip>(BgmResourcePath);
            if (clip == null)
            {
                Debug.LogWarning($"No BGM: place the audio file at Assets/Resources/{BgmResourcePath}.ogg (see README).");
                return;
            }

            var player = new GameObject("BgmPlayer", typeof(BgmPlayer));
            DontDestroyOnLoad(player);

            // The scenes and the runtime UICamera have no listener, and nothing is heard without one.
            if (FindFirstObjectByType<AudioListener>() == null)
            {
                player.AddComponent<AudioListener>();
            }

            AudioSource source = player.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = Volume;
            source.spatialBlend = 0.0f;
            source.Play();
        }
    }
}
