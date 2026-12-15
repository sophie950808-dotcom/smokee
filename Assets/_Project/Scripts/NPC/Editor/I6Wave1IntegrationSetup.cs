using System;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// I6 一鍵整合工具：把第一波新 Prefab 與元件安全放進 GameScene。
/// 包含：
/// 1. 放入 C1826 的 Interfaces.prefab 至 _UI，並將 HotbarUI.LegacyView 接到 InventoryUI。
/// 2. 放入 C1826 的 MiniGameHost.prefab 至 _UI。
/// 3. 將 C1826 的 NpcStatusIcon.prefab 掛到 NPC_Boy、NPC_Girl、NPC_Grandma 底下。
/// 4. 將 A29 的 BossHintDirector 掛到 GameManager 物件上。
/// 5. 將 C19 的 MedicalRecord_Fictional.asset 接到 Story2_GirlAndFriends.asset 的病歷步驟。
/// 6. 停用（SetActive false，保留備份）舊的 RulesIntroWindow 與 C2OpeningDialog。
/// 7. 驗證場景中 EventSystem 與 StoryEventDirector 設定。
/// </summary>
public static class I6Wave1IntegrationSetup
{
    private const string InterfacesPrefabPath = "Assets/_Project/Prefabs/C1826/Interfaces.prefab";
    private const string MiniGameHostPrefabPath = "Assets/_Project/Prefabs/C1826/MiniGameHost.prefab";
    private const string NpcStatusIconPrefabPath = "Assets/_Project/Prefabs/C1826/NpcStatusIcon.prefab";
    private const string MedicalRecordAssetPath = "Assets/_Project/ScriptableObjects/C1826/MedicalRecord_Fictional.asset";
    private const string Story2AssetPath = "Assets/_Project/ScriptableObjects/Story2_GirlAndFriends.asset";

