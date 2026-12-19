using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 菸怪：出生點遊走、貼地不陷地、物理避障、受擊消散、依階段加進度
/// </summary>
[RequireComponent(typeof(SmokeSource))]
public class SmokeMonster : MonoBehaviour, IHittable
{
    public enum MonsterPhaseType
    {
        Stage1Street,
        StoryLocation,
        IntermissionStreet
    }

    [Header("怪獸階段與進度設定")]
    public MonsterPhaseType phaseType = MonsterPhaseType.Stage1Street;
    public MonsterSize size = MonsterSize.Small;
    public int hitsRequired = 3;

    [Tooltip("A24（A 代改，經 A 同意）：菸怪類別，決定淨化值（由 GameManager 依類別給分）。" +
             "生成器會自動設定；直接放在場景的菸怪（例如教學菸怪）維持 Tutorial = 0 分")]
    [SerializeField] private MonsterGroup group = MonsterGroup.Tutorial;

    /// <summary>
    /// A24（A 代改）：菸怪類別（Tutorial／Phase1／EventGap／StoryEvent／Refusal）。被擊敗時 GameManager 依類別加淨化值。
    /// 生成器在 Instantiate 後設定；預設 Tutorial（0 分）。
    /// </summary>
    public MonsterGroup Group
    {
        get => group;
        set => group = value;
    }

    /// <summary>【即將移除】舊的百分比淨化值。A24 起改用 Group（GameManager 依類別給分）。</summary>
    [System.Obsolete("A24 改成類別制：請設定 Group，淨化值由 GameManager.GetMonsterUnits(Group) 決定。")]
    public float ProgressValue
    {
        get
        {
            switch (phaseType)
            {
                case MonsterPhaseType.Stage1Street: return 4.0f;
                case MonsterPhaseType.StoryLocation: return 10.0f / 3.0f;
                case MonsterPhaseType.IntermissionStreet: return 2.5f;
                default: return 4.0f;
            }
        }
    }

    /// <summary>
    /// 【即將移除】這隻菸怪的淨化值。A24 起不再使用（設定了也不會加分），改由 GameManager 依 Group 決定；
    /// 讀取時回傳 GameManager.GetMonsterUnits(Group)。
    /// </summary>
    [System.Obsolete("A24 改成類別制：請設定 Group，淨化值由 GameManager.GetMonsterUnits(Group) 決定。")]
    public int PurificationUnits
    {
        get => GameManager.Instance != null ? GameManager.Instance.GetMonsterUnits(group) : 0;
        set { }
    }

    [Header("遊走移動設定")]
    public float wanderRadius = 3.0f;
    public float wanderSpeed = 1.0f;
    public float idleWaitTime = 2.0f;

    [Header("跟隨抽菸 NPC 設定（有指定時會在該 NPC 身邊來回走動）")]
    [SerializeField] private Transform followAnchor;
    [SerializeField] private float followMinRadius = 1.2f;
    [SerializeField] private float followMaxRadius = 2.8f;

    [Header("煙霧粒子元件")]
    public ParticleSystem smokeParticles;

    [Header("B27 擊敗自訂粒子（留空時自動使用內建灰白煙霧＋淡綠白淨化微光）")]
    [SerializeField] private GameObject defeatVfxPrefab;

    private static readonly List<SmokeMonster> allMonsters = new List<SmokeMonster>();
    public static IReadOnlyList<SmokeMonster> All => allMonsters;
    public MonsterSize Size => size;
    public int HitsRequired => hitsRequired;
    public bool IsDefeated => isDead;
    public static event System.Action<SmokeMonster> OnAnyDefeated;

    private int currentHits = 0;
    private bool isDead = false;
    private SmokeSource smokeSource;
    private CharacterController characterController;
    private Vector3 initialScale;
    private Coroutine hitAnimRoutine;
    private float baseSmokeRadius = 0.5f;
    private float baseSmokeRate = 12f;
    private float smokeExpandBlend = 0f;

    private Vector3 spawnPoint;
    private Vector3 currentTarget;
    private bool isWaiting = false;

    private void Awake()
    {
        smokeSource = GetComponent<SmokeSource>();
        hitsRequired = 3;
        if (size == MonsterSize.Small && transform.localScale.y > 0.85f)
        {
            transform.localScale *= 0.70f;
        }
        initialScale = transform.localScale;
        CacheBaseSmokeSettings();

        SetupController();
        SnapToGround();
        spawnPoint = transform.position;
    }

