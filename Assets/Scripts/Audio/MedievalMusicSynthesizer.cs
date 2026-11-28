using UnityEngine;

namespace SunnySettlers.Audio
{
    /// <summary>
    /// Synthesizes a calm, harmonically authentic D Dorian medieval peace composition
    /// using ancient instruments: Medieval Lute/Harp, Wooden Recorder, and soft Vielle open-fifth drone.
    /// </summary>
    public static class MedievalMusicSynthesizer
    {
        private const int SampleRate = 22050;
        private const float Bpm = 88f;
        private const int Bars = 16;
        private const int BeatsPerBar = 4;

        private struct ChordSpec
        {
            public int RootMidi;
            public int ThirdMidi;
            public int FifthMidi;

            public ChordSpec(int root, int third, int fifth)
            {
                RootMidi = root;
                ThirdMidi = third;
                FifthMidi = fifth;
            }
        }

        private struct FluteNote
        {
            public float StartBeat;
            public float DurationBeats;
            public int Midi;

            public FluteNote(float startBeat, float dur, int midi)
            {
                StartBeat = startBeat;
                DurationBeats = dur;
                Midi = midi;
            }
        }

        // 16-bar D Dorian harmonic progression: Dm - C - Dm - Am | G - F - C - Dm | F - C - G - Dm | F - Am - C - Dm
        private static readonly ChordSpec[] Chords =
        {
            new ChordSpec(50, 53, 57), // Dm
            new ChordSpec(48, 52, 55), // C
            new ChordSpec(50, 53, 57), // Dm
            new ChordSpec(45, 48, 52), // Am
            new ChordSpec(43, 47, 50), // G
            new ChordSpec(41, 45, 48), // F
            new ChordSpec(48, 52, 55), // C
            new ChordSpec(50, 53, 57), // Dm
            new ChordSpec(41, 45, 48), // F
            new ChordSpec(48, 52, 55), // C
            new ChordSpec(43, 47, 50), // G
            new ChordSpec(50, 53, 57), // Dm
            new ChordSpec(41, 45, 48), // F
            new ChordSpec(45, 48, 52), // Am
            new ChordSpec(48, 52, 55), // C
            new ChordSpec(50, 53, 57)  // Dm
        };

        // Simple, lyrical D Dorian recorder melody with gentle rests between 4-bar phrases
        private static readonly FluteNote[] Melody =
        {
            // Phrase 1 (Bars 1-4): calm pastoral opening
            new FluteNote(0.0f, 1.5f, 62), new FluteNote(1.5f, 0.5f, 64), new FluteNote(2.0f, 1.0f, 65), new FluteNote(3.0f, 1.0f, 69),
            new FluteNote(4.0f, 2.0f, 67), new FluteNote(6.0f, 1.0f, 64), new FluteNote(7.0f, 1.0f, 67),
            new FluteNote(8.0f, 1.5f, 65), new FluteNote(9.5f, 0.5f, 64), new FluteNote(10.0f, 2.0f, 62),
            new FluteNote(12.0f, 2.5f, 69),

            // Phrase 2 (Bars 5-8): warm Dorian rise (natural B in G major) & gentle cadence on D
            new FluteNote(16.0f, 1.5f, 71), new FluteNote(17.5f, 0.5f, 72), new FluteNote(18.0f, 1.0f, 74), new FluteNote(19.0f, 1.0f, 71),
            new FluteNote(20.0f, 2.0f, 69), new FluteNote(22.0f, 1.0f, 65), new FluteNote(23.0f, 1.0f, 69),
            new FluteNote(24.0f, 1.5f, 67), new FluteNote(25.5f, 0.5f, 64), new FluteNote(26.0f, 1.0f, 67), new FluteNote(27.0f, 1.0f, 65),
            new FluteNote(28.0f, 3.0f, 62),

            // Phrase 3 (Bars 9-12): sunlit village refrain
            new FluteNote(32.0f, 1.0f, 69), new FluteNote(33.0f, 1.0f, 72), new FluteNote(34.0f, 1.5f, 74), new FluteNote(35.5f, 0.5f, 72),
            new FluteNote(36.0f, 2.0f, 67), new FluteNote(38.0f, 1.0f, 69), new FluteNote(39.0f, 1.0f, 67),
            new FluteNote(40.0f, 1.5f, 71), new FluteNote(41.5f, 0.5f, 69), new FluteNote(42.0f, 1.0f, 67), new FluteNote(43.0f, 1.0f, 65),
            new FluteNote(44.0f, 3.0f, 69),

            // Phrase 4 (Bars 13-16): serene closing cadence back into bar 1
            new FluteNote(48.0f, 1.5f, 65), new FluteNote(49.5f, 0.5f, 67), new FluteNote(50.0f, 2.0f, 69),
            new FluteNote(52.0f, 1.5f, 72), new FluteNote(53.5f, 0.5f, 71), new FluteNote(54.0f, 2.0f, 69),
            new FluteNote(56.0f, 1.5f, 67), new FluteNote(57.5f, 0.5f, 65), new FluteNote(58.0f, 1.0f, 64), new FluteNote(59.0f, 1.0f, 67),
            new FluteNote(60.0f, 3.2f, 62)
        };

