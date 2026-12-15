using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// （ANI07–09，只給 TestScene_A_NpcAttack 用）用按鍵測試開場路人動手：J 老奶奶揮拐杖、K 小朋友丟棒棒糖、L 媽媽揮衣架。
/// 關鍵時間點（命中、放手、棒棒糖打到、播完）印在 Console 與畫面上，並在代表玩家的膠囊上閃一下。
/// 不使用任何遊戲系統（GameManager、PlayerController…），由選單 Tools/Smokee/A - ANI07-09 3 自動放進測試場景。
/// </summary>
public class NpcAttackTestDriver : MonoBehaviour
{
    [Header("測試對象（選單 3 自動填）")]
    [SerializeField] private NpcAnimationDriver _grandma;
    [SerializeField] private NpcAnimationDriver _kid;
    [SerializeField] private NpcAnimationDriver _mom;
    [Tooltip("代表玩家的物件（動手的對象）")]
    [SerializeField] private Transform _target;

    [Header("對象被打到時閃的顏色")]
    [SerializeField] private Color _hitColor = new Color(1f, 0.35f, 0.35f);
    [SerializeField] private float _hitFlashSeconds = 0.2f;

    private readonly Dictionary<NpcAnimationDriver, float> _startTimes = new Dictionary<NpcAnimationDriver, float>();
    private readonly List<string> _log = new List<string>();
    private Renderer _targetRenderer;
    private Color _targetColor;
    private float _flashTimer;

    private void OnEnable()
    {
        foreach (NpcAnimationDriver npc in All())
        {
            npc.OnAttackMoment += HandleMoment;
        }
    }

    private void OnDisable()
    {
        foreach (NpcAnimationDriver npc in All())
        {
            npc.OnAttackMoment -= HandleMoment;
        }
    }

    private void Start()
    {
        if (_target != null)
        {
            _targetRenderer = _target.GetComponentInChildren<Renderer>();
            if (_targetRenderer != null)
            {
                _targetColor = _targetRenderer.material.color;
            }
        }
    }

    private IEnumerable<NpcAnimationDriver> All()
    {
        if (_grandma != null) yield return _grandma;
        if (_kid != null) yield return _kid;
        if (_mom != null) yield return _mom;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.jKey.wasPressedThisFrame) Play(_grandma, "老奶奶", d => d.SwingCane(_target, () => Flash()));
            if (keyboard.kKey.wasPressedThisFrame) Play(_kid, "小朋友", d => d.ThrowLollipop(_target, () => Flash()));
            if (keyboard.lKey.wasPressedThisFrame) Play(_mom, "媽媽", d => d.SwingHanger(_target, () => Flash()));
            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                Play(_grandma, "老奶奶", d => d.SwingCane(_target, () => Flash()));
                Play(_kid, "小朋友", d => d.ThrowLollipop(_target, () => Flash()));
                Play(_mom, "媽媽", d => d.SwingHanger(_target, () => Flash()));
            }
            if (keyboard.rKey.wasPressedThisFrame)
            {
                foreach (NpcAnimationDriver npc in All()) npc.ResetAttackProp();
                AddLog("R：道具重新拿在手上、清掉地上的棒棒糖");
            }
        }

        if (_flashTimer > 0f)
        {
            _flashTimer -= Time.deltaTime;
            if (_flashTimer <= 0f && _targetRenderer != null)
            {
                _targetRenderer.material.color = _targetColor;
            }
        }
    }

    private void Play(NpcAnimationDriver npc, string label, System.Func<NpcAnimationDriver, bool> action)
    {
        if (npc == null)
        {
            AddLog(label + "：場景裡沒有這位 NPC");
            return;
        }
        _startTimes[npc] = Time.time;
        bool played = action(npc);
        AddLog(label + (played ? "：開始動手" : "：沒有播（沒有模型／Controller，或正在動手）"));
    }

    private void HandleMoment(NpcAnimationDriver npc, NpcAttackMoment moment)
    {
        float elapsed = _startTimes.TryGetValue(npc, out float start) ? Time.time - start : 0f;
        string message = $"{npc.name}　{MomentName(moment)}　{elapsed:0.00} 秒";
        Debug.Log("[NpcAttackTest] " + message, npc);
        AddLog(message);
    }

    private static string MomentName(NpcAttackMoment moment)
    {
        switch (moment)
        {
            case NpcAttackMoment.Impact: return "命中 Impact";
            case NpcAttackMoment.Release: return "放手 Release";
            case NpcAttackMoment.ProjectileHit: return "棒棒糖打到 ProjectileHit";
            default: return "播完 Finished";
        }
    }

    private void Flash()
    {
        if (_targetRenderer == null) return;
        _targetRenderer.material.color = _hitColor;
        _flashTimer = _hitFlashSeconds;
    }

    private void AddLog(string line)
    {
        _log.Add(line);
        if (_log.Count > 8) _log.RemoveAt(0);
    }

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 480, 420), GUI.skin.box);
        GUILayout.Label("ANI07–09 開場路人動手測試");
        GUILayout.Label("J 老奶奶揮拐杖　K 小朋友丟棒棒糖　L 媽媽揮衣架　Space 三個一起　R 道具拿回手上");
        foreach (NpcAnimationDriver npc in All())
        {
            GUILayout.Label($"{npc.name}：{(npc.CanAttack ? "" : "【不能動手：沒有模型／Controller／道具】")}"
                            + $"方式={npc.AttackKind}　動手中={npc.IsAttacking}　距離建議={npc.AttackDistance:0.0} m");
        }
        GUILayout.Label("場上的棒棒糖：" + FindObjectsByType<ThrownProp>(FindObjectsSortMode.None).Length + " 支（落地 5 秒後應該消失）");
        GUILayout.Space(6);
        foreach (string line in _log)
        {
            GUILayout.Label(line);
        }
        GUILayout.EndArea();
    }
}