    private void CacheBaseSmokeSettings()
    {
        if (smokeParticles == null) smokeParticles = GetComponentInChildren<ParticleSystem>();
        if (smokeParticles == null) return;
        // 【A 修改 B 的檔案，2026-12-20】身上的煙從 Unity 預設粒子改成和 NPC 吐煙一樣的柔邊煙霧
        HitVfxSpawner.ApplySoftSmokeStyle(smokeParticles, 1.35f, 16f);
        baseSmokeRadius = Mathf.Max(0.25f, smokeParticles.shape.radius);
        baseSmokeRate = Mathf.Max(4f, smokeParticles.emission.rateOverTime.constant);
    }

    // 依模型實際大小設定碰撞框，底部對齊模型底部
    private void SetupController()
    {
        characterController = GetComponent<CharacterController>();
        if (characterController != null) return;

        bool hasBounds = false;
        Bounds b = new Bounds(transform.position, Vector3.zero);
        foreach (MeshRenderer mr in GetComponentsInChildren<MeshRenderer>())
        {
            if (!hasBounds) { b = mr.bounds; hasBounds = true; }
            else b.Encapsulate(mr.bounds);
        }

        characterController = gameObject.AddComponent<CharacterController>();
        if (hasBounds)
        {
            Vector3 s = transform.lossyScale;
            float height = Mathf.Max(0.3f, b.size.y / Mathf.Max(0.01f, s.y));
            float radius = Mathf.Min(b.extents.x / Mathf.Max(0.01f, s.x), b.extents.z / Mathf.Max(0.01f, s.z));
            radius = Mathf.Clamp(radius, 0.1f, height * 0.5f - 0.01f);
            characterController.height = height;
            characterController.radius = radius;
            characterController.center = transform.InverseTransformPoint(b.center);
        }
        else
        {
            characterController.height = 1.0f;
            characterController.radius = 0.35f;
            characterController.center = new Vector3(0, 0.5f, 0);
        }
    }

    // 出生時把模型底部放到地面
    // 出生時把模型底部放到地面（只接受腳邊附近的地面，不會踩到 NPC 或玩家頭上）
    private void SnapToGround()
    {
        float bottomOffset = 0f;
        if (characterController != null)
        {
            Vector3 s = transform.lossyScale;
            float bottomLocal = characterController.center.y - characterController.height * 0.5f;
            bottomOffset = -bottomLocal * s.y;
            characterController.stepOffset = Mathf.Min(characterController.stepOffset, 0.1f); // 不爬上別人身上
        }

        float startY = transform.position.y;
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);

        float bestDist = float.MaxValue;
        bool found = false;
        Vector3 ground = transform.position;

        foreach (RaycastHit h in hits)
        {
            if (h.transform.IsChildOf(transform)) continue;
            if (h.normal.y < 0.7f) continue;               // 只接受平坦的地面
            if (h.point.y > startY + 0.5f) continue;       // 比腳高的東西 (NPC、頭頂) 不算
            if (h.collider is CharacterController) continue;
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue; // 玩家、帶 CC 的 NPC
            if (h.collider.GetComponentInParent<SimpleStoryNPC>() != null) continue;
            if (h.distance < bestDist) { bestDist = h.distance; ground = h.point; found = true; }
        }

