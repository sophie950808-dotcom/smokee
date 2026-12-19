using UnityEditor;
using UnityEngine;

namespace Babble.Editor
{
    [CustomEditor(typeof(BabbleVoice))]
    public class BabbleVoiceEditor : UnityEditor.Editor
    {
        private static string sampleText = BabbleEditorTools.SampleText;
        private static float previewSpeed = 30f;
        private static bool autoBlip = true;

        public override void OnInspectorGUI()
        {
            var v = (BabbleVoice)target;

            EditorGUILayout.LabelField("Listen", EditorStyles.boldLabel);
            sampleText = EditorGUILayout.TextField("Sample Text", sampleText);
            previewSpeed = EditorGUILayout.Slider("Letters / Second", previewSpeed, 5f, 80f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("▶ Preview", "Babble the sample text with this voice."), GUILayout.Height(26f)))
                    BabbleEditorTools.Preview(v, sampleText, previewSpeed);
                if (GUILayout.Button(new GUIContent("Blip", "One blip at the base pitch."), GUILayout.Width(60f), GUILayout.Height(26f)))
                    BabbleEditorTools.Play(BabbleSynth.Blip(v));
                autoBlip = GUILayout.Toggle(autoBlip, new GUIContent("Blip on change", "Play a blip after every tweak, so you can tune by ear."), GUILayout.Width(110f));
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Start from a preset", EditorStyles.boldLabel);
            const int perRow = 3;
            var presets = BabbleEditorTools.Presets;
            for (int i = 0; i < presets.Length; i += perRow)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int j = i; j < Mathf.Min(i + perRow, presets.Length); j++)
                    {
                        var p = presets[j];
                        if (GUILayout.Button(new GUIContent(p.name, p.description)))
                        {
                            Undo.RecordObject(v, "Apply Babble Preset");
                            p.apply(v);
                            EditorUtility.SetDirty(v);
                            BabbleEditorTools.Preview(v, sampleText, previewSpeed);
                        }
                    }
                }
            }

            EditorGUILayout.Space(6f);
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck() && autoBlip && Event.current.type != EventType.Layout)
                EditorApplication.delayCall += () => { if (v != null) BabbleEditorTools.Play(BabbleSynth.Blip(v)); };
        }
    }

    [CustomEditor(typeof(BabbleSpeaker))]
    public class BabbleSpeakerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var s = (BabbleSpeaker)target;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(s.voice == null))
                    if (GUILayout.Button(new GUIContent("▶ Preview Voice", "Babble a sample line with this speaker's voice and pitch shift."), GUILayout.Height(24f)))
                        BabbleEditorTools.Preview(s.voice, BabbleEditorTools.SampleText, s.lettersPerSecond, s.pitchShift);
                using (new EditorGUI.DisabledScope(!Application.isPlaying || s.voice == null))
                    if (GUILayout.Button(new GUIContent("Speak (Play mode)", "Calls Speak() on this component, through its own AudioSources."), GUILayout.Height(24f)))
                        s.Speak(BabbleEditorTools.SampleText);
            }
            if (s.voice == null)
                EditorGUILayout.HelpBox("Assign a voice: Create > Babble Voice > Voice, or a preset in Assets/BabbleVoice/Presets.", MessageType.Info);
            DrawDefaultInspector();
        }
    }
}
