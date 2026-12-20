using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Babble.Samples
{
    /// <summary>
    /// Demo: builds a simple dialogue box at runtime and plays a few lines, each with a different voice.
    /// Open Samples/BabbleDemo.unity and press Play (or add this component to an empty GameObject in any scene).
    /// </summary>
    public class BabbleDemo : MonoBehaviour
    {
        [System.Serializable]
        public class Line
        {
            public string speakerName = "Knight";
            public BabbleVoice voice;
            [Range(-12f, 12f)] public float pitchShift = 0f;
            [TextArea(2, 4)] public string text = "Hello!";
        }

        public List<Line> lines = new List<Line>();
        [Tooltip("Seconds to wait after a line before the next one.")]
        public float holdSeconds = 1.2f;
        public bool loop = true;

        private TMP_Text nameLabel;
        private BabbleTypewriter typewriter;
        private BabbleSpeaker speaker;
        private RectTransform box;

        private IEnumerator Start()
        {
            BuildUI();
            if (lines.Count == 0) { typewriter.Label.text = "Add some lines to the BabbleDemo component."; yield break; }
            do
            {
                foreach (var line in lines)
                {
                    nameLabel.text = line.speakerName;
                    speaker.voice = line.voice;
                    speaker.pitchShift = line.pitchShift;
                    typewriter.Play(line.text, speaker);
                    while (typewriter.IsTyping) yield return null;
                    yield return new WaitForSecondsRealtime(holdSeconds);
                }
            } while (loop);
        }

        private void BuildUI()
        {
            speaker = gameObject.AddComponent<BabbleSpeaker>();
            // a small bounce of the box on every blip, using the onBlip event
            speaker.onBlip.AddListener(() => StartCoroutine(Bounce()));

            var canvasGo = new GameObject("Babble Demo Canvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);

            box = new GameObject("Box", typeof(Image)).GetComponent<RectTransform>();
            box.SetParent(canvasGo.transform, false);
            box.anchorMin = new Vector2(0.1f, 0.06f); box.anchorMax = new Vector2(0.9f, 0.32f);
            box.offsetMin = box.offsetMax = Vector2.zero;
            box.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.14f, 0.92f);

            nameLabel = MakeText(box, "Name", 30, FontStyles.Bold, new Color(1f, 0.8f, 0.35f));
            var nr = nameLabel.rectTransform;
            nr.anchorMin = new Vector2(0f, 1f); nr.anchorMax = new Vector2(1f, 1f);
            nr.pivot = new Vector2(0f, 1f);
            nr.offsetMin = new Vector2(28f, -56f); nr.offsetMax = new Vector2(-28f, -14f);

            var body = MakeText(box, "Text", 34, FontStyles.Normal, Color.white);
            var br = body.rectTransform;
            br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one;
            br.offsetMin = new Vector2(28f, 18f); br.offsetMax = new Vector2(-28f, -60f);
            typewriter = body.gameObject.AddComponent<BabbleTypewriter>();
        }

        private static TMP_Text MakeText(Transform parent, string name, float size, FontStyles style, Color color)
        {
            var t = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            return t;
        }

        private IEnumerator Bounce()
        {
            if (box == null) yield break;
            box.localScale = new Vector3(1.01f, 1.03f, 1f);
            yield return null;
            yield return null;
            box.localScale = Vector3.one;
        }
    }
}
