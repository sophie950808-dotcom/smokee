#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
/// <summary>C15、C29、C17 的字型、文案與畫面建立工具。</summary>
public static class C152917Setup
{
    private const string FolderPath="Assets/_Project/Prefabs/C152917";
    private const string TestScene="Assets/_Project/Scenes/TestScene_C.unity";
    private const string MainScene="Assets/_Project/Scenes/MainMenu.unity";
    private const string DataPath="Assets/_Project/ScriptableObjects/C152917/HealthInfo_C17.asset";
    private const string FontPath="Assets/_Project/UI/Fonts/Cubic_11_Pixel.asset";
    private const string FallbackPath="Assets/_Project/UI/Fonts/C15_Noto_Bitmap.asset";
    private const string Samples="ㄅㄆㄇㄈㄉㄊㄋㄌㄍㄎㄏㄐㄑㄒㄓㄔㄕㄖㄗㄘㄙㄧㄨㄩㄚㄛㄜㄝㄞㄟㄠㄡㄢㄣㄤㄥㄦˊˇˋ˙♪ 毋袂佇咧阮囡仔媠祤";
    /// <summary>建立三項功能及 C 測試場景、主選單入口，不修改正式 GameScene。</summary>
    [MenuItem("Smokee/C15 C29 C17/1 建立字型文案設定與衛教頁")]
    public static void Setup()
    {
        Scene scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode||scene.path!=TestScene)throw new InvalidOperationException("請停止 Play 並開啟 TestScene_C。");
        Folder(FolderPath);Folder("Assets/_Project/ScriptableObjects/C152917");
        HealthInfoData data=CreateData(); UpdateCopy();
        TMP_FontAsset font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if(!font)throw new InvalidOperationException("缺少 Cubic 字型。");
        ConfigureFont(font);
        var root=Array.Find(scene.GetRootGameObjects(),x=>x.name=="C152917_SettingsAndInformation");
        if(!root)root=new GameObject("C152917_SettingsAndInformation");
        var settings=Get<SettingsUI>(root,"Settings"); Set(settings,"_font",font);settings.EnsureView();settings.Close();
        var info=Get<HealthInfoUI>(root,"HealthInformation");Set(info,"_font",font);Set(info,"_data",data);info.EnsureView();info.Close();
        var pause=Get<PauseMenuUI>(root,"PauseMenu");Set(pause,"_font",font);Set(pause,"_settings",settings);Set(pause,"_information",info);pause.EnsureView();
        SetRootInactive(pause);
        foreach(Component component in root.GetComponentsInChildren<Component>(true))EditorUtility.SetDirty(component);
        PrefabUtility.SaveAsPrefabAsset(root,FolderPath+"/SettingsAndInformation_C152917.prefab");
        SaveView(settings.gameObject,FolderPath+"/SettingsUI_C29.prefab");SaveView(info.gameObject,FolderPath+"/HealthInfoUI_C17.prefab");
        var preview=Find<C15TextPreview>(scene);
        if(!preview)preview=new GameObject("C15_TextPreview").AddComponent<C15TextPreview>();
        Set(preview,"_font",font);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        ConfigureMainMenu();
        AssetDatabase.SaveAssets();Checks();
        Debug.Log("[C15 C29 C17] 已建立 C 測試及主選單設定／衛教入口。正式場景由 B 接入 SettingsAndInformation_C152917，避免重複暫停選單。");
    }
    private static HealthInfoData CreateData()
    {
        var data=AssetDatabase.LoadAssetAtPath<HealthInfoData>(DataPath);
        if(data)return data;
        data=ScriptableObject.CreateInstance<HealthInfoData>();
        data.Pages=new[]{
            Page("二手菸：通風不能消除風險","二手菸暴露沒有安全劑量，短暫接觸也可能造成健康危害。\n\n在室內開窗、吹電風扇、使用空調或空氣清淨設備，都不能消除二手菸暴露。\n\n避免在室內及他人身旁吸菸，支持無菸環境。", "只要在通風處抽菸就不會有二手菸的問題嗎？","https://www.hpa.gov.tw/Pages/Detail.aspx?nodeid=127&pid=17423"),
            Page("三手菸：菸熄了，污染仍可能留下","三手菸是菸熄滅後仍殘留在環境中的有害污染物質。\n\n污染可能附著在衣物、家具及牆面等表面。看不到煙霧，不代表污染已經消失。\n\n保護家人，從不在家中吸菸與尋求戒菸協助開始。","家庭二手菸暴露率攀升逾3成5 戒菸護家人遠離菸危害","https://www.hpa.gov.tw/Pages/Detail.aspx?nodeid=5020&pid=20233"),
            Page("戒菸藥物的真實用途",CHealthCopy.ItemEducation[0]+"\n\n"+CHealthCopy.ItemEducation[1]+"\n\n"+CHealthCopy.ItemEducation[2],CHealthCopy.MedicineSourceTitle,CHealthCopy.MedicineSource),
            Page("遊戲效果與真實用藥","本遊戲使用三種戒菸輔助藥物的名稱作為道具。\n\n"+CHealthCopy.GameDisclaimer+"\n\n真實戒菸藥物不能當作二手菸防護用品。\n\n"+CHealthCopy.Directions,CHealthCopy.MedicineSourceTitle,CHealthCopy.MedicineSource),
            Page("想戒菸，可以尋求協助","戒菸不必獨自硬撐，可向醫療院所、社區藥局或戒菸專線尋求協助。\n\n免費戒菸專線：0800-636363\n\n戒菸未成功一次，不代表以後無法成功。尋求專業支持，一起調整適合自己的方法。","國民健康署：我想戒菸，哪裡可以提供戒菸服務？","https://www.hpa.gov.tw/Pages/Detail.aspx?nodeid=1812&pid=10192")
        };
        AssetDatabase.CreateAsset(data,DataPath);return data;
    }
    private static HealthInfoData.Page Page(string title,string body,string source,string url)=>new HealthInfoData.Page{Title=title,Body=body,SourceTitle=source,SourceUrl=url};
    private static void UpdateCopy()
    {
        foreach(string guid in AssetDatabase.FindAssets("t:HealthItemData",new[]{"Assets/_Project/ScriptableObjects"}))
        {
            var item=AssetDatabase.LoadAssetAtPath<HealthItemData>(AssetDatabase.GUIDToAssetPath(guid));
            int index=item.Type==ItemType.NicotinePatch?0:item.Type==ItemType.NicotineGum?1:item.Type==ItemType.NicotineSpray?2:-1;
            if(index<0)continue;
            item.EducationText=CHealthCopy.ItemEducation[index];item.ShowPhase3Note=index<2;
            item.AcquiredTitle="獲得新道具！"+item.DisplayName+" × 1";EditorUtility.SetDirty(item);
        }
        foreach(string guid in AssetDatabase.FindAssets("t:DynamicHintData",new[]{"Assets/_Project/ScriptableObjects"}))
        {
            var hint=AssetDatabase.LoadAssetAtPath<DynamicHintData>(AssetDatabase.GUIDToAssetPath(guid));
            if((int)hint.Id>=0&&(int)hint.Id<CHealthCopy.Hints.Length){hint.Text=CHealthCopy.Hints[(int)hint.Id];EditorUtility.SetDirty(hint);}
        }
        // 保留 85 句的編號、條件與數量，僅精確化 E02 衛教敘述。
        var ambient=AssetDatabase.LoadAssetAtPath<AmbientDialogueDatabase>(C27AmbientDialogueData.DatabasePath);
        if(ambient){foreach(var entry in ambient.Entries)if(entry.Id=="E02")entry.Text="開窗或吹電風扇，也不能消除二手菸的危害。";EditorUtility.SetDirty(ambient);}
    }
    private static string Corpus()
    {
        var corpus=new StringBuilder(Samples);
        foreach(string guid in AssetDatabase.FindAssets("t:ScriptableObject",new[]{"Assets/_Project/ScriptableObjects"}))
        {
            var obj=AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));if(!obj)continue;
            var property=new SerializedObject(obj).GetIterator();
            while(property.Next(true))if(property.propertyType==SerializedPropertyType.String&&!property.name.StartsWith("m_"))corpus.Append(property.stringValue);
        }
        var unique=new HashSet<string>();var result=new StringBuilder();string all=corpus.ToString();
        for(int i=0;i<all.Length;i++)
        {
            if(char.IsControl(all[i]))continue;
            int length=char.IsHighSurrogate(all[i])&&i+1<all.Length&&char.IsLowSurrogate(all[i+1])?2:1;
            string scalar=all.Substring(i,length);if(unique.Add(scalar))result.Append(scalar);i+=length-1;
        }
        return result.ToString();
    }
    private static void ConfigureFont(TMP_FontAsset font)
    {
        var fallback=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackPath);
        if(!fallback)
        {
            Font source=AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/UI/Fonts/NotoSansTC-VariableFont_wght.ttf");
            fallback=TMP_FontAsset.CreateFontAsset(source,44,2,GlyphRenderMode.RASTER_HINTED,2048,2048,AtlasPopulationMode.Dynamic,true);
            fallback.name="C15_Noto_Bitmap";AssetDatabase.CreateAsset(fallback,FallbackPath);AssetDatabase.AddObjectToAsset(fallback.material,fallback);
        }
        if(font.fallbackFontAssetTable==null)font.fallbackFontAssetTable=new List<TMP_FontAsset>();
        font.fallbackFontAssetTable.Remove(fallback);font.fallbackFontAssetTable.Insert(0,fallback);
        // ✦ 為裝飾符號；以 Cubic 已有的實心星號字形備援，保留台詞原文。
        font.TryAddCharacters("★",out string starMissing);
        if(!font.HasCharacter(0x2726) && font.characterLookupTable.TryGetValue(0x2605,out TMP_Character star))
        {
            font.characterTable.Add(new TMP_Character(0x2726,font,star.glyph));
            font.ReadFontAssetDefinition();
        }
        font.TryAddCharacters(Corpus(),out string missing);fallback.TryAddCharacters(missing??"",out string unresolved);
        foreach(var asset in new[]{font,fallback})
        {
            foreach(Texture2D atlas in asset.atlasTextures)
            {
                if(!atlas)continue;atlas.filterMode=FilterMode.Point;
                if(!AssetDatabase.Contains(atlas))AssetDatabase.AddObjectToAsset(atlas,asset);EditorUtility.SetDirty(atlas);
            }
            EditorUtility.SetDirty(asset);
        }
    }
    private static void ConfigureMainMenu()
    {
        Scene main=SceneManager.GetSceneByPath(MainScene);bool opened=!main.isLoaded;
        if(opened)main=EditorSceneManager.OpenScene(MainScene,OpenSceneMode.Additive);
        try
        {
            SettingsUI settings=Find<SettingsUI>(main); HealthInfoUI info=Find<HealthInfoUI>(main);
            if(!settings)settings=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FolderPath+"/SettingsUI_C29.prefab"),main)).GetComponent<SettingsUI>();
            if(!info)info=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FolderPath+"/HealthInfoUI_C17.prefab"),main)).GetComponent<HealthInfoUI>();
            Set(Find<MenuUI>(main),"settingsUI",settings);Set(Find<InfoPage>(main),"informationUI",info);
            EditorSceneManager.MarkSceneDirty(main);EditorSceneManager.SaveScene(main);
        }
        finally{if(opened)EditorSceneManager.CloseScene(main,true);}
    }
    private static void SaveView(GameObject root,string path){PrefabUtility.SaveAsPrefabAsset(root,path);}
    private static T Get<T>(GameObject root,string name) where T:Component
    {
        var item=root.GetComponentInChildren<T>(true);if(item)return item;
        var go=new GameObject(name);go.transform.SetParent(root.transform,false);return go.AddComponent<T>();
    }
    private static T Find<T>(Scene scene)where T:Component
    {foreach(var root in scene.GetRootGameObjects()){var item=root.GetComponentInChildren<T>(true);if(item)return item;}return null;}
    private static void Set(UnityEngine.Object target,string name,UnityEngine.Object value)
    {var so=new SerializedObject(target);so.FindProperty(name).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(target);}
    private static void SetRootInactive(Component component)
    {var so=new SerializedObject(component);((GameObject)so.FindProperty("_root").objectReferenceValue).SetActive(false);}
    private static void Folder(string path)
    {if(AssetDatabase.IsValidFolder(path))return;int i=path.LastIndexOf('/');Folder(path.Substring(0,i));AssetDatabase.CreateFolder(path.Substring(0,i),path.Substring(i+1));}
    /// <summary>檢查字元覆蓋、文案版面與資料接線；不寫入玩家設定。</summary>
    [MenuItem("Smokee/C15 C29 C17/2 檢查特殊字元文案與接線")]
    public static void Checks()
    {
        var report=new StringBuilder();int count=0;
        Action<bool,string> check=(ok,name)=>{count++;report.AppendLine((ok?"PASS ":"FAIL ")+name);};
        TMP_FontAsset font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        bool supported=font.HasCharacters(Corpus(),out uint[] missing,true,true);
        check(supported,"所有目前資料與注音台語音符樣本有字形"+(supported?"":"："+string.Join(",",missing.Select(x=>"U+"+x.ToString("X")))));
        float volume=GameSettings.MasterVolume,shake=GameSettings.CameraShakeIntensity;
        GameObject root=PrefabUtility.LoadPrefabContents(FolderPath+"/SettingsAndInformation_C152917.prefab");
        try
        {
            var settings=root.GetComponentInChildren<SettingsUI>(true);settings.Show();
            var so=new SerializedObject(settings);
            Slider volumeSlider=so.FindProperty("_volume").objectReferenceValue as Slider;
            Slider shakeSlider=so.FindProperty("_shake").objectReferenceValue as Slider;
            check(settings.IsShowing&&Mathf.Approximately(volumeSlider.value,volume)&&Mathf.Approximately(shakeSlider.value,shake),"設定開啟時讀取 GameSettings");
            check(volumeSlider.minValue==0&&volumeSlider.maxValue==1&&shakeSlider.minValue==0&&shakeSlider.maxValue==1,"兩項滑桿範圍 0–1");
            settings.Close();check(!settings.IsShowing,"關閉設定");
            var info=root.GetComponentInChildren<HealthInfoUI>(true);info.Show();
            var data=AssetDatabase.LoadAssetAtPath<HealthInfoData>(DataPath);
            var infoSo=new SerializedObject(info);
            TMP_Text body=infoSo.FindProperty("_body").objectReferenceValue as TMP_Text;
            for(int i=0;i<data.Pages.Length;i++)
            {
                info.ShowPage(i);Canvas.ForceUpdateCanvases();
                check(body.text==data.Pages[i].Body,"衛教內容頁 "+(i+1));
                check(body.GetPreferredValues(body.text,body.rectTransform.rect.width,Mathf.Infinity).y<=body.rectTransform.rect.height+1,"衛教內文不超高 "+(i+1));
                check(data.Pages[i].SourceUrl.StartsWith("https://")&&!string.IsNullOrEmpty(data.Pages[i].SourceTitle),"衛教來源 "+(i+1));
                CubicTestTypography.Apply(body);
                check(body.alignment==TextAlignmentOptions.TopLeft,"C 測試排版保留衛教內文靠左 "+(i+1));
            }
            info.ShowPage(-1);check(body.text==data.Pages[0].Body,"衛教頁碼下限");
            info.ShowPage(999);check(body.text==data.Pages[data.Pages.Length-1].Body,"衛教頁碼上限");
            info.Close();check(!info.IsShowing,"關閉衛教頁");
            var pause=root.GetComponentInChildren<PauseMenuUI>(true);var pauseSo=new SerializedObject(pause);
            check(pauseSo.FindProperty("_settings").objectReferenceValue==settings&&pauseSo.FindProperty("_information").objectReferenceValue==info,"暫停入口引用同組設定與衛教頁");
            foreach(var button in root.GetComponentsInChildren<Button>(true))
            {
                var label=button.GetComponentInChildren<TMP_Text>(true);if(!label)continue;
                Vector2 preferred=label.GetPreferredValues(label.text,Mathf.Infinity,Mathf.Infinity);
                check(preferred.x<=label.rectTransform.rect.width+1&&preferred.y<=label.rectTransform.rect.height+1,"按鈕單行顯示 "+button.name);
            }
            foreach(var transform in root.GetComponentsInChildren<Transform>(true))
                check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject)==0,"無遺失腳本 "+transform.name);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        check(Mathf.Approximately(GameSettings.MasterVolume,volume)&&Mathf.Approximately(GameSettings.CameraShakeIntensity,shake),"預覽檢查未改玩家設定");
        foreach(string guid in AssetDatabase.FindAssets("t:HealthItemData",new[]{"Assets/_Project/ScriptableObjects"}))
        {
            var item=AssetDatabase.LoadAssetAtPath<HealthItemData>(AssetDatabase.GUIDToAssetPath(guid));
            string text=CHealthCopy.AcquiredBody(item.EducationText,item.ShowPhase3Note);
            var go=new GameObject("Measure",typeof(RectTransform),typeof(TextMeshProUGUI));
            try
            {
                var label=go.GetComponent<TMP_Text>();label.font=font;label.fontSize=36;label.lineSpacing=4;label.paragraphSpacing=8;
                check(label.GetPreferredValues(text,1460,Mathf.Infinity).y<=400,"道具取得說明不超框 "+item.name);
                check(!item.EducationText.Contains("回血")&&!item.EducationText.Contains("清除煙霧"),"真實藥效與遊戲效果分開 "+item.name);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        Scene main=SceneManager.GetSceneByPath(MainScene);bool opened=!main.isLoaded;
        if(opened)main=EditorSceneManager.OpenScene(MainScene,OpenSceneMode.Additive);
        try
        {
            check(new SerializedObject(Find<MenuUI>(main)).FindProperty("settingsUI").objectReferenceValue,"主選單設定接線");
            check(new SerializedObject(Find<InfoPage>(main)).FindProperty("informationUI").objectReferenceValue,"主選單衛教接線");
        }
        finally{if(opened)EditorSceneManager.CloseScene(main,true);}
        File.WriteAllText("/tmp/C152917-checks.txt",report.ToString());
        if(report.ToString().Contains("FAIL "))Debug.LogError("[C15 C29 C17] 檢查發現問題：\n"+report);
        else Debug.Log("[C15 C29 C17] "+count+" 項編輯模式檢查完成；請 Play 實測滑桿、暫停返回與字元顯示。");
    }
    /// <summary>預覽設定，僅讀取設定值。</summary>
    [MenuItem("Smokee/C15 C29 C17/3 預覽設定")]
    public static void SettingsPreview(){Find<SettingsUI>(SceneManager.GetActiveScene()).Show();}
    /// <summary>預覽衛教首頁。</summary>
    [MenuItem("Smokee/C15 C29 C17/4 預覽衛教頁")]
    public static void InformationPreview(){Find<HealthInfoUI>(SceneManager.GetActiveScene()).Show();}
    /// <summary>預覽注音台語音符。</summary>
    [MenuItem("Smokee/C15 C29 C17/5 預覽特殊字元")]
    public static void TextPreview(){Find<C15TextPreview>(SceneManager.GetActiveScene()).Show();}
    /// <summary>關閉這三項功能的編輯模式預覽。</summary>
    [MenuItem("Smokee/C15 C29 C17/6 關閉預覽")]
    public static void ClosePreview()
    {
        Scene scene=SceneManager.GetActiveScene();Find<SettingsUI>(scene).Close();Find<HealthInfoUI>(scene).Close();
        var preview=Find<C15TextPreview>(scene);if(preview)preview.Close();
    }
}
#endif
