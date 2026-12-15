using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A21 用的 Editor 選單工具（Unity 上方選單 Tools/Smokee/A21 ...）。
/// 選單 1「GameScene 放入動態提示」：對「目前開啟的 GameScene」做以下事情（不會自動存檔，檢查後請自己按 Ctrl+S）：
/// 1. 場景最上層放 C 的 Interfaces.prefab（裡面有 DynamicHintUI、HotbarUI、ChoiceUI 等；I6 第 1 項），已有就跳過
/// 2. HotbarUI 的 Legacy View 接上場景裡的 InventoryUI（已經接好的不覆蓋）
/// 3. 取消勾選 Interfaces 上的 NarrationUI 元件（A21 A 決定：旁白維持 B 的對話框，不用 C 的全螢幕旁白）
/// 4. GameManager 物件加上 BossHintDirector（I6 第 4 項），場景裡已有就跳過
/// 可以重複執行，不會重複產生物件；整個動作可以用 Ctrl+Z 復原。
/// 選單 2「清理舊 UI」：GameScene、TestScene_C 拿掉舊物件並存檔，再刪除 C2OpeningDialog、RulesIntroWindow、HelpPromptUI 與 C 的舊測試腳本（I5 問題 4、6、7）。
/// </summary>
public static class A21CleanupTools
{
    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";
    private const string InterfacesPrefabPath = "Assets/_Project/Prefabs/C1826/Interfaces.prefab";

