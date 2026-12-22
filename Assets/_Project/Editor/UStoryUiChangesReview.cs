#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>故事二與三的本輪文字及美術修改；只在正式場景 Play 驗收，不儲存場景。</summary>
[InitializeOnLoad]
public static class UStoryUiChangesReview
{
    private const string Output="/Users/shary/Documents/ChatGPT/Unity/Story_UI_Changes_R12";
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static readonly Stack<IEnumerator> Steps=new Stack<IEnumerator>();
    private static readonly StringBuilder Report=new StringBuilder();
    private static Mouse _mouse,_oldMouse;
    private static int _checks,_failures;
    static UStoryUiChangesReview(){EditorApplication.playModeStateChanged+=Changed;}

    [MenuItem("Smokee/U 美術/35 套用阿柔小薇對話資料")]
    public static void ApplyNames()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("請先停止 Play。");
        var paths=AssetDatabase.FindAssets("t:DialogueData",new[]{"Assets/_Project"}).Select(AssetDatabase.GUIDToAssetPath)
            .Concat(AssetDatabase.FindAssets("t:MiniGameSettings",new[]{"Assets/_Project"}).Select(AssetDatabase.GUIDToAssetPath))
            .Concat(AssetDatabase.FindAssets("t:StoryEventData",new[]{"Assets/_Project"}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>p.Contains("Story2"))).Distinct();
        int count=0;
        foreach(string path in paths)
        {
            var asset=AssetDatabase.LoadMainAssetAtPath(path);var so=new SerializedObject(asset);so.Update();var property=so.GetIterator();bool changed=false;
            while(property.Next(true))
            {
                if(property.propertyType!=SerializedPropertyType.String||property.propertyPath.StartsWith("m_"))continue;
                string replacement=UStoryNames.FriendNames(property.stringValue);
                if(replacement==property.stringValue)continue;
                if(!changed){string backup=Output+"/Originals/"+path;Directory.CreateDirectory(Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(path,backup);}
                property.stringValue=replacement;changed=true;
            }
            if(changed){so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(asset);AssetDatabase.SaveAssetIfDirty(asset);count++;Debug.Log("STORY_UI_NAMES "+path);}
        }
        Debug.Log("STORY_UI_NAMES_UPDATED "+count);
    }
    [MenuItem("Smokee/U 美術/36 驗收本輪故事介面修改")]
    public static void Start()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.GetActiveScene().isDirty){Debug.LogWarning("請先停止 Play；未儲存場景時不切換。");return;}
        SessionState.SetString("UStoryUiChangesReview.Previous",EditorSceneManager.GetActiveScene().path);SessionState.SetBool("UStoryUiChangesReview.Pending",true);
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/GameScene.unity");EditorApplication.isPlaying=true;
    }
    private static void Changed(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("UStoryUiChangesReview.Pending",false))
        {SessionState.SetBool("UStoryUiChangesReview.Pending",false);EditorApplication.delayCall+=Begin;}
        if(state==PlayModeStateChange.ExitingPlayMode)Cleanup();
        if(state==PlayModeStateChange.EnteredEditMode)
        {string previous=SessionState.GetString("UStoryUiChangesReview.Previous","");SessionState.EraseString("UStoryUiChangesReview.Previous");if(!string.IsNullOrEmpty(previous))EditorApplication.delayCall+=()=>EditorSceneManager.OpenScene(previous);}
    }
    private static void Begin()
    {
        Directory.CreateDirectory(Output+"/Screenshots");Report.Clear();_checks=_failures=0;
        _oldMouse=Mouse.current;_mouse=InputSystem.AddDevice<Mouse>("StoryUiReviewMouse");
        var probe=new GameObject("StoryUiReviewProbe",typeof(UUiRuntimeProbe));UnityEngine.Object.DontDestroyOnLoad(probe);
        Steps.Clear();Steps.Push(Run());UUiRuntimeProbe.GameFrame+=Tick;
    }
    private static void Tick()
    {
        try{while(Steps.Count>0){var step=Steps.Peek();if(!step.MoveNext()){Steps.Pop();continue;}if(step.Current is IEnumerator nested){Steps.Push(nested);continue;}return;}Finish();}
        catch(Exception e){_failures++;Report.AppendLine("ERROR "+e);Finish();}
    }
    private static IEnumerator Seconds(float seconds){float end=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<end)yield return null;}
    private static IEnumerator Frames(int count){for(int i=0;i<count;i++)yield return null;}
    private static object Get(object obj,string name){for(Type t=obj.GetType();t!=null;t=t.BaseType){var f=t.GetField(name,Flags|BindingFlags.DeclaredOnly);if(f!=null)return f.GetValue(obj);}throw new MissingFieldException(name);}
    private static void Check(bool ok,string label){_checks++;Report.AppendLine((ok?"OK ":"FAIL ")+label);if(!ok)_failures++;}
    private static IEnumerator Click()
    {
        InputSystem.QueueStateEvent(_mouse,new MouseState().WithButton(MouseButton.Left));yield return Frames(2);
        InputSystem.QueueStateEvent(_mouse,new MouseState());yield return Frames(2);
    }
    private static IEnumerator Run()
    {
        yield return Frames(8);PhaseManager.Instance.DevJumpToTreasureChest();yield return Seconds(2);
        var hud=UnityEngine.Object.FindFirstObjectByType<HUD>();Check(((TMP_Text)Get(hud,"_taskText")).text=="到吸煙室「裡」看看吧","寶箱階段顯示新的室內提示");
        Check(UStoryNames.Display("朋友 A")=="阿柔"&&UStoryNames.Display("朋友 B")=="小薇","舊角色稱呼顯示新名字");
        Check(UArtPortraitCatalog.Resolve("阿柔")==UArtPortraitCatalog.Resolve("朋友 A")&&UArtPortraitCatalog.Resolve("阿柔"),"阿柔沿用朋友A頭像");
        Check(UArtPortraitCatalog.Resolve("小薇")==UArtPortraitCatalog.Resolve("朋友 B")&&UArtPortraitCatalog.Resolve("小薇"),"小薇沿用朋友B頭像");
        var voice=typeof(UDialogueBabble).GetMethod("CanonicalSpeaker",BindingFlags.Static|BindingFlags.NonPublic);
        Check((string)voice.Invoke(null,new object[]{"阿柔"})=="朋友 A"&&(string)voice.Invoke(null,new object[]{"小薇"})=="朋友 B","新名字沿用角色原本的聲音分配");
        var data=AssetDatabase.FindAssets("t:DialogueData",new[]{"Assets/_Project"}).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<DialogueData>).Where(x=>x).ToArray();
        Check(data.SelectMany(x=>x.Lines).Any(l=>l.Speaker=="阿柔")&&data.SelectMany(x=>x.Lines).Any(l=>l.Speaker=="小薇"),"正式對話資料已更新阿柔與小薇");
        foreach(string speaker in new[]{"阿柔","小薇"})
        {
            var line=data.SelectMany(d=>d.Lines).First(l=>l.Speaker==speaker);DialogueUI.Instance.Show(new[]{line},null);yield return Frames(3);
            Check(((TMP_Text)Get(DialogueUI.Instance,"_speakerText")).text==speaker,"正式對話框顯示 "+speaker);
            ScreenCapture.CaptureScreenshot(Output+"/Screenshots/"+speaker+".png");yield return Frames(2);yield return Click();
        }
        var host=MiniGameHost.Instance;host.Play(MiniGameType.WordRebuild,null);yield return Frames(4);
        var word=UnityEngine.Object.FindFirstObjectByType<WordRebuildMiniGame>();
        Check(!word.transform.Find("WordRebuildMiniGame/Round0/UArtWordPaperCard")&&!word.GetComponentsInChildren<Image>(true).Any(i=>i.name=="UArtWordPaperCard"||i.name=="UArtWordBackground"),"重組句子移除整片紙張與暗色背景");
        ScreenCapture.CaptureScreenshot(Output+"/Screenshots/重組句子開始.png");yield return Frames(2);
        word.BreakWords();yield return Seconds(.9f);
        Check(word.IsBroken&&word.GetComponentsInChildren<CDragToken>().Length>0,"擊碎後仍建立可操作詞卡");
        Check(word.GetComponentsInChildren<TMP_Text>().Where(t=>t.name=="Title"||t.name=="Challenge"||t.name=="AnswerInstruction").All(t=>t.color.r>.9f&&t.color.g>.9f),"無底板的說明文字使用亮色與陰影");
        ScreenCapture.CaptureScreenshot(Output+"/Screenshots/重組句子詞卡.png");yield return Frames(2);
        host.enabled=false;yield return Frames(2);host.enabled=true;
        host.Play(MiniGameType.AlbumFlip,null);yield return Frames(3);var album=UnityEngine.Object.FindFirstObjectByType<AlbumFlipMiniGame>();
        var original2005=album.Settings.Photos.First(p=>p.Year=="2005").Art;
        yield return Seconds(1.3f);
        Check(((Image)Get(album,"_rightPhoto")).sprite==original2005&&((Image)Get(album,"_rightPhoto")).enabled,"2005照片保留在前面的回憶頁");
        float deadline=Time.realtimeSinceStartup+12;while(!DialogueUI.Instance.IsShowing&&Time.realtimeSinceStartup<deadline)yield return null;
        Check(!((Image)Get(album,"_leftPhoto")).enabled&&!((Image)Get(album,"_leftPhoto")).sprite,"最後停留頁不再重複2005照片");
        Check(album.Settings.Photos.First(p=>p.Year=="2005").Art==original2005,"未刪除擺放遊戲需要的2005照片資料");
        ScreenCapture.CaptureScreenshot(Output+"/Screenshots/相簿最後一頁.png");yield return Frames(2);
        for(int i=0;DialogueUI.Instance.IsShowing&&i<20;i++)yield return Click();yield return Frames(3);
        Check(!host.IsPlaying,"相簿對話翻完後正常結束");
        var result=UnityEngine.Object.FindFirstObjectByType<ResultUI>();result.ShowResult(new ScoreResult{IsWin=false,CanRetryFromPhase3=true,Grade="D",Title="被菸霧吞沒"});yield return Seconds(.6f);
        var retry=(Button)Get(result,"_retryButton");Check(retry.gameObject.activeInHierarchy&&retry.GetComponentInChildren<TMP_Text>().text=="重新挑戰boss","Boss失敗重試按鈕新文案");
        ScreenCapture.CaptureScreenshot(Output+"/Screenshots/重新挑戰boss.png");yield return Frames(2);
    }
    private static void Finish(){Report.AppendLine($"檢查 {_checks}，失敗 {_failures}");File.WriteAllText(Output+"/驗收結果.txt",Report.ToString());Debug.Log($"STORY_UI_CHANGES_REVIEW checks={_checks} failures={_failures}");Cleanup();EditorApplication.isPlaying=false;}
    private static void Cleanup(){UUiRuntimeProbe.GameFrame-=Tick;Steps.Clear();if(_mouse!=null&&_mouse.added)InputSystem.RemoveDevice(_mouse);if(_oldMouse!=null&&_oldMouse.added)_oldMouse.MakeCurrent();_mouse=null;}
}
#endif
