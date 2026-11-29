using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 菸怪行為：出生點半徑3公尺遊走、受擊計數、消散、依階段加淨化進度
/// 規格：企畫書 5.2 與 5.3 節
/// </summary>
[RequireComponent(typeof(SmokeSource))]
public class SmokeMonster : MonoBehaviour, IHittable
{
    public enum MonsterPhaseType
    {
        Stage1Street,      // 第一階段街道：每隻 +4%
        StoryLocation,     // 事件地點：每個事件3隻共 +10% (每隻 3.333%)
        IntermissionStreet // 空檔街道：每隻 +2.5%
    }

    [Header("怪獸階段與進度設定")]
    public MonsterPhaseType phaseType = MonsterPhaseType.Stage1Street;
    public MonsterSize size = MonsterSize.Small;
    [Tooltip("擊敗所需次數 (小菸怪固定3下)")]
    public int hitsRequired = 3;

    /// <summary>依企畫書 5.2 節精確計算淨化進度百分比</summary>
    public float ProgressValue
    {
        get
        {
            switch (phaseType)
            {
                case MonsterPhaseType.Stage1Street: return 4.0f;
                case MonsterPhaseType.StoryLocation: return 10.0f / 3.0f; // 3.333%
                case MonsterPhaseType.IntermissionStreet: return 2.5f;
                default: return 4.0f;
            }
        }
    }

    [Header("遊走移動設定 (企畫書 5.3 建議初始值)")]
    [Tooltip("遊走半徑 (公尺)")]
    public float wanderRadius = 3.0f;
    [Tooltip("遊走移動速度 (公尺/秒)")]
    public float wanderSpeed = 1.0f;
    [Tooltip("每次到達目標點後的停留休息時間 (秒)")]
    public float idleWaitTime = 2.0f;

    [Header("煙霧粒子元件")]
    public ParticleSystem smokeParticles;

    // 整合介面屬性
    private static readonly List<SmokeMonster> allMonsters = new List<SmokeMonster>();
    public static IReadOnlyList<SmokeMonster> All => allMonsters;
    public MonsterSize Size => size;
    public int HitsRequired => hitsRequired;
    public bool IsDefeated => isDead;

    private int currentHits = 0;
    private bool isDead = false;
    private SmokeSource smokeSource;
    private CharacterController characterController;

    // 遊走相關變數
    private Vector3 spawnPoint;
    private Vector3 currentTarget;
    private bool isWaiting = false;

    private void Awake()
    {
        smokeSource = GetComponent<SmokeSource>();
        characterController = GetComponent<CharacterController>();
        hitsRequired = 3; // 企畫書規定小菸怪一律打 3 下
        spawnPoint = transform.position;
    }

    private void OnEnable()
    {
        if (!allMonsters.Contains(this)) allMonsters.Add(this);
        spawnPoint = transform.position;
        PickNewWanderTarget();
    }

    private void OnDisable()
    {
        allMonsters.Remove(this);
    }

    private void Update()
    {
        if (isDead) return;
        HandleWandering();
    }

    /// <summary>
    /// 在出生點半徑 3 公尺內平滑隨機遊走
    /// </summary>
    private void HandleWandering()
    {
        if (isWaiting) return;

        Vector3 moveTarget = new Vector3(currentTarget.x, transform.position.y, currentTarget.z);
        Vector3 moveDir = (moveTarget - transform.position);

        if (moveDir.magnitude <= 0.2f)
        {
            StartCoroutine(WaitAtTargetRoutine());
            return;
        }

        Vector3 velocity = moveDir.normalized * wanderSpeed;

        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(new Vector3(moveDir.x, 0, moveDir.z));
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 3.0f);
        }

        if (characterController != null && characterController.enabled)
        {
            velocity.y = Physics.gravity.y;
            characterController.Move(velocity * Time.deltaTime);
        }
        else
        {
            transform.position = Vector3.MoveTowards(transform.position, moveTarget, wanderSpeed * Time.deltaTime);
        }
    }

    private IEnumerator WaitAtTargetRoutine()
    {
        isWaiting = true;
        yield return new WaitForSeconds(Random.Range(idleWaitTime * 0.7f, idleWaitTime * 1.3f));
        PickNewWanderTarget();
        isWaiting = false;
    }

    private void PickNewWanderTarget()
    {
        Vector2 randomCircle = Random.insideUnitCircle * wanderRadius;
        currentTarget = spawnPoint + new Vector3(randomCircle.x, 0, randomCircle.y);
    }

    /// <summary>
    /// 供玩家近戰攻擊判定呼叫
    /// </summary>
    public void TakeHit(int hitCount)
    {
        if (isDead) return;

        currentHits += Mathf.Max(1, hitCount);
        Debug.Log($"[菸怪受擊] {gameObject.name} 承受打擊 ({currentHits}/{hitsRequired})");

        StartCoroutine(HitFlashEffect());

        if (currentHits >= hitsRequired)
        {
            Die();
        }
    }

    private IEnumerator HitFlashEffect()
    {
        Vector3 baseScale = transform.localScale;
        transform.localScale = baseScale * 1.15f;
        yield return new WaitForSeconds(0.08f);
        transform.localScale = baseScale;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        Debug.Log($"[菸怪消散] {gameObject.name} 擊敗！增加淨化進度 +{ProgressValue:F1}%");

        if (smokeParticles != null) smokeParticles.Stop();
        if (smokeSource != null)
        {
            smokeSource.IsEmitting = false;
            smokeSource.enabled = false;
        }

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            col.enabled = false;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddPurificationProgress(ProgressValue);
        }

        Destroy(gameObject, 0.8f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.gray;
        Vector3 center = Application.isPlaying ? spawnPoint : transform.position;
        Gizmos.DrawWireSphere(center, wanderRadius);
    }
}