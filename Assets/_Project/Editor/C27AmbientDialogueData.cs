#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>C27 正式台詞的編輯器建立與檢查工具；執行時由 B25 讀取獨立資料資產。</summary>
public static class C27AmbientDialogueData
{
    public const string DatabasePath = "Assets/_Project/ScriptableObjects/AmbientDialogueDatabase_C27.asset";

    /// <summary>透過 Unity 建立正式 85 句資料，不覆寫已有資料或修改場景。</summary>
    [MenuItem("Smokee/C27/3 建立正式85句台詞資料")]
    public static void CreateDatabase()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("C27", "請先停止 Play，再建立正式台詞資料。", "知道了");
            return;
        }
        UnityEngine.Object existing = AssetDatabase.LoadMainAssetAtPath(DatabasePath);
        if (existing)
        {
            Selection.activeObject = existing;
            EditorGUIUtility.PingObject(existing);
            EditorUtility.DisplayDialog("C27", "正式資料已存在，保留所有現有編輯，不會覆寫。請使用「4 檢查正式85句台詞資料」。", "知道了");
            return;
        }
        const string folder = "Assets/_Project/ScriptableObjects";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            EditorUtility.DisplayDialog("C27", "找不到 ScriptableObjects 資料夾，尚未建立資料。", "知道了");
            return;
        }
        var database = ScriptableObject.CreateInstance<AmbientDialogueDatabase>();
        database.Entries = BuildEntries();
        if (!Validate(database, out string report))
        {
            UnityEngine.Object.DestroyImmediate(database);
            Debug.LogError("[C27] 建立前檢查失敗：\n" + report);
            return;
        }
        AssetDatabase.CreateAsset(database, DatabasePath);
        AssetDatabase.SaveAssetIfDirty(database);
        Selection.activeObject = database;
        EditorGUIUtility.PingObject(database);
        Debug.Log("[C27] 正式台詞已建立：" + DatabasePath + "\n" + report, database);
        EditorUtility.DisplayDialog("C27 正式資料已建立", report + "\n\n沒有修改任何場景。請在 TestScene_C 逐句預覽；GameScene 交給 B 配置資料庫與氣泡 Prefab。", "知道了");
    }

    /// <summary>唯讀檢查正式資料的完整性、分類與企劃書解鎖條件。</summary>
    [MenuItem("Smokee/C27/4 檢查正式85句台詞資料")]
    public static void CheckDatabase()
    {
        var database = AssetDatabase.LoadAssetAtPath<AmbientDialogueDatabase>(DatabasePath);
        bool valid = Validate(database, out string report);
        if (valid) Debug.Log("[C27] " + report, database);
        else Debug.LogError("[C27] " + report, database);
        EditorUtility.DisplayDialog(valid ? "C27 資料檢查完成" : "C27 資料需要檢查", report, "知道了");
    }

    /// <summary>回傳全新的建立用資料；來源為企劃書 3.0 附錄 C 第 39–42 頁。</summary>
    public static List<AmbientDialogueEntry> BuildEntries()
    {
        return new List<AmbientDialogueEntry>
        {
            Entry("A01", "啊——好想抽菸啊……"),
            Entry("A02", "再抽最後一根，真的最後一根。"),
            Entry("A03", "我沒有菸癮啦！只是一天抽個十幾根而已。"),
            Entry("A04", "今天壓力好大……雖然今天什麼都沒做。"),
            Entry("A05", "戒菸第一天。啊，明天再開始好了。"),
            Entry("A06", "菸又漲價了，再抽下去要破產了。"),
            Entry("A07", "我抽的不是菸，是期末考的壓力。"),
            Entry("A08", "我只是抽社交菸，怎麼每天都在社交？"),
            Entry("A09", "奇怪，我的打火機又被誰拿走了？"),
            Entry("A10", "昨天才說要戒菸，今天就破戒了……"),
            Entry("A11", "一包菸的錢好像可以買一份便當欸。"),
            Entry("A12", "我上次說要戒菸是什麼時候來著？"),
            Entry("A13", "學分沒修多少，菸倒是抽了不少。"),
            Entry("A14", "戒菸計畫已經規劃到第三十版了。"),
            Entry("A15", "早知道當初不要因為好奇就開始抽。"),
            Entry("B01", "咳咳……到底是誰又在抽菸？"),
            Entry("B02", "我只是出來買個晚餐，怎麼還要吸二手菸？"),
            Entry("B03", "我沒抽菸，衣服卻都是菸味……"),
            Entry("B04", "都已經繞路走了，怎麼還是聞得到？"),
            Entry("B05", "這裡不是有禁菸標誌嗎？"),
            Entry("B06", "我只是想呼吸，這個要求很過分嗎？"),
            Entry("B07", "明明是他在抽菸，為什麼是我要搬位置？"),
            Entry("B08", "我的肺沒有報名參加這場聚會欸！"),
            Entry("B09", "今天的空氣是不是有點太有嚼勁了？"),
            Entry("B10", "免費的二手菸就不用送我了，謝謝。"),
            Entry("B11", "我今天明明沒有抽菸，怎麼也有菸味？"),
            Entry("B12", "這條路可以推出無菸版本嗎？"),
            Entry("B13", "我出門是為了散步，不是為了吸菸。"),
            Entry("B14", "誰可以還我一口乾淨的空氣？"),
            Entry("B15", "我連呼吸都要閃避障礙物了嗎？"),
            Entry("C01", "剛剛那團菸是不是瞪了我一眼？"),
            Entry("C02", "聽說菸蒂放太久會孵出奇怪的東西……"),
            Entry("C03", "以前的菸還不會追著人跑欸。"),
            Entry("C04", "那隻菸怪是不是越來越胖了？"),
            Entry("C05", "我昨天看到兩隻菸怪在談戀愛。"),
            Entry("C06", "菸怪需要繳菸稅嗎？"),
            Entry("C07", "這個城市的空氣品質已經有自己的生命了。"),
            Entry("C08", "我懷疑那些菸怪有自己的北友會。"),
            Entry("C09", "剛才有一隻菸怪插隊買飲料。"),
            Entry("C10", "有沒有可能，我們才是菸怪眼中的怪物？"),
            Entry("C11", "菸怪都不用做期末專題，真好。"),
            Entry("C12", "這遊戲的美術組到底有沒有在睡覺？"),
            Entry("C13", "聽說有人正在努力淨化這座城市……"),
            Entry("C14", "不要一直靠近我啦，我只是個路人 NPC。"),
            Entry("C15", "我沒有任務，也沒有獎勵，別再看我了。"),
            Entry("C16", "我的工作就是站在這裡，薪水還沒發。"),
            Entry("C17", "我已經在這個路口站了三個版本了。"),
            Entry("C18", "你有沒有發現，我們好像長得有點像？"),
            Entry("C19", "菸怪會不會也有自己的期末報告？"),
            Entry("C20", "我懷疑我的人生被寫在某個 C# 腳本裡。"),
            Entry("C21", "我想離開這裡，但我的移動範圍只有三公尺。"),
            Entry("C22", "聽說開發者正在某個地方修 Bug。"),
            Entry("C23", "今天的天空好紫……等等，那是天空嗎？"),
            Entry("C24", "我好像忘記自己原本要去哪裡了。"),
            Entry("C25", "如果你看到穿模的我，請假裝沒看到。"),
            Entry("D01", "那些菸怪看起來不太友善，小心一點！", max: GamePhase.Phase1),
            Entry("D02", "光是打倒菸怪，好像不能真正解決問題……"),
            Entry("D03", "菸怪怎麼清都清不完，得處理源頭才行。"),
            Entry("D04", "那邊明明就有吸菸室，怎麼沒人要去？"),
            Entry("D05", "有些問題不是靠拳頭就能解決的。"),
            Entry("D06", "聽說幫助有困難的人，可以拿到有用的道具。", min: GamePhase.Phase2),
            Entry("D07", "那邊有個女孩一直在咳嗽，要不要去看看？", min: GamePhase.Phase2, max: GamePhase.Phase2, quest: AmbientQuestRequirement.StoryNotStarted, story: 1),
            Entry("D08", "如果有人看起來很困擾，試試看跟他說話吧！", min: GamePhase.Phase2, max: GamePhase.Phase2),
            Entry("D09", "有些人好像正在等你幫忙。", min: GamePhase.Phase2, max: GamePhase.Phase2, quest: AmbientQuestRequirement.AnyStoryUnfinished),
            Entry("D10", "別忘了看看附近有沒有需要幫助的人。", min: GamePhase.Phase2, max: GamePhase.Phase2, quest: AmbientQuestRequirement.AnyStoryUnfinished),
            Entry("D11", "那些戒菸道具先留著吧，說不定有大用處。", min: GamePhase.Phase2, max: GamePhase.Phase2, item: AmbientItemRequirement.Any),
            Entry("D12", "聽說最近的菸怪開始聚集在一起了……", min: GamePhase.Phase3),
            Entry("D13", "最近好像出現了一隻特別大的菸怪。", min: GamePhase.Phase3),
            Entry("D14", "那隻大菸怪好像不是普通攻擊就能解決的。", min: GamePhase.Phase3),
            Entry("D15", "都走到這裡了，再努力一下吧！", min: GamePhase.Phase3),
            Entry("E01", "原來聞不到菸味，也不代表沒有二手菸暴露啊。"),
            Entry("E02", "開窗或吹電風扇，也不能消除二手菸的危害。"),
            Entry("E03", "電子菸吐出來的也不是單純的水蒸氣欸。"),
            Entry("E04", "原來菸霧消失後，有害物質還可能留在家具上。"),
            Entry("E05", "戒菸也可以找專業人員幫忙，不用自己硬撐。"),
            Entry("E06", "不想抽就拒絕啊，當朋友又不用抽菸。"),
            Entry("E07", "抽菸是你的選擇，但吸到二手菸不是我的選擇。"),
            Entry("E08", "原來偶爾抽社交菸，也可能產生尼古丁依賴。"),
            Entry("E09", "吸菸室就在旁邊，多走幾步路有那麼難嗎？"),
            Entry("E10", "菸熄了，留在衣服上的污染物可不會馬上消失。"),
            Entry("E11", "原來尼古丁口嚼錠是用來輔助戒菸的。", item: AmbientItemRequirement.Specific, requiredItem: ItemType.NicotineGum),
            Entry("E12", "戒菸失敗一次，不代表永遠戒不掉。"),
            Entry("E13", "不是站在窗戶旁邊抽菸，就不會影響別人。"),
            Entry("E14", "小朋友也可能受到二手菸的傷害欸。"),
            Entry("E15", "真正的朋友，才不會逼你一起抽菸。"),
        };
    }

    // GDD 9.3：A 類只允許有該分類權重的吸菸者／戒菸者；B 類排除吸菸者。
    // C／D／E 所有類型皆可，實際頻率仍由 B25 的 NPC 分類權重決定。
    // 未註明條件者涵蓋 Phase1–Phase3；B25 已排除序章、教學、結算。
    private static AmbientDialogueEntry Entry(string id, string text,
        GamePhase min = GamePhase.Phase1, GamePhase max = GamePhase.Phase3,
        AmbientQuestRequirement quest = AmbientQuestRequirement.Any, int story = 0,
        AmbientItemRequirement item = AmbientItemRequirement.None,
        ItemType requiredItem = ItemType.NicotinePatch)
    {
        return new AmbientDialogueEntry
        {
            Id = id, Text = text, Category = (AmbientCategory)(id[0] - 'A'),
            AllowedNpcTypes = id[0] == 'A'
                ? new[] { AmbientNpcType.Smoker, AmbientNpcType.Quitter }
                : id[0] == 'B'
                    ? new[] { AmbientNpcType.Passerby, AmbientNpcType.Quitter, AmbientNpcType.Hint }
                    : new[] { AmbientNpcType.Smoker, AmbientNpcType.Passerby, AmbientNpcType.Quitter, AmbientNpcType.Hint },
            MinPhase = min, MaxPhase = max, Quest = quest, StoryIndex = story,
            Item = item, RequiredItem = requiredItem, Weight = 1f, IsEnabled = true
        };
    }

    /// <summary>檢查正式資料是否保有 85 個原始 ID、合法欄位與附錄 C 的出現條件；不修改資料。</summary>
    public static bool Validate(AmbientDialogueDatabase database, out string report)
    {
        if (!database || database.Entries == null)
        {
            report = "找不到正式台詞資料，請先執行「3 建立正式85句台詞資料」。";
            return false;
        }
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var counts = new int[5];
        List<AmbientDialogueEntry> expected = BuildEntries();
        var byId = new Dictionary<string, AmbientDialogueEntry>(StringComparer.Ordinal);
        foreach (var entry in expected) byId.Add(entry.Id, entry);
        if (database.Entries.Count != 85) errors.Add("句數應為 85，目前為 " + database.Entries.Count + "。");
        foreach (var entry in database.Entries)
        {
            if (entry == null) { errors.Add("存在空白資料列。"); continue; }
            string id = entry.Id ?? "";
            if (!ids.Add(id)) errors.Add("重複 ID：" + id);
            if (!byId.TryGetValue(id, out AmbientDialogueEntry original))
            {
                errors.Add("非附錄 C 的 ID：" + id);
                continue;
            }
            if (string.IsNullOrWhiteSpace(entry.Text)) errors.Add(id + " 台詞空白。");
            else if (entry.Text.Length > 35) errors.Add(id + " 超過企劃書的 35 字上限。");
            if (entry.Category != original.Category) errors.Add(id + " 分類與 ID 不符。");
            else counts[(int)entry.Category]++;
            if (!entry.IsEnabled) errors.Add(id + " 已停用。");
            if (float.IsNaN(entry.Weight) || float.IsInfinity(entry.Weight) || entry.Weight <= 0f)
                errors.Add(id + " 抽選權重必須為有效正數。");
            if (entry.MinPhase != original.MinPhase || entry.MaxPhase != original.MaxPhase
                || entry.Quest != original.Quest || entry.Item != original.Item
                || (original.Quest == AmbientQuestRequirement.StoryNotStarted && entry.StoryIndex != original.StoryIndex)
                || (original.Item == AmbientItemRequirement.Specific && entry.RequiredItem != original.RequiredItem))
                errors.Add(id + " 階段／故事／道具條件與附錄 C 不符。");
            if (entry.AllowedNpcTypes == null || entry.AllowedNpcTypes.Length == 0)
                errors.Add(id + " 請明確指定允許的 NPC 類型。");
            else
            {
                var types = new HashSet<AmbientNpcType>();
                foreach (var type in entry.AllowedNpcTypes)
                    if (!Enum.IsDefined(typeof(AmbientNpcType), type) || !types.Add(type))
                        errors.Add(id + " NPC 類型無效或重複。");
                if (!types.SetEquals(original.AllowedNpcTypes)) errors.Add(id + " NPC 類型與分類設定不符。");
            }
        }
        foreach (var entry in expected)
            if (!ids.Contains(entry.Id)) errors.Add("缺少 ID：" + entry.Id);
        if (errors.Count > 0)
        {
            report = string.Join("\n", errors);
            return false;
        }
        var summary = new StringBuilder("共 85 句；ID、分類、NPC 類型與解鎖條件完整。\n");
        summary.AppendFormat("A 吸菸碎念 {0}／B 二手菸反應 {1}／C 彩蛋 {2}／D 提示 {3}／E 衛教 {4}\n", counts[0], counts[1], counts[2], counts[3], counts[4]);
        summary.Append("D07：第二階段、故事二未開始；D09／D10：仍有未完成故事；D11：已持有道具；E11：持有尼古丁口嚼錠。\n資料檢查不代表 Unity 實際顯示或遊戲流程驗收完成。");
        report = summary.ToString();
        return true;
    }
}
#endif
