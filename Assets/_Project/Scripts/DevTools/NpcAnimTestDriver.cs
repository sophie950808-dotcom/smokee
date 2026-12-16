using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// （ANI05，只給 TestScene_A_NpcAnim 用）用按鍵測試 NpcAnimationDriver：吸菸、丟菸、遞菸、走跑、ANI06 通用欄位。
/// 不使用任何遊戲系統（GameManager、PlayerController…），由選單 Tools/Smokee/A - ANI05 3 自動放進測試場景。
/// </summary>
public class NpcAnimTestDriver : MonoBehaviour
{
    [Header("測試對象（選單 3 自動填）")]
    [Tooltip("第 1 位 = 遞菸的人（P02 開場朋友），第 2 位 = 走跑測試的人（P04 爸爸）")]
    [SerializeField] private NpcAnimationDriver[] _npcs;

    [Tooltip("遞菸的對象（P01）")]
    [SerializeField] private Transform _offerTarget;

    [Tooltip("測試 ANI06 通用欄位用的動畫（素材包的 Greeting）")]
    [SerializeField] private AnimationClip _testActionClip;

    [Header("走跑測試")]
    [Tooltip("繞圈半徑（公尺）")]
    [SerializeField] private float _circleRadius = 2.5f;
    [Tooltip("走路速度（公尺／秒，和 B 的 NPC 走開速度差不多）")]
    [SerializeField] private float _walkSpeed = 1.3f;
    [Tooltip("跑步速度（公尺／秒）")]
    [SerializeField] private float _runSpeed = 4f;

    private float _moveSpeed;
    private Vector3 _circleCenter;
    private float _circleAngle;
    private bool _hasCenter;
    private bool _cigarettesHidden;
    private readonly Dictionary<NpcAnimationDriver, float> _exhaleTimes = new Dictionary<NpcAnimationDriver, float>();
    private string _lastAction = "（還沒按）";

    private void OnEnable()
    {
        if (_npcs == null) return;
        foreach (NpcAnimationDriver npc in _npcs)
        {
            if (npc != null) npc.OnExhale += HandleExhale;
        }
    }

    private void OnDisable()
    {
        if (_npcs == null) return;
        foreach (NpcAnimationDriver npc in _npcs)
        {
            if (npc != null) npc.OnExhale -= HandleExhale;
        }
    }

    private void HandleExhale(NpcAnimationDriver npc)
    {
        _exhaleTimes[npc] = Time.time;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || _npcs == null || _npcs.Length == 0)
        {
            return;
        }
        NpcAnimationDriver offerer = _npcs[0];
        NpcAnimationDriver walker = _npcs.Length > 1 ? _npcs[1] : _npcs[0];

        if (keyboard.digit1Key.wasPressedThisFrame)
        {
            ForAll(n => n.StartSmoking());
            _lastAction = "1 全部開始吸菸";
        }
        if (keyboard.digit2Key.wasPressedThisFrame)
        {
            ForAll(n => n.StopSmoking(NpcAnimationDriver.CigaretteEnd.Drop));
            _lastAction = "2 全部停止吸菸、香菸掉到地上";
        }
        if (keyboard.digit3Key.wasPressedThisFrame && offerer != null)
        {
            offerer.OfferCigarette(_offerTarget);
            _lastAction = "3 P02 遞菸給 P01";
        }
        if (keyboard.digit4Key.wasPressedThisFrame && offerer != null)
        {
            bool keepSmoking = !keyboard.shiftKey.isPressed;
            offerer.EndOffer(keepSmoking);
            _lastAction = keepSmoking ? "4 收手、接著吸菸" : "Shift+4 收手、只拿著菸";
        }
        if (keyboard.digit5Key.wasPressedThisFrame)
        {
            _moveSpeed = Mathf.Approximately(_moveSpeed, _walkSpeed) ? 0f : _walkSpeed;
            _lastAction = _moveSpeed > 0f ? "5 爸爸繞圈走" : "5 停下";
        }
        if (keyboard.digit6Key.wasPressedThisFrame)
        {
            _moveSpeed = Mathf.Approximately(_moveSpeed, _runSpeed) ? 0f : _runSpeed;
            _lastAction = _moveSpeed > 0f ? "6 爸爸繞圈跑" : "6 停下";
        }
        if (keyboard.digit7Key.wasPressedThisFrame)
        {
            ForAll(n => n.PlayAction(_testActionClip, false, () => Debug.Log("[NpcAnimTest] " + n.name + " 的 ANI06 測試動作播完", n)));
            _lastAction = "7 全部播 Greeting（ANI06 通用欄位）";
        }
        if (keyboard.hKey.wasPressedThisFrame)
        {
            _cigarettesHidden = !_cigarettesHidden;
            bool visible = !_cigarettesHidden;
            ForAll(n => n.SetCigaretteVisible(visible));
            _lastAction = _cigarettesHidden ? "H 藏起香菸" : "H 顯示香菸";
        }
        if (keyboard.rKey.wasPressedThisFrame)
        {
            ForAll(n => n.DevRespawnCigarette());
            _lastAction = "R 補一支新香菸";
        }

