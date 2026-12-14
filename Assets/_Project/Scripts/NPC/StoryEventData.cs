using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 故事事件步驟類型（B20，對齊 INTERFACES.md 第 25 節）。
/// 編號寫死，日後新增步驟一律往後加，避免舊的 .asset 檔案編號跑掉。
/// </summary>
public enum StoryStepType
{
    Dialogue = 0,       // 對話：DialogueUI.Show
    Narration = 1,      // 旁白／字幕：NarrationUI.Show（C18 未合併時自動退回 DialogueUI）
    Choice = 2,         // 選項：ChoiceUI.Show（C18 未合併時自動退回簡易選擇面板）
    Teleport = 3,       // 淡入淡出傳送到 TargetId 指的地點（StoryTeleporter）
    MiniGame = 4,       // 小互動：MiniGameHost.Play（C20 未合併時顯示暫代視窗）
    ClearMonsters = 5,  // 在 TargetId 生成 MonsterCount 隻菸怪（MonsterGroup.StoryEvent，淨化 0），全部打倒才完成
    Interact = 6,       // 等玩家對 TargetId 的物件按 E（統一透過 IInteractable／PlayerInteractor）
    MedicalRecord = 7,  // 就診紀錄：MedicalRecordUI.Show（C19 未合併時顯示暫代視窗）
    SceneAction = 8,    // 場景演出（結局：爸爸走向吸菸室、阿公走向巷口等）
    RewardTalk = 9,     // 求救或交付：設定 NPC 頭上圖示與提示 → 等玩家對 NPC 按 E
    GiveItem = 10,      // ItemRewards.Grant(RewardItem, onClosed)
    ReturnToStreet = 11,// 傳送回街道 → PhaseManager.ReportEventCompleted(EventIndex)
    ApproachTarget = 12,// 等待玩家走近 TargetId 指定物件（未走近前不可離開空間）
    Notice = 13,        // 顯示確認提示視窗（例：故事三獲得家傳藏寶圖）
    VolumeMiniGame = 14 // 故事三：抓時機按空白鍵調小阿公手機音量小遊戲
}

/// <summary>
/// 故事選項的結果類型（對齊 INTERFACES.md 第 25 節）。
/// </summary>
public enum StoryChoiceOutcome
{
    Continue, // 只播回應台詞，不回報接受／拒絕（例：故事一選項 3、故事三選項 2）
    Accept,   // 回報 PhaseManager.ReportEventAccepted(EventIndex)
    Refuse    // 回報 PhaseManager.ReportHelpRefused(EventIndex)，只在故事二、三使用
}

[Serializable]
public class StoryChoiceOption
{
    [Tooltip("選項按鈕文字")]
    public string Text;

    [Tooltip("選了之後的回應台詞（DialogueData，可留空）")]
    public DialogueData Response;

    [Tooltip("（選填）若未建立 DialogueData，可直接填寫回應台詞")]
    public List<DialogueLine> InlineResponse;

    [Tooltip("此選項對流程的影響：Continue／Accept／Refuse")]
    public StoryChoiceOutcome Outcome;
}

[Serializable]
public class StoryStep
{
    public StoryStepType Type;

    [Tooltip("這一步的任務提示（空白 = 不改）；會寫入 TaskHint.SetTask(\"StoryEvent\", ...)")]
    public string TaskHint;

    [Header("對話／旁白")]
    public DialogueData Dialogue;
    public List<DialogueLine> InlineDialogue;

    [Tooltip("放入 C18 的 NarrationData（ScriptableObject）")]
    public ScriptableObject Narration;
    [Tooltip("（選填）若尚未建立 NarrationData，可直接填寫旁白文字")]
    [TextArea(2, 3)] public List<string> InlineNarrationLines;

    [Header("選項")]
    public string Prompt;
    public List<StoryChoiceOption> Options;

    [Header("小互動／就診紀錄")]
    public MiniGameType MiniGame;
    [Tooltip("放入 C19 的 MedicalRecordData（ScriptableObject）")]
    public ScriptableObject Record;

    [Header("場景物件／清怪／E 互動／演出")]
    [Tooltip("對應場景上 StoryActorMarker 的 Id（Teleport／ClearMonsters／Interact／RewardTalk／SceneAction）")]
    public string TargetId;

    [Tooltip("Interact／RewardTalk 顯示在畫面上的按 E 提示文字（例：「按 E 捏熄菸蒂」）")]
    public string InteractPrompt;

    [Tooltip("ApproachTarget 觸發距離（公尺，預設 4 公尺）")]
    public float ApproachDistance = 4f;

    [Tooltip("RewardTalk 步驟顯示的 NPC 頭上圖示（NeedsHelp 或 HasReward）")]
    public NpcIconState IconState = NpcIconState.None;

    [Tooltip("ClearMonsters 步驟要生成的菸怪數量（故事三為 3）")]
    public int MonsterCount = 3;

    [Tooltip("SceneAction 的演出代號（例：WalkToSmokingRoom）")]
    public string ActionId;

    [Header("道具交付")]
    public ItemType RewardItem = ItemType.NicotinePatch;

    // 【D12，A 經使用者授權修改 B 的檔案，2026-12-15】Notice 提示視窗可以顯示一張圖
    [Header("提示視窗圖片（D12）")]
    [Tooltip("Notice 提示視窗要顯示的圖片（例如故事三的家傳藏寶圖）；留空就不顯示圖片，畫面和以前一樣")]
    public Texture2D Image;
}

/// <summary>
/// 一段故事的完整步驟序列設定檔（B20，ScriptableObject）。
/// 在 Project 視窗按右鍵 → Create → Smokee → Story Event Data 即可建立。
/// </summary>
[CreateAssetMenu(fileName = "StoryEventData", menuName = "Smokee/Story Event Data")]
public class StoryEventData : ScriptableObject
{
    [Tooltip("故事編號：0 = 故事一（小男孩）、1 = 故事二（女孩）、2 = 故事三（老奶奶）")]
    public int EventIndex;

    [Tooltip("HUD 任務名稱，例如「《我們不是朋友嗎？》」")]
    public string Title;

    [Tooltip("此段故事要依序執行的所有步驟")]
    public List<StoryStep> Steps = new List<StoryStep>();
}
