#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>只建立 C 所屬資料及 Prefab，在 TestScene_C 加入獨立驗收入口。</summary>
public static class C1826Setup
{
    private const string Data="Assets/_Project/ScriptableObjects/C1826";
    private const string Prefabs="Assets/_Project/Prefabs/C1826";
    [Serializable] private sealed class Source{public List<SourceSegment> Segments;}
    [Serializable] private sealed class SourceSegment{public string Id;public List<DialogueLine> Lines;public List<string> Options;}
    /// <summary>建立資料與 C 測試介面；已存在的資料不覆寫。</summary>
    [MenuItem("Smokee/C18-C26/建立 C 測試介面與資料")]
    public static void Setup()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("請先停止 Play。");
        if(EditorSceneManager.GetActiveScene().path!="Assets/_Project/Scenes/TestScene_C.unity")throw new InvalidOperationException("請先開啟 TestScene_C；這個工具不會修改其他場景。");
        Folder(Data);Folder(Prefabs);
        var existing=GameObject.Find("C1826_TestRoot");if(existing){Repair();Selection.activeGameObject=existing;Debug.Log("[C18–26] 測試介面已存在，保留目前設定。");return;}
        TMP_FontAsset font=AssetDatabase.FindAssets("t:TMP_FontAsset",new[]{"Assets/_Project"}).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>).FirstOrDefault();
        if(!font)font=TMP_Settings.defaultFontAsset;
        var album=Dialogue("Album_FourLines",new[]{Line("老奶奶","老伴，你看，我跟少年仔把相簿整理好了。"),Line("阿公","……我說過要活到看孫子結婚，對不對。"),Line("阿公","這一格……是空的。"),Line("老奶奶","嗯，等你一起拍。")});
        MiniGameSettings settings=Asset<MiniGameSettings>("MiniGames",x=>
        {
            x.AlbumDialogue=album;x.PaintMask=CreatePaintMask();
            x.Rounds=new List<MiniGameSettings.WordRound>{
                Round("妳不想跟我們一起抽菸嗎？",new[]{"抽菸","跟我們","嗎","不想","一起","妳"},new[]{"不想","抽菸"},"從散落的文字中，找出女孩真正想說的話。","不想抽菸。"),
                Round("妳不跟大家一樣，要怎麼融入我們？大家一定都會覺得妳很奇怪！",new[]{"融入我們","一樣","一定","不","妳","覺得","跟大家","要","很奇怪","怎麼","大家","都會","妳"},new[]{"不","一定","要","跟大家","一樣"},"不必為了融入群體而勉強自己，試著重新排列這些話語。","不一定要跟大家一樣。"),
                Round("不抽菸也能當朋友？妳想得太簡單了吧！",new[]{"太簡單","當朋友","妳","也能","不抽菸","想得","了吧"},new[]{"不抽菸","也能","當朋友"},"友誼真的需要靠抽菸來維持嗎？","不抽菸也能當朋友！")};
            x.Photos=new List<MiniGameSettings.Photo>{
                Photo("1975","兩人騎腳踏車的合照","他那時候瘦巴巴的，騎腳踏車載我去看電影，緊張到騎進水溝裡。"),
                Photo("1976","結婚照","結婚那天，他把我的名字念錯，全場的人都在笑。"),
                Photo("2005","阿公抱著剛出生的孫子","抱孫子那天他說，他要活到看孫子結婚。")};
        });
        MedicalRecordData record=Asset<MedicalRecordData>("MedicalRecord_Fictional",x=>x.Entries=new List<MedicalRecordData.Entry>{
            new MedicalRecordData.Entry{Date="2026/10/09（虛構）",Symptoms="接觸二手菸後持續咳嗽。",Advice="避免接觸二手菸。"},
            new MedicalRecordData.Entry{Date="2026/11/06（虛構）",Symptoms="與吸菸的朋友聚會後，咳嗽及呼吸道不適。",Advice="避免接觸二手菸；持續不適時尋求醫療協助。"}});
        Asset<NarrationData>("RefuseSubtitle",x=>{x.Style=NarrationStyle.Subtitle;x.SecondsPerLine=4;x.Lines=new List<string>{"你看見了。那些沒人在意的煙，原來長這樣。"};});
        var act1=Dialogue("Opening_Act1",new[]{Line("朋友","你終於來了。"),Line("朋友","這禮拜第五間了，又說『再通知』。再通知個頭啦。"),Line("朋友","我最近才開始抽的……說也奇怪，抽一口，腦袋就安靜一點。"),Line("朋友","我們從國中就在這個車庫混了，你最懂我。"),Line("朋友","壓力大啦。來一根？就一根。")});
        Dialogue("Opening_Refuse",new[]{Line("玩家","我不抽。你也……少抽一點吧。"),Line("朋友","好啦好啦，你最乖。"),Line("朋友","幹嘛那樣看我？")});
        BuildCatalog(record);
        HealthItemData[] items=BuildItems();DynamicHintData[] hints=BuildHints();
        MiniGameView[] views={View<ColoringMiniGame>("Coloring",settings,font),View<WordRebuildMiniGame>("WordRebuild",settings,font),View<PhotoAlbumMiniGame>("PhotoAlbum",settings,font),View<AlbumFlipMiniGame>("AlbumFlip",settings,font)};
        var hostObject=new GameObject("MiniGameHost");var host=hostObject.AddComponent<MiniGameHost>();host.Entries=new MiniGameHost.Entry[4];
        for(int i=0;i<4;i++)host.Entries[i]=new MiniGameHost.Entry{Type=(MiniGameType)i,Prefab=views[i]};
        GameObject hostPrefab=SavePrefab(hostObject,"MiniGameHost");
        var ui=new GameObject("C1826_Interfaces");SetFont(ui.AddComponent<ChoiceUI>(),font);SetFont(ui.AddComponent<NarrationUI>(),font);SetFont(ui.AddComponent<MedicalRecordUI>(),font);
        var acquired=ui.AddComponent<ItemAcquiredUI>();SetFont(acquired,font);var acquiredSO=new SerializedObject(acquired);var array=acquiredSO.FindProperty("_items");array.arraySize=items.Length;for(int i=0;i<items.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=items[i];acquiredSO.ApplyModifiedPropertiesWithoutUndo();
        var hotbar=ui.AddComponent<HotbarUI>();hotbar.Items=items;hotbar.Font=font;
        var hint=ui.AddComponent<DynamicHintUI>();hint.Hints=hints;hint.Font=font;
        ui.AddComponent<NearbySmokerUI>().Font=font;ui.AddComponent<CombatTextUI>().Font=font;GameObject uiPrefab=SavePrefab(ui,"Interfaces");
        var icon=new GameObject("NpcStatusIcon");icon.AddComponent<NpcStatusIcon>().Font=font;SavePrefab(icon,"NpcStatusIcon");
        var root=new GameObject("C1826_TestRoot");Undo.RegisterCreatedObjectUndo(root,"C18–26 setup");
        var uiInstance=(GameObject)PrefabUtility.InstantiatePrefab(uiPrefab,root.transform);PrefabUtility.InstantiatePrefab(hostPrefab,root.transform);
        uiInstance.GetComponent<HotbarUI>().LegacyView=UnityEngine.Object.FindFirstObjectByType<InventoryUI>();
        PrefabUtility.RecordPrefabInstancePropertyModifications(uiInstance.GetComponent<HotbarUI>());
        var dashboard=root.AddComponent<C1826PlayModeChecks>();dashboard.Font=font;dashboard.Record=record;dashboard.Opening=act1;dashboard.Settings=settings;
        // 舊驗收腳本會在 Awake 鎖住玩家或停用其他 UI；只在 C 場景暫停這些舊驗收入口。
        foreach(var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            if(!mb||mb.gameObject.scene!=root.scene)continue;string n=mb.GetType().Name;
            if(new[]{"C2OpeningDialogPreview","C7InventoryTest","C8DialogueUITest","C9HelpPromptTest","C10HUDTest","C11DialoguePreview","C12BossUITest","C13MiniMapTest"}.Contains(n)){Undo.RecordObject(mb,"暫停舊 C 驗收腳本");mb.enabled=false;if(n=="C12BossUITest"){Undo.RecordObject(mb.gameObject,"暫停舊 C12 Awake");mb.gameObject.SetActive(false);}}
        }
        // 只拆 C 場景的舊視窗，不刪仍被 GameScene 引用的腳本或共用 Prefab。
        foreach(var old in UnityEngine.Object.FindObjectsByType<RulesIntroWindow>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            if(old.gameObject.scene!=root.scene)continue;var so=new SerializedObject(old);var panel=so.FindProperty("_panel").objectReferenceValue as GameObject;if(panel){Undo.RecordObject(panel,"隱藏已取消規則視窗");panel.SetActive(false);}Undo.DestroyObjectImmediate(old);
        }
        if(!UnityEngine.Object.FindFirstObjectByType<EventSystem>()){var e=new GameObject("C1826_EventSystem");e.transform.SetParent(root.transform);e.AddComponent<EventSystem>();e.AddComponent<InputSystemUIInputModule>();}
        Repair();EditorSceneManager.MarkSceneDirty(root.scene);EditorSceneManager.SaveScene(root.scene);AssetDatabase.SaveAssets();Selection.activeGameObject=root;
        Debug.Log("[C18–26] C 測試場景已建立。按 Play 後選擇逐項展示或自動驗收；GameScene、A/B 腳本均未修改。");
    }
    /// <summary>保留既有核心物件，只停用舊驗收入口及其操作面板。</summary>
    [MenuItem("Smokee/C18-C26/修正 C 測試場景接線")]
    public static void Repair()
    {
        var scene=EditorSceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode||scene.path!="Assets/_Project/Scenes/TestScene_C.unity")throw new InvalidOperationException("請停止 Play 並開啟 TestScene_C。");
        string[] oldTests={"C2OpeningDialogPreview","C7InventoryTest","C8DialogueUITest","C9HelpPromptTest","C10HUDTest","C11DialoguePreview","C12BossUITest","C13MiniMapTest"};
        foreach(var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            if(!mb||mb.gameObject.scene!=scene||!oldTests.Contains(mb.GetType().Name))continue;
            Undo.RecordObject(mb,"停用舊驗收腳本");mb.enabled=false;
            if(mb is C12BossUITest){Undo.RecordObject(mb.gameObject,"停用 C12 Awake");mb.gameObject.SetActive(false);}
        }
        foreach(var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            if(!mb||mb.gameObject.scene!=scene)continue;
            if(!(mb is GameManager||mb is PhaseManager||mb is PlayerController||mb is Inventory||mb is DialogueUI||mb is InventoryUI||mb is BossHealthBar||mb is QteBarUI))continue;
            for(Transform parent=mb.transform;parent;parent=parent.parent){Undo.RecordObject(parent.gameObject,"啟用既有依賴");parent.gameObject.SetActive(true);}
        }
        string[] oldPanels={"C7TestControls","C8DialogueTests","C9TestControls","C10TestControls","C11DialogueTests","C12TestControls","C13TestControls"};
        foreach(var tr in scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Transform>(true)))
            if(oldPanels.Contains(tr.name)){Undo.RecordObject(tr.gameObject,"隱藏舊驗收操作面板");tr.gameObject.SetActive(false);}
        foreach(var old in UnityEngine.Object.FindObjectsByType<C2OpeningDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(old.gameObject.scene==scene&&!old.GetComponentInChildren<PlayerController>(true)){Undo.RecordObject(old.gameObject,"隱藏舊開場選項");old.gameObject.SetActive(false);}
        var players=UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        if(players.Length!=1)throw new InvalidOperationException("C 測試場景應只有一位已啟用的玩家，請確認既有物件。");
        var player=players[0];var health=player.GetComponent<PlayerHealth>();
        foreach(var hud in UnityEngine.Object.FindObjectsByType<HUD>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            Undo.RecordObject(hud,"HUD 引用實際玩家");var so=new SerializedObject(hud);so.FindProperty("_playerHealth").objectReferenceValue=health;so.FindProperty("_playerInteractor").objectReferenceValue=player.GetComponent<PlayerInteractor>();so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
        }
        var manager=UnityEngine.Object.FindFirstObjectByType<GameManager>();if(manager)
        {
            Undo.RecordObject(manager,"核心引用實際玩家");var so=new SerializedObject(manager);so.FindProperty("_playerHealth").objectReferenceValue=health;so.FindProperty("_playerController").objectReferenceValue=player;so.FindProperty("_exposureSystem").objectReferenceValue=player.GetComponent<ExposureSystem>();so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
        }
        var hotbar=UnityEngine.Object.FindFirstObjectByType<HotbarUI>();if(hotbar){Undo.RecordObject(hotbar,"接上原背包畫面");hotbar.LegacyView=UnityEngine.Object.FindObjectsByType<InventoryUI>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault();PrefabUtility.RecordPrefabInstancePropertyModifications(hotbar);}
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Debug.Log("[C18–26] 已保留原玩家、核心、背包、對話及血條，只停用舊驗收入口。");
    }
    /// <summary>依使用者更正移除 C 新增的序章旁白；保留字幕播放器。</summary>
    [MenuItem("Smokee/C18-C26/移除 C 的序章旁白")]
    public static void RemovePrologueNarration()
    {
        var scene=EditorSceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode||scene.path!="Assets/_Project/Scenes/TestScene_C.unity")throw new InvalidOperationException("請停止 Play 並開啟 TestScene_C。");
        foreach(var checks in UnityEngine.Object.FindObjectsByType<C1826PlayModeChecks>(FindObjectsInactive.Include,FindObjectsSortMode.None))EditorUtility.SetDirty(checks);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        string path=Data+"/Prologue.asset";
        if(AssetDatabase.LoadMainAssetAtPath(path))
        {
            var owners=AssetDatabase.FindAssets("t:Scene",new[]{"Assets/_Project"}).Concat(AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/_Project"})).Select(AssetDatabase.GUIDToAssetPath).Where(p=>AssetDatabase.GetDependencies(p).Contains(path)).ToArray();
            if(owners.Length>0)throw new InvalidOperationException("旁白仍有引用，暫不移除："+string.Join(", ",owners));
            if(!AssetDatabase.MoveAssetToTrash(path))throw new InvalidOperationException("無法將 C 的序章旁白移到垃圾桶。");
        }
        Debug.Log("[C18] 已移除 C 的序章旁白資料及測試入口，保留拒絕路線字幕與其他功能。");
    }
    /// <summary>從目前已儲存的 C 測試場景開始驗收。</summary>
    [MenuItem("Smokee/C18-C26/執行 Play Mode 驗收")]
    public static void RunChecks()
    {
        if(EditorSceneManager.GetActiveScene().path!="Assets/_Project/Scenes/TestScene_C.unity"||EditorSceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("請先開啟並儲存 TestScene_C。");
        if(!UnityEngine.Object.FindFirstObjectByType<C1826PlayModeChecks>())throw new InvalidOperationException("請先建立 C 測試介面。");
        SessionState.SetBool("C1826.RunChecks",true);EditorApplication.isPlaying=true;
    }
    private static Texture2D CreatePaintMask()
    {
        string path=Data+"/ColoringMask.asset";var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(mask)return mask;
        mask=new Texture2D(128,80,TextureFormat.RGBA32,false);var pixels=new Color[128*80];
        for(int y=0;y<80;y++)for(int x=0;x<128;x++)pixels[y*128+x]=x>=10&&x<118&&y>=8&&y<72?Color.white:Color.black;
        mask.SetPixels(pixels);mask.Apply();AssetDatabase.CreateAsset(mask,path);return mask;
    }
    private static MiniGameSettings.WordRound Round(string c,string[] tokens,string[] answer,string hint,string spoken)=>new MiniGameSettings.WordRound{Challenge=c,Tokens=tokens,Answer=answer,Hint=hint,Spoken=spoken};
    private static MiniGameSettings.Photo Photo(string year,string caption,string memory)=>new MiniGameSettings.Photo{Year=year,Caption=caption,Memory=memory};
    private static DialogueLine Line(string speaker,string text)=>new DialogueLine{Speaker=speaker,Text=text};
    private static DialogueData Dialogue(string name,IEnumerable<DialogueLine> lines)=>Asset<DialogueData>(name,x=>x.Lines=new List<DialogueLine>(lines));
    private static T Asset<T>(string name,Action<T> init) where T:ScriptableObject
    {
        string path=Data+"/"+name+".asset";T value=AssetDatabase.LoadAssetAtPath<T>(path);if(value)return value;
        value=ScriptableObject.CreateInstance<T>();init(value);AssetDatabase.CreateAsset(value,path);return value;
    }
    private static void Folder(string path){if(AssetDatabase.IsValidFolder(path))return;int i=path.LastIndexOf('/');Folder(path.Substring(0,i));AssetDatabase.CreateFolder(path.Substring(0,i),path.Substring(i+1));}
    private static void SetFont(MonoBehaviour component,TMP_FontAsset font){var so=new SerializedObject(component);so.FindProperty("_font").objectReferenceValue=font;so.ApplyModifiedPropertiesWithoutUndo();}
    private static GameObject SavePrefab(GameObject root,string name)
    {
        string path=Prefabs+"/"+name+".prefab";var previous=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(previous){UnityEngine.Object.DestroyImmediate(root);return previous;}
        var result=PrefabUtility.SaveAsPrefabAsset(root,path);UnityEngine.Object.DestroyImmediate(root);return result;
    }
    private static T View<T>(string name,MiniGameSettings settings,TMP_FontAsset font) where T:MiniGameView
    {
        var go=new GameObject(name);T view=go.AddComponent<T>();view.Settings=settings;view.Font=font;return SavePrefab(go,name).GetComponent<T>();
    }
    private static HealthItemData[] BuildItems()
    {
        string[] names={"NicotinePatch","NicotineGum","NicotineSpray"};
        string[] titles={"尼古丁貼片","尼古丁口嚼錠","尼古丁戒菸噴霧"};
        string[] education={"尼古丁替代療法的一種，透過皮膚穩定釋放微量尼古丁，可協助有戒菸意願的人減輕戒斷症狀與吸菸慾望。","一種戒菸輔助藥物（尼古丁替代療法），透過口腔黏膜緩慢釋放低劑量尼古丁，幫助減輕戒菸時的戒斷不適與菸癮。","一種尼古丁替代療法（NRT）輔助劑型，主要用來緩解戒菸或減菸時的菸癮與戒斷不適。"};
        var result=new HealthItemData[3];for(int i=0;i<3;i++)
        {
            int index=i;result[i]=Asset<HealthItemData>(names[i],x=>{var old=AssetDatabase.LoadAssetAtPath<HealthItemData>("Assets/_Project/ScriptableObjects/Items/"+names[index]+".asset");if(old)EditorUtility.CopySerialized(old,x);x.AcquiredTitle="獲得新道具！"+titles[index]+" × 1";x.EducationText=education[index]+"\n（遊戲效果不代表真實藥品能抵抗二手菸。）";x.ShowPhase3Note=index<2;});
        }return result;
    }
    private static DynamicHintData[] BuildHints()
    {
        string[] texts={"熄滅所有人的菸，阻止大煙怪回血！","煙霧還在供血，先去熄滅 NPC 手上的菸！","大煙怪落地了！快靠近按左鍵攻擊！","小心！閃避菸圈，被擊中會扣血！","煙霧太濃了！按 [2] 嚼口嚼錠清除！","生命值過低！按 [1] 使用尼古丁貼片回血！","煙霧來源已切斷！全力擊倒大煙怪！"};
        var result=new DynamicHintData[7];for(int i=0;i<7;i++){int k=i;result[i]=Asset<DynamicHintData>("Hint_"+(BossHintId)i,x=>{x.Id=(BossHintId)k;x.Text=texts[k];x.Style=k==0?HintStyle.TopBanner:k==6?HintStyle.CenterAlert:k==1?HintStyle.CenterBubble:HintStyle.Short;x.Seconds=k==1||k==4?3:2;x.FlashSlot=k==4?2:k==5?1:0;});}return result;
    }
    private static void BuildCatalog(MedicalRecordData record)
    {
        var source=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Scripts/UI/Editor/C25Source.json");if(!source)throw new InvalidOperationException("缺少 C25Source.json。");
        Source content=JsonUtility.FromJson<Source>(source.text);Asset<C25DialogueCatalog>("DialogueCatalog",catalog=>
        {
            catalog.SourceNotes="來源：完整企劃書 3.0 §3、§6；依章節保留台詞及選項。B 目前故事資產已有不同措辭／新增分支，這份資料不覆寫 B 的故事流程。AllLines 是企劃書對照資料，不可直接串成線性故事。Story1_C25～Story3_C25 為保留 B 現行流程的獨立副本，已接上分段台詞、回應及虛構紀錄；由 B 在 I5 確認後替換引用。";
            foreach(var section in content.Segments)catalog.Segments.Add(new C25DialogueCatalog.Segment{Id=section.Id,Dialogue=Dialogue(section.Id+"_AllLines",section.Lines),Options=section.Options});
            for(int i=0;i<3;i++)
            {
                string[] file={"Story1_BoyAndDad","Story2_GirlAndFriends","Story3_GrandmaAndGrandpa"};var story=AssetDatabase.LoadAssetAtPath<StoryEventData>("Assets/_Project/ScriptableObjects/"+file[i]+".asset");if(!story)continue;
                string clonePath=Data+"/Story"+(i+1)+"_C25.asset";
                var clone=AssetDatabase.LoadAssetAtPath<StoryEventData>(clonePath);
                if(!clone){clone=UnityEngine.Object.Instantiate(story);AssetDatabase.CreateAsset(clone,clonePath);}
                for(int s=0;s<clone.Steps.Count;s++)
                {
                    var step=clone.Steps[s];
                    if(step.InlineDialogue!=null&&step.InlineDialogue.Count>0)
                    {
                        step.Dialogue=Dialogue("TeamStory"+(i+1)+"_Step"+s+"_Dialogue",step.InlineDialogue);
                        catalog.Segments.Add(new C25DialogueCatalog.Segment{Id="TeamStory"+(i+1)+"_Step"+s+"_Dialogue",Dialogue=step.Dialogue});
                    }
                    if(step.InlineNarrationLines!=null&&step.InlineNarrationLines.Count>0)
                    {
                        var lines=new List<string>(step.InlineNarrationLines);
                        step.Narration=Asset<NarrationData>("TeamStory"+(i+1)+"_Step"+s+"_Narration",x=>{x.Style=NarrationStyle.Subtitle;x.Lines=lines;});
                    }
                    if(step.Type==StoryStepType.MedicalRecord)step.Record=record;
                    if(step.Options==null||step.Options.Count==0)continue;var choices=new List<string>();
                    for(int o=0;o<step.Options.Count;o++){var option=step.Options[o];choices.Add(option.Text);if(option.InlineResponse!=null&&option.InlineResponse.Count>0){option.Response=Dialogue("TeamStory"+(i+1)+"_Step"+s+"_Response"+o,option.InlineResponse);catalog.Segments.Add(new C25DialogueCatalog.Segment{Id="TeamStory"+(i+1)+"_Step"+s+"_Response"+o,Dialogue=option.Response});}}
                    catalog.Segments.Add(new C25DialogueCatalog.Segment{Id="TeamStory"+(i+1)+"_Step"+s+"_Choices",Options=choices});
                }
                EditorUtility.SetDirty(clone);
            }
        });
    }
}
#endif
