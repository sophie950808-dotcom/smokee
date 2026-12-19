using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace Babble
{
    /// <summary>
    /// Ready-made typewriter for a TextMeshPro text: reveals the text letter by letter (with pauses after punctuation)
    /// and lets the speaker babble along. Rich-text tags (&lt;b&gt;, &lt;color&gt;...) work as usual.
    /// </summary>
    [AddComponentMenu("Babble Voice/Babble Typewriter (TMP)")]
    [RequireComponent(typeof(TMP_Text))]
    public class BabbleTypewriter : MonoBehaviour
    {
        [Tooltip("Who is talking. Can be swapped per line with Play(text, speaker).")]
        public BabbleSpeaker speaker;
        [Range(1f, 120f)] public float lettersPerSecond = 30f;
        [Tooltip("Pause after , ; : (in letters).")]
        [Range(0f, 20f)] public float commaPause = 4f;
        [Tooltip("Pause after . ! ? (in letters).")]
        [Range(0f, 30f)] public float sentencePause = 8f;
        [Tooltip("Keep typing while the game is paused (Time.timeScale = 0).")]
        public bool useUnscaledTime = true;
        [Tooltip("Called when the whole line is shown (typed out or skipped).")]
        public UnityEvent onFinished = new UnityEvent();

        private TMP_Text label;
        private Coroutine routine;

        /// <summary>True while letters are still appearing.</summary>
        public bool IsTyping => routine != null;

        public TMP_Text Label => label != null ? label : label = GetComponent<TMP_Text>();

        /// <summary>Types a new line. Pass a speaker to change who talks for this line.</summary>
        public void Play(string text, BabbleSpeaker who = null)
        {
            if (who != null) speaker = who;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Type(text));
        }

        /// <summary>Shows the rest of the line at once (typical "press to skip").</summary>
        public void Skip()
        {
            if (routine == null) return;
            StopCoroutine(routine);
            Finish();
        }

        private IEnumerator Type(string text)
        {
            var tmp = Label;
            tmp.text = text;
            tmp.maxVisibleCharacters = 0;
            tmp.ForceMeshUpdate();
            int total = tmp.textInfo.characterCount;   // visible characters only (tags are not counted)
            if (speaker != null) speaker.ResetLetters();

            float clock = 0f;
            for (int i = 0; i < total; i++)
            {
                char c = tmp.textInfo.characterInfo[i].character;
                tmp.maxVisibleCharacters = i + 1;
                if (speaker != null) speaker.Letter(c);
                clock += BabbleText.Weight(c, commaPause, sentencePause) / Mathf.Max(1f, lettersPerSecond);
                while (clock > 0f)
                {
                    yield return null;
                    clock -= useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                }
            }
            Finish();
        }

        private void Finish()
        {
            Label.maxVisibleCharacters = int.MaxValue;
            routine = null;
            onFinished.Invoke();
        }
    }
}
