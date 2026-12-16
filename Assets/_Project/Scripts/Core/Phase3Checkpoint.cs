using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 背包裡一種道具的數量（第三階段快照用）。
/// </summary>
[Serializable]
public struct ItemStack
{
    /// <summary>道具種類。</summary>
    public ItemType Type;
    /// <summary>數量。</summary>
    public int Count;

    /// <summary>建立一筆道具數量。</summary>
    public ItemStack(ItemType type, int count)
    {
        Type = type;
        Count = count;
    }
}

/// <summary>
/// 第三階段快照：「第一次」進入第三階段時玩家的狀態。之後每次重新挑戰都還原成這份。
/// </summary>
[Serializable]
public class Phase3Snapshot
{
    /// <summary>第一次進入第三階段時的 HP。</summary>
    public float Hp = 100f;

    /// <summary>背包內容（道具種類與數量）。</summary>
    public List<ItemStack> Items = new List<ItemStack>();

    /// <summary>
    /// 道具有沒有真的被記下來。false = 存快照時場景裡沒有背包，Items 是空的（還原時不要動背包）。
    /// </summary>
    public bool ItemsCaptured;

    /// <summary>第一次進入第三階段時的用時（秒，參考用；重新挑戰時用時是接續 CarriedElapsedTime）。</summary>
    public float ElapsedAtEntry;

    /// <summary>是不是開發者用的預設快照（沒有真正玩過就跳到第三階段）。</summary>
    public bool IsDefault;

    /// <summary>複製一份（避免外面改到存著的快照）。</summary>
    public Phase3Snapshot Clone()
    {
        return new Phase3Snapshot
        {
            Hp = Hp,
            Items = new List<ItemStack>(Items),
            ItemsCaptured = ItemsCaptured,
            ElapsedAtEntry = ElapsedAtEntry,
            IsDefault = IsDefault,
        };
    }

    /// <summary>一行文字說明（DevOverlay、Log 用）。</summary>
    public override string ToString()
    {
        string items;
        if (!ItemsCaptured)
        {
            items = "（道具未記錄：場景裡沒有背包）";
        }
        else if (Items.Count == 0)
        {
            items = "（沒有道具）";
        }
        else
        {
            List<string> parts = new List<string>();
            foreach (ItemStack stack in Items)
            {
                parts.Add(stack.Type + "×" + stack.Count);
            }
            items = string.Join("、", parts);
        }

        return "HP " + Hp.ToString("F0") + "｜道具 " + items + "｜進入時用時 " + ElapsedAtEntry.ToString("F1") + " 秒"
               + (IsDefault ? "｜預設快照" : "");
    }
}

/// <summary>
/// （A30）開發者跳關的目的地。重新載入場景後由 PhaseManager 依這個值套用狀態。
/// </summary>
public enum DevJumpTarget
{
    /// <summary>沒有開發者跳關（一般重新挑戰或正常開始）。</summary>
    None,
    /// <summary>故事一開始前（第二階段，淨化 200）。</summary>
    Story1,
    /// <summary>故事二開始前（淨化 350、貼片 1）。</summary>
    Story2,
    /// <summary>故事三開始前（淨化 500、貼片 1、口嚼錠 1）。</summary>
    Story3,
    /// <summary>寶箱前（淨化 600、三段故事完成、有藏寶圖、貼片 1、口嚼錠 1）。</summary>
    TreasureChest,
    /// <summary>第三階段（A19 的起點流程與快照）。</summary>
    Phase3
}

/// <summary>
/// 第三階段起點：保存快照，讓「從第三階段重新挑戰」（A19）和「開發者跳到第三階段」（F4）共用同一個起點流程。
/// 這是 static 類別，重新載入場景後資料還在；回到主選單、重新開始一整局、每次按 Play 時清除。
/// 規則（GDD 10.3、DECISIONS）：
/// - HP、道具：還原成「第一次」進入第三階段時的快照（之後再重試也一樣用第一次的）。
/// - 用時：持續累計，從失敗那一刻接著算。
/// - 淨化進度從 60% 開始；新手教學與三個事件都視為已完成。
/// - 沒有真正玩過就跳到第三階段：使用預設快照（HP 100，貼片、口嚼錠、噴霧各 1）。
/// 規格見 docs/INTERFACES.md「第三階段起點」。
/// 【A11】快照的存取已完成。【A19 完成】重新挑戰：RequestRetry → 重新載入 → PhaseManager 套用起點 → ConsumePendingRetry；
/// 開發者一開場就跳（RequestDevStart）走同一條路。
/// 【A30 完成】開發者跳關（故事一／二／三前、寶箱前、第三階段）都改成重新載入場景：RequestDevJump／RequestDevStart → 重新載入
/// → PhaseManager 依 PendingDevJump 套用狀態。IsRetryPending 的意思放寬為「下一次載入要跳過序章與開場」。
/// </summary>
public static class Phase3Checkpoint
{
    private static Phase3Snapshot _snapshot;
    private static bool _isRetryPending;
    private static float _carriedElapsedTime;
    private static int _retryCount;

