using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 序章與車庫第一幕控制器（任務 B18，企劃書 3.0 §3.1、§13.4，INTERFACES 第 24、31 節）。
/// 流程：
/// 1. 若 Phase3Checkpoint.IsRetryPending 為 true → 直接跳過（從第三階段重試不播序章）。
/// 2. 若 RouteManager.HasSeenPrologue 為 true → 直接跳到接受／拒絕選擇（重新選擇不重播序章）。
/// 3. 首次進入：灰色城市鏡頭＋三行旁白 → 車庫第一幕（只能轉滑鼠看四周與左鍵推進朋友 5 句對話）
///    → 呼叫 RouteManager.MarkPrologueSeen() → 顯示接受／拒絕選項。
///
/// 自動相容 C18：
/// - 若場景已存在 C18 的 NarrationUI／ChoiceUI，自動呼叫它們。
/// - 若 C18 尚未合併，旁白自動退回使用現有的 DialogueUI。
/// - （A21，A 代改）接受／拒絕選項只用 C 的 ChoiceUI；C2OpeningDialog 備援已移除（C2OpeningDialog 由 A21 刪除）。
/// </summary>
[DefaultExecutionOrder(-200)]
public class PrologueSequence : MonoBehaviour
{
    private const string LockKey = "Prologue";

    private static readonly PlayerAction[] Act1LockedActions =
    {
        PlayerAction.Move,
        PlayerAction.Jump,
        PlayerAction.Run,
        PlayerAction.Attack,
        PlayerAction.Interact,
        PlayerAction.UseItem,
        PlayerAction.ViewToggle,
    };

    [Serializable]
    public class PrologueCameraShot
    {
        [Tooltip("（選填）這顆鏡頭的起點（空物件，用 Ctrl+Shift+F 對齊畫面）。若留空但有填 Look At Target，會自動在該 NPC 前方產生特寫鏡頭")]
        public Transform startPoint;

        [Tooltip("（選填）這顆鏡頭要緩慢移動過去的終點；留空則會自動緩慢推鏡／橫移")]
        public Transform endPoint;

        [Tooltip("（選填）這顆鏡頭要特寫注視的目標（直接拖任何 NPC 進來就會自動特寫他！）")]
        public Transform lookAtTarget;

        [Tooltip("若只填 Look At Target（沒設 Start Point），鏡頭距離目標的公尺數")]
        public float closeUpDistance = 2.6f;

        [Tooltip("鏡頭平滑移動秒數（有設 End Point 時使用）")]
        public float panDuration = 6f;

        [Tooltip("沒設 End Point 時的自動緩慢運鏡速度（公尺／秒，0 = 定點）")]
        public float autoDriftSpeed = 0.45f;
    }

    [Header("序章灰色城市鏡頭（支援多顆切鏡＋NPC 特寫＋緩慢運鏡）")]
    [Tooltip("每行旁白對應一顆鏡頭（第 1 行切第 0 顆、第 2 行切第 1 顆…）。直接拖 NPC 進 Look At Target 就會自動特寫運鏡！")]
    [SerializeField] private PrologueCameraShot[] _prologueShots;

    [Tooltip("（舊欄位保留相容）若上方 Prologue Shots 留空，會使用這顆鏡頭並自動緩慢移動")]
    [SerializeField] private Transform _prologueCameraPoint;

    [Tooltip("（選填）若上方 Prologue Shots 留空且有指定此點，鏡頭會從起點緩慢移動到此點")]
    [SerializeField] private Transform _prologueCameraEndPoint;

    [Tooltip("若有指定鏡頭終點，緩慢移動的秒數")]
    [SerializeField] private float _cameraPanDuration = 8f;

    [Tooltip("序章灰色城市畫面的飽和度（-100 = 完全黑白，-80 = 灰暗城市感）")]
    [Range(-100f, 0f)]
    [SerializeField] private float _greyCitySaturation = -80f;

    [Header("序章三行旁白（待團隊定稿後可直接修改文字）")]
    [SerializeField]
    [TextArea(2, 4)]
    private string[] _prologueLines = new string[]
    {
        "這座城市的空氣，不知從什麼時候開始總是灰濛濛的。",
        "街角、騎樓、巷口……無形的煙霧悄悄飄進了每個人的日常。",
        "今天，你收到老朋友的訊息，來到了那間熟悉的死巷車庫。"
    };

