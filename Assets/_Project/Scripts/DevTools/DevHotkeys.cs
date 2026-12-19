using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 開發者快捷鍵（只在測試用）。只有 GameManager 勾選 devMode 時才有效；
/// （A30）正式版（不是 Development Build）還要先按 Ctrl+Shift+F12 解鎖。
/// （A30）跳關鍵 Shift+7／8／9／0／2 任何狀態都能按，一律重新載入場景；Shift+4／5／6 設定 HP。
/// 用來模擬還沒完成的系統（教學、B 的故事事件、寶箱、BOSS、結局），讓 TestScene_A 可以從頭到尾跑一次。
/// 不使用遊戲操作的按鍵（WASD、空白、Shift、E、V、Esc、Tab、滑鼠）。
/// 之後的任務會在這裡繼續加鍵，記得同步更新 HelpText。
/// </summary>
public class DevHotkeys : MonoBehaviour
{
    /// <summary>按鍵說明文字，DevOverlay 會顯示。</summary>
    public const string HelpText =
        "── 跳關（A30，任何時候都可以按；會重新載入場景，用時接續）──\n" +
        "Shift+7／8／9 故事一／二／三開始前（淨化 200／350／500，道具照正常進度）\n" +
        "Shift+0 寶箱前（淨化 600、有藏寶圖）　Shift+2 第三階段（有快照用快照）\n" +
        "── HP（A30）──\n" +
        "Shift+4／5／6 HP 設成 100／50／10　F9 扣 20 HP　F10 回 10 HP　- 無敵開／關\n" +
        "── 開場 ──\n" +
        "F5 接受香菸　F6 拒絕香菸　F7 開場演出結束\n" +
        "── 遊戲中 ──\n" +
        "F1 完成新手教學\n" +
        "F2 擊敗一隻第一階段菸怪（+40）※ 只適合沒有 B 菸怪的測試場景\n" +
        "F3／F4 接受／拒絕目前事件　F8 模擬故事完成（+100）\n" +
        "　※ F3／F4／F8 不經過 B 的故事流程，GameScene 裡請改用 Shift+7／8／9\n" +
        "J 擊敗一隻空檔菸怪（+25；沒有 B 的生成器時用假菸怪模擬）\n" +
        "F11 空檔剩餘設為 3 秒\n" +
        "Shift+1 淨化設為 60%\n" +
        "Shift+3 直接打倒 BOSS（沒有 BOSS 時模擬）　4 模擬結局播完\n" +
        "（A26：沒按 Shift 的 1／2／3 是遊戲的道具鍵）\n" +
        "── 道具（A13）──\n" +
        "5 給予三種道具（ItemRewards.Grant）\n" +
        "6／7／8 模擬按數字鍵 1／2／3（走背包，數量會扣；A26）\n" +
        "── BOSS（A14）──\n" +
        "9 開始 BOSS 戰（只在停在登場動畫時需要）　0 BOSS 扣 30 血\n" +
        "G 強制切換 BOSS 地面／天上（A16；A28 天上→地面會先飛回原點）\n" +
        "K 捏熄最近的一位吸菸 NPC　L 捏熄全部（→ 最終局面）\n" +
        "── 拒絕幫忙（A15）──\n" +
        "[ 開始拒絕效果　] 結束拒絕效果\n" +
        "\\ 在玩家前方生成一隻菸怪\n" +
        "── 寶箱（A17）──\n" +
        "O 直接打開寶箱　P 淨化設為 59.9%（599）\n" +
        "── 結算（A18）──\n" +
        "N 直接勝利結算（用目前用時與 HP）　M 直接失敗結算（HP 歸零，走正式失敗流程）\n" +
        "── 重新挑戰（A19）──\n" +
        "R 結算後從第三階段重新挑戰（= 結算畫面按鈕；只有第三階段失敗後有效）\n" +
        "── 中斷狀態（A23）──\n" +
        "I 測試中斷 A 開／關　U 測試中斷 B 開／關（任何狀態都可以按）\n" +
        "── 打擊回饋（A28）──\n" +
        "H 震動強度 1 → 0.5 → 0 循環（會存進玩家設定，任何狀態都可以按）\n" +
        "── 動態提示（A29）──\n" +
        "Y 清除提示紀錄（次數、冷卻歸零，模擬開新遊戲；任何狀態都可以按）\n" +
        "= 重新開始（重新載入場景，和暫停選單的「重新開始」相同）\n" +
        "── 面板（A30）──\n" +
        "` 狀態面板 顯示／隱藏　F12 按鍵說明 顯示／隱藏\n" +
        "正式版（沒勾 Development Build）：先按 Ctrl+Shift+F12 解鎖";

