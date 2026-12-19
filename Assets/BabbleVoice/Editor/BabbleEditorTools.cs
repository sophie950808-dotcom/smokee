using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Babble.Editor
{
    /// <summary>Editor helpers: audio preview in Edit mode and the built-in voice presets.</summary>
    public static class BabbleEditorTools
    {
        public const string SampleText = "Hello there, traveler! Nice weather today, huh?";
        public const string PresetFolder = "Assets/BabbleVoice/Presets";

        private static AudioSource previewSource;

        /// <summary>
        /// Plays a clip in the editor (Edit and Play mode) through a hidden AudioSource. Unity's internal preview
        /// player stays silent for clips made with AudioClip.Create, so this is needed for synthesized voices.
        /// </summary>
        public static void Play(AudioClip clip)
        {
            if (clip == null) return;
            if (previewSource == null)
            {
                var go = EditorUtility.CreateGameObjectWithHideFlags("Babble Voice Preview", HideFlags.HideAndDontSave, typeof(AudioSource));
                previewSource = go.GetComponent<AudioSource>();
                previewSource.playOnAwake = false;
                previewSource.spatialBlend = 0f;
                previewSource.ignoreListenerPause = true;
            }
            previewSource.Stop();
            previewSource.clip = clip;
            previewSource.volume = 1f;
            previewSource.Play();
        }

        /// <summary>Plays the babble of a text with a voice.</summary>
        public static void Preview(BabbleVoice voice, string text, float lettersPerSecond = 30f, float pitchShift = 0f)
        {
            if (voice == null) return;
            Play(BabbleSynth.Babble(voice, text, lettersPerSecond, pitchShift));
        }

        // ------------------------------------------------------------------ presets

        public struct Preset
        {
            public string name, description;
            public Action<BabbleVoice> apply;
        }

        public static readonly Preset[] Presets =
        {
            P("Knight", "Low square, steady: heroes, guards, grown-ups.", v => Set(v, BabbleWave.Square, 300, -2, 0.045f, 0, 0, 12, 0.35f, BabblePitchMode.Random, 2, 2, 0.6f)),
            P("Mage", "Soft triangle with a rising glide and a little vibrato: wise, mysterious.", v => Set(v, BabbleWave.Triangle, 520, 2, 0.05f, 0, 0.6f, 9, 0.15f, BabblePitchMode.Random, 2.5f, 2, 0.6f)),
            P("Archer", "Thin pulse, quick and bright: young, nimble characters.", v => Set(v, BabbleWave.Pulse, 680, -3, 0.035f, 0, 0, 12, 0.3f, BabblePitchMode.Random, 3, 2, 0.6f)),
            P("Rogue", "Low saw with breath noise, muffled: shady, whispering.", v => Set(v, BabbleWave.Saw, 240, -1, 0.05f, 0.5f, 0, 12, 0.65f, BabblePitchMode.Random, 1.5f, 2, 0.5f)),
            P("Tiny", "High short sine, every letter: small creatures, pots, kids.", v => Set(v, BabbleWave.Sine, 1250, -5, 0.03f, 0, 0, 12, 0.25f, BabblePitchMode.Random, 4, 1, 0.6f)),
            P("Sparkle", "Very high sine with fast vibrato, same pitch per letter: fairies, treasure, magic items.", v => Set(v, BabbleWave.Sine, 1600, 0, 0.04f, 0, 1.5f, 25, 0.25f, BabblePitchMode.PerLetter, 5, 1, 0.45f)),
            P("Crackle", "Noise with a falling glide: fire, radio, ghosts.", v => Set(v, BabbleWave.Noise, 520, -6, 0.04f, 0, 0, 12, 0.3f, BabblePitchMode.Random, 3, 2, 0.6f)),
            P("Giant", "Very low, long and muffled, few blips: giants, trees, golems.", v => Set(v, BabbleWave.Triangle, 130, -4, 0.07f, 0.15f, 0, 12, 0.5f, BabblePitchMode.Random, 1.5f, 3, 0.8f)),
            P("Robot", "Flat square, no pitch variation: robots, computers, announcers.", v => Set(v, BabbleWave.Square, 220, 0, 0.03f, 0, 0, 12, 0.1f, BabblePitchMode.PerLetter, 0, 1, 0.5f)),
        };

        private static Preset P(string name, string description, Action<BabbleVoice> apply) =>
            new Preset { name = name, description = description, apply = apply };

        private static void Set(BabbleVoice v, BabbleWave wave, float pitch, float glide, float length, float noise,
            float vibrato, float vibratoRate, float muffle, BabblePitchMode mode, float variation, int lettersPerBlip, float volume)
        {
            v.wave = wave; v.pitch = pitch; v.glide = glide; v.length = length; v.noise = noise;
            v.vibrato = vibrato; v.vibratoRate = vibratoRate; v.muffle = muffle; v.pitchMode = mode;
            v.pitchVariation = variation; v.lettersPerBlip = lettersPerBlip; v.volume = volume;
        }

        /// <summary>Creates (or refreshes) one voice asset per preset in Assets/BabbleVoice/Presets.</summary>
        [MenuItem("Tools/Babble Voice/Create Preset Voices")]
        public static void CreatePresetAssets()
        {
            Directory.CreateDirectory(PresetFolder);
            foreach (var p in Presets)
            {
                string path = $"{PresetFolder}/BV_{p.name}.asset";
                var v = AssetDatabase.LoadAssetAtPath<BabbleVoice>(path);
                if (v == null) { v = ScriptableObject.CreateInstance<BabbleVoice>(); AssetDatabase.CreateAsset(v, path); }
                p.apply(v);
                EditorUtility.SetDirty(v);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Babble Voice: {Presets.Length} preset voices in {PresetFolder}");
        }
    }
}