    [Header("車庫第一幕佈景與巷子路人（可選，確保第一幕時顯示）")]
    [Tooltip("車庫佈景父物件（合照、舊吉他、面試通知、滿的菸灰缸）")]
    [SerializeField] private GameObject _garagePropsRoot;

    [Tooltip("巷子裡的三位路人（曬衣奶奶、跑過的小朋友、下班的媽媽），第一幕開始時會確保顯示")]
    [SerializeField] private GameObject[] _alleyPassersby;

    [Header("車庫第一幕對話（企劃書 3.0 §3.1）")]
    [Tooltip("（選填）若 C25 已建立第一幕台詞 ScriptableObject，直接拖進這裡；留空則用下方預設台詞")]
    [SerializeField] private DialogueData _act1DialogueData;

    [Tooltip("第一幕朋友的頭像（留空 = DialogueUI 預設灰色方塊）")]
    [SerializeField] private Sprite _friendPortrait;

    [SerializeField] private string _friendSpeakerName = "朋友";

    [SerializeField]
    [TextArea(2, 3)]
    private string[] _act1DefaultLines = new string[]
    {
        "你終於來了。",
        "這禮拜第五間了，又說『再通知』。再通知個頭啦。",
        "我最近才開始抽的……說也奇怪，抽一口，腦袋就安靜一點。",
        "我們從國中就在這個車庫混了，你最懂我。",
        "壓力大啦。來一根？就一根。"
    };

    [Header("選項設定")]
    [Tooltip("傳給 ChoiceUI 的提問文字（可留空）")]
    [SerializeField] private string _choicePrompt = "朋友遞出一根菸，你要……";

    [SerializeField] private string _acceptOptionText = "接受香菸";
    [SerializeField] private string _refuseOptionText = "拒絕香菸";

    [Header("場景引用（留空會自動尋找）")]
    [SerializeField] private PlayerController _playerController;
    [Tooltip("若場景完全沒有 DialogueUI／NarrationUI 時，每行旁白自動等待秒數")]
    [SerializeField] private float _fallbackLineSeconds = 2.5f;

    // 執行期狀態
    private Volume _greyVolume;
    private VolumeProfile _greyProfile;
    private GameObject _cameraRig;
    private bool _isInterrupting;
    private bool _hasControlLock;
    private bool _hasActionLocks;
    private bool _routeChosen;
    private Coroutine _panCoroutine;

    private bool _preEnteredGreyCity;

    private void Awake()
    {
        if (_playerController == null)
        {
            _playerController = FindFirstObjectByType<PlayerController>();
        }

        // 在第 0 幀渲染前就立刻把攝影機切到序章灰城鏡頭，徹底消除遊戲一開始閃一秒車庫畫面的問題！
        if (!Phase3Checkpoint.IsRetryPending && !RouteManager.HasSeenPrologue)
        {
            EnterGreyCityView();
            if (_cameraRig != null && Camera.main != null)
            {
                Camera.main.transform.SetPositionAndRotation(_cameraRig.transform.position, _cameraRig.transform.rotation);
            }
            _preEnteredGreyCity = true;
        }
    }

    private void Start()
    {
        if (_playerController == null)
        {
            _playerController = FindFirstObjectByType<PlayerController>();
        }

        // 從第三階段重新挑戰時，完全不播序章也不顯示開場選擇
        if (Phase3Checkpoint.IsRetryPending)
        {
            return;
        }

        if (RouteManager.Instance != null)
        {
            RouteManager.Instance.OnRouteChosen += HandleRouteChosen;
            RouteManager.Instance.OnOpeningFinished += HandleOpeningFinished;
        }
        else
        {
            Debug.LogWarning("[PrologueSequence] 場景中找不到 RouteManager，無法正常銜接開場流程。", this);
        }

        StartCoroutine(RunPrologueFlow());
    }

    private void OnDestroy()
    {
        if (RouteManager.Instance != null)
        {
            RouteManager.Instance.OnRouteChosen -= HandleRouteChosen;
            RouteManager.Instance.OnOpeningFinished -= HandleOpeningFinished;
        }

        StopCameraPan();
        DestroyGreyVolume();
        ReleaseCameraOverride();
        SetAct1LookOnlyLocks(false);
        SetPrologueControlLock(false);
        SetPrologueInterrupt(false);
    }

