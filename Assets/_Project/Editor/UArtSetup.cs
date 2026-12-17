#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
/// <summary>U01–U54 正式素材匯入、C 所屬視窗套用及編輯模式預覽。</summary>
public static class UArtSetup
{
    public const string ArtPath="Assets/_Project/Resources/UArt";
    private const string Export="/Users/shary/Documents/ChatGPT/Unity/U_All_Art_v1";
    [MenuItem("Smokee/U 美術/1 套用完整 UI 美術")]
    public static void Setup()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("請先停止遊戲。");
        UArtAssetMaker.Build();AssetDatabase.Refresh();
        UArtPortraitCapture.Capture();
        foreach(string path in Directory.GetFiles(ArtPath,"*.png"))
        {
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;if(!importer)continue;
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=2048;importer.spritePixelsPerUnit=Path.GetFileName(path).StartsWith("button-")||Path.GetFileName(path).StartsWith("smoke-word")?200:100;
            string name=Path.GetFileNameWithoutExtension(path);importer.spriteBorder=name.StartsWith("panel")||name=="phone"?new Vector4(34,34,34,34):name=="health-tube"||name=="health-glass"?new Vector4(32,28,32,28):name=="jigsaw-card"?Vector4.zero:name=="flat-panel"||name=="word-card"?new Vector4(20,20,20,20):name.StartsWith("button-")?new Vector4(92,64,92,64):name=="smoke-word"?new Vector4(40,40,40,40):Vector4.zero;importer.SaveAndReimport();
        }
        foreach(string guid in AssetDatabase.FindAssets("t:HealthItemData",new[]{"Assets/_Project"}))
        {string path=AssetDatabase.GUIDToAssetPath(guid);var data=AssetDatabase.LoadAssetAtPath<HealthItemData>(path);data.Icon=UArtTheme.Art(data.Type==ItemType.NicotinePatch?"patch":data.Type==ItemType.NicotineGum?"gum":"spray");EditorUtility.SetDirty(data);}
        foreach(string guid in AssetDatabase.FindAssets("t:MiniGameSettings",new[]{"Assets/_Project"}))
        {var settings=AssetDatabase.LoadAssetAtPath<MiniGameSettings>(AssetDatabase.GUIDToAssetPath(guid));settings.LineArt=AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath+"/family-line.png");settings.ColorArt=AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath+"/family-color.png");settings.FinishCoverage=1f;settings.Palette=new[]{new Color32(210,83,76,255),new Color32(225,142,65,255),new Color32(235,195,67,255),new Color32(104,158,94,255),new Color32(86,151,198,255),new Color32(159,117,183,255)}.Select(c=>(Color)c).ToArray();foreach(var photo in settings.Photos)photo.Art=UArtTheme.Art("album-"+photo.Year);EditorUtility.SetDirty(settings);}
        UpgradeResultPrefab();
        string[] prefabRoots={"Assets/_Project/Prefabs/C141628","Assets/_Project/Prefabs/C152917","Assets/_Project/Prefabs/C1826","Assets/_Project/Prefabs/C27"};
        var paths=prefabRoots.Where(AssetDatabase.IsValidFolder).SelectMany(folder=>AssetDatabase.FindAssets("t:Prefab",new[]{folder})).Select(AssetDatabase.GUIDToAssetPath).Concat(new[]{"HUD","DialogueUI","ExposureWarningText","InventoryUI","MiniMap","QteBarUI","BossHealthBar","ResultScreen"}.Select(n=>"Assets/_Project/Prefabs/"+n+".prefab")).Distinct();
        int count=0;foreach(string path in paths){if(!File.Exists(path))continue;var root=PrefabUtility.LoadPrefabContents(path);try{ApplyRoot(root);PrefabUtility.SaveAsPrefabAsset(root,path);count++;}finally{PrefabUtility.UnloadPrefabContents(root);}}
        var settingsSource=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/C152917/SettingsAndInformation_C152917.prefab");
        if(settingsSource){var bundle=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(settingsSource));try{ApplyRoot(bundle);PrefabUtility.SaveAsPrefabAsset(bundle,"Assets/_Project/Resources/UArtSettings.prefab");}finally{PrefabUtility.UnloadPrefabContents(bundle);}}
        AssetDatabase.SaveAssets();
        var original=EditorSceneManager.GetSceneManagerSetup();
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        try
        {
            foreach(string name in new[]{"MainMenu","TestScene_C"})
            {
                var scene=EditorSceneManager.OpenScene("Assets/_Project/Scenes/"+name+".unity",OpenSceneMode.Single);
                foreach(var root in scene.GetRootGameObjects())ApplyRoot(root);
                if(name=="MainMenu")SetupMenu(scene);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
        }
        finally{EditorSceneManager.RestoreSceneManagerSetup(original);}
        Debug.Log("U_ART_SETUP_COMPLETE: "+count+" 個 C UI Prefab、MainMenu、TestScene_C 已套用。GameScene 透過執行時共用主題套用，未儲存 B 的場景。");
        Validate();RenderPreviews();
    }
    private static void UpgradeResultPrefab()
    {
        const string path="Assets/_Project/Prefabs/ResultScreen.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var result=root.GetComponentInChildren<ResultUI>(true);if(!result)return;
            var so=new SerializedObject(result);if(so.FindProperty("_gradeText").objectReferenceValue)return;
            var credit=root.GetComponentInChildren<CreditUI>(true);
            if(!credit){var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/C141628/CreditUI_C28.prefab");var child=PrefabUtility.InstantiatePrefab(prefab,root.transform) as GameObject;credit=child.GetComponentInChildren<CreditUI>(true);}
            var method=typeof(C141628Setup).GetMethod("BuildResult",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            method.Invoke(null,new object[]{result,credit,CubicFontThemeRuntime.Resolve(null)});
            ApplyRoot(root);PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    private static void ApplyRoot(GameObject root)
    {
        foreach(var preview in root.GetComponentsInChildren<CubicFontPreview>(true)){var so=new SerializedObject(preview);so.FindProperty("_readableLayout").boolValue=false;so.ApplyModifiedPropertiesWithoutUndo();}
        foreach(var dialogue in root.GetComponentsInChildren<DialogueUI>(true))dialogue.ApplyPaperLayout();
        UArtTheme.Apply(root);
        foreach(var qte in root.GetComponentsInChildren<QteBarUI>(true))qte.ApplyKeyStyle();
        foreach(var pause in root.GetComponentsInChildren<PauseMenuUI>(true))pause.EnsureView();
        foreach(var hud in root.GetComponentsInChildren<HUD>(true))hud.ApplyLightLayout();
        foreach(var map in root.GetComponentsInChildren<MiniMap>(true))map.ApplyRoundStyle();
        foreach(var credit in root.GetComponentsInChildren<CreditUI>(true))credit.ApplyReadableLayout();
        foreach(var health in root.GetComponentsInChildren<HealthInfoUI>(true))health.ApplyReadableLayout();
        foreach(var bubble in root.GetComponentsInChildren<AmbientDialogueBubble>(true))
        {
            var so=new SerializedObject(bubble);var panel=so.FindProperty("_panel").objectReferenceValue as RectTransform;var label=so.FindProperty("_text").objectReferenceValue as TMP_Text;
            if(panel){var image=panel.GetComponent<Image>();if(image){image.sprite=UArtTheme.Art("panel");image.type=Image.Type.Sliced;image.color=Color.white;}}
            if(label){label.fontSize=24;label.enableAutoSizing=false;label.color=UArtTheme.Ink;label.alignment=TextAlignmentOptions.Center;}
            bubble.ApplyRoomyLayout();
        }
    }
    private static void SetupMenu(Scene scene)
    {
        var menu=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MenuUI>(true)).FirstOrDefault();if(!menu)return;
        var buttons=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Button>(true)).Where(b=>b.gameObject.activeInHierarchy&&!b.GetComponentInParent<SettingsUI>(true)&&!b.GetComponentInParent<HealthInfoUI>(true)&&!b.GetComponentInParent<CreditUI>(true)&&b.GetComponentInParent<Canvas>()&&b.GetComponentInParent<Canvas>().sortingOrder<500).ToArray();
        Canvas canvas=buttons.Length>0?buttons[0].GetComponentInParent<Canvas>():menu.GetComponentInParent<Canvas>();if(!canvas)return;
        var scaler=canvas.GetComponent<CanvasScaler>();if(scaler){scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;}
        var backdrop=UArtTheme.Background(canvas.transform,"menu-world");if(!backdrop.GetComponent<UMenuBackdropMotion>())backdrop.gameObject.AddComponent<UMenuBackdropMotion>();backdrop.color=new Color(.88f,.9f,.86f,1);var wash=canvas.transform.Find("UArtMenuWash");if(!wash){var veil=CUIBuilder.Image(canvas.transform,"UArtMenuWash",new Vector2(1920,1080),Vector2.zero,new Color(.96f,.92f,.82f,.2f));veil.raycastTarget=false;veil.transform.SetSiblingIndex(1);}
        var old=canvas.transform.Find("UArtLogo");var logo=old?old.GetComponent<Image>():CUIBuilder.Image(canvas.transform,"UArtLogo",new Vector2(900,450),new Vector2(0,245),Color.white);logo.sprite=UArtTheme.Art("logo");logo.preserveAspect=true;logo.rectTransform.anchoredPosition=new Vector2(0,265);logo.rectTransform.sizeDelta=new Vector2(900,450);logo.raycastTarget=false;if(!logo.GetComponent<UArtLogoBreath>())logo.gameObject.AddComponent<UArtLogoBreath>();
        foreach(var text in canvas.GetComponentsInChildren<TMP_Text>(true))if(!text.GetComponentInParent<Button>()&&(text.text.Contains("菸菸")||text.text.Contains("煙煙")))text.gameObject.SetActive(false);
        foreach(var text in canvas.GetComponentsInChildren<Text>(true))if(!text.GetComponentInParent<Button>()&&(text.text.Contains("菸菸")||text.text.Contains("煙煙")))text.gameObject.SetActive(false);
        int index=0;foreach(var button in buttons){var r=button.transform as RectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(560,112);r.anchoredPosition=new Vector2(0,-35-index*115);index++;UArtTheme.StyleButton(button);}
    }
    [MenuItem("Smokee/U 美術/2 檢查素材與字型")]
    public static void Validate()
    {
        int errors=0;string[] assets={"logo","menu-bg","win-bg","lose-bg","button-normal","button-hover","button-pressed","button-disabled","panel","panel-orange","panel-green","panel-gray","phone","tail","ring","selected","patch","gum","spray","player","monster","room","chest","smoker","snuffed","help","reward","success","failure","warning","smoke-word","grade-S","grade-A","grade-B","grade-C","grade-D","album-1975","album-1976","album-2005","family-color","family-line"};
        foreach(string name in assets)if(!UArtTheme.Art(name)){Debug.LogError("U_ART 缺少素材 "+name);errors++;}
        foreach(string guid in AssetDatabase.FindAssets("t:MiniGameSettings",new[]{"Assets/_Project"})){var s=AssetDatabase.LoadAssetAtPath<MiniGameSettings>(AssetDatabase.GUIDToAssetPath(guid));if(!s.LineArt||!s.ColorArt||s.Photos.Any(p=>!p.Art)){Debug.LogError("U_ART 小遊戲素材未接完整 "+s.name);errors++;}}
        float Contrast(Color a,Color b){float L(Color c){float V(float v)=>v<=.04045f?v/12.92f:Mathf.Pow((v+.055f)/1.055f,2.4f);return .2126f*V(c.r)+.7152f*V(c.g)+.0722f*V(c.b);}float x=L(a),y=L(b);return (Mathf.Max(x,y)+.05f)/(Mathf.Min(x,y)+.05f);}
        string report="U_ART_ASSET_CHECK: "+assets.Length+" 素材；缺漏 "+errors+"；深褐字/米白底對比 "+Contrast(UArtTheme.Ink,UArtTheme.Paper).ToString("0.00")+":1；深褐字/橘底 "+Contrast(UArtTheme.Ink,UArtTheme.Orange).ToString("0.00")+":1。\n這是編輯模式素材與接線檢查，尚未驗證 Play 流程。";
        Directory.CreateDirectory(Export);File.WriteAllText(Export+"/Unity檢查結果.txt",report);Debug.Log(report);
    }
    [MenuItem("Smokee/U 美術/3 輸出美術預覽")]
    public static void RenderPreviews(){UArtPreviewRenderer.Render(Export);}
}
#endif
