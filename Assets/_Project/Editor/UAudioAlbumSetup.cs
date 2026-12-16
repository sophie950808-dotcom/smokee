#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
/// <summary>匯入本輪卡通相簿與有授權音源，量測音量並檢查 NPC 顯示結構。</summary>
public static class UAudioAlbumSetup
{
    private const string Output="/Users/shary/Documents/ChatGPT/Unity/UI_Refinement_v4";
    private const string AudioFolder="Assets/_Project/Resources/UAudio";
    [MenuItem("Smokee/U 美術/11 套用故事音效與可愛相簿")]
    public static void Setup()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("請先停止 Play。");Directory.CreateDirectory(Output);
        try
        {
            AuditNpcs();
            foreach(string year in new[]{"1975","1976","2005"}){string source=Output+"/Album/album-"+year+".png",target=UArtSetup.ArtPath+"/album-"+year+".png";if(File.Exists(source)&&(!File.Exists(target)||!File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(target))))File.Copy(source,target,true);}
            Directory.CreateDirectory(AudioFolder+"/Sources");
            void Copy(string source,string file){string target=AudioFolder+"/Sources/"+file;if(File.Exists(source)&&(!File.Exists(target)||!File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(target))))File.Copy(source,target,true);}
            Copy("/tmp/u-v4/Audio/cough-compatible.ogg","cough-public-domain.ogg");Copy("/tmp/u-v4/Audio/phone-dialogue-original.mp3","phone-cc0.mp3");
            Copy("/tmp/u-v4/Audio/jingles/Audio/8-Bit jingles/jingles_NES03.ogg","victory-cc0.ogg");Copy("/tmp/u-v4/Audio/jingles/Audio/8-Bit jingles/jingles_NES00.ogg","failure-cc0.ogg");
            Copy("/tmp/u-v3/SFX/impact/Audio/impactGlass_heavy_000.ogg","glass-cc0.ogg");Copy("/tmp/u-v3/SFX/impact/Audio/impactMetal_heavy_000.ogg","metal-cc0.ogg");Copy("/tmp/u-v3/SFX/impact/Audio/impactPunch_heavy_000.ogg","knockdown-cc0.ogg");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            MakeClip("grandma-cough","cough-public-domain.ogg",3.1f,1,0,0);
            MakeClip("phone-drama","phone-cc0.mp3",18f,.8f,220,3500);
            MakeClip("victory","victory-cc0.ogg",8,1,0,0);MakeClip("failure","failure-cc0.ogg",8,1,0,0);
            MakeClip("boss-crash","glass-cc0.ogg",3,1,0,0);MakeClip("boss-recede","metal-cc0.ogg",3,.75f,0,0);MakeClip("boss-purify","victory-cc0.ogg",3,.65f,0,0);MakeClip("knockdown","knockdown-cc0.ogg",2,1,0,0);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);Balance();
            var credit=AudioFolder+"/CREDITS.txt";string old=File.Exists(credit)?File.ReadAllText(credit):"";const string mark="本輪追加音效";if(!old.Contains(mark))File.AppendAllText(credit,"\n\n"+mark+"\nKenney Music Jingles (CC0): jingles_NES00 / jingles_NES03\nhttps://kenney.nl/assets/music-jingles\nCough 2 — ezwa, public domain\nhttps://commons.wikimedia.org/wiki/File:Cough_2.ogg\nmandarin whispery walla — martian (CC0)\nhttps://freesound.org/people/martian/sounds/241131/\n音源有裁短、音量與手機頻帶處理。非實際電視劇或真人 AI 短劇節目。\n");
            UArtSetup.Setup();var bubble=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/C27/AmbientDialogueBubble.prefab");try{PrefabUtility.SaveAsPrefabAsset(bubble,"Assets/_Project/Resources/UArtAmbientBubble.prefab");}finally{PrefabUtility.UnloadPrefabContents(bubble);}AssetDatabase.SaveAssets();File.WriteAllText(Output+"/套用結果.txt",DateTime.Now+"\n本輪素材與音量補償已套用；尚未 Play 驗收。");
        }catch(Exception e){File.WriteAllText(Output+"/套用結果.txt",e.ToString());throw;}
    }
    private static float[] Read(string path,out int frequency,out int channels)
    {
        var importer=AssetImporter.GetAtPath(path)as AudioImporter;if(!importer)throw new InvalidOperationException("找不到音檔："+path);var previous=importer.defaultSampleSettings;var settings=previous;settings.loadType=AudioClipLoadType.DecompressOnLoad;importer.defaultSampleSettings=settings;importer.SaveAndReimport();
        try{var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);if(!clip)throw new InvalidOperationException("Unity 無法解碼音檔："+path);clip.LoadAudioData();frequency=clip.frequency;channels=clip.channels;var samples=new float[clip.samples*clip.channels];if(!clip.GetData(samples,0))throw new InvalidOperationException("無法讀取音訊："+path);return samples;}
        finally{importer.defaultSampleSettings=previous;importer.SaveAndReimport();}
    }
    private static void MakeClip(string name,string source,float seconds,float level,float lowCut,float highCut)
    {
        string path=AudioFolder+"/Sources/"+source;if(!File.Exists(path)){if(File.Exists(AudioFolder+"/"+name+".wav"))return;throw new FileNotFoundException(path);}
        var input=Read(path,out int rate,out int channels);int start=0;while(start<input.Length&&Mathf.Abs(input[start])<.006f)start++;start=Mathf.Max(0,start-rate*channels/30);start-=start%channels;int count=Mathf.Min(Mathf.RoundToInt(seconds*rate),Mathf.Max(0,(input.Length-start)/channels));var mono=new float[count];float low=0,high=0,prior=0;float lp=highCut>0?1-Mathf.Exp(-2*Mathf.PI*highCut/rate):1,hp=lowCut>0?Mathf.Exp(-2*Mathf.PI*lowCut/rate):0;
        for(int i=0;i<count;i++){float value=0;for(int c=0;c<channels;c++)value+=input[start+i*channels+c]/channels;if(lowCut>0){high=hp*(high+value-prior);prior=value;value=high;}low+=lp*(value-low);float fade=Mathf.Min(1,Mathf.Min(i/(rate*.03f),(count-1-i)/(rate*.12f)));mono[i]=low*level*Mathf.Max(0,fade);}
        if(name=="phone-drama"){float peak=mono.Max(v=>Mathf.Abs(v));float gain=Mathf.Min(8,.8f/Mathf.Max(.001f,peak));for(int i=0;i<mono.Length;i++)mono[i]*=gain;}
        Write(AudioFolder+"/"+name+".wav",mono,rate);
    }
    private static void Write(string path,float[] samples,int rate)
    {using(var w=new BinaryWriter(File.Open(path,FileMode.Create))){w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+samples.Length*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(samples.Length*2);foreach(float sample in samples)w.Write((short)(Mathf.Clamp(sample,-1,1)*32767));}}
    private static void Balance()
    {
        const string asset="Assets/_Project/Resources/UAudioMixProfile.asset";var mix=AssetDatabase.LoadAssetAtPath<UAudioMixProfile>(asset);if(!mix){mix=ScriptableObject.CreateInstance<UAudioMixProfile>();AssetDatabase.CreateAsset(mix,asset);}mix.Tracks.Clear();var report=new StringBuilder("配樂與音效使用半秒區塊平均能量及峰值補償，非 Play 聽感驗收。\n");
        foreach(string path in Directory.GetFiles(AudioFolder).Where(p=>p.EndsWith(".mp3")||p.EndsWith(".wav")||p.EndsWith(".ogg")))
        {
            var samples=Read(path,out int rate,out int channels);float peak=0;var energies=new List<double>();int block=rate*channels/2;for(int start=0;start<samples.Length;start+=block){double energy=0;int length=Mathf.Min(block,samples.Length-start);for(int i=start;i<start+length;i++){float value=samples[i];peak=Mathf.Max(peak,Mathf.Abs(value));energy+=value*value;}energies.Add(energy/Math.Max(1,length));}double gate=Math.Max(.000001,energies.Max()*.01),mean=energies.Where(e=>e>=gate).DefaultIfEmpty(.000001).Average();float rms=(float)Math.Sqrt(mean),gain=Mathf.Min(.12f/Mathf.Max(.001f,rms),.82f/Mathf.Max(.001f,peak),3);string name=Path.GetFileNameWithoutExtension(path);mix.Tracks.Add(new UAudioMixProfile.Entry{Name=name,Gain=gain,Rms=rms,Peak=peak});report.AppendLine(name+"：RMS "+rms.ToString("F3")+"，峰值 "+peak.ToString("F3")+"，補償 "+gain.ToString("F2"));
        }EditorUtility.SetDirty(mix);AssetDatabase.SaveAssetIfDirty(mix);File.WriteAllText(Output+"/音量平衡.txt",report.ToString());
    }
    private static void AuditNpcs()
    {
        var scene=EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/GameScene.unity");var text=new StringBuilder("NPC 模型唯讀檢查（正式場景，未儲存）\n");
        try{foreach(var root in scene.GetRootGameObjects())foreach(var npc in root.GetComponentsInChildren<SimpleStoryNPC>(true)){var skins=npc.GetComponentsInChildren<SkinnedMeshRenderer>(true);var mesh=npc.GetComponent<MeshRenderer>();text.AppendLine(npc.name+" / 故事 "+npc.storyIndex+" / 骨架模型 "+skins.Length+" / 根佔位顯示 "+(mesh&&mesh.enabled));foreach(var skin in skins)text.AppendLine("  "+skin.name+"：網格="+(skin.sharedMesh?skin.sharedMesh.name:"缺少")+"，骨架="+skin.bones.Length+"，啟用="+skin.enabled);}
            foreach(var root in scene.GetRootGameObjects())foreach(var result in root.GetComponentsInChildren<ResultUI>(true)){var so=new SerializedObject(result);text.AppendLine("正式場景結算 "+result.name+"：繼續按鈕="+(so.FindProperty("_creditsButton").objectReferenceValue!=null)+"，Credit連結="+(so.FindProperty("_creditUI").objectReferenceValue!=null));}
            foreach(var root in scene.GetRootGameObjects())foreach(var model in root.GetComponentsInChildren<AmbientNpcWanderAndIdle>(true)){var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);text.AppendLine("環境NPC "+model.name+" / 骨架模型 "+skins.Length);}
        }finally{EditorSceneManager.ClosePreviewScene(scene);}File.WriteAllText(Output+"/NPC模型檢查.txt",text.ToString());
    }
}
#endif
