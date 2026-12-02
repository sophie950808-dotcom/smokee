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

    [Header("第一階段：街道 5 個出生點")]
    public Transform[] stage1StreetSpawnPoints;

    [Header("事件地點：各 3 個出生點")]
    public Transform[] story1SpawnPoints;
    public Transform[] story2SpawnPoints;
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

    /// <summary>生成第一階段街道 5 隻小菸怪 (共 +20%)</summary>
    public void SpawnStage1Monsters()
    {
        SpawnBatch(stage1StreetSpawnPoints, SmokeMonster.MonsterPhaseType.Stage1Street, "Stage1_Monster");
    }

    /// <summary>生成事件地點 3 隻菸怪 (各 +10%)</summary>
    public void SpawnStoryMonsters(int storyIndex)
    {
        Transform[] targetPoints = null;
        if (storyIndex == 1) targetPoints = story1SpawnPoints;
        else if (storyIndex == 2) targetPoints = story2SpawnPoints;
        else if (storyIndex == 3) targetPoints = story3SpawnPoints;

        SpawnBatch(targetPoints, SmokeMonster.MonsterPhaseType.StoryLocation, $"Story{storyIndex}_Monster");
    }

    /// <summary>生成事件間 40 秒空檔街道 2 隻菸怪 (各 +2.5%)</summary>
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

    private void SpawnBatch(Transform[] points, SmokeMonster.MonsterPhaseType pType, string namePrefix, List<SmokeMonster> trackList = null)
    {
        if (points == null || smokeMonsterPrefab == null) return;

        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] == null) continue;
            GameObject monster = Instantiate(smokeMonsterPrefab, points[i].position, points[i].rotation);
            monster.name = $"{namePrefix}_{i + 1}";
            SmokeMonster sm = monster.GetComponent<SmokeMonster>();
            if (sm != null)
            {
                sm.phaseType = pType;
                // I3（A 接線）：淨化值向 PhaseManager 拿整數（第一階段 40、空檔 25、事件 33/33/34）
                // 沒有 PhaseManager 的測試場景：用 B 原本的百分比換算（1% = 10）
                sm.PurificationUnits = PhaseManager.Instance != null
                    ? PhaseManager.Instance.GetMonsterUnits(ToGroup(pType), i)
                    : Mathf.RoundToInt(sm.ProgressValue * 10f);
                if (trackList != null) trackList.Add(sm);
            }
        }
    }
}