using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Babble
{
    /// <summary>Tiny synthesizer for voice blips (no audio files needed).</summary>
    public static class BabbleSynth
    {
        public const int Rate = 44100;

        /// <summary>One blip at the voice's base pitch as an AudioClip.</summary>
        public static AudioClip Blip(BabbleVoice v)
        {
            var data = Render(v, 1f);
            var clip = AudioClip.Create("Blip_" + v.name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Renders one blip at pitchMul x the voice pitch (mono samples, -0.5..0.5).</summary>
        public static float[] Render(BabbleVoice v, float pitchMul)
        {
            int n = Mathf.Max(16, Mathf.RoundToInt(v.length * Rate));
            var data = new float[n];
            double phase = 0;
            float lp = 0f;
            float cutoff = Mathf.Lerp(1f, 0.08f, v.muffle);
            var rng = new System.Random(1234);
            float noiseHold = 0f; int noiseCounter = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float k = i / (float)n;
                float semi = v.glide * k + v.vibrato * Mathf.Sin(2f * Mathf.PI * v.vibratoRate * t);
                float f = v.pitch * pitchMul * Mathf.Pow(2f, semi / 12f);
                phase += f / Rate;
                float p = (float)(phase - System.Math.Floor(phase));
                float s = v.wave switch
                {
                    BabbleWave.Square => p < 0.5f ? 1f : -1f,
                    BabbleWave.Pulse => p < 0.2f ? 1f : -0.25f,
                    BabbleWave.Triangle => 1f - 4f * Mathf.Abs(p - 0.5f),
                    BabbleWave.Saw => 2f * p - 1f,
                    BabbleWave.Sine => Mathf.Sin(2f * Mathf.PI * p),
                    _ => 0f,
                };
                // pitched noise (sample-and-hold at the voice frequency) keeps some tone even for crackly voices
                if (--noiseCounter <= 0)
                {
                    noiseHold = (float)(rng.NextDouble() * 2.0 - 1.0);
                    noiseCounter = Mathf.Max(1, Mathf.RoundToInt(Rate / (f * 4f)));
                }
                float mix = v.wave == BabbleWave.Noise ? 1f : v.noise;
                s = Mathf.Lerp(s, noiseHold, mix);
                lp += (s - lp) * cutoff;
                // envelope: 3 ms attack, then a curved decay (a "syllable")
                float env = Mathf.Min(1f, t / 0.003f) * Mathf.Pow(1f - k, 1.6f);
                data[i] = lp * env * 0.5f;
            }
            return data;
        }

        /// <summary>Renders the babble of a whole text into one clip (editor previews, cutscenes, offline use).</summary>
        public static AudioClip Babble(BabbleVoice v, string text, float lettersPerSecond, float pitchShiftSemitones = 0f)
        {
            var samples = new List<float>();
            float step = 1f / Mathf.Max(1f, lettersPerSecond);
            int letter = 0;
            double t = 0;
            foreach (char c in BabbleText.StripTags(text))
            {
                int at = Mathf.RoundToInt((float)t * Rate);
                t += step * BabbleText.Weight(c);
                if (!BabbleText.Speaks(c)) continue;
                if (letter++ % Mathf.Max(1, v.lettersPerBlip) != 0) continue;
                var blip = Render(v, v.PitchFor(c, pitchShiftSemitones));
                while (samples.Count < at + blip.Length) samples.Add(0f);
                for (int i = 0; i < blip.Length; i++) samples[at + i] += blip[i] * v.volume;
            }
            int end = Mathf.RoundToInt((float)t * Rate) + Rate / 10;
            while (samples.Count < end) samples.Add(0f);
            var clip = AudioClip.Create("Babble_" + v.name, samples.Count, 1, Rate, false);
            clip.SetData(samples.ToArray(), 0);
            return clip;
        }
    }

    /// <summary>Text helpers shared by the speaker, the typewriter and the previews.</summary>
    public static class BabbleText
    {
        private static readonly Regex Tags = new Regex("<[^>]*>");

        /// <summary>Removes rich-text tags such as &lt;b&gt; or &lt;color=red&gt;.</summary>
        public static string StripTags(string text) => Tags.Replace(text ?? "", "");

        public static bool IsCjk(char c) => c >= 0x2E80 && c <= 0x9FFF || c >= 0xF900 && c <= 0xFAFF || c >= 0xFF00 && c <= 0xFFEF;
        public static bool IsComma(char c) => ",;:，、；：".IndexOf(c) >= 0;
        public static bool IsSentenceEnd(char c) => ".!?。！？…".IndexOf(c) >= 0;

        /// <summary>True for characters that make a sound (letters, digits, CJK); false for spaces and punctuation.</summary>
        public static bool Speaks(char c) => !char.IsWhiteSpace(c) && !char.IsPunctuation(c) && !char.IsSymbol(c);

        /// <summary>
        /// Relative typing time of a character: 1 for a letter, longer for CJK characters, pauses after commas and
        /// sentence ends. Multiply by 1 / lettersPerSecond to get seconds.
        /// </summary>
        public static float Weight(char c, float commaPause = 4f, float sentencePause = 8f) =>
            IsSentenceEnd(c) ? sentencePause : IsComma(c) ? commaPause : IsCjk(c) ? 1.8f : 1f;
    }
}