        public static AudioClip CreateMedievalPeaceTrack()
        {
            float beatSec = 60f / Bpm;
            float totalDur = Bars * BeatsPerBar * beatSec;
            int totalSamples = Mathf.RoundToInt(totalDur * SampleRate);
            float[] buf = new float[totalSamples];

            // 1. Soft Medieval Vielle open-fifth drone underneath each bar
            for (int bar = 0; bar < Bars; bar++)
            {
                ChordSpec c = Chords[bar];
                int startSample = Mathf.RoundToInt(bar * BeatsPerBar * beatSec * SampleRate);
                int len = Mathf.RoundToInt(BeatsPerBar * beatSec * SampleRate);
                AddVielleDrone(buf, startSample, len, totalSamples, MidiToFreq(c.RootMidi - 12), 0.095f);
                AddVielleDrone(buf, startSample, len, totalSamples, MidiToFreq(c.FifthMidi - 12), 0.055f);
            }

            // 2. Plucked Medieval Lute / Harp arpeggio rolling through eighth notes
            for (int bar = 0; bar < Bars; bar++)
            {
                ChordSpec c = Chords[bar];
                int[] arp =
                {
                    c.RootMidi, c.FifthMidi, c.RootMidi + 12, c.ThirdMidi + 12,
                    c.FifthMidi, c.RootMidi + 12, c.ThirdMidi + 12, c.FifthMidi
                };
                for (int step = 0; step < 8; step++)
                {
                    float beat = bar * BeatsPerBar + step * 0.5f;
                    int startSample = Mathf.RoundToInt(beat * beatSec * SampleRate);
                    float gain = (step % 4 == 0) ? 0.22f : ((step % 2 == 0) ? 0.16f : 0.12f);
                    float noteDur = (step % 4 == 0) ? 1.35f : 0.85f;
                    AddLutePluck(buf, startSample, totalSamples, MidiToFreq(arp[step]), noteDur, gain);
                }
            }

            // 3. Wooden Recorder / Medieval Flute melody
            for (int i = 0; i < Melody.Length; i++)
            {
                FluteNote n = Melody[i];
                int startSample = Mathf.RoundToInt(n.StartBeat * beatSec * SampleRate);
                float durSec = n.DurationBeats * beatSec;
                AddRecorderNote(buf, startSample, totalSamples, MidiToFreq(n.Midi), durSec, 0.23f, i * 17);
            }

            // 4. Gentle 4-tap circular hall reverb (wraps cleanly modulo totalSamples for seamless looping)
            ApplyCircularReverb(buf, totalSamples);

            // Normalize conservatively so calm music leaves plenty of headroom for 3D nature & foley
            float peak = 0.001f;
            for (int i = 0; i < totalSamples; i++)
            {
                float a = Mathf.Abs(buf[i]);
                if (a > peak) peak = a;
            }
            float norm = 0.44f / peak;
            for (int i = 0; i < totalSamples; i++)
            {
                buf[i] = float.IsFinite(buf[i]) ? buf[i] * norm : 0f;
            }

            AudioClip clip = AudioClip.Create("MUS_MedievalPeace", totalSamples, 1, SampleRate, false);
            clip.SetData(buf, 0);
            return clip;
        }

        private static void AddVielleDrone(float[] buf, int start, int len, int totalSamples, float freq, float amp)
        {
            float dt = 1f / SampleRate;
            float fadeSec = 0.18f;
            int fadeSamples = Mathf.Min(len / 3, Mathf.RoundToInt(fadeSec * SampleRate));

            for (int i = 0; i < len; i++)
            {
                float t = i * dt;
                float env = 1f;
                if (i < fadeSamples) env = Mathf.Sin(((float)i / fadeSamples) * Mathf.PI * 0.5f);
                else if (i > len - fadeSamples) env = Mathf.Sin(((float)(len - i) / fadeSamples) * Mathf.PI * 0.5f);

                float bowed = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.68f
                    + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.22f
                    + Mathf.Sin(2f * Mathf.PI * freq * 3f * t) * 0.10f;
                float shimmer = 0.90f + 0.10f * Mathf.Sin(2f * Mathf.PI * 0.35f * t);
                int idx = (start + i) % totalSamples;
                buf[idx] += bowed * amp * env * shimmer;
            }
        }

