using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// （ANI04，A 代改 B 的故事一資料，2026-12-15 A 決定）故事一改成照企劃書 6.4「按 E 捏熄菸蒂與遞畫」由玩家捏熄。
/// 只調整 Story1_BoyAndDad.asset 裡「按 E 送畫 → 一大段對話」這兩步，改成：
///   走近爸爸 → 爸爸的台詞 → 按 E 捏熄 → 捏熄演出（SceneAction「PlayerSnuff」）→ 遞畫台詞（原文不改）
/// 其他步驟不動。已經改過時不會重複加。不重跑 B 的 B21 選單（那份資料後來有手動修改，重跑會被蓋掉）。
/// </summary>
public static class Story1SnuffSetupTools
{
    private const string AssetPath = "Assets/_Project/ScriptableObjects/Story1_BoyAndDad.asset";
    private const string DadId = "Story1_Dad";
    private const string SnuffActionId = "PlayerSnuff";
    private const string BoySpeaker = "小男孩";

    // 文字：Interact 提示是企劃書 6.4 原文；走近爸爸的提示由 A 決定（2026-12-15）
    private const string ApproachHint = "和小男孩一起去找爸爸。";
    private const string SnuffHint = "靠近爸爸，按下 E 捏熄菸蒂。";
    private const string SnuffPrompt = "按 E 捏熄菸蒂";

    /// <summary>把故事一的送畫步驟改成「走近 → 爸爸台詞 → 按 E 捏熄 → 捏熄演出 → 遞畫台詞」。</summary>
    [MenuItem("Tools/Smokee/A - 故事一改成玩家捏熄")]
    public static void Apply()
    {
        StoryEventData data = AssetDatabase.LoadAssetAtPath<StoryEventData>(AssetPath);
        if (data == null)
        {
            Fail("找不到 " + AssetPath);
            return;
        }

        List<StoryStep> steps = data.Steps;
        if (steps.Exists(s => s.Type == StoryStepType.SceneAction && s.ActionId == SnuffActionId))
        {
            EditorUtility.DisplayDialog("故事一", "故事一已經是「玩家捏熄」的版本了，不用再執行。", "好");
            return;
        }

        int interactIndex = steps.FindIndex(s => s.Type == StoryStepType.Interact && s.TargetId == DadId);
        if (interactIndex < 0 || interactIndex + 1 >= steps.Count)
        {
            Fail("找不到「對爸爸按 E」的步驟（Interact，TargetId = " + DadId + "）。資料可能被改過，請把這段訊息給 Claude。");
            return;
        }

        StoryStep dialogueStep = steps[interactIndex + 1];
        if (dialogueStep.Type != StoryStepType.Dialogue || dialogueStep.Dialogue != null
            || dialogueStep.InlineDialogue == null || dialogueStep.InlineDialogue.Count == 0)
        {
            Fail("按 E 之後的那一步不是「直接填寫台詞」的對話，無法自動拆開。請把這段訊息給 Claude。");
            return;
        }

        List<DialogueLine> lines = dialogueStep.InlineDialogue;
        int boyIndex = lines.FindIndex(l => l.Speaker == BoySpeaker);
        if (boyIndex <= 0)
        {
            Fail("對話裡找不到「爸爸說完、換小男孩說」的分界，無法自動拆開。請把這段訊息給 Claude。");
            return;
        }

        StoryStep approach = NewStep(StoryStepType.ApproachTarget);
        approach.TaskHint = ApproachHint;
        approach.TargetId = DadId;
        approach.ApproachDistance = 4f;

        StoryStep dadLines = NewStep(StoryStepType.Dialogue);
        dadLines.InlineDialogue = lines.GetRange(0, boyIndex);

        StoryStep snuff = NewStep(StoryStepType.Interact);
        snuff.TaskHint = SnuffHint;
        snuff.TargetId = DadId;
        snuff.InteractPrompt = SnuffPrompt;

        StoryStep snuffAction = NewStep(StoryStepType.SceneAction);
        snuffAction.TargetId = DadId;
        snuffAction.ActionId = SnuffActionId;

        StoryStep paintingLines = NewStep(StoryStepType.Dialogue);
        paintingLines.InlineDialogue = lines.GetRange(boyIndex, lines.Count - boyIndex);

        Undo.RecordObject(data, "故事一改成玩家捏熄");
        steps.RemoveRange(interactIndex, 2);
        steps.InsertRange(interactIndex, new[] { approach, dadLines, snuff, snuffAction, paintingLines });
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        string message = $"故事一已改好：第 {interactIndex + 1}～{interactIndex + 5} 步 = 走近爸爸 → 爸爸 {boyIndex} 句台詞 → 按 E 捏熄 → 捏熄演出 → 遞畫台詞 {lines.Count - boyIndex} 句。";
        Debug.Log("【故事一】" + message);
        EditorUtility.DisplayDialog("故事一完成", message + "\n\n這是 B 的資料，請通知 B。", "好");
    }

    private static StoryStep NewStep(StoryStepType type)
    {
        return new StoryStep
        {
            Type = type,
            TaskHint = "",
            InlineDialogue = new List<DialogueLine>(),
            InlineNarrationLines = new List<string>(),
            Prompt = "",
            Options = new List<StoryChoiceOption>(),
            TargetId = "",
            InteractPrompt = "",
            ActionId = ""
        };
    }

    private static void Fail(string message)
    {
        Debug.LogError("[Story1SnuffSetupTools] " + message);
        EditorUtility.DisplayDialog("故事一", message, "好");
    }
}
