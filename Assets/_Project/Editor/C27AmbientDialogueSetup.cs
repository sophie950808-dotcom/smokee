#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>建立 C27 氣泡範本，並提供只操作 C27 測試物件的預覽視窗。</summary>
public sealed class C27AmbientDialogueSetup : EditorWindow
{
    private const string TestScene = "Assets/_Project/Scenes/TestScene_C.unity";
    private const string PrefabFolder = "Assets/_Project/Prefabs/C27";
    private const string ArtFolder = "Assets/_Project/UI/C27";
    private const string PrefabPath = PrefabFolder + "/AmbientDialogueBubble.prefab";
    private const string TestRoot = "C27_AmbientDialogueTest";
    private const string FontPath = "Assets/_Project/UI/Fonts/NotoSansTC-VariableFont_wght SDF.asset";
    private AmbientDialogueBubble _preview;
    private AmbientDialogueDatabase _database;
    private int _entryIndex;
    [NonSerialized] private GUIStyle _entryTextStyle;

    /// <summary>只在 TestScene_C 新增測試氣泡；已存在的範本及測試物件保留原設定。</summary>
    [MenuItem("Smokee/C27/1 建立氣泡範本與測試物件")]
    public static void Setup()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != TestScene)
        {
            EditorUtility.DisplayDialog("C27", "請先停止 Play，並開啟 TestScene_C。", "知道了");
            return;
        }
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (!font)
        {
            EditorUtility.DisplayDialog("C27", "找不到專案的 Noto Sans TC 字型，尚未建立任何物件。", "知道了");
            return;
        }
        EnsureFolder(PrefabFolder);
        EnsureFolder(ArtFolder);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab) prefab = CreatePrefab(font);
        if (!prefab) throw new InvalidOperationException("[C27] 氣泡範本建立失敗。");

        GameObject root = FindTestRoot();
        if (!root)
        {
            root = new GameObject(TestRoot);
            Undo.RegisterCreatedObjectUndo(root, "建立 C27 測試物件");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            instance.transform.localPosition = Vector3.up * .3f;
            Camera camera = FindSceneCamera();
            if (camera) root.transform.position = camera.transform.position + camera.transform.forward * 3f;
            EditorSceneManager.MarkSceneDirty(scene);
        }
        Selection.activeGameObject = root;
        AssetDatabase.SaveAssets();
        OpenPreview();
        Debug.Log("[C27] 已準備氣泡與測試入口。請儲存 TestScene_C，按 Play 後在 C27 視窗預覽；不會自動觸發正式環境對話。", root);
    }

    /// <summary>開啟短句、長句及提早淡出的手動預覽入口。</summary>
    [MenuItem("Smokee/C27/2 開啟氣泡測試視窗")]
    public static void OpenPreview()
    {
        GetWindow<C27AmbientDialogueSetup>("C27 氣泡測試").Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("先在 TestScene_C 執行建立選單，再手動按 Play。此視窗只預覽氣泡，不模擬 B25 的觸發、冷卻或資料庫。", MessageType.Info);
        if (!_database) _database = AssetDatabase.LoadAssetAtPath<AmbientDialogueDatabase>(C27AmbientDialogueData.DatabasePath);
        _database = (AmbientDialogueDatabase)EditorGUILayout.ObjectField("預覽台詞資料", _database, typeof(AmbientDialogueDatabase), false);
        AmbientDialogueEntry selected = DrawEntrySelector();
        if (!EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().path != TestScene)
        {
            EditorGUILayout.LabelField("等待 TestScene_C 進入 Play Mode。");
            return;
        }
        GameObject root = FindTestRoot();
        _preview = root ? root.GetComponentInChildren<AmbientDialogueBubble>(true) : null;
        if (!_preview)
        {
            EditorGUILayout.HelpBox("找不到 C27 測試氣泡。請停止 Play 後執行建立選單。", MessageType.Warning);
            return;
        }
        EditorGUILayout.LabelField("狀態", _preview.IsShowing ? "顯示中（含淡入淡出）" : "隱藏");
        if (GUILayout.Button("把測試氣泡移到遊戲鏡頭前方"))
        {
            Camera camera = FindSceneCamera();
            if (camera) root.transform.position = camera.transform.position + camera.transform.forward * 3f - Vector3.up * .3f;
            else Debug.LogWarning("[C27] 找不到 TestScene_C 中已啟用的 MainCamera。");
        }
        if (GUILayout.Button("短句：顯示 4 秒")) Preview("啊——好想抽菸啊……");
        if (GUILayout.Button("長句：檢查中文換行")) Preview("我只是出來買個晚餐，怎麼還要吸二手菸？");
        using (new EditorGUI.DisabledScope(selected == null || string.IsNullOrWhiteSpace(selected.Text)))
            if (GUILayout.Button("顯示選定正式台詞：4 秒")) Preview(selected.Text);
        if (GUILayout.Button("立即開始淡出")) _preview.Hide();
        EditorGUILayout.HelpBox("每次結束、被新句取代或物件停用時，Console 應只出現一次該句的結束通知。Play Mode 的測試位置不會儲存。", MessageType.None);
    }

    private AmbientDialogueEntry DrawEntrySelector()
    {
        if (!_database || _database.Entries == null || _database.Entries.Count == 0)
        {
            EditorGUILayout.HelpBox("請先使用 Smokee/C27/3 建立正式85句台詞資料。", MessageType.Info);
            return null;
        }
        int count = _database.Entries.Count;
        _entryIndex = Mathf.Clamp(_entryIndex, 0, count - 1);
        string[] options = new string[count];
        for (int i = 0; i < count; i++)
        {
            var entry = _database.Entries[i];
            // Unity 6000.0.43f1 的編輯器字型圖集有已知斷言問題（UUM-85059）。
            // 選單只繪製 ID，不把全部 85 句中文交給編輯器的預設字型計算。
            options[i] = entry == null ? "(empty)" : entry.Id;
        }
        _entryIndex = EditorGUILayout.Popup("正式台詞", _entryIndex, options);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("上一句")) _entryIndex = (_entryIndex + count - 1) % count;
            if (GUILayout.Button("下一句")) _entryIndex = (_entryIndex + 1) % count;
        }
        AmbientDialogueEntry selected = _database.Entries[_entryIndex];
        if (selected == null) return null;
        if (_entryTextStyle == null)
        {
            _entryTextStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/UI/Fonts/NotoSansTC-VariableFont_wght.ttf"),
                fontSize = 14
            };
        }
        // 使用專案字型與視窗自己的樣式，避免改動全域 EditorStyles。
        EditorGUILayout.LabelField(selected.Text, _entryTextStyle, GUILayout.MinHeight(40f));
        EditorGUILayout.LabelField("出現階段", selected.MinPhase + " - " + selected.MaxPhase, _entryTextStyle);
        EditorGUILayout.LabelField("故事條件", selected.Quest + " (Story " + (selected.StoryIndex + 1) + ")", _entryTextStyle);
        EditorGUILayout.LabelField("持有道具", selected.Item == AmbientItemRequirement.Specific
            ? selected.RequiredItem.ToString() : selected.Item.ToString(), _entryTextStyle);
        EditorGUILayout.Space();
        return selected;
    }

    private void OnInspectorUpdate() { Repaint(); }

    private void Preview(string text)
    {
        _preview.Show(text, 4f, () => Debug.Log("[C27] 氣泡已結束：" + text));
    }

    private static GameObject CreatePrefab(TMP_FontAsset font)
    {
        Sprite background = CreateSprite("BubbleBackground", 64, 64, true);
        Sprite tail = CreateSprite("BubbleTail", 20, 12, false);
        var root = new GameObject("AmbientDialogueBubble");
        try
        {
            var bubble = root.AddComponent<AmbientDialogueBubble>();
            RectTransform canvasRect = Rect(root.transform, "BubbleCanvas", new Vector2(320f, 140f));
            Canvas canvas = canvasRect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            canvasRect.localScale = Vector3.one * .003f;
            RectTransform visual = Rect(canvasRect, "Visual", new Vector2(320f, 140f));
            CanvasGroup group = visual.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            // 尾端先畫、背景後畫，讓交界處的邊框自然被背景遮住。
            Image tailImage = Image(visual, "Tail", new Vector2(20f, 12f), tail);
            tailImage.rectTransform.pivot = new Vector2(.5f, 0f);
            Image panelImage = Image(visual, "Panel", new Vector2(320f, 56f), background);
            RectTransform panel = panelImage.rectTransform;
            panel.pivot = new Vector2(.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, 10f);
            panelImage.type = UnityEngine.UI.Image.Type.Sliced;

            RectTransform labelRect = Rect(panel, "Text", Vector2.zero);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.pivot = new Vector2(.5f, .5f);
            labelRect.offsetMin = new Vector2(16f, 12f);
            labelRect.offsetMax = new Vector2(-16f, -12f);
            TextMeshProUGUI label = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = 24f;
            label.lineSpacing = 4.8f;
            label.color = new Color(.12f, .18f, .19f, 1f);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.richText = false;
            label.maxVisibleLines = 3;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = "";

            var serialized = new SerializedObject(bubble);
            serialized.FindProperty("_canvas").objectReferenceValue = canvas;
            serialized.FindProperty("_group").objectReferenceValue = group;
            serialized.FindProperty("_panel").objectReferenceValue = panel;
            serialized.FindProperty("_text").objectReferenceValue = label;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { DestroyImmediate(root); }
    }

    private static RectTransform Rect(Transform parent, string name, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
        rect.sizeDelta = size;
        return rect;
    }

    private static Image Image(Transform parent, string name, Vector2 size, Sprite sprite)
    {
        var image = Rect(parent, name, size).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static Sprite CreateSprite(string name, int width, int height, bool rounded)
    {
        string path = ArtFolder + "/" + name + ".png";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing) return existing;
        if (File.Exists(path)) throw new InvalidOperationException("[C27] 已有同名非 Sprite 檔案，請先在 Unity 檢查：" + path);
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    Vector2 p = new Vector2(x + .5f, y + .5f);
                    float distance;
                    if (rounded)
                    {
                        Vector2 q = new Vector2(Mathf.Abs(p.x - width * .5f) - (width * .5f - 12f),
                            Mathf.Abs(p.y - height * .5f) - (height * .5f - 12f));
                        distance = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude
                            + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - 12f;
                    }
                    else distance = (Mathf.Abs(p.x - width * .5f) - p.y * width / (2f * height)) / 1.3f;
                    Color color = distance > -2f ? new Color(.16f, .24f, .25f, .9f) : new Color(.97f, .98f, .96f, .9f);
                    color.a *= Mathf.Clamp01(.5f - distance);
                    texture.SetPixel(x, y, color);
                }
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally { DestroyImmediate(texture); }
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.spriteBorder = rounded ? new Vector4(12f, 12f, 12f, 12f) : Vector4.zero;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int split = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, split));
        AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
    }

    private static GameObject FindTestRoot()
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == TestRoot) return root;
        return null;
    }

    private static Camera FindSceneCamera()
    {
        foreach (Camera camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (camera.gameObject.scene == EditorSceneManager.GetActiveScene() && camera.isActiveAndEnabled && camera.CompareTag("MainCamera"))
                return camera;
        return null;
    }
}
#endif
