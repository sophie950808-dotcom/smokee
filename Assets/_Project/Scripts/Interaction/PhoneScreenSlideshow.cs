using UnityEngine;

/// <summary>
/// 【D11】手機螢幕輪播：依序切換螢幕的貼圖（阿公手機上的 AI 短劇）。
/// 掛在手機 Prefab 的 Screen 子物件上（Item_Phone_Grandpa，由選單「Tools/Smokee/A - D11 產生短劇畫面並設定阿公手機」自動加上）。
/// 用 MaterialPropertyBlock 換圖，不會改到共用的材質檔。
/// 使用一般的 Time.deltaTime：Esc 暫停（timeScale = 0）時會停住，對話等中斷狀態時照常播放（阿公一直在看）。
/// </summary>
[RequireComponent(typeof(Renderer))]
public class PhoneScreenSlideshow : MonoBehaviour
{
    [Header("輪播")]
    [Tooltip("依序播放的畫面（建議 512 × 1024 直式）；播完回到第一張")]
    [SerializeField] private Texture2D[] _frames;

    [Tooltip("每張畫面停留的秒數（配合 B 的 SND02「AI 短劇」音效長度調整）")]
    [SerializeField, Min(0.1f)] private float _secondsPerFrame = 2f;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

    private Renderer _renderer;
    private MaterialPropertyBlock _block;
    private int _index;
    private float _timer;

    /// <summary>目前顯示第幾張（從 0 開始）。</summary>
    public int CurrentIndex => _index;

    private void Awake()
    {
        _renderer = GetComponent<Renderer>();
        _block = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        _index = 0;
        _timer = 0f;
        ApplyFrame();
    }

    private void Update()
    {
        if (_frames == null || _frames.Length < 2) return;

        _timer += Time.deltaTime;
        while (_timer >= _secondsPerFrame)
        {
            _timer -= _secondsPerFrame;
            _index = (_index + 1) % _frames.Length;
            ApplyFrame();
        }
    }

    private void ApplyFrame()
    {
        if (_renderer == null || _frames == null || _frames.Length == 0) return;
        Texture2D frame = _frames[_index];
        if (frame == null) return;

        _renderer.GetPropertyBlock(_block);
        _block.SetTexture(BaseMapId, frame);
        _renderer.SetPropertyBlock(_block);
    }
}
