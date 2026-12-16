#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>C14、C16、C28 的 C 場景、主選單與交付範本設定。</summary>
public static class C141628Setup
{
    private const string TestScene = "Assets/_Project/Scenes/TestScene_C.unity";
    private const string MainScene = "Assets/_Project/Scenes/MainMenu.unity";
    private const string DataPath = "Assets/_Project/ScriptableObjects/C141628/Credits_C28.asset";
    private const string PrefabPath = "Assets/_Project/Prefabs/C141628/EndScreens_C14C28.prefab";
    private const string CreditPrefabPath = "Assets/_Project/Prefabs/C141628/CreditUI_C28.prefab";
    private const string FontPath = "Assets/_Project/UI/Fonts/Cubic_11_Pixel.asset";

    /// <summary>建立 C 的結算與 Credit，儲存 C 測試場景並加入主選單入口。</summary>
    [MenuItem("Smokee/C14 C16 C28/1 建立結算 Credit 與主選單入口")]
    public static void Setup()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != TestScene)
            throw new InvalidOperationException("請停止 Play 並開啟 TestScene_C。");
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (!font) throw new InvalidOperationException("找不到 Cubic 測試字型。");
        Folder("Assets/_Project/ScriptableObjects/C141628");
        Folder("Assets/_Project/Prefabs/C141628");
        CreditData data = CreateData();
        CreditUI credit = Find<CreditUI>(scene);
        if (!credit)
        {
            var go = new GameObject("C28_CreditUI");
            Undo.RegisterCreatedObjectUndo(go, "建立 C28 Credit");
            credit = go.AddComponent<CreditUI>();
        }
        ConfigureCredit(credit, data, font);
        ResultUI result = Find<ResultUI>(scene);
        if (!result)
        {
            GameObject canvas = Array.Find(scene.GetRootGameObjects(), x => x.name == "ResultCanvas");
            if (!canvas || !canvas.transform.Find("ResultPanel")) throw new InvalidOperationException("找不到原有結算畫布與面板。");
            result = canvas.AddComponent<ResultUI>();
            Set(result, "_panel", canvas.transform.Find("ResultPanel").gameObject);
        }
        result.gameObject.SetActive(true);
        BuildResult(result, credit, font);
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MiniMap map in root.GetComponentsInChildren<MiniMap>(true)) ConfigureMap(map, font);
        SavePrefabs(result, credit);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("C 測試場景儲存失敗。");
        ConfigureMainMenu(font);
        Selection.activeGameObject = result.gameObject;
        Debug.Log("[C14 C16 C28] C 測試場景、主選單 Credit 入口與交付 Prefab 已建立。正式 GameScene 請 B 接入 EndScreens_C14C28。問卷依使用者要求留空。");
        Checks();
    }

    private static CreditData CreateData()
    {
        CreditData data = AssetDatabase.LoadAssetAtPath<CreditData>(DataPath);
        if (data) return data;
        data = ScriptableObject.CreateInstance<CreditData>();
        data.Members = new List<CreditData.Member>
        {
            new CreditData.Member { Name = "胡妤安", Role = "核心流程、玩家操作、戰鬥與 BOSS 邏輯、共用介面整合" },
            new CreditData.Member { Name = "胡雅琦", Role = "怪物、序章與開場演出、NPC 故事、場景配置與視覺特效" },
            new CreditData.Member { Name = "連祤亘", Role = "使用者介面、背包與道具介面、小遊戲、文字資料與製作名單" }
        };
        data.Instructor = "吳岱芸";
        data.SurveyUrl = "";
        data.Assets = "人物模型\nLow Poly Character Collection 3 — Hodaart\nUnity Asset Store／Standard Unity Asset Store EULA\n\n城市與道具場景素材\nLow Poly City FREE\nAcoustic Guitar\n\n角色動作\nMixamo — Adobe\n\n像素字型\n俐方體11號／Cubic 11 — ACh-K\nSIL Open Font License 1.1\nhttps://github.com/ACh-K/Cubic-11\n\n繁體中文字型\nNoto Sans TC — Google\nSIL Open Font License 1.1";
        data.Education = "衛教資料來源\n衛生福利部國民健康署\nhttps://www.hpa.gov.tw/\n\n感謝參與試玩、提出建議與協助製作的每一位夥伴。\n\n本作品中的遊戲道具效果屬於遊戲設計，不能取代真實藥品使用說明或專業醫療建議。";
        AssetDatabase.CreateAsset(data, DataPath);
        AssetDatabase.SaveAssetIfDirty(data);
        return data;
    }

    private static void ConfigureCredit(CreditUI credit, CreditData data, TMP_FontAsset font)
    {
        Set(credit, "_data", data); Set(credit, "_font", font);
        credit.EnsureView();
        var so = new SerializedObject(credit);
        var root = so.FindProperty("_root").objectReferenceValue as GameObject;
        if (root) root.SetActive(false);
        EditorUtility.SetDirty(credit);
    }

    private static void BuildResult(ResultUI result, CreditUI credit, TMP_FontAsset font)
    {
        Canvas canvas = result.GetComponent<Canvas>();
        canvas.sortingOrder = 500;
        CanvasScaler scaler = result.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        EditorUtility.SetDirty(canvas); EditorUtility.SetDirty(scaler);
        var so = new SerializedObject(result);
        GameObject panelObject = so.FindProperty("_panel").objectReferenceValue as GameObject;
        if (!panelObject) throw new InvalidOperationException("原結算面板未接線。");
        RectTransform panel = panelObject.GetComponent<RectTransform>();
        Place(panel, Vector2.zero, new Vector2(1640, 900));
        Image background = panel.GetComponent<Image>();
        if (background) background.color = new Color(.035f, .065f, .075f, 1f);
        TMP_Text title = Label(panel, "ResultTitle", font, "淨化完成", 56, new Vector2(1440, 100), new Vector2(0, 345));
        TMP_Text stats = Label(panel, "ResultStats", font, "用時　04:30\n剩餘血量　80\n總分　88", 42, new Vector2(760, 240), new Vector2(230, 130));
        Image accent = Image(panel, "GradeAccent", new Vector2(420, 330), new Vector2(-500, 130), new Color(.1f, .2f, .18f));
        Image artwork = Image(panel, "GradeArtwork", new Vector2(400, 310), new Vector2(-500, 130), Color.white);
        artwork.gameObject.SetActive(false);
        TMP_Text grade = Label(panel, "Grade", font, "A", 150, new Vector2(360, 240), new Vector2(-500, 130));
        TMP_Text rank = Label(panel, "RankTitle", font, "", 54, new Vector2(1440, 90), new Vector2(0, -85));
        Label(panel, "HealthMessage", font, "二手菸暴露沒有安全劑量。\n資料來源：衛生福利部國民健康署", 32, new Vector2(1440, 110), new Vector2(0, -220));
        Button restart = Button(panel, "Restart", font, "重新開始", new Vector2(340, 90), new Vector2(-480, -380));
        Button menu = Button(panel, "ReturnToMenu", font, "返回主選單", new Vector2(340, 90), new Vector2(-80, -380));
        Button retry = Button(panel, "RetryPhase3", font, "從第三階段重新挑戰", new Vector2(520, 90), new Vector2(420, -380));
        Button credits = Button(panel, "Credits", font, "製作團隊與素材", new Vector2(520, 90), new Vector2(420, -380));
        Set(result, "_titleText", title); Set(result, "_statsText", stats); Set(result, "_gradeText", grade); Set(result, "_rankTitleText", rank);
        Set(result, "_gradeAccent", accent); Set(result, "_gradeArtwork", artwork); Set(result, "_retryButton", retry);
        Set(result, "_restartButton", restart); Set(result, "_menuButton", menu); Set(result, "_creditsButton", credits); Set(result, "_creditUI", credit);
        so = new SerializedObject(result);
        SerializedProperty looks = so.FindProperty("_gradeLooks");
        if (looks.arraySize == 0)
        {
            string[] grades = { "S", "A", "B", "C", "D" };
            Color[] colors = { new Color(1, .80f, .30f), new Color(.38f, .90f, .66f), new Color(.42f, .75f, 1), new Color(.80f, .60f, 1), new Color(.88f, .55f, .55f) };
            looks.arraySize = grades.Length;
            for (int i = 0; i < grades.Length; i++)
            {
                var entry = looks.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("Grade").stringValue = grades[i];
                entry.FindPropertyRelative("Accent").colorValue = colors[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        result.Hide();
        EditorUtility.SetDirty(result);
        foreach (Component c in panel.GetComponentsInChildren<Component>(true))
            if (c is RectTransform || c is TMP_Text || c is Graphic)
            {
                EditorUtility.SetDirty(c);
                if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
    }

    private static void ConfigureMap(MiniMap map, TMP_FontAsset font)
    {
        var so = new SerializedObject(map);
        RectTransform hit = so.FindProperty("_compactHitArea").objectReferenceValue as RectTransform;
        Vector2 size = so.FindProperty("_compactSize").vector2Value;
        if (hit)
        {
            hit.anchorMin = hit.anchorMax = hit.pivot = new Vector2(0, 1);
            hit.anchoredPosition = new Vector2(20, -20); hit.sizeDelta = size;
            EditorUtility.SetDirty(hit);
            if (PrefabUtility.IsPartOfPrefabInstance(hit)) PrefabUtility.RecordPrefabInstancePropertyModifications(hit);
        }
        foreach (TMP_Text t in map.GetComponentsInChildren<TMP_Text>(true))
        {
            t.font = font; t.fontSharedMaterial = font.material;
            if (t.name == "Legend") t.text = "▲ 玩家　M 菸怪\nS 吸菸室　T 寶箱\nN 灰：未開始／橘：抽菸\nn 綠：熄菸　Tab：放大";
            EditorUtility.SetDirty(t);
            if (PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
    }

    private static void SavePrefabs(ResultUI result, CreditUI credit)
    {
        GameObject creditCopy = UnityEngine.Object.Instantiate(credit.gameObject);
        try { PrefabUtility.SaveAsPrefabAsset(creditCopy, CreditPrefabPath); }
        finally { UnityEngine.Object.DestroyImmediate(creditCopy); }
        var root = new GameObject("C14C28_EndScreens");
        try
        {
            GameObject resultCopy = UnityEngine.Object.Instantiate(result.gameObject, root.transform);
            GameObject credits = UnityEngine.Object.Instantiate(credit.gameObject, root.transform);
            resultCopy.name = "ResultCanvas"; credits.name = "CreditUI";
            Set(resultCopy.GetComponent<ResultUI>(), "_creditUI", credits.GetComponent<CreditUI>());
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static void ConfigureMainMenu(TMP_FontAsset font)
    {
        Scene main = SceneManager.GetSceneByPath(MainScene);
        bool opened = !main.isLoaded;
        if (opened) main = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Additive);
        try
        {
            MenuUI menu = Find<MenuUI>(main);
            if (!menu) throw new InvalidOperationException("MainMenu 找不到 MenuUI。");
            CreditUI credit = Find<CreditUI>(main);
            if (!credit)
                credit = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CreditPrefabPath), main)).GetComponent<CreditUI>();
            Set(menu, "creditUI", credit);
            Transform source = null, existing = null;
            foreach (GameObject root in main.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "InfoButton") source = t;
                    if (t.name == "CreditButton") existing = t;
                }
            if (!source) throw new InvalidOperationException("主選單找不到 InfoButton，未猜測按鈕位置。");
            GameObject buttonGo = existing ? existing.gameObject : UnityEngine.Object.Instantiate(source.gameObject, source.parent);
            buttonGo.name = "CreditButton";
            var r = buttonGo.GetComponent<RectTransform>();
            r.anchoredPosition = new Vector2(0, -220);
            Button button = buttonGo.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            UnityEventTools.AddPersistentListener(button.onClick, menu.OpenCredits);
            TMP_Text label = buttonGo.GetComponentInChildren<TMP_Text>(true);
            if (label)
            {
                label.text = "製作團隊"; label.font = font; label.fontSharedMaterial = font.material;
                label.fontSize = 34; label.alignment = TextAlignmentOptions.Center;
            }
            EditorUtility.SetDirty(menu); EditorUtility.SetDirty(button);
            if (PrefabUtility.IsPartOfPrefabInstance(menu)) PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
            EditorSceneManager.MarkSceneDirty(main);
            if (!EditorSceneManager.SaveScene(main)) throw new InvalidOperationException("MainMenu 儲存失敗。");
        }
        finally { if (opened) EditorSceneManager.CloseScene(main, true); }
    }

    private static T Find<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T value = root.GetComponentInChildren<T>(true);
            if (value) return value;
        }
        return null;
    }
    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int split = path.LastIndexOf('/'); Folder(path.Substring(0, split));
        AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
    }
    private static void Set(UnityEngine.Object target, string name, UnityEngine.Object value)
    {
        var so = new SerializedObject(target); so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(target);
    }
    private static void Place(RectTransform r, Vector2 position, Vector2 size)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
        r.anchoredPosition = position; r.sizeDelta = size;
    }
    private static TMP_Text Label(Transform parent, string name, TMP_FontAsset font, string text, float size, Vector2 box, Vector2 position)
    {
        Transform existing = parent.Find(name);
        TMP_Text label = existing ? existing.GetComponent<TMP_Text>() : CUIBuilder.Text(parent, name, box, position, text, size, font);
        Place(label.rectTransform, position, box);
        label.font = font; label.fontSharedMaterial = font.material; label.fontSize = size; label.text = text;
        label.alignment = TextAlignmentOptions.Center; label.richText = false; label.margin = Vector4.zero;
        return label;
    }
    private static Image Image(Transform parent, string name, Vector2 size, Vector2 position, Color color)
    {
        Transform existing = parent.Find(name);
        Image image = existing ? existing.GetComponent<Image>() : CUIBuilder.Image(parent, name, size, position, color);
        Place(image.rectTransform, position, size); image.color = color; image.raycastTarget = false;
        return image;
    }
    private static Button Button(Transform parent, string name, TMP_FontAsset font, string text, Vector2 size, Vector2 position)
    {
        Transform existing = parent.Find(name);
        Button button = existing ? existing.GetComponent<Button>() : CUIBuilder.Button(parent, name, size, position, text, font);
        Place(button.GetComponent<RectTransform>(), position, size);
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        label.font = font; label.fontSharedMaterial = font.material; label.fontSize = 34; label.text = text; label.alignment = TextAlignmentOptions.Center;
        return button;
    }
    /// <summary>只在編輯模式檢查結算資料、按鈕資格與 Credit，不觸發換場或網址。</summary>
    [MenuItem("Smokee/C14 C16 C28/2 檢查資料接線與結算顯示")]
    public static void Checks()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("請停止 Play。");
        var report = new StringBuilder();
        int count = 0;
        Action<bool, string> check = (ok, message) => { count++; report.AppendLine((ok ? "PASS " : "FAIL ") + message); };
        CreditData data = AssetDatabase.LoadAssetAtPath<CreditData>(DataPath);
        check(data && data.Members.Count == 3 && data.Members[0].Name == "胡妤安" && data.Members[1].Name == "胡雅琦" && data.Members[2].Name == "連祤亘" && data.Instructor == "吳岱芸", "正式組員與老師");
        check(data && !data.HasSurvey, "問卷留空、沒有可開啟連結");
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            ResultUI result = root.GetComponentInChildren<ResultUI>(true);
            CreditUI credit = root.GetComponentInChildren<CreditUI>(true);
            check(result && credit, "交付範本含結算及 Credit");
            check(result.GetComponent<CanvasScaler>().referenceResolution == new Vector2(1920, 1080) && result.GetComponent<Canvas>().sortingOrder == 500, "結算畫布解析度與顯示層級");
            var so = new SerializedObject(result);
            foreach (string field in new[] { "_panel", "_titleText", "_statsText", "_gradeText", "_rankTitleText", "_retryButton", "_restartButton", "_menuButton", "_creditsButton", "_creditUI" })
                check(so.FindProperty(field).objectReferenceValue, "結算接線 " + field);
            TMP_Text grade = so.FindProperty("_gradeText").objectReferenceValue as TMP_Text;
            TMP_Text title = so.FindProperty("_rankTitleText").objectReferenceValue as TMP_Text;
            Button retry = so.FindProperty("_retryButton").objectReferenceValue as Button;
            Button credits = so.FindProperty("_creditsButton").objectReferenceValue as Button;
            foreach (float hp in new[] { 100f, 80f, 60f, 40f, 0f })
            {
                ScoreResult score = ScoreCalculator.Calculate(true, hp, 100, 270, 0);
                result.ShowResult(score);
                check(grade.text == score.Grade && title.text == score.Title && !retry.gameObject.activeSelf && credits.gameObject.activeSelf, "核心勝利等第 " + score.Grade);
                Canvas.ForceUpdateCanvases();
                check(title.GetPreferredValues(title.text, title.rectTransform.rect.width, Mathf.Infinity).y <= title.rectTransform.rect.height + 1, "頭銜沒有超出高度 " + score.Grade);
            }
            ScoreResult loss = ScoreCalculator.Calculate(false, 0, 100, 815, 77);
            loss.CanRetryFromPhase3 = true;
            result.ShowResult(loss);
            check(retry.gameObject.activeSelf && !credits.gameObject.activeSelf && ResultUI.FormatStats(loss).Contains("總分　—") && !ResultUI.FormatStats(loss).Contains("暴露"), "第三階段失敗：重試、隱藏分數與暴露時間");
            loss.CanRetryFromPhase3 = false; result.ShowResult(loss);
            check(!retry.gameObject.activeSelf, "其他失敗沒有第三階段重試");
            result.ShowResult(ScoreCalculator.Calculate(true, 100, 100, 270, 0)); result.OpenCredits();
            check(credit.IsShowing && result.IsShowing, "勝利可開啟 Credit 且保留結算");
            var creditSo = new SerializedObject(credit);
            for (int i = 0; i < 3; i++)
            {
                credit.ShowPage(i);
                TMP_Text body = creditSo.FindProperty("_body").objectReferenceValue as TMP_Text;
                check(body.text == data.GetPage(i) && body.alignment == TextAlignmentOptions.TopLeft, "Credit 分頁 " + (i + 1));
                Button survey = creditSo.FindProperty("_survey").objectReferenceValue as Button;
                check(!survey.gameObject.activeSelf, "空問卷不顯示按鈕 " + (i + 1));
            }
            credit.Close(); check(!credit.IsShowing && result.IsShowing, "關閉 Credit 回到原結算");
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (!label) continue;
                Vector2 needed = label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity);
                check(needed.x <= label.rectTransform.rect.width + 1 && needed.y <= label.rectTransform.rect.height + 1, "按鈕文字完整且不換行 " + button.name);
            }
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0, "沒有遺失腳本 " + t.name);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Scene main = SceneManager.GetSceneByPath(MainScene);
        bool opened = !main.isLoaded;
        if (opened) main = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Additive);
        try
        {
            MenuUI menu = Find<MenuUI>(main);
            check(menu && new SerializedObject(menu).FindProperty("creditUI").objectReferenceValue, "主選單 Credit 接線");
            Button button = null;
            foreach (GameObject go in main.GetRootGameObjects())
                foreach (Button b in go.GetComponentsInChildren<Button>(true)) if (b.name == "CreditButton") button = b;
            check(button && button.onClick.GetPersistentEventCount() == 1 && button.onClick.GetPersistentMethodName(0) == "OpenCredits" && button.onClick.GetPersistentTarget(0) == menu, "主選單 Credit 按鈕事件");
        }
        finally { if (opened) EditorSceneManager.CloseScene(main, true); }
        MiniMap sourceMap = Find<MiniMap>(SceneManager.GetSceneByPath(TestScene));
        check(sourceMap, "C 測試場景保留原有小地圖");
        if (sourceMap)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject copy = UnityEngine.Object.Instantiate(sourceMap.gameObject);
            try
            {
                SceneManager.MoveGameObjectToScene(copy, preview);
                MiniMap map = copy.GetComponent<MiniMap>();
                var mapSo = new SerializedObject(map);
                RectTransform panel = mapSo.FindProperty("_panel").objectReferenceValue as RectTransform;
                RectTransform hit = mapSo.FindProperty("_compactHitArea").objectReferenceValue as RectTransform;
                Vector2 compact = mapSo.FindProperty("_compactSize").vector2Value;
                MethodInfo expand = typeof(MiniMap).GetMethod("SetExpanded", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (bool enlarged in new[] { false, true, false })
                {
                    expand.Invoke(map, new object[] { enlarged });
                    check(map.IsExpanded == enlarged && panel.anchorMin == (enlarged ? new Vector2(.5f, .5f) : new Vector2(0, 1)), "小地圖放大／縮回 " + enlarged);
                    check(hit.anchorMin == new Vector2(0, 1) && hit.anchoredPosition == new Vector2(20, -20) && hit.sizeDelta == compact, "感應區固定左上與普通尺寸 " + enlarged);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); EditorSceneManager.ClosePreviewScene(preview); }
        }
        File.WriteAllText("/tmp/C141628-checks.txt", report.ToString());
        if (report.ToString().Contains("FAIL ")) Debug.LogError("[C14 C16 C28] 編輯模式檢查有失敗，詳見 /tmp/C141628-checks.txt\n" + report);
        else Debug.Log("[C14 C16 C28] " + count + " 項編輯模式檢查完成；尚需使用者 Play 實測換場、NPC 熄菸與 Tab 操作。");
    }

    /// <summary>預覽勝利結果；不進入 Play、不儲存預覽狀態。</summary>
    [MenuItem("Smokee/C14 C16 C28/3 預覽勝利結算")]
    public static void PreviewWin() { Find<ResultUI>(SceneManager.GetActiveScene()).ShowResult(ScoreCalculator.Calculate(true, 80, 100, 270, 0)); }
    /// <summary>預覽可重新挑戰的失敗結算。</summary>
    [MenuItem("Smokee/C14 C16 C28/4 預覽第三階段失敗")]
    public static void PreviewLoss()
    {
        ScoreResult loss = ScoreCalculator.Calculate(false, 0, 100, 815, 77); loss.CanRetryFromPhase3 = true;
        Find<ResultUI>(SceneManager.GetActiveScene()).ShowResult(loss);
    }
    /// <summary>預覽製作團隊頁。</summary>
    [MenuItem("Smokee/C14 C16 C28/6 預覽製作團隊")]
    public static void PreviewCredits() { Find<CreditUI>(SceneManager.GetActiveScene()).Show(); }
    /// <summary>關閉結算預覽。</summary>
    [MenuItem("Smokee/C14 C16 C28/5 關閉結算預覽")]
    public static void ClosePreview() { Find<ResultUI>(SceneManager.GetActiveScene()).Hide(); Find<CreditUI>(SceneManager.GetActiveScene()).Close(); }
}
#endif
