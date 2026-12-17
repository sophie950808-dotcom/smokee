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

    private Image[] _comboTiles;
    private TMP_Text[] _comboLabels;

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
    private void Ended(SmokerNPC npc, bool success) { Clear(); StartCoroutine(ShowArtFeedback(success)); }
    private System.Collections.IEnumerator ShowArtFeedback(bool success)
    {
        var canvas=CUIBuilder.Canvas(transform,"UArtQteFeedback",190);
        var icon=CUIBuilder.Image(canvas,"UArtFeedback",new Vector2(112,112),new Vector2(0,70),Color.white);icon.sprite=UArtTheme.Art(success?"success":"failure");icon.raycastTarget=false;
        var text=CUIBuilder.Text(canvas,"Feedback",new Vector2(700,80),new Vector2(0,-30),success?"成功熄滅":"未能熄滅，再試一次",36,CubicFontThemeRuntime.Resolve(null));
        text.color=UArtTheme.Ink;var plate=text.gameObject.AddComponent<UArtTextPlate>();plate.Refresh();
        yield return new WaitForSecondsRealtime(1.2f);if(canvas)Destroy(canvas.gameObject);
    }

    private void Refresh()
    {
        SmokerNPC npc = SmokerNPC.ActiveQte;
        if (!npc || !npc.isActiveAndEnabled) { Clear(); return; }

        if (_panel) _panel.SetActive(true);
        float pressRatio = Mathf.Clamp01((float)npc.QtePresses / Mathf.Max(1, npc.QteRequired));
        float timeRatio = Mathf.Clamp01(npc.QteTimeRemaining / Mathf.Max(0.001f, npc.QteDuration));

        var combo = npc.QteComboLabels;
        bool hasCombo = combo != null && combo.Count > 0;
        if (_title)
        {
            _title.text = npc.QteJustMissed
                ? npc.DisplayName + "｜按錯了，進度保留！"
                : hasCombo
                    ? npc.DisplayName + "｜依序拼出 " + string.Join("", combo) + " 熄菸"
                    : npc.DisplayName + "｜連打 E 捏熄菸蒂";
        }

        if (_pressText)
        {
            _pressText.gameObject.SetActive(!hasCombo);
            if (!hasCombo) _pressText.text = npc.QtePresses + " / " + npc.QteRequired;
        }

        RefreshComboTiles(npc);
        // 【A 修改 C 的檔案，2026-12-17】按鍵組合模式只留上方 W/E/D 按鍵格，圓圈（進度與倒數圓環）隱藏；剩餘秒數文字保留
        SetRingsVisible(!hasCombo);
        if (_timeText) _timeText.text = "剩餘 " + Mathf.Max(0f, npc.QteTimeRemaining).ToString("F1") + " 秒";

        if (_pressFill)
        {
            _pressFill.fillAmount = pressRatio;
            _pressFill.color = Color.Lerp(UArtTheme.Olive, UArtTheme.Orange, pressRatio);
        }
        if (_timeFill)
        {
            _timeFill.fillAmount = timeRatio;
            _timeFill.color = timeRatio < 0.35f
                ? UArtTheme.Orange
                : UArtTheme.Olive;
        }
    }

    /// <summary>【A 新增，2026-12-17】顯示或隱藏兩個圓環（含底下的灰色軌道）。</summary>
    private void SetRingsVisible(bool visible)
    {
        SetRingVisible(_pressFill, visible);
        SetRingVisible(_timeFill, visible);
    }

    private void SetRingVisible(Image fill, bool visible)
    {
        if (fill == null) return;
        Transform track = fill.transform.parent;
        GameObject go = track != null && _panel != null && track != _panel.transform ? track.gameObject : fill.gameObject;
        if (go.activeSelf != visible) go.SetActive(visible);
    }

    private void Clear()
    {
        if (_panel) _panel.SetActive(false);
        if (_pressFill) _pressFill.fillAmount = 0f;
        if (_timeFill) _timeFill.fillAmount = 0f;
        if (_pressText) _pressText.text = string.Empty;
        if (_timeText) _timeText.text = string.Empty;
        if (_comboTiles != null)
        {
            for (int i = 0; i < _comboTiles.Length; i++)
            {
                if (_comboTiles[i]) _comboTiles[i].gameObject.SetActive(false);
            }
        }
    }

    private void EnsureComboTiles()
    {
        if (_comboTiles != null || _panel == null) return;
        const int count = 6;
        _comboTiles = new Image[count];
        _comboLabels = new TMP_Text[count];
        TMP_FontAsset sharedFont = _title != null ? _title.font : (_pressText != null ? _pressText.font : null);

        for (int i = 0; i < count; i++)
        {
            GameObject tileGo = new GameObject("ComboTile_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            tileGo.transform.SetParent(_panel.transform, false);
            RectTransform rt = tileGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2((i - 1) * 174f, -6f);
            rt.sizeDelta = new Vector2(136f, 136f);

            Image bg = tileGo.GetComponent<Image>();
            bg.color = UArtTheme.Paper;
            bg.raycastTarget = false;
            _comboTiles[i] = bg;

            GameObject textGo = new GameObject("KeyLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(tileGo.transform, false);
            RectTransform trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            TextMeshProUGUI label = textGo.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) label.font = sharedFont;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = 70f;
            label.color = UArtTheme.Ink;
            label.raycastTarget = false;
            _comboLabels[i] = label;

            tileGo.SetActive(false);
        }
    }

    private void RefreshComboTiles(SmokerNPC npc)
    {
        EnsureComboTiles();
        if (_comboTiles == null) return;

        var combo = npc.QteComboLabels;
        bool hasCombo = combo != null && combo.Count > 0;
        for (int i = 0; i < _comboTiles.Length; i++)
        {
            if (!hasCombo || i >= combo.Count)
            {
                _comboTiles[i].gameObject.SetActive(false);
                continue;
            }

            _comboTiles[i].gameObject.SetActive(true);
            _comboTiles[i].transform.SetAsLastSibling();

            float shake = npc.QteJustMissed && i == npc.QtePresses ? Mathf.Sin(Time.unscaledTime * 75f) * 6f : 0f;
            _comboTiles[i].rectTransform.anchoredPosition = new Vector2((i - (combo.Count - 1) * .5f) * 158f + shake, 0f);
            bool done = i < npc.QtePresses;
            bool current = i == npc.QtePresses;

            if (done)
            {
                _comboTiles[i].color = UArtTheme.Olive;
                _comboTiles[i].rectTransform.localScale = Vector3.one;
                _comboLabels[i].text = combo[i];
                _comboLabels[i].color = Color.white;
            }
            else if (current)
            {
                _comboTiles[i].color = npc.QteJustMissed
                    ? UArtTheme.Orange
                    : UArtTheme.Orange;
                _comboTiles[i].rectTransform.localScale = Vector3.one * 1.18f;
                _comboLabels[i].text = combo[i];
                _comboLabels[i].color = npc.QteJustMissed ? Color.white : new Color(0.08f, 0.10f, 0.14f, 1f);
            }
            else
            {
                _comboTiles[i].color = UArtTheme.Paper;
                _comboTiles[i].rectTransform.localScale = Vector3.one;
                _comboLabels[i].text = combo[i];
                _comboLabels[i].color = UArtTheme.Ink;
            }
        }
    }

    private void OnDisable()
    {
        SmokerNPC.OnQteStarted -= Started;
        SmokerNPC.OnQteProgress -= Progress;
        SmokerNPC.OnQteEnded -= Ended;
        Clear();
    }

    /// <summary>中央大型字母鍵；移除圓環與整片底板，核心仍負責按鍵判定。</summary>
    public void ApplyKeyStyle()
    {
        if(!_panel)return;
        var panel=_panel.GetComponent<RectTransform>();panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,.5f);panel.sizeDelta=new Vector2(1080,430);panel.anchoredPosition=Vector2.zero;
        foreach(var image in _panel.GetComponentsInChildren<Image>(true))image.enabled=image.name.StartsWith("ComboTile_");
        void Label(TMP_Text text,Vector2 size,Vector2 position,float font){if(!text)return;var rect=text.rectTransform;rect.SetParent(panel,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=size;rect.anchoredPosition=position;text.font=CubicFontThemeRuntime.Resolve(text.font);text.fontSize=font;text.enableAutoSizing=false;text.alignment=TextAlignmentOptions.Center;UArtTheme.Plain(text);}
        Label(_title,new Vector2(1020,100),new Vector2(0,150),32);Label(_timeText,new Vector2(800,60),new Vector2(0,-125),30);Label(_pressText,new Vector2(800,70),new Vector2(0,0),38);
        EnsureComboTiles();for(int i=0;i<_comboTiles.Length;i++){var tile=_comboTiles[i];tile.rectTransform.sizeDelta=new Vector2(136,136);tile.rectTransform.anchoredPosition=new Vector2((i-2.5f)*158,0);tile.sprite=UArtTheme.Art("word-card");tile.type=Image.Type.Sliced;_comboLabels[i].font=CubicFontThemeRuntime.Resolve(_comboLabels[i].font);_comboLabels[i].fontSize=70;_comboLabels[i].color=UArtTheme.Ink;}
    }
    private void SetupRingStyle(){ApplyKeyStyle();}

}
