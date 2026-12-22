using UnityEngine;
using UnityEngine.InputSystem; // [I1 整合] 新版 Input System
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 暴露畫面效果控制器 (任務 B.5)
/// 負責根據暴露值 (0~100) 呈現暗角、色調變灰霧、邊緣窒息感
/// 企劃書規格：4.5 節、10.3 節、18.3 節
/// [I1 整合] 畫法由 OnGUI 改為 URP Volume（規格 DECISIONS.md：畫面後製使用 URP Volume）。
/// 原因：OnGUI 一定畫在所有 Canvas UI 上面，會蓋住 HUD。計算方式與上限保護沿用 B 的設計。
/// </summary>
public class ExposureScreenEffect : MonoBehaviour
{
    public static ExposureScreenEffect Instance { get; private set; }

    [Header("測試專用 (B5 階段用假暴露值測試)")]
    [Tooltip("勾選後可在 Inspector 拉動下方滑桿測試效果")]
    public bool testMode = true;

    [Range(0f, 100f)]
    [Tooltip("手動測試用的暴露值 (0 ~ 100)")]
    public float fakeExposureValue = 0f;

    [Header("當前暴露值 (0~100)")]
    [Range(0f, 100f)]
    [SerializeField] private float currentExposure = 0f;

    [Header("效果上限保護 (企劃書 18.3 節)")]
    [Range(0.3f, 0.95f)]
    [Tooltip("暗角與煙霧的最大遮擋透明度，保留中央視野清晰")]
    public float maxAlphaLimit = 0.82f;

    [Header("拒絕幫忙即時煙霧濾鏡 (B24：加快視覺回饋，不影響 A 的扣血速度)")]
    [Tooltip("拒絕幫忙後，畫面明顯變灰暗角所需的淡入秒數")]
    public float refusalFadeInSeconds = 2.5f;
    [Tooltip("回頭答應幫忙後，灰霧平滑散開的淡出秒數")]
    public float refusalFadeOutSeconds = 1.5f;
    [Range(0f, 0.8f)]
    [Tooltip("拒絕期間的基礎暗角強度")]
    public float refusalVignetteIntensity = 0.55f;
    [Range(0f, 100f)]
    [Tooltip("拒絕期間的畫面去飽和度（越高越灰暗）")]
    public float refusalDesaturation = 65f;
    [Range(0f, 1.2f)]
    [Tooltip("拒絕期間的畫面微調暗程度")]
    public float refusalDarken = 0.35f;

    [Header("V06 受傷邊緣閃紅設定")]
    [Tooltip("玩家扣血時畫面邊緣閃紅的持續秒數")]
    public float damageFlashDuration = 0.2f;
    [Tooltip("受傷閃紅顏色")]
    public Color damageFlashColor = new Color(0.88f, 0.08f, 0.08f, 1f);
    [Range(0f, 0.8f)]
    [Tooltip("受傷閃紅額外增加的暗角強度")]
    public float damageFlashBoost = 0.42f;

    // [I1 整合] URP Volume 與效果（在 Awake 用程式建立）
    private Volume exposureVolume;
    private VolumeProfile volumeProfile;
    private Vignette vignette;
    private ColorAdjustments colorAdjustments;
    private ExposureSystem exposureSystem; // [I1 整合] 玩家的暴露值來源（自動在場景裡找）
    private PlayerHealth subscribedHealth;
    private float refusalBlend = 0f;       // 0 ~ 1 拒絕期間即時煙霧濾鏡權重
    private float damageFlashTimer = 0f;
    private float endedFade = 1f;          // 【A 修改 B 的檔案，2026-12-22】結算時整個特效淡出（1 = 正常、0 = 關閉）
    private const float EndedFadeSeconds = 0.5f;
    private static readonly Color DefaultSmokeVignetteColor = new Color(0.12f, 0.1f, 0.14f);

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else // [I1 整合] 只刪掉多出來的元件，不刪整個物件
        {
            Debug.LogWarning("[暴露畫面效果] 場景中有超過一個 ExposureScreenEffect，已移除多出來的元件。", this);
            Destroy(this);
            return; // 不再建立第二個 Volume
        }

