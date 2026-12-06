using System;
using UnityEngine;

/// <summary>
/// 給玩家道具的統一入口，讓 A、B 的程式不用直接依賴 C 的背包。
/// B 的故事事件（貼片、口嚼錠）、A 的寶箱（噴霧）呼叫 Grant；C 的 Inventory 監聽 OnItemGranted 加進背包。
/// 規格見 docs/INTERFACES.md 第 12 節（3.0 道具取得畫面見第 29 節）。
/// </summary>
public static class ItemRewards
{
    /// <summary>給玩家一個道具時觸發。參數：道具種類。C 的 Inventory 監聽。</summary>
    public static event Action<ItemType> OnItemGranted;

    /// <summary>
    /// （3.0）要顯示「道具取得畫面」時觸發。參數：道具種類、玩家關掉畫面後要呼叫的 callback。
    /// C 的 ItemAcquiredUI 監聽：顯示畫面 → 玩家用滑鼠點關閉 → 呼叫 callback（一定要呼叫，否則流程會卡住）。
    /// </summary>
    public static event Action<ItemType, Action> OnItemPresentRequested;

    /// <summary>給玩家一個道具（B 的故事事件、A 的寶箱呼叫）。</summary>
    public static void Grant(ItemType type)
    {
        if (OnItemGranted == null)
        {
            Debug.LogWarning("[ItemRewards] 沒有背包在監聽 OnItemGranted，道具 " + type + " 沒有加進背包。");
            return;
        }

        OnItemGranted.Invoke(type);
    }

    /// <summary>
    /// （3.0）給玩家一個道具，並顯示道具取得畫面；玩家關掉畫面後呼叫 onClosed。
    /// 先觸發 OnItemGranted（加進背包），再觸發 OnItemPresentRequested。
    /// 沒有任何畫面在監聽時，會立刻呼叫 onClosed（流程不會卡住）。
    /// </summary>
    public static void Grant(ItemType type, Action onClosed)
    {
        Grant(type);

        if (OnItemPresentRequested == null)
        {
            Debug.LogWarning("[ItemRewards] 沒有道具取得畫面在監聽 OnItemPresentRequested，直接繼續流程。");
            onClosed?.Invoke();
            return;
        }

        OnItemPresentRequested.Invoke(type, onClosed);
    }

    /// <summary>每次進入 Play 時清掉監聽者（就算關閉 Domain Reload 也不會留下舊的）。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnItemGranted = null;
        OnItemPresentRequested = null;
    }
}
