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
/// <summary>本輪 UI 改版的實際視圖、版面與塗色演算法檢查；不進入 Play。</summary>
public static class UAudioAlbumAudit
{
    private const string Output="/Users/shary/Documents/ChatGPT/Unity/UI_Refinement_v4";
    private static readonly StringBuilder Report=new StringBuilder();
    private static Camera _camera;private static Scene _scene;
    private static void Check(bool value,string label){Report.AppendLine((value?"OK ":"需檢查 ")+label);if(!value)Debug.LogError("UI_V4: "+label);}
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
            foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))if(text.enabled&&text.gameObject.activeInHierarchy&&!text.name.StartsWith("UArtTextShadow")){text.ForceMeshUpdate(true,true);if(!text.GetComponentInParent<ScrollRect>(true))Check(!text.isTextOverflowing,name+" / "+text.name+" 無超框");}
            rt=new RenderTexture(1920,1080,24);_camera.targetTexture=rt;Canvas.ForceUpdateCanvases();_camera.Render();var old=RenderTexture.active;RenderTexture.active=rt;image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();RenderTexture.active=old;File.WriteAllBytes(Output+"/Previews/"+name+".png",image.EncodeToPNG());
        }
        finally{if(_camera)_camera.targetTexture=null;if(rt){rt.Release();UnityEngine.Object.DestroyImmediate(rt);}if(image)UnityEngine.Object.DestroyImmediate(image);if(background)UnityEngine.Object.DestroyImmediate(background);EditorSceneManager.ClosePreviewScene(_scene);}
    }
    [MenuItem("Smokee/U 美術/12 故事音效相簿檢查與預覽")]
    public static void Run()
    {
        Directory.CreateDirectory(Output+"/Previews");Report.Clear();Report.AppendLine("編輯模式檢查，尚未進入 Play；世界底圖為正式場景靜態預覽。");
        typeof(EditorWindow).Assembly.GetType("UnityEditor.LogEntries")?.GetMethod("Clear",BindingFlags.Public|BindingFlags.Static)?.Invoke(null,null);
        int errors=0;void Record(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;Report.AppendLine("ERROR "+message);}}
        Application.logMessageReceived+=Record;
        try
        {
            CheckWordQte();
            Check(Resources.Load<GameObject>("UArtAmbientBubble"),"正式環境對話備援已接半透明氣泡範本");
            var mix=Resources.Load<UAudioMixProfile>("UAudioMixProfile");Check(mix&&mix.Tracks.Count>=7,"音量補償資料存在");
            foreach(string name in new[]{"grandma-cough","phone-drama","victory","failure","boss-crash","boss-recede","boss-purify","knockdown"}){var clip=Resources.Load<AudioClip>("UAudio/"+name);Check(clip&&clip.length>.03f,"劇情音效存在："+name);}
            Capture("可愛相簿配對",root=>{var obj=Load("C1826/PhotoAlbum",root.transform);var game=obj.GetComponentInChildren<PhotoAlbumMiniGame>(true);game.Begin(()=>{});});
            Capture("00實景主選單",root=>{var source=EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/MainMenu.unity");try{foreach(var original in source.GetRootGameObjects()){var clone=UnityEngine.Object.Instantiate(original);SceneManager.MoveGameObjectToScene(clone,_scene);clone.transform.SetParent(root.transform,false);foreach(var camera in clone.GetComponentsInChildren<Camera>(true))camera.enabled=false;}}finally{EditorSceneManager.ClosePreviewScene(source);}});
            Capture("00暫停保留遊戲畫面",root=>{var obj=Load("C152917/SettingsAndInformation_C152917",root.transform);var pause=obj.GetComponentInChildren<PauseMenuUI>(true);pause.EnsureView();((GameObject)Get(pause,"_root")).SetActive(true);pause.ApplyCompactLayout();var panel=((GameObject)Get(pause,"_root")).transform.Find("PausePanel").GetComponent<RectTransform>();Check(panel.sizeDelta.x<800&&panel.sizeDelta.y<800,"暫停面板小於全螢幕");},true);
            foreach(string track in new[]{"Carefree","Local Forecast","Life of Riley","Comfortable Mystery","Last Kiss Goodnight","Volatile Reaction","Long Road Ahead"}){var clip=Resources.Load<AudioClip>("UAudio/"+track);Check(clip&&clip.length>60,"配樂可載入："+track);}
            Check(Resources.Load<AudioClip>("UAudio/ui-click-cc0"),"按鈕音效存在");
            Check(Resources.Load<UWorldMapData>("UWorldMapData"),"道路底圖資料存在");
            Check(Resources.Load<AudioClip>("UAudio/punch-0")&&Resources.Load<AudioClip>("UAudio/punch-1"),"小煙怪命中音效兩種變化存在");
            Capture("Boss背包與重點提示",root=>{var obj=Load("C1826/Interfaces",root.transform);var ui=obj.GetComponentInChildren<HotbarUI>(true);Call(ui,"Awake");Call(ui,"Show");((RectTransform)Get(ui,"_bar")).anchoredPosition=new Vector2(0,-430);var icons=(Image[])Get(ui,"_icons");var crosses=(TMP_Text[])Get(ui,"_cross");for(int i=0;i<icons.Length;i++){icons[i].sprite=UArtTheme.Art(new[]{"patch","gum","spray"}[i]);icons[i].color=Color.white;crosses[i].gameObject.SetActive(false);}var counts=(TMP_Text[])Get(ui,"_counts");for(int i=0;i<counts.Length;i++)counts[i].text=i==2?"∞":"3";var labels=(TMP_Text[])Get(ui,"_badges");for(int i=0;i<labels.Length;i++)labels[i].text="["+(i+1)+"]";var guide=(TMP_Text)Get(ui,"_bossGuideText");guide.richText=true;guide.text=UImportantCopy.Mark("生命值偏低！按 [1] 使用貼片回復生命值！");},true);
            Capture("QTE大型字母",root=>{var obj=Load("QteBarUI",root.transform);var ui=obj.GetComponentInChildren<QteBarUI>(true);ui.ApplyKeyStyle();((GameObject)Get(ui,"_panel")).SetActive(true);((TMP_Text)Get(ui,"_title")).text="依序拼出 HEALTH 熄菸";((TMP_Text)Get(ui,"_timeText")).text="剩餘 12.0 秒";((TMP_Text)Get(ui,"_pressText")).gameObject.SetActive(false);var tiles=(Image[])Get(ui,"_comboTiles");var labels=(TMP_Text[])Get(ui,"_comboLabels");for(int i=0;i<tiles.Length;i++){tiles[i].gameObject.SetActive(true);labels[i].text="HEALTH"[i].ToString();}Check(!((GameObject)Get(ui,"_panel")).GetComponent<Image>().enabled,"QTE 無大面板");},true);
            Capture("相簿書頁",root=>{var obj=Load("C1826/AlbumFlip",root.transform);var game=obj.GetComponentInChildren<AlbumFlipMiniGame>(true);game.Begin(()=>{});},true);
            Capture("相簿最後一頁",root=>{var obj=Load("C1826/AlbumFlip",root.transform);var game=obj.GetComponentInChildren<AlbumFlipMiniGame>(true);game.Begin(()=>{});Call(game,"SetPage",2,(Image)Get(game,"_leftPhoto"),(TMP_Text)Get(game,"_leftCaption"));Call(game,"SetPage",3,(Image)Get(game,"_rightPhoto"),(TMP_Text)Get(game,"_rightCaption"));Check(!((Image)Get(game,"_rightPhoto")).enabled,"2026 等你一起拍的頁面保留空白");Check(game.Settings.Photos[2].Caption.Contains("剛出生"),"2005 抱剛出生孫子的原文未變");},true);
            Capture("最後結束頁",root=>{var obj=Load("C141628/EndScreens_C14C28",root.transform);var ui=obj.GetComponentInChildren<ResultUI>(true);ui.ShowResult(new ScoreResult{IsWin=true,Grade="A",Title="無菸守護者",RemainingHp=80,TotalScore=90,ClearTimeSeconds=480});ui.ShowFinale();});
            var story=AssetDatabase.LoadAssetAtPath<StoryEventData>("Assets/_Project/ScriptableObjects/Story2_GirlAndFriends.asset");if(story)Check(story.Steps[10].InlineDialogue.Count<=3&&story.Steps[11].InlineDialogue.Count<=4&&story.Steps[12].InlineDialogue.Count<=3,"故事二後半段已縮短且保留原步驟");
            Check(Resources.Load<Texture2D>("UArt/treasure-map"),"實際位置的家傳藏寶圖存在");
            Capture("01頂部血條與右側水瓶",root=>
            {
                var hudRoot=Load("HUD",root.transform);var hud=hudRoot.GetComponentInChildren<HUD>(true);hud.ApplyLightLayout();Call(hud,"ShowHealth",72f,100f);Call(hud,"ShowProgress",60f);Call(hud,"ShowTask","消滅所有的煙怪吧！");((TMP_Text)Get(hud,"_timeText")).text="08:36";
                Check(Mathf.Abs(((TMP_Text)Get(hud,"_timeText")).color.a-.65f)<.01f,"右上時間為半透明數字");
                var mapRoot=Load("MiniMap",root.transform);var map=mapRoot.GetComponentInChildren<MiniMap>(true);map.ApplyRoundStyle();var plot=(RectTransform)Get(map,"_plot");Check(plot.GetComponent<Mask>()!=null,"圓形地圖使用遮罩");
                ((RectTransform)Get(map,"_playerMarker")).gameObject.SetActive(true);var monster=CUIBuilder.Image(plot,"UArtMonsterPreview",new Vector2(42,42),new Vector2(45,55),Color.white);monster.sprite=UArtTheme.Art("monster");
            },true);
            foreach(bool longLine in new[]{false,true})Capture(longLine?"03較長對話":"02縮小半透明對話",root=>
            {
                var obj=Load("DialogueUI",root.transform);var dialogue=obj.GetComponentInChildren<DialogueUI>(true);var panel=(GameObject)Get(dialogue,"_dialoguePanel");panel.SetActive(true);var speaker=(TMP_Text)Get(dialogue,"_speakerText");speaker.text="小男孩";speaker.gameObject.SetActive(true);var text=(TMP_Text)Get(dialogue,"_dialogueText");text.text=longLine?"大哥哥／大姊姊，你可以陪我一起過去找爸爸嗎？我原本畫了一張畫想安慰他，可是那裡煙霧好濃，我一靠近就一直咳嗽，連呼吸都好難受。":"大哥哥，你可以陪我一起找爸爸嗎？";var portrait=(Image)Get(dialogue,"_portraitImage");portrait.sprite=UArtTheme.Art("Portraits/boy");portrait.color=Color.white;portrait.gameObject.SetActive(true);dialogue.ApplyPaperLayout();
                Check(panel.GetComponent<Image>().color.a<.85f,"對話底板半透明");var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(panel.transform,panel.transform.Find("ClickHint"));Check(bounds.min.y>=-2&&bounds.max.y<=panel.GetComponent<RectTransform>().rect.height+2,"下一句提示保留安全邊界");
            },true);
            Capture("08放寬氣泡內距",root=>{var obj=Load("C27/AmbientDialogueBubble",root.transform);var bubble=obj.GetComponentInChildren<AmbientDialogueBubble>(true);var canvas=(Canvas)Get(bubble,"_canvas");canvas.enabled=true;var group=(CanvasGroup)Get(bubble,"_group");group.gameObject.SetActive(true);group.alpha=1;var panel=(RectTransform)Get(bubble,"_panel");panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,.5f);panel.anchoredPosition=new Vector2(360,90);var text=(TMP_Text)Get(bubble,"_text");text.text="今天空氣好多了，出門走一走，心情也會跟著變好。";bubble.ApplyRoomyLayout();Canvas.ForceUpdateCanvases();Check(text.GetPreferredValues(text.text,panel.sizeDelta.x-88,Mathf.Infinity).y<=panel.sizeDelta.y-56+1,"氣泡四周有足夠留白");},true);
            Capture("09縮小選項視窗",root=>{var obj=new GameObject("ChoicePreview");obj.transform.SetParent(root.transform,false);var choice=obj.AddComponent<ChoiceUI>();Call(choice,"Awake");((TMP_Text)Get(choice,"_prompt")).text="你願意陪他一起去找爸爸嗎？";var buttons=(Button[])Get(choice,"_buttons");for(int i=0;i<buttons.Length;i++){buttons[i].gameObject.SetActive(i<2);if(i<2)buttons[i].GetComponentInChildren<TMP_Text>().text=i==0?"好，我陪你過去。":"我現在還沒辦法幫忙。";}((RectTransform)Get(choice,"_panel")).gameObject.SetActive(true);choice.ApplyCompactLayout();Check(((RectTransform)Get(choice,"_panel")).sizeDelta.y<400,"兩個選項只用需要的視窗高度");},true);
            for(int page=0;page<3;page++){int index=page;Capture("Credit_"+(page+1),root=>{var obj=Load("C141628/CreditUI_C28",root.transform);var credit=obj.GetComponentInChildren<CreditUI>(true);credit.Show();credit.ShowPage(index);var body=(TMP_Text)Get(credit,"_body");var scroll=(ScrollRect)Get(credit,"_scroll");body.ForceMeshUpdate(true,true);Check(scroll.viewport.GetComponent<RectMask2D>(),"Credit 第 "+(index+1)+" 頁有文字裁切與捲動區");Check(body.preferredHeight<=body.rectTransform.rect.height+2,"Credit 第 "+(index+1)+" 頁內容高度足夠");});}
            Capture("04相關資訊下移與標題色",root=>{var obj=Load("C152917/HealthInfoUI_C17",root.transform);var info=obj.GetComponentInChildren<HealthInfoUI>(true);info.Show();Check(((TMP_Text)Get(info,"_title")).rectTransform.anchoredPosition.y==350,"相關資訊標題已下移");});
            Capture("05自由選色",root=>{var obj=Load("C1826/Coloring",root.transform);var game=obj.GetComponentInChildren<ColoringMiniGame>(true);game.Begin(()=>{});Check(game.Settings.Palette.Length==6,"六種可選顏色");});
            Capture("07塗色演算法驗證",root=>{var obj=Load("C1826/Coloring",root.transform);var game=obj.GetComponentInChildren<ColoringMiniGame>(true);game.Begin(()=>{});CheckPaint(game);});
            for(int round=0;round<3;round++){int index=round;Capture("文字重組_"+(round+1),root=>{var obj=Load("C1826/WordRebuild",root.transform);var game=obj.GetComponentInChildren<WordRebuildMiniGame>(true);typeof(WordRebuildMiniGame).GetProperty("RoundIndex").GetSetMethod(true).Invoke(game,new object[]{index});game.Begin(()=>{});game.BreakWords();Call(game,"ApplyOneHint");Check((bool)Get(game,"_hintUsed"),"語意提示每題限用一次");Check(game.PlacedWords().All(word=>word==null),"提示不會代放答案");},true);}
            Capture("就診紀錄",root=>{var obj=Load("C1826/Interfaces",root.transform);var ui=obj.GetComponentInChildren<MedicalRecordUI>(true);Call(ui,"Awake");string guid=AssetDatabase.FindAssets("t:MedicalRecordData",new[]{"Assets/_Project"}).FirstOrDefault();var data=string.IsNullOrEmpty(guid)?null:AssetDatabase.LoadAssetAtPath<MedicalRecordData>(AssetDatabase.GUIDToAssetPath(guid));ui.Show(data,()=>{});});
            Capture("文字重組_擊碎前",root=>{var obj=Load("C1826/WordRebuild",root.transform);var game=obj.GetComponentInChildren<WordRebuildMiniGame>(true);game.Begin(()=>{});},true);
            Capture("06較小的道具說明",root=>{var obj=Load("C1826/Interfaces",root.transform);var ui=obj.GetComponentInChildren<ItemAcquiredUI>(true);Call(ui,"Awake");Call(ui,"Present",ItemType.NicotinePatch,(Action)(()=>{}));var body=(TMP_Text)Get(ui,"_body");Check(body.richText&&body.text.Contains("#B82F30"),"道具遊戲效果使用紅字粗體");});

        }
        catch(Exception error){errors++;Report.AppendLine(error.ToString());Debug.LogException(error);}
        finally{Application.logMessageReceived-=Record;File.WriteAllText(Output+"/檢查結果.txt",Report+"\n本輪錯誤數："+errors);}
        Debug.Log("UI_V4_AUDIT: "+errors+" errors; "+Output);
    }
    private static void CheckWordQte()
    {
        var type=typeof(SmokerNPC);const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
        var active=type.GetField("_activeQte",flags);var last=type.GetField("_lastWordIndex",flags);
        var oldActive=active.GetValue(null);var oldLast=last.GetValue(null);var random=UnityEngine.Random.state;
        var go=new GameObject("WordQteEditorCheck");go.SetActive(false);var npc=go.AddComponent<SmokerNPC>();
        void Set(string name,object value)=>type.GetField(name,flags).SetValue(npc,value);
        void Press(UnityEngine.InputSystem.Key key){Set("_qteLastInputFrame",-1);type.GetMethod("RegisterComboKey",flags).Invoke(npc,new object[]{key});}
        try
        {
            var words=new System.Collections.Generic.HashSet<string>();string previous=null;bool noRepeat=true,valid=true;
            for(int i=0;i<100;i++){Call(npc,"GenerateRandomCombo");string word=string.Join("",npc.QteComboLabels);words.Add(word);noRepeat&=word!=previous;valid&=word=="CLEAN"||word=="FRESH"||word=="CLEAR"||word=="HEALTH";previous=word;}
            Check(valid&&words.Count==4&&noRepeat,"四種完整單字均可抽中且不連續重複");
            Check(npc.QteDuration==12f,"所有單字固定 12 秒，不受舊場景數值影響");
            Call(npc,"GenerateRandomCombo");active.SetValue(null,npc);Set("_qteStartFrame",-1);Set("_qteTimeRemaining",12f);Set("_qtePresses",0);
            string selected=string.Join("",npc.QteComboLabels);var key=(UnityEngine.InputSystem.Key)Enum.Parse(typeof(UnityEngine.InputSystem.Key),selected[0].ToString());Press(key);
            Check(npc.QtePresses==1&&SmokerNPC.ActiveQte==npc,"按對第一個字母僅推進一格，尚未完成");
            Press(UnityEngine.InputSystem.Key.Z);Check(npc.QtePresses==1&&npc.QteTimeRemaining==12f,"按錯保留字母進度與剩餘時間");
            for(int i=1;i<selected.Length;i++)Press((UnityEngine.InputSystem.Key)Enum.Parse(typeof(UnityEngine.InputSystem.Key),selected[i].ToString()));
            Check(SmokerNPC.ActiveQte==null&&npc.IsSnuffed,"完整依序拼字才熄滅煙蒂");
            Check(npc.InteractPrompt=="按「E」熄菸","靠近 NPC 提示為按「E」熄菸");
        }
        finally{active.SetValue(null,oldActive);last.SetValue(null,oldLast);UnityEngine.Random.state=random;UnityEngine.Object.DestroyImmediate(go);}
    }
    private static void CheckPaint(ColoringMiniGame game)
    {
        var texture=(Texture2D)Get(game,"_texture");game.SelectColor(0);game.Paint(new Vector2(.55f,.98f));var red=texture.GetPixel(281,313);game.SelectColor(3);game.Paint(new Vector2(.65f,.98f));var green=texture.GetPixel(332,313);Check(red.r>red.g&&green.g>green.r,"選色實際影響筆畫顏色");
        foreach(var uv in new[]{Vector2.zero,Vector2.one,new Vector2(0,1),new Vector2(1,0)})game.Paint(uv);var painted=(bool[])Get(game,"_painted");Check(painted[0]&&painted[511]&&painted[511*0+512*319]&&painted[painted.Length-1],"整張畫紙四個角落都可塗色");
        for(int y=0;y<320&&game.Coverage<.76f;y+=16)for(int x=0;x<512&&game.Coverage<.76f;x+=16)Call(game,"PaintBrush",new Vector2(x/511f,y/319f));Call(game,"CommitStroke");Check(game.Coverage>=.75f&&game.Coverage<.82f&&!(bool)Get(game,"_finishing"),"75–80% 不自動補成 100%");
        for(int y=0;y<320;y+=16)for(int x=0;x<512;x+=16)Call(game,"PaintBrush",new Vector2(x/511f,y/319f));Call(game,"CommitStroke");Check(game.Coverage>=.94f&&(bool)Get(game,"_finishing"),"容許 6% 小空隙，完成時不自動重塗畫面");
    }
}
#endif
