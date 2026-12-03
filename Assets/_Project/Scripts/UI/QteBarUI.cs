using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 顯示 A 的 QTE 進度及剩餘時間（圓環進度條樣式）；不讀按鍵、不保存判定狀態。
/// 啟動時自動將原本的條狀 Image 轉為 Radial360 圓環（外環＝連打進度、內環＝剩餘時間）。
/// </summary>
public sealed class QteBarUI : MonoBehaviour
{
    [Header("介面引用")]
    [Tooltip("顯示與隱藏的子面板。")]
    [SerializeField] private GameObject _panel;
    [Tooltip("連打次數填色（外圓環）。")]
    [SerializeField] private Image _pressFill;
    [Tooltip("剩餘時間填色（內圓環）。")]
    [SerializeField] private Image _timeFill;
    [Tooltip("NPC 與按鍵提示。")]
    [SerializeField] private TMP_Text _title;
    [Tooltip("已按次數與目標次數（顯示在圓環中央）。")]
    [SerializeField] private TMP_Text _pressText;
    [Tooltip("核心的剩餘秒數。")]
    [SerializeField] private TMP_Text _timeText;

    private static Sprite _outerRingSprite;
    private static Sprite _innerRingSprite;
    private bool _ringInitialized;

    private void Awake()
    {
        SetupRingStyle();
    }

    private void OnEnable()
    {
        SetupRingStyle();
        SmokerNPC.OnQteStarted += Started;
        SmokerNPC.OnQteProgress += Progress;
        SmokerNPC.OnQteEnded += Ended;
        Refresh();
    }

    private void LateUpdate() => Refresh();
    private void Started(SmokerNPC npc) => Refresh();
    private void Progress(SmokerNPC npc, int presses, int required) => Refresh();
    private void Ended(SmokerNPC npc, bool success) => Clear();

    private void Refresh()
    {
        SmokerNPC npc = SmokerNPC.ActiveQte;
        if (!npc || !npc.isActiveAndEnabled) { Clear(); return; }

        if (_panel) _panel.SetActive(true);
        float pressRatio = Mathf.Clamp01((float)npc.QtePresses / Mathf.Max(1, npc.QteRequired));
        float timeRatio = Mathf.Clamp01(npc.QteTimeRemaining / Mathf.Max(0.001f, npc.QteDuration));

        if (_title) _title.text = npc.DisplayName + "｜連打 E 捏熄菸蒂";
        if (_pressText) _pressText.text = npc.QtePresses + " / " + npc.QteRequired;
        if (_timeText) _timeText.text = "剩餘 " + Mathf.Max(0f, npc.QteTimeRemaining).ToString("F1") + " 秒";

        if (_pressFill)
        {
            _pressFill.fillAmount = pressRatio;
            _pressFill.color = Color.Lerp(new Color(0.25f, 0.85f, 0.45f, 1f), new Color(1f, 0.85f, 0.2f, 1f), pressRatio);
        }
        if (_timeFill)
        {
            _timeFill.fillAmount = timeRatio;
            _timeFill.color = timeRatio < 0.35f
                ? new Color(1f, 0.3f, 0.25f, 0.95f)
                : new Color(0.35f, 0.82f, 1f, 0.9f);
        }
    }

    private void Clear()
    {
        if (_panel) _panel.SetActive(false);
        if (_pressFill) _pressFill.fillAmount = 0f;
        if (_timeFill) _timeFill.fillAmount = 0f;
        if (_pressText) _pressText.text = string.Empty;
        if (_timeText) _timeText.text = string.Empty;
    }

    private void OnDisable()
    {
        SmokerNPC.OnQteStarted -= Started;
        SmokerNPC.OnQteProgress -= Progress;
        SmokerNPC.OnQteEnded -= Ended;
        Clear();
    }

