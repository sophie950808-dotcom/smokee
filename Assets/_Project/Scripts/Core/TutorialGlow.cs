using UnityEngine;

/// <summary>
/// V07 新手教學目標發光（A，掛在 Prefabs/Tutorial/TutorialMarker.prefab 的根物件上；由選單加上）。
/// TutorialManager 會把這個標記放到目前的目標（第 2 步：發光位置；第 3、4 步：教學菸怪）並開關它，
/// 這裡依目前步驟調整發光的大小，並把光圈貼在地面：
/// - 第 2 步「走到發光位置」：光圈直徑 3 公尺（= 判定半徑 1.5 公尺）
/// - 第 3 步「走到小菸怪旁邊」：光圈直徑 6 公尺（= 判定半徑 3 公尺），圍住菸怪附近的範圍
/// - 第 4 步「左鍵消滅菸怪」：小光圈貼著菸怪、光點往上飄，讓菸怪看起來在發光
/// 只多一個發光物件，不改目標物件（B 的菸怪、場景物件）的材質（A28 的受擊閃白會改菸怪材質的自發光，兩個不能打架）。
/// 標記被關掉（換步驟、教學結束）時發光立刻消失。使用一般遊戲時間：暫停時停住。
/// </summary>
[DisallowMultipleComponent]
public class TutorialGlow : MonoBehaviour
{
    [Tooltip("發光特效（標記底下的 FX_TutorialGlow）")]
    [SerializeField] private PurifyFx _glow;

    [Header("各步驟的大小倍率（1 = 直徑 3 公尺）")]
    [Tooltip("第 2 步：走到發光位置")]
    [SerializeField] private float _moveScale = 1f;

    [Tooltip("第 3 步：走到小菸怪旁邊（2 = 直徑 6 公尺）")]
    [SerializeField] private float _approachScale = 2f;

    [Tooltip("第 4 步：左鍵消滅菸怪")]
    [SerializeField] private float _attackScale = 0.5f;

    [Header("貼地")]
    [Tooltip("從標記往下找地面的最遠距離（公尺）。找不到地面就留在標記的高度")]
    [SerializeField] private float _groundSearchDistance = 4f;

    private TutorialManager _tutorial;
    private Transform _player;
    private TutorialStep _playedStep = TutorialStep.Done;
    private readonly RaycastHit[] _hits = new RaycastHit[8];

    private void Awake()
    {
        if (_glow == null)
        {
            _glow = GetComponentInChildren<PurifyFx>(true);
        }

        PlayerController player = FindFirstObjectByType<PlayerController>();
        _player = player != null ? player.transform : null;

        if (_glow != null)
        {
            // 有人監聽 OnFinished 時 PurifyFx 不會刪掉自己（標記會重複開關，發光物件要留著）
            _glow.OnFinished += _ => { };

            // 跟著會移動的菸怪：粒子用自己的座標，標記移動時發光一起移動
            foreach (ParticleSystem ps in _glow.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
            }
        }
    }

    private void OnEnable()
    {
        _tutorial = TutorialManager.Instance;
        if (_tutorial != null)
        {
            _tutorial.OnStepChanged += HandleStepChanged;
        }
        _playedStep = TutorialStep.Done;
        Refresh();
    }

    private void OnDisable()
    {
        if (_tutorial != null)
        {
            _tutorial.OnStepChanged -= HandleStepChanged;
        }
        if (_glow != null)
        {
            _glow.StopImmediately();
        }
    }

    private void HandleStepChanged(TutorialStep step)
    {
        Refresh();
    }

    private void LateUpdate()
    {
        if (_glow == null)
        {
            return;
        }

        // 光圈貼在地面（菸怪的中心可能在半空中）
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        float y = transform.position.y;
        Transform monster = _tutorial != null && _tutorial.TutorialMonster != null ? _tutorial.TutorialMonster.transform : null;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, _groundSearchDistance + 0.5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Transform t = _hits[i].collider.transform;
            if (monster != null && t.IsChildOf(monster))
            {
                continue;
            }
            if (t.IsChildOf(transform) || (_player != null && t.IsChildOf(_player)))
            {
                continue;
            }
            if (_hits[i].distance < best)
            {
                best = _hits[i].distance;
                y = _hits[i].point.y;
            }
        }

        Vector3 p = transform.position;
        _glow.transform.position = new Vector3(p.x, y, p.z);
        _glow.transform.rotation = Quaternion.identity;

        if (_tutorial != null && _tutorial.CurrentStep != _playedStep)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (_glow == null || !isActiveAndEnabled)
        {
            return;
        }

        TutorialStep step = _tutorial != null ? _tutorial.CurrentStep : TutorialStep.Move;
        float scale;
        switch (step)
        {
            // 2026-12-22：接受路線（教學還沒開始）也借用這個標記，指出車庫外的方向
            case TutorialStep.None:
            case TutorialStep.Move: scale = _moveScale; break;
            case TutorialStep.ApproachMonster: scale = _approachScale; break;
            case TutorialStep.Attack: scale = _attackScale; break;
            default: _glow.StopImmediately(); _playedStep = step; return;
        }

        if (step == _playedStep && _glow.IsPlaying)
        {
            return;
        }

        _playedStep = step;
        _glow.gameObject.SetActive(true);
        _glow.Play(scale);
    }
}
