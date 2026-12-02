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

    private void Start()
    {
        // 進入遊戲第一階段時，自動生成街道 5 隻菸怪
        SpawnStage1Monsters();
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
        Transform[] targetPoints = (intermissionIndex == 1) ? intermission1SpawnPoints : intermission2SpawnPoints;
        SpawnBatch(targetPoints, SmokeMonster.MonsterPhaseType.IntermissionStreet, $"Intermission{intermissionIndex}_Monster");
    }

    private void SpawnBatch(Transform[] points, SmokeMonster.MonsterPhaseType pType, string namePrefix)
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
            }
        }
    }
}