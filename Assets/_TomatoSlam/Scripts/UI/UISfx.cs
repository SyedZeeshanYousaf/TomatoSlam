using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Small UI sound effects, saved as .wav files in Resources/Audio/UI (first made by code):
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

        public static void Strum() => Play(Get(ref strum, "Strum", MakeStrum), 0.9f);
        public static void Fanfare() => Play(Get(ref fanfare, "Fanfare", MakeFanfare), 1f);
        public static void Tick(float pitch = 1f) => Play(Get(ref tick, "Tick", MakeTick), 0.35f, pitch);
        public static void CountTick() => Play(Get(ref countTick, "CountTick", MakeCountTick), 0.18f, Random.Range(0.95f, 1.05f));
        public static void Pop() => Play(Get(ref pop, "Pop", MakePop), 0.55f, Random.Range(0.95f, 1.1f));
        public static void Ding(float pitch = 1f) => Play(Get(ref ding, "Ding", MakeDing), 0.5f, pitch);
        public static void Whoosh() => Play(Get(ref whoosh, "Whoosh", MakeWhoosh), 0.45f);

        /// <summary>Sound files live in Assets/_TomatoSlam/Resources/Audio/UI (edit or replace them there).
        /// Only if a file is missing is the sound made in code as a backup.</summary>
        public const string Folder = "Audio/UI/";
        static AudioClip Get(ref AudioClip cached, string name, System.Func<AudioClip> make)
        {
            if (cached == null) cached = Resources.Load<AudioClip>(Folder + name);
            if (cached == null) cached = make();
            return cached;
        }

        // ---- talking voice (Animal-Crossing style babble), used for Uncle Fumy's typewriter text
        /// <summary>Base pitch of the talking voice in Hz (lower = deeper). 105 = a low, funny uncle voice.</summary>
        public const float VoiceBasePitch = 105f;
        static readonly AudioClip[] voice = new AudioClip[5];
        // vowel formants (Hz): a, e, i, o, u
        static readonly Vector2[] VoiceFormants =
        {
            new Vector2(730f, 1090f), new Vector2(530f, 1840f), new Vector2(300f, 2200f), new Vector2(570f, 840f), new Vector2(440f, 1020f)
        };

        /// <summary>A tiny spoken vowel for a letter of the text (consonants map to one of the five vowels). Spaces/punctuation: silent.</summary>
        public static void Voice(char letter, float pitch = 1f)
        {
            int v = VowelIndex(letter);
            if (v < 0) return;
            Get(ref voice[v], "Voice_" + "aeiou"[v], () => MakeSyllable(VoiceBasePitch, VoiceFormants[v], "Voice_" + "aeiou"[v]));
            Play(voice[v], 0.5f, pitch);
        }

        static int VowelIndex(char ch)
        {
            ch = char.ToLowerInvariant(ch);
            int i = "aeiou".IndexOf(ch);
            if (i >= 0) return i;
            return char.IsLetter(ch) ? ch % 5 : -1;
        }

        /// <summary>Play any clip through the UI sound pool (e.g. the loading screen's tomato squishes).</summary>
        public static void PlayClip(AudioClip clip, float volume = 1f, float pitch = 1f) => Play(clip, volume, pitch);

        static void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null || Volume <= 0f || !GameSettings.SoundOn) return;   // Settings > Sound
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
            src.PlayOneShot(clip, volume * Volume * GameSettings.SoundVolume);
        }

#if UNITY_EDITOR
        /// <summary>Saves every UI sound as a .wav in Assets/_TomatoSlam/Resources/Audio/UI (existing files are kept).</summary>
        public static int ExportWavsInEditor()
        {
            string dir = "Assets/_TomatoSlam/Resources/" + Folder;
            System.IO.Directory.CreateDirectory(dir);
            var all = new System.Collections.Generic.List<AudioClip>
            {
                MakeStrum(), MakeFanfare(), MakeTick(), MakeCountTick(), MakePop(), MakeDing(), MakeWhoosh()
            };
            string[] names = { "Strum", "Fanfare", "Tick", "CountTick", "Pop", "Ding", "Whoosh" };
            for (int i = 0; i < all.Count; i++) all[i].name = names[i];
            for (int v = 0; v < 5; v++) all.Add(MakeSyllable(VoiceBasePitch, VoiceFormants[v], "Voice_" + "aeiou"[v]));
            int written = 0;
            foreach (var c in all)
            {
                string path = dir + c.name + ".wav";
                if (System.IO.File.Exists(path)) continue;
                var data = new float[c.samples * c.channels]; c.GetData(data, 0);
                using (var w = new System.IO.BinaryWriter(System.IO.File.Create(path)))
                {
                    int bytes = data.Length * 2;
                    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                    w.Write(16); w.Write((short)1); w.Write((short)c.channels); w.Write(c.frequency); w.Write(c.frequency * c.channels * 2);
                    w.Write((short)(c.channels * 2)); w.Write((short)16); w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                    foreach (float f in data) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(f * 32767f), -32768, 32767));
                }
                written++;
                Object.DestroyImmediate(c);
            }
            UnityEditor.AssetDatabase.Refresh();
            return written;
        }
#endif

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

        /// <summary>One talking syllable: a voice buzz at f0 shaped by two vowel formants, gliding slightly down.</summary>
        static AudioClip MakeSyllable(float f0, Vector2 formants, string name)
        {
            const float dur = 0.07f;
            var buf = new float[(int)(Rate * dur)];
            double phase = 0.0;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float f = f0 * (1f + 0.06f * (1f - t / dur));
                phase += 2.0 * Mathf.PI * f / Rate;
                float sample = 0f;
                for (int h = 1; h <= 25; h++)
                {
                    float hf = h * f0;
                    float w = Formant(hf, formants.x) + Formant(hf, formants.y) + 0.02f;
                    sample += w * Mathf.Sin((float)(h * phase)) / Mathf.Pow(h, 0.3f);
                }
                buf[i] = sample * Env(t, 0.006f, 0.03f);
            }
            return Clip(name, buf);
        }

        static float Formant(float freq, float centre)
        {
            float x = (freq - centre) / (90f + centre * 0.08f);
            return Mathf.Exp(-x * x);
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
