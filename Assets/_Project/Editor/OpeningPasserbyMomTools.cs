using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// DECISIONS 3.0-D39：開場路人「下班的爸爸」改成「下班的媽媽」。
/// GameScene 的 OpeningSequence 自己存了一份路人資料（_passerbyProfiles），只改程式預設值不會生效，
/// 所以用這個選單打開 GameScene、把拿衣架的那位路人改名稱與台詞，然後存檔。
/// 只改 roleName、line 兩個欄位，大頭貼、路人模型、道具等其他欄位都不動。
/// （A 同意後代 B 修改 GameScene，2026-12-15）
/// </summary>
public static class OpeningPasserbyMomTools
{
    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";
    private const string NewRoleName = "媽媽";
    private const string NewLine = "「你這孩子！我剛曬好的衣服都是菸味！看我不打死你！」";

    /// <summary>打開 GameScene，把拿衣架的路人改成媽媽與新台詞，並存檔。</summary>
    [MenuItem("Tools/Smokee/A - D39 開場路人改媽媽（GameScene）")]
    public static void Apply()
    {
        if (!EditorUtility.DisplayDialog("開場路人改媽媽",
                "會打開 GameScene，把 OpeningSequence 裡「拿衣架打」的路人改成：\n\n" +
                "名稱：" + NewRoleName + "\n台詞：" + NewLine + "\n\n其他欄位不動，改完自動存檔。要繼續嗎？",
                "繼續", "取消"))
        {
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        OpeningSequence[] sequences = Object.FindObjectsByType<OpeningSequence>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (sequences.Length == 0)
        {
            EditorUtility.DisplayDialog("開場路人改媽媽", "GameScene 裡找不到 OpeningSequence，沒有修改任何東西。", "好");
            return;
        }

        int changed = 0;
        foreach (OpeningSequence sequence in sequences)
        {
            var so = new SerializedObject(sequence);
            SerializedProperty list = so.FindProperty("_passerbyProfiles");
            if (list == null) continue;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty item = list.GetArrayElementAtIndex(i);
                SerializedProperty role = item.FindPropertyRelative("roleName");
                SerializedProperty attack = item.FindPropertyRelative("attackMethod");
                SerializedProperty line = item.FindPropertyRelative("line");
                bool isHangerPasserby = role.stringValue == "爸爸" || attack.stringValue.Contains("衣架");
                if (!isHangerPasserby) continue;
                role.stringValue = NewRoleName;
                line.stringValue = NewLine;
                changed++;
            }
            so.ApplyModifiedProperties();
        }

        if (changed == 0)
        {
            EditorUtility.DisplayDialog("開場路人改媽媽", "找不到「爸爸」或拿衣架的路人，沒有修改任何東西。", "好");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorUtility.DisplayDialog("開場路人改媽媽",
            "完成！已修改 " + changed + " 位路人並存檔 GameScene。\n" +
            "請在 Hierarchy 選有 OpeningSequence 的物件，確認 Passerby Profiles 第 3 筆是「" + NewRoleName + "」。",
            "好");
    }
}
