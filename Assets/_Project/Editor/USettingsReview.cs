#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
/// <summary>設定、音效與背景的編輯模式預覽；不進入 Play。</summary>
public static class USettingsReview
{
    private const string Output="/Users/shary/Documents/ChatGPT/Unity/Settings_Refinement";
    private static readonly StringBuilder Report=new StringBuilder();
    private static Camera _camera;private static Scene _scene;
    private static void Check(bool value,string text){Report.AppendLine((value?"OK ":"需檢查 ")+text);if(!value)Debug.LogError("SETTINGS_REVIEW: "+text);}
    private static object Get(object value,string name){for(Type type=value.GetType();type!=null;type=type.BaseType){var field=type.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly);if(field!=null)return field.GetValue(value);}throw new InvalidOperationException(name);}
    private static void Call(object value,string name,params object[] args){for(Type type=value.GetType();type!=null;type=type.BaseType){var method=type.GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly);if(method!=null){method.Invoke(value,args);return;}}throw new InvalidOperationException(name);}
    private static GameObject Load(string path,Transform parent=null){var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/"+path+".prefab");var root=PrefabUtility.InstantiatePrefab(prefab,_scene)as GameObject;if(parent)root.transform.SetParent(parent,false);return root;}
    private static void World(Canvas c){c.renderMode=RenderMode.WorldSpace;c.worldCamera=_camera;var r=c.transform as RectTransform;r.localScale=Vector3.one;r.position=Vector3.zero;r.rotation=Quaternion.identity;r.sizeDelta=new Vector2(1920,1080);}
    private static void Capture(string name,Action<GameObject> build,bool world=false)
    {
        _scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("UIV3Preview");SceneManager.MoveGameObjectToScene(root,_scene);RenderTexture rt=null;Texture2D image=null,background=null;
        try
        {
            var camGo=new GameObject("UIV3Camera",typeof(Camera));SceneManager.MoveGameObjectToScene(camGo,_scene);_camera=camGo.GetComponent<Camera>();_camera.scene=_scene;_camera.transform.position=new Vector3(0,0,-10);_camera.orthographic=true;_camera.orthographicSize=540;_camera.nearClipPlane=.1f;_camera.farClipPlane=100;_camera.clearFlags=CameraClearFlags.SolidColor;_camera.backgroundColor=UArtTheme.Paper;
            if(world){string file="/Users/shary/Documents/ChatGPT/Unity/U_All_Art_v1/VerifiedViews/原始遊戲畫面.png";background=new Texture2D(2,2);background.LoadImage(File.ReadAllBytes(file));var canvas=CUIBuilder.Canvas(root.transform,"WorldSnapshot",-1000);World(canvas.GetComponent<Canvas>());var raw=CUIBuilder.Rect(canvas,"World",new Vector2(1920,1080),Vector2.zero).gameObject.AddComponent<RawImage>();raw.texture=background;raw.raycastTarget=false;}
            build(root);foreach(var canvas in root.GetComponentsInChildren<Canvas>(true))World(canvas);UArtTheme.Apply(root);Canvas.ForceUpdateCanvases();
            foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))if(text.enabled&&text.gameObject.activeInHierarchy&&!text.name.StartsWith("UArtTextShadow")){text.ForceMeshUpdate(true,true);Check(!text.isTextOverflowing,name+" / "+text.name+" 無超框");}
            foreach(var shadow in root.GetComponentsInChildren<UArtPlainText>(true))shadow.Refresh();
            rt=new RenderTexture(1920,1080,24);_camera.targetTexture=rt;Canvas.ForceUpdateCanvases();_camera.Render();var old=RenderTexture.active;RenderTexture.active=rt;image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();RenderTexture.active=old;File.WriteAllBytes(Output+"/Previews/"+name+".png",image.EncodeToPNG());
        }
        finally{if(_camera)_camera.targetTexture=null;if(rt){rt.Release();UnityEngine.Object.DestroyImmediate(rt);}if(image)UnityEngine.Object.DestroyImmediate(image);if(background)UnityEngine.Object.DestroyImmediate(background);EditorSceneManager.ClosePreviewScene(_scene);}
    }

    [MenuItem("Smokee/U 美術/13 套用設定與模糊介面並預覽")]
    public static void Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("請先停止 Play。");
        Directory.CreateDirectory(Output+"/Previews");Report.Clear();Report.AppendLine("編輯模式檢查；未進入 Play，也未實際聽音或操作遊戲。主選單子頁使用封面同一張街景；暫停預覽以原始遊戲畫面模擬攝影機輸入。");
        int errors=0;void Record(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;Report.AppendLine("ERROR "+message);}}Application.logMessageReceived+=Record;
        try
        {
            Report.AppendLine("【助教名單】");
            foreach(string id in AssetDatabase.FindAssets("t:CreditData",new[]{"Assets/_Project"})){var data=AssetDatabase.LoadAssetAtPath<CreditData>(AssetDatabase.GUIDToAssetPath(id));data.TeachingAssistant="黃永恩";EditorUtility.SetDirty(data);AssetDatabase.SaveAssetIfDirty(data);Check(data.GetPage(0).Contains("黃永恩")&&data.GetPage(0).Contains("吳岱芸"),"老師吳岱芸與助教黃永恩皆保留且分開標示");}
            Report.AppendLine("【設定頁與側邊捲動】");
            for(int page=0;page<2;page++){int index=page;Capture(index==0?"設定頁上半部":"設定頁下半部",root=>{var obj=Load("C152917/SettingsAndInformation_C152917",root.transform);var ui=obj.GetComponentInChildren<SettingsUI>(true);ui.Show();var scroll=(ScrollRect)Get(ui,"_scroll");Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=index==0?1:0;scroll.verticalScrollbar.value=scroll.verticalNormalizedPosition;Check(scroll.verticalScrollbar&&scroll.content.rect.height>scroll.viewport.rect.height,"設定頁有側邊可拖曳捲動條且內容可捲動");Check(Get(ui,"_music") is Slider&&Get(ui,"_effects") is Slider,"背景音樂與音效各自有滑桿");});}
            Report.AppendLine("【主選單子頁共用模糊街景】");
            var infoId=AssetDatabase.FindAssets("t:HealthInfoData",new[]{"Assets/_Project"}).FirstOrDefault();var info=string.IsNullOrEmpty(infoId)?null:AssetDatabase.LoadAssetAtPath<HealthInfoData>(AssetDatabase.GUIDToAssetPath(infoId));
            for(int page=0;page<(info?info.Pages.Length:1);page++){int index=page;Capture("相關資訊模糊背景_"+(index+1),root=>{var obj=Load("C152917/SettingsAndInformation_C152917",root.transform);var ui=obj.GetComponentInChildren<HealthInfoUI>(true);ui.Show();ui.ShowPage(index);});}
            Capture("製作團隊含助教",root=>{var obj=Load("C141628/CreditUI_C28",root.transform);var credit=obj.GetComponent<CreditUI>();credit.Show();Check(((TMP_Text)Get(credit,"_body")).text.Contains("黃永恩"),"正式 Credit 顯示助教姓名");});
            Capture("製作團隊老師與助教",root=>{var obj=Load("C141628/CreditUI_C28",root.transform);var credit=obj.GetComponent<CreditUI>();credit.Show();Canvas.ForceUpdateCanvases();((ScrollRect)Get(credit,"_scroll")).verticalNormalizedPosition=0;});
            Report.AppendLine("【暫停模糊背景】");
            Capture("暫停模糊背景",root=>{var obj=Load("C152917/SettingsAndInformation_C152917",root.transform);var ui=obj.GetComponentInChildren<PauseMenuUI>(true);ui.EnsureView();var view=(GameObject)Get(ui,"_root");view.SetActive(true);var tex=new Texture2D(2,2);try{tex.LoadImage(File.ReadAllBytes("/Users/shary/Documents/ChatGPT/Unity/U_All_Art_v1/VerifiedViews/原始遊戲畫面.png"));UWorldBlurBackdrop.Ensure(view).SetPreview(tex);}finally{UnityEngine.Object.DestroyImmediate(tex);}Check(view.GetComponent<UWorldBlurBackdrop>(),"暫停視圖已接同一套世界模糊效果");});
            Report.AppendLine("【血條縮小、上方中央】");
            Capture("縮小中央血條",root=>{var obj=Load("HUD",root.transform);var hud=obj.GetComponent<HUD>();hud.ApplyLightLayout();Call(hud,"ShowHealth",75f,100f);var track=obj.GetComponentsInChildren<Image>(true).First(x=>x.name=="UArtHUDHealthTrack");Check(track.rectTransform.sizeDelta.x<=420,"玩家血條縮為 420 並保留中央位置");var bossRoot=Load("BossHealthBar",root.transform);var boss=bossRoot.GetComponent<BossHealthBar>();boss.ApplyLightLayout();((GameObject)Get(boss,"_panel")).SetActive(true);Call(boss,"SetHealth",650f,1000f);var bossTrack=bossRoot.GetComponentsInChildren<Image>(true).First(x=>x.name=="UArtBossHealthTrack");Check(bossTrack.rectTransform.sizeDelta.x<=420,"Boss 血條同樣縮為 420");},true);
            Report.AppendLine("【人物頭像】");foreach(string role in new[]{"媽媽","老奶奶","小朋友"})Check(UArtTheme.Art("Portraits/passerby-"+role),"警示頁有實際人物圖："+role);
            Report.AppendLine("【音效設定連動】");CheckSoundGains();
        }
        catch(Exception e){errors++;Report.AppendLine(e.ToString());Debug.LogException(e);}
        finally{Application.logMessageReceived-=Record;File.WriteAllText(Output+"/檢查結果.txt",Report+"\n本輪錯誤數："+errors);}
        Debug.Log("SETTINGS_REVIEW: "+errors+" errors; "+Output);
    }
    private static void Set(object target,string field,object value)=>target.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
    private static void CheckSoundGains()
    {
        string[] keys={"Settings.MusicVolume","Settings.SoundEffectsVolume"};bool[] exists=keys.Select(PlayerPrefs.HasKey).ToArray();float[] values=keys.Select(x=>PlayerPrefs.GetFloat(x,1)).ToArray();float master=GameSettings.MasterVolume;
        var scene=EditorSceneManager.NewPreviewScene();var go=new GameObject("AudioSettingCheck");SceneManager.MoveGameObjectToScene(go,scene);go.SetActive(false);var audio=go.AddComponent<StoryAudioPlayer>();
        try
        {
            Call(audio,"Awake");Set(audio,"_phoneMixVolume",.3f);float phone=(float)Get(audio,"_phoneLevel");
            GameSettings.MusicVolume=.35f;GameSettings.SoundEffectsVolume=.5f;Call(audio,"ApplySoundVolume");
            Check(Mathf.Approximately(((AudioSource)Get(audio,"_aiDramaSource")).volume,.15f),"音效設半音量時手機輸出為原基準的一半");
            Check(Mathf.Approximately(GameSettings.MusicVolume,.35f)&&Mathf.Approximately(GameSettings.MasterVolume,master),"調整音效不會改動 BGM 或主音量");
            GameSettings.SoundEffectsVolume=0;Call(audio,"ApplySoundVolume");Check(((AudioSource)Get(audio,"_oneShotSource")).volume==0&&((AudioSource)Get(audio,"_humSource")).volume==0,"音效靜音涵蓋一次性聲音與哼唱");
            GameSettings.SoundEffectsVolume=1;Call(audio,"ApplySoundVolume");Check(Mathf.Approximately(((AudioSource)Get(audio,"_aiDramaSource")).volume,.3f)&&(float)Get(audio,"_phoneLevel")==phone,"恢復音效不重複衰減，也不改手機遊戲的音量狀態");
        }
        finally{for(int i=0;i<keys.Length;i++){if(exists[i])PlayerPrefs.SetFloat(keys[i],values[i]);else PlayerPrefs.DeleteKey(keys[i]);}PlayerPrefs.Save();EditorSceneManager.ClosePreviewScene(scene);}
    }
}
#endif