        MoveWalker(walker);
    }

    private void MoveWalker(NpcAnimationDriver walker)
    {
        if (walker == null || _moveSpeed <= 0f)
        {
            return;
        }
        Transform t = walker.transform;
        if (!_hasCenter)
        {
            _circleCenter = t.position - new Vector3(_circleRadius, 0f, 0f);
            _circleAngle = 0f;
            _hasCenter = true;
        }
        _circleAngle += _moveSpeed / _circleRadius * Time.deltaTime;
        Vector3 offset = new Vector3(Mathf.Cos(_circleAngle), 0f, Mathf.Sin(_circleAngle)) * _circleRadius;
        Vector3 tangent = new Vector3(-Mathf.Sin(_circleAngle), 0f, Mathf.Cos(_circleAngle));
        t.position = _circleCenter + offset;
        t.rotation = Quaternion.LookRotation(tangent);
    }

    private void ForAll(System.Action<NpcAnimationDriver> action)
    {
        foreach (NpcAnimationDriver npc in _npcs)
        {
            if (npc != null) action(npc);
        }
    }

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 460, 400), GUI.skin.box);
        GUILayout.Label("ANI05 NPC 動畫測試");
        GUILayout.Label("1 全部吸菸　2 全部停止＋香菸掉地上　H 藏／顯示香菸　R 補香菸");
        GUILayout.Label("3 P02 遞菸給 P01　4 收手接著吸　Shift+4 收手不吸");
        GUILayout.Label("5 爸爸繞圈走（再按停）　6 繞圈跑　7 全部播 Greeting（ANI06 欄位）");
        GUILayout.Label("最後一個操作：" + _lastAction);
        if (_npcs != null)
        {
            foreach (NpcAnimationDriver npc in _npcs)
            {
                if (npc == null) continue;
                GUILayout.Label($"{npc.name}：{(npc.IsReady ? "" : "【沒有模型／Controller】")}"
                                + $"吸菸={npc.IsSmoking} 遞菸={npc.IsOffering} 有香菸={npc.HasCigarette}");
            }
        }
        GUILayout.EndArea();

        // 吐煙的那一刻在嘴邊顯示「吐煙」0.6 秒（確認時間點）
        Camera cam = Camera.main;
        if (cam == null) return;
        foreach (KeyValuePair<NpcAnimationDriver, float> pair in _exhaleTimes)
        {
            if (pair.Key == null || Time.time - pair.Value > 0.6f) continue;
            Transform mouth = pair.Key.MouthPoint != null ? pair.Key.MouthPoint : pair.Key.transform;
            Vector3 screen = cam.WorldToScreenPoint(mouth.position);
            if (screen.z <= 0f) continue;
            GUI.Label(new Rect(screen.x - 20f, Screen.height - screen.y - 30f, 80f, 24f), "吐煙");
        }
    }
}
