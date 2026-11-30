using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>僅在 C 的測試場景建立三個可重用 UI 與驗證入口。</summary>
internal static class C12BossUISetup
{
    private const string ScenePath = "Assets/_Project/Scenes/TestScene_C.unity";
    private static TMP_FontAsset _font;
    /// <summary>建立 C12 Prefab 並接至既有 Canvas。</summary>
    [MenuItem("C12/建立三階段 UI 與測試")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
            throw new InvalidOperationException("Open saved TestScene_C and stop Play first.");
        string[] names = { "RulesIntroWindow", "QteBarUI", "BossHealthBar" };
        if (names.Any(n => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/" + n + ".prefab")))
            throw new InvalidOperationException("C12 already exists; no overwrite.");
        Canvas host = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>(true)).First(c => c.name == "OpeningDialogCanvas");
        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/UI/Fonts/C9UI_NotoSansTC SDF.asset");
        if (!_font || !UnityEngine.Object.FindFirstObjectByType<PlayerController>() || !UnityEngine.Object.FindFirstObjectByType<PhaseManager>())
            throw new InvalidOperationException("Existing UI font / player / core missing.");
        string chars = System.IO.File.ReadAllText("Assets/_Project/Scripts/UI/Editor/C12BossUISetup.cs")
            + System.IO.File.ReadAllText("Assets/_Project/Scripts/UI/C12BossUITest.cs")
            + System.IO.File.ReadAllText("Assets/_Project/Scripts/UI/QteBarUI.cs")
            + System.IO.File.ReadAllText("Assets/_Project/Scripts/UI/BossHealthBar.cs");
        if (!_font.TryAddCharacters(new string(chars.Where(c => !char.IsControl(c)).Distinct().ToArray()), out string missing))
            throw new InvalidOperationException("Font missing glyphs: " + missing);
        EditorUtility.SetDirty(_font); AssetDatabase.SaveAssetIfDirty(_font);
        RectTransform health = Root("BossHealthBar", host.transform, 350);
        BossHealthBar bar = health.gameObject.AddComponent<BossHealthBar>();
        RectTransform hpPanel = Panel("Panel", health, new Vector2(.25f,.84f), new Vector2(.75f,.98f));
        Label("Title", hpPanel, new Vector2(0,.65f), Vector2.one, "大煙怪 BOSS", 28);
        Image hpFill = Meter("Health", hpPanel, new Vector2(.04f,.34f), new Vector2(.96f,.62f), new Color(.85f,.22f,.25f));
        TMP_Text hpText = Label("HealthText", hpPanel, new Vector2(0,.34f), new Vector2(1,.62f), "150 / 150 HP", 22);
        TMP_Text regen = Label("Regen", hpPanel, Vector2.zero, new Vector2(1,.29f), "剩餘菸源 4 位", 20);
        Fields(bar, ("_panel",hpPanel.gameObject),("_fill",hpFill),("_healthText",hpText),("_regenText",regen));
        Save(health);
        RectTransform rules = Root("RulesIntroWindow", host.transform, 500);
        RulesIntroWindow window = rules.gameObject.AddComponent<RulesIntroWindow>();
        RectTransform overlay = Panel("Panel", rules, Vector2.zero, Vector2.one); overlay.GetComponent<Image>().color = new Color(0,0,0,.68f);
        RectTransform card = Panel("Card", overlay, new Vector2(.18f,.16f), new Vector2(.82f,.83f));
        Label("Title", card, new Vector2(.04f,.83f), new Vector2(.96f,.97f), "第三階段｜最終決戰", 40);
        TMP_Text body = Label("Rules", card, new Vector2(.07f,.21f), new Vector2(.93f,.83f),
            "先捏熄四名吸菸者的菸，阻止 BOSS 回血！\n靠近吸菸者並面向他，連打 E 捏熄菸蒂。\n\n滑鼠左鍵：近戰攻擊（BOSS 在天上時打不到）\n滾輪：切換道具　滑鼠右鍵：使用道具\n\n尼古丁貼片：恢復 30 HP，使用一次\n尼古丁口嚼錠：清除周圍 15 公尺煙霧區，使用一次\n口嚼錠不能清除飛行中的菸圈。\n戒菸噴霧：遠程攻擊，可重複使用\n\n四人全熄菸後，BOSS 停止回血並永久留在地面。", 27);
        body.alignment = TextAlignmentOptions.Left;
        Button begin = MakeButton("StartBattle",card,new Vector2(.28f,.05f),new Vector2(.72f,.17f),"開始戰鬥",null);
        Fields(window,("_panel",overlay.gameObject),("_startButton",begin)); Save(rules);
        RectTransform qte = Root("QteBarUI",host.transform,400);
        QteBarUI qteUI = qte.gameObject.AddComponent<QteBarUI>();
        RectTransform qp = Panel("Panel",qte,new Vector2(.28f,.20f),new Vector2(.72f,.43f));
        TMP_Text title=Label("Title",qp,new Vector2(.02f,.72f),new Vector2(.98f,.97f),"連打 E 捏熄菸蒂",30);
        Image presses=Meter("Presses",qp,new Vector2(.06f,.44f),new Vector2(.94f,.65f),new Color(.1f,.7f,.65f));
        TMP_Text count=Label("Count",qp,new Vector2(0,.44f),new Vector2(1,.65f),"0 / 5 次",24);
        Image time=Meter("Time",qp,new Vector2(.06f,.12f),new Vector2(.94f,.32f),new Color(.95f,.65f,.2f));
        TMP_Text seconds=Label("Seconds",qp,new Vector2(0,.12f),new Vector2(1,.32f),"剩餘 2.0 秒",24);
        Fields(qteUI,("_panel",qp.gameObject),("_title",title),("_pressFill",presses),("_timeFill",time),("_pressText",count),("_timeText",seconds)); Save(qte);
        if (!UnityEngine.Object.FindFirstObjectByType<BossController>())
        {
            var boss=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Boss/Boss.prefab"));
            boss.transform.position=new Vector3(1035,10,1035);
        }
        RectTransform controls=Root("C12TestControls",host.transform,450);
        C12BossUITest test=controls.gameObject.AddComponent<C12BossUITest>();
        RectTransform panel=Panel("TestPanel",controls,new Vector2(.02f,.44f),new Vector2(.24f,.81f));
        Label("Title",panel,new Vector2(.02f,.83f),new Vector2(.98f,.98f),"C12 BOSS UI 測試",24);
        TMP_Text status=Label("Status",panel,new Vector2(.04f,.40f),new Vector2(.96f,.82f),"先按自動驗證，或展示規則。",21);
        MakeButton("RunChecks",panel,new Vector2(.05f,.23f),new Vector2(.95f,.38f),"C12 自動驗證",test.RunChecks);
        MakeButton("Demo",panel,new Vector2(.05f,.04f),new Vector2(.95f,.19f),"展示規則",test.Demo);
        Fields(test,("_status",status));
        string[] hide={"C13TestControls","C11DialogueTests","C10TestControls","C9TestControls","C8DialogueTests","C7TestControls"};
        var other=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>hide.Contains(t.name)).Select(t=>t.gameObject).ToList();
        C2OpeningDialog opening=UnityEngine.Object.FindFirstObjectByType<C2OpeningDialog>(); if(opening && opening.gameObject!=host.gameObject) other.Add(opening.gameObject);
        var data=new SerializedObject(test); var array=data.FindProperty("_otherViews"); array.arraySize=other.Count;
        for(int i=0;i<other.Count;i++) array.GetArrayElementAtIndex(i).objectReferenceValue=other[i]; data.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("C12_SETUP_COMPLETE");
    }
    /// <summary>執行真實核心的 Play Mode 驗證。</summary>
    [MenuItem("C12/在 Play Mode 驗證")]
    public static void Check()
    {
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path!=ScenePath) throw new InvalidOperationException("Play TestScene_C first.");
        UnityEngine.Object.FindFirstObjectByType<C12BossUITest>().RunChecks();
    }
    /// <summary>檢查場景與三個 Prefab 的腳本及必填引用。</summary>
    [MenuItem("C12/檢查 Prefab 引用")]
    public static void Audit()
    {
        foreach(string name in new[]{"RulesIntroWindow","QteBarUI","BossHealthBar"})
        {
            GameObject root=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/"+name+".prefab");
            try
            {
                foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
                    if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0) throw new Exception("Missing script: "+t.name);
                foreach(MonoBehaviour b in root.GetComponents<MonoBehaviour>())
                {
                    var s=new SerializedObject(b); var p=s.GetIterator();
                    while(p.NextVisible(true)) if(p.propertyType==SerializedPropertyType.ObjectReference && p.name!="m_Script" && !p.objectReferenceValue)
                        throw new Exception(name+" missing "+p.name);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        Debug.Log("C12_PREFAB_REFERENCES_PASS");
        System.IO.File.WriteAllText("/Users/shary/Documents/ChatGPT/Unity/C12Staging/PrefabAudit.txt","C12_PREFAB_REFERENCES_PASS");
    }
    /// <summary>整理 C12 面板位置與初始可見性，不修改共用 HUD。</summary>
    [MenuItem("C12/整理版面與初始隱藏")]
    public static void Layout()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path!=ScenePath || SceneManager.GetActiveScene().isDirty) throw new Exception("Stop Play and open saved TestScene_C.");
        foreach(string name in new[]{"RulesIntroWindow","QteBarUI","BossHealthBar"})
        {
            string path="Assets/_Project/Prefabs/"+name+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var panel=(RectTransform)root.transform.Find("Panel");
                if(name=="BossHealthBar") {panel.anchorMin=new Vector2(.25f,.72f);panel.anchorMax=new Vector2(.75f,.85f);}
                if(name=="RulesIntroWindow") {var card=(RectTransform)panel.Find("Card");card.anchorMin=new Vector2(.18f,.04f);card.anchorMax=new Vector2(.82f,.71f);}
                panel.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("C12_LAYOUT_READY");
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
    { var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.gameObject.layer=5;r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return r; }
    private static RectTransform Root(string name,Transform parent,int order)
    { var r=Rect(name,parent,Vector2.zero,Vector2.one);var c=r.gameObject.AddComponent<Canvas>();c.overrideSorting=true;c.sortingOrder=order;r.gameObject.AddComponent<GraphicRaycaster>();return r; }
    private static RectTransform Panel(string name,Transform parent,Vector2 min,Vector2 max)
    {var r=Rect(name,parent,min,max);r.gameObject.AddComponent<Image>().color=new Color(.08f,.11f,.15f,.97f);return r;}
    private static TMP_Text Label(string name,Transform parent,Vector2 min,Vector2 max,string text,float size)
    {var t=Rect(name,parent,min,max).gameObject.AddComponent<TextMeshProUGUI>();t.font=_font;t.fontSize=size;t.text=text;t.color=Color.white;t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;return t;}
    private static Image Meter(string name,Transform parent,Vector2 min,Vector2 max,Color color)
    {var r=Panel(name+"Track",parent,min,max);r.GetComponent<Image>().color=new Color(.17f,.21f,.25f);r.GetComponent<Image>().raycastTarget=false;var f=Rect("Fill",r,Vector2.zero,Vector2.one).gameObject.AddComponent<Image>();f.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");f.type=Image.Type.Filled;f.fillMethod=Image.FillMethod.Horizontal;f.fillOrigin=0;f.color=color;f.raycastTarget=false;return f;}
    private static Button MakeButton(string name,Transform parent,Vector2 min,Vector2 max,string text,UnityAction action)
    {var r=Panel(name,parent,min,max);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();b.targetGraphic.color=new Color(.13f,.30f,.38f);b.navigation=new Navigation{mode=Navigation.Mode.None};Label("Label",r,Vector2.zero,Vector2.one,text,25);if(action!=null)UnityEventTools.AddPersistentListener(b.onClick,action);return b;}
    private static void Fields(UnityEngine.Object target,params(string name,UnityEngine.Object value)[] pairs)
    {var s=new SerializedObject(target);foreach(var p in pairs)s.FindProperty(p.name).objectReferenceValue=p.value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Save(RectTransform root)
    {if(!PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject,"Assets/_Project/Prefabs/"+root.name+".prefab",InteractionMode.UserAction))throw new Exception("Prefab save failed");}
}
