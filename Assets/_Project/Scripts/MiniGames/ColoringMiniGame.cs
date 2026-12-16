using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 故事一「全家福塗色」美化版：
/// - 溫馨畫板相框＋高解析度插畫底稿。
/// - 必須挑選對應顏色的畫筆才能上色（拿錯顏色的畫筆不能畫，並提示該換哪一支畫筆！）。
/// - 達門檻後自動補完並呈現溫暖的完成訊息。
/// </summary>
public sealed class ColoringMiniGame : MiniGameView
{
    private const int Width = 192, Height = 120;

    private static readonly Color[] DefaultBrushColors =
    {
        new Color(0.30f, 0.56f, 0.80f), // 0: 天空／爸爸上衣（藍）
        new Color(0.95f, 0.58f, 0.26f), // 1: 小宇上衣／暖陽（橘）
        new Color(0.38f, 0.68f, 0.34f), // 2: 公園草地（綠）
        new Color(0.95f, 0.77f, 0.58f), // 3: 臉龐／牽手（暖膚）
    };
    private static readonly string[] DefaultBrushNames = { "藍色畫筆", "橘色畫筆", "綠色畫筆", "膚色畫筆" };

    private bool[] _painted, _eligible;
    private int[] _requiredBrush;
    private Color[] _pixels, _colors;
    private Color[] _brushColors;
    private string[] _brushNames;
    private Button[] _brushButtons;
    private Outline[] _brushOutlines;
    private RectTransform[] _brushRects;
    private Texture2D _texture;
    private RectTransform _paper;
    private TMP_Text _progress, _message;
    private Image _fill;
    private int _count, _total, _palette;
    private bool _finishing;
    private Vector2? _last;
    private float _wrongHintCooldown;

    /// <summary>目前覆蓋率；重複塗同一格不累加。</summary>
    public float Coverage => _total > 0 ? (float)_count / _total : 0f;

