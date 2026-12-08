using UnityEngine;

namespace SunnySettlers.Audio
{
    /// <summary>
    /// Procedural PCM foley, vocal combat cries, woodland birds, and seamless nature ambience synthesizer.
    /// Zero allocations or locks at runtime; all clips are synthesized cleanly during startup.
    /// </summary>
    public static class ProceduralSfxSynthesizer
    {
        private const int SfxRate = 44100;
        private const int AmbRate = 44100;

        public static AudioClip CreateRiverFlowLoop(float durSec = 5.0f)
        {
            int n = Mathf.RoundToInt(AmbRate * durSec);
            float[] data = new float[n];
            uint rng = 918273u;
            float lpLow = 0f, lpMid = 0f, prevMid = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / AmbRate;
                float white = NextWhite(ref rng);

                // Smooth rushing river body + bubbling mid-band water flow + light surface sparkle
                lpLow = lpLow * 0.955f + white * 0.045f;
                lpMid = lpMid * 0.78f + white * 0.22f;
                float hpBubble = lpMid - prevMid;
                prevMid = lpMid;

                float swell = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * 0.42f * t + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.19f * t));
                float trickle = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 1.1f * t);
                data[i] = (lpLow * 0.55f + hpBubble * 0.38f * trickle) * swell * 0.75f;
            }

            CrossfadeLoopInPlace(data, Mathf.RoundToInt(AmbRate * 0.45f));
            return BuildClip("AMB_RiverFlow", data, AmbRate, 0.28f, false);
        }

        public static AudioClip CreateForestWindLoop(float durSec = 6.0f)
        {
            int n = Mathf.RoundToInt(AmbRate * durSec);
            float[] data = new float[n];
            uint rng = 441987u;
            float lpSlow = 0f, lpFast = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / AmbRate;
                float white = NextWhite(ref rng);

                lpSlow = lpSlow * 0.975f + white * 0.025f;
                lpFast = lpFast * 0.80f + white * 0.20f;
                float leafRustle = lpFast - lpSlow;

                float gust = 0.50f + 0.32f * Mathf.Sin(2f * Mathf.PI * 0.22f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 0.41f * t + 1.1f);
                data[i] = (lpSlow * 0.28f + leafRustle * 0.55f) * gust;
            }

            CrossfadeLoopInPlace(data, Mathf.RoundToInt(AmbRate * 0.55f));
            return BuildClip("AMB_ForestWind", data, AmbRate, 0.22f, false);
        }

        public static AudioClip CreateBattleAmbianceLoop(float durSec = 4.5f)
        {
            int n = Mathf.RoundToInt(AmbRate * durSec);
            float[] data = new float[n];
            uint rng = 773311u;

            // Background battle clamor bed + rhythmic distant sword clangs & muffled shouts
            float lowBed = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = NextWhite(ref rng);
                lowBed = lowBed * 0.94f + w * 0.06f;
                data[i] = lowBed * 0.28f;
            }

            float[] clangTimes = { 0.15f, 0.62f, 1.08f, 1.55f, 2.02f, 2.48f, 2.95f, 3.45f, 3.92f };
            for (int c = 0; c < clangTimes.Length; c++)
            {
                int start = Mathf.RoundToInt(clangTimes[c] * AmbRate);
                float baseF = 1150f + (c % 4) * 260f;
                int len = Mathf.RoundToInt(0.18f * AmbRate);
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = (float)i / AmbRate;
                    float env = Mathf.Exp(-18f * t);
                    float s = Mathf.Sin(2f * Mathf.PI * baseF * t) * 0.45f
                        + Mathf.Sin(2f * Mathf.PI * baseF * 2.13f * t) * 0.35f;
                    data[start + i] += s * env * 0.24f;
                }
            }

            CrossfadeLoopInPlace(data, Mathf.RoundToInt(AmbRate * 0.35f));
            return BuildClip("AMB_BattleSkirmish", data, AmbRate, 0.42f, false);
        }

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
            int n = Mathf.RoundToInt(SfxRate * 0.48f);
            float[] data = new float[n];
            AddChirpNote(data, 0.02f, 0.12f, 2350f, 3150f, 0.55f);
            AddChirpNote(data, 0.18f, 0.14f, 2750f, 3450f, 0.48f);
            AddChirpNote(data, 0.35f, 0.10f, 3100f, 2500f, 0.38f);
            return BuildClip("SFX_BirdRobin", data, SfxRate, 0.32f);
        }

        private static AudioClip BuildBirdFinchTrill()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.42f);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float env = Mathf.Sin((t / 0.42f) * Mathf.PI) * (0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 22f * t));
                float freq = Mathf.Lerp(3200f, 2450f, t / 0.42f) + Mathf.Sin(2f * Mathf.PI * 28f * t) * 280f;
                phase += 2f * Mathf.PI * freq / SfxRate;
                data[i] = (Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.2f) * Mathf.Max(0f, env);
            }
            return BuildClip("SFX_BirdFinch", data, SfxRate, 0.28f);
        }

        private static AudioClip BuildBirdThrushCall()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.44f);
            float[] data = new float[n];
            AddChirpNote(data, 0.02f, 0.16f, 1820f, 2260f, 0.50f);
            AddChirpNote(data, 0.22f, 0.18f, 2140f, 1920f, 0.46f);
            return BuildClip("SFX_BirdThrush", data, SfxRate, 0.30f);
        }

        public static AudioClip[] CreateSwordClashVariations()
        {
            return new[]
            {
                BuildSwordClash("SFX_SwordClash0", 1280f, 0.22f, 101),
                BuildSwordClash("SFX_SwordClash1", 1560f, 0.24f, 202),
                BuildSwordClash("SFX_SwordClash2", 1840f, 0.20f, 303)
            };
        }

        private static AudioClip BuildSwordClash(string name, float f0, float dur, int seed)
        {
            int n = Mathf.RoundToInt(SfxRate * dur);
            float[] data = new float[n];
            uint rng = (uint)seed * 2654435761u + 99u;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float scrape = NextWhite(ref rng) * Mathf.Exp(-38f * t) * 0.55f;
                float ring = Mathf.Sin(2f * Mathf.PI * f0 * t) * 0.45f * Mathf.Exp(-14f * t)
                    + Mathf.Sin(2f * Mathf.PI * f0 * 2.17f * t) * 0.35f * Mathf.Exp(-18f * t)
                    + Mathf.Sin(2f * Mathf.PI * f0 * 3.41f * t) * 0.24f * Mathf.Exp(-24f * t)
                    + Mathf.Sin(2f * Mathf.PI * f0 * 4.82f * t) * 0.16f * Mathf.Exp(-30f * t);
                data[i] = scrape + ring;
            }
            return BuildClip(name, data, SfxRate, 0.55f);
        }

        public static AudioClip CreateShieldParry()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.20f);
            float[] data = new float[n];
            uint rng = 5511u;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float f = Mathf.Lerp(165f, 78f, t / 0.20f);
                phase += 2f * Mathf.PI * f / SfxRate;
                float oakThump = Mathf.Sin(phase) * Mathf.Exp(-16f * t);
                float bossRing = Mathf.Sin(2f * Mathf.PI * 940f * t) * 0.32f * Mathf.Exp(-22f * t);
                float crack = NextWhite(ref rng) * 0.25f * Mathf.Exp(-45f * t);
                data[i] = oakThump + bossRing + crack;
            }
            return BuildClip("SFX_ShieldParry", data, SfxRate, 0.48f);
        }

        public static AudioClip[] CreateWarScreamVariations()
        {
            return new[]
            {
                BuildWarScream("SFX_WarScream0", 165f, 205f, 640f, 1180f, 0.34f, 11),
                BuildWarScream("SFX_WarScream1", 190f, 148f, 720f, 1280f, 0.38f, 23),
                BuildWarScream("SFX_WarScream2", 142f, 185f, 560f, 1020f, 0.36f, 37)
            };
        }

        private static AudioClip BuildWarScream(string name, float fStart, float fEnd, float form1, float form2, float dur, int seed)
        {
            int n = Mathf.RoundToInt(SfxRate * dur);
            float[] data = new float[n];
            uint rng = (uint)seed * 98765u + 17u;
            float glottalPhase = 0f;

            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float env = u < 0.14f ? (u / 0.14f) : Mathf.Pow(1f - (u - 0.14f) / 0.86f, 0.85f);
                float pitchArc = Mathf.Lerp(fStart, fEnd, u) + Mathf.Sin(u * Mathf.PI * 5f) * 8f;
                glottalPhase += pitchArc / SfxRate;
                float saw = (glottalPhase - Mathf.Floor(glottalPhase)) * 2f - 1f;
                float rasp = saw * 0.65f + NextWhite(ref rng) * 0.35f;

                // Vocal formant shaping around F1 & F2 with slight vowel opening
                float f1 = form1 * (0.94f + 0.12f * Mathf.Sin(u * Mathf.PI));
                float f2 = form2 * (1.04f - 0.10f * u);
                float vowel = Mathf.Sin(2f * Mathf.PI * f1 * (i / (float)SfxRate) + rasp * 0.75f) * 0.62f
                    + Mathf.Sin(2f * Mathf.PI * f2 * (i / (float)SfxRate) + rasp * 0.55f) * 0.38f;
                data[i] = (vowel * 0.72f + rasp * 0.28f) * env;
            }
            return BuildClip(name, data, SfxRate, 0.42f);
        }

        public static AudioClip CreateSoldierDefeat()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.34f);
            float[] data = new float[n];
            uint rng = 9941u;
            float p = 0f, g = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / SfxRate;
                p += Mathf.Lerp(135f, 52f, u) / SfxRate;
                g += Mathf.Lerp(145f, 88f, u) / SfxRate;
                float thud = Mathf.Sin(2f * Mathf.PI * p) * Mathf.Exp(-11f * t) * 0.7f;
                float groan = Mathf.Sin(2f * Mathf.PI * g) * Mathf.Sin(u * Mathf.PI) * 0.35f;
                float clatter = NextWhite(ref rng) * 0.22f * Mathf.Exp(-24f * t);
                data[i] = thud + groan + clatter;
            }
            return BuildClip("SFX_SoldierDefeat", data, SfxRate, 0.44f);
        }

        public static AudioClip CreateSiegeImpact()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.25f);
            float[] data = new float[n];
            uint rng = 6123u;
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                p += Mathf.Lerp(120f, 44f, t / 0.25f) / SfxRate;
                float boom = Mathf.Sin(2f * Mathf.PI * p) * Mathf.Exp(-14f * t);
                float crunch = NextWhite(ref rng) * 0.45f * Mathf.Exp(-24f * t);
                data[i] = boom * 0.75f + crunch;
            }
            return BuildClip("SFX_SiegeImpact", data, SfxRate, 0.52f);
        }

        public static AudioClip CreateBuildingCollapse()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.65f);
            float[] data = new float[n];
            uint rng = 33991u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float t = (float)i / SfxRate;
                float w = NextWhite(ref rng);
                lp = lp * 0.90f + w * 0.10f;
                float rubble = (lp * 0.65f + w * 0.35f) * Mathf.Exp(-3.5f * t);
                float crash = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 36f, u) * t) * Mathf.Exp(-5.5f * t) * 0.6f;
                data[i] = rubble + crash;
            }
            return BuildClip("SFX_BuildingCollapse", data, SfxRate, 0.60f);
        }

        public static AudioClip[] CreateBuilderHammerVariations()
        {
            return new[]
            {
                BuildHammer("SFX_Hammer0", 205f, 920f),
                BuildHammer("SFX_Hammer1", 178f, 840f)
            };
        }

        private static AudioClip BuildHammer(string name, float woodF, float nailF)
        {
            int n = Mathf.RoundToInt(SfxRate * 0.095f);
            float[] data = new float[n];
            uint rng = (uint)(woodF * 37f);
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                p += 2f * Mathf.PI * Mathf.Lerp(woodF * 1.5f, woodF * 0.72f, t / 0.095f) / SfxRate;
                float knock = Mathf.Sin(p) * 0.68f * Mathf.Exp(-38f * t);
                float nailPing = Mathf.Sin(2f * Mathf.PI * nailF * t) * 0.25f * Mathf.Exp(-52f * t);
                float tap = NextWhite(ref rng) * 0.22f * Mathf.Exp(-65f * t);
                data[i] = knock + nailPing + tap;
            }
            return BuildClip(name, data, SfxRate, 0.45f);
        }

        public static AudioClip CreateBuilderSaw()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.18f);
            float[] data = new float[n];
            uint rng = 2281u;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float env = Mathf.Sin(u * Mathf.PI) * (0.6f + 0.4f * Mathf.Sin(u * 26f));
                data[i] = NextWhite(ref rng) * env;
            }
            return BuildClip("SFX_BuilderSaw", data, SfxRate, 0.24f);
        }

        public static AudioClip CreateAxeChop()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.12f);
            float[] data = new float[n];
            uint rng = 4111u;
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                p += 2f * Mathf.PI * Mathf.Lerp(260f, 105f, t / 0.12f) / SfxRate;
                float chunk = Mathf.Sin(p) * Mathf.Exp(-28f * t) * 0.72f;
                float chip = NextWhite(ref rng) * 0.35f * Mathf.Exp(-55f * t);
                data[i] = chunk + chip;
            }
            return BuildClip("SFX_AxeChop", data, SfxRate, 0.46f);
        }

        public static AudioClip CreateTreeFall()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.62f);
            float[] data = new float[n];
            uint rng = 5289u;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float creak = t < 0.26f ? Mathf.Sin(2f * Mathf.PI * (340f - t * 280f) * t) * 0.28f * (1f - t / 0.26f) : 0f;
                float swoosh = NextWhite(ref rng) * Mathf.Sin(Mathf.Clamp01((t - 0.15f) / 0.38f) * Mathf.PI) * 0.45f;
                float thudT = Mathf.Max(0f, t - 0.46f);
                float thud = t >= 0.46f ? Mathf.Sin(2f * Mathf.PI * 74f * thudT) * Mathf.Exp(-18f * thudT) * 0.75f : 0f;
                data[i] = creak + swoosh + thud;
            }
            return BuildClip("SFX_TreeFall", data, SfxRate, 0.48f);
        }

        public static AudioClip CreatePickaxeMine()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.13f);
            float[] data = new float[n];
            uint rng = 7102u;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float ring = Mathf.Sin(2f * Mathf.PI * 1920f * t) * 0.55f * Mathf.Exp(-26f * t)
                    + Mathf.Sin(2f * Mathf.PI * 3140f * t) * 0.30f * Mathf.Exp(-34f * t);
                float rockChip = NextWhite(ref rng) * 0.35f * Mathf.Exp(-60f * t);
                data[i] = ring + rockChip;
            }
            return BuildClip("SFX_PickaxeMine", data, SfxRate, 0.38f);
        }

        public static AudioClip CreateStoneCrumble()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.45f);
            float[] data = new float[n];
            uint rng = 8392u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float w = NextWhite(ref rng);
                lp = lp * 0.84f + w * 0.16f;
                data[i] = (lp * 0.6f + w * 0.4f) * Mathf.Exp(-6.5f * t);
            }
            return BuildClip("SFX_StoneCrumble", data, SfxRate, 0.42f);
        }

        public static AudioClip CreateBowShot()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.16f);
            float[] data = new float[n];
            uint rng = 3005u;
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                p += 2f * Mathf.PI * Mathf.Lerp(540f, 210f, t / 0.16f) / SfxRate;
                float twang = Mathf.Sin(p) * Mathf.Exp(-19f * t);
                float whoosh = NextWhite(ref rng) * 0.25f * Mathf.Sin(Mathf.Clamp01(t / 0.10f) * Mathf.PI);
                data[i] = twang * 0.78f + whoosh;
            }
            return BuildClip("SFX_BowShot", data, SfxRate, 0.38f);
        }

        public static AudioClip CreateArrowHit()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.085f);
            float[] data = new float[n];
            uint rng = 1298u;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                data[i] = Mathf.Sin(2f * Mathf.PI * 165f * t) * Mathf.Exp(-38f * t) * 0.72f
                    + NextWhite(ref rng) * 0.28f * Mathf.Exp(-55f * t);
            }
            return BuildClip("SFX_ArrowHit", data, SfxRate, 0.36f);
        }

        public static AudioClip CreateFarmScythe()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.18f);
            float[] data = new float[n];
            uint rng = 5577u;
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float w = NextWhite(ref rng);
                float hp = w - prev * 0.72f;
                prev = w;
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = hp * env;
            }
            return BuildClip("SFX_FarmScythe", data, SfxRate, 0.26f);
        }

        public static AudioClip CreateFishingCast()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.34f);
            float[] data = new float[n];
            uint rng = 6421u;
            float plopPhase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                // 0..0.16s: light bamboo rod whip; 0.18..0.34s: bobber bubble-plop in river water
                float whip = t < 0.17f ? NextWhite(ref rng) * Mathf.Sin((t / 0.17f) * Mathf.PI) * 0.38f : 0f;
                float plop = 0f;
                if (t >= 0.17f)
                {
                    float pt = t - 0.17f;
                    float plopF = Mathf.Lerp(320f, 760f, Mathf.Clamp01(pt / 0.08f));
                    plopPhase += 2f * Mathf.PI * plopF / SfxRate;
                    plop = Mathf.Sin(plopPhase) * Mathf.Exp(-22f * pt) * 0.75f
                        + NextWhite(ref rng) * 0.24f * Mathf.Exp(-26f * pt);
                }
                data[i] = whip + plop;
            }
            return BuildClip("SFX_FishingCast", data, SfxRate, 0.36f);
        }

        public static AudioClip CreateFishingReel()
        {
            int n = Mathf.RoundToInt(SfxRate * 0.24f);
            float[] data = new float[n];
            uint rng = 7890u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SfxRate;
                float w = NextWhite(ref rng);
                lp = lp * 0.78f + w * 0.22f;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.24f) * Mathf.PI) * (0.65f + 0.35f * Mathf.Sin(t * 36f));
                data[i] = ((w - lp * 0.5f) * 0.7f + Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-14f * t) * 0.25f) * env;
            }
            return BuildClip("SFX_FishingReel", data, SfxRate, 0.34f);
        }

        public static AudioClip CreateDeliveryPickup() => CreateToneSweep("SFX_Pickup", 760f, 1180f, 0.09f, 0.30f);
        public static AudioClip CreateUiClick() => CreateNoiseClick("SFX_UiClick", 0.028f, 0.25f);
        public static AudioClip CreateBlueprintPlace() => CreateToneSweep("SFX_Blueprint", 420f, 640f, 0.11f, 0.32f);
        public static AudioClip CreateWarHorn() => CreateTriad("SFX_WarHorn", new[] { 220f, 277.18f, 329.63f }, 0.22f, 0.34f);
        public static AudioClip CreateBuildComplete() => CreateTriad("SFX_BuildComplete", new[] { 523.25f, 659.25f, 783.99f }, 0.13f, 0.36f);
        public static AudioClip CreateZoneDiscovered() => CreateTriad("SFX_ZoneDiscovered", new[] { 440f, 554.37f, 659.25f, 880f }, 0.11f, 0.32f);
        public static AudioClip CreateRefundChime() => CreateTriad("SFX_Refund", new[] { 659.25f, 523.25f, 783.99f }, 0.14f, 0.32f);
        public static AudioClip CreateVictoryFanfare() => CreateTriad("SFX_Victory", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.16f, 0.42f);
        public static AudioClip CreateDefeatHorn() => CreateTriad("SFX_Defeat", new[] { 349.23f, 311.13f, 261.63f }, 0.22f, 0.40f);

        private static AudioClip CreateToneSweep(string name, float f0, float f1, float dur, float amp)
        {
            int n = Mathf.Max(64, Mathf.RoundToInt(SfxRate * dur));
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(f0, f1, t);
                phase += 2f * Mathf.PI * freq / SfxRate;
                data[i] = Mathf.Sin(phase) * (1f - t) * (1f - t);
            }
            return BuildClip(name, data, SfxRate, amp);
        }

        private static AudioClip CreateNoiseClick(string name, float dur, float amp)
        {
            int n = Mathf.Max(64, Mathf.RoundToInt(SfxRate * dur));
            float[] data = new float[n];
            uint rng = 177u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                lp = Mathf.Lerp(lp, NextWhite(ref rng), 0.35f);
                data[i] = lp * (1f - t);
            }
            return BuildClip(name, data, SfxRate, amp);
        }

        private static AudioClip CreateTriad(string name, float[] freqs, float noteDur, float amp)
        {
            int noteSamples = Mathf.RoundToInt(SfxRate * noteDur);
            int total = noteSamples * freqs.Length;
            float[] data = new float[total];
            int fade = Mathf.RoundToInt(SfxRate * 0.006f);

            for (int k = 0; k < freqs.Length; k++)
            {
                float f = freqs[k];
                float phase = 0f;
                int start = k * noteSamples;
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / noteSamples;
                    phase += 2f * Mathf.PI * f / SfxRate;
                    float env = Mathf.Exp(-2.2f * t);
                    if (i < fade) env *= (float)i / fade;
                    if (i > noteSamples - fade) env *= (float)(noteSamples - i) / fade;
                    data[start + i] = (Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.2f) * env;
                }
            }
            return BuildClip(name, data, SfxRate, amp);
        }

        private static void AddChirpNote(float[] data, float startSec, float durSec, float f0, float f1, float amp)
        {
            int start = Mathf.RoundToInt(startSec * SfxRate);
            int len = Mathf.RoundToInt(durSec * SfxRate);
            float phase = 0f;
            for (int i = 0; i < len && start + i < data.Length; i++)
            {
                float u = (float)i / len;
                float f = Mathf.Lerp(f0, f1, Mathf.Sin(u * Mathf.PI * 0.65f));
                phase += 2f * Mathf.PI * f / SfxRate;
                float env = Mathf.Sin(u * Mathf.PI);
                data[start + i] += (Mathf.Sin(phase) * 0.82f + Mathf.Sin(phase * 2f) * 0.18f) * env * amp;
            }
        }

        private static void CrossfadeLoopInPlace(float[] data, int overlap)
        {
            int n = data.Length;
            overlap = Mathf.Clamp(overlap, 16, n / 4);
            for (int i = 0; i < overlap; i++)
            {
                float alpha = (float)i / overlap;
                int tailIdx = n - overlap + i;
                data[i] = Mathf.Lerp(data[tailIdx], data[i], alpha);
                data[tailIdx] *= (1f - alpha * 0.25f);
            }
        }

        private static AudioClip BuildClip(string name, float[] raw, int sampleRate, float targetPeak, bool applyEdgeFade = true)
        {
            int n = raw.Length;
            float peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                float v = float.IsFinite(raw[i]) ? Mathf.Abs(raw[i]) : 0f;
                if (v > peak) peak = v;
            }

            float scale = Mathf.Min(targetPeak / peak, 0.95f / peak);
            int fade = applyEdgeFade ? Mathf.Min(n / 6, Mathf.RoundToInt(sampleRate * 0.004f)) : 0;

            float[] clean = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = float.IsFinite(raw[i]) ? raw[i] * scale : 0f;
                if (fade > 0)
                {
                    if (i < fade) v *= (float)i / fade;
                    else if (i > n - fade) v *= Mathf.Max(0f, (float)(n - i) / fade);
                }
                clean[i] = Mathf.Clamp(v, -0.98f, 0.98f);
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
    }
}