    [Header("HP 設定鍵（A30）")]
    [Tooltip("Shift+4 把 HP 設成多少")]
    [SerializeField] private float _hpPresetHigh = 100f;

    [Tooltip("Shift+5 把 HP 設成多少（50 = 低於 60%，快捷欄 [1] 貼片應發綠光）")]
    [SerializeField] private float _hpPresetMid = 50f;

    [Tooltip("Shift+6 把 HP 設成多少（展示低血量提示；最低 1，要歸零請按 M）")]
    [SerializeField] private float _hpPresetLow = 10f;

    [Header("其他")]
    [Tooltip("F9 每次扣多少 HP")]
    [SerializeField] private float _devDamage = 20f;

    [Tooltip("F10 每次回多少 HP")]
    [SerializeField] private float _devHeal = 10f;

    [Tooltip("F11 把空檔的剩餘時間設成幾秒")]
    [SerializeField] private float _gapSkipSeconds = 3f;

    [Tooltip("A24：場景裡沒有 B 的 SmokeMonsterSpawner 時，每段空檔用幾隻假菸怪模擬（按 J 擊敗）")]
    [SerializeField] private int _simulatedGapMonsterCount = 2;

    [Tooltip("0 每次讓 BOSS 扣多少血")]
    [SerializeField] private float _devBossDamage = 30f;

    [Tooltip("\\ 鍵生成的菸怪 Prefab（A15 選單會自動拖入 SmokeMonster_Small）")]
    [SerializeField] private GameObject _devMonsterPrefab;

    [Tooltip("\\ 鍵生成在玩家前方幾公尺")]
    [SerializeField] private float _devMonsterSpawnDistance = 3f;

    private const string DevInterruptKeyA = "DevTestA";
    private const string DevInterruptKeyB = "DevTestB";

    private float _hotkeysBlockedUntil = -1f; // QTE 中與剛結束時不讀快捷鍵
    private PlayerHealth _playerHealth;
    private PlayerEffects _playerEffects;
    private PlayerController _playerController;

    // A24：空檔菸怪追蹤（只給開發者工具顯示與 J 鍵用）
    private readonly HashSet<SmokeMonster> _seenGapMonsters = new HashSet<SmokeMonster>();
    private readonly List<SmokeMonster> _currentGapMonsters = new List<SmokeMonster>();
    private int _trackedGapIndex = -1;
    private bool _gapSimulated;
    private int _simulatedGapRemaining;
    private int _simulatedLeftover;

    /// <summary>
    /// A24：空檔菸怪的狀態文字（DevOverlay 顯示）。空檔中：這段空檔還剩幾隻；空檔外：街上還有幾隻沒打倒的空檔菸怪。
    /// </summary>
    public string GetGapMonsterText()
    {
        int streetAlive = CountAliveGapMonsters(SmokeMonster.All) + _simulatedLeftover;
        if (_trackedGapIndex < 0)
        {
            return "空檔菸怪：（不在空檔）街上還有 " + streetAlive + " 隻沒打倒";
        }

        if (_gapSimulated)
        {
            return "空檔菸怪：本段剩 " + _simulatedGapRemaining + " / " + _simulatedGapMonsterCount
                   + " 隻（假菸怪模擬，按 J）　之前留下 " + _simulatedLeftover + " 隻";
        }

        int currentAlive = CountAliveGapMonsters(_currentGapMonsters);
        return "空檔菸怪：本段剩 " + currentAlive + " / " + _currentGapMonsters.Count
               + " 隻　街上全部 " + streetAlive + " 隻沒打倒";
    }

