using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Plays tomato splash sounds as 3D audio at the impact point: louder when close, quieter far away,
    /// panned left/right by position. Uses a small pool of AudioSources so many splats can overlap.
    /// </summary>
    public static class SplashAudio
    {
        const int PoolSize = 16;

        static AudioSource[] pool;
        static int next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pool = null;
            next = 0;
        }

        /// <param name="clips">One is picked at random each time.</param>
        /// <param name="volume">0..1</param>
        /// <param name="minDistance">Full volume within this distance (m).</param>
        /// <param name="maxDistance">Silent beyond this distance (m).</param>
        /// <param name="pitchVariation">Random pitch +/- this amount, so repeats don't sound identical.</param>
        public static void Play(AudioClip[] clips, Vector3 position, float volume = 1f,
            float minDistance = 2f, float maxDistance = 35f, float pitchVariation = 0.12f)
        {
            if (clips == null || clips.Length == 0 || !GameSettings.SoundOn) return;   // Settings > Sound
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null) return;

            EnsurePool();
            AudioSource source = pool[next];
            next = (next + 1) % pool.Length;
            if (source == null)
            {
                pool = null;
                EnsurePool();
                source = pool[0];
            }

            source.transform.position = position;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            source.PlayOneShot(clip, volume * GameSettings.SoundVolume);
        }

        static void EnsurePool()
        {
            if (pool != null) return;
            var root = new GameObject("SplashAudioPool").transform;
            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("SplashAudio_" + i);
                go.transform.SetParent(root, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;                       // fully 3D
                s.rolloffMode = AudioRolloffMode.Linear;   // predictable fade for a small arena
                s.dopplerLevel = 0f;
                s.spread = 30f;
                pool[i] = s;
            }
        }
    }
}
