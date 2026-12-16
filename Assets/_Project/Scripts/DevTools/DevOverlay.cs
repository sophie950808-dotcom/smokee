using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 開發者面板（只在測試用）：用 OnGUI 在畫面左上角顯示遊戲狀態與快捷鍵說明。
/// 只有 GameManager 勾選 devMode 時才會顯示。按 `（Esc 下面那顆）顯示／隱藏，預設隱藏、只在左上角留小框：
/// 提示怎麼打開，並代替還沒完成的 C10 HUD 顯示目前任務與短暫提示（測試用，正式畫面由 C 做）。
/// （A12）新手教學步驟與目前可用的操作。
/// 顯示：狀態、路線、階段、故事事件、空檔倒數、淨化（整數與百分比）、用時、計時是否暫停（與申請的 key）、
/// 目前任務提示、淨化里程碑、第三階段快照、HP（含無敵）、暴露值、互動目標與 QTE、三種道具狀態與噴霧冷卻、
/// BOSS 狀態／血量／場上菸圈數量／下一個菸圈倒數；
/// （A15／A25）是否拒絕中、拒絕已持續秒數、暴露值與上升來源（全城或煙霧）、補生成菸怪、菸怪數量與其中無法消除的數量；
/// （A17）寶箱狀態、背包三種道具數量、最近一次短暫提示（C 的 HUD 接上前，Toast 只能在這裡看到）；
/// 遊戲結束時另外顯示完整的 ScoreResult。（A18）遊戲進行中顯示「若現在勝利」的預估總分、等第與頭銜。
/// （A24）三段故事是否已加過故事完成分、這段空檔還剩幾隻菸怪（含假菸怪模擬）。
/// （I4）`_showCollapsedHint` 取消勾選時，隱藏狀態連小框都不顯示。
/// （A26）道具區：三種道具數量、能不能用、噴霧冷卻、口嚼錠範圍內煙霧區數量、HP 比例、數字鍵是否接上背包。
/// 找不到 PlayerHealth／ExposureSystem／PhaseManager／PlayerInteractor／PlayerEffects 時該欄顯示 N/A。
/// （A30）按鍵說明拆到左下角獨立的框，按 F12 顯示／隱藏（不受 ` 影響）。正式版要先 Ctrl+Shift+F12 解鎖才會顯示。
/// </summary>
public class DevOverlay : MonoBehaviour
{
    [Tooltip("文字大小")]
    [SerializeField] private int _fontSize = 16;

    [Tooltip("按 Play 時面板是否直接顯示（遊戲中按 ` 切換）")]
    [SerializeField] private bool _startVisible = false;

    [Tooltip("（I4）面板隱藏時，是否在右上角留一個小框（提示按 ` 打開，並顯示任務與提示）。展示用的 GameScene 取消勾選，畫面就完全乾淨")]
    [SerializeField] private bool _showCollapsedHint = true;

    [Tooltip("（A30）按 Play 時按鍵說明是否直接顯示（遊戲中按 F12 切換）")]
    [SerializeField] private bool _startHelpVisible = false;

    [Tooltip("（A30）按鍵說明的文字大小")]
    [SerializeField] private int _helpFontSize = 14;

    private bool _isVisible;
    private bool _isHelpVisible;
    private GUIStyle _helpStyle;

    private PlayerHealth _playerHealth;
    private ExposureSystem _exposureSystem;
    private PlayerInteractor _playerInteractor;
    private PlayerEffects _playerEffects;
    private BossAttack _bossAttack;
    private GUIStyle _style;
    private string _lastToast = "（無）";
    private string _activeToast = "";
    private float _activeToastUntil;
    private PlayerController _playerController;
    private DevHotkeys _devHotkeys;

    private void OnEnable()
    {
        TaskHint.OnToast += HandleToast;
    }

    private void OnDisable()
    {
        TaskHint.OnToast -= HandleToast;
    }

    private void HandleToast(string text, float seconds)
    {
        float elapsed = GameManager.Instance != null ? GameManager.Instance.ElapsedTime : 0f;
        _lastToast = text + "（用時 " + FormatTime(elapsed) + "）";
        _activeToast = text;
        _activeToastUntil = Time.unscaledTime + seconds;
    }

