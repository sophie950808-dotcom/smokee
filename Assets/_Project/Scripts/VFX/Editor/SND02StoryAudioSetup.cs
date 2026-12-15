using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// SND02 一鍵生成與掛載工具：
/// 程式合成 5 個零版權 16-bit WAV 劇情音效存入 Assets/_Project/Audio/Story/，
/// 並在 GameScene 的 _Managers 底下掛好 StoryAudioPlayer 與全部 AudioClip。
/// </summary>
public static class SND02StoryAudioSetup
{
    private const string AudioFolder = "Assets/_Project/Audio/Story";
    private const int SampleRate = 22050;

    [MenuItem("Smokee/B - 場景佈置與音效/SND02：生成 5 個零版權劇情音效並接好 StoryAudioPlayer")]
    public static void GenerateAndWireStoryAudio()
    {
        EnsureFolder(AudioFolder);

        string coughPath = AudioFolder + "/SFX_Cough.wav";
        string aiDramaPath = AudioFolder + "/SFX_AiDrama.wav";
        string humPath = AudioFolder + "/SFX_GrandmaHum.wav";
        string doorPath = AudioFolder + "/SFX_GarageDoor.wav";
        string teleportPath = AudioFolder + "/SFX_Teleport.wav";

        WriteWav(coughPath, SynthCough());
        WriteWav(aiDramaPath, SynthAiDramaLoop());
        WriteWav(humPath, SynthGrandmaHum());
        WriteWav(doorPath, SynthGarageDoor());
        WriteWav(teleportPath, SynthTeleport());

        AssetDatabase.Refresh();

        AudioClip coughClip = AssetDatabase.LoadAssetAtPath<AudioClip>(coughPath);
        AudioClip aiDramaClip = AssetDatabase.LoadAssetAtPath<AudioClip>(aiDramaPath);
        AudioClip humClip = AssetDatabase.LoadAssetAtPath<AudioClip>(humPath);
        AudioClip doorClip = AssetDatabase.LoadAssetAtPath<AudioClip>(doorPath);
        AudioClip teleportClip = AssetDatabase.LoadAssetAtPath<AudioClip>(teleportPath);

        StoryAudioPlayer player = UnityEngine.Object.FindFirstObjectByType<StoryAudioPlayer>(FindObjectsInactive.Include);
        if (player == null)
        {
            GameObject managers = GameObject.Find("_Managers");
            GameObject go = new GameObject("StoryAudioPlayer");
            if (managers != null) go.transform.SetParent(managers.transform, false);
            player = go.AddComponent<StoryAudioPlayer>();
            Undo.RegisterCreatedObjectUndo(go, "SND02 Create StoryAudioPlayer");
        }

        SerializedObject so = new SerializedObject(player);
        so.FindProperty("_coughClip").objectReferenceValue = coughClip;
        so.FindProperty("_aiDramaClip").objectReferenceValue = aiDramaClip;
        so.FindProperty("_grandmaHumClip").objectReferenceValue = humClip;
        so.FindProperty("_garageDoorClip").objectReferenceValue = doorClip;
        so.FindProperty("_teleportClip").objectReferenceValue = teleportClip;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(player);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg =
            "✔ 已生成 5 個零版權劇情音效（" + AudioFolder + "）：\n" +
            "  1. SFX_Cough.wav（咳嗽）\n" +
            "  2. SFX_AiDrama.wav（阿公手機 AI 短劇，支援音量互動調小）\n" +
            "  3. SFX_GrandmaHum.wav（自製溫柔懷舊五聲音階老奶奶哼歌）\n" +
            "  4. SFX_GarageDoor.wav（車庫鐵捲門開啟）\n" +
            "  5. SFX_Teleport.wav（夢幻轉場傳送）\n\n" +
            "✔ 已在 _Managers 掛好 StoryAudioPlayer 並全數接上！\n記得按 Ctrl + S 儲存 GameScene 喔！";

        Debug.Log("[SND02]\n" + msg);
        EditorUtility.DisplayDialog("SND02 劇情音效建置完成", msg, "太棒了");
    }