    private IEnumerator RunPrologueFlow()
    {
        // 等一個 frame，確保 RouteManager.Start() 與各 UI 的 Awake／Start 都已完成
        yield return null;

        // 確認車庫佈景與巷子三位路人都處於顯示狀態
        EnsureScenePropsVisible();

        // 若已看過序章（接受路線暈倒重載、或暫停／結算按重新開始），直接跳到選項
        if (RouteManager.HasSeenPrologue)
        {
            SetPrologueInterrupt(true);
            if (_playerController != null)
            {
                _playerController.SetControlEnabled(false);
            }
            ShowOpeningChoice();
            yield break;
        }

        // ── 第一階段：序章灰色城市鏡頭＋三行旁白 ──
        SetPrologueInterrupt(true);
        SetPrologueControlLock(true);
        UStageAudio.Mood("Comfortable Mystery");
        if (!_preEnteredGreyCity)
        {
            EnterGreyCityView();
        }
        else if (_playerController != null && _cameraRig != null)
        {
            _playerController.SetCameraOverride(_cameraRig.transform);
        }

        yield return PlayPrologueNarration();

        // ── 第二階段：切回車庫第一幕（只能轉滑鼠看四周＋左鍵推進對話）──
        UStageAudio.Mood(null);
        ExitGreyCityView();
        EnterAct1LookOnlyMode();

        yield return PlayAct1Dialogue();

        // ── 第三階段：標記已看過序章 → 跳出接受／拒絕選擇 ──
        RouteManager.MarkPrologueSeen();
        ExitAct1LookOnlyMode();

        // 鎖回玩家操作以解鎖游標，讓玩家能點擊選項
        if (_playerController != null)
        {
            _playerController.SetControlEnabled(false);
        }

        ShowOpeningChoice();
    }

    private void EnsureScenePropsVisible()
    {
        if (_garagePropsRoot != null && !_garagePropsRoot.activeSelf)
        {
            _garagePropsRoot.SetActive(true);
        }

        if (_alleyPassersby != null)
        {
            for (int i = 0; i < _alleyPassersby.Length; i++)
            {
                if (_alleyPassersby[i] != null && !_alleyPassersby[i].activeSelf)
                {
                    _alleyPassersby[i].SetActive(true);
                }
            }
        }
    }

    // ─────────────────────────── 灰色城市鏡頭與多顆切鏡運鏡 ───────────────────────────

    private void EnterGreyCityView()
    {
        CreateGreyVolume();
        SwitchToPrologueShot(0);
    }

    private void SwitchToPrologueShot(int lineIndex)
    {
        if (_playerController == null) return;

        StopCameraPan();

        PrologueCameraShot shot = GetShotForLine(lineIndex);
        if (shot == null) return;

        _cameraRig = new GameObject($"PrologueCameraRig_Shot{lineIndex}");
        ComputeInitialShotPose(shot, out Vector3 initPos, out Quaternion initRot);
        _cameraRig.transform.SetPositionAndRotation(initPos, initRot);
        if (_playerController != null) _playerController.SetCameraOverride(_cameraRig.transform);
        if (Camera.main != null) Camera.main.transform.SetPositionAndRotation(initPos, initRot);
        _panCoroutine = StartCoroutine(AnimateCameraShotRoutine(shot));
    }

    private static void ComputeInitialShotPose(PrologueCameraShot shot, out Vector3 startPos, out Quaternion startRot)
    {
        Vector3 lookPoint = shot.lookAtTarget != null ? shot.lookAtTarget.position + Vector3.up * 1.25f : Vector3.zero;
        bool hasLookTarget = shot.lookAtTarget != null;

        if (shot.startPoint != null)
        {
            startPos = shot.startPoint.position;
            startRot = hasLookTarget
                ? Quaternion.LookRotation(lookPoint - startPos)
                : shot.startPoint.rotation;
        }
        else if (hasLookTarget)
        {
            Vector3 npcForward = shot.lookAtTarget.forward;
            npcForward.y = 0f;
            if (npcForward.sqrMagnitude < 0.001f) npcForward = Vector3.forward;
            npcForward.Normalize();
            Vector3 npcRight = Vector3.Cross(Vector3.up, npcForward).normalized;

            float dist = Mathf.Max(1.2f, shot.closeUpDistance);
            startPos = shot.lookAtTarget.position + npcForward * dist + npcRight * 0.6f + Vector3.up * 1.45f;
            startRot = Quaternion.LookRotation(lookPoint - startPos);
        }
        else
        {
            startPos = Vector3.zero;
            startRot = Quaternion.identity;
        }
    }