    private static int CountAliveGapMonsters(IReadOnlyList<SmokeMonster> monsters)
    {
        int count = 0;
        for (int i = 0; i < monsters.Count; i++)
        {
            SmokeMonster monster = monsters[i];
            if (monster != null && !monster.IsDefeated && monster.Group == MonsterGroup.EventGap)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>
    /// A24：每幀記下「空檔開始後才出現的空檔菸怪」= 這段空檔的菸怪（之前空檔留下的不算）。
    /// 場景沒有 B 的 SmokeMonsterSpawner 時，改用假菸怪計數模擬。
    /// </summary>
    private void TrackGapMonsters()
    {
        PhaseManager phaseManager = PhaseManager.Instance;
        bool inGap = phaseManager != null && phaseManager.IsInEventGap;
        int gapIndex = inGap ? phaseManager.CurrentEventIndex : -1;

        if (gapIndex != _trackedGapIndex)
        {
            // 空檔結束：沒打倒的假菸怪「留在街上」，之後還是可以按 J 打掉
            if (_trackedGapIndex >= 0 && _gapSimulated)
            {
                _simulatedLeftover += _simulatedGapRemaining;
            }

            _trackedGapIndex = gapIndex;
            _currentGapMonsters.Clear();
            _seenGapMonsters.RemoveWhere(monster => monster == null);
            _gapSimulated = false;
            _simulatedGapRemaining = 0;

            if (inGap && SmokeMonsterSpawner.Instance == null)
            {
                _gapSimulated = true;
                _simulatedGapRemaining = Mathf.Max(0, _simulatedGapMonsterCount);
                Debug.Log("[DevHotkeys] 場景裡沒有 B 的 SmokeMonsterSpawner：空檔 " + gapIndex + " 用 "
                          + _simulatedGapRemaining + " 隻假菸怪模擬，按 J 擊敗一隻。", this);
            }
        }

        IReadOnlyList<SmokeMonster> all = SmokeMonster.All;
        for (int i = 0; i < all.Count; i++)
        {
            SmokeMonster monster = all[i];
            if (monster == null || monster.Group != MonsterGroup.EventGap)
            {
                continue;
            }
            if (_seenGapMonsters.Add(monster) && inGap)
            {
                _currentGapMonsters.Add(monster);
            }
        }
    }

    /// <summary>
    /// A24：J 擊敗一隻空檔菸怪。優先打這段空檔的真菸怪，再來是街上留下的；
    /// 沒有真菸怪時用假菸怪模擬（+25，這段的假菸怪全部打倒就提前結束空檔）。
    /// </summary>
    private void DefeatOneGapMonster(GameManager gameManager, PhaseManager phaseManager)
    {
        SmokeMonster target = FindAliveGapMonster(_currentGapMonsters) ?? FindAliveGapMonster(SmokeMonster.All);
        if (target != null)
        {
            Debug.Log("[DevHotkeys] 擊敗空檔菸怪 " + target.name + "（走 B 的正式流程；拒絕中會打不掉）。", this);
            target.TakeHit(target.HitsRequired);
            return;
        }

        if (_gapSimulated && _simulatedGapRemaining > 0)
        {
            _simulatedGapRemaining--;
            gameManager.AddMonsterPurification(MonsterGroup.EventGap);
            Debug.Log("[DevHotkeys] 模擬擊敗一隻空檔假菸怪，這段還剩 " + _simulatedGapRemaining + " 隻。", this);
            if (_simulatedGapRemaining == 0)
            {
                // 模擬 B 的生成器：這段空檔的菸怪全部打倒 → 提前結束空檔
                phaseManager.NotifyEventGapMonstersCleared();
            }
            return;
        }

        if (_simulatedLeftover > 0)
        {
            _simulatedLeftover--;
            gameManager.AddMonsterPurification(MonsterGroup.EventGap);
            Debug.Log("[DevHotkeys] 模擬回頭打掉一隻留在街上的空檔假菸怪，還剩 " + _simulatedLeftover + " 隻。", this);
            return;
        }

        Debug.Log("[DevHotkeys] 沒有可以擊敗的空檔菸怪。", this);
    }

    private static SmokeMonster FindAliveGapMonster(IReadOnlyList<SmokeMonster> monsters)
    {
        for (int i = 0; i < monsters.Count; i++)
        {
            SmokeMonster monster = monsters[i];
            if (monster != null && !monster.IsDefeated && monster.Group == MonsterGroup.EventGap)
            {
                return monster;
            }
        }
        return null;
    }

    /// <summary>A23：開關一個測試用的中斷 key（已在中斷清單裡就解除，否則申請）。</summary>
    private void ToggleDevInterrupt(GameManager gameManager, string key)
    {
        bool isOn = false;
        foreach (string existing in gameManager.InterruptKeys)
        {
            if (existing == key)
            {
                isOn = true;
                break;
            }
        }

        gameManager.SetInterrupted(key, !isOn);
        Debug.Log("[DevHotkeys] 測試中斷「" + key + "」" + (isOn ? "解除" : "開啟") + "，目前"
                  + (gameManager.IsInterrupted ? "中斷中" : "沒有中斷") + "。", this);
    }

    private void Update()
    {
        GameManager gameManager = GameManager.Instance;
        Keyboard keyboard = Keyboard.current;
        if (gameManager == null || keyboard == null)
        {
            return;
        }

        // A30：正式版（不是 Development Build）勾了 devMode 時，要先按 Ctrl+Shift+F12 解鎖
        if (!gameManager.DevMode)
        {
            bool ctrlHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            bool shiftHeldForUnlock = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            if (gameManager.IsDevModeChecked && ctrlHeld && shiftHeldForUnlock && keyboard.f12Key.wasPressedThisFrame)
            {
                gameManager.DevUnlock();
            }
            return;
        }

        // 2026-12-20：捏熄菸蒂的拼字 QTE 會用到 L、N、H、R 等字母，和開發者快捷鍵撞鍵
        // （拼 CLEAN 按到 L 會變成「捏熄全部」，QTE 直接結束）。QTE 中與結束後 0.5 秒內暫停所有開發者快捷鍵。
        if (SmokerNPC.ActiveQte != null)
        {
            _hotkeysBlockedUntil = Time.unscaledTime + 0.5f;
        }
        if (Time.unscaledTime < _hotkeysBlockedUntil)
        {
            return;
        }

        // A24：追蹤這段空檔的菸怪（DevOverlay 顯示、J 鍵用）
        TrackGapMonsters();

        // A15：= 重新開始（任何狀態都可以），測試重新載入場景後狀態有沒有殘留
        if (keyboard.equalsKey.wasPressedThisFrame)
        {
            Debug.Log("[DevHotkeys] 重新開始（GameManager.RestartToOpening）。", this);
            gameManager.RestartToOpening();
            return;
        }

        // A23：I／U 開關測試用中斷（任何狀態都可以，含 Esc 暫停中）
        if (keyboard.iKey.wasPressedThisFrame)
        {
            ToggleDevInterrupt(gameManager, DevInterruptKeyA);
        }
        if (keyboard.uKey.wasPressedThisFrame)
        {
            ToggleDevInterrupt(gameManager, DevInterruptKeyB);
        }

        // A28：H 切換震動強度 1 → 0.5 → 0 → 1（任何狀態都可以，寫進 PlayerPrefs）
        if (keyboard.hKey.wasPressedThisFrame)
        {
            CycleShakeIntensity();
        }

        // A29：Y 清除動態提示紀錄（任何狀態都可以），模擬開新遊戲，讓每種提示可以再出現
        if (keyboard.yKey.wasPressedThisFrame)
        {
            BossHintDirector director = BossHintDirector.Instance;
            if (director != null)
            {
                director.DevClearRecord();
            }
            else
            {
                Debug.LogWarning("[DevHotkeys] 場景裡沒有 BossHintDirector，Y 沒有作用。", this);
            }
        }

        // A30：跳關（任何狀態都可以，含 Esc 暫停、對話、小遊戲、結算畫面），一律重新載入場景
        if (HandleJumpKeys(keyboard))
        {
            return;
        }

        if (gameManager.State == GameState.Ended)
        {
            // A19：R = 結算畫面的「從第三階段重新挑戰」（C14 的按鈕還沒接上時測試用）
            if (keyboard.rKey.wasPressedThisFrame)
            {
                Debug.Log("[DevHotkeys] R：從第三階段重新挑戰（GameManager.RetryFromPhase3）。", this);
                gameManager.RetryFromPhase3();
            }
        }
        else if (gameManager.State == GameState.Opening)
        {
            HandleOpeningKeys(keyboard);
        }
        else if (gameManager.State == GameState.Playing)
        {
            HandlePlayingKeys(gameManager, keyboard);
        }
    }

    /// <summary>
    /// A18：M 讓 HP 歸零，走正式的失敗流程（PlayerHealth.OnDied → GameManager 結算），結算資料和真的失敗一樣。
    /// 新手教學中照規則不會結算（TutorialManager 補滿）；無敵、中斷中 HP 不會變，會在 Console 提示。
    /// </summary>
    private void DevKillPlayer(GameManager gameManager)
    {
        PlayerHealth playerHealth = GetPlayerHealth();
        if (playerHealth == null)
        {
            Debug.LogWarning("[DevHotkeys] M：找不到 PlayerHealth，改用 DevForceEnd(false) 直接失敗結算。", this);
            gameManager.DevForceEnd(false);
            return;
        }
        if (playerHealth.DevInvincible)
        {
            Debug.LogWarning("[DevHotkeys] M：玩家無敵中，HP 不會歸零。請先按 - 關掉無敵。", this);
            return;
        }
        if (gameManager.IsInterrupted)
        {
            Debug.LogWarning("[DevHotkeys] M：目前是中斷狀態（對話、過場、結局動畫…），HP 不會變。請等中斷結束再按。", this);
            return;
        }

        Debug.Log("[DevHotkeys] M：HP 歸零（走正式失敗流程）。", this);
        playerHealth.TakeDamage(playerHealth.CurrentHp + 1f, DamageSource.Dev);
    }

    /// <summary>
    /// A30：跳關鍵（任何遊戲狀態都可以按，含開場、Esc 暫停、對話、小遊戲、結算畫面），一律重新載入場景再套用狀態：
    /// Shift+7／8／9 故事一／二／三開始前、Shift+0 寶箱前、Shift+2 第三階段。有按下其中一個時回傳 true。
    /// </summary>
    private bool HandleJumpKeys(Keyboard keyboard)
    {
        bool shiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        if (!shiftHeld)
        {
            return false;
        }

        bool story1 = keyboard.digit7Key.wasPressedThisFrame;
        bool story2 = keyboard.digit8Key.wasPressedThisFrame;
        bool story3 = keyboard.digit9Key.wasPressedThisFrame;
        bool chest = keyboard.digit0Key.wasPressedThisFrame;
        bool phase3 = keyboard.digit2Key.wasPressedThisFrame;
        if (!story1 && !story2 && !story3 && !chest && !phase3)
        {
            return false;
        }

        PhaseManager phaseManager = PhaseManager.Instance;
        if (phaseManager == null)
        {
            Debug.LogWarning("[DevHotkeys] 場景裡沒有 PhaseManager，跳關鍵（Shift+7／8／9／0／2）無效。", this);
            return true;
        }

        if (story1 || story2 || story3)
        {
            int index = story1 ? 0 : story2 ? 1 : 2;
            Debug.Log("[DevHotkeys] 跳到故事" + (index + 1) + "開始前（重新載入場景）。", this);
            phaseManager.DevJumpToStory(index);
        }
        else if (chest)
        {
            Debug.Log("[DevHotkeys] 跳到寶箱前（重新載入場景）。", this);
            phaseManager.DevJumpToTreasureChest();
        }
        else
        {
            Debug.Log("[DevHotkeys] 跳到第三階段（重新載入場景）。", this);
            phaseManager.DevJumpToPhase3();
        }
        return true;
    }

    /// <summary>
    /// A30：把 HP 直接設成指定值（最低 1、最高最大 HP）。用 PlayerHealth.ResetHp，對話等中斷期間也能設，HP 條與快捷欄會跟著更新。
    /// 要測 HP 歸零請按 M（走正式的失敗流程）。
    /// </summary>
    private void SetDevHp(float hp)
    {
        PlayerHealth playerHealth = GetPlayerHealth();
        if (playerHealth == null)
        {
            return;
        }
        float value = Mathf.Clamp(hp, 1f, playerHealth.MaxHp);
        playerHealth.ResetHp(value);
        Debug.Log("[DevHotkeys] HP 設成 " + value.ToString("F0") + " / " + playerHealth.MaxHp.ToString("F0") + "。", this);
    }

    /// <summary>A28：震動強度 1 → 0.5 → 0 → 1 循環。</summary>
    private void CycleShakeIntensity()
    {
        float current = GameSettings.CameraShakeIntensity;
        float next = current > 0.75f ? 0.5f : current > 0.25f ? 0f : 1f;
        GameSettings.CameraShakeIntensity = next;
        Debug.Log("[DevHotkeys] 鏡頭震動強度：" + current.ToString("0.##") + " → " + next.ToString("0.##"), this);
    }

    private void HandleOpeningKeys(Keyboard keyboard)
    {
        RouteManager routeManager = RouteManager.Instance;
        if (routeManager == null)
        {
            return;
        }

        if (keyboard.f5Key.wasPressedThisFrame)
        {
            routeManager.ChooseRoute(OpeningRoute.AcceptSmoke);
        }
        else if (keyboard.f6Key.wasPressedThisFrame)
        {
            routeManager.ChooseRoute(OpeningRoute.RefuseSmoke);
        }
        else if (keyboard.f7Key.wasPressedThisFrame)
        {
            routeManager.NotifyOpeningFinished();
        }
    }

    private void HandlePlayingKeys(GameManager gameManager, Keyboard keyboard)
    {
        PhaseManager phaseManager = PhaseManager.Instance;

        if (keyboard.f9Key.wasPressedThisFrame)
        {
            PlayerHealth playerHealth = GetPlayerHealth();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(_devDamage, DamageSource.Dev);
            }
            return;
        }
        if (keyboard.f10Key.wasPressedThisFrame)
        {
            PlayerHealth playerHealth = GetPlayerHealth();
            if (playerHealth != null)
            {
                playerHealth.Heal(_devHeal);
            }
            return;
        }
        if (keyboard.nKey.wasPressedThisFrame)
        {
            // A18：直接勝利結算（不經過 BOSS 與結局；BOSS 已被打倒時用打倒那一刻的 HP）
            Debug.Log("[DevHotkeys] N：直接勝利結算。", this);
            gameManager.DevForceEnd(true);
            return;
        }
        if (keyboard.mKey.wasPressedThisFrame)
        {
            DevKillPlayer(gameManager);
            return;
        }
        // A26：1／2／3 是遊戲的道具鍵，開發者鍵改成 Shift + 1／2／3（DECISIONS 3.0-D6）
        bool shiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

        if (shiftHeld && keyboard.digit1Key.wasPressedThisFrame)
        {
            gameManager.DevSetPurification(GameManager.Phase3PurificationUnits);
            return;
        }
        if (shiftHeld && keyboard.digit3Key.wasPressedThisFrame)
        {
            BossHealth bossHealth = BossHealth.Instance;
            if (bossHealth != null)
            {
                // 真的把血扣到 0，走正常的打倒流程（BOSS 戰還沒開始時 BossHealth 會擋下並印 Log）
                bossHealth.TakeDamage(bossHealth.CurrentHp, DamageSource.Dev);
            }
            else
            {
                Debug.Log("[DevHotkeys] 場景裡沒有 BOSS，改用模擬（直接呼叫 GameManager.NotifyBossDefeated）。", this);
                gameManager.NotifyBossDefeated();
            }
            return;
        }
        // A30：Shift + 4／5／6 把 HP 設成指定值。放在道具鍵（4／5／6）前面並直接 return，按住 Shift 時不會同時觸發它們。
        // （Shift + 7／8／9／0／2 的跳關已在 HandleJumpKeys 先處理）
        if (shiftHeld && (keyboard.digit4Key.wasPressedThisFrame
                          || keyboard.digit5Key.wasPressedThisFrame
                          || keyboard.digit6Key.wasPressedThisFrame))
        {
            float hp = keyboard.digit4Key.wasPressedThisFrame ? _hpPresetHigh
                : keyboard.digit5Key.wasPressedThisFrame ? _hpPresetMid : _hpPresetLow;
            SetDevHp(hp);
            return;
        }
        if (keyboard.digit0Key.wasPressedThisFrame)
        {
            if (BossHealth.Instance != null)
            {
                BossHealth.Instance.TakeDamage(_devBossDamage, DamageSource.Dev);
            }
            else
            {
                Debug.LogWarning("[DevHotkeys] 場景裡沒有 BOSS，0 無效。請執行選單 Tools/Smokee/A - A14 放置 BOSS 戰測試區。", this);
            }
            return;
        }
        if (keyboard.gKey.wasPressedThisFrame)
        {
            // A16-1：不用等 8／12 秒，直接切換地面／天上
            if (BossController.Instance != null)
            {
                BossController.Instance.DevToggleSkyGround();
            }
            else
            {
                Debug.LogWarning("[DevHotkeys] 場景裡沒有 BOSS，G 無效。請執行選單 Tools/Smokee/A - A14 放置 BOSS 戰測試區。", this);
            }
            return;
        }
        if (keyboard.kKey.wasPressedThisFrame)
        {
            SnuffSmokers(false);
            return;
        }
        if (keyboard.lKey.wasPressedThisFrame)
        {
            SnuffSmokers(true);
            return;
        }
        if (keyboard.minusKey.wasPressedThisFrame)
        {
            PlayerHealth playerHealth = GetPlayerHealth();
            if (playerHealth != null)
            {
                playerHealth.DevInvincible = !playerHealth.DevInvincible;
                Debug.Log("[DevHotkeys] 玩家無敵：" + (playerHealth.DevInvincible ? "開" : "關"), this);
            }
            return;
        }
        if (keyboard.pKey.wasPressedThisFrame)
        {
            // A17：測試「淨化差一點點時寶箱打不開」
            gameManager.DevSetPurification(GameManager.Phase3PurificationUnits - 1);
            return;
        }
        if (keyboard.oKey.wasPressedThisFrame)
        {
            OpenTreasureChest();
            return;
        }
        if (HandleItemKeys(keyboard))
        {
            return;
        }
        if (keyboard.backslashKey.wasPressedThisFrame)
        {
            SpawnDevMonster();
            return;
        }

        if (phaseManager == null)
        {
            if (keyboard.f1Key.wasPressedThisFrame || keyboard.f2Key.wasPressedThisFrame
                || keyboard.f3Key.wasPressedThisFrame || keyboard.f4Key.wasPressedThisFrame
                || keyboard.f8Key.wasPressedThisFrame || keyboard.f11Key.wasPressedThisFrame
                || keyboard.jKey.wasPressedThisFrame
                || keyboard.digit4Key.wasPressedThisFrame
                || keyboard.digit9Key.wasPressedThisFrame
                || keyboard.leftBracketKey.wasPressedThisFrame || keyboard.rightBracketKey.wasPressedThisFrame)
            {
                Debug.LogWarning("[DevHotkeys] 場景裡沒有 PhaseManager，這個按鍵無效。請執行選單 Tools/Smokee/A - A11 設定 TestScene_A。", this);
            }
            return;
        }

        if (keyboard.f1Key.wasPressedThisFrame)
        {
            // A12：走 TutorialManager 的正式完成流程；場景沒有它（或教學沒在進行）時才直接通知 PhaseManager
            TutorialManager tutorial = TutorialManager.Instance;
            if (tutorial == null || !tutorial.DevCompleteTutorial())
            {
                phaseManager.NotifyTutorialFinished();
            }
        }
        else if (keyboard.f2Key.wasPressedThisFrame)
        {
            // 模擬 B 的第一階段菸怪被擊敗：依類別加淨化值（A24；第三階段時 GameManager 會擋下）
            gameManager.AddMonsterPurification(MonsterGroup.Phase1);
        }
        else if (keyboard.jKey.wasPressedThisFrame)
        {
            DefeatOneGapMonster(gameManager, phaseManager);
        }
        else if (keyboard.f3Key.wasPressedThisFrame)
        {
            phaseManager.ReportEventAccepted(phaseManager.CurrentEventIndex);
        }
        else if (keyboard.f4Key.wasPressedThisFrame)
        {
            phaseManager.ReportHelpRefused(phaseManager.CurrentEventIndex);
        }
        else if (keyboard.f8Key.wasPressedThisFrame)
        {
            phaseManager.ReportEventCompleted(phaseManager.CurrentEventIndex);
        }
        else if (keyboard.f11Key.wasPressedThisFrame)
        {
            phaseManager.DevSetEventGapRemaining(_gapSkipSeconds);
        }
        else if (keyboard.digit4Key.wasPressedThisFrame)
        {
            phaseManager.NotifyEndingFinished();
        }
        else if (keyboard.digit9Key.wasPressedThisFrame)
        {
            phaseManager.DevStartBossFight();
        }
        else if (keyboard.leftBracketKey.wasPressedThisFrame)
        {
            phaseManager.DevSetRefusal(true);
        }
        else if (keyboard.rightBracketKey.wasPressedThisFrame)
        {
            phaseManager.DevSetRefusal(false);
        }
    }

    /// <summary>
    /// A16-2：K 捏熄離玩家最近、還在抽菸的一位；L 捏熄全部（捏熄最後一位時 BOSS 進入最終局面）。
    /// 走 SmokerNPC 的正式捏熄流程（事件照常觸發），只有 BOSS 戰開始後（NPC 在抽菸）才有效。
    /// </summary>
    private void SnuffSmokers(bool all)
    {
        List<SmokerNPC> smoking = new List<SmokerNPC>();
        foreach (SmokerNPC npc in SmokerNPC.All)
        {
            if (npc != null && npc.IsSmoking)
            {
                smoking.Add(npc);
            }
        }
        if (smoking.Count == 0)
        {
            Debug.LogWarning("[DevHotkeys] 沒有正在抽菸的吸菸 NPC（BOSS 戰還沒開始，或已經全部捏熄）。場景沒有吸菸 NPC 時請執行選單 Tools/Smokee/A - A16 放置吸菸 NPC 測試物件。", this);
            return;
        }

        if (all)
        {
            foreach (SmokerNPC npc in smoking)
            {
                npc.DevSnuff();
            }
            return;
        }

        PlayerHealth playerHealth = GetPlayerHealth();
        Vector3 playerPosition = playerHealth != null ? playerHealth.transform.position : Vector3.zero;
        SmokerNPC nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (SmokerNPC npc in smoking)
        {
            float distance = (npc.transform.position - playerPosition).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = npc;
            }
        }
        nearest.DevSnuff();
    }

