using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>自動顯示 A 的可用道具（第三階段滑入三格快捷欄＋滾輪選中框＋BOSS 戰頂部即時指引）。</summary>
public sealed class HotbarUI : MonoBehaviour
{
    [Tooltip("沿用道具圖示與名稱。")] public HealthItemData[] Items;
    [Tooltip("沿用專案字型。")] public TMP_FontAsset Font;
    [Tooltip("第一、二階段的既有背包顯示，只隱藏其 CanvasGroup。")] public InventoryUI LegacyView;
    [Range(0, 1), Tooltip("貼片綠框的 HP 比例門檻。")] public float LowHpRatio = .6f;

    private RectTransform _bar;
    private RectTransform _bossGuide;
    private TMP_Text _bossGuideText;
    private readonly Image[] _selectBorders = new Image[3];
    private readonly Image[] _icons = new Image[3], _frames = new Image[3];
    private readonly TMP_Text[] _counts = new TMP_Text[3], _cross = new TMP_Text[3], _badges = new TMP_Text[3];
    private readonly float[] _flash = new float[3];
    private Image _cooldown;
    private PhaseManager _phase;
    private GameManager _manager;
    private CanvasGroup _legacy;
    private float _legacyAlpha;
    private bool _legacyBlocks, _legacyInteract, _visible;
    private float _slide;
    private float _tipRemaining;
    private TMP_Text _controlTip;

    /// <summary>場景快捷欄。</summary>
    public static HotbarUI Instance { get; private set; }

    private void Awake()
    {
        if (Instance && Instance != this) { enabled = false; return; }
        Instance = this;

        var canvas = CUIBuilder.Canvas(transform, "HotbarCanvas", 130);

        // 1. 下方道具列（僅滾輪切換＋右鍵使用，顯示明顯選中亮框）
        _bar = CUIBuilder.Rect(canvas, "Hotbar", new Vector2(680, 180), new Vector2(0, -650));
        string[] labels = { "回血 30", "清煙霧區", "遠程攻擊" };
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 224f;
            var border = CUIBuilder.Image(_bar, "SelectBorder" + (i + 1), new Vector2(204, 174), new Vector2(x, 12), new Color(1f, 0.85f, 0.25f, 0f));
            _selectBorders[i] = border;

            var frame = CUIBuilder.Image(border.transform, "Slot" + (i + 1), new Vector2(190, 160), Vector2.zero, UArtTheme.Paper);
            _frames[i] = frame;
            _icons[i] = CUIBuilder.Image(frame.transform, "Icon", new Vector2(78, 78), new Vector2(0, 10), Color.white);
            _badges[i] = CUIBuilder.Text(frame.transform, "SelectedBadge", new Vector2(80, 30), new Vector2(-48, 64), "", 20, Font);
            _badges[i].color = new Color(1f, 0.9f, 0.35f, 1f);
            CUIBuilder.Text(frame.transform, "Label", new Vector2(190, 38), new Vector2(0, -42), labels[i], 26, Font);
            _counts[i] = CUIBuilder.Text(frame.transform, "Count", new Vector2(48, 34), new Vector2(64, 56), "", 25, Font);
            _cross[i] = CUIBuilder.Text(frame.transform, "Cross", new Vector2(80, 80), new Vector2(0, 14), "×", 56, Font);
            _cross[i].color = new Color(.95f, .35f, .35f, .9f);
        }

        _cooldown = CUIBuilder.Image(_frames[2].transform, "Cooldown", new Vector2(190, 160), Vector2.zero, new Color(0, 0, 0, .58f));
        _cooldown.type = Image.Type.Filled;
        _cooldown.fillMethod = Image.FillMethod.Radial360;
        _cooldown.sprite=UArtTheme.Art("ring");
        _cooldown.fillOrigin = 0;
        _cooldown.fillAmount = 0;

        var tipText = CUIBuilder.Text(_bar, "ControlTip", new Vector2(680, 34), new Vector2(0, -82), "滑鼠滾輪切換道具・滑鼠右鍵使用", 22, Font);
        _controlTip=tipText;_controlTip.rectTransform.SetParent(canvas,false);_controlTip.rectTransform.sizeDelta=new Vector2(1000,80);_controlTip.rectTransform.anchoredPosition=new Vector2(0,-40);_controlTip.fontSize=32;
        tipText.color = new Color(0.92f, 0.95f, 1f, 0.92f);

