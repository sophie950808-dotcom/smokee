using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;

namespace Babble
{
    /// <summary>
    /// Gives a GameObject a babble voice. Three ways to use it:
    ///  1. Your own typewriter: call <see cref="Letter"/> for every character it reveals (it decides when to blip).
    ///  2. BabbleTypewriter (TextMeshPro): assign this speaker and call Play(text); everything is automatic.
    ///  3. Sound only: <see cref="Speak"/> babbles a text without showing it (barks, crowd chatter, phone calls).
    /// </summary>
    [AddComponentMenu("Babble Voice/Babble Speaker")]
    public class BabbleSpeaker : MonoBehaviour
    {
        [Tooltip("The voice asset (Create > Babble Voice > Voice, or one of the presets).")]
        public BabbleVoice voice;
        [Tooltip("Extra volume for this speaker, on top of the voice's own volume.")]
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Shifts every blip (semitones). + = excited / younger, - = sad / bigger. Can be changed per line.")]
        [Range(-12f, 12f)] public float pitchShift = 0f;
        [Tooltip("Multiplier on the voice's random pitch range. 0 = monotone (robot), 2 = very lively.")]
        [Range(0f, 3f)] public float variationScale = 1f;

        [Header("Audio")]
        [Tooltip("0 = 2D (same volume everywhere, for dialogue boxes), 1 = 3D (quieter far from the listener).")]
        [Range(0f, 1f)] public float spatialBlend = 0f;
        [Tooltip("Blips that can overlap (their tails ring into each other).")]
        [Range(1, 12)] public int polyphony = 4;
        [Tooltip("Optional mixer group (e.g. a Voice / SFX volume slider).")]
        public AudioMixerGroup output;

        [Header("Speak() timing")]
        [Tooltip("Letters per second used by Speak().")]
        [Range(1f, 120f)] public float lettersPerSecond = 30f;
        [Tooltip("Pause after , ; : (in letters).")]
        [Range(0f, 20f)] public float commaPause = 4f;
        [Tooltip("Pause after . ! ? (in letters).")]
        [Range(0f, 30f)] public float sentencePause = 8f;
        [Tooltip("Keep talking while the game is paused (Time.timeScale = 0).")]
        public bool useUnscaledTime = true;

        [Header("Events")]
        [Tooltip("Called on every blip: open a mouth sprite, bounce the character, flash a light...")]
        public UnityEvent onBlip = new UnityEvent();

        private AudioSource[] sources;
        private int nextSource;
        private int letterCount;
        private Coroutine speaking;

        /// <summary>True while <see cref="Speak"/> is running.</summary>
        public bool IsSpeaking => speaking != null;

        /// <summary>Call at the start of every new line, so the first letter always speaks.</summary>
        public void ResetLetters() => letterCount = 0;

        /// <summary>
        /// Tell the speaker that one character was revealed. Spaces and punctuation are silent; every
        /// voice.lettersPerBlip-th letter plays a blip. Returns true when a blip was played.
        /// </summary>
        public bool Letter(char c)
        {
            if (voice == null || !BabbleText.Speaks(c)) return false;
            bool blip = letterCount % Mathf.Max(1, voice.lettersPerBlip) == 0;
            letterCount++;
            if (blip) Blip(c);
            return blip;
        }

        /// <summary>Plays one blip right now (the letter only matters for the PerLetter pitch mode).</summary>
        public void Blip(char letter = 'a')
        {
            if (voice == null) return;
            EnsureSources();
            var src = sources[nextSource];
            nextSource = (nextSource + 1) % sources.Length;
            src.pitch = Mathf.Clamp(voice.PitchFor(letter, pitchShift, variationScale), 0.1f, 3f);
            src.PlayOneShot(voice.GetClip(), voice.volume * volume);
            onBlip.Invoke();
        }

        /// <summary>Babbles a text without displaying it. Rich-text tags are ignored. Stops any previous Speak.</summary>
        public void Speak(string text)
        {
            StopSpeaking();
            speaking = StartCoroutine(SpeakRoutine(text));
        }

        public void StopSpeaking()
        {
            if (speaking != null) StopCoroutine(speaking);
            speaking = null;
        }

        private IEnumerator SpeakRoutine(string text)
        {
            ResetLetters();
            float clock = 0f;
            foreach (char c in BabbleText.StripTags(text))
            {
                Letter(c);
                clock += BabbleText.Weight(c, commaPause, sentencePause) / Mathf.Max(1f, lettersPerSecond);
                while (clock > 0f)
                {
                    yield return null;
                    clock -= useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                }
            }
            speaking = null;
        }

        private void EnsureSources()
        {
            if (sources != null && sources.Length == polyphony && sources[0] != null)
            {
                foreach (var s in sources) { s.spatialBlend = spatialBlend; s.outputAudioMixerGroup = output; }
                return;
            }
            if (sources != null) foreach (var s in sources) if (s != null) Destroy(s);
            sources = new AudioSource[Mathf.Max(1, polyphony)];
            for (int i = 0; i < sources.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = spatialBlend;
                s.outputAudioMixerGroup = output;
                s.hideFlags = HideFlags.HideInInspector;
                sources[i] = s;
            }
            nextSource = 0;
        }

        private void OnDisable() => StopSpeaking();
    }
}
