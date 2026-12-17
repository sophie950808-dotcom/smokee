using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 環境對話全場總管（B25，INTERFACES.md 第 30 節）。
/// 負責：
/// - 3 公尺觸發／4 公尺離開／8 公尺渲染距離／延遲 0.2–0.6 秒／顯示 4 秒／冷卻 15–30 秒
/// - 同時最多 3 個氣泡、排除最近 2 句重複
/// - 依 NPC 類型權重、目前階段、故事進度、持有道具篩選台詞
/// - 劇情、對話、小互動、暫停、結算期間自動停止並隱藏所有氣泡
/// </summary>
public class AmbientDialogueManager : MonoBehaviour
{
    [Serializable]
    public class NpcCategoryWeightProfile
    {
        public AmbientNpcType NpcType;
        [Range(0f, 5f)] public float SmokingMumbleWeight = 1f;
        [Range(0f, 5f)] public float SecondhandReactionWeight = 1f;
        [Range(0f, 5f)] public float EasterEggWeight = 1f;
        [Range(0f, 5f)] public float GameHintWeight = 1f;
        [Range(0f, 5f)] public float HealthEducationWeight = 1f;

        public float GetWeight(AmbientCategory category)
        {
            switch (category)
            {
                case AmbientCategory.SmokingMumble: return SmokingMumbleWeight;
                case AmbientCategory.SecondhandReaction: return SecondhandReactionWeight;
                case AmbientCategory.EasterEgg: return EasterEggWeight;
                case AmbientCategory.GameHint: return GameHintWeight;
                case AmbientCategory.HealthEducation: return HealthEducationWeight;
                default: return 1f;
            }
        }
    }

    public static AmbientDialogueManager Instance { get; private set; }

    [Header("資料庫與氣泡 Prefab（C27 合併後拖入）")]
    [Tooltip("台詞資料庫（C27 正式檔做好後直接拖進這格替換即可）")]
    [SerializeField] private AmbientDialogueDatabase _database;

    [Tooltip("C27 的 AmbientDialogueBubble Prefab（留空時自動使用內建暫代頭頂氣泡）")]
    [SerializeField] private GameObject _bubblePrefab;

    [Tooltip("暫代氣泡使用的中文字型")]
    [SerializeField] private TMP_FontAsset _fallbackFont;

    [Header("距離與時間設定（可於 Inspector 調整）")]
    [SerializeField] private float _triggerRadius = 6f;
    [SerializeField] private float _leaveRadius = 8f;
    [SerializeField] private float _renderDistance = 12f;
    [SerializeField] private float _triggerDelayMin = 0.2f;
    [SerializeField] private float _triggerDelayMax = 0.6f;
    [SerializeField] private float _displayDuration = 6f;
    [SerializeField] private float _fadeInSeconds = 0.2f;
    [SerializeField] private float _fadeOutSeconds = 0.3f;
    [SerializeField] private float _cooldownMin = 0f;
    [SerializeField] private float _cooldownMax = 0f;

    [Header("數量上限與防重複")]
    [SerializeField] private int _maxSimultaneous = 3;
    [SerializeField] private int _recentExcludeCount = 2;

    [Header("動態路人自動掛載")]
    [Tooltip("勾選後會自動幫場景中 AmbientPedestrians 動態生成的路人掛上 AmbientDialogue")]
    [SerializeField] private bool _autoAttachToAmbientPedestrians = true;

    [Header("各 NPC 類型的台詞分類權重（GDD 9.3）")]
    [SerializeField] private List<NpcCategoryWeightProfile> _typeWeights = CreateDefaultWeights();

    private readonly HashSet<AmbientDialogue> _activeSpeakers = new HashSet<AmbientDialogue>();
    private readonly Queue<string> _recentIds = new Queue<string>();
    private readonly List<AmbientDialogueEntry> _candidates = new List<AmbientDialogueEntry>();
    private readonly List<float> _candidateWeights = new List<float>();

    private GameManager _subscribedGameManager;
    private PhaseManager _subscribedPhaseManager;
    private Transform _cachedPlayer;
    private bool _pedestriansAttached;