    [MenuItem("Smokee/I6：一鍵整合第一波新 Prefab 進 GameScene")]
    public static void IntegrateWave1Prefabs()
    {
        var report = new StringBuilder();
        var warnings = new StringBuilder();

        // 0. 找 _UI 容器
        GameObject uiRoot = GameObject.Find("_UI");
        Transform uiParent = uiRoot != null ? uiRoot.transform : null;
        if (uiParent == null)
        {
            warnings.AppendLine("• 找不到 `_UI` 物件，新 UI Prefab 將放在場景最外層。");
        }

        // 1. 放入 Interfaces.prefab 並接上 HotbarUI.LegacyView -> InventoryUI
        IntegrateInterfacesPrefab(uiParent, report, warnings);

        // 2. 放入 MiniGameHost.prefab
        IntegrateMiniGameHostPrefab(uiParent, report, warnings);

        // 3. 掛上 NpcStatusIcon.prefab 到三位故事 NPC
        IntegrateNpcStatusIcon("NPC_Boy", report, warnings);
        IntegrateNpcStatusIcon("NPC_Girl", report, warnings);
        IntegrateNpcStatusIcon("NPC_Grandma", report, warnings);

        // 4. 掛上 BossHintDirector 到 GameManager
        IntegrateBossHintDirector(report, warnings);

        // 5. 接上故事二的 MedicalRecord_Fictional.asset
        WireStory2MedicalRecord(report, warnings);

        // 6. 停用舊 UI（RulesIntroWindow、C2OpeningDialog）
        DisableLegacyObject<RulesIntroWindow>("RulesIntroWindow", report);
        DisableLegacyObject<C2OpeningDialog>("C2OpeningDialog", report);

        // 7. 調高 HUD 裡的 TaskHint 高度，避免第三階段被 HotbarUI 蓋住
        AdjustHudTaskHintPosition(report, warnings);

        // 8. 防呆檢查：EventSystem 與 StoryEventDirector
        if (UnityEngine.Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        {
            warnings.AppendLine("• 場景中沒有 EventSystem，滑鼠可能無法點擊新 UI。");
        }

        var director = UnityEngine.Object.FindFirstObjectByType<StoryEventDirector>(FindObjectsInactive.Include);
        if (director == null)
        {
            warnings.AppendLine("• 場景中找不到 StoryEventDirector，請確認你在 GameScene。");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string summary = report.ToString();
        if (warnings.Length > 0)
        {
            summary += "\n⚠ 注意事項：\n" + warnings;
        }
        summary += "\n記得按 Ctrl + S 儲存 GameScene 喔！";

        Debug.Log("[I6 整合完成]\n" + summary);
        EditorUtility.DisplayDialog("I6 第一波 Prefab 整合完成", summary, "太棒了，我去按 Ctrl+S 存檔");
    }

    private static void IntegrateInterfacesPrefab(Transform uiParent, StringBuilder report, StringBuilder warnings)
    {
        ChoiceUI existingChoice = UnityEngine.Object.FindFirstObjectByType<ChoiceUI>(FindObjectsInactive.Include);
        if (existingChoice == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InterfacesPrefabPath);
            if (prefab == null)
            {
                warnings.AppendLine($"• 找不到 {InterfacesPrefabPath}。");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, uiParent);
            Undo.RegisterCreatedObjectUndo(instance, "I6 Add Interfaces.prefab");
            report.AppendLine("✔ 已放入 Interfaces.prefab（含 ChoiceUI / NarrationUI / MedicalRecordUI / ItemAcquiredUI / HotbarUI / DynamicHintUI / NearbySmokerUI / CombatTextUI）");
        }
        else
        {
            report.AppendLine("✔ Interfaces.prefab（ChoiceUI）已存在於場景中，保留原物件");
        }

        // 接上 HotbarUI.LegacyView -> InventoryUI
        HotbarUI hotbar = UnityEngine.Object.FindFirstObjectByType<HotbarUI>(FindObjectsInactive.Include);
        InventoryUI inv = UnityEngine.Object.FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
        if (hotbar != null && inv != null)
        {
            if (hotbar.LegacyView != inv)
            {
                Undo.RecordObject(hotbar, "I6 Wire HotbarUI.LegacyView");
                hotbar.LegacyView = inv;
                EditorUtility.SetDirty(hotbar);
                report.AppendLine("✔ 已將 HotbarUI.LegacyView 接到 InventoryUI");
            }
            else
            {
                report.AppendLine("✔ HotbarUI.LegacyView 已接好 InventoryUI");
            }
        }
        else if (hotbar != null)
        {
            warnings.AppendLine("• 場景中找不到 InventoryUI，HotbarUI.LegacyView 尚未連接。");
        }
    }

    private static void IntegrateMiniGameHostPrefab(Transform uiParent, StringBuilder report, StringBuilder warnings)
    {
        MiniGameHost existing = UnityEngine.Object.FindFirstObjectByType<MiniGameHost>(FindObjectsInactive.Include);
        if (existing != null)
        {
            report.AppendLine("✔ MiniGameHost.prefab 已存在於場景中，保留原物件");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MiniGameHostPrefabPath);
        if (prefab == null)
        {
            warnings.AppendLine($"• 找不到 {MiniGameHostPrefabPath}。");
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, uiParent);
        Undo.RegisterCreatedObjectUndo(instance, "I6 Add MiniGameHost.prefab");
        report.AppendLine("✔ 已放入 MiniGameHost.prefab（含 4 個小互動）");
    }

    private static void IntegrateNpcStatusIcon(string npcName, StringBuilder report, StringBuilder warnings)
    {
        GameObject npc = FindSceneObjectIncludingInactive(npcName);
        if (npc == null)
        {
            warnings.AppendLine($"• 場景中找不到 {npcName}，跳過掛載 NpcStatusIcon。");
            return;
        }

        NpcStatusIcon existing = npc.GetComponentInChildren<NpcStatusIcon>(true);
        if (existing != null)
        {
            report.AppendLine($"✔ {npcName} 已有 NpcStatusIcon，保留原物件");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcStatusIconPrefabPath);
        if (prefab == null)
        {
            warnings.AppendLine($"• 找不到 {NpcStatusIconPrefabPath}。");
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, npc.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(instance, $"I6 Add NpcStatusIcon to {npcName}");
        report.AppendLine($"✔ 已將 NpcStatusIcon.prefab 掛到 {npcName} 底下");
    }

    private static void IntegrateBossHintDirector(StringBuilder report, StringBuilder warnings)
    {
        BossHintDirector existing = UnityEngine.Object.FindFirstObjectByType<BossHintDirector>(FindObjectsInactive.Include);
        if (existing != null)
        {
            report.AppendLine($"✔ BossHintDirector 已掛在 {existing.gameObject.name} 上");
            return;
        }

        GameManager gm = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
        if (gm == null)
        {
            warnings.AppendLine("• 場景中找不到 GameManager，無法掛載 BossHintDirector。");
            return;
        }

        Undo.AddComponent<BossHintDirector>(gm.gameObject);
        EditorUtility.SetDirty(gm.gameObject);
        report.AppendLine($"✔ 已將 BossHintDirector 掛到 {gm.gameObject.name} 上");
    }

    private static void WireStory2MedicalRecord(StringBuilder report, StringBuilder warnings)
    {
        StoryEventData story2 = AssetDatabase.LoadAssetAtPath<StoryEventData>(Story2AssetPath);
        ScriptableObject medicalRecord = AssetDatabase.LoadAssetAtPath<ScriptableObject>(MedicalRecordAssetPath);
        if (story2 == null)
        {
            warnings.AppendLine($"• 找不到 {Story2AssetPath}。");
            return;
        }
        if (medicalRecord == null)
        {
            warnings.AppendLine($"• 找不到 {MedicalRecordAssetPath}。");
            return;
        }

        bool wired = false;
        if (story2.Steps != null)
        {
            foreach (var step in story2.Steps)
            {
                if (step != null && step.Type == StoryStepType.MedicalRecord)
                {
                    if (step.Record != medicalRecord)
                    {
                        Undo.RecordObject(story2, "I6 Wire MedicalRecord_Fictional");
                        step.Record = medicalRecord;
                        EditorUtility.SetDirty(story2);
                    }
                    wired = true;
                }
            }
        }

        if (wired)
        {
            report.AppendLine("✔ 已將 MedicalRecord_Fictional.asset 接到故事二（Story2_GirlAndFriends）的病歷步驟");
        }
        else
        {
            warnings.AppendLine("• Story2_GirlAndFriends 中找不到 MedicalRecord 步驟。");
        }
    }

    private static void DisableLegacyObject<T>(string fallbackName, StringBuilder report) where T : Component
    {
        T comp = UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
        GameObject target = comp != null ? comp.gameObject : FindSceneObjectIncludingInactive(fallbackName);
        if (target == null)
        {
            report.AppendLine($"• 場景中沒有 {fallbackName}（無需停用）");
            return;
        }

        if (target.activeSelf)
        {
            Undo.RecordObject(target, $"I6 Disable {target.name}");
            target.SetActive(false);
            EditorUtility.SetDirty(target);
            report.AppendLine($"✔ 已停用舊 UI：{target.name}（保留備份）");
        }
        else
        {
            report.AppendLine($"✔ 舊 UI {target.name} 已處於停用狀態");
        }
    }

    private static void AdjustHudTaskHintPosition(StringBuilder report, StringBuilder warnings)
    {
        HUD hud = UnityEngine.Object.FindFirstObjectByType<HUD>(FindObjectsInactive.Include);
        if (hud == null)
        {
            warnings.AppendLine("• 場景中找不到 HUD，無法調整 TaskHint 位置。");
            return;
        }

        Transform taskHintTf = null;
        Transform interactPromptTf = null;
        foreach (Transform t in hud.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "TaskHint") taskHintTf = t;
            else if (t.name == "InteractPrompt") interactPromptTf = t;
        }

        if (taskHintTf != null && taskHintTf is RectTransform taskRt)
        {
            Undo.RecordObject(taskRt, "I6 Raise HUD TaskHint above HotbarUI");
            taskRt.anchorMin = new Vector2(taskRt.anchorMin.x, 0.20f);
            taskRt.anchorMax = new Vector2(taskRt.anchorMax.x, 0.27f);
            taskRt.anchoredPosition = new Vector2(taskRt.anchoredPosition.x, 0f);
            EditorUtility.SetDirty(taskRt);
            report.AppendLine("✔ 已將 HUD 的 TaskHint 移高至 HotbarUI 正上方（避免第三階段字體重疊）");
        }
        else
        {
            warnings.AppendLine("• HUD 底下找不到 TaskHint，請手動確認位置。");
        }

        if (interactPromptTf != null && interactPromptTf is RectTransform interactRt)
        {
            Undo.RecordObject(interactRt, "I6 Raise HUD InteractPrompt above TaskHint");
            interactRt.anchoredPosition = new Vector2(interactRt.anchoredPosition.x, 295f);
            EditorUtility.SetDirty(interactRt);
            report.AppendLine("✔ 已同步微調 HUD 的 InteractPrompt 高度，避免與 TaskHint 重疊");
        }
    }

    private static GameObject FindSceneObjectIncludingInactive(string objectName)
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName)
                {
                    return t.gameObject;
                }
            }
        }
        return null;
    }
}
