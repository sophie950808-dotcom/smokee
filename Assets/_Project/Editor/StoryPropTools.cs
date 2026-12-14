using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// D08–D12 故事道具的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
///
/// D12 藏寶圖（選單「Tools/Smokee/A - D12 藏寶圖圖片設定到故事三」）：
///   1. 找 Assets/_Project/Materials/Items/Textures/Tex_Item_TreasureMap.png。
///      還沒有正式圖片時，自動產生一張「暫代圖」（泛黃底色＋外框＋紅色 ✕，沒有文字）。
///   2. 套用圖片匯入設定：Default、不縮放成 2 的次方（保持 3:2 不變形）、Clamp、不產生 Mipmap。
///   3. 把圖片填進故事三資料（Story3_GrandmaAndGrandpa.asset）的「Notice 提示視窗」步驟的 Image 欄位，
///      故事三最後跳出「獲得家傳藏寶圖」時就會顯示這張圖。
///   ※ 不會重跑 B 的 B23Story3Setup（避免蓋掉 B 手動改過的內容），只改這一個欄位。
///   ※ 正式圖片畫好後：用檔案總管把同名檔案蓋過去（.meta 保留，引用不會斷），回 Unity 再執行一次這個選單。
/// </summary>
public static class StoryPropTools
{
    private const string TextureFolder = "Assets/_Project/Materials/Items/Textures";
    private const string TreasureMapPath = TextureFolder + "/Tex_Item_TreasureMap.png";
    private const string Story3Path = "Assets/_Project/ScriptableObjects/Story3_GrandmaAndGrandpa.asset";

    // 暫代圖尺寸（3:2，和正式圖建議尺寸相同）
    private const int PlaceholderWidth = 1536;
    private const int PlaceholderHeight = 1024;

    /// <summary>把藏寶圖圖片（沒有就先產生暫代圖）設定到故事三的 Notice 提示視窗。</summary>
    [MenuItem("Tools/Smokee/A - D12 藏寶圖圖片設定到故事三")]
    public static void SetupTreasureMapNotice()
    {
        StoryEventData story3 = AssetDatabase.LoadAssetAtPath<StoryEventData>(Story3Path);
        if (story3 == null)
        {
            EditorUtility.DisplayDialog("D12 藏寶圖", "找不到故事三資料：\n" + Story3Path + "\n\n沒有修改任何東西。", "好");
            return;
        }

        int noticeIndex = story3.Steps.FindIndex(s => s != null && s.Type == StoryStepType.Notice);
        if (noticeIndex < 0)
        {
            EditorUtility.DisplayDialog("D12 藏寶圖", "故事三資料裡找不到 Notice（提示視窗）步驟，沒有修改任何東西。", "好");
            return;
        }

        bool hasImage = File.Exists(TreasureMapPath);
        string message = hasImage
            ? "會把 " + TreasureMapPath + "\n設定到故事三第 " + (noticeIndex + 1) + " 步（「" + story3.Steps[noticeIndex].Prompt + "」）的圖片欄位。"
            : "還沒有正式藏寶圖，會先產生一張暫代圖：\n" + TreasureMapPath +
              "\n（泛黃底色＋紅色 ✕，沒有文字）\n\n再設定到故事三第 " + (noticeIndex + 1) + " 步（「" + story3.Steps[noticeIndex].Prompt + "」）的圖片欄位。";
        if (!EditorUtility.DisplayDialog("D12 藏寶圖", message + "\n\n要繼續嗎？", "繼續", "取消")) return;

        if (!hasImage) CreatePlaceholder(TreasureMapPath);
        ApplyImportSettings(TreasureMapPath);

        Texture2D map = AssetDatabase.LoadAssetAtPath<Texture2D>(TreasureMapPath);
        if (map == null)
        {
            EditorUtility.DisplayDialog("D12 藏寶圖", "圖片載入失敗：" + TreasureMapPath + "\n請確認檔案是 PNG，並把 Console 的錯誤訊息貼給 Claude。", "好");
            return;
        }

        Undo.RecordObject(story3, "D12 藏寶圖圖片");
        story3.Steps[noticeIndex].Image = map;
        EditorUtility.SetDirty(story3);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("D12 藏寶圖",
            "完成！" + (hasImage ? "" : "（目前是暫代圖）") + "\n\n" +
            "故事三第 " + (noticeIndex + 1) + " 步的提示視窗會顯示：" + TreasureMapPath + "\n\n" +
            "正式圖片畫好後，用同樣的檔名蓋過去，再執行一次這個選單。", "好");
        Selection.activeObject = story3;
    }

    /// <summary>產生暫代藏寶圖：泛黃底色、深褐外框、紅色 ✕（不含文字）。</summary>
    private static void CreatePlaceholder(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        Color paper = new Color(0.91f, 0.84f, 0.66f);
        Color border = new Color(0.40f, 0.27f, 0.13f);
        Color cross = new Color(0.75f, 0.16f, 0.12f);

        Texture2D tex = new Texture2D(PlaceholderWidth, PlaceholderHeight, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[PlaceholderWidth * PlaceholderHeight];
        int borderSize = 24;
        float cx = PlaceholderWidth * 0.5f, cy = PlaceholderHeight * 0.5f;
        float half = 140f, thick = 22f;

        for (int y = 0; y < PlaceholderHeight; y++)
        {
            for (int x = 0; x < PlaceholderWidth; x++)
            {
                Color c = paper;
                bool onBorder = x < borderSize || y < borderSize ||
                                x >= PlaceholderWidth - borderSize || y >= PlaceholderHeight - borderSize;
                if (onBorder) c = border;

                float dx = x - cx, dy = y - cy;
                bool inCross = Mathf.Abs(dx) < half && Mathf.Abs(dy) < half &&
                               (Mathf.Abs(dx - dy) < thick || Mathf.Abs(dx + dy) < thick);
                if (inCross) c = cross;

                pixels[y * PlaceholderWidth + x] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
    }

    /// <summary>圖片匯入設定：不變形（不縮成 2 的次方）、Clamp、不產生 Mipmap、sRGB。</summary>
    private static void ApplyImportSettings(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        importer.textureType = TextureImporterType.Default;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.sRGBTexture = true;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
    }
}
