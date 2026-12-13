using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Background music. A "Music Player" object is saved in each scene; the first one that loads
    /// keeps playing across scene changes (DontDestroyOnLoad) and the copies in later scenes remove themselves,
    /// so the song never restarts when you change scene. Edit the clip / volume on the object in the Inspector.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MusicPlayer : MonoBehaviour
    {
        public static MusicPlayer Instance { get; private set; }

        [SerializeField] AudioClip music;
        [SerializeField, Range(0f, 1f)] float volume = 0.35f;
        [SerializeField, Min(0f)] float fadeInSeconds = 1.5f;
        [SerializeField] AudioSource source;

        float fade;

        /// <summary>0 = silent, 1 = full. Multiplies the Inspector volume (use it for a settings slider or mute).</summary>
        public static float Master = 1f;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            if (source == null) source = GetComponent<AudioSource>();
            source.clip = music;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.volume = 0f;
            fade = fadeInSeconds <= 0f ? 1f : 0f;
            if (music != null) source.Play();
        }

        void Update()
        {
            if (fade < 1f) fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / fadeInSeconds);
            source.volume = GameSettings.MusicOn ? volume * fade * Mathf.Clamp01(Master) : 0f;   // Settings > Music
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Swap to another song (fades in again). Same song = nothing happens.</summary>
        public void Play(AudioClip clip)
        {
            if (clip == null || clip == source.clip) return;
            music = clip; source.clip = clip; fade = fadeInSeconds <= 0f ? 1f : 0f; source.Play();
        }

#if UNITY_EDITOR
        void Reset() { source = GetComponent<AudioSource>(); }
#endif
    }
}
