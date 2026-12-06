using System;
using UnityEngine;

/// <summary>
/// （3.0）打擊回饋：打到菸怪時頓幀＋鏡頭小震動；玩家被 BOSS 的菸圈、物理攻擊打中時畫面閃紅＋較大震動。
/// 掛在 Player 物件上。打到 BOSS 不震、不頓。
/// 規格見 docs/INTERFACES.md 第 27 節。
/// 【A28 完成】目前是空殼：成員都寫好了，但還不會頓幀、震動、閃紅。
/// </summary>
public class HitFeedback : MonoBehaviour
{
    /// <summary>場景中唯一的打擊回饋。</summary>
    public static HitFeedback Instance { get; private set; }

#pragma warning disable 67 // A28 才會觸發
    /// <summary>
    /// 玩家被 BOSS 的菸圈或物理攻擊打中時觸發（暴露值扣血不觸發）。參數：傷害、來源。
    /// C 的 HP 條震動監聽。
    /// </summary>
    public event Action<float, DamageSource> OnPlayerHitFeedback;
#pragma warning restore 67

    /// <summary>【開發者工具用】目前是否正在頓幀。</summary>
    public bool IsHitStopping { get; private set; }

    /// <summary>每次進入 Play 時先清掉 static 的 Instance。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[HitFeedback] 場景中有超過一個 HitFeedback，請只保留一個。", this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