    private PrologueCameraShot GetShotForLine(int lineIndex)
    {
        if (_prologueShots != null && _prologueShots.Length > 0)
        {
            int idx = Mathf.Clamp(lineIndex, 0, _prologueShots.Length - 1);
            PrologueCameraShot s = _prologueShots[idx];
            if (s != null && (s.startPoint != null || s.lookAtTarget != null))
            {
                return s;
            }
        }

        // 若沒設定 PrologueShots，退回使用單一 _prologueCameraPoint（一樣會緩慢運鏡）
        if (_prologueCameraPoint != null)
        {
            return new PrologueCameraShot
            {
                startPoint = _prologueCameraPoint,
                endPoint = _prologueCameraEndPoint,
                panDuration = _cameraPanDuration,
                autoDriftSpeed = 0.45f
            };
        }

        return null;
    }

    private IEnumerator AnimateCameraShotRoutine(PrologueCameraShot shot)
    {
        if (_cameraRig == null) yield break;

        Vector3 startPos;
        Quaternion startRot;
        Vector3 lookPoint = Vector3.zero;
        bool hasLookTarget = shot.lookAtTarget != null;

        if (hasLookTarget)
        {
            lookPoint = shot.lookAtTarget.position + Vector3.up * 1.25f;
        }

        if (shot.startPoint != null)
        {
            startPos = shot.startPoint.position;
            startRot = hasLookTarget
                ? Quaternion.LookRotation(lookPoint - startPos)
                : shot.startPoint.rotation;
        }
        else
        {
            // 只填 LookAtTarget（例如直接拖一個 NPC 進來）：自動在 NPC 前方偏右起拍，緩慢橫移特寫
            Vector3 npcForward = shot.lookAtTarget.forward;
            npcForward.y = 0f;
            if (npcForward.sqrMagnitude < 0.001f) npcForward = Vector3.forward;
            npcForward.Normalize();
            Vector3 npcRight = Vector3.Cross(Vector3.up, npcForward).normalized;

            float dist = Mathf.Max(1.2f, shot.closeUpDistance);
            startPos = shot.lookAtTarget.position + npcForward * dist + npcRight * 0.6f + Vector3.up * 1.45f;
            startRot = Quaternion.LookRotation(lookPoint - startPos);
        }

        _cameraRig.transform.SetPositionAndRotation(startPos, startRot);

        float elapsed = 0f;
        if (shot.endPoint != null && shot.panDuration > 0.1f)
        {
            while (_cameraRig != null && shot.endPoint != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / shot.panDuration));
                Vector3 pos = Vector3.Lerp(startPos, shot.endPoint.position, t);
                _cameraRig.transform.position = pos;

                if (hasLookTarget && shot.lookAtTarget != null)
                {
                    _cameraRig.transform.LookAt(shot.lookAtTarget.position + Vector3.up * 1.25f);
                }
                else
                {
                    _cameraRig.transform.rotation = Quaternion.Slerp(startRot, shot.endPoint.rotation, t);
                }
                yield return null;
            }
        }
        else if (shot.autoDriftSpeed > 0.001f)
        {
            // 沒設終點時：若是 NPC 特寫就緩慢橫移環繞；若是街景就緩慢往前推鏡，不會死板不動
            Vector3 driftDir = hasLookTarget
                ? -_cameraRig.transform.right
                : _cameraRig.transform.forward;

            while (_cameraRig != null)
            {
                elapsed += Time.deltaTime;
                _cameraRig.transform.position = startPos + driftDir * (shot.autoDriftSpeed * elapsed);
                if (hasLookTarget && shot.lookAtTarget != null)
                {
                    _cameraRig.transform.LookAt(shot.lookAtTarget.position + Vector3.up * 1.25f);
                }
                yield return null;
            }
        }
    }

    private void ExitGreyCityView()
    {
        StopCameraPan();
        ReleaseCameraOverride();
        DestroyGreyVolume();
    }

    private void StopCameraPan()
    {
        if (_panCoroutine != null)
        {
            StopCoroutine(_panCoroutine);
            _panCoroutine = null;
        }
        if (_cameraRig != null)
        {
            Destroy(_cameraRig);
            _cameraRig = null;
        }
    }

    private void ReleaseCameraOverride()
    {
        if (_playerController != null)
        {
            _playerController.ClearCameraOverride();
        }
    }

    private void CreateGreyVolume()
    {
        if (_greyVolume != null) return;

        // 確保 Main Camera 有開啟 Post Processing，URP Volume 才會生效
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            UniversalAdditionalCameraData camData = mainCam.GetUniversalAdditionalCameraData();
            if (camData != null && !camData.renderPostProcessing)
            {
                camData.renderPostProcessing = true;
            }
        }

        GameObject volObj = new GameObject("PrologueGreyVolume");
        volObj.transform.SetParent(transform, false);
        _greyVolume = volObj.AddComponent<Volume>();
        _greyVolume.isGlobal = true;
        _greyVolume.priority = 200f;
        _greyVolume.weight = 1f;

        _greyProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        ColorAdjustments colorAdj = _greyProfile.Add<ColorAdjustments>(true);
        colorAdj.saturation.Override(_greyCitySaturation);
        colorAdj.contrast.Override(10f);
        _greyVolume.profile = _greyProfile;
    }

    private void DestroyGreyVolume()
    {
        if (_greyVolume != null)
        {
            Destroy(_greyVolume.gameObject);
            _greyVolume = null;
        }
        if (_greyProfile != null)
        {
            Destroy(_greyProfile);
            _greyProfile = null;
        }
    }

    // ─────────────────────────── 序章旁白與第一幕對話 ───────────────────────────

    private IEnumerator PlayPrologueNarration()
    {
        if (_prologueLines == null || _prologueLines.Length == 0)
        {
            yield break;
        }

        // 逐行播放旁白，每一行自動切換到對應的序章鏡頭（_prologueShots[i]）
        for (int i = 0; i < _prologueLines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(_prologueLines[i])) continue;

            // 切換這一行對應的鏡頭（第 0 行已在 EnterGreyCityView 切過）
            if (i > 0)
            {
                SwitchToPrologueShot(i);
            }

            string[] singleLine = new[] { _prologueLines[i] };

            // 1. 優先嘗試呼叫 C18 的 NarrationUI（已合併時自動生效）
            bool done = false;
            if (TryShowNarrationUI(singleLine, () => done = true))
            {
                while (!done) yield return null;
                continue;
            }

            // 2. 備援：C18 尚未合併前，使用現有的 DialogueUI 播放單行旁白
            DialogueUI dialogue = DialogueUI.Instance;
            if (dialogue != null && dialogue.isActiveAndEnabled)
            {
                while (dialogue.IsShowing) yield return null;
                List<DialogueLine> lines = new List<DialogueLine>
                {
                    new DialogueLine { Speaker = "", Text = _prologueLines[i] }
                };
                dialogue.Show(lines, () => done = true);
                while (!done) yield return null;
                continue;
            }

            // 3. 最底層備援：連 DialogueUI 都沒有時印出 Log 並等待
            Debug.Log($"[序章旁白 {i + 1}/{_prologueLines.Length}] {_prologueLines[i]}", this);
            yield return new WaitForSeconds(_fallbackLineSeconds);
        }
    }

    private IEnumerator PlayAct1Dialogue()
    {
        DialogueUI dialogue = DialogueUI.Instance;
        if (dialogue == null || !dialogue.isActiveAndEnabled)
        {
            Debug.LogWarning("[PrologueSequence] 找不到啟用的 DialogueUI，跳過第一幕對話直接進入選項。", this);
            yield break;
        }

        // 等前一個對話完全釋放
        while (dialogue.IsShowing)
        {
            yield return null;
        }

        bool done = false;
        if (_act1DialogueData != null && _act1DialogueData.Lines != null && _act1DialogueData.Lines.Count > 0)
        {
            dialogue.Show(_act1DialogueData, () => done = true);
        }
        else
        {
            List<DialogueLine> lines = new List<DialogueLine>(_act1DefaultLines.Length);
            for (int i = 0; i < _act1DefaultLines.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(_act1DefaultLines[i]))
                {
                    lines.Add(new DialogueLine
                    {
                        Speaker = _friendSpeakerName,
                        Text = _act1DefaultLines[i],
                        Portrait = _friendPortrait
                    });
                }
            }
            dialogue.Show(lines, () => done = true);
        }

        while (!done)
        {
            yield return null;
        }
    }

    // ─────────────────────────── 顯示接受／拒絕選項 ───────────────────────────

    private void ShowOpeningChoice()
    {
        string[] options = new string[] { _acceptOptionText, _refuseOptionText };

        // 1. 優先嘗試呼叫 C18 的 ChoiceUI（已合併時自動生效）
        if (TryShowChoiceUI(_choicePrompt, options, selectedIndex =>
        {
            OpeningRoute route = selectedIndex == 0 ? OpeningRoute.AcceptSmoke : OpeningRoute.RefuseSmoke;
            if (RouteManager.Instance != null)
            {
                RouteManager.Instance.ChooseRoute(route);
            }
        }))
        {
            return;
        }

        Debug.LogWarning("[PrologueSequence] 場景中找不到 ChoiceUI（C 的 Interfaces），無法顯示開場選項。", this);
    }

    // ─────────────────────────── 操作鎖與中斷狀態管理 ───────────────────────────

    private void EnterAct1LookOnlyMode()
    {
        if (_playerController == null) return;

        // 解除整體控制鎖（包含 RouteManager.Start 設的 "Default"），才能讓滑鼠自由轉視角
        _playerController.SetControlEnabled(true);
        SetPrologueControlLock(false);

        // 逐項鎖住移動、跳躍、奔跑、攻擊、互動、道具、視角切換，只保留 Look
        SetAct1LookOnlyLocks(true);
    }

    private void ExitAct1LookOnlyMode()
    {
        SetAct1LookOnlyLocks(false);
    }

    private void SetPrologueControlLock(bool locked)
    {
        if (_playerController == null || _hasControlLock == locked) return;
        _playerController.SetControlLock(LockKey, locked);
        _hasControlLock = locked;
    }

    private void SetAct1LookOnlyLocks(bool locked)
    {
        if (_playerController == null || _hasActionLocks == locked) return;
        for (int i = 0; i < Act1LockedActions.Length; i++)
        {
            _playerController.SetActionLocked(Act1LockedActions[i], LockKey, locked);
        }
        _hasActionLocks = locked;
    }

    private void SetPrologueInterrupt(bool interrupted)
    {
        if (_isInterrupting == interrupted) return;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetInterrupted(LockKey, interrupted);
            _isInterrupting = interrupted;
        }
    }

    private void HandleRouteChosen(OpeningRoute route)
    {
        if (_routeChosen) return;
        _routeChosen = true;

        // 選完路線後解除 Prologue 的操作鎖，交給 OpeningSequence 控制
        SetAct1LookOnlyLocks(false);
        SetPrologueControlLock(false);
    }

    private void HandleOpeningFinished(OpeningRoute route)
    {
        // 開場演出完全結束（車庫門打開或準備重載）時釋放 "Prologue" 中斷狀態
        SetPrologueInterrupt(false);
    }

    // ─────────────────────────── C18 介面反射橋接（免編譯相依） ───────────────────────────

    private static bool TryShowNarrationUI(IReadOnlyList<string> lines, Action onFinished)
    {
        Type uiType = FindTypeByName("NarrationUI");
        if (uiType == null) return false;

        PropertyInfo instanceProp = uiType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        object instance = instanceProp != null ? instanceProp.GetValue(null) : null;
        if (instance == null || (instance is MonoBehaviour mb && !mb.isActiveAndEnabled)) return false;

        Type styleType = FindTypeByName("NarrationStyle");
        if (styleType == null || !styleType.IsEnum) return false;

        MethodInfo showMethod = uiType.GetMethod(
            "Show",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            new[] { typeof(IReadOnlyList<string>), styleType, typeof(Action) },
            null);

        if (showMethod == null) return false;

        object fullScreenStyle = Enum.Parse(styleType, "FullScreen");
        showMethod.Invoke(instance, new object[] { lines, fullScreenStyle, onFinished });
        return true;
    }

    private static bool TryShowChoiceUI(string prompt, IReadOnlyList<string> options, Action<int> onSelected)
    {
        Type uiType = FindTypeByName("ChoiceUI");
        if (uiType == null) return false;

        PropertyInfo instanceProp = uiType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        object instance = instanceProp != null ? instanceProp.GetValue(null) : null;
        if (instance == null || (instance is MonoBehaviour mb && !mb.isActiveAndEnabled)) return false;

        MethodInfo showMethod = uiType.GetMethod(
            "Show",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            new[] { typeof(string), typeof(IReadOnlyList<string>), typeof(Action<int>) },
            null);

        if (showMethod == null) return false;

        showMethod.Invoke(instance, new object[] { prompt, options, onSelected });
        return true;
    }

    private static Type FindTypeByName(string typeName)
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type t = assemblies[i].GetType(typeName, false);
            if (t != null) return t;
        }
        return null;
    }
}
