using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Small UI sound effects, synthesized in code (no audio files):
    /// a Spanish-guitar strum (Karplus-Strong plucked strings), ticks, a pop, a bell ding,
    /// a soft whoosh and an "¡olé!" fanfare. Played in 2D on a few pooled AudioSources.
    /// </summary>
    public static class UISfx
    {
        const int Rate = 44100;

        public static float Volume = 0.7f;

        static AudioClip strum, fanfare, tick, countTick, pop, ding, whoosh;
        static AudioSource[] sources;
        static int next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { sources = null; next = 0; }

        // ------------------------------------------------------------------ play

        public static void Strum() => Play(strum != null ? strum : (strum = MakeStrum()), 0.9f);
        public static void Fanfare() => Play(fanfare != null ? fanfare : (fanfare = MakeFanfare()), 1f);
        public static void Tick(float pitch = 1f) => Play(tick != null ? tick : (tick = MakeTick()), 0.35f, pitch);
        public static void CountTick() => Play(countTick != null ? countTick : (countTick = MakeCountTick()), 0.18f, Random.Range(0.95f, 1.05f));
        public static void Pop() => Play(pop != null ? pop : (pop = MakePop()), 0.55f, Random.Range(0.95f, 1.1f));
        public static void Ding(float pitch = 1f) => Play(ding != null ? ding : (ding = MakeDing()), 0.5f, pitch);
        public static void Whoosh() => Play(whoosh != null ? whoosh : (whoosh = MakeWhoosh()), 0.45f);

        /// <summary>Play any clip through the UI sound pool (e.g. the loading screen's tomato squishes).</summary>
        public static void PlayClip(AudioClip clip, float volume = 1f, float pitch = 1f) => Play(clip, volume, pitch);

        static void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null || Volume <= 0f) return;
            if (sources == null || sources[0] == null)
            {
                var go = new GameObject("[UISfx]") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(go);
                sources = new AudioSource[6];
                for (int i = 0; i < sources.Length; i++)
                {
                    var s = go.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.spatialBlend = 0f;
                    s.ignoreListenerPause = true;
                    sources[i] = s;
                }
            }
            var src = sources[next];
            next = (next + 1) % sources.Length;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume * Volume);
        }

        // ------------------------------------------------------------------ synthesis

        static AudioClip Clip(string name, float[] data)
        {
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            if (peak > 0.95f) for (int i = 0; i < data.Length; i++) data[i] *= 0.95f / peak;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Karplus-Strong plucked string added into buf at start.</summary>
        static void Pluck(float[] buf, int start, float freq, float amp, float decay = 0.996f, float brightness = 0.5f)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(Rate / freq));
            var ring = new float[n];
            var rng = new System.Random((int)(freq * 1000));
            for (int i = 0; i < n; i++) ring[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            float prev = 0f;
            int idx = 0;
            for (int i = start; i < buf.Length; i++)
            {
                float cur = ring[idx];
                int nextIdx = (idx + 1) % n;
                float filtered = decay * (cur * brightness + ring[nextIdx] * (1f - brightness));
                ring[idx] = filtered;
                idx = nextIdx;
                // tiny body resonance (one-pole lowpass) for a nylon-guitar feel
                prev += (cur - prev) * 0.55f;
                buf[i] += prev * amp;
            }
        }

        static float Env(float t, float attack, float decayTime) =>
            (t < attack ? t / attack : 1f) * Mathf.Exp(-(t - attack) / decayTime);

        /// <summary>Flamenco-ish rasgueado: E major chord strummed downward (Phrygian flavour comes from the fanfare).</summary>
        static AudioClip MakeStrum()
        {
            var buf = new float[(int)(Rate * 1.6f)];
            float[] notes = { 82.41f, 123.47f, 164.81f, 207.65f, 246.94f, 329.63f }; // E B E G# B E
            for (int i = 0; i < notes.Length; i++)
                Pluck(buf, (int)(Rate * (0.004f + i * 0.018f)), notes[i], 0.22f, 0.9965f);
            return Clip("Strum", buf);
        }

        /// <summary>"¡Olé!": Phrygian run F-E then a big strum and a bright final chord.</summary>
        static AudioClip MakeFanfare()
        {
            var buf = new float[(int)(Rate * 2.4f)];
            float[] run = { 349.23f, 329.63f, 415.30f, 493.88f, 659.25f }; // F E G# B E
            for (int i = 0; i < run.Length; i++) Pluck(buf, (int)(Rate * i * 0.11f), run[i], 0.3f, 0.995f, 0.6f);
            float[] chord = { 82.41f, 123.47f, 164.81f, 207.65f, 246.94f, 329.63f };
            int s = (int)(Rate * 0.62f);
            for (int r = 0; r < 2; r++) // two quick strums
                for (int i = 0; i < chord.Length; i++)
                    Pluck(buf, s + (int)(Rate * (r * 0.16f + i * 0.012f)), chord[r == 0 ? i : chord.Length - 1 - i], 0.18f, 0.997f);
            // bell sparkle on top
            int b = (int)(Rate * 0.95f);
            for (int i = b; i < buf.Length; i++)
            {
                float t = (i - b) / (float)Rate;
                buf[i] += 0.12f * Env(t, 0.002f, 0.5f) * (Mathf.Sin(2f * Mathf.PI * 1318.5f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 2637f * t));
            }
            return Clip("Fanfare", buf);
        }

        static AudioClip MakeTick()
        {
            var buf = new float[(int)(Rate * 0.06f)];
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                buf[i] = Env(t, 0.001f, 0.012f) * Mathf.Sin(2f * Mathf.PI * 1650f * t) * 0.8f;
            }
            return Clip("Tick", buf);
        }

        static AudioClip MakeCountTick()
        {
            var buf = new float[(int)(Rate * 0.03f)];
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                buf[i] = Env(t, 0.0005f, 0.006f) * Mathf.Sin(2f * Mathf.PI * 2600f * t);
            }
            return Clip("CountTick", buf);
        }

        static AudioClip MakePop()
        {
            var buf = new float[(int)(Rate * 0.12f)];
            float phase = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(380f, 980f, Mathf.Clamp01(t / 0.06f));
                phase += 2f * Mathf.PI * f / Rate;
                buf[i] = Env(t, 0.002f, 0.035f) * Mathf.Sin(phase);
            }
            return Clip("Pop", buf);
        }

        static AudioClip MakeDing()
        {
            var buf = new float[(int)(Rate * 0.9f)];
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                buf[i] = Env(t, 0.002f, 0.28f) * (Mathf.Sin(2f * Mathf.PI * 1318.5f * t)
                         + 0.5f * Mathf.Sin(2f * Mathf.PI * 1975.5f * t) * Mathf.Exp(-t * 6f)
                         + 0.25f * Mathf.Sin(2f * Mathf.PI * 2637f * t) * Mathf.Exp(-t * 9f)) * 0.6f;
            }
            return Clip("Ding", buf);
        }

        static AudioClip MakeWhoosh()
        {
            var buf = new float[(int)(Rate * 0.4f)];
            var rng = new System.Random(11);
            float lp = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float k = Mathf.Lerp(0.02f, 0.35f, Mathf.Sin(Mathf.PI * t / 0.4f)); // filter sweeps open then closed
                lp += ((float)(rng.NextDouble() * 2.0 - 1.0) - lp) * k;
                buf[i] = lp * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.4f)) * 0.9f;
            }
            return Clip("Whoosh", buf);
        }
    }
}
