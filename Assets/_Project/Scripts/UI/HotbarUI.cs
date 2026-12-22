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
    private sealed class LegacyState{public InventoryUI View;public CanvasGroup Group;public float Alpha;public bool Blocks,Interact;}
    private readonly System.Collections.Generic.List<LegacyState> _legacyViews=new System.Collections.Generic.List<LegacyState>();
    private float _nextLegacyScan;
    private bool _visible;
    private float _slide;
    private float _tipRemaining;
    private TMP_Text _controlTip;
    private TMP_Text _selectedName;
    private ItemType? _lastSelected;
    private float _nameTimer;

    // 【A 修改 C 的檔案，2026-12-22】BOSS 戰滾到道具時的用法說明。只有一個文字物件：再滾就直接換字、重新計時，不會重疊
    private const float HelpSeconds = 4f;
    private const float SprayHelpSeconds = 6f;
    private TMP_Text _itemHelp;
    private float _helpRemaining;
    private bool _helpWaitsForTip; // 開戰時先等「滾輪切換、右鍵使用」顯示完

    /// <summary>場景快捷欄。</summary>
    public static HotbarUI Instance { get; private set; }

    private void Awake()
    {
        if (Instance && Instance != this) { enabled = false; return; }
        Instance = this;

        var canvas = CUIBuilder.Canvas(transform, "HotbarCanvas", 130);

        // 1. 下方道具列（僅滾輪切換＋右鍵使用，顯示明顯選中亮框）
        _bar = CUIBuilder.Rect(canvas, "Hotbar", new Vector2(680, 180), new Vector2(0, -650));
        UArtTheme.InventoryBar(_bar);_bar.pivot=new Vector2(.5f,.5f);_bar.anchoredPosition=new Vector2(0,-200);
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * UArtTheme.InventorySlotSpacing;
            var border = CUIBuilder.Image(_bar, "SelectBorder" + (i + 1), new Vector2(120, 120), new Vector2(x, 0), new Color(1f, 0.85f, 0.25f, 0f));
            _selectBorders[i] = border;

            var frame = CUIBuilder.Image(border.transform, "Slot" + (i + 1), new Vector2(190, 160), Vector2.zero, UArtTheme.Paper);
            _frames[i] = frame;
            _icons[i] = CUIBuilder.Image(frame.transform, "Icon", new Vector2(78, 78), new Vector2(0, 10), Color.white);
            _badges[i] = CUIBuilder.Text(frame.transform, "SelectedBadge", new Vector2(80, 30), new Vector2(-48, 64), "", 20, Font);
            _badges[i].color = new Color(1f, 0.9f, 0.35f, 1f);

            _counts[i] = CUIBuilder.Text(frame.transform, "Count", new Vector2(48, 34), new Vector2(64, 56), "", 25, Font);
            _cross[i] = CUIBuilder.Text(frame.transform, "Cross", new Vector2(80, 80), new Vector2(0, 14), "×", 56, Font);
            _cross[i].color = new Color(.95f, .35f, .35f, .9f);
            UArtTheme.InventorySlot(frame,_icons[i],_counts[i]);
            _badges[i].gameObject.SetActive(false);
        }

        _selectedName=CUIBuilder.Text(canvas,"SelectedName",new Vector2(650,56),Vector2.zero,"",28,Font);
        var nameRect=_selectedName.rectTransform;nameRect.anchorMin=nameRect.anchorMax=new Vector2(.5f,0);nameRect.pivot=new Vector2(.5f,0);nameRect.anchoredPosition=new Vector2(0,184);

        _cooldown = CUIBuilder.Image(_frames[2].transform, "Cooldown", new Vector2(76, 76), new Vector2(0,14), new Color(0, 0, 0, .35f));
        _cooldown.type = Image.Type.Filled;
        _cooldown.fillMethod = Image.FillMethod.Vertical;
        _cooldown.sprite=UArtTheme.Art("ring");
        _cooldown.fillOrigin = 0;
        _cooldown.fillAmount = 0;

        var tipText = CUIBuilder.Text(_bar, "ControlTip", new Vector2(680, 34), new Vector2(0, -82), "滑鼠滾輪切換道具・滑鼠右鍵使用", 22, Font);
        _controlTip=tipText;_controlTip.rectTransform.SetParent(canvas,false);_controlTip.rectTransform.sizeDelta=new Vector2(1000,80);_controlTip.rectTransform.anchoredPosition=new Vector2(0,-40);_controlTip.fontSize=32;
        tipText.color = new Color(0.92f, 0.95f, 1f, 0.92f);

        // 名稱以 UArt 開頭：UArtTheme 不會再改它的字級與顏色
        _itemHelp = CUIBuilder.Text(canvas, "UArtItemHelp", new Vector2(1200, 56), Vector2.zero, "", 32, Font);
        var helpRect = _itemHelp.rectTransform;
        helpRect.anchorMin = helpRect.anchorMax = helpRect.pivot = new Vector2(.5f, 0);
        helpRect.anchoredPosition = new Vector2(0, 376); // 道具欄、按 E 提示、短暫提示的上方，準星的下方
        UArtTheme.Plain(_itemHelp);
        _itemHelp.gameObject.SetActive(false);

        // 2. 上方 BOSS 血條正下方精簡單行指引（只顯示剩餘吸菸者，不再佔據畫面正中央）
        var guideBg = CUIBuilder.Image(canvas, "BossGuideBanner", new Vector2(720, 40), Vector2.zero, new Color(0.05f, 0.09f, 0.14f, 0.55f));
        _bossGuide = guideBg.rectTransform;
        _bossGuide.anchorMin = _bossGuide.anchorMax = _bossGuide.pivot = new Vector2(0.5f, 1f);
        _bossGuide.anchoredPosition = new Vector2(0f, -112f);
        _bossGuideText = CUIBuilder.Text(guideBg.transform, "BossGuideText", new Vector2(700, 36), Vector2.zero, "", 22, Font);
        _bossGuideText.color = new Color(0.98f, 0.96f, 0.85f, 1f);
        _bossGuide.gameObject.SetActive(false);

        BindLegacyViews(true);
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
        _lastSelected=null;_helpRemaining=0;_helpWaitsForTip=true;
        if(_selectedName)_selectedName.gameObject.SetActive(true);
        _slide = 0;
        _bar.gameObject.SetActive(true);
        SuppressLegacyViews();
    }

    private void Hide()
    {
        _visible = false;
        if(_selectedName)_selectedName.gameObject.SetActive(false);
        if(_controlTip)_controlTip.gameObject.SetActive(false);
        if(_itemHelp)_itemHelp.gameObject.SetActive(false);
        if (_bar) _bar.gameObject.SetActive(false);
        if (_bossGuide) _bossGuide.gameObject.SetActive(false);
        if((_manager&&_manager.State==GameState.Ended)||(_phase&&_phase.CurrentPhase==GamePhase.Ending))SuppressLegacyViews();else RestoreLegacy();
    }

    private void Ended(ScoreResult result) { Hide(); }

    private void BindLegacyViews(bool force=false)
    {
        if(!force&&Time.unscaledTime<_nextLegacyScan)return;_nextLegacyScan=Time.unscaledTime+.5f;
        void Add(InventoryUI view)
        {
            if(!view||view.gameObject.scene!=gameObject.scene||_legacyViews.Exists(x=>x.View==view))return;
            var group=view.GetComponent<CanvasGroup>();if(!group)group=view.gameObject.AddComponent<CanvasGroup>();
            _legacyViews.Add(new LegacyState{View=view,Group=group,Alpha=group.alpha,Blocks=group.blocksRaycasts,Interact=group.interactable});
        }
        Add(LegacyView);foreach(var view in FindObjectsByType<InventoryUI>(FindObjectsInactive.Include,FindObjectsSortMode.None))Add(view);
    }
    private void SuppressLegacyViews()
    {
        BindLegacyViews();foreach(var entry in _legacyViews)if(entry.Group){entry.Group.alpha=0;entry.Group.blocksRaycasts=false;entry.Group.interactable=false;}
    }
    private void RestoreLegacy()
    {
        foreach(var entry in _legacyViews)if(entry.Group){entry.Group.alpha=entry.Alpha;entry.Group.blocksRaycasts=entry.Blocks;entry.Group.interactable=entry.Interact;}
    }
    private void LateUpdate(){if(_visible)SuppressLegacyViews();}

    /// <summary>由動態提示要求格子短暫閃光。</summary>
    public void FlashSlot(int oneBased)
    {
        if (oneBased >= 1 && oneBased <= 3) _flash[oneBased - 1] = 2f;
    }

    private void Update()
    {
        Bind();
        var activeBoss=BossController.Instance;
        if(!_visible&&_phase&&_phase.CurrentPhase==GamePhase.Phase3&&activeBoss&&(activeBoss.State==BossState.Ground||activeBoss.State==BossState.Sky||activeBoss.State==BossState.Final))Show();

        // BOSS 被打倒或進入結局過場時，立刻隱藏道具欄位、上方攻擊提示、操作提示與舊版背包列！
        bool bossDefeatedOrEnding = (_phase && _phase.CurrentPhase == GamePhase.Ending)
            || (BossController.Instance != null && BossController.Instance.State == BossState.Defeated);
        if (bossDefeatedOrEnding)
        {
            _visible = false;
            if (_bar && _bar.gameObject.activeSelf) _bar.gameObject.SetActive(false);
            if (_bossGuide && _bossGuide.gameObject.activeSelf) _bossGuide.gameObject.SetActive(false);
            if (_controlTip && _controlTip.gameObject.activeSelf) _controlTip.gameObject.SetActive(false);
            if(_selectedName)_selectedName.gameObject.SetActive(false);
            if(_itemHelp)_itemHelp.gameObject.SetActive(false);
            SuppressLegacyViews();
            return;
        }

        if(_controlTip){if(_visible&&Time.timeScale>0&&!(_manager&&_manager.IsInterrupted))_tipRemaining=Mathf.Max(0,_tipRemaining-Time.unscaledDeltaTime);_controlTip.gameObject.SetActive(_visible&&_tipRemaining>0);if(_tipRemaining>0)_controlTip.color=new Color(1,1,1,Mathf.Min(1,_tipRemaining));}
        if (!_visible) return;

        _slide = Mathf.Min(1, _slide + Time.unscaledDeltaTime * 2.5f);
        _bar.anchoredPosition = new Vector2(0, Mathf.Lerp(-200, 84, 1 - Mathf.Pow(1 - _slide, 3)));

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

            _icons[i].enabled=count>0;
            _cross[i].gameObject.SetActive(false);
            _counts[i].text = count>0 && i!=2 ? count.ToString() : "";
            _flash[i] = Mathf.Max(0, _flash[i] - Time.unscaledDeltaTime);

            bool glow = count > 0 && ((i == 0 && hp && hp.MaxHp > 0 && hp.CurrentHp / hp.MaxHp < LowHpRatio)
                || (i == 1 && effects && effects.NearbySmokeZoneCount > 0) || _flash[i] > 0);
            _frames[i].color = UArtTheme.InventoryTint(glow
                ? Color.Lerp(UArtTheme.Paper, UArtTheme.Olive, .5f + .5f * Mathf.Sin(Time.unscaledTime * 6))
                : isSelected
                    ? UArtTheme.Orange
                    : UArtTheme.Paper);

            // 明顯選中亮框與微微放大
            _selectBorders[i].color = Color.clear;
            _selectBorders[i].rectTransform.localScale = isSelected ? Vector3.one * 1.05f : Vector3.one;
            _badges[i].text = isSelected ? "▶ 選中" : "";
        }

        _cooldown.sprite=_icons[2].sprite;
        bool ownsSpray=inv&&inv.GetCount(ItemType.NicotineSpray)>0;
        _cooldown.enabled=ownsSpray&&effects&&effects.SprayCooldownRemaining>0;
        _cooldown.preserveAspect=true;
        _cooldown.fillAmount = ownsSpray && effects && effects.SprayCooldown > 0
            ? Mathf.Clamp01(effects.SprayCooldownRemaining / effects.SprayCooldown)
            : 0;

        if(selected!=_lastSelected){_lastSelected=selected;RestartItemHelp(selected);var item=System.Array.Find(Items??System.Array.Empty<HealthItemData>(),x=>x&&selected.HasValue&&x.Type==selected.Value);_selectedName.text=item?item.DisplayName:"";_nameTimer=item?2.5f:0;}
        _nameTimer=Mathf.Max(0,_nameTimer-Time.unscaledDeltaTime);_selectedName.color=new Color(1,1,1,Mathf.Clamp01(_nameTimer/.5f));
        UpdateItemHelp();
        // BOSS 血條下方（BossHealthBar）已經顯示剩餘吸菸者與下一步，這裡不再重複一行
        if (_bossGuide && _bossGuide.gameObject.activeSelf) _bossGuide.gameObject.SetActive(false);
    }

    /// <summary>選中的道具改變：立刻換成新道具的說明並重新計時（滾很快也只會看到最後一個）。</summary>
    private void RestartItemHelp(ItemType? selected)
    {
        if (!_itemHelp) return;

        _itemHelp.text = selected switch
        {
            ItemType.NicotinePatch => "按右鍵 回復血量30滴",
            ItemType.NicotineGum => "按右鍵 清除身邊的煙霧區",
            ItemType.NicotineSpray => "按右鍵 遠程攻擊大煙怪（以藍色十字準心對準）",
            _ => ""
        };
        _helpRemaining = _itemHelp.text.Length == 0 ? 0f
            : selected == ItemType.NicotineSpray ? SprayHelpSeconds : HelpSeconds;

        // 開戰後第一次是系統自動選的 → 等操作提示結束；之後是玩家滾的 → 收掉操作提示，馬上顯示
        if (_helpWaitsForTip) _helpWaitsForTip = false;
        else _tipRemaining = 0f;
    }

    /// <summary>顯示與淡出道具說明；操作提示、熄菸拼字、對話、暫停期間先隱藏並停住倒數。</summary>
    private void UpdateItemHelp()
    {
        if (!_itemHelp) return;

        bool blocked = _tipRemaining > 0f || SmokerNPC.ActiveQte != null || Time.timeScale <= 0f
            || (_manager && _manager.IsInterrupted);
        bool show = !blocked && _helpRemaining > 0f;
        if (_itemHelp.gameObject.activeSelf != show) _itemHelp.gameObject.SetActive(show);
        if (!show) return;

        _itemHelp.color = new Color(1f, 1f, 1f, Mathf.Clamp01(_helpRemaining / .4f));
        _helpRemaining = Mathf.Max(0f, _helpRemaining - Time.unscaledDeltaTime);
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
