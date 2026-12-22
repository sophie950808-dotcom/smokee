#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Linq;
/// <summary>只建立原生資產參照，不修改角色或原動畫。</summary>
public static class UStoryAnimationSetup
{
    [MenuItem("Smokee/U 美術/17 接上故事骨架動畫")]
    public static void Apply()
    {
        const string path="Assets/_Project/Resources/UStoryAnimationLibrary.asset";
        var data=AssetDatabase.LoadAssetAtPath<UStoryAnimationLibrary>(path);
        if(!data){data=ScriptableObject.CreateInstance<UStoryAnimationLibrary>();AssetDatabase.CreateAsset(data,path);}
        data.Cough=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Models/Animations/Player/Anim_Player_Cough.fbx").OfType<AnimationClip>().FirstOrDefault(x=>!x.name.StartsWith("__preview"));
        data.Talk=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Models/Animations/NPC/Talking1.fbx").OfType<AnimationClip>().FirstOrDefault(x=>!x.name.StartsWith("__preview"));
        data.DramaA=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/P05_Girl/CharacterVisual_P05_Girl_Phone.prefab");
        data.DramaB=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/P09_Grandpa/CharacterVisual_P09_Grandpa_Phone.prefab");
        EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();
        BakeSound("boss-evil-laugh");BakeSound("boss-glass-shatter");
        Debug.Log($"R4_STORY: Cough={data.Cough}, Talk={data.Talk}, A={data.DramaA}, B={data.DramaB}");
    }
    private static void BakeSound(string name)
    {
        string input="Assets/_Project/Resources/UAudio/Sources/"+name+".mp3";
        var importer=AssetImporter.GetAtPath(input) as AudioImporter;
        if(!importer)throw new System.InvalidOperationException("缺少音效素材："+input);
        var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.DecompressOnLoad;importer.defaultSampleSettings=settings;importer.SaveAndReimport();
        var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(input);clip.LoadAudioData();var samples=new float[clip.samples*clip.channels];
        if(!clip.GetData(samples,0))throw new System.InvalidOperationException("無法讀取音效："+name);
        float peak=0;foreach(float value in samples)peak=Mathf.Max(peak,Mathf.Abs(value));
        int first=0;float threshold=Mathf.Max(.004f,peak*.08f);while(first<samples.Length&&Mathf.Abs(samples[first])<threshold)first++;
        first=Mathf.Max(0,first/clip.channels-Mathf.RoundToInt(clip.frequency*.004f))*clip.channels;
        string output="Assets/_Project/Resources/UAudio/"+name+".wav";
        using(var file=new System.IO.BinaryWriter(System.IO.File.Create(output)))
        {
            int bytes=(samples.Length-first)*2;file.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));file.Write(36+bytes);file.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));file.Write(16);file.Write((short)1);file.Write((short)clip.channels);file.Write(clip.frequency);file.Write(clip.frequency*clip.channels*2);file.Write((short)(clip.channels*2));file.Write((short)16);file.Write(System.Text.Encoding.ASCII.GetBytes("data"));file.Write(bytes);
            for(int i=first;i<samples.Length;i++)file.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i],-1,1)*32760));
        }
        AssetDatabase.ImportAsset(output);
    }
}
#endif
