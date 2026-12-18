using UnityEngine;

namespace SunnySettlers.Audio
{
    /// <summary>
    /// Procedural PCM foley, vocal combat cries, woodland birds, musical stingers, and seamless nature ambience synthesizer.
    /// Zero allocations or locks at runtime; all clips are synthesized cleanly during startup.
    /// </summary>
    public static class ProceduralSfxSynthesizer
    {
        private const int SfxRate = 44100;
        private const int AmbRate = 44100;
        private const float TwoPi = 6.28318530718f;

        // =====================================================================
        // NATURE & BATTLE AMBIENCE LOOPS
        // =====================================================================

        public static AudioClip CreateRiverFlowLoop(float durSec = 5.0f)
        {
            int n = Mathf.Max(256, Mathf.RoundToInt(AmbRate * durSec));
            int overlap = Mathf.Clamp(Mathf.RoundToInt(AmbRate * 0.45f), 16, n / 3);
            int total = n + overlap;
            float[] ext = new float[total];

            uint rng = 918273u;
            PinkNoise pink = default;
            Biquad bpLow = default, bpMid = default, bpHigh = default;
            bpLow.SetLowPass(260f, 0.72f, AmbRate);
            bpMid.SetBandPass(840f, 0.85f, AmbRate);
            bpHigh.SetBandPass(2350f, 0.90f, AmbRate);

            float eddyCycles = Mathf.Max(1f, Mathf.Round(durSec * 0.40f));
            float trickleCycles = Mathf.Max(1f, Mathf.Round(durSec * 1.10f));

            for (int i = 0; i < total; i++)
            {
                float u = (float)i / n;
                float p = pink.Next(ref rng);

                float lowFlow = bpLow.Process(p);
                float midFlow = bpMid.Process(p);
                float highShimmer = bpHigh.Process(p);

                float eddy = 0.80f + 0.20f * Mathf.Sin(TwoPi * eddyCycles * u + 0.45f * Mathf.Sin(TwoPi * u));
                float trickle = 0.72f + 0.28f * Mathf.Sin(TwoPi * trickleCycles * u + 1.1f);

                ext[i] = (lowFlow * 0.62f + midFlow * 0.42f * trickle + highShimmer * 0.14f) * eddy;
            }

            // Scatter gentle resonant water bubble pops across the full extended buffer
            int bubbleCount = Mathf.Max(12, Mathf.RoundToInt(durSec * 8.5f));
            for (int b = 0; b < bubbleCount; b++)
            {
                float startSec = (b + 0.15f + 0.70f * NextUnit(ref rng)) * (durSec / bubbleCount);
                float bDur = 0.018f + 0.022f * NextUnit(ref rng);
                float f0 = 360f + 460f * NextUnit(ref rng);
                float f1 = f0 * (1.55f + 0.55f * NextUnit(ref rng));
                float amp = 0.07f + 0.07f * NextUnit(ref rng);
                AddWaterBubble(ext, startSec, bDur, f0, f1, amp, AmbRate);
            }

            float[] data = CrossfadeLoopExtract(ext, n, overlap);
            return BuildClip("AMB_RiverFlow", data, AmbRate, 0.30f, false);
        }

        public static AudioClip CreateForestWindLoop(float durSec = 6.0f)
        {
            int n = Mathf.Max(256, Mathf.RoundToInt(AmbRate * durSec));
            int overlap = Mathf.Clamp(Mathf.RoundToInt(AmbRate * 0.55f), 16, n / 3);
            int total = n + overlap;
            float[] ext = new float[total];

            uint rng = 441987u;
            PinkNoise pinkA = default, pinkB = default;
            Biquad airLow = default, airBreath = default;
            Biquad leafHp = default, leafShelf = default, leafLp = default;

            airLow.SetLowPass(175f, 0.68f, AmbRate);
            airBreath.SetBandPass(360f, 0.75f, AmbRate);
            leafHp.SetHighPass(1050f, 0.70f, AmbRate);
            leafShelf.SetHighShelf(2700f, -6.5f, AmbRate);
            leafLp.SetLowPass(5800f, 0.70f, AmbRate);

            float gustCyclesA = Mathf.Max(1f, Mathf.Round(durSec * 0.20f));
            float gustCyclesB = Mathf.Max(1f, Mathf.Round(durSec * 0.36f));
            float flutterCycles = Mathf.Max(1f, Mathf.Round(durSec * 0.85f));

            for (int i = 0; i < total; i++)
            {
                float u = (float)i / n;
                float pA = pinkA.Next(ref rng);
                float pB = pinkB.Next(ref rng);

                float lowSwell = airLow.Process(pA);
                float midAir = airBreath.Process(pA);
                float leaves = leafLp.Process(leafShelf.Process(leafHp.Process(pB)));

                float gust = 0.48f
                    + 0.32f * Mathf.Sin(TwoPi * gustCyclesA * u)
                    + 0.20f * Mathf.Sin(TwoPi * gustCyclesB * u + 1.25f);
                float leafFlutter = 0.62f + 0.38f * Mathf.Sin(TwoPi * flutterCycles * u + 0.7f);

                ext[i] = (lowSwell * 0.56f + midAir * 0.24f * gust + leaves * 0.36f * gust * leafFlutter);
            }

            float[] data = CrossfadeLoopExtract(ext, n, overlap);
            return BuildClip("AMB_ForestWind", data, AmbRate, 0.25f, false);
        }

        public static AudioClip CreateBattleAmbianceLoop(float durSec = 4.5f)
        {
            int n = Mathf.Max(256, Mathf.RoundToInt(AmbRate * durSec));
            int overlap = Mathf.Clamp(Mathf.RoundToInt(AmbRate * 0.38f), 16, n / 3);
            int total = n + overlap;
            float[] ext = new float[total];

            uint rng = 773311u;
            PinkNoise pink = default;
            Biquad rumbleLp = default, clamorBp = default, distLp = default;
            rumbleLp.SetLowPass(280f, 0.72f, AmbRate);
            clamorBp.SetBandPass(640f, 0.85f, AmbRate);
            distLp.SetLowPass(2500f, 0.70f, AmbRate);

            for (int i = 0; i < total; i++)
            {
                float u = (float)i / n;
                float p = pink.Next(ref rng);
                float swell = 0.76f + 0.24f * Mathf.Sin(TwoPi * 2f * u + 0.4f);
                ext[i] = rumbleLp.Process(p) * 0.48f + clamorBp.Process(p) * 0.22f * swell;
            }

            // Distant varied steel rings (filtered gently for distance)
            float[] clangTimes = { 0.14f, 0.58f, 1.02f, 1.48f, 1.94f, 2.38f, 2.84f, 3.32f, 3.76f, 4.18f };
            for (int c = 0; c < clangTimes.Length; c++)
            {
                float startSec = clangTimes[c] * (durSec / 4.5f);
                int start = Mathf.RoundToInt(startSec * AmbRate);
                float baseF = 980f + (c % 5) * 195f;
                int len = Mathf.RoundToInt(0.22f * AmbRate);
                float amp = 0.16f + (c % 3) * 0.04f;
                for (int i = 0; i < len && start + i < total; i++)
                {
                    float t = (float)i / AmbRate;
                    float attack = Mathf.Min(1f, t / 0.002f);
                    float s = Mathf.Sin(TwoPi * baseF * t) * 0.45f * Mathf.Exp(-14f * t)
                        + Mathf.Sin(TwoPi * baseF * 1.63f * t) * 0.30f * Mathf.Exp(-19f * t)
                        + Mathf.Sin(TwoPi * baseF * 2.41f * t) * 0.18f * Mathf.Exp(-26f * t);
                    ext[start + i] += s * attack * amp;
                }
            }

            // Muted war drum & shield thuds
            float[] drumTimes = { 0.32f, 0.96f, 1.68f, 2.22f, 2.98f, 3.55f, 4.05f };
            for (int d = 0; d < drumTimes.Length; d++)
            {
                float startSec = drumTimes[d] * (durSec / 4.5f);
                int start = Mathf.RoundToInt(startSec * AmbRate);
                int len = Mathf.RoundToInt(0.18f * AmbRate);
                float fStart = 96f + (d % 3) * 12f;
                float phase = 0f;
                for (int i = 0; i < len && start + i < total; i++)
                {
                    float t = (float)i / AmbRate;
                    float f = Mathf.Lerp(fStart, 46f, Mathf.Clamp01(t / 0.14f));
                    phase += TwoPi * f / AmbRate;
                    float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-16f * t);
                    ext[start + i] += Mathf.Sin(phase) * env * 0.28f;
                }
            }

            // Soften entire skirmish mix slightly for natural distance perspective
            for (int i = 0; i < total; i++)
                ext[i] = distLp.Process(ext[i]);

            float[] data = CrossfadeLoopExtract(ext, n, overlap);
            return BuildClip("AMB_BattleSkirmish", data, AmbRate, 0.42f, false);
        }

        // =====================================================================
        // WOODLAND SONGBIRDS
        // =====================================================================

