using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 【A，2026-12-22】一鍵套用資料檔裡的文字（不改場景）：
/// 1. 故事三獲得藏寶圖的視窗：寶箱在吸菸室「裡」。
/// 2. BOSS 開戰提示：先熄菸，顯示 4 秒，位置移到 BOSS 血條下方（原本會被血條蓋住）。
/// 3. BOSS「還有人在抽菸」提示：改成正確操作（按 E 後依序按字母）。
/// 4. 道具說明與「太早使用」提示：「第三階段」改成「最終戰」（道具資料檔、Player.prefab）。
/// 可以重複執行。
/// </summary>
public static class A1222CopyTools
{
    private const string NoticeText = "小地圖已標示寶箱位置！\n請返回街道，到吸菸室裡開啟寶箱（需淨化進度達 60%）。";

    private const string PatchText = "最終戰使用：回復血量 30 滴；滿血時不消耗。";
    private const string GumText = "最終戰使用：清除身邊的煙霧區。";
    private const string NotYetText = "此道具將於最終戰使用";
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

    [MenuItem("Tools/Smokee/A - 12-22 套用藏寶圖、BOSS 提示與最終戰文字")]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("請先停止 Play", "這個工具要在沒有按 Play 的時候執行。", "好");
            return;
        }

        var report = new StringBuilder();
        int notices = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:StoryEventData", new[] { "Assets/_Project" }))
        {
            var story = AssetDatabase.LoadAssetAtPath<StoryEventData>(AssetDatabase.GUIDToAssetPath(guid));
            if (story == null || story.Steps == null)
            {
                continue;
            }

            bool changed = false;
            foreach (StoryStep step in story.Steps)
            {
                if (step.Type == StoryStepType.Notice && step.Prompt != null && step.Prompt.Contains("藏寶圖"))
                {
                    step.InteractPrompt = NoticeText;
                    changed = true;
                    notices++;
                }
            }
            if (changed)
            {
                EditorUtility.SetDirty(story);
                AssetDatabase.SaveAssetIfDirty(story);
            }
        }
        report.AppendLine((notices > 0 ? "✔" : "✘ 找不到") + " 藏寶圖視窗文字：" + notices + " 處");

        bool battle = false;
        bool smoking = false;
        foreach (string guid in AssetDatabase.FindAssets("t:DynamicHintData", new[] { "Assets/_Project" }))
        {
            var hint = AssetDatabase.LoadAssetAtPath<DynamicHintData>(AssetDatabase.GUIDToAssetPath(guid));
            if (hint == null)
            {
                continue;
            }

            if (hint.Id == BossHintId.BattleStart)
            {
                hint.Style = HintStyle.Short;
                hint.Seconds = 4f;
                battle = true;
            }
            else if (hint.Id == BossHintId.AttackWhileSmoking)
            {
                smoking = true;
            }
            else
            {
                continue;
            }

            hint.Text = CHealthCopy.Hints[(int)hint.Id];
            EditorUtility.SetDirty(hint);
            AssetDatabase.SaveAssetIfDirty(hint);
        }
        report.AppendLine((battle ? "✔" : "✘ 找不到") + " BOSS 開戰提示");
        report.AppendLine((smoking ? "✔" : "✘ 找不到") + " BOSS「還有人在抽菸」提示");

        int patches = 0;
        int gums = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:HealthItemData", new[] { "Assets/_Project" }))
        {
            var item = AssetDatabase.LoadAssetAtPath<HealthItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item == null)
            {
                continue;
            }

            if (item.Type == ItemType.NicotinePatch)
            {
                item.InfoText = PatchText;
                patches++;
            }
            else if (item.Type == ItemType.NicotineGum)
            {
                item.InfoText = GumText;
                gums++;
            }
            else
            {
                continue;
            }
            EditorUtility.SetDirty(item);
            AssetDatabase.SaveAssetIfDirty(item);
        }
        report.AppendLine((patches > 0 ? "✔" : "✘ 找不到") + " 貼片說明：" + patches + " 個資料檔");
        report.AppendLine((gums > 0 ? "✔" : "✘ 找不到") + " 口嚼錠說明：" + gums + " 個資料檔");
        report.AppendLine((ApplyNotYetText() ? "✔" : "✘ 找不到") + " 太早使用道具的提示（Player.prefab）");

        Debug.Log("[A1222CopyTools]\n" + report);
        EditorUtility.DisplayDialog("12-22 文字套用結果", report.ToString(), "好");
    }

    private static bool ApplyNotYetText()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        PlayerEffects effects = prefab != null ? prefab.GetComponentInChildren<PlayerEffects>(true) : null;
        if (effects == null)
        {
            return false;
        }

        var so = new SerializedObject(effects);
        SerializedProperty message = so.FindProperty("_phase3OnlyMessage");
        if (message == null)
        {
            return false;
        }
        message.stringValue = NotYetText;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SavePrefabAsset(prefab);
        return true;
    }
}
