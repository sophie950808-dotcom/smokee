using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>建立 C11 DialogueData 資產與 TestScene_C 預覽；不修改故事流程或 GameScene。</summary>
internal static class C11DialogueSetup
{
    private const string ScenePath = "Assets/_Project/Scenes/TestScene_C.unity";
    private const string SourcePath = "Assets/_Project/Scripts/UI/Editor/C11DialogueSource.json";
    private const string DataFolder = "Assets/_Project/ScriptableObjects/Dialogue/C11";
    [Serializable] private sealed class Source { public Entry[] Entries = Array.Empty<Entry>(); }
    [Serializable] private sealed class Entry
    {
        public string Id = "";
        public string Title = "";
        public int EventIndex;
        public string Slot = "";
        public string Note = "";
        public DialogueLine[] Lines = Array.Empty<DialogueLine>();
    }

    /// <summary>建立分段資產與畫面上的 C11 選段／播放／驗證按鈕。</summary>
    [MenuItem("C11/建立台詞資料與畫面測試")]
    public static void SetUp()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("請先停止 Play Mode。");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || SceneManager.sceneCount != 1 || scene.isDirty)
            throw new InvalidOperationException("請先開啟已儲存的 TestScene_C；不覆蓋未儲存的場景。");
        Source source = JsonUtility.FromJson<Source>(File.ReadAllText(SourcePath));
        if (source == null || source.Entries.Length != 19 || source.Entries.Sum(e => e.Lines.Length) != 41)
            throw new InvalidOperationException("C11 來源資料必須有 19 段、41 句。");
        if (source.Entries.Select(e => e.Id).Distinct().Count() != 19
            || source.Entries.Any(e => !Regex.IsMatch(e.Id, "^[A-Za-z0-9_]+$") || e.Lines.Any(l => string.IsNullOrWhiteSpace(l.Text))))
            throw new InvalidOperationException("C11 來源有重複名稱或空白台詞。");
        DialogueUI[] uis = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DialogueUI>(true)).ToArray();
        if (uis.Length != 1) throw new InvalidOperationException("C11 必須沿用唯一的 C8 DialogueUI。");
        Canvas host = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true))
            .First(c => c.name == "OpeningDialogCanvas");
        if (host.transform.Find("C11DialogueTests"))
            throw new InvalidOperationException("C11 預覽已存在，不覆蓋既有資料。請直接按 Play。");
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/UI/Fonts/C8Dialogue_NotoSansTC SDF.asset");
        if (!font) throw new InvalidOperationException("缺少既有 C8 中文字型。");
        var uiFields = new SerializedObject(uis[0]);
        TMP_Text speaker = uiFields.FindProperty("_speakerText").objectReferenceValue as TMP_Text;
        TMP_Text text = uiFields.FindProperty("_dialogueText").objectReferenceValue as TMP_Text;
        if (!speaker || !text) throw new InvalidOperationException("C8 對話引用尚未設定。");
        // 先檢查已存在的資料，不覆蓋人工審稿後的資產。
        foreach (Entry entry in source.Entries)
        {
            DialogueData existing = AssetDatabase.LoadAssetAtPath<DialogueData>(DataFolder + "/" + entry.Id + ".asset");
            if (existing && !existing.Lines.SequenceEqual(entry.Lines))
                throw new InvalidOperationException("已有不同內容的資產：" + entry.Id + "；不覆蓋。");
        }
        string characters = string.Concat(source.Entries.SelectMany(e => e.Lines).Select(l => l.Speaker + l.Text))
            + string.Concat(source.Entries.Select(e => e.Title + e.Note))
            + "C11 台詞資料測試上一段下一段播放這段自動驗證通過完成請先按選擇補寫待審稿左鍵或空白鍵逐句播放錯誤重新測試19段41句";
        if (!font.TryAddCharacters(new string(characters.Distinct().ToArray()), out string missing))
            throw new InvalidOperationException("C8 字型缺字：" + missing);
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssetIfDirty(font);
        EnsureFolder(DataFolder);
        var data = new List<DialogueData>();
        foreach (Entry entry in source.Entries)
        {
            string path = DataFolder + "/" + entry.Id + ".asset";
            DialogueData asset = AssetDatabase.LoadAssetAtPath<DialogueData>(path);
            if (!asset)
            {
                asset = ScriptableObject.CreateInstance<DialogueData>();
                asset.Lines = entry.Lines.ToList();
                AssetDatabase.CreateAsset(asset, path);
            }
            data.Add(asset);
        }
        RectTransform controls = Rect("C11DialogueTests", host.transform, Vector2.zero, Vector2.one);
        Canvas canvas = controls.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 350;
        controls.gameObject.AddComponent<GraphicRaycaster>();
        C11DialoguePreview preview = controls.gameObject.AddComponent<C11DialoguePreview>();
        RectTransform background = Rect("Background", controls, new Vector2(0.02f, 0.35f), new Vector2(0.98f, 0.90f));
        Image image = background.gameObject.AddComponent<Image>();
        image.color = new Color(0.1f, 0.13f, 0.18f, 0.97f);
        image.raycastTarget = false;
        Label("Title", controls, new Vector2(0.04f, 0.81f), new Vector2(0.96f, 0.89f), font, "C11 台詞資料測試", 36);
        TMP_Text selection = Label("Selection", controls, new Vector2(0.04f, 0.71f), new Vector2(0.96f, 0.80f), font, "", 32);
        TMP_Text note = Label("Note", controls, new Vector2(0.04f, 0.59f), new Vector2(0.96f, 0.70f), font, "", 25);
        Button prev = Button("Previous", controls, 0.04f, 0.20f, font, "上一段", preview.Previous);
        Button next = Button("Next", controls, 0.22f, 0.38f, font, "下一段", preview.Next);
        Button play = Button("Play", controls, 0.40f, 0.66f, font, "播放這段", preview.PlaySelected);
        Button check = Button("RunChecks", controls, 0.68f, 0.96f, font, "C11 自動驗證", preview.RunChecks);
        TMP_Text status = Label("Status", controls, new Vector2(0.04f, 0.37f), new Vector2(0.96f, 0.49f), font,
            "先按 Play。上一段／下一段選擇，播放後用左鍵或空白鍵翻頁。", 26);
        var fields = new SerializedObject(preview);
        Set(fields, "_ui", uis[0]); Set(fields, "_speaker", speaker); Set(fields, "_text", text);
        Set(fields, "_selection", selection); Set(fields, "_note", note); Set(fields, "_status", status);
        SetArray(fields, "_dialogues", data.Cast<UnityEngine.Object>().ToArray());
        SetStrings(fields, "_titles", source.Entries.Select(e => e.Title).ToArray());
        SetStrings(fields, "_notes", source.Entries.Select(e => e.Note).ToArray());
        SetArray(fields, "_buttons", new UnityEngine.Object[] { prev, next, play, check });
        string[] oldNames = { "C8DialogueTests", "C7TestControls", "C9TestControls", "C10TestControls" };
        var old = host.GetComponentsInChildren<Transform>(true).Where(t => oldNames.Contains(t.name)).Select(t => t.gameObject).ToList();
        C2OpeningDialog opening = host.GetComponentInChildren<C2OpeningDialog>(true);
        if (opening) old.Add(opening.gameObject);
        SetArray(fields, "_otherTestViews", old.Cast<UnityEngine.Object>().ToArray());
        fields.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("TestScene_C 儲存失敗。");
        Debug.Log("C11_SETUP_COMPLETE: 19 DialogueData assets, 41 lines and on-screen preview controls in TestScene_C only.");
    }

    /// <summary>在 TestScene_C 的 Play Mode 執行 C11 全部資料驗證。</summary>
    [MenuItem("C11/在 Play Mode 驗證全部台詞")]
    public static void Check()
    {
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != ScenePath)
            throw new InvalidOperationException("請先在 TestScene_C 按 Play。");
        C11DialoguePreview preview = UnityEngine.Object.FindFirstObjectByType<C11DialoguePreview>();
        if (!preview) throw new InvalidOperationException("尚未建立 C11 測試畫面。");
        if (DialogueUI.Instance.IsShowing) throw new InvalidOperationException("請先播完目前對話。");
        TMP_Text selection = new SerializedObject(preview).FindProperty("_selection").objectReferenceValue as TMP_Text;
        string before = selection.text;
        Click(preview.transform.Find("Next").GetComponent<Button>());
        if (selection.text == before) throw new InvalidOperationException("下一段按鈕未切換資料。");
        Click(preview.transform.Find("Previous").GetComponent<Button>());
        if (selection.text != before) throw new InvalidOperationException("上一段按鈕未還原選段。");
        RaycastButton(preview.transform.Find("Play").GetComponent<Button>());
        Click(preview.transform.Find("RunChecks").GetComponent<Button>());
        Debug.Log("C11_BUTTONS_PASS: next/previous persistent callbacks, play/check raycasts, on-screen check callback.");
    }
    private static PointerEventData RaycastButton(Button button)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)button.transform;
        var pointer = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != button.gameObject)
            throw new InvalidOperationException("按鈕被其他介面遮擋：" + button.name);
        return pointer;
    }
    private static void Click(Button button)
    {
        PointerEventData pointer = RaycastButton(button);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }
    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = path.Substring(0, path.LastIndexOf('/'));
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
    }
    private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = 5;
        rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
    private static TMP_Text Label(string name, Transform parent, Vector2 min, Vector2 max, TMP_FontAsset font, string value, float size)
    {
        var text = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font; text.fontSize = size; text.text = value;
        text.color = Color.white; text.raycastTarget = false; text.alignment = TextAlignmentOptions.Center;
        return text;
    }
    private static Button Button(string name, Transform parent, float min, float max, TMP_FontAsset font, string value, UnityAction action)
    {
        var rect = Rect(name, parent, new Vector2(min, 0.51f), new Vector2(max, 0.58f));
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.13f, 0.30f, 0.38f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Label("Label", rect, Vector2.zero, Vector2.one, font, value, 28);
        UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }
    private static void Set(SerializedObject fields, string name, UnityEngine.Object value)
        => fields.FindProperty(name).objectReferenceValue = value;
    private static void SetArray(SerializedObject fields, string name, UnityEngine.Object[] values)
    {
        SerializedProperty array = fields.FindProperty(name); array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
    private static void SetStrings(SerializedObject fields, string name, string[] values)
    {
        SerializedProperty array = fields.FindProperty(name); array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).stringValue = values[i];
    }
}
