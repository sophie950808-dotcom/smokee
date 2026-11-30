#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>C12 專用驗證；測試輸入經 PlayerInteractor，UI 不處理按鍵。</summary>
[DefaultExecutionOrder(-300)]
public sealed class C12BossUITest : MonoBehaviour
{
    [Header("測試畫面")]
    [Tooltip("測試結果。")]
    [SerializeField] private TMP_Text _status;
    [Tooltip("本輪暫停的其他 C 測試入口。")]
    [SerializeField] private GameObject[] _otherViews;
    private readonly List<string> _results=new List<string>();
    private Keyboard _keyboard,_oldKeyboard;
    private Mouse _mouse,_oldMouse;
    private bool _busy;
    private bool _originalDev;
    private bool _savedDev;
    private bool[] _states;
    private GameManager _manager;
    private PhaseManager _phase;
    private PlayerController _player;
    private const string Report="/Users/shary/Documents/ChatGPT/Unity/C12Staging/PlayModeResults.txt";
    private void Awake()
    {
        _states=new bool[_otherViews.Length];
        for(int i=0;i<_otherViews.Length;i++) if(_otherViews[i]) { _states[i]=_otherViews[i].activeSelf;_otherViews[i].SetActive(false); }
    }
    private void Start()
    {
        _manager=GameManager.Instance;_phase=PhaseManager.Instance;_player=FindFirstObjectByType<PlayerController>();
        _player.SetControlLock("C12.Test",true);
        _status.text="先按自動驗證。每輪 Play 僅執行一次；展示規則可看開始按鈕。";
    }
    /// <summary>走核心開場及跳關測試入口，不偽造規則事件。</summary>
    public void Demo()
    {
        if(_busy || _phase.CurrentPhase==GamePhase.Phase3)return;
        Prepare();_status.text="登場完成後顯示規則。點開始才會開戰。";
    }
    private void Prepare()
    {
        if(!_savedDev) {_originalDev=_manager.DevMode;_savedDev=true;}
        var d=new SerializedObject(_manager);d.FindProperty("_devMode").boolValue=true;d.ApplyModifiedPropertiesWithoutUndo();
        if(_phase.CurrentPhase==GamePhase.Opening)_phase.BeginTutorialPhase();
        if(_phase.CurrentPhase==GamePhase.Tutorial)_phase.NotifyTutorialFinished();
        _phase.DevJumpToPhase3();
    }
    /// <summary>啟動真實核心、自動輸入與 UI 顯示驗證。</summary>
    public void RunChecks()
    {
        if(_busy)return;
        if(_phase.CurrentPhase!=GamePhase.Opening){_status.text="請停止後重新 Play，再按自動驗證。";return;}
        _busy=true;StartCoroutine(Run());
    }
    private IEnumerator Run()
    {
        IEnumerator sequence=Sequence();
        while(true)
        {
            object step;
            try {if(!sequence.MoveNext())break;step=sequence.Current;}
            catch(Exception e) {_results.Add("FAIL: "+e);Debug.LogError("C12_AUTOTEST_FAILED: "+e);Finish();yield break;}
            yield return step;
        }
        _results.Add("C12_AUTOTEST_PASS");Debug.Log("C12_AUTOTEST_PASS (details: C12Staging/PlayModeResults.txt)");Finish();
    }
    private IEnumerator Sequence()
    {
        Require(_manager && _phase && _player && BossHealth.Instance,"沿用唯一核心、玩家與真實 BOSS");
        Require(FindObjectsByType<BossHealth>(FindObjectsSortMode.None).Length==1,"沒有重複 BOSS");
        var rules=FindFirstObjectByType<RulesIntroWindow>();var bar=FindFirstObjectByType<BossHealthBar>();var qte=FindFirstObjectByType<QteBarUI>();
        Prepare();yield return null;yield return null;
        var boss=BossHealth.Instance;
        Require(rules.IsShowing && BossController.Instance.State==BossState.Intro,"登場後顯示規則且尚未開戰");
        Require(Obj(bar,"_panel").activeSelf,"規則窗期間已顯示 BOSS 血條");
        Require(_manager.IsTimerPaused && !_player.IsControlEnabled,"規則窗暫停計時並鎖住玩家");
        float elapsed=_manager.ElapsedTime;float hp=boss.CurrentHp;
        yield return new WaitForSecondsRealtime(.3f);
        Require(Mathf.Approximately(elapsed,_manager.ElapsedTime) && Mathf.Approximately(hp,boss.CurrentHp),"閱讀期間用時及血量不變");
        _manager.SetPaused(true);yield return null;
        rules.StartBattle();Require(rules.IsShowing,"暫停時不能誤按開始");
        _manager.SetPaused(false);yield return null;
        Button start=Field<Button>(rules,"_startButton");
        Canvas.ForceUpdateCanvases();
        var rt=(RectTransform)start.transform;
        var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rt.TransformPoint(rt.rect.center)),button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
        Require(hits.Count>0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)==start.gameObject,"開始按鈕射線未受其他 UI 遮擋");
        ExecuteEvents.Execute(start.gameObject,pointer,ExecuteEvents.pointerClickHandler);
        yield return null;yield return null;
        Require(!rules.IsShowing && !_manager.IsTimerPaused && BossController.Instance.State==BossState.Sky,"開始後才開戰並解除規則暫停");
        Require(SmokerNPC.SmokingCount==4,"開戰後四名 NPC 才開始抽菸");
        boss.TakeDamage(30,DamageSource.Dev);yield return null;
        Require(Mathf.Approximately(Field<Image>(bar,"_fill").fillAmount,boss.CurrentHp/boss.MaxHp),"真實受傷同步血條");
        float injured=boss.CurrentHp;yield return new WaitForSeconds(1.1f);
        Require(boss.CurrentHp>injured && Mathf.Approximately(Field<Image>(bar,"_fill").fillAmount,boss.CurrentHp/boss.MaxHp),"核心自動回血且血條向上更新");
        var smokers=SmokerNPC.All.ToArray();var npc=smokers[0];
        // 模擬裝置只供測試；E 的讀取與 QTE 判定仍全部由 A 處理。
        _oldKeyboard=Keyboard.current;_oldMouse=Mouse.current;
        _keyboard=InputSystem.AddDevice<Keyboard>();_mouse=InputSystem.AddDevice<Mouse>();
        _keyboard.MakeCurrent();_mouse.MakeCurrent();
        InputSystem.onAfterUpdate += PinInput;
        _player.SetControlEnabled(true); // 測試跳過開場後，解除 RouteManager 的 Default 鎖。
        _player.SetControlLock("C12.Test",false);
        _player.TeleportTo(npc.transform.position-Vector3.forward*1.2f,Quaternion.identity);
        Physics.SyncTransforms();yield return null;yield return null;
        InputSystem.QueueStateEvent(_keyboard,new KeyboardState(Key.E));_keyboard.MakeCurrent();yield return null;
        InputSystem.QueueStateEvent(_keyboard,new KeyboardState());_keyboard.MakeCurrent();yield return null;yield return null;
        _results.Add("INPUT_DIAGNOSTIC: control="+_player.IsControlEnabled+", allowed="+_player.IsActionAllowed(PlayerAction.Interact)+", target="+_player.GetComponent<PlayerInteractor>().CurrentTarget+", active="+SmokerNPC.ActiveQte+", presses="+npc.QtePresses+", pos="+_player.transform.position+", npc="+npc.transform.position+", facing="+npc.CanInteractFrom(_player.transform));
        Require(SmokerNPC.ActiveQte==npc && npc.QtePresses==1,"PlayerInteractor 第一下 E 只算一次");
        Require(Obj(qte,"_panel").activeSelf && Field<TMP_Text>(qte,"_pressText").text=="1 / "+npc.QteRequired+" 次","QTE 真實次數與面板正確");
        Require(Mathf.Abs(Field<Image>(qte,"_timeFill").fillAmount-npc.QteTimeRemaining/npc.QteDuration)<.08f,"時間條讀核心倒數");
        _manager.SetPaused(true);float remaining=npc.QteTimeRemaining;yield return new WaitForSecondsRealtime(.25f);
        Require(Mathf.Approximately(remaining,npc.QteTimeRemaining),"暫停期間 QTE 倒數凍結");_manager.SetPaused(false);
        yield return new WaitForSeconds(npc.QteDuration+.2f);yield return null;
        Require(!SmokerNPC.ActiveQte && npc.QtePresses==0 && !Obj(qte,"_panel").activeSelf,"超時由核心判失敗、清空隱藏");
        // 失敗後重新輸入；成功完全由 A 的 PlayerInteractor / SmokerNPC 決定。
        for(int n=0;n<smokers.Length;n++)
        {
            npc=smokers[n];_player.TeleportTo(npc.transform.position-Vector3.forward*1.2f,Quaternion.identity);Physics.SyncTransforms();yield return null;yield return null;
            for(int i=0;i<npc.QteRequired;i++)
            {
                InputSystem.QueueStateEvent(_keyboard,new KeyboardState(Key.E));_keyboard.MakeCurrent();yield return null;
                InputSystem.QueueStateEvent(_keyboard,new KeyboardState());_keyboard.MakeCurrent();yield return null;
            }
            yield return null;
            Require(npc.IsSnuffed && !SmokerNPC.ActiveQte && !Obj(qte,"_panel").activeSelf,"第 "+(n+1)+" 位 QTE 成功（失敗可重試）");
        }
        Require(SmokerNPC.SmokingCount==0 && BossController.Instance.State==BossState.Final && boss.RegenPerSecond==0,"四位熄菸後永久地面且停止回血");
        hp=boss.CurrentHp;yield return new WaitForSeconds(1.1f);Require(Mathf.Approximately(hp,boss.CurrentHp),"Final 血量不再回升");
        boss.TakeDamage(10000,DamageSource.Dev);yield return null;yield return null;
        Require(boss.IsDefeated && boss.CurrentHp==0 && Field<Image>(bar,"_fill").fillAmount==0 && !Obj(bar,"_panel").activeSelf,"真實血量歸零、血條歸零並隱藏");
        qte.enabled=false;qte.enabled=true;bar.enabled=false;bar.enabled=true;yield return null;
        Require(!Obj(qte,"_panel").activeSelf && !Obj(bar,"_panel").activeSelf,"重啟 UI 不殘留已完成狀態");
    }
    private static T Field<T>(UnityEngine.Object target,string name) where T:UnityEngine.Object=>new SerializedObject(target).FindProperty(name).objectReferenceValue as T;
    private static GameObject Obj(UnityEngine.Object target,string name)=>Field<GameObject>(target,name);
    private void Require(bool ok,string text){if(!ok)throw new Exception(text);_results.Add("PASS: "+text);}
    private void Finish()
    {
        Cleanup();_status.text=_results.Last();System.IO.File.WriteAllText(Report,string.Join("\n",_results));
        _player.SetControlLock("C12.Test",true);
    }
    private void PinInput() { if(_keyboard!=null && _keyboard.added)_keyboard.MakeCurrent();if(_mouse!=null && _mouse.added)_mouse.MakeCurrent(); }
    private void Cleanup()
    {
        InputSystem.onAfterUpdate -= PinInput;
        if(_keyboard!=null)InputSystem.RemoveDevice(_keyboard);if(_mouse!=null)InputSystem.RemoveDevice(_mouse);
        _keyboard=null;_mouse=null;if(_oldKeyboard!=null)_oldKeyboard.MakeCurrent();if(_oldMouse!=null)_oldMouse.MakeCurrent();
        if(_savedDev && _manager){var d=new SerializedObject(_manager);d.FindProperty("_devMode").boolValue=_originalDev;d.ApplyModifiedPropertiesWithoutUndo();}
    }
    private void OnDisable()
    {
        StopAllCoroutines();Cleanup();if(_player)_player.SetControlLock("C12.Test",false);
        // 停止 Play 不重新啟動其他測試，避免在結束期間觸發它們的 Start。
    }
}
#endif