        public static AudioClip[] CreateBirdChirpVariations()
        {
            return new[]
            {
                BuildBirdRobin(),
                BuildBirdFinchTrill(),
                BuildBirdThrushCall()
            };
        }

        private static AudioClip BuildBirdRobin()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.50f);
            float[] data = new float[n];
            AddBirdSyllable(data, 0.02f, 0.11f, 2280f, 3020f, 24f, 0.45f, 101u);
            AddBirdSyllable(data, 0.15f, 0.13f, 2720f, 3380f, 28f, 0.42f, 202u);
            AddBirdSyllable(data, 0.30f, 0.09f, 2540f, 2860f, 20f, 0.36f, 303u);
            AddBirdSyllable(data, 0.40f, 0.09f, 3080f, 2420f, 22f, 0.34f, 404u);

            float[] echoed = ApplyHallReverb(data, SfxRate, 0.20f, 0.52f, 0.55f, 0.16f);
            return BuildClip("SFX_BirdRobin", echoed, SfxRate, 0.32f);
        }

        private static AudioClip BuildBirdFinchTrill()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.46f);
            float[] data = new float[n];
            // Rapid cheerful 6-syllable finch trill
            for (int k = 0; k < 6; k++)
            {
                float start = 0.015f + k * 0.068f;
                float fStart = 3180f - k * 110f;
                float fEnd = fStart - 480f;
                float amp = 0.42f * Mathf.Sin(((k + 0.8f) / 7f) * Mathf.PI);
                AddBirdSyllable(data, start, 0.058f, fStart, fEnd, 36f, amp, (uint)(500 + k * 37));
            }

            float[] echoed = ApplyHallReverb(data, SfxRate, 0.18f, 0.50f, 0.55f, 0.15f);
            return BuildClip("SFX_BirdFinch", echoed, SfxRate, 0.30f);
        }

        private static AudioClip BuildBirdThrushCall()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.50f);
            float[] data = new float[n];
            // Rich flute-like double-syrinx woodland phrase
            AddBirdSyllable(data, 0.02f, 0.15f, 1760f, 2240f, 14f, 0.46f, 601u, 11f);
            AddBirdSyllable(data, 0.19f, 0.14f, 2140f, 1860f, 12f, 0.42f, 602u, 9f);
            AddBirdSyllable(data, 0.35f, 0.13f, 1940f, 2460f, 16f, 0.38f, 603u, 13f);

            float[] echoed = ApplyHallReverb(data, SfxRate, 0.24f, 0.55f, 0.58f, 0.18f);
            return BuildClip("SFX_BirdThrush", echoed, SfxRate, 0.32f);
        }

        // =====================================================================
        // COMBAT FOLEY & VOCALS
        // =====================================================================

        public static AudioClip[] CreateSwordClashVariations()
        {
            return new[]
            {
                BuildSwordClash("SFX_SwordClash0", 1180f, 0.24f, 101),
                BuildSwordClash("SFX_SwordClash1", 1440f, 0.26f, 202),
                BuildSwordClash("SFX_SwordClash2", 1710f, 0.22f, 303)
            };
        }

        private static AudioClip BuildSwordClash(string name, float f0, float dur, int seed)
        {
            int n = Mathf.RoundToInt(SfxRate * dur);
            float[] data = new float[n];
            uint rng = (uint)seed * 2654435761u + 99u;

            PinkNoise pink = default;
            Biquad bpScrapeA = default, bpScrapeB = default;
            bpScrapeA.SetBandPass(2650f, 2.2f, SfxRate);
            bpScrapeB.SetBandPass(4300f, 2.4f, SfxRate);

            // Inharmonic steel modal ratios
            float[] ratios = { 1.00f, 1.62f, 2.31f, 3.47f, 4.89f };
            float[] decays = { 12f, 16f, 21f, 28f, 36f };
            float[] gains = { 0.42f, 0.34f, 0.24f, 0.16f, 0.10f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);

                // Crisp metallic scrape burst with slight micro-chatter
                float scrapeMod = 0.72f + 0.28f * Mathf.Sin(TwoPi * 95f * t);
                float scrape = (bpScrapeA.Process(p) * 0.65f + bpScrapeB.Process(p) * 0.45f)
                    * Mathf.Exp(-34f * t) * scrapeMod;

                float ring = 0f;
                for (int m = 0; m < ratios.Length; m++)
                {
                    float freq = f0 * ratios[m];
                    float shimmer = Mathf.Sin(TwoPi * (freq + 4.5f) * t) * 0.25f;
                    ring += (Mathf.Sin(TwoPi * freq * t) * 0.85f + shimmer) * gains[m] * Mathf.Exp(-decays[m] * t);
                }

                float hiltShock = Mathf.Sin(TwoPi * 175f * t) * Mathf.Exp(-42f * t) * 0.22f;
                data[i] = scrape * 0.85f + ring * 0.75f + hiltShock;
            }
            return BuildClip(name, data, SfxRate, 0.56f);
        }

        public static AudioClip CreateShieldParry()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.24f);
            float[] data = new float[n];
            uint rng = 5511u;
            PinkNoise pink = default;
            Biquad bpCrackA = default, bpCrackB = default;
            bpCrackA.SetBandPass(1420f, 1.8f, SfxRate);
            bpCrackB.SetBandPass(3050f, 2.0f, SfxRate);

            float oakPhase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float fOak = Mathf.Lerp(155f, 64f, Mathf.Clamp01(t / 0.14f));
                oakPhase += TwoPi * fOak / SfxRate;

                float oakThump = Mathf.Sin(oakPhase) * Mathf.Exp(-15f * t) * 0.68f
                    + Mathf.Sin(TwoPi * 265f * t) * Mathf.Exp(-24f * t) * 0.30f;
                float bossRing = (Mathf.Sin(TwoPi * 860f * t) * 0.34f * Mathf.Exp(-19f * t)
                    + Mathf.Sin(TwoPi * 1580f * t) * 0.20f * Mathf.Exp(-26f * t)
                    + Mathf.Sin(TwoPi * 2410f * t) * 0.12f * Mathf.Exp(-34f * t));

                float p = pink.Next(ref rng);
                float crack = (bpCrackA.Process(p) * 0.7f + bpCrackB.Process(p) * 0.45f) * Mathf.Exp(-42f * t);

                data[i] = oakThump + bossRing + crack * 0.65f;
            }
            return BuildClip("SFX_ShieldParry", data, SfxRate, 0.50f);
        }

        public static AudioClip[] CreateWarScreamVariations()
        {
            return new[]
            {
                BuildWarScream("SFX_WarScream0", 155f, 198f, 172f, 680f, 1180f, 2520f, 0.38f, 11),
                BuildWarScream("SFX_WarScream1", 182f, 158f, 138f, 730f, 1280f, 2640f, 0.40f, 23),
                BuildWarScream("SFX_WarScream2", 134f, 174f, 146f, 580f, 1040f, 2360f, 0.40f, 37)
            };
        }

        private static AudioClip BuildWarScream(
            string name,
            float fStart,
            float fMid,
            float fEnd,
            float f1Base,
            float f2Base,
            float f3Base,
            float dur,
            int seed)
        {
            int n = Mathf.RoundToInt(SfxRate * dur);
            float[] data = new float[n];
            uint rng = (uint)seed * 98765u + 17u;
            PinkNoise pink = default;

            Biquad bpF1 = default, bpF2 = default, bpF3 = default;
            Biquad breathLp = default, warmLp = default;
            bpF1.SetBandPass(f1Base, 5.8f, SfxRate);
            bpF2.SetBandPass(f2Base, 7.5f, SfxRate);
            bpF3.SetBandPass(f3Base, 9.5f, SfxRate);
            breathLp.SetLowPass(2600f, 0.70f, SfxRate);
            warmLp.SetLowPass(3500f, 0.70f, SfxRate);

            float glottalPhase = 0f;
            float subPhase = 0f;
            float prevGlottal = 0f;

            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float env = u < 0.14f
                    ? Mathf.Sin((u / 0.14f) * Mathf.PI * 0.5f)
                    : Mathf.Pow(Mathf.Max(0f, 1f - (u - 0.14f) / 0.86f), 0.78f);

                float pitch = u < 0.45f
                    ? Mathf.Lerp(fStart, fMid, u / 0.45f)
                    : Mathf.Lerp(fMid, fEnd, (u - 0.45f) / 0.55f);
                pitch += Mathf.Sin(u * TwoPi * 2.8f) * 4.5f;

                // Subtle organic jitter
                float jitter = 1f + (NextWhite(ref rng) * 0.004f);
                glottalPhase += (pitch * jitter) / SfxRate;
                if (glottalPhase >= 1f) glottalPhase -= Mathf.Floor(glottalPhase);

                subPhase += (pitch * 0.5f) / SfxRate;
                if (subPhase >= 1f) subPhase -= Mathf.Floor(subPhase);

                float g = RosenbergGlottalPulse(glottalPhase);
                float gDeriv = (g - prevGlottal) * 6.5f;
                prevGlottal = g;

                float growl = Mathf.Sin(TwoPi * subPhase) * 0.12f;
                float breath = breathLp.Process(pink.Next(ref rng)) * 0.24f;
                float source = gDeriv + growl + breath;

                // Periodically update vowel opening slightly without per-sample trig cost
                if ((i & 63) == 0)
                {
                    float open = Mathf.Sin(u * Mathf.PI);
                    bpF1.SetBandPass(f1Base * (0.94f + 0.12f * open), 5.8f, SfxRate);
                    bpF2.SetBandPass(f2Base * (1.03f - 0.08f * u), 7.5f, SfxRate);
                }

                float v1 = bpF1.Process(source) * 1.15f;
                float v2 = bpF2.Process(source) * 0.62f;
                float v3 = bpF3.Process(source) * 0.28f;

                data[i] = warmLp.Process(v1 + v2 + v3 + breath * 0.18f) * env;
            }

            float[] echoed = ApplyHallReverb(data, SfxRate, 0.14f, 0.45f, 0.60f, 0.12f);
            return BuildClip(name, echoed, SfxRate, 0.44f);
        }

        public static AudioClip CreateSoldierDefeat()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.38f);
            float[] data = new float[n];
            uint rng = 9941u;
            PinkNoise pink = default;

            Biquad bpF1 = default, bpF2 = default, bpF3 = default;
            Biquad breathLp = default, leatherBp = default, warmLp = default;
            bpF1.SetBandPass(485f, 5.5f, SfxRate);
            bpF2.SetBandPass(930f, 7.0f, SfxRate);
            bpF3.SetBandPass(2120f, 9.0f, SfxRate);
            breathLp.SetLowPass(2200f, 0.70f, SfxRate);
            leatherBp.SetBandPass(1150f, 1.5f, SfxRate);
            warmLp.SetLowPass(3000f, 0.70f, SfxRate);

            float gPhase = 0f, thudPhase = 0f, prevG = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / SfxRate;

                // Descending defeat grunt
                float f0 = Mathf.Lerp(138f, 82f, u);
                gPhase += f0 / SfxRate;
                if (gPhase >= 1f) gPhase -= Mathf.Floor(gPhase);

                float g = RosenbergGlottalPulse(gPhase);
                float gDeriv = (g - prevG) * 6.0f;
                prevG = g;

                float breath = breathLp.Process(pink.Next(ref rng)) * 0.28f;
                float src = gDeriv + breath;
                float gruntEnv = Mathf.Sin(Mathf.Clamp01(u / 0.78f) * Mathf.PI);
                float vocal = (bpF1.Process(src) * 1.1f + bpF2.Process(src) * 0.55f + bpF3.Process(src) * 0.22f) * gruntEnv;

                // Body/armor fall thud
                float ft = Mathf.Max(0f, t - 0.11f);
                float thud = 0f;
                if (t >= 0.11f)
                {
                    thudPhase += TwoPi * Mathf.Lerp(108f, 44f, Mathf.Clamp01(ft / 0.15f)) / SfxRate;
                    thud = Mathf.Sin(thudPhase) * Mathf.Exp(-14f * ft) * 0.62f;
                }
                float clatter = leatherBp.Process(pink.Next(ref rng)) * 0.34f * Mathf.Exp(-18f * ft) * (t >= 0.10f ? 1f : 0f);

                data[i] = warmLp.Process(vocal * 0.75f + thud + clatter);
            }
            return BuildClip("SFX_SoldierDefeat", data, SfxRate, 0.45f);
        }

        public static AudioClip CreateSiegeImpact()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.36f);
            float[] data = new float[n];
            uint rng = 6123u;
            PinkNoise pink = default;
            Biquad rubbleLp = default, snapBp = default;
            rubbleLp.SetLowPass(340f, 0.72f, SfxRate);
            snapBp.SetBandPass(1550f, 1.8f, SfxRate);

            float boomPhase = 0f;
            float[] snapTimes = { 0.00f, 0.036f, 0.088f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);

                // Deep low-end thump
                float fBoom = Mathf.Lerp(112f, 36f, Mathf.Clamp01(t / 0.20f));
                boomPhase += TwoPi * fBoom / SfxRate;
                float boom = Mathf.Sin(boomPhase) * Mathf.Exp(-11f * t) * 0.72f
                    + Mathf.Sin(TwoPi * 56f * t) * Mathf.Exp(-15f * t) * 0.32f;

                // Multi-stage timber snaps
                float snapSum = 0f;
                float snapNoise = snapBp.Process(p);
                for (int s = 0; s < snapTimes.Length; s++)
                {
                    if (t >= snapTimes[s])
                    {
                        float st = t - snapTimes[s];
                        float wGain = 1f - s * 0.22f;
                        snapSum += (snapNoise * Mathf.Exp(-55f * st) * 0.65f
                            + Mathf.Sin(TwoPi * (410f - s * 65f) * st) * Mathf.Exp(-38f * st) * 0.30f) * wGain;
                    }
                }

                // Stone/rubble rumble bed
                float rubble = rubbleLp.Process(p) * Mathf.Exp(-6.5f * t) * 0.62f;
                data[i] = boom + snapSum * 0.55f + rubble;
            }

            // Tumbling stone/rubble grains
            for (int g = 0; g < 8; g++)
            {
                float gt = 0.04f + g * 0.035f + 0.015f * NextUnit(ref rng);
                float gAmp = 0.24f * (1f - g / 9f);
                AddNoiseGrain(data, gt, 0.025f, 750f + (g % 4) * 320f, gAmp, ref rng, SfxRate);
            }

            return BuildClip("SFX_SiegeImpact", data, SfxRate, 0.54f);
        }

        public static AudioClip CreateBuildingCollapse()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.78f);
            float[] data = new float[n];
            uint rng = 33991u;
            PinkNoise pink = default;
            Biquad rumbleLp = default, midLp = default, snapBp = default;
            rumbleLp.SetLowPass(190f, 0.75f, SfxRate);
            midLp.SetLowPass(520f, 0.70f, SfxRate);
            snapBp.SetBandPass(1340f, 1.7f, SfxRate);

            float p1 = 0f, p2 = 0f;
            float[] snapTimes = { 0.015f, 0.11f, 0.22f, 0.34f, 0.48f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);

                // Primary + secondary heavy structural drops
                p1 += TwoPi * Mathf.Lerp(92f, 32f, Mathf.Clamp01(t / 0.35f)) / SfxRate;
                float drop1 = Mathf.Sin(p1) * Mathf.Exp(-5.8f * t) * 0.62f;

                float drop2 = 0f;
                if (t >= 0.24f)
                {
                    float t2 = t - 0.24f;
                    p2 += TwoPi * Mathf.Lerp(84f, 34f, Mathf.Clamp01(t2 / 0.28f)) / SfxRate;
                    drop2 = Mathf.Sin(p2) * Mathf.Exp(-7.5f * t2) * 0.45f;
                }

                // Continuous dust & masonry rumble
                float rumble = (rumbleLp.Process(p) * 0.68f + midLp.Process(p) * 0.38f) * Mathf.Exp(-2.9f * t);

                // Staggered timber snaps
                float snaps = 0f;
                float snNoise = snapBp.Process(p);
                for (int s = 0; s < snapTimes.Length; s++)
                {
                    if (t >= snapTimes[s])
                    {
                        float st = t - snapTimes[s];
                        float decay = Mathf.Exp(-42f * st);
                        snaps += (snNoise * 0.65f + Mathf.Sin(TwoPi * (260f + (s % 3) * 110f) * st) * 0.35f) * decay * (1f - s * 0.12f);
                    }
                }

                data[i] = drop1 + drop2 + rumble * 0.85f + snaps * 0.48f;
            }

            // Tumbling stone/rubble grains across collapse duration
            for (int g = 0; g < 22; g++)
            {
                float gt = 0.03f + g * 0.031f + 0.012f * NextUnit(ref rng);
                float gAmp = 0.26f * Mathf.Exp(-2.4f * gt);
                AddNoiseGrain(data, gt, 0.028f, 680f + (g % 5) * 310f, gAmp, ref rng, SfxRate);
            }

            return BuildClip("SFX_BuildingCollapse", data, SfxRate, 0.60f);
        }

        // =====================================================================
        // SETTLEMENT WORK FOLEY
        // =====================================================================

        public static AudioClip[] CreateBuilderHammerVariations()
        {
            return new[]
            {
                BuildHammer("SFX_Hammer0", 192f, 920f, 3701u),
                BuildHammer("SFX_Hammer1", 168f, 830f, 4903u)
            };
        }

        private static AudioClip BuildHammer(string name, float woodF, float nailF, uint seed)
        {
            int n = Mathf.RoundToInt(SfxRate * 0.11f);
            float[] data = new float[n];
            uint rng = seed;
            PinkNoise pink = default;
            Biquad tapBp = default;
            tapBp.SetBandPass(1750f, 1.8f, SfxRate);

            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                p += TwoPi * Mathf.Lerp(woodF * 1.45f, woodF * 0.74f, Mathf.Clamp01(t / 0.075f)) / SfxRate;

                // Modal wood beam resonances
                float wood = Mathf.Sin(p) * 0.56f * Mathf.Exp(-34f * t)
                    + Mathf.Sin(TwoPi * (woodF * 1.65f) * t) * 0.28f * Mathf.Exp(-44f * t)
                    + Mathf.Sin(TwoPi * (woodF * 2.85f) * t) * 0.16f * Mathf.Exp(-58f * t);

                // Steel nail ring
                float nail = Mathf.Sin(TwoPi * nailF * t) * 0.22f * Mathf.Exp(-48f * t)
                    + Mathf.Sin(TwoPi * (nailF * 2.32f) * t) * 0.10f * Mathf.Exp(-65f * t);

                float tap = tapBp.Process(pink.Next(ref rng)) * 0.35f * Mathf.Exp(-72f * t);
                data[i] = wood + nail + tap;
            }
            return BuildClip(name, data, SfxRate, 0.46f);
        }

        public static AudioClip CreateBuilderSaw()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.26f);
            float[] data = new float[n];
            uint rng = 2281u;
            PinkNoise pink = default;
            Biquad woodBodyA = default, woodBodyB = default, bladeEdge = default;
            woodBodyA.SetBandPass(460f, 3.2f, SfxRate);
            woodBodyB.SetBandPass(1180f, 2.6f, SfxRate);
            bladeEdge.SetBandPass(3100f, 1.9f, SfxRate);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);

                // Forward saw stroke (0..0.125s) + shorter return stroke (0.135..0.255s)
                float strokeEnv = 0f;
                float toothRate = 36f;
                if (t < 0.125f)
                {
                    float u = t / 0.125f;
                    strokeEnv = Mathf.Sin(u * Mathf.PI);
                    toothRate = 38f;
                }
                else if (t >= 0.135f)
                {
                    float u = (t - 0.135f) / 0.125f;
                    strokeEnv = Mathf.Sin(u * Mathf.PI) * 0.72f;
                    toothRate = 31f;
                }

                float teeth = 0.58f + 0.42f * Mathf.Sin(TwoPi * toothRate * t);
                float body = woodBodyA.Process(p) * 0.65f + woodBodyB.Process(p) * 0.45f;
                float edge = bladeEdge.Process(p) * 0.30f;

                data[i] = (body + edge) * strokeEnv * teeth;
            }
            return BuildClip("SFX_BuilderSaw", data, SfxRate, 0.28f);
        }

        public static AudioClip CreateAxeChop()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.15f);
            float[] data = new float[n];
            uint rng = 4111u;
            PinkNoise pink = default;
            Biquad chipBpA = default, chipBpB = default;
            chipBpA.SetBandPass(1380f, 1.9f, SfxRate);
            chipBpB.SetBandPass(2750f, 2.0f, SfxRate);

            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                p += TwoPi * Mathf.Lerp(215f, 92f, Mathf.Clamp01(t / 0.09f)) / SfxRate;

                float trunk = Mathf.Sin(p) * 0.65f * Mathf.Exp(-26f * t)
                    + Mathf.Sin(TwoPi * 320f * t) * 0.30f * Mathf.Exp(-36f * t)
                    + Mathf.Sin(TwoPi * 635f * t) * 0.16f * Mathf.Exp(-48f * t);

                float nSample = pink.Next(ref rng);
                float splinterBurst = 1f + 0.35f * Mathf.Sin(TwoPi * 140f * t);
                float chip = (chipBpA.Process(nSample) * 0.65f + chipBpB.Process(nSample) * 0.40f)
                    * Mathf.Exp(-48f * t) * splinterBurst;

                data[i] = trunk + chip * 0.55f;
            }
            return BuildClip("SFX_AxeChop", data, SfxRate, 0.48f);
        }

        public static AudioClip CreateTreeFall()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.85f);
            float[] data = new float[n];
            uint rng = 5289u;
            PinkNoise pink = default;
            Biquad creakBp = default, swooshLowBp = default, swooshHighBp = default, earthLp = default;
            creakBp.SetBandPass(880f, 2.6f, SfxRate);
            swooshLowBp.SetBandPass(740f, 1.1f, SfxRate);
            swooshHighBp.SetBandPass(1880f, 1.3f, SfxRate);
            earthLp.SetLowPass(300f, 0.72f, SfxRate);

            float thudPhase1 = 0f, thudPhase2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);

                // 0..0.34s: timber creak & fiber crackle
                float creak = 0f;
                if (t < 0.34f)
                {
                    float u = t / 0.34f;
                    float creakEnv = Mathf.Sin(u * Mathf.PI);
                    float stickSlip = Mathf.Max(0f, Mathf.Sin(TwoPi * (26f - u * 12f) * t));
                    float groan = Mathf.Sin(TwoPi * Mathf.Lerp(285f, 145f, u) * t) * 0.30f;
                    creak = (groan + creakBp.Process(p) * 0.55f * stickSlip) * creakEnv * 0.72f;
                }

                // 0.18..0.64s: sweeping foliage rush
                float swoosh = 0f;
                if (t >= 0.18f && t <= 0.66f)
                {
                    float u = (t - 0.18f) / 0.48f;
                    float sEnv = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.2f);
                    swoosh = (swooshLowBp.Process(p) * 0.58f + swooshHighBp.Process(p) * 0.48f) * sEnv * 0.68f;
                }

                // Double-bounce trunk thud (0.52s primary, 0.68s bounce)
                float thud = 0f;
                if (t >= 0.52f)
                {
                    float dt1 = t - 0.52f;
                    thudPhase1 += TwoPi * Mathf.Lerp(74f, 38f, Mathf.Clamp01(dt1 / 0.14f)) / SfxRate;
                    thud += (Mathf.Sin(thudPhase1) * 0.72f + Mathf.Sin(TwoPi * 138f * dt1) * 0.25f) * Mathf.Exp(-14f * dt1);
                    thud += earthLp.Process(p) * Mathf.Exp(-18f * dt1) * 0.45f;
                }
                if (t >= 0.68f)
                {
                    float dt2 = t - 0.68f;
                    thudPhase2 += TwoPi * Mathf.Lerp(86f, 46f, Mathf.Clamp01(dt2 / 0.10f)) / SfxRate;
                    thud += Mathf.Sin(thudPhase2) * Mathf.Exp(-22f * dt2) * 0.36f;
                }

                data[i] = creak + swoosh + thud;
            }
            return BuildClip("SFX_TreeFall", data, SfxRate, 0.50f);
        }

        public static AudioClip CreatePickaxeMine()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.16f);
            float[] data = new float[n];
            uint rng = 7102u;
            PinkNoise pink = default;
            Biquad rockBp = default, stoneLp = default;
            rockBp.SetBandPass(2350f, 1.8f, SfxRate);
            stoneLp.SetLowPass(420f, 0.72f, SfxRate);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);

                // Steel pick head modal ring
                float ring = Mathf.Sin(TwoPi * 1840f * t) * 0.48f * Mathf.Exp(-22f * t)
                    + Mathf.Sin(TwoPi * 3060f * t) * 0.28f * Mathf.Exp(-30f * t)
                    + Mathf.Sin(TwoPi * 4620f * t) * 0.14f * Mathf.Exp(-42f * t);

                // Granite impact body + chip transient
                float thump = Mathf.Sin(TwoPi * 140f * t) * Mathf.Exp(-36f * t) * 0.40f
                    + stoneLp.Process(p) * Mathf.Exp(-40f * t) * 0.35f;
                float chip = rockBp.Process(p) * Mathf.Exp(-58f * t) * 0.52f;

                data[i] = ring + thump + chip;
            }

            // Two tiny delayed rock chips
            AddNoiseGrain(data, 0.022f, 0.018f, 2100f, 0.22f, ref rng, SfxRate);
            AddNoiseGrain(data, 0.048f, 0.020f, 1650f, 0.16f, ref rng, SfxRate);

            return BuildClip("SFX_PickaxeMine", data, SfxRate, 0.40f);
        }

        public static AudioClip CreateStoneCrumble()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.50f);
            float[] data = new float[n];
            uint rng = 8392u;
            PinkNoise pink = default;
            Biquad rumbleLp = default, gritBp = default;
            rumbleLp.SetLowPass(250f, 0.72f, SfxRate);
            gritBp.SetBandPass(960f, 1.4f, SfxRate);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);
                data[i] = (rumbleLp.Process(p) * 0.68f + gritBp.Process(p) * 0.34f) * Mathf.Exp(-5.2f * t);
            }

            // Tumbling stone grains
            for (int g = 0; g < 16; g++)
            {
                float gt = 0.015f + g * 0.027f + 0.010f * NextUnit(ref rng);
                float gAmp = 0.28f * Mathf.Exp(-3.5f * gt);
                AddNoiseGrain(data, gt, 0.024f, 620f + (g % 5) * 340f, gAmp, ref rng, SfxRate);
            }

            return BuildClip("SFX_StoneCrumble", data, SfxRate, 0.44f);
        }

        public static AudioClip CreateBowShot()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.20f);
            float[] data = new float[n];
            uint rng = 3005u;
            PinkNoise pink = default;
            Biquad whooshBp = default;
            whooshBp.SetBandPass(1650f, 1.5f, SfxRate);

            float strPhase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float fStr = Mathf.Lerp(350f, 178f, Mathf.Clamp01(t / 0.14f));
                strPhase += TwoPi * fStr / SfxRate;

                // Gut-string harmonic twang + yew limb thump
                float twang = Mathf.Sin(strPhase) * 0.56f * Mathf.Exp(-17f * t)
                    + Mathf.Sin(strPhase * 2f) * 0.24f * Mathf.Exp(-26f * t)
                    + Mathf.Sin(strPhase * 3f) * 0.10f * Mathf.Exp(-38f * t);
                float limb = Mathf.Sin(TwoPi * 138f * t) * Mathf.Exp(-30f * t) * 0.34f;

                float featherEnv = t < 0.12f ? Mathf.Sin((t / 0.12f) * Mathf.PI) : 0f;
                float whoosh = whooshBp.Process(pink.Next(ref rng)) * featherEnv * 0.46f;

                data[i] = twang + limb + whoosh;
            }
            return BuildClip("SFX_BowShot", data, SfxRate, 0.40f);
        }

        public static AudioClip CreateArrowHit()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.10f);
            float[] data = new float[n];
            uint rng = 1298u;
            PinkNoise pink = default;
            Biquad slapBp = default;
            slapBp.SetBandPass(980f, 1.6f, SfxRate);

            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                p += TwoPi * Mathf.Lerp(158f, 74f, Mathf.Clamp01(t / 0.06f)) / SfxRate;

                float thud = Mathf.Sin(p) * 0.68f * Mathf.Exp(-34f * t)
                    + Mathf.Sin(TwoPi * 310f * t) * 0.24f * Mathf.Exp(-44f * t)
                    + Mathf.Sin(TwoPi * 520f * t) * 0.12f * Mathf.Exp(-52f * t);
                float slap = slapBp.Process(pink.Next(ref rng)) * 0.42f * Mathf.Exp(-62f * t);
                data[i] = thud + slap;
            }
            return BuildClip("SFX_ArrowHit", data, SfxRate, 0.38f);
        }

        public static AudioClip CreateFarmScythe()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.20f);
            float[] data = new float[n];
            uint rng = 5577u;
            PinkNoise pink = default;
            Biquad airBp = default, edgeBp = default, stalkBp = default;
            airBp.SetBandPass(920f, 1.3f, SfxRate);
            edgeBp.SetBandPass(2850f, 1.8f, SfxRate);
            stalkBp.SetBandPass(4100f, 2.2f, SfxRate);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float u = (float)i / n;
                float p = pink.Next(ref rng);

                float env = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.25f);
                float swish = airBp.Process(p) * 0.56f + edgeBp.Process(p) * 0.52f;
                float stalks = stalkBp.Process(p) * 0.25f * Mathf.Max(0f, Mathf.Sin(TwoPi * 16f * u));
                float faintSteel = Mathf.Sin(TwoPi * 2140f * t) * 0.04f;

                data[i] = (swish + stalks + faintSteel) * env;
            }
            return BuildClip("SFX_FarmScythe", data, SfxRate, 0.28f);
        }

        public static AudioClip CreateFishingCast()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.38f);
            float[] data = new float[n];
            uint rng = 6421u;
            PinkNoise pink = default;
            Biquad whipLowBp = default, whipHighBp = default, splashBp = default;
            whipLowBp.SetBandPass(620f, 1.4f, SfxRate);
            whipHighBp.SetBandPass(1580f, 1.6f, SfxRate);
            splashBp.SetBandPass(1120f, 1.3f, SfxRate);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);

                // 0..0.17s: supple rod whip sweeping upward
                float whip = 0f;
                if (t < 0.17f)
                {
                    float u = t / 0.17f;
                    float wEnv = Mathf.Sin(u * Mathf.PI);
                    whip = (whipLowBp.Process(p) * (1f - u * 0.65f) + whipHighBp.Process(p) * (0.25f + u * 0.75f)) * wEnv * 0.58f;
                }

                // 0.18s: brief water entry splash
                float splash = 0f;
                if (t >= 0.18f)
                {
                    float st = t - 0.18f;
                    splash = splashBp.Process(p) * Mathf.Exp(-30f * st) * 0.42f;
                }

                data[i] = whip + splash;
            }

            // Two resonant water bubble plops
            AddWaterBubble(data, 0.185f, 0.085f, 310f, 790f, 0.55f, SfxRate);
            AddWaterBubble(data, 0.245f, 0.065f, 510f, 990f, 0.28f, SfxRate);

            return BuildClip("SFX_FishingCast", data, SfxRate, 0.38f);
        }

        public static AudioClip CreateFishingReel()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.28f);
            float[] data = new float[n];
            uint rng = 7890u;
            PinkNoise pink = default;
            Biquad splashLow = default, splashHigh = default;
            splashLow.SetBandPass(880f, 1.3f, SfxRate);
            splashHigh.SetBandPass(2050f, 1.5f, SfxRate);

            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float p = pink.Next(ref rng);
                float env = Mathf.Sin(u * Mathf.PI) * (0.68f + 0.32f * Mathf.Sin(TwoPi * 3.5f * u));
                data[i] = (splashLow.Process(p) * 0.55f + splashHigh.Process(p) * 0.35f) * env;
            }

            // Wooden/brass reel ratchet clicks
            float[] clickTimes = { 0.020f, 0.058f, 0.092f, 0.122f, 0.150f, 0.178f, 0.208f };
            for (int c = 0; c < clickTimes.Length; c++)
            {
                int start = Mathf.RoundToInt(clickTimes[c] * SfxRate);
                int len = Mathf.RoundToInt(0.014f * SfxRate);
                float f = 1350f + (c % 2) * 140f;
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = (float)i / SfxRate;
                    float env = Mathf.Min(1f, t / 0.0005f) * Mathf.Exp(-240f * t);
                    float tick = Mathf.Sin(TwoPi * f * t) * 0.55f + Mathf.Sin(TwoPi * f * 2.15f * t) * 0.30f;
                    data[start + i] += tick * env * 0.42f;
                }
            }

            return BuildClip("SFX_FishingReel", data, SfxRate, 0.36f);
        }

        // =====================================================================
        // UI & UTILITY
        // =====================================================================

        public static AudioClip CreateDeliveryPickup()
        {
            // Gentle double wooden marimba pluck (~0.13s)
            int n = Mathf.RoundToInt(SfxRate * 0.135f);
            float[] data = new float[n];
            AddPluckNote(data, 0.00f, 0.085f, 659.25f, 0.55f, true, 111u);
            AddPluckNote(data, 0.048f, 0.085f, 880.00f, 0.62f, true, 222u);
            return BuildClip("SFX_Pickup", data, SfxRate, 0.32f);
        }

        public static AudioClip CreateUiClick()
        {
            // Crisp modal wooden tap (two wood-body resonant modes + soft click transient, ~0.045s)
            int n = Mathf.RoundToInt(SfxRate * 0.045f);
            float[] data = new float[n];
            uint rng = 177u;
            PinkNoise pink = default;
            Biquad clickBp = default;
            clickBp.SetBandPass(2350f, 1.8f, SfxRate);

            float p1 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                p1 += TwoPi * Mathf.Lerp(455f, 395f, Mathf.Clamp01(t / 0.015f)) / SfxRate;

                float modeA = Mathf.Sin(p1) * 0.65f * Mathf.Exp(-95f * t);
                float modeB = Mathf.Sin(TwoPi * 1120f * t) * 0.34f * Mathf.Exp(-135f * t);
                float transient = clickBp.Process(pink.Next(ref rng)) * 0.42f * Mathf.Exp(-250f * t);

                data[i] = modeA + modeB + transient;
            }
            return BuildClip("SFX_UiClick", data, SfxRate, 0.28f);
        }

        public static AudioClip CreateBlueprintPlace()
        {
            // Soft parchment rustle (bandpassed noise) + warm wooden stamp thud (~0.14s)
            int n = Mathf.RoundToInt(SfxRate * 0.14f);
            float[] data = new float[n];
            uint rng = 8841u;
            PinkNoise pink = default;
            Biquad parchA = default, parchB = default;
            parchA.SetBandPass(1450f, 1.5f, SfxRate);
            parchB.SetBandPass(2950f, 1.7f, SfxRate);

            float stampPhase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float p = pink.Next(ref rng);

                // Parchment rustle 0..0.11s
                float rustle = 0f;
                if (t < 0.11f)
                {
                    float u = t / 0.11f;
                    float env = Mathf.Sin(u * Mathf.PI) * (0.75f + 0.25f * Mathf.Sin(TwoPi * 2.5f * u));
                    rustle = (parchA.Process(p) * 0.62f + parchB.Process(p) * 0.42f) * env * 0.55f;
                }

                // Warm wooden stamp thud starting at 0.025s
                float stamp = 0f;
                if (t >= 0.025f)
                {
                    float st = t - 0.025f;
                    stampPhase += TwoPi * Mathf.Lerp(160f, 92f, Mathf.Clamp01(st / 0.06f)) / SfxRate;
                    stamp = Mathf.Sin(stampPhase) * 0.72f * Mathf.Exp(-34f * st)
                        + Mathf.Sin(TwoPi * 340f * st) * 0.26f * Mathf.Exp(-48f * st);
                }

                data[i] = rustle + stamp;
            }
            return BuildClip("SFX_Blueprint", data, SfxRate, 0.34f);
        }

        // =====================================================================
        // MUSICAL STINGERS (BRASS ENSEMBLE & HARP/MARIMBA PLUCKS + HALL REVERB)
        // =====================================================================

        public static AudioClip CreateWarHorn()
        {
            float[] notes = { 220.00f, 277.18f, 329.63f };
            float[] starts = { 0.00f, 0.20f, 0.40f };
            float[] durs = { 0.34f, 0.34f, 0.52f };
            return CreateBrassFanfare("SFX_WarHorn", notes, starts, durs, 0.40f, 0.28f, 901u);
        }

        public static AudioClip CreateBuildComplete()
        {
            // Tactile medieval timber construction finished: 2 wooden finishing knocks + warm D4->A4 marimba fifth
            int n = Mathf.RoundToInt(SfxRate * 0.78f);
            float[] dry = new float[n];
            uint rng = 902u;
            PinkNoise pink = default;
            Biquad tapBp = default;
            tapBp.SetBandPass(1650f, 1.8f, SfxRate);

            float[] knockTimes = { 0.00f, 0.115f };
            float[] knockAmps = { 0.55f, 0.78f };
            for (int k = 0; k < knockTimes.Length; k++)
            {
                int start = Mathf.RoundToInt(knockTimes[k] * SfxRate);
                int kLen = Mathf.RoundToInt(0.11f * SfxRate);
                float p = 0f;
                for (int i = 0; i < kLen && start + i < n; i++)
                {
                    float t = (float)i / SfxRate;
                    p += TwoPi * Mathf.Lerp(185f, 125f, Mathf.Clamp01(t / 0.065f)) / SfxRate;
                    float timber = Mathf.Sin(p) * 0.58f * Mathf.Exp(-34f * t)
                        + Mathf.Sin(TwoPi * 315f * t) * 0.28f * Mathf.Exp(-44f * t)
                        + Mathf.Sin(TwoPi * 540f * t) * 0.14f * Mathf.Exp(-58f * t);
                    float transient = tapBp.Process(pink.Next(ref rng)) * 0.28f * Mathf.Exp(-76f * t);
                    dry[start + i] += (timber + transient) * knockAmps[k];
                }
            }

            AddPluckNote(dry, 0.21f, 0.30f, 293.66f, 0.44f, true, 9021u);
            AddPluckNote(dry, 0.31f, 0.47f, 440.00f, 0.50f, true, 9022u);

            float[] wet = ApplyHallReverb(dry, SfxRate, 0.22f, 0.54f, 0.60f, 0.16f);
            return BuildClip("SFX_BuildComplete", wet, SfxRate, 0.38f);
        }

        public static AudioClip CreateZoneDiscovered()
        {
            // Calm territory-expanded cue: gentle parchment unfold rustle + soft 3-note D Dorian harp whisper (no fanfare)
            int n = Mathf.RoundToInt(SfxRate * 0.72f);
            float[] dry = new float[n];
            uint rng = 903u;
            PinkNoise pink = default;
            Biquad parchA = default, parchB = default;
            parchA.SetBandPass(1500f, 1.5f, SfxRate);
            parchB.SetBandPass(2800f, 1.7f, SfxRate);

            int rustleLen = Mathf.RoundToInt(0.16f * SfxRate);
            for (int i = 0; i < rustleLen && i < n; i++)
            {
                float u = (float)i / rustleLen;
                float p = pink.Next(ref rng);
                float env = Mathf.Sin(u * Mathf.PI);
                dry[i] += (parchA.Process(p) * 0.60f + parchB.Process(p) * 0.40f) * env * 0.18f;
            }

            AddPluckNote(dry, 0.04f, 0.34f, 293.66f, 0.40f, false, 9031u);
            AddPluckNote(dry, 0.14f, 0.34f, 349.23f, 0.42f, false, 9032u);
            AddPluckNote(dry, 0.24f, 0.48f, 440.00f, 0.44f, false, 9033u);

            float[] wet = ApplyHallReverb(dry, SfxRate, 0.24f, 0.58f, 0.62f, 0.18f);
            return BuildClip("SFX_ZoneDiscovered", wet, SfxRate, 0.28f);
        }

        public static AudioClip CreateRefundChime()
        {
            float[] notes = { 659.25f, 523.25f, 783.99f };
            float[] starts = { 0.00f, 0.11f, 0.22f };
            float[] durs = { 0.32f, 0.32f, 0.44f };
            return CreatePluckArpeggio("SFX_Refund", notes, starts, durs, 0.34f, true, 0.22f, 904u);
        }

        public static AudioClip CreateVictoryFanfare()
        {
            // Dignified, restrained D major medieval harp arpeggio + soft mellow horn cadence
            int n = Mathf.RoundToInt(SfxRate * 1.18f);
            float[] dry = new float[n];

            float[] harpNotes = { 293.66f, 369.99f, 440.00f, 587.33f };
            float[] harpStarts = { 0.00f, 0.10f, 0.20f, 0.30f };
            float[] harpDurs = { 0.45f, 0.45f, 0.50f, 0.85f };
            for (int k = 0; k < harpNotes.Length; k++)
                AddPluckNote(dry, harpStarts[k], harpDurs[k], harpNotes[k], 0.42f, false, 9050u + (uint)k);

            float[] hornNotes = { 293.66f, 440.00f, 587.33f };
            float[] hornStarts = { 0.28f, 0.36f, 0.46f };
            float[] hornDurs = { 0.50f, 0.50f, 0.72f };
            for (int k = 0; k < hornNotes.Length; k++)
                AddBrassNote(dry, hornStarts[k], hornDurs[k], hornNotes[k], 0.28f, 9060u + (uint)(k * 37));

            Biquad warmLp = default;
            warmLp.SetLowPass(2400f, 0.70f, SfxRate);
            for (int i = 0; i < n; i++)
                dry[i] = warmLp.Process(dry[i]);

            float[] wet = ApplyHallReverb(dry, SfxRate, 0.26f, 0.60f, 0.62f, 0.28f);
            return BuildClip("SFX_Victory", wet, SfxRate, 0.36f);
        }

        public static AudioClip CreateDefeatHorn()
        {
            float[] notes = { 349.23f, 311.13f, 261.63f };
            float[] starts = { 0.00f, 0.22f, 0.44f };
            float[] durs = { 0.36f, 0.36f, 0.60f };
            return CreateBrassFanfare("SFX_Defeat", notes, starts, durs, 0.42f, 0.30f, 906u, true);
        }

        // =====================================================================
        // SHARED SYNTHESIS & DSP HELPERS
        // =====================================================================

        private static AudioClip CreateBrassFanfare(
            string name,
            float[] notes,
            float[] starts,
            float[] durs,
            float targetPeak,
            float reverbTail,
            uint seed,
            bool somberDroop = false)
        {
            float maxEnd = 0f;
            for (int k = 0; k < notes.Length; k++)
                maxEnd = Mathf.Max(maxEnd, starts[k] + durs[k]);

            int n = Mathf.RoundToInt(SfxRate * maxEnd);
            float[] dry = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                bool isLast = (k == notes.Length - 1);
                AddBrassNote(dry, starts[k], durs[k], notes[k], 0.55f, seed + (uint)(k * 53), somberDroop && isLast);
            }

            // Gentle acoustic polish lowpass before hall reverb
            Biquad warmLp = default;
            warmLp.SetLowPass(3600f, 0.70f, SfxRate);
            for (int i = 0; i < n; i++)
                dry[i] = warmLp.Process(dry[i]);

            float[] wet = ApplyHallReverb(dry, SfxRate, 0.28f, 0.60f, 0.58f, reverbTail);
            return BuildClip(name, wet, SfxRate, targetPeak);
        }

        private static void AddBrassNote(
            float[] data,
            float startSec,
            float durSec,
            float freq,
            float amp,
            uint seed,
            bool pitchDroop = false)
        {
            int start = Mathf.RoundToInt(startSec * SfxRate);
            int len = Mathf.RoundToInt(durSec * SfxRate);
            uint rng = seed * 747796405u + 2891336453u;
            PinkNoise pink = default;
            Biquad breathBp = default;
            breathBp.SetBandPass(Mathf.Clamp(freq * 1.9f, 450f, 2500f), 1.6f, SfxRate);

            float pCenter = 0f, pDetuneA = 0f, pDetuneB = 0f;
            float[] hAmp = { 0.52f, 0.34f, 0.22f, 0.12f, 0.06f };

            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float t = (float)i / SfxRate;
                float u = (float)i / len;

                // Soft lip-buzz pitch onset settling in ~24ms + gentle vibrato + optional defeat droop
                float onsetDip = -0.018f * Mathf.Exp(-t / 0.014f);
                float vibRamp = Mathf.Clamp01((t - 0.06f) / 0.12f);
                float vibrato = 0.0035f * vibRamp * Mathf.Sin(TwoPi * 5.1f * t);
                float droop = pitchDroop ? -0.022f * Mathf.Pow(u, 1.8f) : 0f;
                float fInst = freq * (1f + onsetDip + vibrato + droop);

                pCenter += TwoPi * fInst / SfxRate;
                pDetuneA += TwoPi * (fInst * 0.9978f) / SfxRate;
                pDetuneB += TwoPi * (fInst * 1.0024f) / SfxRate;

                // Brassy brightness swell: upper harmonics blossom smoothly after onset
                float bright = Mathf.Clamp01(t / 0.085f);
                bright = bright * bright * (3f - 2f * bright);

                float voice = 0f;
                for (int h = 1; h <= 5; h++)
                {
                    float hWeight = hAmp[h - 1] * (h <= 2 ? 1f : Mathf.Lerp(0.35f, 1.0f, bright));
                    float mainHarm = Mathf.Sin(pCenter * h);
                    float chorus = (Mathf.Sin(pDetuneA * h) + Mathf.Sin(pDetuneB * h)) * 0.36f;
                    voice += (mainHarm * 0.68f + chorus) * hWeight;
                }

                // Breathy embouchure onset
                float breath = breathBp.Process(pink.Next(ref rng)) * Mathf.Exp(-t / 0.018f) * 0.38f;

                // Envelope: smooth 28ms attack, warm sustain, smooth release tail
                float attack = Mathf.Min(1f, t / 0.028f);
                attack = attack * attack * (3f - 2f * attack);
                float release = u > 0.58f ? Mathf.Pow(Mathf.Max(0f, 1f - (u - 0.58f) / 0.42f), 1.35f) : 1f;
                float env = attack * release;

                data[start + i] += (voice * 0.78f + breath) * env * amp;
            }
        }

        private static AudioClip CreatePluckArpeggio(
            string name,
            float[] notes,
            float[] starts,
            float[] durs,
            float targetPeak,
            bool marimbaBar,
            float reverbTail,
            uint seed)
        {
            float maxEnd = 0f;
            for (int k = 0; k < notes.Length; k++)
                maxEnd = Mathf.Max(maxEnd, starts[k] + durs[k]);

            int n = Mathf.RoundToInt(SfxRate * maxEnd);
            float[] dry = new float[n];
            for (int k = 0; k < notes.Length; k++)
                AddPluckNote(dry, starts[k], durs[k], notes[k], 0.54f, marimbaBar, seed + (uint)(k * 41));

            float[] wet = ApplyHallReverb(dry, SfxRate, 0.24f, 0.56f, 0.62f, reverbTail);
            return BuildClip(name, wet, SfxRate, targetPeak);
        }

        private static void AddPluckNote(
            float[] data,
            float startSec,
            float durSec,
            float freq,
            float amp,
            bool marimbaBar,
            uint seed)
        {
            int start = Mathf.RoundToInt(startSec * SfxRate);
            int len = Mathf.RoundToInt(durSec * SfxRate);
            uint rng = seed * 1664525u + 1013904223u;
            PinkNoise pink = default;
            Biquad pluckBp = default;
            pluckBp.SetBandPass(Mathf.Clamp(freq * 2.2f, 600f, 3200f), 1.5f, SfxRate);

            // Harmonic series for harp/lute string vs wooden marimba bar
            float[] ratios = marimbaBar ? new[] { 1.0f, 3.98f, 9.2f } : new[] { 1.0f, 2.0f, 3.0f, 4.0f, 5.0f };
            float[] gains = marimbaBar ? new[] { 0.72f, 0.24f, 0.08f } : new[] { 0.56f, 0.28f, 0.16f, 0.09f, 0.05f };
            float baseDecay = marimbaBar ? 14f : 6.2f;

            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float t = (float)i / SfxRate;
                float u = (float)i / len;
                float attack = Mathf.Min(1f, t / 0.0022f);

                float sum = 0f;
                for (int h = 0; h < ratios.Length; h++)
                {
                    float fHarm = freq * ratios[h];
                    if (fHarm > SfxRate * 0.42f) continue;

                    // Upper harmonics roll off much faster for warm acoustic decay
                    float hDecay = baseDecay * (1f + h * 0.95f);
                    float s = Mathf.Sin(TwoPi * fHarm * t);
                    if (!marimbaBar && h <= 1)
                        s = s * 0.75f + Mathf.Sin(TwoPi * fHarm * 1.0014f * t) * 0.25f;

                    sum += s * gains[h] * Mathf.Exp(-hDecay * t);
                }

                // Subtle wooden soundboard/mallet transient
                float body = Mathf.Sin(TwoPi * 240f * t) * Mathf.Exp(-55f * t) * 0.14f;
                float tick = pluckBp.Process(pink.Next(ref rng)) * Mathf.Exp(-180f * t) * 0.18f;
                float tailFade = u > 0.85f ? (1f - u) / 0.15f : 1f;

                data[start + i] += (sum + body + tick) * attack * tailFade * amp;
            }
        }

        private static void AddBirdSyllable(
            float[] data,
            float startSec,
            float durSec,
            float fStart,
            float fEnd,
            float warbleHz,
            float amp,
            uint seed,
            float dualSyrinxDetuneHz = 0f)
        {
            int start = Mathf.RoundToInt(startSec * SfxRate);
            int len = Mathf.RoundToInt(durSec * SfxRate);
            uint rng = seed * 2654435761u + 13u;
            PinkNoise pink = default;
            Biquad breathBp = default;
            breathBp.SetBandPass(Mathf.Clamp((fStart + fEnd) * 0.5f, 1200f, 3800f), 2.5f, SfxRate);

            float phase = 0f;
            float phaseB = 0f;
            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float t = (float)i / SfxRate;
                float u = (float)i / len;

                // Smooth raised-cosine syllable envelope
                float env = 0.5f * (1f - Mathf.Cos(TwoPi * u));
                float fBase = Mathf.Lerp(fStart, fEnd, Mathf.Sin(u * Mathf.PI * 0.65f));
                float fInst = fBase + Mathf.Sin(TwoPi * warbleHz * t) * (fBase * 0.025f);

                phase += TwoPi * fInst / SfxRate;
                float tone = Mathf.Sin(phase) * 0.78f
                    + Mathf.Sin(phase * 2f) * 0.16f
                    + Mathf.Sin(phase * 3f) * 0.04f;

                if (dualSyrinxDetuneHz > 0.5f)
                {
                    phaseB += TwoPi * (fInst + dualSyrinxDetuneHz) / SfxRate;
                    tone = tone * 0.76f + Mathf.Sin(phaseB) * 0.24f;
                }

                float breath = breathBp.Process(pink.Next(ref rng)) * 0.08f * Mathf.Exp(-t / 0.02f);
                data[start + i] += (tone + breath) * env * amp;
            }
        }

        private static void AddWaterBubble(
            float[] data,
            float startSec,
            float durSec,
            float fStart,
            float fEnd,
            float amp,
            int sampleRate)
        {
            int start = Mathf.RoundToInt(startSec * sampleRate);
            int len = Mathf.RoundToInt(durSec * sampleRate);
            float phase = 0f;
            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float u = (float)i / len;
                float t = (float)i / sampleRate;
                float f = Mathf.Lerp(fStart, fEnd, u * (2f - u));
                phase += TwoPi * f / sampleRate;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-14f * t);
                data[start + i] += Mathf.Sin(phase) * env * amp;
            }
        }

        private static void AddNoiseGrain(
            float[] data,
            float startSec,
            float durSec,
            float centerFreq,
            float amp,
            ref uint rng,
            int sampleRate)
        {
            int start = Mathf.RoundToInt(startSec * sampleRate);
            int len = Mathf.RoundToInt(durSec * sampleRate);
            if (start < 0 || start >= data.Length) return;

            PinkNoise pink = default;
            Biquad bp = default;
            bp.SetBandPass(centerFreq, 2.0f, sampleRate);

            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float u = (float)i / len;
                float env = Mathf.Sin(u * Mathf.PI) * (1f - u);
                data[start + i] += bp.Process(pink.Next(ref rng)) * env * amp;
            }
        }

        /// <summary>
        /// Smooth Rosenberg-inspired glottal pulse in [0, 1] over normalized cycle phase p in [0, 1).
        /// </summary>
        private static float RosenbergGlottalPulse(float p)
        {
            const float tp = 0.42f;
            const float to = 0.66f;
            if (p < tp)
                return 0.5f * (1f - Mathf.Cos(Mathf.PI * p / tp));
            if (p < to)
                return Mathf.Cos(0.5f * Mathf.PI * (p - tp) / (to - tp));
            return 0f;
        }

        /// <summary>
        /// 4-tap Householder Feedback Delay Network hall/woodland reverb with one-pole air absorption damping.
        /// </summary>
        private static float[] ApplyHallReverb(
            float[] dry,
            int sampleRate,
            float wetMix,
            float feedback,
            float damp,
            float tailSeconds)
        {
            int dryLen = dry.Length;
            int tailLen = Mathf.RoundToInt(sampleRate * tailSeconds);
            int total = dryLen + tailLen;
            float[] output = new float[total];

            int d0 = 853, d1 = 1223, d2 = 1637, d3 = 2203;
            float[] buf0 = new float[d0];
            float[] buf1 = new float[d1];
            float[] buf2 = new float[d2];
            float[] buf3 = new float[d3];

            int i0 = 0, i1 = 0, i2 = 0, i3 = 0;
            float lp0 = 0f, lp1 = 0f, lp2 = 0f, lp3 = 0f;
            int tailFade = Mathf.Min(tailLen, Mathf.RoundToInt(sampleRate * 0.035f));

            for (int i = 0; i < total; i++)
            {
                float x = i < dryLen ? dry[i] : 0f;

                float r0 = buf0[i0];
                float r1 = buf1[i1];
                float r2 = buf2[i2];
                float r3 = buf3[i3];

                lp0 = lp0 * damp + r0 * (1f - damp);
                lp1 = lp1 * damp + r1 * (1f - damp);
                lp2 = lp2 * damp + r2 * (1f - damp);
                lp3 = lp3 * damp + r3 * (1f - damp);

                float sum = 0.5f * (lp0 + lp1 + lp2 + lp3);
                buf0[i0] = x + feedback * (lp0 - sum);
                buf1[i1] = x + feedback * (lp1 - sum);
                buf2[i2] = x + feedback * (lp2 - sum);
                buf3[i3] = x + feedback * (lp3 - sum);

                if (++i0 >= d0) i0 = 0;
                if (++i1 >= d1) i1 = 0;
                if (++i2 >= d2) i2 = 0;
                if (++i3 >= d3) i3 = 0;

                float wet = 0.25f * (r0 + r1 + r2 + r3);
                float sample = x + wet * wetMix;

                if (tailFade > 0 && i > total - tailFade)
                    sample *= Mathf.Max(0f, (float)(total - i) / tailFade);

                output[i] = sample;
            }
            return output;
        }

        private static float[] CrossfadeLoopExtract(float[] ext, int targetLen, int overlap)
        {
            float[] result = new float[targetLen];
            System.Array.Copy(ext, result, targetLen);
            CrossfadeLoopInPlace(result, overlap, ext, targetLen);
            return result;
        }

        private static void CrossfadeLoopInPlace(float[] data, int overlap, float[] extSource = null, int extOffset = 0)
        {
            int n = data.Length;
            overlap = Mathf.Clamp(overlap, 16, n / 3);
            for (int i = 0; i < overlap; i++)
            {
                float u = (float)i / overlap;
                float wHead = Mathf.Sin(u * Mathf.PI * 0.5f);
                float wTail = Mathf.Cos(u * Mathf.PI * 0.5f);
                float tailSample = extSource != null
                    ? extSource[extOffset + i]
                    : data[n - overlap + i];
                data[i] = data[i] * wHead + tailSample * wTail;
            }
        }

        private static AudioClip BuildClip(string name, float[] raw, int sampleRate, float targetPeak, bool applyEdgeFade = true)
        {
            int n = raw.Length;
            float clampedTarget = Mathf.Clamp(targetPeak, 0.20f, 0.85f);

            int fadeIn = applyEdgeFade ? Mathf.Min(n / 8, Mathf.RoundToInt(sampleRate * 0.0008f)) : 0;
            int fadeOut = applyEdgeFade ? Mathf.Min(n / 6, Mathf.RoundToInt(sampleRate * 0.006f)) : 0;

            float[] clean = new float[n];
            float peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                float v = float.IsFinite(raw[i]) ? raw[i] : 0f;
                if (fadeIn > 0 && i < fadeIn)
                    v *= (float)i / fadeIn;
                if (fadeOut > 0 && i > n - fadeOut)
                    v *= Mathf.Max(0f, (float)(n - i) / fadeOut);

                clean[i] = v;
                float av = Mathf.Abs(v);
                if (av > peak) peak = av;
            }

            float scale = clampedTarget / peak;
            for (int i = 0; i < n; i++)
            {
                float v = clean[i] * scale;
                clean[i] = float.IsFinite(v) ? Mathf.Clamp(v, -0.95f, 0.95f) : 0f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sampleRate, false);
            clip.SetData(clean, 0);
            return clip;
        }

        private static float NextWhite(ref uint rng)
        {
            rng = rng * 1664525u + 1013904223u;
            return ((rng >> 8) / 8388607.5f) - 1f;
        }

        private static float NextUnit(ref uint rng)
        {
            rng = rng * 1664525u + 1013904223u;
            return (rng >> 8) / 16777215f;
        }

        private struct PinkNoise
        {
            private float b0, b1, b2, b3, b4, b5, b6;

            public float Next(ref uint rng)
            {
                float white = NextWhite(ref rng);
                b0 = 0.99886f * b0 + white * 0.0555179f;
                b1 = 0.99332f * b1 + white * 0.0750759f;
                b2 = 0.96900f * b2 + white * 0.1538520f;
                b3 = 0.86650f * b3 + white * 0.3104856f;
                b4 = 0.55000f * b4 + white * 0.5329522f;
                b5 = -0.7616f * b5 - white * 0.0168980f;
                float pink = b0 + b1 + b2 + b3 + b4 + b5 + b6 + white * 0.5362f;
                b6 = white * 0.115926f;
                return pink * 0.14f;
            }
        }

        private struct Biquad
        {
            private float b0, b1, b2, a1, a2, z1, z2;

            public void SetLowPass(float freq, float q, int sampleRate)
            {
                float w0 = TwoPi * Mathf.Clamp(freq, 20f, sampleRate * 0.44f) / sampleRate;
                float cosW = Mathf.Cos(w0);
                float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.25f, q));
                float invA0 = 1f / (1f + alpha);
                b0 = (1f - cosW) * 0.5f * invA0;
                b1 = (1f - cosW) * invA0;
                b2 = b0;
                a1 = -2f * cosW * invA0;
                a2 = (1f - alpha) * invA0;
            }

            public void SetHighPass(float freq, float q, int sampleRate)
            {
                float w0 = TwoPi * Mathf.Clamp(freq, 20f, sampleRate * 0.44f) / sampleRate;
                float cosW = Mathf.Cos(w0);
                float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.25f, q));
                float invA0 = 1f / (1f + alpha);
                b0 = (1f + cosW) * 0.5f * invA0;
                b1 = -(1f + cosW) * invA0;
                b2 = b0;
                a1 = -2f * cosW * invA0;
                a2 = (1f - alpha) * invA0;
            }

            public void SetBandPass(float freq, float q, int sampleRate)
            {
                float w0 = TwoPi * Mathf.Clamp(freq, 20f, sampleRate * 0.44f) / sampleRate;
                float cosW = Mathf.Cos(w0);
                float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.25f, q));
                float invA0 = 1f / (1f + alpha);
                b0 = alpha * invA0;
                b1 = 0f;
                b2 = -alpha * invA0;
                a1 = -2f * cosW * invA0;
                a2 = (1f - alpha) * invA0;
            }

            public void SetHighShelf(float freq, float dbGain, int sampleRate)
            {
                float w0 = TwoPi * Mathf.Clamp(freq, 20f, sampleRate * 0.44f) / sampleRate;
                float cosW = Mathf.Cos(w0);
                float sinW = Mathf.Sin(w0);
                float a = Mathf.Pow(10f, dbGain / 40f);
                float alpha = sinW * 0.5f * 1.41421356f;
                float twoSqrtAAlpha = 2f * Mathf.Sqrt(a) * alpha;

                float a0 = (a + 1f) - (a - 1f) * cosW + twoSqrtAAlpha;
                float invA0 = 1f / a0;
                b0 = a * ((a + 1f) + (a - 1f) * cosW + twoSqrtAAlpha) * invA0;
                b1 = -2f * a * ((a - 1f) + (a + 1f) * cosW) * invA0;
                b2 = a * ((a + 1f) + (a - 1f) * cosW - twoSqrtAAlpha) * invA0;
                a1 = 2f * ((a - 1f) - (a + 1f) * cosW) * invA0;
                a2 = ((a + 1f) - (a - 1f) * cosW - twoSqrtAAlpha) * invA0;
            }

            public float Process(float x)
            {
                float y = b0 * x + z1;
                z1 = b1 * x - a1 * y + z2;
                z2 = b2 * x - a2 * y;
                return y;
            }
        }
    }
}
