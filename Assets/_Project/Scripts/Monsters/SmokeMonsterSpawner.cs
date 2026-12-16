using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 依企畫書 5.2 節依階段生成菸怪：
/// 第一階段街道 5 隻、事件1~3地點各 3 隻、空檔街道各 2 隻
/// </summary>
public class SmokeMonsterSpawner : MonoBehaviour
{
    public static SmokeMonsterSpawner Instance { get; private set; }

    [Header("菸怪 Prefab")]
    public GameObject smokeMonsterPrefab;

    [Header("第一階段：街道出生點（目標總數 5 隻，會自動扣除開場已生成的 1 隻）")]
    public int stage1TargetTotal = 5;
    public Transform[] stage1StreetSpawnPoints;

    [Header("事件地點：3.0 只有故事三阿公身旁 3 隻（故事一、二已依 B20 移除）")]
    [HideInInspector] public Transform[] story1SpawnPoints;
    [HideInInspector] public Transform[] story2SpawnPoints;
    public Transform[] story3SpawnPoints;

    [Header("空檔期間：街道各 2 個出生點")]
    public Transform[] intermission1SpawnPoints;
    public Transform[] intermission2SpawnPoints;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private PhaseManager subscribedPhaseManager; // I3：記住訂閱的 PhaseManager，OnDestroy 時取消
    private bool stage1Spawned = false;          // I3：第一階段菸怪是否已經生成過（避免重複）
    private readonly List<SmokeMonster> activeGapMonsters = new List<SmokeMonster>();

    private void Start()
    {
        SmokeMonster.OnAnyDefeated += HandleAnyMonsterDefeated;
        subscribedPhaseManager = PhaseManager.Instance;
        if (subscribedPhaseManager == null)
        {
            // 沒有 PhaseManager 的測試場景：照原本做法，一開始就生成街道 5 隻菸怪
            SpawnStage1Monsters();
            return;
        }

        // I3（A 接線）：等 PhaseManager 通知「進入第一階段」才生成街道 5 隻菸怪
        // （原本在 Start 生成，教學時先打掉的分數會被第一階段開始時的歸零清掉）
        subscribedPhaseManager.OnPhaseChanged += HandlePhaseChanged;
        // I3（A 接線）：PhaseManager 通知「空檔開始」時，生成空檔街道 2 隻菸怪
        subscribedPhaseManager.OnEventGapStarted += HandleEventGapStarted;

        if (subscribedPhaseManager.CurrentPhase == GamePhase.Phase1) HandlePhaseChanged(GamePhase.Phase1);
    }

    private void OnDestroy()
    {
        SmokeMonster.OnAnyDefeated -= HandleAnyMonsterDefeated;
        if (subscribedPhaseManager != null)
        {
            subscribedPhaseManager.OnPhaseChanged -= HandlePhaseChanged;
            subscribedPhaseManager.OnEventGapStarted -= HandleEventGapStarted;
        }
    }

