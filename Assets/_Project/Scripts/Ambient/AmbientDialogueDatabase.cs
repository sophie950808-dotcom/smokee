using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>環境對話分類（GDD 9.6 / INTERFACES.md 第 30 節）。</summary>
public enum AmbientCategory
{
    /// <summary>A：吸菸碎念</summary>
    SmokingMumble = 0,
    /// <summary>B：二手菸反應</summary>
    SecondhandReaction = 1,
    /// <summary>C：彩蛋</summary>
    EasterEgg = 2,
    /// <summary>D：遊戲提示</summary>
    GameHint = 3,
    /// <summary>E：衛教</summary>
    HealthEducation = 4
}

/// <summary>環境對話 NPC 類型（GDD 9.3 / INTERFACES.md 第 30 節）。</summary>
public enum AmbientNpcType
{
    Smoker = 0,
    Passerby = 1,
    Quitter = 2,
    Hint = 3
}

/// <summary>環境對話的故事進度條件。</summary>
public enum AmbientQuestRequirement
{
    Any = 0,
    StoryNotStarted = 1,
    AnyStoryUnfinished = 2,
    StoryCompleted = 3
}

/// <summary>環境對話的持有道具條件。</summary>
public enum AmbientItemRequirement
{
    None = 0,
    Any = 1,
    Specific = 2
}

/// <summary>單句環境對話資料（B25 定義類別、C27 填入 85 句正式台詞）。</summary>
[Serializable]
public class AmbientDialogueEntry
{
    [Tooltip("唯一編號（用於避免最近重複，例：AMB_001）")]
    public string Id = "AMB_001";

    [TextArea(2, 4)]
    [Tooltip("氣泡顯示的台詞文字")]
    public string Text = "";

    [Tooltip("台詞分類（A 吸菸碎念／B 二手菸反應／C 彩蛋／D 遊戲提示／E 衛教）")]
    public AmbientCategory Category = AmbientCategory.SecondhandReaction;

    [Tooltip("允許說這句話的 NPC 類型（留空代表全部類型皆可）")]
    public AmbientNpcType[] AllowedNpcTypes = { AmbientNpcType.Passerby };

    [Header("階段與進度條件")]
    public GamePhase MinPhase = GamePhase.Phase1;
    public GamePhase MaxPhase = GamePhase.Phase3;

    public AmbientQuestRequirement Quest = AmbientQuestRequirement.Any;

    [Tooltip("當 Quest 為 StoryNotStarted 或 StoryCompleted 時指定故事編號（0=故事一、1=故事二、2=故事三）")]
    [Range(0, 2)]
    public int StoryIndex = 0;

    [Header("道具條件")]
    public AmbientItemRequirement Item = AmbientItemRequirement.None;
    public ItemType RequiredItem = ItemType.NicotinePatch;

    [Header("抽籤權重")]
    [Min(0f)]
    public float Weight = 1f;

    public bool IsEnabled = true;
}

/// <summary>
/// 環境對話台詞資料庫（B25 建立類別，C27 建立正式 85 句資料檔）。
/// 在 Project 視窗右鍵 → Create → Smokee → Ambient Dialogue Database 即可建立。
/// </summary>
[CreateAssetMenu(fileName = "AmbientDialogueDatabase", menuName = "Smokee/Ambient Dialogue Database")]
public class AmbientDialogueDatabase : ScriptableObject
{
    public List<AmbientDialogueEntry> Entries = new List<AmbientDialogueEntry>();
}