    public GameObject BubblePrefab => _bubblePrefab != null ? _bubblePrefab : Resources.Load<GameObject>("UArtAmbientBubble");
    public TMP_FontAsset FallbackFont => _fallbackFont;
    public float TriggerRadius => _triggerRadius;
    public float LeaveRadius => _leaveRadius;
    public float RenderDistance => _renderDistance;
    public float DisplayDuration => _displayDuration;
    public float FadeInSeconds => _fadeInSeconds;
    public float FadeOutSeconds => _fadeOutSeconds;
    public int ActiveBubbleCount => _activeSpeakers.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        BindEvents();
    }

    private void OnDisable()
    {
        UnbindEvents();
        ForceHideAll();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        BindEvents();
        TryAutoAttachPedestrians();
        if (_activeSpeakers.Count > 0 && !IsAmbientAllowed())
        {
            ForceHideAll();
        }
    }

    private void TryAutoAttachPedestrians()
    {
        if (!_autoAttachToAmbientPedestrians || _pedestriansAttached) return;

        AmbientPedestrians spawner = FindFirstObjectByType<AmbientPedestrians>(FindObjectsInactive.Include);
        if (spawner == null || spawner.transform.childCount == 0) return;

        // A 代改（P10，12/15）：路人不拿菸，不分配 Smoker（吸菸者台詞只給 4 位故事吸菸 NPC）
        AmbientNpcType[] cycle =
        {
            AmbientNpcType.Passerby,
            AmbientNpcType.Quitter,
            AmbientNpcType.Hint,
            AmbientNpcType.Passerby
        };

        int idx = 0;
        int attachedCount = 0;
        foreach (Transform child in spawner.transform)
        {
            if (child == null) continue;
            // 跳過 AmbientPedestrians 底下的隱形走動範圍框（_area）等非路人物件，避免憑空冒出壞掉的氣泡！
            if (!child.name.StartsWith("Pedestrian_", StringComparison.Ordinal)) continue;
            if (child.GetComponentInChildren<Renderer>() == null && child.GetComponent<Collider>() == null) continue;

            AmbientDialogue dlg = child.GetComponent<AmbientDialogue>();
            if (dlg == null)
            {
                dlg = child.gameObject.AddComponent<AmbientDialogue>();
                dlg.NpcType = cycle[idx % cycle.Length];
                dlg.BubbleOffset = new Vector3(0f, BubbleHeightAbove(child), 0f);
            }
            idx++;
            attachedCount++;
        }

        // 必須真的找到已生成的路人後才鎖定，避免在 AmbientPedestrians.Start() 之前就提前結束
        if (attachedCount > 0)
        {
            _pedestriansAttached = true;
        }
    }

    /// <summary>
    /// A 代改（P10）：對話泡泡放在路人頭頂上方 0.3 公尺。
    /// 路人模型的原點在腳底、膠囊路人的原點在身體中間，所以用外觀的實際高度計算，不寫死 1.35。
    /// </summary>
    private static float BubbleHeightAbove(Transform pedestrian)
    {
        Renderer[] renderers = pedestrian.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 1.35f;
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds.max.y - pedestrian.position.y + 0.3f;
    }

    public Transform GetPlayerTransform()
    {
        if (_cachedPlayer == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) _cachedPlayer = pc.transform;
        }
        return _cachedPlayer;
    }

    public float GetRandomTriggerDelay()
    {
        return UnityEngine.Random.Range(_triggerDelayMin, Mathf.Max(_triggerDelayMin, _triggerDelayMax));
    }

    public float GetRandomCooldown()
    {
        return UnityEngine.Random.Range(_cooldownMin, Mathf.Max(_cooldownMin, _cooldownMax));
    }

    /// <summary>目前遊戲狀態是否允許顯示環境對話（劇情、對話、小互動、暫停、結算期間一律禁止）。</summary>
    public bool IsAmbientAllowed()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            if (gm.State != GameState.Playing || gm.IsInterrupted)
            {
                return false;
            }
        }

        PhaseManager pm = PhaseManager.Instance;
        if (pm != null)
        {
            GamePhase phase = pm.CurrentPhase;
            if (phase == GamePhase.Opening || phase == GamePhase.Tutorial || phase == GamePhase.Ending)
            {
                return false;
            }
        }

        MiniGameHost host = MiniGameHost.Instance;
        if (host != null && host.IsPlaying)
        {
            return false;
        }

        return true;
    }

    public bool CanStartNewBubble(AmbientDialogue requester)
    {
        if (requester == null || _database == null || _database.Entries == null || _database.Entries.Count == 0)
            return false;
        if (!IsAmbientAllowed())
            return false;
        if (_activeSpeakers.Contains(requester))
            return false;
        return _activeSpeakers.Count < Mathf.Max(1, _maxSimultaneous);
    }

    public bool TryRequestDialogue(AmbientDialogue requester, AmbientNpcType npcType, out AmbientDialogueEntry selected)
    {
        selected = null;
        if (!CanStartNewBubble(requester)) return false;

        if (!TryPickEntry(npcType, out selected)) return false;

        _activeSpeakers.Add(requester);
        RecordRecent(selected.Id);
        return true;
    }

    public void NotifyBubbleHidden(AmbientDialogue speaker)
    {
        if (speaker != null)
        {
            _activeSpeakers.Remove(speaker);
        }
    }

    public void ForceHideAll()
    {
        if (_activeSpeakers.Count == 0) return;
        var snapshot = new List<AmbientDialogue>(_activeSpeakers);
        _activeSpeakers.Clear();
        for (int i = 0; i < snapshot.Count; i++)
        {
            if (snapshot[i] != null)
            {
                snapshot[i].ForceHide();
            }
        }
    }

    private bool TryPickEntry(AmbientNpcType npcType, out AmbientDialogueEntry picked)
    {
        picked = null;
        if (_database == null || _database.Entries == null || _database.Entries.Count == 0) return false;

        GamePhase currentPhase = PhaseManager.Instance != null ? PhaseManager.Instance.CurrentPhase : GamePhase.Phase1;

        // 第一次先排除最近 2 句重複；若全部都被排除再放寬
        if (CollectCandidates(npcType, currentPhase, excludeRecent: true) == 0)
        {
            CollectCandidates(npcType, currentPhase, excludeRecent: false);
        }

        if (_candidates.Count == 0) return false;

        float totalWeight = 0f;
        for (int i = 0; i < _candidateWeights.Count; i++)
        {
            totalWeight += _candidateWeights[i];
        }

        if (totalWeight <= 0f)
        {
            picked = _candidates[UnityEngine.Random.Range(0, _candidates.Count)];
            return true;
        }

        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float acc = 0f;
        for (int i = 0; i < _candidates.Count; i++)
        {
            acc += _candidateWeights[i];
            if (roll <= acc)
            {
                picked = _candidates[i];
                return true;
            }
        }

        picked = _candidates[_candidates.Count - 1];
        return true;
    }

    private int CollectCandidates(AmbientNpcType npcType, GamePhase currentPhase, bool excludeRecent)
    {
        _candidates.Clear();
        _candidateWeights.Clear();

        for (int i = 0; i < _database.Entries.Count; i++)
        {
            AmbientDialogueEntry e = _database.Entries[i];
            if (e == null || !e.IsEnabled || string.IsNullOrWhiteSpace(e.Text)) continue;
            if (!MatchesNpcType(e, npcType)) continue;
            if (currentPhase < e.MinPhase || currentPhase > e.MaxPhase) continue;
            if (!MatchesQuestRequirement(e)) continue;
            if (!MatchesItemRequirement(e)) continue;
            if (excludeRecent && IsRecent(e.Id)) continue;

            float w = Mathf.Max(0f, e.Weight) * GetCategoryWeight(npcType, e.Category);
            if (w <= 0f) continue;

            _candidates.Add(e);
            _candidateWeights.Add(w);
        }

        return _candidates.Count;
    }

    private static bool MatchesNpcType(AmbientDialogueEntry entry, AmbientNpcType npcType)
    {
        if (entry.AllowedNpcTypes == null || entry.AllowedNpcTypes.Length == 0) return true;
        for (int i = 0; i < entry.AllowedNpcTypes.Length; i++)
        {
            if (entry.AllowedNpcTypes[i] == npcType) return true;
        }
        return false;
    }

    private static bool MatchesQuestRequirement(AmbientDialogueEntry entry)
    {
        if (entry.Quest == AmbientQuestRequirement.Any) return true;

        PhaseManager pm = PhaseManager.Instance;
        if (pm == null) return true;

        switch (entry.Quest)
        {
            case AmbientQuestRequirement.StoryNotStarted:
                return pm.GetStoryState(entry.StoryIndex) == StoryState.NotStarted;

            case AmbientQuestRequirement.StoryCompleted:
                return pm.GetStoryState(entry.StoryIndex) == StoryState.Completed;

            case AmbientQuestRequirement.AnyStoryUnfinished:
                for (int i = 0; i < 3; i++)
                {
                    if (pm.GetStoryState(i) != StoryState.Completed) return true;
                }
                return false;

            default:
                return true;
        }
    }

    private static bool MatchesItemRequirement(AmbientDialogueEntry entry)
    {
        if (entry.Item == AmbientItemRequirement.None) return true;

        Inventory inv = Inventory.Instance;
        if (inv == null) return false;

        switch (entry.Item)
        {
            case AmbientItemRequirement.Any:
                return inv.GetCount(ItemType.NicotinePatch) > 0
                    || inv.GetCount(ItemType.NicotineGum) > 0
                    || inv.GetCount(ItemType.NicotineSpray) > 0;

            case AmbientItemRequirement.Specific:
                return inv.GetCount(entry.RequiredItem) > 0;

            default:
                return true;
        }
    }

    private float GetCategoryWeight(AmbientNpcType npcType, AmbientCategory category)
    {
        if (_typeWeights != null)
        {
            for (int i = 0; i < _typeWeights.Count; i++)
            {
                if (_typeWeights[i] != null && _typeWeights[i].NpcType == npcType)
                {
                    return _typeWeights[i].GetWeight(category);
                }
            }
        }
        return 1f;
    }

    private bool IsRecent(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        foreach (string r in _recentIds)
        {
            if (string.Equals(r, id, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private void RecordRecent(string id)
    {
        if (string.IsNullOrEmpty(id) || _recentExcludeCount <= 0) return;
        _recentIds.Enqueue(id);
        while (_recentIds.Count > _recentExcludeCount)
        {
            _recentIds.Dequeue();
        }
    }

    private void BindEvents()
    {
        if (_subscribedGameManager != GameManager.Instance)
        {
            if (_subscribedGameManager != null) _subscribedGameManager.OnInterruptChanged -= HandleInterruptChanged;
            _subscribedGameManager = GameManager.Instance;
            if (_subscribedGameManager != null) _subscribedGameManager.OnInterruptChanged += HandleInterruptChanged;
        }

        if (_subscribedPhaseManager != PhaseManager.Instance)
        {
            if (_subscribedPhaseManager != null)
            {
                _subscribedPhaseManager.OnPhaseChanged -= HandlePhaseChanged;
                _subscribedPhaseManager.OnStoryStateChanged -= HandleStoryStateChanged;
            }
            _subscribedPhaseManager = PhaseManager.Instance;
            if (_subscribedPhaseManager != null)
            {
                _subscribedPhaseManager.OnPhaseChanged += HandlePhaseChanged;
                _subscribedPhaseManager.OnStoryStateChanged += HandleStoryStateChanged;
            }
        }
    }

    private void UnbindEvents()
    {
        if (_subscribedGameManager != null)
        {
            _subscribedGameManager.OnInterruptChanged -= HandleInterruptChanged;
            _subscribedGameManager = null;
        }
        if (_subscribedPhaseManager != null)
        {
            _subscribedPhaseManager.OnPhaseChanged -= HandlePhaseChanged;
            _subscribedPhaseManager.OnStoryStateChanged -= HandleStoryStateChanged;
            _subscribedPhaseManager = null;
        }
    }

    private void HandleInterruptChanged(bool interrupted)
    {
        if (interrupted)
        {
            ForceHideAll();
        }
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (!IsAmbientAllowed())
        {
            ForceHideAll();
        }
    }

    private void HandleStoryStateChanged(int storyIndex, StoryState state)
    {
        if (state == StoryState.InProgress)
        {
            ForceHideAll();
        }
    }

    private static List<NpcCategoryWeightProfile> CreateDefaultWeights()
    {
        return new List<NpcCategoryWeightProfile>
        {
            new NpcCategoryWeightProfile
            {
                NpcType = AmbientNpcType.Smoker,
                SmokingMumbleWeight = 0.50f,
                SecondhandReactionWeight = 0.00f,
                EasterEggWeight = 0.30f,
                GameHintWeight = 0.05f,
                HealthEducationWeight = 0.15f
            },
            new NpcCategoryWeightProfile
            {
                NpcType = AmbientNpcType.Passerby,
                SmokingMumbleWeight = 0.00f,
                SecondhandReactionWeight = 0.35f,
                EasterEggWeight = 0.45f,
                GameHintWeight = 0.10f,
                HealthEducationWeight = 0.10f
            },
            new NpcCategoryWeightProfile
            {
                NpcType = AmbientNpcType.Quitter,
                SmokingMumbleWeight = 0.30f,
                SecondhandReactionWeight = 0.10f,
                EasterEggWeight = 0.20f,
                GameHintWeight = 0.10f,
                HealthEducationWeight = 0.30f
            },
            new NpcCategoryWeightProfile
            {
                NpcType = AmbientNpcType.Hint,
                SmokingMumbleWeight = 0.00f,
                SecondhandReactionWeight = 0.10f,
                EasterEggWeight = 0.20f,
                GameHintWeight = 0.60f,
                HealthEducationWeight = 0.10f
            }
        };
    }
}