    /// <summary>是否已經有快照（第一次進入第三階段後就有）。</summary>
    public static bool HasSnapshot => _snapshot != null;

    /// <summary>第一次進入第三階段時的快照（回傳複製品）；沒有時 null。</summary>
    public static Phase3Snapshot Snapshot => _snapshot != null ? _snapshot.Clone() : null;

    /// <summary>
    /// 下一次載入 GameScene 時，是否要**跳過序章與開場**、由 A 直接套用起點：
    /// 從第三階段重新挑戰（A19），或開發者跳關（A30：故事一／二／三前、寶箱前、第三階段，見 PendingDevJump）。
    /// 【A19】B 的開場演出、C 的開場對話框看到 true 就不要播放／顯示。
    /// </summary>
    public static bool IsRetryPending => _isRetryPending;

    /// <summary>重新挑戰時要接續的用時（秒）。</summary>
    public static float CarriedElapsedTime => _carriedElapsedTime;

    /// <summary>已經從第三階段重新挑戰了幾次。</summary>
    public static int RetryCount => _retryCount;

    /// <summary>
    /// 【只給 PhaseManager】第一次進入第三階段時存下快照。已經有快照時不覆蓋，回傳 false。
    /// </summary>
    public static bool SaveFirstEntry(Phase3Snapshot snapshot)
    {
        if (snapshot == null)
        {
            return false;
        }
        if (_snapshot != null)
        {
            Debug.Log("[Phase3Checkpoint] 已經有第一次進入第三階段的快照，不覆蓋。目前快照：" + _snapshot);
            return false;
        }

        _snapshot = snapshot.Clone();
        Debug.Log("[Phase3Checkpoint] 存下第三階段快照：" + _snapshot);
        return true;
    }

    /// <summary>預設快照：HP 100，尼古丁貼片 1、尼古丁口嚼錠 1、尼古丁戒菸噴霧 1（開發者沒有真正玩過就跳到第三階段時用）。</summary>
    public static Phase3Snapshot CreateDefault()
    {
        return new Phase3Snapshot
        {
            Hp = 100f,
            Items = new List<ItemStack>
            {
                new ItemStack(ItemType.NicotinePatch, 1),
                new ItemStack(ItemType.NicotineGum, 1),
                new ItemStack(ItemType.NicotineSpray, 1),
            },
            ItemsCaptured = true,
            ElapsedAtEntry = 0f,
            IsDefault = true,
        };
    }

    /// <summary>
    /// 這次待處理的起點是不是「開發者一開場就跳到第三階段」（A19／F4）。
    /// true = 開發者跳關（登場動畫不能跳過、不算重新挑戰次數）；false = 真正的重新挑戰。沒有待處理時 false。
    /// </summary>
    public static bool IsPendingDevStart => _isRetryPending && _isPendingDevStart;

    private static bool _isPendingDevStart;
    private static DevJumpTarget _pendingDevJump = DevJumpTarget.None;

    /// <summary>
    /// （A30）這次待處理的開發者跳關要跳到哪裡。沒有待處理、或待處理的是真正的重新挑戰時 None。
    /// </summary>
    public static DevJumpTarget PendingDevJump => _isRetryPending && _isPendingDevStart ? _pendingDevJump : DevJumpTarget.None;