        private static void AddLutePluck(float[] buf, int start, int totalSamples, float freq, float durSec, float amp)
        {
            int len = Mathf.RoundToInt(durSec * SampleRate);
            float dt = 1f / SampleRate;
            int attack = Mathf.Max(16, Mathf.RoundToInt(0.004f * SampleRate));
            int release = Mathf.RoundToInt(0.06f * SampleRate);

            for (int i = 0; i < len; i++)
            {
                float t = i * dt;
                float env = Mathf.Exp(-3.6f * t);
                if (i < attack) env *= (float)i / attack;
                if (i > len - release) env *= Mathf.Max(0f, (float)(len - i) / release);

                float p = 2f * Mathf.PI * freq * t;
                // Plucked gut string: fundamental + mellow overtones with progressively faster upper decay
                float wave = Mathf.Sin(p) * 0.62f
                    + Mathf.Sin(p * 2f) * 0.26f * Mathf.Exp(-2.2f * t)
                    + Mathf.Sin(p * 3f) * 0.11f * Mathf.Exp(-5.5f * t)
                    + Mathf.Sin(p * 4f) * 0.05f * Mathf.Exp(-9.0f * t);

                int idx = (start + i) % totalSamples;
                buf[idx] += wave * amp * env;
            }
        }

        private static void AddRecorderNote(float[] buf, int start, int totalSamples, float freq, float durSec, float amp, int seed)
        {
            int len = Mathf.RoundToInt(durSec * SampleRate);
            float dt = 1f / SampleRate;
            int attack = Mathf.RoundToInt(0.032f * SampleRate);
            int release = Mathf.Min(len / 3, Mathf.RoundToInt(0.085f * SampleRate));
            float phase = 0f;
            float lpBreath = 0f;
            uint rng = (uint)(seed * 747796405 + 1234567);

            for (int i = 0; i < len; i++)
            {
                float t = i * dt;
                float vibDepth = t > 0.16f ? Mathf.Clamp01((t - 0.16f) / 0.18f) * 0.0055f : 0f;
                float instFreq = freq * (1f + vibDepth * Mathf.Sin(2f * Mathf.PI * 4.8f * t));
                phase += 2f * Mathf.PI * instFreq * dt;

                float env = 1f;
                if (i < attack) env = Mathf.Sin(((float)i / attack) * Mathf.PI * 0.5f);
                else if (i > len - release) env = Mathf.Sin(((float)(len - i) / release) * Mathf.PI * 0.5f);

                // Warm wooden recorder body (hollow odd/even blend)
                float flute = Mathf.Sin(phase) * 0.78f
                    + Mathf.Sin(phase * 2f) * 0.18f
                    + Mathf.Sin(phase * 3f) * 0.06f;

                // Soft breath chiff on note onset
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng >> 8) / 8388607.5f) - 1f;
                lpBreath = lpBreath * 0.72f + white * 0.28f;
                float chiff = lpBreath * 0.14f * Mathf.Exp(-18f * t);

                int idx = (start + i) % totalSamples;
                buf[idx] += (flute + chiff) * amp * env;
            }
        }

        private static void ApplyCircularReverb(float[] buf, int totalSamples)
        {
            int[] tapDelays =
            {
                Mathf.RoundToInt(0.047f * SampleRate),
                Mathf.RoundToInt(0.083f * SampleRate),
                Mathf.RoundToInt(0.131f * SampleRate),
                Mathf.RoundToInt(0.193f * SampleRate)
            };
            float[] tapGains = { 0.14f, 0.10f, 0.07f, 0.045f };

            float[] wet = new float[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                float sum = 0f;
                for (int k = 0; k < tapDelays.Length; k++)
                {
                    int srcIdx = (i - tapDelays[k] + totalSamples) % totalSamples;
                    sum += buf[srcIdx] * tapGains[k];
                }
                wet[i] = sum;
            }

            for (int i = 0; i < totalSamples; i++)
            {
                buf[i] = buf[i] * 0.90f + wet[i] * 0.65f;
            }
        }

        private static float MidiToFreq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
    }
}