    /// <summary>A17：O 直接打開寶箱。先補齊條件（淨化 60%、藏寶圖），再走寶箱的正式互動流程。</summary>
    private void OpenTreasureChest()
    {
        TreasureChest chest = TreasureChest.Instance;
        if (chest == null)
        {
            Debug.LogWarning("[DevHotkeys] 場景裡沒有寶箱，O 無效。請執行選單 Tools/Smokee/A - A17 放置寶箱測試區。", this);
            return;
        }
        if (chest.IsOpened)
        {
            Debug.Log("[DevHotkeys] 寶箱已經打開過了。", this);
            return;
        }
        if (PhaseManager.Instance != null && PhaseManager.Instance.DevPrepareTreasureChest())
        {
            chest.Interact();
        }
    }

    /// <summary>
    /// A13 道具按鍵：5 給予三種道具；6／7／8 模擬按數字鍵 1／2／3
    /// （A26 改：走 PlayerEffects 的數字鍵流程 → C 的背包檢查數量 → TryUseItem，數量和真的按 1／2／3 一樣同步扣）。
    /// 有按下其中一個鍵時回傳 true。
    /// </summary>
    private bool HandleItemKeys(Keyboard keyboard)
    {
        if (keyboard.digit5Key.wasPressedThisFrame)
        {
            ItemRewards.Grant(ItemType.NicotinePatch);
            ItemRewards.Grant(ItemType.NicotineGum);
            ItemRewards.Grant(ItemType.NicotineSpray);
            Debug.Log("[DevHotkeys] 給予三種道具（貼片、口嚼錠、噴霧）。C 的背包還沒完成時，上面會出現「沒有背包在監聽」的黃色警告，這是正常的。", this);
            return true;
        }

        ItemType? type = null;
        if (keyboard.digit6Key.wasPressedThisFrame)
        {
            type = ItemType.NicotinePatch;
        }
        else if (keyboard.digit7Key.wasPressedThisFrame)
        {
            type = ItemType.NicotineGum;
        }
        else if (keyboard.digit8Key.wasPressedThisFrame)
        {
            type = ItemType.NicotineSpray;
        }

        if (type == null)
        {
            return false;
        }

        PlayerEffects playerEffects = GetPlayerEffects();
        if (playerEffects != null)
        {
            playerEffects.DevPressHotkey(type.Value);
            Debug.Log("[DevHotkeys] 模擬按數字鍵：" + type.Value + " → " + playerEffects.LastHotkeyText
                      + "；結果：" + playerEffects.LastUseText, this);
        }
        return true;
    }

