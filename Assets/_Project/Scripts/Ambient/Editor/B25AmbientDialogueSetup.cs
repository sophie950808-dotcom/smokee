using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// B25 一鍵建立工具：建立測試用 AmbientDialogueDatabase（精選企畫書附錄 C 真實台詞），
/// 並在 GameScene 的 _Managers 底下掛好 AmbientDialogueManager（6m 觸發／8m 離開／顯示 6 秒／走遠再走近立刻重觸發）。
/// </summary>
public static class B25AmbientDialogueSetup
{
    private const string TestDatabasePath = "Assets/_Project/ScriptableObjects/AmbientDialogueDatabase_Test.asset";

    [MenuItem("Smokee/B - 街道與環境 NPC/B25：建立環境對話總管與測試台詞檔")]
    public static void SetupB25()
    {
        // 1. 建立或更新測試用台詞資料庫（精選企畫書 3.0 附錄 C 真實台詞 18 句）
        AmbientDialogueDatabase db = AssetDatabase.LoadAssetAtPath<AmbientDialogueDatabase>(TestDatabasePath);
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<AmbientDialogueDatabase>();
            AssetDatabase.CreateAsset(db, TestDatabasePath);
        }

        db.Entries = BuildProposalSampleEntries();
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();

        // 2. 在場景中建立或找到 AmbientDialogueManager（放進 _Managers 底下）
        AmbientDialogueManager manager = Object.FindFirstObjectByType<AmbientDialogueManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            GameObject managersRoot = GameObject.Find("_Managers");
            GameObject go = new GameObject("AmbientDialogueManager");
            if (managersRoot != null) go.transform.SetParent(managersRoot.transform, false);
            manager = go.AddComponent<AmbientDialogueManager>();
            Undo.RegisterCreatedObjectUndo(go, "B25 Create AmbientDialogueManager");
        }

        // 3. 自動接上資料庫、字型，並同步最新的距離與顯示時間設定
        TMP_FontAsset chineseFont = FindProjectChineseFont();
        SerializedObject so = new SerializedObject(manager);
        so.FindProperty("_database").objectReferenceValue = db;
        if (chineseFont != null)
        {
            so.FindProperty("_fallbackFont").objectReferenceValue = chineseFont;
        }
        so.FindProperty("_triggerRadius").floatValue = 6f;
        so.FindProperty("_leaveRadius").floatValue = 8f;
        so.FindProperty("_renderDistance").floatValue = 12f;
        so.FindProperty("_displayDuration").floatValue = 6f;
        so.FindProperty("_cooldownMin").floatValue = 0f;
        so.FindProperty("_cooldownMax").floatValue = 0f;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(manager);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg =
            "✔ 已更新企畫書附錄 C 範例台詞檔（18 句）：\n" + TestDatabasePath + "\n\n" +
            "✔ 已同步 AmbientDialogueManager 設定：\n" +
            "  • 觸發距離：6 公尺／離開距離：8 公尺／渲染距離：12 公尺\n" +
            "  • 顯示時間：6 秒後淡出（不自動跳下一句；走遠再走近立刻重新觸發）\n" +
            (chineseFont != null ? $"  • 中文字型：{chineseFont.name}\n" : "") +
            "\n記得按 Ctrl + S 儲存 GameScene 喔！";

        Debug.Log("[B25] " + msg);
        EditorUtility.DisplayDialog("B25 環境對話設定完成", msg, "太棒了");
    }

    private static TMP_FontAsset FindProjectChineseFont()
    {
        string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/_Project/UI/Fonts" });
        if (guids != null && guids.Length > 0)
        {
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }
        return null;
    }

    private static List<AmbientDialogueEntry> BuildProposalSampleEntries()
    {
        return new List<AmbientDialogueEntry>
        {
            // C.1 吸菸者的日常碎念（A）
            new AmbientDialogueEntry
            {
                Id = "A01",
                Text = "啊——好想抽菸啊……",
                Category = AmbientCategory.SmokingMumble,
                AllowedNpcTypes = new[] { AmbientNpcType.Smoker, AmbientNpcType.Quitter },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "A02",
                Text = "再抽最後一根，真的最後一根。",
                Category = AmbientCategory.SmokingMumble,
                AllowedNpcTypes = new[] { AmbientNpcType.Smoker, AmbientNpcType.Quitter },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "A07",
                Text = "我抽的不是菸，是期末考的壓力。",
                Category = AmbientCategory.SmokingMumble,
                AllowedNpcTypes = new[] { AmbientNpcType.Smoker },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "A14",
                Text = "戒菸計畫已經規劃到第三十版了。",
                Category = AmbientCategory.SmokingMumble,
                AllowedNpcTypes = new[] { AmbientNpcType.Smoker, AmbientNpcType.Quitter },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },

            // C.2 受到二手菸影響的路人（B）
            new AmbientDialogueEntry
            {
                Id = "B01",
                Text = "咳咳……到底是誰又在抽菸？",
                Category = AmbientCategory.SecondhandReaction,
                AllowedNpcTypes = new[] { AmbientNpcType.Passerby, AmbientNpcType.Quitter, AmbientNpcType.Hint },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "B03",
                Text = "我沒抽菸，衣服卻都是菸味……",
                Category = AmbientCategory.SecondhandReaction,
                AllowedNpcTypes = new[] { AmbientNpcType.Passerby },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "B08",
                Text = "我的肺沒有報名參加這場聚會欸！",
                Category = AmbientCategory.SecondhandReaction,
                AllowedNpcTypes = new[] { AmbientNpcType.Passerby },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "B10",
                Text = "免費的二手菸就不用送我了，謝謝。",
                Category = AmbientCategory.SecondhandReaction,
                AllowedNpcTypes = new[] { AmbientNpcType.Passerby, AmbientNpcType.Quitter },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },

            // C.3 遊戲世界觀與趣味彩蛋（C）
            new AmbientDialogueEntry
            {
                Id = "C05",
                Text = "我昨天看到兩隻菸怪在談戀愛。",
                Category = AmbientCategory.EasterEgg,
                AllowedNpcTypes = new[] { AmbientNpcType.Passerby, AmbientNpcType.Smoker, AmbientNpcType.Quitter, AmbientNpcType.Hint },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "C11",
                Text = "菸怪都不用做期末專題，真好。",
                Category = AmbientCategory.EasterEgg,
                AllowedNpcTypes = new[] { AmbientNpcType.Passerby, AmbientNpcType.Smoker, AmbientNpcType.Quitter, AmbientNpcType.Hint },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "C14",
                Text = "不要一直靠近我啦，我只是個路人 NPC。",
                Category = AmbientCategory.EasterEgg,
                AllowedNpcTypes = new[] { AmbientNpcType.Passerby, AmbientNpcType.Quitter, AmbientNpcType.Hint },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "C20",
                Text = "我懷疑我的人生被寫在某個 C# 腳本裡。",
                Category = AmbientCategory.EasterEgg,
                AllowedNpcTypes = new[] { AmbientNpcType.Passerby, AmbientNpcType.Smoker, AmbientNpcType.Quitter, AmbientNpcType.Hint },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },

            // C.4 遊戲機制與任務提示（D）
            new AmbientDialogueEntry
            {
                Id = "D01",
                Text = "那些菸怪看起來不太友善，小心一點！",
                Category = AmbientCategory.GameHint,
                AllowedNpcTypes = new[] { AmbientNpcType.Hint, AmbientNpcType.Passerby },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase1
            },
            new AmbientDialogueEntry
            {
                Id = "D04",
                Text = "那邊明明就有吸菸室，怎麼沒人要去？",
                Category = AmbientCategory.GameHint,
                AllowedNpcTypes = new[] { AmbientNpcType.Hint, AmbientNpcType.Passerby, AmbientNpcType.Quitter },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "D07",
                Text = "那邊有個女孩一直在咳嗽，要不要去看看？",
                Category = AmbientCategory.GameHint,
                AllowedNpcTypes = new[] { AmbientNpcType.Hint },
                MinPhase = GamePhase.Phase2,
                MaxPhase = GamePhase.Phase2,
                Quest = AmbientQuestRequirement.StoryNotStarted,
                StoryIndex = 1
            },
            new AmbientDialogueEntry
            {
                Id = "D11",
                Text = "那些戒菸道具先留著吧，說不定有大用處。",
                Category = AmbientCategory.GameHint,
                AllowedNpcTypes = new[] { AmbientNpcType.Hint, AmbientNpcType.Quitter },
                MinPhase = GamePhase.Phase2,
                MaxPhase = GamePhase.Phase2,
                Item = AmbientItemRequirement.Any
            },

            // C.5 隱藏衛教資訊（E）
            new AmbientDialogueEntry
            {
                Id = "E01",
                Text = "原來聞不到菸味，也不代表沒有二手菸暴露啊。",
                Category = AmbientCategory.HealthEducation,
                AllowedNpcTypes = new[] { AmbientNpcType.Quitter, AmbientNpcType.Passerby, AmbientNpcType.Hint },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            },
            new AmbientDialogueEntry
            {
                Id = "E07",
                Text = "抽菸是你的選擇，但吸到二手菸不是我的選擇。",
                Category = AmbientCategory.HealthEducation,
                AllowedNpcTypes = new[] { AmbientNpcType.Quitter, AmbientNpcType.Passerby, AmbientNpcType.Smoker },
                MinPhase = GamePhase.Phase1,
                MaxPhase = GamePhase.Phase3
            }
        };
    }
}