    /// <summary>選單：在 GameScene 放入 C 的 Interfaces（含 DynamicHintUI）與 A 的 BossHintDirector，讓第三階段動態提示出現。</summary>
    [MenuItem("Tools/Smokee/A21 - GameScene 放入動態提示（Interfaces＋BossHintDirector）")]
    public static void PlaceDynamicHintsMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("請先停止 Play", "這個工具要在沒有按 Play 的時候執行。", "好");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != GameScenePath)
        {
            EditorUtility.DisplayDialog("請先開啟 GameScene",
                "這個工具只處理 GameScene。\n請先在 Project 視窗雙擊開啟：\n" + GameScenePath, "好");
            return;
        }

        string report = "";
        Undo.SetCurrentGroupName("A21 GameScene 放入動態提示");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Interfaces.prefab（裡面有 DynamicHintUI）
        HotbarUI hotbar = null;
        DynamicHintUI existingHint = Object.FindFirstObjectByType<DynamicHintUI>(FindObjectsInactive.Include);
        if (existingHint != null)
        {
            report += "・場景裡已經有 DynamicHintUI（" + existingHint.transform.root.name + "），沒有再放 Interfaces。\n";
            hotbar = Object.FindFirstObjectByType<HotbarUI>(FindObjectsInactive.Include);
        }
        else
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InterfacesPrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("找不到 Prefab", "找不到 " + InterfacesPrefabPath + "，什麼都沒有改。", "好");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = "Interfaces";
            Undo.RegisterCreatedObjectUndo(instance, "放入 Interfaces");
            hotbar = instance.GetComponentInChildren<HotbarUI>(true);
            report += "・已在場景最上層放入 Interfaces。\n";
        }

        // 2. HotbarUI.LegacyView → InventoryUI
        if (hotbar == null)
        {
            report += "・⚠ 找不到 HotbarUI，Legacy View 沒有接（請告訴 A）。\n";
        }
        else if (hotbar.LegacyView != null)
        {
            report += "・HotbarUI 的 Legacy View 已經接好，沒有改。\n";
        }
        else
        {
            InventoryUI inventoryUI = Object.FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
            if (inventoryUI == null)
            {
                report += "・⚠ 場景裡找不到 InventoryUI，HotbarUI 的 Legacy View 沒有接。\n";
            }
            else
            {
                Undo.RecordObject(hotbar, "接上 Legacy View");
                hotbar.LegacyView = inventoryUI;
                PrefabUtility.RecordPrefabInstancePropertyModifications(hotbar);
                report += "・HotbarUI 的 Legacy View 已接上 " + inventoryUI.name + "。\n";
            }
        }

        // 2b. 關掉 C 的 NarrationUI 元件（A 決定：序章、故事旁白維持 B 的對話框）。
        // NarrationUI 和其他 UI 掛在同一個 Interfaces 物件上，所以只取消勾選元件、不關物件；
        // B 的 PrologueSequence／OpeningSequence／StoryEventDirector 看到元件沒啟用就會退回 DialogueUI。
        NarrationUI narration = Object.FindFirstObjectByType<NarrationUI>(FindObjectsInactive.Include);
        if (narration == null)
        {
            report += "・場景裡沒有 NarrationUI，不用關。\n";
        }
        else if (!narration.enabled)
        {
            report += "・NarrationUI 已經是關掉的，沒有改。\n";
        }
        else
        {
            Undo.RecordObject(narration, "關掉 NarrationUI");
            narration.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(narration);
            report += "・已關掉 NarrationUI 元件（旁白改回 B 的對話框）。\n";
        }

        // 3. BossHintDirector 加在 GameManager 物件上
        BossHintDirector existingDirector = Object.FindFirstObjectByType<BossHintDirector>(FindObjectsInactive.Include);
        if (existingDirector != null)
        {
            report += "・場景裡已經有 BossHintDirector（" + existingDirector.name + "），沒有再加。\n";
        }
        else
        {
            GameManager gameManager = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            if (gameManager == null)
            {
                report += "・⚠ 場景裡找不到 GameManager，BossHintDirector 沒有加。\n";
            }
            else
            {
                Undo.AddComponent<BossHintDirector>(gameManager.gameObject);
                report += "・已在 " + gameManager.name + " 物件加上 BossHintDirector（全部用預設值）。\n";
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[A21CleanupTools] GameScene 放入動態提示：\n" + report);
        EditorUtility.DisplayDialog("完成（還沒存檔）",
            report + "\n確認沒問題後請按 Ctrl+S 存檔。", "好");
    }

    // ═══════════════════════ 選單 2：清理舊 UI（I5 問題 4、6、7） ═══════════════════════

    /// <summary>要刪除的腳本與 Prefab（I5 問題 4：C2OpeningDialog；問題 6：C23 RulesIntroWindow 與測試；問題 7：HelpPromptUI）。</summary>
    private static readonly string[] DeletePaths =
    {
        "Assets/_Project/Scripts/UI/C2OpeningDialog.cs",
        "Assets/_Project/Scripts/UI/C2OpeningDialogPreview.cs",
        "Assets/_Project/Editor/C2OpeningDialogSetup.cs",
        "Assets/_Project/Scripts/UI/RulesIntroWindow.cs",
        "Assets/_Project/Scripts/UI/C12BossUITest.cs",
        "Assets/_Project/Scripts/UI/Editor/C12BossUISetup.cs",
        "Assets/_Project/Scripts/UI/C13MiniMapTest.cs",
        "Assets/_Project/Scripts/UI/Editor/C13MiniMapSetup.cs",
        "Assets/_Project/Scripts/UI/HelpPromptUI.cs",
        "Assets/_Project/Scripts/UI/C9HelpPromptTest.cs",
        "Assets/_Project/Scripts/UI/C9TestInteractable.cs",
        "Assets/_Project/Scripts/UI/Editor/C9HelpPromptSetup.cs",
        "Assets/_Project/Prefabs/C2OpeningDialog.prefab",
        "Assets/_Project/Prefabs/RulesIntroWindow.prefab",
        "Assets/_Project/Prefabs/HelpPromptUI.prefab",
    };

    /// <summary>要先清掉舊物件的場景（GameScene 是 B 的、TestScene_C 是 C 的，A21 經 A 同意代改）。</summary>
    private static readonly string[] CleanScenePaths =
    {
        "Assets/_Project/Scenes/GameScene.unity",
        "Assets/_Project/Scenes/TestScene_C.unity",
    };

    /// <summary>
    /// 選單：先從 GameScene、TestScene_C 拿掉用到舊 UI 的物件（存檔），再用 Unity 的方式刪除舊腳本與 Prefab（.meta 一起刪）。
    /// 物件整個刪除的條件：它和子物件上只有「要刪的腳本」或 Unity 內建 UI 元件；否則只移除那個腳本元件（例如玩家在它底下時）。
    /// </summary>
    [MenuItem("Tools/Smokee/A21 - 清理舊 UI（C2OpeningDialog、RulesIntroWindow、HelpPromptUI 與 C 的舊測試）")]
    public static void CleanOldUiMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("請先停止 Play", "這個工具要在沒有按 Play 的時候執行。", "好");
            return;
        }

        string list = "";
        foreach (string path in DeletePaths)
        {
            list += "・" + path.Replace("Assets/_Project/", "") + "\n";
        }
        if (!EditorUtility.DisplayDialog("A21 清理舊 UI",
                "會做這些事（刪除的檔案可以從 GitHub Desktop 救回）：\n\n" +
                "1. 打開 GameScene、TestScene_C，拿掉用到下面腳本的物件並存檔\n" +
                "2. 刪除這 " + DeletePaths.Length + " 個檔案：\n" + list +
                "\n要繼續嗎？", "繼續", "取消"))
        {
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;
        var deleteScriptPaths = new System.Collections.Generic.HashSet<string>();
        var deletePrefabPaths = new System.Collections.Generic.HashSet<string>();
        foreach (string path in DeletePaths)
        {
            if (path.EndsWith(".cs")) deleteScriptPaths.Add(path);
            else deletePrefabPaths.Add(path);
        }

        string report = "";
        foreach (string scenePath in CleanScenePaths)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                report += "・找不到 " + scenePath + "，跳過。\n";
                continue;
            }
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int removedObjects = 0;
            int removedComponents = 0;

            // (1) 舊 Prefab 的實例（最外層），整個刪掉
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null) continue;
                    GameObject go = t.gameObject;
                    if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                    string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                    if (deletePrefabPaths.Contains(prefabPath) && IsOnlyOldStuff(go, deleteScriptPaths))
                    {
                        Object.DestroyImmediate(go);
                        removedObjects++;
                    }
                }
            }

            // (2) 掛著要刪腳本的物件或元件
            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.gameObject.scene != scene) continue;
                if (!deleteScriptPaths.Contains(ScriptPath(mb))) continue;

                GameObject go = mb.gameObject;
                bool canDeleteObject = IsOnlyOldStuff(go, deleteScriptPaths)
                    && (!PrefabUtility.IsPartOfPrefabInstance(go) || PrefabUtility.IsOutermostPrefabInstanceRoot(go));
                string label = go.name + " 的 " + mb.GetType().Name;
                try
                {
                    if (canDeleteObject)
                    {
                        Object.DestroyImmediate(go);
                        removedObjects++;
                    }
                    else
                    {
                        Object.DestroyImmediate(mb);
                        removedComponents++;
                    }
                }
                catch (System.Exception e)
                {
                    report += "・⚠ " + label + " 拿不掉（" + e.Message + "），請手動刪除或告訴 A。\n";
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report += "・" + System.IO.Path.GetFileNameWithoutExtension(scenePath) + "：刪除 " + removedObjects
                      + " 個物件、移除 " + removedComponents + " 個元件，已存檔。\n";
        }

        // (3) 刪檔（一次刪完再編譯，中間不會出現紅字）
        int deleted = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string path in DeletePaths)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) == null)
                {
                    report += "・" + path + " 已經不存在，跳過。\n";
                    continue;
                }
                if (AssetDatabase.DeleteAsset(path)) deleted++;
                else report += "・⚠ 刪除失敗：" + path + "\n";
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.Refresh();
        report += "・刪除 " + deleted + " 個檔案（含 .meta）。\n";

        if (!string.IsNullOrEmpty(originalScenePath) && AssetDatabase.LoadAssetAtPath<SceneAsset>(originalScenePath) != null)
        {
            EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
        }

        Debug.Log("[A21CleanupTools] 清理舊 UI：\n" + report);
        EditorUtility.DisplayDialog("A21 清理完成", report +
            "\n等 Unity 編譯完，確認 Console 沒有紅字後告訴 A（Claude），接著刪 PhaseManager 的兩個舊成員。", "好");
    }

    /// <summary>元件對應的腳本檔路徑（找不到回傳空字串）。</summary>
    private static string ScriptPath(MonoBehaviour mb)
    {
        MonoScript script = MonoScript.FromMonoBehaviour(mb);
        return script != null ? AssetDatabase.GetAssetPath(script) : "";
    }

    /// <summary>這個物件和所有子物件上，是否只有「要刪的腳本」或 Unity 內建元件（UnityEngine.*、TMPro.*）。有其他人的腳本就回傳 false。</summary>
    private static bool IsOnlyOldStuff(GameObject go, System.Collections.Generic.HashSet<string> deleteScriptPaths)
    {
        foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue; // Missing Script 不擋
            if (deleteScriptPaths.Contains(ScriptPath(mb))) continue;
            string ns = mb.GetType().Namespace ?? "";
            if (ns.StartsWith("UnityEngine") || ns.StartsWith("TMPro")) continue;
            return false;
        }
        return true;
    }
}