    /// <summary>A15：在玩家前方生成一隻菸怪（測試「拒絕期間新出現的菸怪一出生就無法消除、半徑不變大」）。</summary>
    private void SpawnDevMonster()
    {
        if (_devMonsterPrefab == null)
        {
            Debug.LogWarning("[DevHotkeys] 沒有設定 \\ 鍵的菸怪 Prefab。請執行選單 Tools/Smokee/A - A15 放置拒絕幫忙測試區。", this);
            return;
        }
        if (_playerController == null)
        {
            _playerController = FindFirstObjectByType<PlayerController>();
        }
        if (_playerController == null)
        {
            Debug.LogWarning("[DevHotkeys] 場景裡找不到 PlayerController，\\ 無效。", this);
            return;
        }

        Transform player = _playerController.transform;
        Vector3 forward = player.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = Vector3.forward;
        }
        Vector3 position = player.position + forward.normalized * _devMonsterSpawnDistance;
        GameObject monster = Instantiate(_devMonsterPrefab, position, Quaternion.identity);
        monster.name = _devMonsterPrefab.name + "_Dev";

        SmokeSource source = monster.GetComponent<SmokeSource>();
        string state = source != null
            ? "實際半徑 " + source.Radius.ToString("0.0#") + "，無法消除：" + (source.IsIndestructible ? "是" : "否")
            : "沒有 SmokeSource";
        Debug.Log("[DevHotkeys] 生成菸怪 " + monster.name + "（" + state + "）。", this);
    }

    /// <summary>第一次用到時才在場景裡找 PlayerEffects；找不到時印警告。</summary>
    private PlayerEffects GetPlayerEffects()
    {
        if (_playerEffects == null)
        {
            _playerEffects = FindFirstObjectByType<PlayerEffects>();
            if (_playerEffects == null)
            {
                Debug.LogWarning("[DevHotkeys] 場景裡找不到 PlayerEffects，6／7／8 無效。請執行選單 Tools/Smokee/A - A13 放置道具與互動測試物件。", this);
            }
        }
        return _playerEffects;
    }

    /// <summary>第一次用到時才在場景裡找 PlayerHealth；找不到時印警告。</summary>
    private PlayerHealth GetPlayerHealth()
    {
        if (_playerHealth == null)
        {
            _playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (_playerHealth == null)
            {
                Debug.LogWarning("[DevHotkeys] 場景裡找不到 PlayerHealth，F9／F10 無效。", this);
            }
        }
        return _playerHealth;
    }
}