        if (found)
        {
            bool wasEnabled = characterController.enabled;
            characterController.enabled = false;
            transform.position = new Vector3(transform.position.x, ground.y + bottomOffset + 0.02f, transform.position.z);
            characterController.enabled = wasEnabled;
        }
    }

    /// <summary>
    /// 將菸怪瞬間移動到指定位置並重設遊走中心點（CharacterController 啟用時必須先停用才能改座標）。
    /// </summary>
    public void TeleportTo(Vector3 position)
    {
        if (characterController == null) characterController = GetComponent<CharacterController>();
        bool wasEnabled = characterController != null && characterController.enabled;
        if (characterController != null) characterController.enabled = false;

        transform.position = position;
        SnapToGround();
        spawnPoint = transform.position;
        currentTarget = spawnPoint;

        if (characterController != null) characterController.enabled = wasEnabled;
    }

    /// <summary>指定一位抽菸 NPC 作為動態中心，菸怪會在該 NPC 身邊來回走動。</summary>
    public void SetFollowAnchor(Transform anchor, float minRadius = 1.2f, float maxRadius = 2.8f)
    {
        followAnchor = anchor;
        followMinRadius = Mathf.Max(0.6f, minRadius);
        followMaxRadius = Mathf.Max(followMinRadius + 0.5f, maxRadius);
        if (followAnchor != null)
        {
            spawnPoint = followAnchor.position;
            PickNewWanderTarget();
        }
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
        UpdateSmokeExpansion();
    }

    /// <summary>V03：拒絕幫忙期間平滑擴大持續煙霧粒子半徑與濃度，答應後縮回原狀。</summary>
    private void UpdateSmokeExpansion()
    {
        if (smokeParticles == null) return;
        bool expanded = smokeSource != null && smokeSource.IsIndestructible;
        float target = expanded ? 1f : 0f;
        if (Mathf.Approximately(smokeExpandBlend, target)) return;

        smokeExpandBlend = Mathf.MoveTowards(smokeExpandBlend, target, Time.deltaTime * (expanded ? 0.35f : 0.9f));
        var shape = smokeParticles.shape;
        shape.radius = Mathf.Lerp(baseSmokeRadius, baseSmokeRadius * 2.1f, smokeExpandBlend);
        var emission = smokeParticles.emission;
        emission.rateOverTime = Mathf.Lerp(baseSmokeRate, baseSmokeRate * 1.85f, smokeExpandBlend);
    }

    private void HandleWandering()
    {
        // 若綁定抽菸 NPC 且 NPC 走遠了，立刻重新往他身邊靠攏
        if (followAnchor != null && followAnchor.gameObject.activeInHierarchy)
        {
            Vector3 toAnchor = followAnchor.position - transform.position;
            toAnchor.y = 0f;
            if (toAnchor.magnitude > followMaxRadius + 1.4f)
            {
                isWaiting = false;
                PickNewWanderTarget();
            }
        }

        if (isWaiting) return;

        Vector3 moveTarget = new Vector3(currentTarget.x, transform.position.y, currentTarget.z);
        Vector3 moveDir = moveTarget - transform.position;

        if (moveDir.magnitude <= 0.25f)
        {
            StartCoroutine(WaitAtTargetRoutine());
            return;
        }

        Vector3 velocity = moveDir.normalized * wanderSpeed;
        velocity.y = -9.8f;

        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(new Vector3(moveDir.x, 0, moveDir.z));
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 3.0f);
        }

        if (characterController != null && characterController.enabled)
            characterController.Move(velocity * Time.deltaTime);
        else
            transform.position = Vector3.MoveTowards(transform.position, moveTarget, wanderSpeed * Time.deltaTime);
    }

    private IEnumerator WaitAtTargetRoutine()
    {
        isWaiting = true;
        yield return new WaitForSeconds(Random.Range(idleWaitTime * 0.8f, idleWaitTime * 1.2f));
        PickNewWanderTarget();
        isWaiting = false;
    }

    private void PickNewWanderTarget()
    {
        bool hasAnchor = followAnchor != null && followAnchor.gameObject.activeInHierarchy;
        Vector3 center = hasAnchor ? followAnchor.position : spawnPoint;

        for (int retry = 0; retry < 6; retry++)
        {
            Vector3 offset;
            if (hasAnchor)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(followMinRadius, followMaxRadius);
                offset = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
            }
            else
            {
                Vector2 c = Random.insideUnitCircle * wanderRadius;
                offset = new Vector3(c.x, 0f, c.y);
            }

            Vector3 candidate = center + offset;
            candidate.y = transform.position.y;

            Vector3 dir = candidate - transform.position;
            if (dir.sqrMagnitude < 0.04f) continue;

            // 射線只檢查水平方向的障礙物 (忽略自己與觸發器)
            Vector3 rayOrigin = transform.position + Vector3.up * 0.3f;
            bool blocked = false;
            foreach (RaycastHit h in Physics.RaycastAll(rayOrigin, dir.normalized, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!h.transform.IsChildOf(transform)) { blocked = true; break; }
            }
            if (!blocked)
            {
                currentTarget = candidate;
                return;
            }
        }
        currentTarget = hasAnchor ? center + (transform.position - center).normalized * followMinRadius : transform.position;
    }

    private static float lastIndestructibleToastTime = -10f;

    public void TakeHit(int hitCount)
    {
        if (isDead) return;

        // I3／B24：拒絕幫忙中「打不掉」改看 A 的 SmokeSource（INTERFACES 第 17、26 節）
        if (smokeSource != null && smokeSource.IsIndestructible)
        {
            PlayHitAnim(blocked: true);
            if (Time.unscaledTime - lastIndestructibleToastTime >= 1.5f)
            {
                lastIndestructibleToastTime = Time.unscaledTime;
                TaskHint.ShowToast("打不動！因為拒絕幫忙，二手菸瀰漫城市，菸怪暫時無法消滅！", 2.5f);
            }
            return;
        }

        currentHits += Mathf.Max(1, hitCount);
        Debug.Log($"[菸怪受擊] {gameObject.name} ({currentHits}/{hitsRequired})");
        PlayHitAnim(blocked: false);

        if (currentHits >= hitsRequired) Die();
    }

    private void PlayHitAnim(bool blocked)
    {
        if (hitAnimRoutine != null)
        {
            StopCoroutine(hitAnimRoutine);
            transform.localScale = initialScale;
        }
        hitAnimRoutine = StartCoroutine(blocked ? BlockedShakeRoutine() : HitPunchRoutine());
    }

    private IEnumerator HitPunchRoutine()
    {
        transform.localScale = initialScale * 1.15f;
        yield return new WaitForSeconds(0.08f);
        transform.localScale = initialScale;
        hitAnimRoutine = null;
    }

    private IEnumerator BlockedShakeRoutine()
    {
        float t = 0f;
        const float duration = 0.14f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float wave = Mathf.Sin(t * 75f) * 0.06f * (1f - t / duration);
            transform.localScale = new Vector3(
                initialScale.x * (1f + wave),
                initialScale.y * (1f - wave),
                initialScale.z * (1f + wave));
            yield return null;
        }
        transform.localScale = initialScale;
        hitAnimRoutine = null;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        int units = GameManager.Instance != null ? GameManager.Instance.GetMonsterUnits(group) : 0;
        Debug.Log($"[菸怪消散] {gameObject.name}（{group}）被消滅！淨化進度 +{units}（1000 = 100%）");

        // 綁定的抽菸 NPC 立刻熄菸不再抽
        if (followAnchor != null)
        {
            CigaretteAndExhaleVfx cig = followAnchor.GetComponentInChildren<CigaretteAndExhaleVfx>();
            if (cig != null) cig.Extinguish();
        }

        if (hitAnimRoutine != null)
        {
            StopCoroutine(hitAnimRoutine);
            hitAnimRoutine = null;
        }

        // B27：擊敗消散特效（灰白煙霧散開＋淡綠／白色淨化微光）
        if (defeatVfxPrefab != null)
        {
            GameObject vfx = Instantiate(defeatVfxPrefab, transform.position + Vector3.up * 0.45f, Quaternion.identity);
            Destroy(vfx, 2f);
        }
        else
        {
            HitVfxSpawner.SpawnDefeatBurst(transform.position, softSmoke: true);
        }

        if (smokeParticles != null) smokeParticles.Stop();
        if (smokeSource != null)
        {
            smokeSource.IsEmitting = false;
            smokeSource.enabled = false;
        }

        if (characterController != null) characterController.enabled = false;
        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        // A24（A 代改）：類別制，只告訴 GameManager「我是哪一類」，點數由 GameManager 決定
        if (GameManager.Instance != null)
            GameManager.Instance.AddMonsterPurification(group);

        OnAnyDefeated?.Invoke(this);
        StartCoroutine(ShrinkAndVanishRoutine());
    }

    private IEnumerator ShrinkAndVanishRoutine()
    {
        Vector3 startScale = transform.localScale;
        float t = 0f;
        const float duration = 0.22f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Clamp01(t / duration);
            transform.localScale = startScale * (k * k);
            yield return null;
        }
        transform.localScale = Vector3.zero;
        Destroy(gameObject, 0.4f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.gray;
        Vector3 center = Application.isPlaying ? spawnPoint : transform.position;
        Gizmos.DrawWireSphere(center, wanderRadius);
    }
}