    protected override void StartGame()
    {
        // 溫馨木質畫桌背景
        CUIBuilder.Image(Panel, "Backdrop", new Vector2(1920, 1080), Vector2.zero, new Color(0.14f, 0.11f, 0.09f, 0.98f));

        // 頂部標題與質感進度條
        _progress = CUIBuilder.Text(Panel, "Progress", new Vector2(1160, 68), new Vector2(0, 456), "全家福畫作上色　0%", 36, Font);
        _progress.color = new Color(1f, 0.94f, 0.80f);
        var track = CUIBuilder.Image(Panel, "ProgressTrack", new Vector2(1060, 16), new Vector2(0, 408), new Color(0.24f, 0.20f, 0.17f));
        _fill = CUIBuilder.Image(track.transform, "Fill", new Vector2(1060, 16), Vector2.zero, new Color(0.42f, 0.82f, 0.50f));
        _fill.sprite = CUIBuilder.SolidSprite;
        _fill.type = Image.Type.Filled;
        _fill.fillMethod = Image.FillMethod.Horizontal;
        _fill.fillAmount = 0f;

        // 畫紙相框外框＋陰影
        Image frameShadow = CUIBuilder.Image(Panel, "FrameShadow", new Vector2(1144, 684), new Vector2(6, 44), new Color(0f, 0f, 0f, 0.35f));
        Image frame = CUIBuilder.Image(Panel, "FrameBorder", new Vector2(1134, 674), new Vector2(0, 50), new Color(0.95f, 0.91f, 0.82f));
        Outline frameOut = frame.gameObject.AddComponent<Outline>();
        frameOut.effectColor = new Color(0.65f, 0.50f, 0.32f, 1f);
        frameOut.effectDistance = new Vector2(4f, -4f);

        _paper = CUIBuilder.Rect(Panel, "Paper", new Vector2(1080, 624), new Vector2(0, 50));
        RawImage image = _paper.gameObject.AddComponent<RawImage>();
        _texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        _texture.filterMode = FilterMode.Bilinear;
        image.texture = _texture;

        // 建立 4 支主題畫筆（若有設定調色盤仍相容，但固定對應 4 支清楚命名的畫筆）
        _brushColors = DefaultBrushColors;
        _brushNames = DefaultBrushNames;

        _painted = new bool[Width * Height];
        _eligible = new bool[_painted.Length];
        _requiredBrush = new int[_painted.Length];
        _pixels = new Color[_painted.Length];
        _colors = new Color[_painted.Length];

        Color[] line = Sample(Settings.LineArt);
        Color[] color = Sample(Settings.ColorArt);
        Color[] mask = Sample(Settings.PaintMask);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                Color target = color != null ? color[i] : StorybookPortrait(x, y, out bool isOutline);
                bool outlinePx = (color == null) && IsPortraitOutline(x, y);

                _colors[i] = target;
                bool inMask = mask == null || (mask[i].grayscale > 0.5f && mask[i].a > 0.5f);
                // 外框線直接畫成深棕色線稿，不用讓玩家塗線稿
                _eligible[i] = inMask && !outlinePx;
                if (_eligible[i]) _total++;

                _requiredBrush[i] = FindNearestBrush(target);

                if (outlinePx)
                {
                    _pixels[i] = new Color(0.26f, 0.20f, 0.16f);
                }
                else if (line != null)
                {
                    _pixels[i] = line[i];
                }
                else
                {
                    // 未上色前顯示淡淡的目標色提示底色（淺米灰＋微弱色調提示），讓玩家一眼知道該選哪支畫筆！
                    _pixels[i] = Color.Lerp(new Color(0.96f, 0.94f, 0.89f), target, 0.18f);
                }
            }
        }
        Apply();

        // 底部畫筆托盤
        Image tray = CUIBuilder.Image(Panel, "BrushTray", new Vector2(960, 108), new Vector2(0, -365), new Color(0.20f, 0.16f, 0.13f, 0.95f));
        Outline trayOut = tray.gameObject.AddComponent<Outline>();
        trayOut.effectColor = new Color(0.50f, 0.39f, 0.28f, 0.8f);
        trayOut.effectDistance = new Vector2(2f, -2f);

        _brushButtons = new Button[_brushColors.Length];
        _brushOutlines = new Outline[_brushColors.Length];
        _brushRects = new RectTransform[_brushColors.Length];

        for (int i = 0; i < _brushColors.Length; i++)
        {
            int k = i;
            float bx = -324f + i * 216f;
            Button b = CUIBuilder.Button(Panel, "Crayon" + i, new Vector2(186, 72), new Vector2(bx, -365), _brushNames[i], Font);
            b.image.color = _brushColors[i];
            TMP_Text lbl = b.GetComponentInChildren<TMP_Text>();
            if (lbl != null)
            {
                lbl.fontSize = 24;
                lbl.color = (i == 3) ? new Color(0.22f, 0.15f, 0.10f) : Color.white;
            }
            Outline bo = b.gameObject.AddComponent<Outline>();
            bo.effectColor = Color.clear;
            bo.effectDistance = new Vector2(4f, -4f);

            _brushButtons[i] = b;
            _brushOutlines[i] = bo;
            _brushRects[i] = b.GetComponent<RectTransform>();
            b.onClick.AddListener(() => SelectBrush(k));
        }

        SelectBrush(0);
        _message = CUIBuilder.Text(Panel, "Message", new Vector2(1260, 66), new Vector2(0, -468),
            "先在下方挑選對應顏色的畫筆，再按住滑鼠左鍵為全家福上色！（選錯顏色畫不上去喔）", 27, Font);
        _message.color = new Color(0.95f, 0.92f, 0.84f);
    }

    private void SelectBrush(int index)
    {
        _palette = Mathf.Clamp(index, 0, _brushColors.Length - 1);
        for (int i = 0; i < _brushButtons.Length; i++)
        {
            bool selected = (i == _palette);
            _brushOutlines[i].effectColor = selected ? new Color(1f, 0.92f, 0.35f, 1f) : new Color(0f, 0f, 0f, 0.35f);
            Vector2 pos = _brushRects[i].anchoredPosition;
            _brushRects[i].anchoredPosition = new Vector2(pos.x, selected ? -352f : -368f);
            _brushRects[i].localScale = Vector3.one * (selected ? 1.07f : 0.96f);
        }
    }

    private int FindNearestBrush(Color target)
    {
        int best = 0;
        float bestDist = float.MaxValue;
        for (int i = 0; i < _brushColors.Length; i++)
        {
            float dr = target.r - _brushColors[i].r;
            float dg = target.g - _brushColors[i].g;
            float db = target.b - _brushColors[i].b;
            float d = dr * dr + dg * dg + db * db;
            if (d < bestDist)
            {
                bestDist = d;
                best = i;
            }
        }
        return best;
    }

    private static Color[] Sample(Texture2D source)
    {
        if (!source) return null;
        RenderTexture rt = RenderTexture.GetTemporary(Width, Height);
        RenderTexture old = RenderTexture.active;
        Texture2D copy = null;
        try
        {
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            copy = new Texture2D(Width, Height);
            copy.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            copy.Apply();
            return copy.GetPixels();
        }
        finally
        {
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(rt);
            if (copy) Destroy(copy);
        }
    }

    private static bool IsPortraitOutline(int x, int y)
    {
        // 草地邊界線
        if (y == 26 || y == 27) return true;
        // 太陽外圈
        int sunD2 = (x - 162) * (x - 162) + (y - 96) * (y - 96);
        if (sunD2 >= 180 && sunD2 <= 245) return true;
        // 爸爸頭外框
        int dadHead = (x - 68) * (x - 68) + (y - 84) * (y - 84);
        if (dadHead >= 165 && dadHead <= 225) return true;
        // 小宇頭外框
        int boyHead = (x - 118) * (x - 118) + (y - 66) * (y - 66);
        if (boyHead >= 115 && boyHead <= 165) return true;
        return false;
    }

    private static Color StorybookPortrait(int x, int y, out bool isOutline)
    {
        isOutline = false;
        // 綠草地
        if (y < 26) return new Color(0.38f, 0.68f, 0.34f);
        // 暖橘太陽
        if ((x - 162) * (x - 162) + (y - 96) * (y - 96) < 190) return new Color(0.98f, 0.62f, 0.24f);
        // 爸爸（左側：暖膚臉＋藍上衣）
        if ((x - 68) * (x - 68) + (y - 84) * (y - 84) < 175) return new Color(0.95f, 0.77f, 0.58f);
        if (x > 52 && x < 84 && y >= 26 && y < 71) return new Color(0.30f, 0.56f, 0.80f);
        // 小宇（右側：暖膚臉＋橘上衣）
        if ((x - 118) * (x - 118) + (y - 66) * (y - 66) < 125) return new Color(0.95f, 0.77f, 0.58f);
        if (x > 106 && x < 130 && y >= 26 && y < 55) return new Color(0.95f, 0.58f, 0.26f);
        // 父子牽手（暖膚色）
        if (x >= 82 && x <= 108 && Mathf.Abs(y - (56 - (x - 82) * 0.35f)) < 4.5f) return new Color(0.95f, 0.77f, 0.58f);
        // 藍天背景
        return new Color(0.38f, 0.62f, 0.84f);
    }

    private void Update()
    {
        if (_wrongHintCooldown > 0f) _wrongHintCooldown -= Time.unscaledDeltaTime;
        if (!CanOperate || _finishing || Mouse.current == null) { _last = null; return; }
        Vector2 screen = Mouse.current.position.ReadValue();
        if (!Mouse.current.leftButton.isPressed || !RectTransformUtility.RectangleContainsScreenPoint(_paper, screen)) { _last = null; return; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_paper, screen, null, out Vector2 p);
        Vector2 uv = new Vector2(p.x / _paper.rect.width + 0.5f, p.y / _paper.rect.height + 0.5f);
        if (_last.HasValue)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(_last.Value, uv) * Width));
            for (int i = 1; i <= steps; i++) Paint(Vector2.Lerp(_last.Value, uv, (float)i / steps));
        }
        else Paint(uv);
        _last = uv;
    }

    /// <summary>以畫紙座標 0～1 塗抹；只會幫符合目前所選畫筆顏色的區域上色，選錯畫筆不能畫。</summary>
    public void Paint(Vector2 uv)
    {
        if (!CanOperate || _finishing || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return;
        int cx = Mathf.RoundToInt(uv.x * (Width - 1));
        int cy = Mathf.RoundToInt(uv.y * (Height - 1));
        int r = Mathf.Max(8, Mathf.RoundToInt(Settings.BrushRadius * 1.35f));

        int matchedCount = 0;
        int wrongBrushSuggestion = -1;

        for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(Height - 1, cy + r); y++)
        {
            for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(Width - 1, cx + r); x++)
            {
                int i = y * Width + x;
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r || !_eligible[i]) continue;

                if (_requiredBrush[i] != _palette)
                {
                    if (!_painted[i] && wrongBrushSuggestion < 0) wrongBrushSuggestion = _requiredBrush[i];
                    continue;
                }

                matchedCount++;
                if (!_painted[i])
                {
                    _painted[i] = true;
                    _count++;
                }
                _pixels[i] = _colors[i];
            }
        }

        if (matchedCount > 0)
        {
            Apply();
            _fill.fillAmount = Coverage;
            _progress.text = "全家福畫作上色　" + Mathf.RoundToInt(Coverage * 100) + "%";
            if (Coverage >= Settings.FinishCoverage) StartCoroutine(FinishPainting());
        }
        else if (wrongBrushSuggestion >= 0 && _wrongHintCooldown <= 0f)
        {
            _wrongHintCooldown = 0.6f;
            _message.text = $"顏色不對喔！這塊區域請換成「{_brushNames[wrongBrushSuggestion]}」來上色！";
            _message.color = new Color(1f, 0.78f, 0.45f);
        }
    }

    private void Apply()
    {
        _texture.SetPixels(_pixels);
        _texture.Apply();
    }

    private IEnumerator FinishPainting()
    {
        _finishing = true;
        for (int i = 0; i < _pixels.Length; i++) if (_eligible[i]) _pixels[i] = _colors[i];
        _count = _total;
        Apply();
        _progress.text = "全家福畫作上色　100% 完成！";
        _fill.fillAmount = 1f;
        _message.text = Settings.ColoringMessage;
        _message.color = new Color(0.62f, 0.96f, 0.68f);
        float t = 0f;
        while (t < 1.6f) { if (CanOperate) t += Time.unscaledDeltaTime; yield return null; }
        Complete();
    }

    private void OnDestroy()
    {
        if (_texture) Destroy(_texture);
    }
}
