using UnityEngine;

/// <summary>
/// 卡通風天空（取代 Unity 預設天空）。由 PhaseLighting 在遊戲開始時自動加上，不用手動掛。
/// 每幀讀「現在的」霧、環境光、太陽算出天空顏色，所以黃昏、結局變白天時天空會自己跟著變。
/// 地平線顏色 = 霧的顏色，讓遠處的建築與地圖邊界融進天空。想調外觀：Play 中選有 PhaseLighting 的物件。
/// </summary>
[DisallowMultipleComponent]
public class StylizedSky : MonoBehaviour
{
    private const string ShaderResource = "SmokeeStylizedSky";

    [Header("雲")]
    [Tooltip("雲量：0 = 沒有雲，1 = 幾乎全滿")]
    [Range(0f, 1f)] [SerializeField] private float _cloudAmount = 0.4f;
    [Tooltip("雲的細碎程度（越大越小朵）")]
    [SerializeField] private float _cloudScale = 1.1f;
    [Tooltip("雲飄動的速度")]
    [SerializeField] private float _cloudSpeed = 0.012f;

    [Header("天空")]
    [Tooltip("地平線霧帶的高度：越大，遠處建築越容易融進霧裡")]
    [Range(0f, 0.5f)] [SerializeField] private float _horizonHeight = 0.08f;
    [Tooltip("太陽大小")]
    [Range(0f, 0.2f)] [SerializeField] private float _sunSize = 0.045f;
    [Tooltip("天頂顏色的鮮豔程度")]
    [SerializeField] private float _zenithSaturation = 1.9f;

    private Material _material;
    private Material _originalSkybox;
    private Light _sun;

    /// <summary>指定太陽（Directional Light），天空的太陽會畫在它照過來的方向。</summary>
    public void SetSun(Light sun)
    {
        _sun = sun;
    }

    private void Start()
    {
        Shader shader = Resources.Load<Shader>(ShaderResource);
        if (shader == null || !shader.isSupported)
        {
            Debug.LogWarning("[StylizedSky] 天空的 Shader 找不到或不支援，先用原本的天空。", this);
            enabled = false;
            return;
        }

        _originalSkybox = RenderSettings.skybox;
        _material = new Material(shader) { name = "StylizedSky（執行時產生）" };
        Refresh();
        RenderSettings.skybox = _material;
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void OnDestroy()
    {
        if (_material == null)
        {
            return;
        }
        if (RenderSettings.skybox == _material)
        {
            RenderSettings.skybox = _originalSkybox;
        }
        Destroy(_material);
    }

    private void Refresh()
    {
        if (_material == null)
        {
            return;
        }

        Color horizon = RenderSettings.fogColor;
        Color sunColor = _sun != null ? _sun.color : Color.white;

        Color.RGBToHSV(RenderSettings.ambientSkyColor, out float h, out float s, out float v);
        Color zenith = Color.HSVToRGB(h, Mathf.Clamp01(s * _zenithSaturation), v);
        Color mid = Color.Lerp(Color.Lerp(horizon, zenith, 0.45f), sunColor, 0.15f);

        Color cloudLight = Color.Lerp(Color.white, sunColor, 0.35f);
        Color cloudDark = Color.Lerp(horizon, zenith, 0.5f);
        float cloudAmount = _cloudAmount;
        float cloudSpeed = _cloudSpeed;

        // BOSS 戰「風雲變色」：戲劇感紅紫暴風天＋翻湧烏雲＋閃電（保持亮度讓場景與天空清楚不死黑）
        float storm = BossStormAtmosphere.StormWeight;
        float flash = BossStormAtmosphere.LightningFlash;
        if (storm > 0.001f)
        {
            horizon = Color.Lerp(horizon, new Color(0.76f, 0.38f, 0.32f), storm);
            mid = Color.Lerp(mid, new Color(0.55f, 0.28f, 0.48f), storm);
            zenith = Color.Lerp(zenith, new Color(0.26f, 0.18f, 0.42f), storm);
            cloudLight = Color.Lerp(cloudLight, new Color(0.86f, 0.54f, 0.52f), storm);
            cloudDark = Color.Lerp(cloudDark, new Color(0.30f, 0.20f, 0.38f), storm);
            cloudAmount = Mathf.Lerp(cloudAmount, 0.76f, storm);
            cloudSpeed = Mathf.Lerp(cloudSpeed, 0.085f, storm);
        }
        if (flash > 0.001f)
        {
            Color boltTint = new Color(0.90f, 0.86f, 1.0f);
            cloudLight = Color.Lerp(cloudLight, boltTint, flash * 0.85f);
            mid = Color.Lerp(mid, boltTint, flash * 0.45f);
            horizon = Color.Lerp(horizon, boltTint, flash * 0.25f);
        }

        _material.SetColor("_HorizonColor", horizon);
        _material.SetColor("_MidColor", mid);
        _material.SetColor("_ZenithColor", zenith);
        _material.SetColor("_SunColor", sunColor);
        _material.SetColor("_CloudLight", cloudLight);
        _material.SetColor("_CloudDark", cloudDark);
        _material.SetVector("_SunDirection", _sun != null ? -_sun.transform.forward : new Vector3(0.3f, 0.4f, 0.8f));
        _material.SetFloat("_CloudAmount", cloudAmount);
        _material.SetFloat("_CloudScale", _cloudScale);
        _material.SetFloat("_CloudSpeed", cloudSpeed);
        _material.SetFloat("_HorizonHeight", _horizonHeight);
        _material.SetFloat("_SunSize", _sunSize);
    }
}
