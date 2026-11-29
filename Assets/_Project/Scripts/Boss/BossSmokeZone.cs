using System;
using UnityEngine;

/// <summary>
/// 天上的 BOSS 吐出的菸圈沒打中、落到地面時留下的煙霧區（A14 決定取代菸炮，A16-1 實作）。由 BossAttack 生成並呼叫 Initialize。
/// - 同一個物件上的 SmokeSource 是煙霧來源（半徑 3【暫定】），不受拒絕幫忙影響（AffectedByRefusal = false）。
/// - 存在 3 秒後自己消失；遊戲暫停、「暫停計時」中倒數停住。
/// - 實作 IClearableSmoke：口嚼錠可以清除（ClearableSmoke 登記表）。
/// - BOSS 被打倒時由 BossAttack 一起移除（不播口嚼錠的清除特效）。
/// Prefab：SmokeZone.prefab（A，這支腳本＋SmokeSource，沒有碰撞體）裡面巢狀 SmokeZoneVisual.prefab（B，外觀）。
/// 規格見 docs/INTERFACES.md 第 14 節。
/// </summary>
[RequireComponent(typeof(SmokeSource))]
public class BossSmokeZone : MonoBehaviour, IClearableSmoke
{
    private SmokeSource _smokeSource;
    private float _duration;
    private float _timeRemaining;
    private bool _initialized;
    private bool _ended;
    private Action<BossSmokeZone> _onEnded;

    /// <summary>口嚼錠判斷範圍用的位置（煙霧區中心）。</summary>
    public Vector3 SmokePosition => transform.position;

    /// <summary>還剩幾秒消失。</summary>
    public float TimeRemaining => _timeRemaining;

    /// <summary>總共存在幾秒。</summary>
    public float Duration => _duration;

    /// <summary>煙霧半徑（公尺，等於 SmokeSource 的實際半徑）。B 的外觀可以讀它決定大小。</summary>
    public float Radius => _smokeSource != null ? _smokeSource.Radius : 0f;

    private void Awake()
    {
        _smokeSource = GetComponent<SmokeSource>();
        _smokeSource.AffectedByRefusal = false;
    }

    private void OnEnable()
    {
        ClearableSmoke.Register(this);
    }

    private void OnDisable()
    {
        ClearableSmoke.Unregister(this);
    }

    private void OnDestroy()
    {
        // 不管是怎麼消失的（時間到、口嚼錠、BOSS 被打倒、場景卸載），都通知 BossAttack 一次
        Action<BossSmokeZone> callback = _onEnded;
        _onEnded = null;
        callback?.Invoke(this);
    }

    /// <summary>
    /// 【只給 BossAttack】設定存在時間、半徑，開始冒煙。onEnded = 消失時通知 BossAttack（用來算場上數量）。
    /// </summary>
    public void Initialize(float duration, float radius, Action<BossSmokeZone> onEnded)
    {
        _duration = Mathf.Max(0.01f, duration);
        _timeRemaining = _duration;
        _onEnded = onEnded;
        _smokeSource.Radius = Mathf.Max(0f, radius);
        _smokeSource.IsEmitting = true;
        _initialized = true;
    }

    /// <summary>被口嚼錠清除：直接消失。</summary>
    public void ClearSmoke()
    {
        End();
    }

    /// <summary>【只給 BossAttack】BOSS 被打倒等情況，直接移除。</summary>
    public void Despawn()
    {
        End();
    }

    private void Update()
    {
        if (!_initialized || _ended || !CanTick())
        {
            return;
        }

        _timeRemaining -= Time.deltaTime;
        if (_timeRemaining <= 0f)
        {
            _timeRemaining = 0f;
            End();
        }
    }

    /// <summary>遊戲 Playing、而且沒有「暫停計時」時才倒數；沒有 GameManager 時一律倒數。</summary>
    private static bool CanTick()
    {
        GameManager gameManager = GameManager.Instance;
        return gameManager == null || (gameManager.State == GameState.Playing && !gameManager.IsTimerPaused);
    }

    private void End()
    {
        if (_ended)
        {
            return;
        }
        _ended = true;
        if (_smokeSource != null)
        {
            _smokeSource.IsEmitting = false;
        }
        Destroy(gameObject);
    }
}
