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

/// <summary>以實際介面資產檢查不同桌面比例；只在預覽場景操作，不儲存遊戲場景。</summary>
public static class UResponsiveReview
{
    private const string Output = "/Users/shary/Documents/ChatGPT/Unity/Responsive_UI_R9";
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly StringBuilder Report = new StringBuilder();
    private static Scene _scene;
    private static Camera _camera;
    private static int _issues, _checked;

    [MenuItem("Smokee/U 美術/26 清晰預覽與檢查縮放")]
    public static void ClearPreview()
    {
        var type = typeof(Editor).Assembly.GetType("UnityEditor.GameView", true);
        var view = EditorWindow.GetWindow(type);
        var low = type.GetProperty("lowResolutionForAspectRatios", Flags);
        var snap = type.GetMethod("SnapZoom", Flags);
        if (low == null || snap == null) throw new MissingMemberException("Unity GameView 預覽介面與此版本不符。");
        bool before = (bool)low.GetValue(view);
        low.SetValue(view, false);
        snap.Invoke(view, new object[] { 1f });
        view.Repaint();
        Debug.Log($"RESPONSIVE_PREVIEW lowResolution={before}-> {low.GetValue(view)} minScale={type.GetProperty("minScale", Flags)?.GetValue(view)} zoom={type.GetProperty("zoomAreaScale", Flags)?.GetValue(view)}");
    }

    [MenuItem("Smokee/U 美術/27 檢查所有介面螢幕比例")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("請先停止 Play。");
        Directory.CreateDirectory(Output + "/Previews");
        Report.Clear(); _issues = _checked = 0;
        Report.AppendLine("實際場景／Prefab 的編輯模式幾何與排版檢查；不是 Windows 或 Mac 成品完整遊玩測試。預覽用相機依相同等比例倍率繪製，不儲存資產或場景。");
        Case("主選單", null, true);
        Case("設定上方", r => Load("C152917/SettingsAndInformation_C152917", r).GetComponentInChildren<SettingsUI>(true).Show());
        Case("設定下方", r => { var ui = Load("C152917/SettingsAndInformation_C152917", r).GetComponentInChildren<SettingsUI>(true); ui.Show(); var scroll = (ScrollRect)Get(ui, "_scroll"); Canvas.ForceUpdateCanvases(); scroll.verticalNormalizedPosition = 0; });
        Case("相關資訊", r => Load("C152917/SettingsAndInformation_C152917", r).GetComponentInChildren<HealthInfoUI>(true).Show());
        Case("製作團隊", r => Load("C141628/CreditUI_C28", r).GetComponentInChildren<CreditUI>(true).Show());
        Case("素材授權", r => { var ui = Load("C141628/CreditUI_C28", r).GetComponentInChildren<CreditUI>(true); ui.Show(); ui.ShowPage(1); });
        Case("正式對話", r => {
            var ui = Load("DialogueUI", r).GetComponentInChildren<DialogueUI>(true);
            ((TMP_Text)Get(ui, "_speakerText")).text = "胡奶奶";
            ((TMP_Text)Get(ui, "_dialogueText")).text = "謝謝你願意幫忙！二手菸會危害周遭的人，讓我們一起把城市變得更乾淨吧。";
            ((GameObject)Get(ui, "_dialoguePanel")).SetActive(true); ui.ApplyPaperLayout();
        });
        Case("血條與背包", r => {
            var hud = Load("HUD", r).GetComponentInChildren<HUD>(true); hud.ApplyLightLayout();
            var inventory = Load("InventoryUI", r).GetComponentInChildren<InventoryUI>(true); inventory.ApplyUnifiedLayout();
        });
        Case("Boss血條", r => { var ui = Load("BossHealthBar", r).GetComponentInChildren<BossHealthBar>(true); ui.ApplyLightLayout(); ((GameObject)Get(ui,"_panel")).SetActive(true); });
        Case("QTE", r => { var ui = Load("QteBarUI", r).GetComponentInChildren<QteBarUI>(true); ui.ApplyKeyStyle(); ((GameObject)Get(ui,"_panel")).SetActive(true); });
        Case("選項", r => { var ui = r.AddComponent<ChoiceUI>(); Call(ui,"Awake"); ui.Show("你願意幫忙，讓家人一起遠離二手菸嗎？", new[]{"我願意，讓我們一起想辦法！","我想先了解發生了什麼事。"}, null); });
        Case("就診紀錄", r => { var ui = r.AddComponent<MedicalRecordUI>(); Call(ui,"Awake"); ui.Show(Asset<MedicalRecordData>(), null); });
        Case("暫停選單", r => { var ui=r.AddComponent<PauseMenuUI>();ui.EnsureView();((GameObject)Get(ui,"_root")).SetActive(true); });
        Case("Boss快捷欄", r => { var ui=r.AddComponent<HotbarUI>();Call(ui,"Awake");var bar=(RectTransform)Get(ui,"_bar");bar.gameObject.SetActive(true);bar.anchoredPosition=new Vector2(0,84); });
        Case("旁白字幕", r => { var ui=r.AddComponent<NarrationUI>();Call(ui,"Awake");ui.Show(new[]{"讓我們一起做出選擇，為身邊的人留下一口乾淨的空氣。"},NarrationStyle.Subtitle,null);((CanvasGroup)Get(ui,"Group")).alpha=1; });
        Case("小地圖", r => Load("MiniMap",r).GetComponentInChildren<MiniMap>(true).ApplyRoundStyle());
        Case("煙霧警示", r => { var ui=Load("ExposureWarningText",r).GetComponentInChildren<ExposureWarning>(true);var text=(TMP_Text)Get(ui,"_warningText");text.enabled=true;text.text="煙霧濃度過高，請盡快消除或遠離煙霧！"; });
        Case("獲得道具說明", r => { var ui=r.AddComponent<ItemAcquiredUI>();Call(ui,"Awake");var item=Asset<HealthItemData>();((TMP_Text)Get(ui,"_title")).text=item.AcquiredTitle;((TMP_Text)Get(ui,"_body")).text=item.InfoText+"\n\n"+item.EducationText;((Image)Get(ui,"_icon")).sprite=item.Icon;((GameObject)((RectTransform)Get(ui,"_panel")).gameObject).SetActive(true); });
        Mini("全家福塗色", "Coloring"); Mini("文字重組", "WordRebuild");
        Mini("金婚相簿擺放", "PhotoAlbum"); Mini("金婚相簿翻頁", "AlbumFlip");
        Case("勝利結算", r => { var ui = Load("C141628/EndScreens_C14C28", r).GetComponentInChildren<ResultUI>(true); ui.ShowResult(new ScoreResult { IsWin=true, Grade="S", Title="清新守護者", RemainingHp=88, TotalScore=1234, ClearTimeSeconds=360 }); });
        Case("失敗結算", r => { var ui = Load("C141628/EndScreens_C14C28", r).GetComponentInChildren<ResultUI>(true); ui.ShowResult(new ScoreResult { IsWin=false, Grade="D", Title="被菸霧吞沒", CanRetryFromPhase3=true }); });
        File.WriteAllText(Output + "/排版檢查.txt", Report.ToString());
        Debug.Log($"RESPONSIVE_REVIEW checked={_checked} issues={_issues}; {Output}/排版檢查.txt");
    }

