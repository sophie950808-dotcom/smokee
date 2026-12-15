#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>匯入本機 Cubic，建立像素字型，僅套用到 C 的測試場景實例。</summary>
public static class CubicFontPreviewSetup
{
    private const string TestScene = "Assets/_Project/Scenes/TestScene_C.unity";
    private const string SourcePath = "Assets/_Project/UI/Fonts/Cubic_11.ttf";
    private const string FontPath = "Assets/_Project/UI/Fonts/Cubic_11_Pixel.asset";
    private const string RootName = "C_CubicFontPreview";

    /// <summary>只替換 TestScene_C 的文字並提供執行期間補套用；可使用 Undo 還原場景操作。</summary>
    [MenuItem("Smokee/C 字型預覽/套用 Cubic 到 TestScene_C")]
    public static void Apply()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != TestScene)
        {
            EditorUtility.DisplayDialog("Cubic", "請停止 Play 並開啟 TestScene_C，再執行。", "知道了");
            return;
        }
        if (!File.Exists(SourcePath))
        {
            string localPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library/Fonts/Cubic_11.ttf");
            if (!File.Exists(localPath))
            {
                EditorUtility.DisplayDialog("Cubic", "找不到 Cubic_11.ttf；請將原始字型匯入 Assets/_Project/UI/Fonts。", "知道了");
                return;
            }
            File.Copy(localPath, SourcePath, false);
            AssetDatabase.ImportAsset(SourcePath, ImportAssetOptions.ForceSynchronousImport);
        }
        Font source = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
        if (!source) throw new InvalidOperationException("[Cubic] 原始字型匯入失敗，尚未替換文字。");
        var labels = new List<TMP_Text>();
        var legacy = new List<Text>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            labels.AddRange(root.GetComponentsInChildren<TMP_Text>(true));
            legacy.AddRange(root.GetComponentsInChildren<Text>(true));
        }
        var characters = new StringBuilder();
        for (int i = 32; i < 127; i++) characters.Append((char)i);
        foreach (TMP_Text label in labels) characters.Append(label.text);
        var data = AssetDatabase.LoadAssetAtPath<AmbientDialogueDatabase>(C27AmbientDialogueData.DatabasePath);
        if (data && data.Entries != null)
            foreach (var entry in data.Entries)
                if (entry != null) characters.Append(entry.Text);

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (!font)
        {
            // Cubic 以 11 像素設計；用整數倍 22 點取樣與 Point 過濾保留方格邊緣。
            font = TMP_FontAsset.CreateFontAsset(source, 22, 2, GlyphRenderMode.RASTER_HINTED,
                2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (!font) throw new InvalidOperationException("[Cubic] 字型圖集建立失敗，尚未替換文字。");
            font.name = "Cubic_11_Pixel";
            font.material.name = font.name + " Material";
            AssetDatabase.CreateAsset(font, FontPath);
            AssetDatabase.AddObjectToAsset(font.material, font);
        }
        font.TryAddCharacters(characters.ToString(), out string missing);
        foreach (Texture2D atlas in font.atlasTextures)
        {
            if (!atlas) continue;
            atlas.filterMode = FilterMode.Point;
            if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, font);
            EditorUtility.SetDirty(atlas);
        }
        // 缺字沿用此場景原有字型備援，不修改共用的 TMP 預設設定。
        if (font.fallbackFontAssetTable == null) font.fallbackFontAssetTable = new List<TMP_FontAsset>();
        foreach (TMP_Text label in labels)
            if (label.font && label.font != font && !font.fallbackFontAssetTable.Contains(label.font))
                font.fallbackFontAssetTable.Add(label.font);
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssetIfDirty(font);

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("C 測試場景套用 Cubic");
        foreach (TMP_Text label in labels)
        {
            Undo.RecordObject(label, "套用 Cubic 字型");
            label.font = font;
            label.fontSharedMaterial = font.material;
            EditorUtility.SetDirty(label);
            if (PrefabUtility.IsPartOfPrefabInstance(label)) PrefabUtility.RecordPrefabInstancePropertyModifications(label);
        }
        foreach (Text label in legacy)
        {
            Undo.RecordObject(label, "套用 Cubic 字型");
            label.font = source;
            EditorUtility.SetDirty(label);
            if (PrefabUtility.IsPartOfPrefabInstance(label)) PrefabUtility.RecordPrefabInstancePropertyModifications(label);
        }
        GameObject previewRoot = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == RootName) { previewRoot = root; break; }
        if (!previewRoot)
        {
            previewRoot = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(previewRoot, "建立 Cubic 測試字型入口");
        }
        CubicFontPreview preview = previewRoot.GetComponent<CubicFontPreview>();
        if (!preview) preview = Undo.AddComponent<CubicFontPreview>(previewRoot);
        Undo.RecordObject(preview, "指定 Cubic 測試字型");
        preview.Configure(font, source);
        EditorUtility.SetDirty(preview);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = previewRoot;
        string report = "TestScene_C 已套用 Cubic：" + labels.Count + " 個 TMP 文字、" + legacy.Count + " 個舊版文字。\nPlay 時新增的 UI 也會套用。\n原字級與版面保留；未修改來源 Prefab 或正式場景。\n場景尚未自動存檔，確認效果後再儲存。";
        if (!string.IsNullOrEmpty(missing)) report += "\n原始字型未收錄的字元（使用原字型備援）：" + missing;
        Debug.Log("[Cubic] " + report, previewRoot);
        EditorUtility.DisplayDialog("Cubic 測試字型已套用", report, "知道了");
    }
}
#endif