    // I3：進入第一階段時生成一次
    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phase != GamePhase.Phase1 || stage1Spawned) return;
        stage1Spawned = true;
        SpawnStage1Monsters();
    }

    // I3：A 的空檔編號是 0、1，B 的空檔編號是 1、2
    private void HandleEventGapStarted(int gapIndex)
    {
        SpawnIntermissionMonsters(gapIndex + 1);
    }

    private void HandleAnyMonsterDefeated(SmokeMonster defeated)
    {
        if (activeGapMonsters.Count == 0) return;

        bool allCleared = true;
        for (int i = 0; i < activeGapMonsters.Count; i++)
        {
            SmokeMonster m = activeGapMonsters[i];
            if (m != null && !m.IsDefeated)
            {
                allCleared = false;
                break;
            }
        }

        if (allCleared)
        {
            activeGapMonsters.Clear();
            if (PhaseManager.Instance != null)
            {
                PhaseManager.Instance.NotifyEventGapMonstersCleared();
            }
        }
    }

    /// <summary>生成第一階段街道小菸怪（自動補足至總數 5 隻：開場已生成 1 隻時街上生 4 隻，共 +20%，Group = Phase1）</summary>
    public void SpawnStage1Monsters()
    {
        int existingPhase1 = 0;
        for (int i = 0; i < SmokeMonster.All.Count; i++)
        {
            SmokeMonster m = SmokeMonster.All[i];
            if (m != null && !m.IsDefeated && m.Group == MonsterGroup.Phase1)
            {
                existingPhase1++;
            }
        }

        int need = Mathf.Max(0, stage1TargetTotal - existingPhase1);
        SpawnBatch(stage1StreetSpawnPoints, SmokeMonster.MonsterPhaseType.Stage1Street, "Stage1_Monster", null, need);
    }

    /// <summary>
    /// B20（3.0 規格）：故事一、二不再配置菸怪；只有故事三（storyIndex == 3）在阿公身旁生成 3 隻（Group = StoryEvent，淨化 0）。
    /// </summary>
    public List<SmokeMonster> SpawnStoryMonsters(int storyIndex)
    {
        List<SmokeMonster> spawned = new List<SmokeMonster>();
        if (storyIndex != 3)
        {
            return spawned;
        }

        SpawnBatch(story3SpawnPoints, SmokeMonster.MonsterPhaseType.StoryLocation, "Story3_Monster", spawned);
        return spawned;
    }

    /// <summary>B20 步驟序列 ClearMonsters 用：在指定點位或故事三出生點生成 StoryEvent 菸怪（淨化 0）。</summary>
    public List<SmokeMonster> SpawnStoryMonstersAt(Transform anchor, int count, string namePrefix = "StoryEvent_Monster")
    {
        List<SmokeMonster> spawned = new List<SmokeMonster>();
        if (smokeMonsterPrefab == null || count <= 0) return spawned;

        // 若有設定故事三出生點且沒指定特定錨點，優先使用故事三出生點
        if (anchor == null && story3SpawnPoints != null && story3SpawnPoints.Length > 0)
        {
            SpawnBatch(story3SpawnPoints, SmokeMonster.MonsterPhaseType.StoryLocation, namePrefix, spawned, count);
            return spawned;
        }

        Vector3 center = anchor != null ? anchor.position : transform.position;
        for (int i = 0; i < count; i++)
        {
            float angle = (360f / count) * i * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 2.2f;
            GameObject monster = Instantiate(smokeMonsterPrefab, center + offset, Quaternion.identity);
            monster.name = $"{namePrefix}_{i + 1}";
            SmokeMonster sm = monster.GetComponent<SmokeMonster>();
            if (sm != null)
            {
                sm.phaseType = SmokeMonster.MonsterPhaseType.StoryLocation;
                sm.Group = MonsterGroup.StoryEvent;
                spawned.Add(sm);
            }
        }
        return spawned;
    }

    /// <summary>生成故事之間空檔（3.0：20 秒，清完提前）街道 2 隻菸怪 (各 +2.5%，Group = EventGap)</summary>
    public void SpawnIntermissionMonsters(int intermissionIndex)
    {
        activeGapMonsters.Clear();
        Transform[] targetPoints = (intermissionIndex == 1) ? intermission1SpawnPoints : intermission2SpawnPoints;
        SpawnBatch(targetPoints, SmokeMonster.MonsterPhaseType.IntermissionStreet, $"Intermission{intermissionIndex}_Monster", activeGapMonsters);
    }

    // I3（A 接線）：B 的階段分類 → A 的 MonsterGroup
    private static MonsterGroup ToGroup(SmokeMonster.MonsterPhaseType pType)
    {
        switch (pType)
        {
            case SmokeMonster.MonsterPhaseType.StoryLocation: return MonsterGroup.StoryEvent;
            case SmokeMonster.MonsterPhaseType.IntermissionStreet: return MonsterGroup.EventGap;
            default: return MonsterGroup.Phase1;
        }
    }

    private static List<Transform> FindStreetSmokingNpcs()
    {
        List<Transform> smokers = new List<Transform>();
        AmbientDialogue[] all = FindObjectsByType<AmbientDialogue>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].NpcType == AmbientNpcType.Smoker && all[i].GetComponent<CigaretteAndExhaleVfx>() != null)
            {
                smokers.Add(all[i].transform);
            }
        }
        smokers.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return smokers;
    }

    private void SpawnBatch(Transform[] points, SmokeMonster.MonsterPhaseType pType, string namePrefix, List<SmokeMonster> trackList = null, int maxCount = -1)
    {
        if (points == null || smokeMonsterPrefab == null) return;

        bool attachToSmokers = (pType == SmokeMonster.MonsterPhaseType.Stage1Street || pType == SmokeMonster.MonsterPhaseType.IntermissionStreet);
        List<Transform> streetSmokers = attachToSmokers ? FindStreetSmokingNpcs() : null;

        int spawnedCount = 0;
        for (int i = 0; i < points.Length; i++)
        {
            if (maxCount >= 0 && spawnedCount >= maxCount) break;
            if (points[i] == null) continue;

            Transform smokerAnchor = (streetSmokers != null && streetSmokers.Count > 0)
                ? streetSmokers[spawnedCount % streetSmokers.Count]
                : null;

            Vector3 spawnPos = points[i].position;
            Quaternion spawnRot = points[i].rotation;
            if (smokerAnchor != null)
            {
                float angle = (spawnedCount * 115f + 35f) * Mathf.Deg2Rad;
                spawnPos = smokerAnchor.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.35f;
                spawnRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            }

            GameObject monster = Instantiate(smokeMonsterPrefab, spawnPos, spawnRot);
            monster.name = $"{namePrefix}_{i + 1}";
            SmokeMonster sm = monster.GetComponent<SmokeMonster>();
            if (sm != null)
            {
                sm.phaseType = pType;
                // A24（A 代改）：類別制，只標類別；點數由 GameManager 依類別決定（第一階段 40、空檔 25、故事 0）
                sm.Group = ToGroup(pType);
                if (smokerAnchor != null)
                {
                    sm.SetFollowAnchor(smokerAnchor, 0.9f, 2.0f);
                }
                if (trackList != null) trackList.Add(sm);
            }
            spawnedCount++;
        }
    }
}