        // 2. 上方 BOSS 血條正下方常駐即時戰況指引
        var guideBg = CUIBuilder.Image(canvas, "BossGuideBanner", new Vector2(960, 82), new Vector2(0, 355), new Color(0.05f, 0.09f, 0.14f, 0.84f));
        _bossGuide = guideBg.rectTransform;
        _bossGuideText = CUIBuilder.Text(guideBg.transform, "BossGuideText", new Vector2(920, 74), Vector2.zero, "", 23, Font);
        _bossGuideText.color = new Color(0.98f, 0.96f, 0.85f, 1f);
        _bossGuide.gameObject.SetActive(false);

        if (LegacyView)
        {
            _legacy = LegacyView.GetComponent<CanvasGroup>();
            if (!_legacy) _legacy = LegacyView.gameObject.AddComponent<CanvasGroup>();
            _legacyAlpha = _legacy.alpha;
            _legacyBlocks = _legacy.blocksRaycasts;
            _legacyInteract = _legacy.interactable;
        }
        _bar.gameObject.SetActive(false);
    }

    private void OnEnable() { Bind(); }

    private void Bind()
    {
        if (_phase != PhaseManager.Instance)
        {
            if (_phase) _phase.OnBossFightStarted -= Show;
            _phase = PhaseManager.Instance;
            if (_phase) _phase.OnBossFightStarted += Show;
        }
        if (_manager != GameManager.Instance)
        {
            if (_manager)
            {
                _manager.OnPhase3Retry -= Hide;
                _manager.OnGameEnded -= Ended;
            }
            _manager = GameManager.Instance;
            if (_manager)
            {
                _manager.OnPhase3Retry += Hide;
                _manager.OnGameEnded += Ended;
            }
        }
    }

    private void Show()
    {
        _visible = true;_tipRemaining=5f;
        _slide = 0;
        _bar.gameObject.SetActive(true);
        if (_bossGuide) _bossGuide.gameObject.SetActive(true);
        if (_legacy)
        {
            _legacy.alpha = 0;
            _legacy.blocksRaycasts = false;
            _legacy.interactable = false;
        }
    }

    private void Hide()
    {
        _visible = false;
        if (_bar) _bar.gameObject.SetActive(false);
        if (_bossGuide) _bossGuide.gameObject.SetActive(false);
        RestoreLegacy();
    }

    private void Ended(ScoreResult result) { Hide(); }

    private void RestoreLegacy()
    {
        if (_legacy)
        {
            _legacy.alpha = _legacyAlpha;
            _legacy.blocksRaycasts = _legacyBlocks;
            _legacy.interactable = _legacyInteract;
        }
    }

    /// <summary>由動態提示要求格子短暫閃光。</summary>
    public void FlashSlot(int oneBased)
    {
        if (oneBased >= 1 && oneBased <= 3) _flash[oneBased - 1] = 2f;
    }

    private void Update()
    {
        Bind();

        // BOSS 被打倒或進入結局過場時，立刻隱藏道具欄位、上方攻擊提示、操作提示與舊版背包列！
        bool bossDefeatedOrEnding = (_phase && _phase.CurrentPhase == GamePhase.Ending)
            || (BossController.Instance != null && BossController.Instance.State == BossState.Defeated);
        if (bossDefeatedOrEnding)
        {
            _visible = false;
            if (_bar && _bar.gameObject.activeSelf) _bar.gameObject.SetActive(false);
            if (_bossGuide && _bossGuide.gameObject.activeSelf) _bossGuide.gameObject.SetActive(false);
            if (_controlTip && _controlTip.gameObject.activeSelf) _controlTip.gameObject.SetActive(false);
            if (_legacy)
            {
                _legacy.alpha = 0f;
                _legacy.blocksRaycasts = false;
            }
            return;
        }

        if(_controlTip){if(_visible&&Time.timeScale>0&&!(_manager&&_manager.IsInterrupted))_tipRemaining=Mathf.Max(0,_tipRemaining-Time.unscaledDeltaTime);_controlTip.gameObject.SetActive(_visible&&_tipRemaining>0);if(_tipRemaining>0)_controlTip.color=new Color(1,1,1,Mathf.Min(1,_tipRemaining));}
        if (!_visible) return;

        _slide = Mathf.Min(1, _slide + Time.unscaledDeltaTime * 2.5f);
        _bar.anchoredPosition = new Vector2(0, Mathf.Lerp(-650, -430, 1 - Mathf.Pow(1 - _slide, 3)));

        Inventory inv = Inventory.Instance;
        PlayerEffects effects = inv ? inv.Effects : null;
        PlayerHealth hp = effects ? effects.GetComponent<PlayerHealth>() : null;
        ItemType? selected = inv ? inv.SelectedItem : null;
        ItemType[] types = { ItemType.NicotinePatch, ItemType.NicotineGum, ItemType.NicotineSpray };

        for (int i = 0; i < 3; i++)
        {
            var data = System.Array.Find(Items ?? System.Array.Empty<HealthItemData>(), x => x && x.Type == types[i]);
            int count = inv ? inv.GetCount(types[i]) : 0;
            bool isSelected = selected.HasValue && selected.Value == types[i] && count > 0;

            _icons[i].sprite = data ? data.Icon : null;
            _icons[i].color = count > 0 && effects && effects.IsItemUsable(types[i]) ? Color.white : new Color(.4f, .4f, .4f, .5f);
            if (!_icons[i].sprite && count > 0)
            {
                Color[] placeholder = { new Color(.45f, .8f, .6f), new Color(.7f, .8f, .95f), new Color(.9f, .8f, .45f) };
                _icons[i].color = effects && effects.IsItemUsable(types[i]) ? placeholder[i] : placeholder[i] * .5f;
            }

            _cross[i].gameObject.SetActive(count == 0);
            _counts[i].text = i == 2 && count > 0 ? "∞" : count.ToString();
            _flash[i] = Mathf.Max(0, _flash[i] - Time.unscaledDeltaTime);

            bool glow = count > 0 && ((i == 0 && hp && hp.MaxHp > 0 && hp.CurrentHp / hp.MaxHp < LowHpRatio)
                || (i == 1 && effects && effects.NearbySmokeZoneCount > 0) || _flash[i] > 0);
            _frames[i].color = glow
                ? Color.Lerp(UArtTheme.Paper, UArtTheme.Olive, .5f + .5f * Mathf.Sin(Time.unscaledTime * 6))
                : isSelected
                    ? UArtTheme.Orange
                    : UArtTheme.Paper;

            // 明顯選中亮框與微微放大
            _selectBorders[i].color = isSelected ? UArtTheme.Orange : Color.clear;
            _selectBorders[i].rectTransform.localScale = isSelected ? Vector3.one * 1.08f : Vector3.one;
            _badges[i].text = isSelected ? "▶ 選中" : "";
        }

        _cooldown.fillAmount = effects && effects.SprayCooldown > 0
            ? Mathf.Clamp01(effects.SprayCooldownRemaining / effects.SprayCooldown)
            : 0;

        UpdateBossGuide();
    }

    private void UpdateBossGuide()
    {
        if (!_bossGuide || !_bossGuideText) return;

        BossController boss = BossController.Instance;
        if (!boss || boss.State == BossState.Inactive || boss.State == BossState.Defeated)
        {
            _bossGuide.gameObject.SetActive(false);
            return;
        }

        _bossGuide.gameObject.SetActive(true);

        int smoking = SmokerNPC.SmokingCount;
        int totalSmokers = SmokerNPC.All != null ? SmokerNPC.All.Count : 0;

        string line1 = smoking > 0
            ? $"剩餘吸菸者：{smoking} / {Mathf.Max(smoking, totalSmokers)}（靠近按 E 掐熄菸頭，阻止大煙怪回血）"
            : "吸菸者已全部掐熄！大煙怪無法再回血，全力攻擊它！";

        string line2;
        switch (boss.State)
        {
            case BossState.Sky:
                line2 = "大煙怪在空中 → 滾輪切到【遠程攻擊】按右鍵射擊！";
                break;
            case BossState.Ground:
                line2 = "大煙怪降落地面了 → 靠近按【左鍵】近戰攻擊！";
                break;
            case BossState.Final:
                line2 = "最終決戰 → 靠近【左鍵】近戰，或滾輪切【遠程攻擊】按右鍵打倒它！";
                break;
            default:
                line2 = "準備迎戰大煙怪！注意閃避煙圈攻擊。";
                break;
        }

        _bossGuideText.richText=true;_bossGuideText.text = UImportantCopy.Mark(line1 + "\n" + line2);
    }

    private void OnDisable()
    {
        if (_phase) _phase.OnBossFightStarted -= Show;
        if (_manager)
        {
            _manager.OnPhase3Retry -= Hide;
            _manager.OnGameEnded -= Ended;
        }
        _phase = null;
        _manager = null;
        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
