using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// V12 貼片回血：畫面邊緣淡淡的綠光，約 0.5 秒淡出（第一人稱看不到自己的身體，所以另外加在畫面上）。
/// 執行時自己建立一張全螢幕的 Canvas（sortingOrder 預設 100，在所有 HUD、提示 UI 的下面），不改任何現有 UI。
/// 不使用 URP 後製的暗角：B 的 ExposureScreenEffect（V06）已經用暗角做暴露灰階與受傷閃紅，
/// 兩邊都改暗角會互相蓋掉；這裡用 UI 圖片疊在畫面上，和受傷的紅色可以同時出現。
/// 使用一般遊戲時間：Esc 暫停時停住。
/// 第三段會掛到 Player 上並由貼片使用事件觸發；現在可以在 Play 模式下對元件按右鍵「測試播放」。
/// </summary>
[DisallowMultipleComponent]
public class HealEdgeGlow : MonoBehaviour
{
    [Header("顏色")]
    [Tooltip("淨化特效共用顏色（用其中的「畫面邊緣綠光」）。留空用預設淡綠")]
    [SerializeField] private PurifyFxPalette _palette;

    [Header("可調參數")]
    [Tooltip("最亮時的不透明度。改大 = 綠光更明顯；改小 = 更淡。建議 0.2–0.45")]
    [Range(0f, 1f)]
    [SerializeField] private float _peakAlpha = 0.35f;

    [Tooltip("亮起來要幾秒。改大 = 慢慢亮；改小 = 一下就亮")]
    [SerializeField] private float _fadeInSeconds = 0.08f;

    [Tooltip("淡出要幾秒。改大 = 停留更久；改小 = 很快消失")]
    [SerializeField] private float _fadeOutSeconds = 0.5f;

    [Tooltip("綠光從邊緣往內延伸多寬（畫面寬高的比例）。改大 = 綠光吃進畫面更多；改小 = 只有最外圈")]
    [Range(0.05f, 0.5f)]
    [SerializeField] private float _edgeWidth = 0.18f;

    [Tooltip("Canvas 排序。數字小 = 畫在其他 UI 下面（HUD 是 120 以上）")]
    [SerializeField] private int _sortingOrder = 100;

    private Canvas _canvas;
    private RawImage _image;
    private Texture2D _texture;
    private float _builtEdgeWidth = -1f;
    private float _elapsed;
    private bool _playing;

    /// <summary>播放一次邊緣綠光（正在播時從頭再來）。</summary>
    public void Play()
    {
        EnsureBuilt();
        _elapsed = 0f;
        _playing = true;
        _canvas.enabled = true;
        UpdateAlpha();
    }

    /// <summary>立刻關掉綠光。</summary>
    public void StopImmediately()
    {
        _playing = false;
        if (_canvas != null)
        {
            _canvas.enabled = false;
        }
    }

    [ContextMenu("測試播放（Play 模式）")]
    private void TestPlay()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("[HealEdgeGlow] 請在 Play 模式下測試。", this);
            return;
        }
        Play();
    }

    private void Update()
    {
        if (!_playing)
        {
            return;
        }

        _elapsed += Time.deltaTime;
        if (_elapsed >= _fadeInSeconds + _fadeOutSeconds)
        {
            StopImmediately();
            return;
        }
        UpdateAlpha();
    }

    private void OnDisable()
    {
        StopImmediately();
    }

    private void OnDestroy()
    {
        if (_texture != null)
        {
            Destroy(_texture);
        }
        if (_canvas != null)
        {
            Destroy(_canvas.gameObject);
        }
    }

    private void UpdateAlpha()
    {
        float alpha;
        if (_elapsed < _fadeInSeconds)
        {
            alpha = _fadeInSeconds <= 0f ? 1f : _elapsed / _fadeInSeconds;
        }
        else
        {
            float t = _fadeOutSeconds <= 0f ? 1f : (_elapsed - _fadeInSeconds) / _fadeOutSeconds;
            alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        }

        Color c = _palette != null ? _palette.EdgeGlow : new Color(0.55f, 1f, 0.72f, 1f);
        c.a = alpha * _peakAlpha;
        _image.color = c;
    }

    private void EnsureBuilt()
    {
        if (_canvas == null)
        {
            GameObject go = new GameObject("HealEdgeGlowCanvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = _sortingOrder;

            GameObject imageGo = new GameObject("EdgeGlow");
            imageGo.transform.SetParent(go.transform, false);
            _image = imageGo.AddComponent<RawImage>();
            _image.raycastTarget = false;
            RectTransform rect = _image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _canvas.enabled = false;
        }

        _canvas.sortingOrder = _sortingOrder;

        if (_texture == null || !Mathf.Approximately(_builtEdgeWidth, _edgeWidth))
        {
            BuildTexture();
        }
    }

    private void BuildTexture()
    {
        const int size = 128;
        if (_texture == null)
        {
            _texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HealEdgeGlowTexture",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }

        float width = Mathf.Max(0.01f, _edgeWidth);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float v = (y + 0.5f) / size;
                float d = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)); // 離最近邊緣的距離
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / width));
                _texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        _texture.Apply();
        _image.texture = _texture;
        _builtEdgeWidth = _edgeWidth;
    }
}
