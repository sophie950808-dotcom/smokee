using UnityEngine;

namespace Babble
{
    public enum BabbleWave { Square, Pulse, Triangle, Saw, Sine, Noise }

    public enum BabblePitchMode
    {
        /// <summary>Every blip gets a small random pitch (never the same sound twice in a row).</summary>
        Random,
        /// <summary>Each letter always has the same pitch (the same word always "sounds" the same).</summary>
        PerLetter,
    }

    /// <summary>
    /// A character's "babble" voice (Animal Crossing / Undertale style): one short synthesized blip played every few
    /// letters while text types. Small random pitch changes keep it from getting repetitive.
    /// No audio files are needed; optional custom clips can replace the synthesized blip.
    /// </summary>
    [CreateAssetMenu(menuName = "Babble Voice/Voice", fileName = "BV_NewVoice", order = 0)]
    public class BabbleVoice : ScriptableObject
    {
        [Header("Tone")]
        [Tooltip("Waveform: Square = retro game, Pulse = thin / nasal, Triangle = soft, Saw = buzzy, Sine = pure / bell, Noise = crackle / whisper.")]
        public BabbleWave wave = BabbleWave.Square;
        [Tooltip("Base pitch of a blip (Hz). Low = big / old / heavy, high = small / young / fragile.")]
        [Range(60f, 2000f)] public float pitch = 440f;
        [Tooltip("Pitch glide over one blip (semitones). Negative = falling, like a spoken syllable.")]
        [Range(-12f, 12f)] public float glide = -3f;
        [Tooltip("Blip length in seconds (about 0.03 - 0.05 s sounds like speech).")]
        [Range(0.015f, 0.2f)] public float length = 0.045f;
        [Tooltip("Mix of noise into the tone (crackle, breath, whisper).")]
        [Range(0f, 1f)] public float noise = 0f;
        [Tooltip("Vibrato depth in semitones (wobbly, old or magical voices).")]
        [Range(0f, 3f)] public float vibrato = 0f;
        [Tooltip("Vibrato speed (Hz).")]
        [Range(1f, 30f)] public float vibratoRate = 12f;
        [Tooltip("Soft low-pass: 0 = bright / buzzy, 1 = dull / muffled.")]
        [Range(0f, 1f)] public float muffle = 0.25f;

        [Header("Variation")]
        [Tooltip("Random = a new random pitch every blip. PerLetter = the same letter always gets the same pitch.")]
        public BabblePitchMode pitchMode = BabblePitchMode.Random;
        [Tooltip("Random pitch range per blip in semitones (+-).")]
        [Range(0f, 7f)] public float pitchVariation = 2f;

        [Header("Rhythm")]
        [Tooltip("A blip every N letters. CJK characters count as one letter each. 1 = chatty, 3 = slow / heavy.")]
        [Range(1, 6)] public int lettersPerBlip = 2;
        [Range(0f, 1f)] public float volume = 0.6f;

        [Header("Custom sounds (optional)")]
        [Tooltip("If set, these clips are used instead of the synthesized blip (round-robin, still with random pitch).")]
        public AudioClip[] clips;

        private AudioClip baked;
        private int bakedHash;
        private int roundRobin;

        /// <summary>The blip clip at the base pitch (synthesized once and cached; rebuilt when a field changes).</summary>
        public AudioClip GetClip()
        {
            if (clips != null && clips.Length > 0)
            {
                var c = clips[roundRobin++ % clips.Length];
                if (c != null) return c;
            }
            int hash = SettingsHash();
            if (baked == null || bakedHash != hash)
            {
                baked = BabbleSynth.Blip(this);
                bakedHash = hash;
            }
            return baked;
        }

        /// <summary>Playback pitch multiplier for one blip (variation, per-letter mapping, extra shift in semitones).</summary>
        public float PitchFor(char letter, float extraSemitones = 0f, float variationScale = 1f)
        {
            float range = pitchVariation * variationScale;
            float semi;
            if (pitchMode == BabblePitchMode.PerLetter)
            {
                uint h = (uint)char.ToLowerInvariant(letter) * 2654435761u;
                semi = ((h >> 16) % 1000 / 999f * 2f - 1f) * range;
            }
            else semi = Random.Range(-range, range);
            return Mathf.Pow(2f, (semi + extraSemitones) / 12f);
        }

        /// <summary>Copies every setting from another voice (used by the presets).</summary>
        public void CopyFrom(BabbleVoice other)
        {
            wave = other.wave; pitch = other.pitch; glide = other.glide; length = other.length; noise = other.noise;
            vibrato = other.vibrato; vibratoRate = other.vibratoRate; muffle = other.muffle; pitchMode = other.pitchMode;
            pitchVariation = other.pitchVariation; lettersPerBlip = other.lettersPerBlip; volume = other.volume;
            baked = null;
        }

        private int SettingsHash()
        {
            unchecked
            {
                int h = (int)wave;
                foreach (var f in new[] { pitch, glide, length, noise, vibrato, vibratoRate, muffle })
                    h = h * 31 + f.GetHashCode();
                return h;
            }
        }

        private void OnValidate() => baked = null;
    }
}
