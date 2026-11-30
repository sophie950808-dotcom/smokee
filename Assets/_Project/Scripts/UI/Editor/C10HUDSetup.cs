using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>沿用 C3 HUD，只更新 C10 所需文字與引用；場景限制為 TestScene_C。</summary>
internal static class C10HUDSetup
{
    private const string ScenePath = "Assets/_Project/Scenes/TestScene_C.unity";
    private const string PrefabPath = "Assets/_Project/Prefabs/HUD.prefab";

    /// <summary>更新既有 HUD Prefab，並將 TestScene_C 的 HUD 接上新增欄位。</summary>
    [MenuItem("C10/更新既有 HUD 與 TestScene_C")]
    public static void SetUp()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("請先停止 Play Mode。");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || SceneManager.sceneCount != 1 || scene.isDirty)
            throw new InvalidOperationException("請開啟已儲存的 TestScene_C；不覆蓋未儲存的場景。");
        HUD[] huds = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<HUD>(true)).ToArray();
        if (huds.Length != 1 || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(huds[0].gameObject) != PrefabPath)
            throw new InvalidOperationException("TestScene_C 必須沿用唯一的 C3 HUD Prefab。");
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/UI/Fonts/C9UI_NotoSansTC SDF.asset");
        if (!font) throw new InvalidOperationException("缺少既有 C9 中文字型。");

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Configure(root.GetComponent<HUD>(), font);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        // 保留場景原有 HP、互動及其他引用；處理先前存在的 Prefab override。
        Configure(huds[0], font);
        foreach (Component component in huds[0].GetComponentsInChildren<Component>(true))
        {
            if (component is HUD || component is TMP_Text || component is RectTransform)
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }
        ConfigureTestControls(scene, font);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("TestScene_C 儲存失敗。");
        Debug.Log("C10_SETUP_COMPLETE: existing HUD prefab and TestScene_C updated; HP, interaction and inventory preserved.");
    }

    private static void Configure(HUD hud, TMP_FontAsset font)
    {
        var fields = new SerializedObject(hud);
        TMP_Text time = fields.FindProperty("_timeText").objectReferenceValue as TMP_Text;
        TMP_Text progress = fields.FindProperty("_progressText").objectReferenceValue as TMP_Text;
        if (!time || !progress) throw new InvalidOperationException("既有 HUD 的時間或淨化欄位遺失。");
        TMP_Text label = time.transform.parent.Find("Label")?.GetComponent<TMP_Text>();
        if (!label) throw new InvalidOperationException("找不到 Timer/Label。");
        label.text = "已經過時間";
        label.font = font;
        time.text = "00:00";
        progress.text = "0% / 100%";
        BindText(fields, hud, "_taskText", "TaskHint", font, new Vector2(0.18f, 0.82f), new Vector2(0.82f, 0.90f), 28);
        BindText(fields, hud, "_toastText", "ToastHint", font, new Vector2(0.15f, 0.72f), new Vector2(0.85f, 0.81f), 26);
        fields.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(label);
        EditorUtility.SetDirty(time);
        EditorUtility.SetDirty(progress);
        EditorUtility.SetDirty(hud);
    }

    private static void BindText(SerializedObject fields, HUD hud, string field, string name,
        TMP_FontAsset font, Vector2 min, Vector2 max, float size)
    {
        Transform child = hud.transform.Find(name);
        TMP_Text text = child ? child.GetComponent<TMP_Text>() : null;
        if (child && !text) throw new InvalidOperationException(name + " 名稱已被其他元件使用。");
        if (!text)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = hud.gameObject.layer;
            go.transform.SetParent(hud.transform, false);
            text = go.AddComponent<TextMeshProUGUI>();
        }
        RectTransform rect = text.rectTransform;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = "";
        text.enabled = false;
        fields.FindProperty(field).objectReferenceValue = text;
        EditorUtility.SetDirty(text);
    }

    private static void ConfigureTestControls(Scene scene, TMP_FontAsset font)
    {
        Canvas host = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true))
            .First(c => c.name == "OpeningDialogCanvas");
        Transform existing = host.transform.Find("C10TestControls");
        RectTransform controls = existing ? (RectTransform)existing
            : Rect("C10TestControls", host.transform, Vector2.zero, Vector2.one);
        Canvas canvas = controls.GetComponent<Canvas>() ?? controls.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 250;
        if (!controls.GetComponent<GraphicRaycaster>()) controls.gameObject.AddComponent<GraphicRaycaster>();
        C10HUDTest tester = controls.GetComponent<C10HUDTest>() ?? controls.gameObject.AddComponent<C10HUDTest>();
        TMP_Text status = Label("C10Status", controls, new Vector2(0.04f, 0.35f), new Vector2(0.65f, 0.42f), font,
            "C10：按 Play 後點右側按鈕，先不要執行其他測試。", 25);
        status.alignment = TextAlignmentOptions.MidlineLeft;
        Transform existingButton = controls.Find("RunChecks");
        RectTransform buttonRect = existingButton ? (RectTransform)existingButton
            : Rect("RunChecks", controls, new Vector2(0.68f, 0.35f), new Vector2(0.96f, 0.42f));
        Image image = buttonRect.GetComponent<Image>() ?? buttonRect.gameObject.AddComponent<Image>();
        image.color = new Color(0.13f, 0.30f, 0.38f);
        Button button = buttonRect.GetComponent<Button>() ?? buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Label("Label", buttonRect, Vector2.zero, Vector2.one, font, "C10 自動驗證", 30);
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        UnityEventTools.AddPersistentListener(button.onClick, tester.RunChecks);
        var fields = new SerializedObject(tester);
        fields.FindProperty("_status").objectReferenceValue = status;
        fields.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(button);
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = 5;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static TMP_Text Label(string name, Transform parent, Vector2 min, Vector2 max,
        TMP_FontAsset font, string value, float size)
    {
        Transform existing = parent.Find(name);
        TMP_Text text = existing ? existing.GetComponent<TMP_Text>()
            : Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        if (!text) throw new InvalidOperationException(name + " 缺少文字元件。");
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }

    /// <summary>在既有測試場景 Play Mode 執行 C10 檢查。</summary>
    [MenuItem("C10/在 Play Mode 驗證 HUD")]
    public static void Check()
    {
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != ScenePath)
            throw new InvalidOperationException("請先在 TestScene_C 進入 Play Mode。");
        C10HUDTest tester = UnityEngine.Object.FindFirstObjectByType<C10HUDTest>();
        if (!tester) tester = new GameObject("C10 HUD checks (Play Mode only)").AddComponent<C10HUDTest>();
        tester.RunChecks();
    }
}