    /// <summary>
    /// 【只給 GameManager（A19）】要求下次載入場景時從第三階段起點開始，並記下要接續的用時、重新挑戰次數 +1。
    /// 沒有快照時不會設定（回傳 false）。
    /// </summary>
    public static bool RequestRetry(float elapsedAtFailure)
    {
        if (_snapshot == null)
        {
            Debug.LogWarning("[Phase3Checkpoint] 沒有第三階段快照，不能重新挑戰。");
            return false;
        }

        _isRetryPending = true;
        _isPendingDevStart = false;
        _pendingDevJump = DevJumpTarget.None;
        _carriedElapsedTime = Mathf.Max(0f, elapsedAtFailure);
        _retryCount++;
        Debug.Log("[Phase3Checkpoint] 要求從第三階段重新挑戰（第 " + _retryCount + " 次），接續用時 "
                  + _carriedElapsedTime.ToString("F1") + " 秒。快照：" + _snapshot);
        return true;
    }

    /// <summary>
    /// 【只給 GameManager 的開發者跳關（A19／F4）】一開場就跳到第三階段：沒有快照時用預設快照，
    /// 用時從 0 開始，不算重新挑戰次數。下次載入場景時從第三階段起點開始。
    /// </summary>
    public static void RequestDevStart()
    {
        RequestDevStart(0f, null);
    }

    /// <summary>
    /// 【只給 GameManager 的開發者跳關（A30）】跳到第三階段（重新載入）。
    /// 已經有第一次進入的快照就用它；沒有時用 fallbackSnapshot（第一、二階段中跳：當下的 HP 與道具），
    /// fallbackSnapshot 也是 null 時用預設快照。carriedElapsedTime = 重新載入後接續的用時（開場中跳傳 0）。不算重新挑戰次數。
    /// </summary>
    public static void RequestDevStart(float carriedElapsedTime, Phase3Snapshot fallbackSnapshot)
    {
        if (_snapshot == null)
        {
            _snapshot = fallbackSnapshot != null ? fallbackSnapshot.Clone() : CreateDefault();
            Debug.Log("[Phase3Checkpoint] 開發者跳到第三階段：存下快照：" + _snapshot);
        }

        _isRetryPending = true;
        _isPendingDevStart = true;
        _pendingDevJump = DevJumpTarget.Phase3;
        _carriedElapsedTime = Mathf.Max(0f, carriedElapsedTime);
    }

    /// <summary>
    /// 【只給 GameManager 的開發者跳關（A30）】跳到故事一／二／三開始前、或寶箱前（重新載入）。
    /// 等於開始新的一局：清掉舊的第三階段快照與重新挑戰次數。carriedElapsedTime = 重新載入後接續的用時。
    /// target 不是 Story1～3、TreasureChest 時不設定，回傳 false。
    /// </summary>
    public static bool RequestDevJump(DevJumpTarget target, float carriedElapsedTime)
    {
        if (target != DevJumpTarget.Story1 && target != DevJumpTarget.Story2
            && target != DevJumpTarget.Story3 && target != DevJumpTarget.TreasureChest)
        {
            Debug.LogWarning("[Phase3Checkpoint] RequestDevJump 只接受故事一～三、寶箱（收到 " + target + "）。第三階段請用 RequestDevStart。");
            return false;
        }

        _snapshot = null;
        _retryCount = 0;
        _isRetryPending = true;
        _isPendingDevStart = true;
        _pendingDevJump = target;
        _carriedElapsedTime = Mathf.Max(0f, carriedElapsedTime);
        Debug.Log("[Phase3Checkpoint] 開發者跳關：" + target + "，接續用時 " + _carriedElapsedTime.ToString("F1") + " 秒（已清掉舊的第三階段快照）。");
        return true;
    }

    /// <summary>
    /// 【只給 PhaseManager（A19）】場景載入後套用起點時呼叫：取消「待重新挑戰」標記。
    /// 累計用時、重新挑戰次數、快照都保留。
    /// </summary>
    public static void ConsumePendingRetry()
    {
        _isRetryPending = false;
        _isPendingDevStart = false;
        _pendingDevJump = DevJumpTarget.None;
    }

    /// <summary>清除快照與重新挑戰的資料（回到主選單、重新開始一整局時由 GameManager 呼叫）。</summary>
    public static void Clear()
    {
        _snapshot = null;
        _isRetryPending = false;
        _isPendingDevStart = false;
        _pendingDevJump = DevJumpTarget.None;
        _carriedElapsedTime = 0f;
        _retryCount = 0;
    }

    /// <summary>每次按 Play 時清空（就算專案關閉 Domain Reload 也不會留下上一次的快照）。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Clear();
    }
}
