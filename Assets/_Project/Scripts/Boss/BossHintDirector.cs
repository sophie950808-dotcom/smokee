using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// （3.0）第三階段動態提示的導演：判斷「什麼時候該出哪一則提示」，用 OnHintRequested 通知 C 的 DynamicHintUI。
/// 提示文字、位置、秒數放在 C 的資料；次數、冷卻、門檻放在這裡的 Inspector。
/// 掛在 GameManager 物件上。每種提示同一場只出現一次（有冷卻的例外）；重新挑戰時全部重播。
/// 規格見 docs/INTERFACES.md 第 28 節。
/// 【A29 完成】目前是空殼：只有開發者工具的 DevRequest 會發出提示。
/// </summary>
public class BossHintDirector : MonoBehaviour
{
    /// <summary>場景中唯一的提示導演。</summary>
    public static BossHintDirector Instance { get; private set; }

    /// <summary>要顯示某則動態提示時觸發。參數：提示編號。C 的 DynamicHintUI 監聽（排隊由 C 處理）。</summary>
    public event Action<BossHintId> OnHintRequested;

#pragma warning disable 67 // A29 才會觸發
    /// <summary>
    /// 玩家 2 公尺內（水平）最近的「還在抽菸」的 NPC 改變時觸發；離開時參數是 null。
    /// C 在 NPC 頭上顯示「[E] 連打熄菸」。
    /// </summary>
    public event Action<SmokerNPC> OnNearbySmokerChanged;
#pragma warning restore 67

    private readonly HashSet<BossHintId> _shown = new HashSet<BossHintId>();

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
            Debug.LogWarning("[BossHintDirector] 場景中有超過一個 BossHintDirector，請只保留一個。", this);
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

    /// <summary>【開發者工具用】這場 BOSS 戰是否已經顯示過某則提示。</summary>
    public bool HasShown(BossHintId id)
    {
        return _shown.Contains(id);
    }

    /// <summary>【只給 A 的 DevTools】強制發出一次提示（不管次數與冷卻）。開發者模式關閉時沒有作用。</summary>
    public void DevRequest(BossHintId id)
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }

        _shown.Add(id);
        OnHintRequested?.Invoke(id);
    }
}