    // 1. 咳嗽（兩聲短促帶喉音共振的濾波氣流）
    private static float[] SynthCough()
    {
        float dur = 0.85f;
        float[] data = new float[(int)(SampleRate * dur)];
        System.Random rng = new System.Random(101);
        float lp = 0f;

        void AddBurst(float startSec, float lenSec, float pitchHz, float amp)
        {
            int s0 = (int)(startSec * SampleRate);
            int count = (int)(lenSec * SampleRate);
            for (int i = 0; i < count && s0 + i < data.Length; i++)
            {
                float u = (float)i / count;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Pow(1f - u, 0.55f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + noise * 0.28f;
                float throat = Mathf.Sin(2f * Mathf.PI * (pitchHz * (1f - 0.25f * u)) * (i / (float)SampleRate));
                data[s0 + i] += (lp * 0.7f + throat * 0.35f) * env * amp;
            }
        }

        AddBurst(0.04f, 0.22f, 210f, 0.85f);
        AddBurst(0.36f, 0.28f, 185f, 0.78f);
        return Normalize(data, 0.88f);
    }

    // 2. AI 短劇（誇張戲劇張力電子節奏＋語調起伏循環，約 4 秒無縫循環）
    private static float[] SynthAiDramaLoop()
    {
        float dur = 4.0f;
        float[] data = new float[(int)(SampleRate * dur)];
        float[] notes = { 330f, 392f, 440f, 392f, 523.25f, 493.88f, 440f, 329.63f };
        float beatLen = dur / notes.Length;

        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)SampleRate;
            int step = Mathf.Min(notes.Length - 1, (int)(t / beatLen));
            float localU = (t - step * beatLen) / beatLen;

            float freq = notes[step];
            float env = Mathf.Sin(Mathf.Min(1f, localU * 10f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - localU * 0.75f, 0.8f);
            float synth = (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * freq * t)) * env * 0.35f;

            // 模擬手機小喇叭誇張短劇語速起伏
            float chatter = Mathf.Sin(2f * Mathf.PI * (240f + 90f * Mathf.Sin(t * 9f)) * t)
                          * Mathf.Max(0f, Mathf.Sin(t * 15f)) * 0.22f;

            data[i] = synth + chatter;
        }
        return Normalize(data, 0.78f);
    }

    // 3. 老奶奶哼歌（原創溫柔懷舊五聲音階旋律，零版權問題，約 6 秒）
    private static float[] SynthGrandmaHum()
    {
        // 原創柔和五聲音階旋律（C4=261.6, D4=293.7, E4=329.6, G4=392.0, A4=440.0）
        float[] freqs = { 293.66f, 329.63f, 392.00f, 329.63f, 293.66f, 261.63f, 293.66f, 329.63f, 261.63f };
        float[] durs  = { 0.55f,   0.55f,   0.95f,   0.55f,   0.55f,   0.95f,   0.55f,   0.55f,   1.15f   };

        float total = 0f;
        for (int k = 0; k < durs.Length; k++) total += durs[k];
        float[] data = new float[(int)(SampleRate * total)];

        int cursor = 0;
        for (int n = 0; n < freqs.Length; n++)
        {
            int len = (int)(durs[n] * SampleRate);
            float f = freqs[n];
            for (int i = 0; i < len && cursor + i < data.Length; i++)
            {
                float u = (float)i / len;
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(u * 7f);
                float release = Mathf.Clamp01((1f - u) * 5f);
                float env = attack * release;
                float vib = 1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 5.2f * t);
                // 模擬閉口溫柔哼鳴「嗯～♪」（基頻為主＋柔和二倍泛音）
                float wave = Mathf.Sin(2f * Mathf.PI * f * vib * t) * 0.75f
                           + Mathf.Sin(4f * Mathf.PI * f * vib * t) * 0.18f
                           + Mathf.Sin(6f * Mathf.PI * f * vib * t) * 0.05f;
                data[cursor + i] = wave * env;
            }
            cursor += len;
        }
        return Normalize(data, 0.75f);
    }

    // 4. 車庫鐵捲門上升（低沉金屬捲動轟隆＋輕微鍊條聲，約 1.8 秒）
    private static float[] SynthGarageDoor()
    {
        float dur = 1.8f;
        float[] data = new float[(int)(SampleRate * dur)];
        System.Random rng = new System.Random(202);
        float lp = 0f;

        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float env = Mathf.Clamp01(u * 8f) * Mathf.Clamp01((1f - u) * 5f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.88f + noise * 0.12f;
            float rumble = Mathf.Sin(2f * Mathf.PI * (52f + u * 18f) * t) * 0.45f;
            float rattle = Mathf.Sin(2f * Mathf.PI * 16f * t) * 0.25f + 0.75f;
            data[i] = (lp * 0.65f + rumble) * rattle * env;
        }
        return Normalize(data, 0.82f);
    }

    // 5. 傳送（柔和夢幻的滑音風鈴，約 0.9 秒）
    private static float[] SynthTeleport()
    {
        float dur = 0.95f;
        float[] data = new float[(int)(SampleRate * dur)];

        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float env = Mathf.Sin(u * Mathf.PI) * Mathf.Pow(1f - u * 0.5f, 0.7f);
            float sweep = Mathf.Lerp(380f, 880f, u * u);
            float chime1 = Mathf.Sin(2f * Mathf.PI * sweep * t) * 0.45f;
            float chime2 = Mathf.Sin(2f * Mathf.PI * 659.25f * t) * Mathf.Exp(-t * 3.5f) * 0.35f;
            float chime3 = Mathf.Sin(2f * Mathf.PI * 987.77f * t) * Mathf.Exp(-Mathf.Max(0f, t - 0.15f) * 4f) * (t > 0.15f ? 0.30f : 0f);
            data[i] = (chime1 + chime2 + chime3) * env;
        }
        return Normalize(data, 0.80f);
    }

    private static float[] Normalize(float[] samples, float targetPeak)
    {
        float max = 0.0001f;
        for (int i = 0; i < samples.Length; i++)
        {
            float a = Mathf.Abs(samples[i]);
            if (a > max) max = a;
        }
        float gain = targetPeak / max;
        for (int i = 0; i < samples.Length; i++) samples[i] *= gain;
        return samples;
    }

    private static void WriteWav(string assetPath, float[] samples)
    {
        int byteCount = samples.Length * 2;
        using (FileStream fs = new FileStream(assetPath, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + byteCount);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(byteCount);

            for (int i = 0; i < samples.Length; i++)
            {
                short s = (short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32767, 32767);
                bw.Write(s);
            }
        }
    }

    private static void EnsureFolder(string folderPath)
    {
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