    private void SetupRingStyle()
    {
        if (_ringInitialized) return;
        _ringInitialized = true;

        if (_outerRingSprite == null) _outerRingSprite = CreateRingSprite(256, 0.74f, 0.96f);
        if (_innerRingSprite == null) _innerRingSprite = CreateRingSprite(256, 0.56f, 0.68f);

        if (_panel != null)
        {
            RectTransform panelRect = _panel.GetComponent<RectTransform>();
            if (panelRect != null)
            {
                panelRect.sizeDelta = new Vector2(280f, 300f);
            }
            Image panelBg = _panel.GetComponent<Image>();
            if (panelBg != null)
            {
                panelBg.color = new Color(0.08f, 0.1f, 0.14f, 0.72f);
            }
        }

        ConfigureRingPair(_pressFill, _outerRingSprite, new Color(0.18f, 0.22f, 0.28f, 0.85f), 176f, -6f);
        ConfigureRingPair(_timeFill, _innerRingSprite, new Color(0.14f, 0.18f, 0.24f, 0.65f), 176f, -6f);

        if (_title != null)
        {
            RectTransform r = _title.rectTransform;
            r.anchorMin = new Vector2(0.05f, 0.82f);
            r.anchorMax = new Vector2(0.95f, 0.97f);
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            _title.alignment = TextAlignmentOptions.Center;
        }

        if (_pressText != null)
        {
            RectTransform r = _pressText.rectTransform;
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(0f, -6f);
            r.sizeDelta = new Vector2(120f, 60f);
            _pressText.alignment = TextAlignmentOptions.Center;
            _pressText.fontStyle = FontStyles.Bold;
            _pressText.fontSize = 28f;
            _pressText.transform.SetAsLastSibling();
        }

        if (_timeText != null)
        {
            RectTransform r = _timeText.rectTransform;
            r.anchorMin = new Vector2(0.05f, 0.03f);
            r.anchorMax = new Vector2(0.95f, 0.16f);
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            _timeText.alignment = TextAlignmentOptions.Center;
            _timeText.transform.SetAsLastSibling();
        }
    }

    private static void ConfigureRingPair(Image fillImage, Sprite ringSprite, Color trackColor, float size, float yOffset)
    {
        if (fillImage == null || ringSprite == null) return;

        Transform parent = fillImage.transform.parent;
        if (parent != null)
        {
            RectTransform trackRect = parent.GetComponent<RectTransform>();
            if (trackRect != null)
            {
                trackRect.anchorMin = new Vector2(0.5f, 0.5f);
                trackRect.anchorMax = new Vector2(0.5f, 0.5f);
                trackRect.pivot = new Vector2(0.5f, 0.5f);
                trackRect.anchoredPosition = new Vector2(0f, yOffset);
                trackRect.sizeDelta = new Vector2(size, size);
            }

            Image trackImg = parent.GetComponent<Image>();
            if (trackImg != null)
            {
                trackImg.sprite = ringSprite;
                trackImg.type = Image.Type.Simple;
                trackImg.preserveAspect = true;
                trackImg.color = trackColor;
            }
        }

        RectTransform fillRect = fillImage.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        fillImage.sprite = ringSprite;
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Radial360;
        fillImage.fillOrigin = (int)Image.Origin360.Top;
        fillImage.fillClockwise = true;
        fillImage.preserveAspect = true;
    }

    private static Sprite CreateRingSprite(int resolution, float innerRadius, float outerRadius)
    {
        Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[resolution * resolution];
        float half = (resolution - 1) * 0.5f;
        float feather = 2.0f / half;

        for (int y = 0; y < resolution; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < resolution; x++)
            {
                float dx = (x - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float outerAlpha = 1f - Mathf.Clamp01((dist - (outerRadius - feather)) / feather);
                float innerAlpha = Mathf.Clamp01((dist - innerRadius) / feather);
                float alpha = outerAlpha * innerAlpha;

                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
                pixels[y * resolution + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, resolution, resolution), new Vector2(0.5f, 0.5f), 100f);
    }
}
