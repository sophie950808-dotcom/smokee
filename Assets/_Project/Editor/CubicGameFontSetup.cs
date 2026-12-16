#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
/// <summary>只儲存 C 的主選單、測試場景與 UI 範本；正式場景由共用字型主題在執行時套用。</summary>
public static class CubicGameFontSetup
{
    private const string FontPath="Assets/_Project/UI/Fonts/Cubic_11_Pixel.asset";
    private const string ThemePath="Assets/_Project/Resources/CubicFontTheme.asset";
    private const string MainScene="Assets/_Project/Scenes/MainMenu.unity";
    private const string TestScene="Assets/_Project/Scenes/TestScene_C.unity";
    /// <summary>建立字型主題並替換 C 的儲存引用，不修改 A、B 的場景。</summary>
    [MenuItem("Smokee/全遊戲 Cubic/1 套用共用 Cubic 字型")]
    public static void Setup()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("請先停止 Play。");
        TMP_FontAsset font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if(!font)throw new InvalidOperationException("找不到 Cubic 字型。");
        if(!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))AssetDatabase.CreateFolder("Assets/_Project","Resources");
        var theme=AssetDatabase.LoadAssetAtPath<CubicFontTheme>(ThemePath);
        if(!theme){theme=ScriptableObject.CreateInstance<CubicFontTheme>();AssetDatabase.CreateAsset(theme,ThemePath);}
        theme.PrimaryFont=font;theme.LegacyFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/UI/Fonts/Cubic_11.ttf");EditorUtility.SetDirty(theme);
        // 避免匯入過程選到模型／美術 Prefab，只處理具有 C 所有的 UI 元件之範本。
        int changedPrefabs=0,changedFields=0;
        foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/_Project/Prefabs"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            GameObject asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!OwnedUI(asset))continue;
            GameObject root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                int count=ApplyRoot(root,theme);changedFields+=count;
                if(count>0){PrefabUtility.SaveAsPrefabAsset(root,path);changedPrefabs++;}
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        foreach(string path in new[]{MainScene,TestScene})
        {
            Scene scene=SceneManager.GetSceneByPath(path);bool opened=!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                int count=0;foreach(var root in scene.GetRootGameObjects())count+=ApplyRoot(root,theme);
                if(count>0){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
                changedFields+=count;
            }
            finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[全遊戲 Cubic] 主題已建立，更新 "+changedPrefabs+" 個 C UI 範本、"+changedFields+" 處文字或字型引用。GameScene 由渲染前套用字型，未儲存他組場景。");
        Checks();
    }
    private static bool OwnedUI(GameObject root)
    {
        foreach(MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if(!script)continue;string path=AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(script));
            if(path.StartsWith("Assets/_Project/Scripts/UI/",StringComparison.Ordinal)||path.StartsWith("Assets/_Project/Scripts/MiniGames/",StringComparison.Ordinal))return true;
        }
        return false;
    }
    private static int ApplyRoot(GameObject root,CubicFontTheme theme)
    {
        int count=0;
        foreach(TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if(text.font==theme.PrimaryFont)continue;
            CubicFontThemeRuntime.Apply(text,theme);EditorUtility.SetDirty(text);Record(text);count++;
        }
        foreach(Text text in root.GetComponentsInChildren<Text>(true))
        {
            if(text.font==theme.LegacyFont)continue;
            text.font=theme.LegacyFont;EditorUtility.SetDirty(text);Record(text);count++;
        }
        foreach(MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if(!script||script is TMP_Text)continue;
            string path=AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(script));
            if(!path.StartsWith("Assets/_Project/Scripts/UI/",StringComparison.Ordinal)&&!path.StartsWith("Assets/_Project/Scripts/MiniGames/",StringComparison.Ordinal))continue;
            var so=new SerializedObject(script);var property=so.GetIterator();bool changed=false;
            while(property.Next(true))
            {
                if(property.propertyType==SerializedPropertyType.ObjectReference&&property.objectReferenceValue is TMP_FontAsset&&property.objectReferenceValue!=theme.PrimaryFont)
                {property.objectReferenceValue=theme.PrimaryFont;changed=true;count++;}
            }
            if(changed){so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(script);Record(script);}
        }
        return count;
    }
    private static void Record(UnityEngine.Object value)
    {if(PrefabUtility.IsPartOfPrefabInstance(value))PrefabUtility.RecordPrefabInstancePropertyModifications(value);}
    /// <summary>使用獨立測試物件確認正式場景文字套用及版面保留，不進入 Play。</summary>
    [MenuItem("Smokee/全遊戲 Cubic/2 檢查全遊戲字型")]
    public static void Checks()
    {
        var report=new StringBuilder();int count=0;
        Action<bool,string> check=(ok,text)=>{count++;report.AppendLine((ok?"PASS ":"FAIL ")+text);};
        var theme=Resources.Load<CubicFontTheme>("CubicFontTheme");check(theme&&theme.PrimaryFont&&theme.LegacyFont,"Resources 可載入 Cubic 主題與原始字型");
        foreach(string path in new[]{MainScene,TestScene})
        {
            Scene scene=SceneManager.GetSceneByPath(path);bool opened=!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try{foreach(var root in scene.GetRootGameObjects())foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))check(text.font==theme.PrimaryFont,path+"／"+text.name);}
            finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
        }
        foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/_Project/Prefabs"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!OwnedUI(root))continue;
            foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))check(text.font==theme.PrimaryFont,path+"／"+text.name);
        }
        var sample=new GameObject("CubicThemeCheck",typeof(RectTransform),typeof(TextMeshProUGUI));
        try
        {
            var text=sample.GetComponent<TMP_Text>();text.text="ㄨㄥㄙ ♪ 毋袂佇咧阮囡仔祤";text.fontSize=44;text.alignment=TextAlignmentOptions.TopLeft;
            text.rectTransform.sizeDelta=new Vector2(1120,180);CubicFontThemeRuntime.Apply(text,theme);
            check(text.font==theme.PrimaryFont&&text.fontSize==44&&text.alignment==TextAlignmentOptions.TopLeft&&text.rectTransform.sizeDelta==new Vector2(1120,180),"字型替換保留字級、對齊與尺寸");
            check(theme.PrimaryFont.HasCharacters(text.text,out uint[] missing,true,true),"特殊字元備援完整");
            var generated=CUIBuilder.Text(sample.transform,"NewText",new Vector2(600,100),Vector2.zero,"新出現的文字",36,null);
            check(generated.font==theme.PrimaryFont,"執行時 UI 建立工具優先使用 Cubic");
        }
        finally{UnityEngine.Object.DestroyImmediate(sample);}
        File.WriteAllText("/tmp/CubicGameFont-checks.txt",report.ToString());
        if(report.ToString().Contains("FAIL "))Debug.LogError("[全遊戲 Cubic] 檢查發現問題，詳見 /tmp/CubicGameFont-checks.txt\n"+report);
        else Debug.Log("[全遊戲 Cubic] "+count+" 項編輯模式檢查完成；仍需 Play 確認正式 GameScene 執行中與換場後文字。");
    }
}
#endif
