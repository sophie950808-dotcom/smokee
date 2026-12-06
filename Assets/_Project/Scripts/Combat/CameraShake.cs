using UnityEngine;

/// <summary>
/// （3.0）鏡頭震動。任何人都可以呼叫 Shake（例如 A 的打擊回饋、B 的 BOSS 落地）。
/// 實際幅度會乘上 GameSettings.CameraShakeIntensity；強度 0 或暫停中不震。
/// 規格見 docs/INTERFACES.md 第 27 節。
/// 【A28 完成】目前是空殼：呼叫 Shake 不會有任何效果。A28 會讓它自動掛到 Main Camera。
/// </summary>
public class CameraShake : MonoBehaviour
{
    /// <summary>場景中唯一的鏡頭震動（A28 之前可能是 null，呼叫前請先檢查）。</summary>
    public static CameraShake Instance { get; private set; }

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
            Debug.LogWarning("[CameraShake] 場景中有超過一個 CameraShake，請只保留一個。", this);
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

    /// <summary>
    /// 震動鏡頭。duration：秒數（真實時間）；amplitude：幅度（公尺）。
    /// 【A28 完成】目前沒有作用。
    /// </summary>
    public void Shake(float duration, float amplitude)
    {
        // A28 實作
    }
}