    private void Awake()
    {
        _isVisible = _startVisible;
        _isHelpVisible = _startHelpVisible;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }
        if (keyboard.backquoteKey.wasPressedThisFrame)
        {
            _isVisible = !_isVisible;
        }

        // A30：F12 開關按鍵說明（Ctrl+Shift+F12 是正式版解鎖，不切換）
        bool ctrlHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        if (keyboard.f12Key.wasPressedThisFrame && !ctrlHeld
            && GameManager.Instance != null && GameManager.Instance.DevMode)
        {
            _isHelpVisible = !_isHelpVisible;
        }
    }

    /// <summary>A30：左下角的按鍵說明框（F12 開關，和狀態面板分開，避免太長超出畫面）。</summary>
    private void DrawHelp()
    {
        if (!_isHelpVisible)
        {
            return;
        }
        if (_helpStyle == null)
        {
            _helpStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = _helpFontSize,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(10, 10, 8, 8),
            };
            _helpStyle.normal.textColor = Color.white;
        }

        GUIContent content = new GUIContent("[DEV 按鍵說明]（F12 隱藏）\n" + DevHotkeys.HelpText);
        Vector2 size = _helpStyle.CalcSize(content);
        float y = Mathf.Max(10f, Screen.height - size.y - 10f);
        GUI.Box(new Rect(10f, y, size.x, size.y), content, _helpStyle);
    }

    private void Start()
    {
        _playerHealth = FindFirstObjectByType<PlayerHealth>();
        _exposureSystem = FindFirstObjectByType<ExposureSystem>();
        _playerInteractor = FindFirstObjectByType<PlayerInteractor>();
        _playerEffects = FindFirstObjectByType<PlayerEffects>();
        _playerController = FindFirstObjectByType<PlayerController>();
    }

    private void OnGUI()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }

        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.box)
            {
                fontSize = _fontSize,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(10, 10, 8, 8),
            };
            _style.normal.textColor = Color.white;
        }

        DrawHelp();

        if (!_isVisible)
        {
            if (!_showCollapsedHint)
            {
                return; // I4：完全隱藏，按 ` 才出現
            }
            string collapsed = "[DEV] 按 ` 顯示面板　F12 按鍵說明";
            if (!string.IsNullOrEmpty(TaskHint.CurrentTask))
            {
                collapsed += "\n任務：" + TaskHint.CurrentTask;
            }
            if (Time.unscaledTime < _activeToastUntil)
            {
                collapsed += "\n提示：" + _activeToast;
            }
            GUIContent hint = new GUIContent(collapsed);
            Vector2 hintSize = _style.CalcSize(hint);
            GUI.Box(new Rect(Screen.width - hintSize.x - 10f, 10f, hintSize.x, hintSize.y), hint, _style); // I3：放右上角，左上角讓給小地圖
            return;
        }

        string hpText = _playerHealth != null
            ? _playerHealth.CurrentHp.ToString("F0") + " / " + _playerHealth.MaxHp.ToString("F0")
              + (_playerHealth.DevInvincible ? "【無敵】" : "")
            : "N/A";
        string exposureText = _exposureSystem != null
            ? Mathf.RoundToInt(_exposureSystem.Exposure).ToString()
              + "（警示：" + (_exposureSystem.IsWarning ? "是" : "否")
              + "，滿值：" + (_exposureSystem.IsMaxed ? "是" : "否")
              + "，煙霧中累計 " + Mathf.RoundToInt(_exposureSystem.SmokeSeconds) + " 秒）"
            : "N/A";

        string routeText = RouteManager.Instance != null
            ? RouteManager.Instance.ChosenRoute.ToString()
            : "N/A（沒有 RouteManager）";

        string timerPauseText = gameManager.State == GameState.Paused
            ? "Esc 暫停中"
            : (gameManager.IsInterrupted ? "停止（中斷中）" : "計時中");
        string interruptText = GetInterruptText(gameManager);

        string currentTask = TaskHint.CurrentTask;

        string text =
            "[DEV]（按 ` 隱藏） 狀態：" + gameManager.State + "　路線：" + routeText + "\n" +
            GetPhaseText() +
            GetStoryRewardText() +
            GetGapMonsterText() +
            GetTutorialText() +
            "淨化：" + gameManager.PurificationUnits + " / " + GameManager.PurificationMax
                + "（" + gameManager.PurificationProgress.ToString("F1") + "%）"
                + (gameManager.IsPurificationLocked ? "【第三階段鎖定】" : "") + "\n" +
            "用時：" + FormatTime(gameManager.ElapsedTime) + "　" + timerPauseText + "\n" +
            GetScorePreviewText(gameManager) +
            interruptText +
            "任務提示：" + (string.IsNullOrEmpty(currentTask) ? "（無）" : currentTask) + "\n" +
            GetPhase3CheckpointText() +
            "HP：" + hpText + "\n" +
            "暴露值：" + exposureText + "\n" +
            "最近短暫提示：" + _lastToast + "\n" +
            GetChestText(gameManager) +
            GetRefusalText() +
            GetInteractText() +
            GetItemText() +
            GetHitFeedbackText() +
            GetBossText() +
            GetHintText() +
            GetResultText(gameManager) +
            "──────────\n" +
            "按鍵說明：F12（左下角）" + (GameManager.IsDevUnlocked ? "　正式版已解鎖" : "");

        GUIContent content = new GUIContent(text);
        Vector2 size = _style.CalcSize(content);
        GUI.Box(new Rect(Mathf.Max(10f, Screen.width - size.x - 10f), 10f, size.x, size.y), content, _style); // I3：放右上角
    }

    /// <summary>A23：是否中斷中、每個中斷 key 已持續幾秒（Esc 暫停的時間不算）。</summary>
    private static string GetInterruptText(GameManager gameManager)
    {
        if (!gameManager.IsInterrupted)
        {
            return "中斷：否\n";
        }

        List<string> parts = new List<string>();
        foreach (string key in gameManager.InterruptKeys)
        {
            parts.Add(key + " " + gameManager.GetInterruptDuration(key).ToString("F1") + " 秒");
        }
        return "中斷中：" + string.Join("、", parts) + "\n";
    }

    private static string GetPhaseText()
    {
        PhaseManager phaseManager = PhaseManager.Instance;
        if (phaseManager == null)
        {
            return "階段：N/A（沒有 PhaseManager）\n";
        }

        string eventText;
        if (phaseManager.CurrentEventIndex < 0)
        {
            eventText = "—";
        }
        else
        {
            string stage = phaseManager.IsInEventGap ? "已完成，空檔中"
                : phaseManager.IsHelpRefused ? "拒絕中"
                : phaseManager.IsEventInProgress ? "進行中"
                : "等待接受";
            eventText = "事件 " + (phaseManager.CurrentEventIndex + 1) + "（" + stage + "）";
        }

        string gapText = phaseManager.IsInEventGap
            ? phaseManager.EventGapRemaining.ToString("F1") + " 秒"
            : "—";

        string milestones =
            "20%" + (phaseManager.HasReachedMilestone(20) ? "已達" : "未達") + "　" +
            "60%" + (phaseManager.HasReachedMilestone(60) ? "已達" : "未達") + "　" +
            "100%" + (phaseManager.HasReachedMilestone(100) ? "已達" : "未達");

        return "階段：" + phaseManager.CurrentPhase + "　" + eventText + "　空檔倒數：" + gapText + "\n" +
               "藏寶圖：" + (phaseManager.HasTreasureMap ? "有" : "無") + "　里程碑：" + milestones + "\n";
    }

    /// <summary>A24：三段故事是否已經加過「故事完成 +100」。</summary>
    private static string GetStoryRewardText()
    {
        PhaseManager phaseManager = PhaseManager.Instance;
        if (phaseManager == null)
        {
            return "";
        }

        string[] names = { "一", "二", "三" };
        List<string> parts = new List<string>();
        for (int i = 0; i < PhaseManager.StoryEventCount && i < names.Length; i++)
        {
            parts.Add("故事" + names[i] + (phaseManager.IsStoryRewarded(i) ? "已加分" : "未加分"));
        }
        return "故事完成加分（每段 +" + phaseManager.StoryCompletedUnits + "）：" + string.Join("　", parts) + "\n";
    }

    /// <summary>A24：這段空檔還剩幾隻菸怪（資料來自 DevHotkeys 的追蹤）。</summary>
    private string GetGapMonsterText()
    {
        if (_devHotkeys == null)
        {
            _devHotkeys = FindFirstObjectByType<DevHotkeys>();
        }
        return _devHotkeys != null
            ? _devHotkeys.GetGapMonsterText() + "\n"
            : "空檔菸怪：N/A（場景沒有 DevHotkeys）\n";
    }

    /// <summary>A12：新手教學步驟，以及現在可用的操作。</summary>
    private string GetTutorialText()
    {
        TutorialManager tutorial = TutorialManager.Instance;
        if (tutorial == null)
        {
            return "教學：N/A（沒有 TutorialManager）\n";
        }

        string text = "教學步驟：" + tutorial.CurrentStep;
        if (tutorial.IsActive && _playerController != null)
        {
            PlayerAction[] actions =
            {
                PlayerAction.ViewToggle, PlayerAction.Move, PlayerAction.Jump, PlayerAction.Run,
                PlayerAction.Attack, PlayerAction.Interact, PlayerAction.UseItem,
            };
            List<string> allowed = new List<string>();
            foreach (PlayerAction action in actions)
            {
                if (_playerController.IsActionAllowed(action))
                {
                    allowed.Add(action.ToString());
                }
            }
            text += "　可用操作：" + (allowed.Count > 0 ? string.Join("、", allowed) : "（無）");
        }
        return text + "\n";
    }

    /// <summary>A17：寶箱狀態與背包內容。</summary>
    private static string GetChestText(GameManager gameManager)
    {
        TreasureChest chest = TreasureChest.Instance;
        string chestText;
        if (chest == null)
        {
            chestText = "N/A（沒有 TreasureChest）";
        }
        else if (chest.IsOpened)
        {
            chestText = "已打開";
        }
        else if (chest.IsRevealed)
        {
            chestText = gameManager.PurificationUnits >= GameManager.Phase3PurificationUnits
                ? "已出現（可打開）"
                : "已出現（淨化不足）";
        }
        else
        {
            chestText = "隱藏（還沒拿到藏寶圖）";
        }

        Inventory inventory = Inventory.Instance;
        string inventoryText = inventory != null
            ? "貼片 " + inventory.GetCount(ItemType.NicotinePatch)
              + "　口嚼錠 " + inventory.GetCount(ItemType.NicotineGum)
              + "　噴霧 " + inventory.GetCount(ItemType.NicotineSpray)
            : "N/A（沒有背包）";

        return "寶箱：" + chestText + "　背包：" + inventoryText + "\n";
    }

    /// <summary>
    /// A15 拒絕效果：是否進行中、暴露值統一上升速度、等台詞中、補生成菸怪數量與下一隻倒數、
    /// 菸怪數量與無法消除數量（「菸怪」= 受拒絕影響（AffectedByRefusal）的煙霧來源，假菸怪也算）。
    /// </summary>
    private string GetRefusalText()
    {
        int monsterCount = 0;
        int indestructibleCount = 0;
        var sources = SmokeSource.All;
        for (int i = 0; i < sources.Count; i++)
        {
            SmokeSource source = sources[i];
            if (source == null || !source.AffectedByRefusal)
            {
                continue;
            }
            monsterCount++;
            if (source.IsIndestructible)
            {
                indestructibleCount++;
            }
        }

        PhaseManager phaseManager = PhaseManager.Instance;
        bool refused = phaseManager != null && phaseManager.IsHelpRefused;

        string riseText = _exposureSystem != null ? GetExposureSourceText() : "N/A";
        string elapsedText = refused ? "　已持續 " + phaseManager.RefusalElapsedSeconds.ToString("F1") + " 秒" : "";

        RefusalMonsterSpawner spawner = RefusalMonsterSpawner.Instance;
        string spawnerText;
        if (spawner == null)
        {
            spawnerText = "N/A（沒有 RefusalMonsterSpawner）";
        }
        else
        {
            spawnerText = spawner.ActiveCount + " / " + spawner.MaxMonsters + " 隻";
            if (refused)
            {
                float next = spawner.NextSpawnRemaining;
                spawnerText += "，下一隻 " + (spawner.ActiveCount >= spawner.MaxMonsters ? "已滿" : next.ToString("F1") + " 秒");
            }
        }

        string exposureValue = _exposureSystem != null ? _exposureSystem.Exposure.ToString("F1") : "N/A";

        return "拒絕中：" + (refused ? "是" : "否") + elapsedText
               + (phaseManager != null && phaseManager.IsWaitingRefusalLine ? "（等 NPC 台詞講完）" : "")
               + "　暴露值 " + exposureValue + "：" + riseText
               + "　補生成：" + spawnerText + "\n"
               + "　菸怪 " + monsterCount + " 隻（無法消除 " + indestructibleCount + " 隻）"
               + "　煙霧來源共 " + sources.Count + " 個\n";
    }

    /// <summary>
    /// A25：暴露值目前的變化來源與每秒變化量。
    /// 拒絕中：全城（+2）／煙霧（煙霧比全城快，取較大）；沒拒絕：煙霧上升／下降；中斷、暫停或不在遊戲中：停止。
    /// </summary>
    private string GetExposureSourceText()
    {
        float rate = _exposureSystem.CurrentRate;
        string rateText = (rate >= 0f ? "每秒 +" : "每秒 ") + rate.ToString("0.##");

        // 停止計算時（中斷、暫停、不在遊戲中）CurrentRate 會是 0
        if (Mathf.Approximately(rate, 0f))
        {
            return "停止（中斷、暫停或不在遊戲中）";
        }

        if (_exposureSystem.IsRefusalRising)
        {
            bool smokeWins = _exposureSystem.IsInSmoke && rate > _exposureSystem.RefusalRiseRate + 0.001f;
            return (smokeWins ? "來源 = 煙霧（比全城快，取較大）" : "來源 = 全城") + "，" + rateText;
        }

        return (_exposureSystem.IsInSmoke ? "來源 = 煙霧" : "來源 = 無（下降中）") + "，" + rateText;
    }

    /// <summary>互動目標與 QTE 狀態。</summary>
    private string GetInteractText()
    {
        if (_playerInteractor == null)
        {
            return "互動目標：N/A（沒有 PlayerInteractor）\n";
        }

        IInteractable target = _playerInteractor.CurrentTarget;
        string targetText = target is Component component && component != null
            ? component.name + "「" + target.InteractPrompt + "」"
            : "（無）";

        string qteText = "否";
        if (_playerInteractor.IsInQte)
        {
            qteText = "是";
            if (_playerInteractor.CurrentQteTarget is FakeSmokerNPC fake && fake != null)
            {
                qteText += "（" + fake.Presses + "/" + fake.RequiredPresses + " 下，剩 " + fake.TimeRemaining.ToString("F1") + " 秒）";
            }
            else if (_playerInteractor.CurrentQteTarget is SmokerNPC smoker && smoker != null)
            {
                qteText += "（" + smoker.DisplayName + " " + smoker.QtePresses + "/" + smoker.QteRequired
                           + " 下，剩 " + smoker.QteTimeRemaining.ToString("F1") + " / " + smoker.QteDuration.ToString("F1") + " 秒）";
            }
        }

        return "互動目標：" + targetText + "　QTE 中：" + qteText + "\n";
    }

    /// <summary>
    /// 三種道具的狀態（A26）：數量、能不能用（IsItemUsable，不看數量）、噴霧冷卻、口嚼錠範圍內的煙霧區數量、
    /// HP 比例（快捷欄 [1] 綠光門檻 60%）、數字鍵有沒有接上 C 的背包、最近一次按數字鍵與使用結果。
    /// </summary>
    private string GetItemText()
    {
        if (_playerEffects == null)
        {
            return "道具：N/A（沒有 PlayerEffects）\n";
        }

        Inventory inventory = Inventory.Instance;
        float remaining = _playerEffects.SprayCooldownRemaining;
        string sprayCooldown = remaining > 0f
            ? "冷卻 " + remaining.ToString("F1") + " / " + _playerEffects.SprayCooldown.ToString("F1") + " 秒"
            : "冷卻完成";

        string hpText = "N/A";
        if (_playerHealth != null && _playerHealth.MaxHp > 0f)
        {
            float ratio = _playerHealth.CurrentHp / _playerHealth.MaxHp;
            hpText = (ratio * 100f).ToString("F0") + "%" + (ratio < 0.6f ? "【< 60%，[1] 應發綠光】" : "");
        }

        int nearbyZones = _playerEffects.NearbySmokeZoneCount;

        return "道具（[1] 貼片／[2] 口嚼錠／[3] 噴霧）：\n" +
               "　[1] 貼片 ×" + GetItemCount(inventory, ItemType.NicotinePatch) + "　" + UsableText(ItemType.NicotinePatch)
               + "　HP " + hpText + "\n" +
               "　[2] 口嚼錠 ×" + GetItemCount(inventory, ItemType.NicotineGum) + "　" + UsableText(ItemType.NicotineGum)
               + "　" + _playerEffects.GumClearRadius.ToString("0.#") + " 公尺內煙霧區 " + nearbyZones + " 個"
               + (nearbyZones > 0 ? "【[2] 應微亮】" : "") + "（場上共 " + ClearableSmoke.All.Count + " 個）\n" +
               "　[3] 噴霧 ×" + GetItemCount(inventory, ItemType.NicotineSpray) + "　" + UsableText(ItemType.NicotineSpray)
               + "　" + sprayCooldown + "\n" +
               "　數字鍵接上背包：" + (_playerEffects.HasHotkeyListener ? "是" : "否（C 的 Inventory 還沒監聽 OnItemHotkeyPressed）") + "\n" +
               "　最近按數字鍵：" + _playerEffects.LastHotkeyText + "\n" +
               "　最近一次使用：" + _playerEffects.LastUseText + "\n";
    }

    private static string GetItemCount(Inventory inventory, ItemType type)
    {
        return inventory != null ? inventory.GetCount(type).ToString() : "N/A";
    }

    private string UsableText(ItemType type)
    {
        return _playerEffects.IsItemUsable(type) ? "可用" : "不能用";
    }

    /// <summary>BOSS 狀態與下次切換倒數、高度與體型等級、血量與回血速度、抽菸人數、菸圈與煙霧區數量。</summary>
    /// <summary>A28：震動強度設定、頓幀／震動狀態、最近一次命中。</summary>
    private string GetHitFeedbackText()
    {
        HitFeedback feedback = HitFeedback.Instance;
        CameraShake shake = CameraShake.Instance;
        string stopText = feedback != null ? (feedback.IsHitStopping ? "是" : "否") : "N/A（沒有 HitFeedback）";
        string shakeText = shake != null ? (shake.IsShaking ? "是" : "否") : "N/A（Main Camera 沒有 CameraShake）";
        string lastHit = feedback != null ? feedback.LastHitText : "N/A";
        return "打擊回饋：震動強度 " + GameSettings.CameraShakeIntensity.ToString("0.##")
               + "（H 切換）　頓幀中：" + stopText + "　震動中：" + shakeText
               + "　timeScale " + Time.timeScale.ToString("0.##") + "\n"
               + "　最近一次命中：" + lastHit + "\n";
    }

    private string GetBossText()
    {
        BossController boss = BossController.Instance;
        if (boss == null)
        {
            return "BOSS：N/A（沒有 BossController）\n";
        }

        if (_bossAttack == null)
        {
            _bossAttack = boss.GetComponent<BossAttack>();
        }

        BossHealth health = BossHealth.Instance;
        string hpText = health != null
            ? health.CurrentHp.ToString("F1") + " / " + health.MaxHp.ToString("F0")
            : "N/A";
        string regenText = health != null ? health.RegenPerSecond.ToString("0.#") + "/秒" : "N/A";

        BossState state = boss.State;
        bool fighting = state == BossState.Ground || state == BossState.Sky;
        string switchText = fighting
            ? "（" + boss.StateTimeRemaining.ToString("F1") + " 秒後" + (state == BossState.Ground ? "起飛" : "降落") + "）"
            : "";
        string heightText = "高度 " + boss.CurrentHeight.ToString("F1") + " 公尺"
                            + (boss.IsMovingVertically ? "（→ " + boss.TargetHeight.ToString("F0") + "）" : "")
                            + "　等級 " + boss.SizeLevel + "（體型 " + boss.SizeScale.ToString("0.##") + "）";

        string ringText = "N/A";
        if (_bossAttack != null)
        {
            ringText = "場上 " + _bossAttack.ActiveRingCount + " 個，下一個 "
                       + (fighting ? _bossAttack.SmokeRingCooldownRemaining.ToString("F1") + " 秒" : "—")
                       + "　煙霧區 " + _bossAttack.ActiveZoneCount + " 個";
        }

        string meleeText = "";
        if (state == BossState.Final && _bossAttack != null)
        {
            meleeText = "　物理攻擊（" + _bossAttack.MeleeRange.ToString("0.#") + " 公尺）："
                        + (boss.IsMovingVertically ? "降落中"
                           : _bossAttack.IsMeleeWindingUp ? "預備中，" + _bossAttack.MeleeCooldownRemaining.ToString("F1") + " 秒後揮下"
                           : _bossAttack.MeleeCooldownRemaining > 0f ? "冷卻 " + _bossAttack.MeleeCooldownRemaining.ToString("F1") + " 秒"
                           : "可以攻擊（等玩家靠近）");
        }

        return "BOSS：" + state + switchText + "　" + heightText + meleeText + "\n" +
               "　血量 " + hpText + "　回血 " + regenText + "　抽菸人數 " + SmokerNPC.SmokingCount
               + "　菸圈：" + ringText + "\n" +
               "　位置 " + boss.transform.position.ToString("F0") + "　" + boss.DevMovementText + "\n" + // A28
               GetSmokerText();
    }

    /// <summary>A29：每種動態提示的已顯示次數／最多次數、冷卻剩餘。</summary>
    private static string GetHintText()
    {
        BossHintDirector director = BossHintDirector.Instance;
        if (director == null)
        {
            return "動態提示：N/A（沒有 BossHintDirector）\n";
        }

        string text = "動態提示：" + (director.IsFightActive ? "運作中" : "停止") + "（Y 清除紀錄）\n　";
        int column = 0;
        foreach (BossHintId id in (BossHintId[])System.Enum.GetValues(typeof(BossHintId)))
        {
            int max = director.GetMaxCount(id);
            float cooldown = director.GetCooldownRemaining(id);
            text += id + " " + director.GetShownCount(id) + "/" + (max > 0 ? max.ToString() : "∞")
                    + (cooldown > 0f ? "（冷卻 " + cooldown.ToString("F1") + "）" : "")
                    + "　";
            column++;
            if (column % 4 == 0)
            {
                text += "\n　";
            }
        }
        return text.TrimEnd('　', ' ') + "\n";
    }

    /// <summary>A16-2：每位吸菸 NPC 的狀態（藏起來／待命／抽菸中／已熄）與 QTE 進度。</summary>
    private static string GetSmokerText()
    {
        if (SmokerNPC.All.Count == 0)
        {
            return "吸菸 NPC：N/A（場景裡沒有）\n";
        }

        string text = "吸菸 NPC：";
        for (int i = 0; i < SmokerNPC.All.Count; i++)
        {
            SmokerNPC npc = SmokerNPC.All[i];
            if (npc == null)
            {
                continue;
            }
            string status = !npc.IsVisible ? "藏起來"
                            : npc.IsSnuffed ? "已熄"
                            : npc.IsSmoking ? "抽菸中"
                            : "待命";
            text += (i > 0 ? "　" : "") + npc.DisplayName + " " + status;
        }

        SmokerNPC qte = SmokerNPC.ActiveQte;
        text += "\n　QTE：" + (qte != null
            ? qte.DisplayName + " " + qte.QtePresses + "/" + qte.QteRequired + " 下，剩 " + qte.QteTimeRemaining.ToString("F1") + " 秒"
            : "（沒有）");
        return text + "\n";
    }

    /// <summary>A19：第三階段快照（HP、三種道具數量）、重新挑戰次數、接續的累計用時。</summary>
    private static string GetPhase3CheckpointText()
    {
        string snapshotText = "（無）";
        Phase3Snapshot snapshot = Phase3Checkpoint.Snapshot;
        if (snapshot != null)
        {
            string items = "道具未記錄";
            if (snapshot.ItemsCaptured)
            {
                items = "貼片 " + GetSnapshotCount(snapshot, ItemType.NicotinePatch)
                        + "／口嚼錠 " + GetSnapshotCount(snapshot, ItemType.NicotineGum)
                        + "／噴霧 " + GetSnapshotCount(snapshot, ItemType.NicotineSpray);
            }
            snapshotText = "HP " + snapshot.Hp.ToString("F0") + "｜" + items + (snapshot.IsDefault ? "｜預設快照" : "");
        }

        return "第三階段快照：" + snapshotText + "\n" +
               "重新挑戰：" + Phase3Checkpoint.RetryCount + " 次｜接續的累計用時 " + FormatTime(Phase3Checkpoint.CarriedElapsedTime)
               + (Phase3Checkpoint.IsRetryPending ? "｜等待套用起點" : "") + "\n";
    }

    private static int GetSnapshotCount(Phase3Snapshot snapshot, ItemType type)
    {
        foreach (ItemStack stack in snapshot.Items)
        {
            if (stack.Type == type)
            {
                return stack.Count;
            }
        }
        return 0;
    }

    private static string FormatTime(float seconds)
    {
        float clamped = Mathf.Max(seconds, 0f);
        int minutes = Mathf.FloorToInt(clamped / 60f);
        float rest = clamped - minutes * 60f;
        return minutes.ToString("00") + ":" + rest.ToString("00.0");
    }

    /// <summary>A18：遊戲進行中（含 Esc 暫停）顯示「若現在勝利」的預估分數；其他狀態回傳空字串。</summary>
    private static string GetScorePreviewText(GameManager gameManager)
    {
        if (gameManager.State != GameState.Playing && gameManager.State != GameState.Paused)
        {
            return "";
        }

        ScoreResult p = gameManager.DevPreviewVictoryScore();
        return "預估（若現在勝利）：血量分 " + p.HpScore.ToString("F1") + "＋用時分 " + p.TimeScore.ToString("F0")
               + " → 總分 " + p.TotalScore.ToString("F0") + "　" + p.Grade + "／" + p.Title + "\n";
    }

    /// <summary>
    /// 遊戲結束（Ended）時回傳完整的結算結果文字（直接讀 GameManager.LastResult）；其他狀態回傳空字串。
    /// 正式結算畫面由 C 的 ResultUI 負責，這裡只是測試用。
    /// </summary>
    private static string GetResultText(GameManager gameManager)
    {
        if (gameManager.State != GameState.Ended)
        {
            return "";
        }

        ScoreResult r = gameManager.LastResult;
        return
            "══ 結算結果 ══\n" +
            "結果：" + (r.IsWin ? "勝利" : "失敗") + "　結束階段：" + r.EndPhase + "\n" +
            "結算 HP：" + r.RemainingHp.ToString("F1") + "\n" +
            "用時：" + r.ClearTimeSeconds.ToString("F1") + " 秒\n" +
            "煙霧中秒數：" + r.SmokeSeconds.ToString("F1") + "\n" +
            "血量分：" + r.HpScore.ToString("F1") + "　用時分：" + r.TimeScore.ToString("F1") + "\n" +
            "總分：" + (r.IsWin ? r.TotalScore.ToString("F0") : "—（記為 " + r.TotalScore.ToString("F0") + "）")
                + "　評級：" + r.Grade + "　頭銜：" + r.Title + "\n" +
            "可從第三階段重新挑戰：" + (r.CanRetryFromPhase3 ? "是" : "否") + "\n";
    }
}