        CreateVolume(); // [I1 整合] 原本是 GenerateVignetteTexture()
    }

    private void Start()
    {
        // [I1 整合] Main Camera 沒開後製時 Volume 不會有效果，執行時自動打開（不會存進場景）
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            UniversalAdditionalCameraData cameraData = mainCamera.GetUniversalAdditionalCameraData();
            if (cameraData != null && !cameraData.renderPostProcessing)
            {
                cameraData.renderPostProcessing = true;
                Debug.Log("[暴露畫面效果] Main Camera 的 Post Processing 沒有開，已在執行時自動打開。想固定的話請在 Main Camera 的 Inspector 勾選 Rendering → Post Processing。");
            }
        }
    }

    private void OnDestroy()
    {
        if (subscribedHealth != null)
        {
            subscribedHealth.OnDamaged -= HandlePlayerDamaged;
            subscribedHealth = null;
        }
        // [I1 整合] 清掉執行時建立的 Volume 設定檔
        if (volumeProfile != null) Destroy(volumeProfile);
        if (Instance == this) Instance = null; // [I1 整合] 清掉 Instance，避免指向已刪除的物件
    }

    private void BindPlayerHealth()
    {
        if (subscribedHealth != null) return;
        PlayerHealth hp = FindFirstObjectByType<PlayerHealth>();
        if (hp != null)
        {
            subscribedHealth = hp;
            subscribedHealth.OnDamaged += HandlePlayerDamaged;
        }
    }

    private void HandlePlayerDamaged(float amount, DamageSource source)
    {
        if (amount > 0f)
        {
            damageFlashTimer = Mathf.Max(0.05f, damageFlashDuration);
        }
    }

    private void Update()
    {
        // 測試模式下讀取 Inspector 的滑桿
        if (testMode)
        {
            SetExposure(fakeExposureValue);

            // 支援快捷鍵方便測試：按小鍵盤 + 增加，- 減少
            Keyboard keyboard = Keyboard.current; // [I1 整合] 改用新版 Input System
            if (keyboard != null && (keyboard.equalsKey.isPressed || keyboard.numpadPlusKey.isPressed))
            {
                fakeExposureValue = Mathf.Min(100f, fakeExposureValue + 30f * Time.deltaTime);
            }
            if (keyboard != null && (keyboard.minusKey.isPressed || keyboard.numpadMinusKey.isPressed))
            {
                fakeExposureValue = Mathf.Max(0f, fakeExposureValue - 30f * Time.deltaTime);
            }
        }
        else // [I1 整合] 非測試模式：讀玩家的真實暴露值（規格：B 的畫面效果讀 VisualExposure）
        {
            if (exposureSystem == null) exposureSystem = FindFirstObjectByType<ExposureSystem>();
            if (exposureSystem != null) SetExposure(exposureSystem.VisualExposure);
        }

        UpdateVolume(); // [I1 整合] 依暴露值更新暗角與變灰
    }

    /// <summary>
    /// 公開方法：設定真實暴露值 (供未來 A 組員的 ExposureSystem 呼叫)
    /// </summary>
    public void SetExposure(float value)
    {
        currentExposure = Mathf.Clamp(value, 0f, 100f);
    }

    /// <summary>
    /// [I1 整合] 建立全域 Volume，加上暗角（Vignette）與調色（ColorAdjustments），取代原本的暗角貼圖
    /// </summary>
    private void CreateVolume()
    {
        GameObject volumeObject = new GameObject("ExposureVolume");
        volumeObject.transform.SetParent(transform, false);

        exposureVolume = volumeObject.AddComponent<Volume>();
        exposureVolume.isGlobal = true;
        exposureVolume.priority = 100f; // 比場景裡其他 Volume 優先

        volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        exposureVolume.profile = volumeProfile;

        vignette = volumeProfile.Add<Vignette>(true);
        vignette.color.Override(new Color(0.12f, 0.1f, 0.14f)); // 沿用 B 原本的暗灰煙霧色
        vignette.smoothness.Override(0.6f);
        vignette.intensity.Override(0f);

        colorAdjustments = volumeProfile.Add<ColorAdjustments>(true);
        colorAdjustments.saturation.Override(0f);
        colorAdjustments.postExposure.Override(0f);
    }

    /// <summary>
    /// [I1 整合] 依暴露值更新效果。計算方式沿用 B 原本的 OnGUI 版本
    /// </summary>
    private void UpdateVolume()
    {
        if (vignette == null || colorAdjustments == null) return;

        BindPlayerHealth();

        // 計算暴露強度比率 (0.0 ~ 1.0)
        float ratio = currentExposure / 100f;

        // B24：拒絕幫忙期間平滑拉起即時煙霧灰階與暗角，回頭答應時平滑散開（不改變 A 的扣血節奏）
        bool isRefused = !testMode && PhaseManager.Instance != null && PhaseManager.Instance.IsHelpRefused;
        float targetBlend = isRefused ? 1f : 0f;
        float blendDuration = isRefused ? Mathf.Max(0.1f, refusalFadeInSeconds) : Mathf.Max(0.1f, refusalFadeOutSeconds);
        refusalBlend = Mathf.MoveTowards(refusalBlend, targetBlend, Time.deltaTime / blendDuration);

        // V06：玩家扣血時畫面邊緣閃紅 0.2 秒
        float damageRatio = 0f;
        if (damageFlashTimer > 0f)
        {
            damageFlashTimer = Mathf.Max(0f, damageFlashTimer - Time.unscaledDeltaTime);
            damageRatio = Mathf.Clamp01(damageFlashTimer / Mathf.Max(0.05f, damageFlashDuration));
        }

        // 1. 煙霧暗角＋受傷邊緣閃紅
        float baseVignette = ratio * 1.05f;
        float refusalVignette = refusalBlend * refusalVignetteIntensity;
        float smokeIntensity = Mathf.Min(Mathf.Max(baseVignette, refusalVignette), maxAlphaLimit);
        vignette.color.value = Color.Lerp(DefaultSmokeVignetteColor, damageFlashColor, damageRatio);
        vignette.intensity.value = Mathf.Clamp01(Mathf.Max(smokeIntensity, damageRatio * damageFlashBoost) + damageRatio * 0.15f);

        // 2. 泛灰窒息感：高暴露值 (>= 75) 或拒絕幫忙期間皆呈現灰暗煙霧感
        float greyRatio = currentExposure >= 75f ? (currentExposure - 75f) / 25f : 0f; // 0 ~ 1
        colorAdjustments.saturation.value = Mathf.Min(-70f * greyRatio, -refusalDesaturation * refusalBlend);
        colorAdjustments.postExposure.value = Mathf.Min(-0.5f * greyRatio, -refusalDarken * refusalBlend);

        // 【A 修改 B 的檔案，2026-12-22】結算畫面（勝利、失敗）不顯示暴露特效：Volume 權重 0.5 秒淡到 0。
        // 用 unscaledDeltaTime，結算時時間停住也會淡出；重新開始會重新載入場景，自動恢復。
        bool ended = !testMode && GameManager.Instance != null && GameManager.Instance.State == GameState.Ended;
        endedFade = Mathf.MoveTowards(endedFade, ended ? 0f : 1f, Time.unscaledDeltaTime / EndedFadeSeconds);
        if (exposureVolume != null) exposureVolume.weight = endedFade;
    }

    private void OnGUI()
    {
        // [I1 整合] 暗角與變灰改由 URP Volume 處理，OnGUI 只保留測試模式的除錯文字
        // 3. 測試模式時在左上角顯示數值方便除錯
        if (testMode)
        {
            GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 16;
            labelStyle.normal.textColor = Color.yellow;
            GUI.Label(new Rect(20, 20, 400, 30),
                $"[B5 畫面測試] 假暴露值: {currentExposure:F1} / 100 (可用鍵盤 + / - 鍵調試)", labelStyle);
        }
    }
}