    [MenuItem("Smokee/U 美術/28 檢查實際畫布縮放")]
    public static void Live()
    {
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
            var s = c.GetComponent<CanvasScaler>();
            Debug.Log($"RESPONSIVE_LIVE {c.name} screen={Screen.width}x{Screen.height} canvas={((RectTransform)c.transform).rect.size} scale={c.scaleFactor:F3} mode={(s?s.screenMatchMode.ToString():"none")}");
        }
    }

    [MenuItem("Smokee/U 美術/29 套用電腦版介面縮放範本")]
    public static void ApplyPrefabs()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("請先停止 Play。");
        var paths=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/_Project/Prefabs/C1826","Assets/_Project/Prefabs/C141628","Assets/_Project/Prefabs/C152917"}).Select(AssetDatabase.GUIDToAssetPath)
            .Concat(new[]{"HUD","DialogueUI","ExposureWarningText","InventoryUI","MiniMap","QteBarUI","BossHealthBar","ResultScreen"}.Select(n=>"Assets/_Project/Prefabs/"+n+".prefab"))
            .Concat(new[]{"Assets/_Project/Resources/UArtSettings.prefab"}).Distinct();
        int saved=0;
        foreach(var path in paths)
        {
            if(!AssetDatabase.LoadAssetAtPath<GameObject>(path))continue;
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed=false;
                foreach(var c in root.GetComponentsInChildren<Canvas>(true))
                {
                    var oldMode=c.renderMode;var oldScaler=c.GetComponent<CanvasScaler>();
                    bool fitted=oldScaler&&oldScaler.uiScaleMode==CanvasScaler.ScaleMode.ScaleWithScreenSize&&oldScaler.referenceResolution==UResponsiveLayout.DesignSize&&oldScaler.screenMatchMode==CanvasScaler.ScreenMatchMode.Expand;
                    UResponsiveLayout.Configure(c);
                    if(oldMode!=c.renderMode || (c.isRootCanvas&&c.renderMode!=RenderMode.WorldSpace&&!fitted))changed=true;
                }
                if(changed){PrefabUtility.SaveAsPrefabAsset(root,path);saved++;Debug.Log("RESPONSIVE_PREFAB "+path);}
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        Debug.Log("RESPONSIVE_PREFABS_SAVED "+saved);
    }

    private static void Mini(string name, string prefab) => Case(name, r => {
        var view = Load("C1826/" + prefab, r).GetComponentInChildren<MiniGameView>(true);
        view.Begin(null);
    });
    private static T Asset<T>() where T : UnityEngine.Object
    {
        string id = AssetDatabase.FindAssets("t:"+typeof(T).Name, new[]{"Assets/_Project"}).First();
        return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id));
    }
    private static GameObject Load(string path, GameObject parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/"+path+".prefab");
        if (!prefab) throw new InvalidOperationException("找不到介面 Prefab："+path);
        var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scene);
        obj.transform.SetParent(parent.transform, false); return obj;
    }
    private static object Get(object obj, string name)
    {
        for(var t=obj.GetType();t!=null;t=t.BaseType) { var f=t.GetField(name,Flags|BindingFlags.DeclaredOnly); if(f!=null)return f.GetValue(obj); }
        throw new MissingFieldException(name);
    }
    private static void Call(object obj, string name) => obj.GetType().GetMethod(name,Flags).Invoke(obj,null);
    private static void Case(string name, Action<GameObject> build, bool menu=false)
    {
        _scene = menu ? EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/MainMenu.unity") : EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("ResponsivePreview"); SceneManager.MoveGameObjectToScene(root,_scene);
            if(menu)foreach(var obj in _scene.GetRootGameObjects())if(obj!=root)obj.transform.SetParent(root.transform,true);
            var camObject = new GameObject("ResponsiveCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(camObject,_scene);
            _camera=camObject.GetComponent<Camera>();_camera.scene=_scene;_camera.transform.position=new Vector3(0,0,-10);_camera.orthographic=true;_camera.nearClipPlane=.1f;_camera.farClipPlane=100;_camera.clearFlags=CameraClearFlags.SolidColor;_camera.backgroundColor=new Color(.24f,.29f,.26f);
            build?.Invoke(root);UArtTheme.Apply(root);
            var canvases=root.GetComponentsInChildren<Canvas>(true).Where(c=>c.isRootCanvas&&c.renderMode!=RenderMode.WorldSpace).ToArray();
            foreach(var canvas in canvases) { var s=canvas.GetComponent<CanvasScaler>(); if(!s||s.screenMatchMode!=CanvasScaler.ScreenMatchMode.Expand)Issue(name+" 畫布未等比例容納 "+canvas.name); if(s)s.enabled=false; canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=_camera;var rect=(RectTransform)canvas.transform;rect.localScale=Vector3.one;rect.position=Vector3.zero;rect.rotation=Quaternion.identity; }
            foreach(var size in new[]{new Vector2(1366,768),new Vector2(1440,900),new Vector2(1920,1080),new Vector2(1024,768),new Vector2(2560,1080)})
            {
                float scale=UResponsiveLayout.FitScale(size);Vector2 logical=size/scale;
                foreach(var canvas in canvases){var rect=(RectTransform)canvas.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=logical;rect.position=Vector3.zero;rect.ForceUpdateRectTransforms();}
                _camera.orthographicSize=logical.y*.5f;_camera.aspect=size.x/size.y;Canvas.ForceUpdateCanvases();
                foreach(var shadow in root.GetComponentsInChildren<UArtPlainText>(true))shadow.Refresh();
                int before=_issues;
                foreach(var g in root.GetComponentsInChildren<Graphic>(false))
                {
                    if(!g.enabled||g.color.a<.01f||g.name.StartsWith("UArtTextShadow")||g.GetComponentInParent<Mask>()||g.GetComponentInParent<RectMask2D>())continue;
                    if(g.GetComponentsInParent<CanvasGroup>().Any(x=>x.alpha<.01f))continue;
                    var c=g.GetComponentInParent<Canvas>();if(!c||!canvases.Contains(c))continue;
                    if(g is TMP_Text text)
                    {
                        if(string.IsNullOrWhiteSpace(text.text))continue;text.ForceMeshUpdate(true,true);
                        if(text.isTextOverflowing)Issue($"{name} {size} 文字超框 {text.name}");
                    }
                    else if(!g.GetComponent<Selectable>())continue;
                    var corners=new Vector3[4];g.rectTransform.GetWorldCorners(corners);
                    if(corners.Any(p=>p.x < -logical.x/2-2 || p.x > logical.x/2+2 || p.y < -logical.y/2-2 || p.y > logical.y/2+2))Issue($"{name} {size} 超出視窗 {g.name}");
                    _checked++;
                }
                Report.AppendLine($"{name} {size.x}×{size.y}：設計區 {logical.x:F0}×{logical.y:F0}，新增疑點 {_issues-before}");
                if(size==new Vector2(1440,900)||menu)Capture(name+"_"+(int)size.x+"x"+(int)size.y,size);
            }
        }
        catch(Exception e){Issue(name+" 預覽例外 "+e);}
        finally{EditorSceneManager.ClosePreviewScene(_scene);_camera=null;}
    }
    private static void Issue(string text){_issues++;Report.AppendLine("需檢查："+text);}
    private static void Capture(string name,Vector2 size)
    {
        var rt=new RenderTexture((int)size.x,(int)size.y,24);Texture2D image=null;var old=RenderTexture.active;
        try{_camera.targetTexture=rt;_camera.Render();RenderTexture.active=rt;image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(Output+"/Previews/"+name+".png",image.EncodeToPNG());}
        finally{_camera.targetTexture=null;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(rt);if(image)UnityEngine.Object.DestroyImmediate(image);}
    }
}
#endif
