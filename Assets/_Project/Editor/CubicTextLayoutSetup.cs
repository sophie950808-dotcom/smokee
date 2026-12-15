#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine.UI;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>只檢查 C 測試場景的 Cubic 字級與文字框。</summary>
public static class CubicTextLayoutSetup
{
    [Serializable] private class Report { public List<Row> Texts = new List<Row>(); }
    [Serializable] private class Row
    {
        public string Path, Text, Parent, Canvas, Alignment;
        public bool Active, Auto, Overflow;
        public float FontSize, Width, Height, PreferredWidth, PreferredHeight;
        public Vector2 AnchorsMin, AnchorsMax, Position, Size, ParentSize;
        public Vector4 Margin;
    }
    /// <summary>唯讀匯出目前場景（含尚未儲存的變更）的文字尺寸。</summary>
    [MenuItem("Smokee/C 字型預覽/檢查 C 文字排版")]
    public static void Inspect()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/_Project/Scenes/TestScene_C.unity") return;
        Canvas.ForceUpdateCanvases();
        var report = new Report();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                RectTransform r = text.rectTransform;
                var parent = r.parent as RectTransform;
                report.Texts.Add(new Row
                {
                    Path = PathOf(r), Alignment = text.alignment.ToString(), Text = text.text, Parent = parent ? parent.name : "", Canvas = text.canvas ? text.canvas.name : "",
                    Active = text.gameObject.activeInHierarchy, Auto = text.enableAutoSizing, Overflow = text.isTextOverflowing,
                    FontSize = text.fontSize, Width = r.rect.width, Height = r.rect.height,
                    PreferredWidth = text.preferredWidth, PreferredHeight = text.preferredHeight,
                    AnchorsMin = r.anchorMin, AnchorsMax = r.anchorMax, Position = r.anchoredPosition, Size = r.sizeDelta,
                    ParentSize = parent ? parent.rect.size : Vector2.zero, Margin = text.margin
                });
            }
        File.WriteAllText("/tmp/cubic-layout.json", JsonUtility.ToJson(report, true));
        Debug.Log("[Cubic] 文字尺寸已匯出，共 " + report.Texts.Count + " 個。");
    }
    /// <summary>放大字級並重整 C 場景實例；保留一次 Undo，完成後儲存 C 測試場景。</summary>
    [MenuItem("Smokee/C 字型預覽/放大並整理 C 文字排版")]
    public static void ApplyReadableLayout()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/_Project/Scenes/TestScene_C.unity")
        {
            EditorUtility.DisplayDialog("Cubic", "請停止 Play 並開啟 TestScene_C。", "知道了");
            return;
        }
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/UI/Fonts/Cubic_11_Pixel.asset");
        if (!font) throw new InvalidOperationException("請先套用 Cubic 字型。");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("C 測試場景放大字級與整理版面");
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c is RectTransform || c is TMP_Text || c is MiniMap || c is CubicFontPreview)
                    Undo.RecordObject(c, "Cubic 大字排版");
                if (c is MiniMap map)
                {
                    var so = new SerializedObject(map);
                    so.FindProperty("_compactSize").vector2Value = new Vector2(420, 530);
                    so.FindProperty("_expandedSize").vector2Value = new Vector2(800, 860);
                    so.ApplyModifiedProperties();
                    // 編輯模式先顯示放大後的普通尺寸，執行時仍沿用 MiniMap 的切換功能。
                    var panel = so.FindProperty("_panel").objectReferenceValue as RectTransform;
                    if (panel) panel.sizeDelta = new Vector2(420, 530);
                }
                if (c is CubicFontPreview preview) { preview.EnableReadableLayout(); EditorUtility.SetDirty(preview); }
                if (c is MonoBehaviour mb)
                {
                    var script = MonoScript.FromMonoBehaviour(mb);
                    string path = script ? AssetDatabase.GetAssetPath(script) : "";
                    if (path.StartsWith("Assets/_Project/Scripts/UI/", StringComparison.Ordinal))
                    {
                        var so = new SerializedObject(mb);
                        var field = so.FindProperty("_font") ?? so.FindProperty("Font");
                        if (field != null && field.propertyType == SerializedPropertyType.ObjectReference)
                        {
                            Undo.RecordObject(mb, "Cubic 測試字型接線");
                            field.objectReferenceValue = font;
                            so.ApplyModifiedProperties();
                            if (PrefabUtility.IsPartOfPrefabInstance(mb)) PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
                        }
                    }
                }
            }
            CubicTestTypography.Containers(root);
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                t.font = font; t.fontSharedMaterial = font.material;
                CubicTestTypography.Apply(t);
            }
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
                if (c is RectTransform || c is TMP_Text || c is MiniMap || c is CubicFontPreview)
                {
                    EditorUtility.SetDirty(c);
                    if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                }
        }
        Undo.CollapseUndoOperations(group);
        Canvas.ForceUpdateCanvases();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("TestScene_C 儲存失敗。");
        Inspect();
        ValidateLayout();
    }

    /// <summary>檢查現有文字框及 C27 全部台詞；只測量排版，不進入 Play。</summary>
    [MenuItem("Smokee/C 字型預覽/驗證 C 文字框尺寸")]
    public static void ValidateLayout()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/_Project/Scenes/TestScene_C.unity") return;
        var report = new StringBuilder();
        int checkedCount = 0, issues = 0;
        Canvas.ForceUpdateCanvases();
        foreach (var root in scene.GetRootGameObjects())
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (string.IsNullOrEmpty(t.text)) continue;
                var r = t.rectTransform.rect;
                if (r.width <= 0 || r.height <= 0) continue;
                float width = r.width - t.margin.x - t.margin.z;
                float height = r.height - t.margin.y - t.margin.w;
                Vector2 needed = t.GetPreferredValues(t.text, width, Mathf.Infinity);
                checkedCount++;
                if (needed.x > width + 1 || needed.y > height + 1)
                {
                    issues++;
                    report.AppendLine(CubicTestTypography.PathOf(t.transform) + " needs " + needed + " in " + new Vector2(width, height));
                }
            }
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/UI/Fonts/Cubic_11_Pixel.asset");
        var database = AssetDatabase.LoadAssetAtPath<AmbientDialogueDatabase>(C27AmbientDialogueData.DatabasePath);
        var scratch = new GameObject("Cubic text measurement", typeof(RectTransform));
        scratch.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var t = scratch.AddComponent<TextMeshProUGUI>(); t.font = font; t.fontSize = 34;
            t.lineSpacing = 4; t.paragraphSpacing = 8;
            if (database && database.Entries != null)
                foreach (var e in database.Entries)
                {
                    float width = Mathf.Clamp(t.GetPreferredValues(e.Text, Mathf.Infinity, Mathf.Infinity).x + 48, 220, 640);
                    float height = t.GetPreferredValues(e.Text, width - 48, Mathf.Infinity).y;
                    checkedCount++;
                    if (height > 180) { issues++; report.AppendLine("Bubble " + e.Id + " height " + height); }
                }
            string[] folders = { "Assets/_Project/ScriptableObjects" };
            foreach (string guid in AssetDatabase.FindAssets("t:DialogueData", folders))
            {
                var d = AssetDatabase.LoadAssetAtPath<DialogueData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!d || d.Lines == null) continue;
                foreach (var line in d.Lines)
                    Measure(t, d.name, line.Text, 44, 1560, 218, true, report, ref checkedCount, ref issues);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:HealthItemData", folders))
            {
                var d = AssetDatabase.LoadAssetAtPath<HealthItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!d) continue;
                Measure(t, d.name + " title", d.AcquiredTitle, 48, 1440, 110, true, report, ref checkedCount, ref issues);
                string body = d.EducationText + "\n\n使用時應依照醫療專業人員或產品使用說明正確使用。"
                    + (d.ShowPhase3Note ? "\n此道具將於第三階段使用。" : "");
                Measure(t, d.name + " body", body, 36, 1340, 360, true, report, ref checkedCount, ref issues);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:MedicalRecordData", folders))
            {
                var d = AssetDatabase.LoadAssetAtPath<MedicalRecordData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!d || d.Entries == null) continue;
                var body = new StringBuilder();
                foreach (var e in d.Entries) body.Append(e.Date).Append("\n症狀：").Append(e.Symptoms).Append("\n建議：").Append(e.Advice).Append("\n\n");
                Measure(t, d.name, body.ToString(), 36, 1320, 560, true, report, ref checkedCount, ref issues);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:MiniGameSettings", folders))
            {
                var d = AssetDatabase.LoadAssetAtPath<MiniGameSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (!d) continue;
                foreach (var round in d.Rounds)
                {
                    Measure(t, "Word challenge", round.Challenge + "\n（點擊敲碎這句話）", 36, 1420, 146, true, report, ref checkedCount, ref issues);
                    Measure(t, "Word hint", round.Hint, 36, 1240, 145, true, report, ref checkedCount, ref issues);
                    foreach (string word in round.Tokens) Measure(t, "Word token", word, 36, 225, 75, false, report, ref checkedCount, ref issues);
                }
                foreach (var photo in d.Photos)
                    Measure(t, "Photo caption", photo.Caption + "\n" + photo.Year, 34, 270, 230, true, report, ref checkedCount, ref issues);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:C25DialogueCatalog", folders))
            {
                var d = AssetDatabase.LoadAssetAtPath<C25DialogueCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (!d || d.Segments == null) continue;
                foreach (var segment in d.Segments)
                    if (segment.Options != null)
                        foreach (string option in segment.Options)
                            Measure(t, "Choice option", option, 36, 1240, 92, true, report, ref checkedCount, ref issues);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:NarrationData", folders))
            {
                var d = AssetDatabase.LoadAssetAtPath<NarrationData>(AssetDatabase.GUIDToAssetPath(guid));
                if (d && d.Lines != null)
                    foreach (string line in d.Lines) Measure(t, "Narration", line, 48, 1500, 240, true, report, ref checkedCount, ref issues);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:DynamicHintData", folders))
            {
                var d = AssetDatabase.LoadAssetAtPath<DynamicHintData>(AssetDatabase.GUIDToAssetPath(guid));
                if (d) Measure(t, "Battle hint", d.Text, 44, 1500, 140, true, report, ref checkedCount, ref issues);
            }
            Measure(t, "Boss guide", "剩餘吸菸者：4 / 4（靠近按 E 掐熄菸頭，阻止大煙怪回血）\n最終決戰 → 靠近【左鍵】近戰，或滾輪切【遠程攻擊】按右鍵打倒它！", 34, 1420, 128, true, report, ref checkedCount, ref issues);
        }
        finally { UnityEngine.Object.DestroyImmediate(scratch); }
        report.Insert(0, "Measured " + checkedCount + " texts; size issues: " + issues + "\n");
        File.WriteAllText("/tmp/cubic-layout-validation.txt", report.ToString());
        if (issues > 0) Debug.LogWarning("[Cubic] " + report);
        else Debug.Log("[Cubic] " + report);
    }

    /// <summary>只修正 C 測試場景的煙霧警示對齊並儲存。</summary>
    [MenuItem("Smokee/C 字型預覽/置中煙霧警示")]
    public static void CenterExposureWarning()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/_Project/Scenes/TestScene_C.unity")
            throw new InvalidOperationException("請停止 Play 並開啟 TestScene_C。");
        TMP_Text warning = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
                if (CubicTestTypography.PathOf(t.transform) == "HUD/ExposureWarningText") warning = t;
        if (!warning) throw new InvalidOperationException("找不到 HUD 的煙霧警示。");
        Undo.RecordObjects(new UnityEngine.Object[] { warning, warning.rectTransform }, "置中煙霧警示");
        CubicTestTypography.Apply(warning);
        EditorUtility.SetDirty(warning);
        EditorUtility.SetDirty(warning.rectTransform);
        if (PrefabUtility.IsPartOfPrefabInstance(warning))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(warning);
            PrefabUtility.RecordPrefabInstancePropertyModifications(warning.rectTransform);
        }
        Canvas.ForceUpdateCanvases();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("TestScene_C 儲存失敗。");
        Debug.Log("[Cubic] 煙霧警示已置中：" + warning.alignment + "，內距：" + warning.margin, warning);
    }

    /// <summary>只調整 C 場景文字的對齊和按鈕內距，不重設字級與其他版面。</summary>
    [MenuItem("Smokee/C 字型預覽/修正 C 文字對齊")]
    public static void AlignAllTexts()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/_Project/Scenes/TestScene_C.unity")
            throw new InvalidOperationException("請停止 Play 並開啟 TestScene_C。");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("C 測試場景文字對齊");
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                Undo.RecordObjects(new UnityEngine.Object[] { t, t.rectTransform }, "修正文字對齊");
                CubicTestTypography.Align(t);
                EditorUtility.SetDirty(t);
                EditorUtility.SetDirty(t.rectTransform);
                if (PrefabUtility.IsPartOfPrefabInstance(t))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t.rectTransform);
                }
            }
        Undo.CollapseUndoOperations(group);
        Canvas.ForceUpdateCanvases();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("TestScene_C 儲存失敗。");
        ValidateAlignment();
        ValidateLayout();
    }

    /// <summary>檢查每個文字的對齊方式，以及按鈕、氣泡文字框的幾何中心。</summary>
    [MenuItem("Smokee/C 字型預覽/檢查 C 文字對齊")]
    public static void ValidateAlignment()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/_Project/Scenes/TestScene_C.unity") return;
        Canvas.ForceUpdateCanvases();
        var report = new StringBuilder();
        int count = 0, issues = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                count++;
                string path = CubicTestTypography.PathOf(t.transform);
                var expected = CubicTestTypography.ExpectedAlignment(t);
                if (t.alignment != expected)
                {
                    issues++;
                    report.AppendLine(path + ": " + t.alignment + " -> " + expected);
                }
                bool inButton = t.transform.parent && t.transform.parent.GetComponent<Button>();
                bool inBubble = path.Contains("BubbleCanvas/") && t.name == "Text";
                if (!inButton && !inBubble) continue;
                var parent = t.rectTransform.parent as RectTransform;
                Vector2 delta = parent.InverseTransformPoint(t.rectTransform.TransformPoint(t.rectTransform.rect.center));
                delta -= parent.rect.center;
                if (delta.sqrMagnitude > 1f)
                {
                    issues++;
                    report.AppendLine(path + " center offset: " + delta);
                }
                if (Mathf.Abs(t.margin.x - t.margin.z) > .1f || Mathf.Abs(t.margin.y - t.margin.w) > .1f)
                {
                    issues++;
                    report.AppendLine(path + " asymmetric text margins: " + t.margin);
                }
            }
        report.Insert(0, "Alignment checked " + count + " texts; issues: " + issues + "\n");
        File.WriteAllText("/tmp/cubic-alignment-validation.txt", report.ToString());
        Debug.Log("[Cubic] " + report);
    }

    private static void Measure(TMP_Text text, string name, string value, float size, float width, float height,
        bool wrap, StringBuilder report, ref int count, ref int issues)
    {
        if (string.IsNullOrEmpty(value)) return;
        text.fontSize = size;
        text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        Vector2 needed = text.GetPreferredValues(value, width, Mathf.Infinity);
        count++;
        if (needed.x > width + 1 || needed.y > height + 1)
        {
            issues++;
            report.AppendLine(name + " needs " + needed + " in " + new Vector2(width, height));
        }
    }

    private static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }
}
#endif
