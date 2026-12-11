#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>只在 C 測試場景使用的展示與 Play Mode 驗收，不進入正式 Prefab。</summary>
[DefaultExecutionOrder(-500)]
public sealed class C1826PlayModeChecks : MonoBehaviour
{
    [Tooltip("專案字型。") ] public TMP_FontAsset Font;
    [Tooltip("虛構紀錄。") ] public MedicalRecordData Record;
    [Tooltip("開場台詞。") ] public DialogueData Opening;
    [Tooltip("小互動資料。") ] public MiniGameSettings Settings;
    private readonly List<string> _results=new List<string>(),_errors=new List<string>();
    private bool _busy;
    private Mouse _testMouse, _oldMouse;
    private GameManager _manager;
    private PlayerController _player;
    private string _status="選擇逐項展示，或執行自動驗收。";
    private const string Report="/Users/shary/Documents/ChatGPT/Unity/C1826Staging/PlayModeResults.txt";
    private void Awake(){Application.logMessageReceived+=Log;}
    private void Start()
    {
        _manager=GameManager.Instance;_player=FindFirstObjectByType<PlayerController>();
        if(_player)_player.SetControlLock("C1826.Test",true);
        if(SessionState.GetBool("C1826.RunChecks",false)){SessionState.SetBool("C1826.RunChecks",false);RunChecks();}
    }
    private void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)_errors.Add(message+"\n"+stack);}
    private bool Idle=>!_busy&&(!ChoiceUI.Instance||!ChoiceUI.Instance.IsShowing)&&(!NarrationUI.Instance||!NarrationUI.Instance.IsShowing)&&(!MiniGameHost.Instance||!MiniGameHost.Instance.IsPlaying)&&(!MedicalRecordUI.Instance||!MedicalRecordUI.Instance.IsShowing)&&(!DialogueUI.Instance||!DialogueUI.Instance.IsShowing);
    private void OnGUI()
    {
        if(_busy||!Idle)return;
        GUI.depth=-200;GUILayout.BeginArea(new Rect(16,16,340,440),GUI.skin.box);GUILayout.Label("C18–C26 驗收入口");GUILayout.Label(_status);
        GUI.enabled=Idle;
        if(GUILayout.Button("C18：三個選項"))ChoiceUI.Instance.Show("選項展示",new[]{"第一個選項","第二個選項","第三個選項"},i=>_status="選取："+i);
        if(GUILayout.Button("C19：道具取得"))ItemRewards.Grant(ItemType.NicotinePatch,()=>_status="道具畫面已關閉");
        if(GUILayout.Button("C19：虛構就診紀錄"))MedicalRecordUI.Instance.Show(Record,()=>_status="紀錄已關閉");
        foreach(MiniGameType type in Enum.GetValues(typeof(MiniGameType))){var t=type;if(GUILayout.Button("小互動："+type))MiniGameHost.Instance.Play(t,()=>_status=t+" 完成");}
        if(GUILayout.Button("C23：提示排隊")){DynamicHintUI.Instance.Show(BossHintId.BattleStart);DynamicHintUI.Instance.Show(BossHintId.LowHp);}
        if(GUILayout.Button("執行自動驗收"))RunChecks();GUI.enabled=true;GUILayout.EndArea();
    }
    /// <summary>在真實 Play Mode 逐項驗收，輸出觀察結果。</summary>
    public void RunChecks(){if(!_busy)StartCoroutine(Run());}
    private IEnumerator Run()
    {
        _busy=true;_results.Clear();
        _oldMouse=Mouse.current;_testMouse=InputSystem.AddDevice<Mouse>();_testMouse.MakeCurrent();
        if(!_manager||!_player){_results.Add("FAIL：缺少既有 GameManager／PlayerController");Save();yield break;}
        var so=new SerializedObject(_manager);so.FindProperty("_devMode").boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();
        var hp=_player.GetComponent<PlayerHealth>();if(hp)hp.DevInvincible=true;
        PhaseManager phase=PhaseManager.Instance;
        yield return null; // 先讓 RouteManager.Start 完成，再走正式開場結束入口。
        if(phase.CurrentPhase==GamePhase.Opening)
        {
            if(RouteManager.Instance){RouteManager.Instance.ChooseRoute(OpeningRoute.RefuseSmoke);RouteManager.Instance.NotifyOpeningFinished();}
            else phase.BeginTutorialPhase();
        }
        if(phase.CurrentPhase==GamePhase.Tutorial){var tutorial=TutorialManager.Instance;if(tutorial)tutorial.DevCompleteTutorial();else phase.NotifyTutorialFinished();}
        yield return null;
        yield return Check("C 場景與 Prefab 腳本引用",References());
        yield return Check("C18 選項、中斷重疊及一次回呼",Choice());
        yield return Check("C18 旁白逐行與空資料",Narration());
        yield return Check("C19 道具、紀錄與一次回呼",Records());
        yield return Check("C20 遮罩網格、重複塗抹與 80% 補完",Coloring());
        yield return Check("C21 三回合、錯誤重排與內容判定",Words());
        yield return Check("C22 照片年份、錯放與自動翻頁",Album());
        yield return Check("C24 圖示狀態與 C25 資料引用",DataAndIcons());
        yield return Check("C26 實際淨化增量",Purification());
        yield return Check("C23 數字鍵事件、扣數量與提示排隊",Hotbar());
        yield return Check("C26 BOSS 實際傷害事件",BossDamage());
        if(_errors.Count>0)_results.Add("FAIL Console："+_errors.Count+" 則錯誤");else _results.Add("PASS Console：本輪未收到 Error／Exception／Assert");
        Save();
    }
    private IEnumerator Check(string label,IEnumerator test)
    {
        _status="正在驗收："+label;bool failed=false;
        while(true)
        {
            object current=null;bool more=false;
            try{more=test.MoveNext();if(more)current=test.Current;}
            catch(Exception ex){_results.Add("FAIL "+label+"："+ex.Message);failed=true;}
            if(failed||!more)break;yield return current;
        }
        if(!failed)_results.Add("PASS "+label);
        else
        {
            if(MiniGameHost.Instance&&MiniGameHost.Instance.IsPlaying){MiniGameHost.Instance.enabled=false;MiniGameHost.Instance.enabled=true;}
            if(DialogueUI.Instance&&DialogueUI.Instance.IsShowing){DialogueUI.Instance.enabled=false;DialogueUI.Instance.enabled=true;}
        }
    }
    private static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    private IEnumerator References()
    {
        foreach(var root in gameObject.scene.GetRootGameObjects())foreach(var tr in root.GetComponentsInChildren<Transform>(true))Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject)==0,"Missing Script："+tr.name);
        foreach(var entry in MiniGameHost.Instance.Entries)Require(entry!=null&&entry.Prefab&&entry.Prefab.Settings,"小互動 Prefab／設定未指定");
        Require(FindFirstObjectByType<DialogueUI>()&&FindFirstObjectByType<Inventory>(),"既有對話／背包未啟用");yield return null;
    }
    private IEnumerator Choice()
    {
        int calls=0,selected=-1;_manager.SetInterrupted("C1826.External",true);
        ChoiceUI.Instance.Show("選項測試",new[]{"A","B","C"},i=>{calls++;selected=i;});
        yield return null;Require(_manager.InterruptKeys.Contains("Choice"),"沒有申請 Choice 中斷");
        ChoiceUI.Instance.Select(2);ChoiceUI.Instance.Select(0);Require(calls==1&&selected==2,"重複點擊或索引錯誤");
        Require(_manager.IsInterrupted,"誤解除其他系統中斷");_manager.SetInterrupted("C1826.External",false);yield return null;
        Require(!_manager.InterruptKeys.Contains("Choice"),"Choice 中斷未釋放");
    }
    private IEnumerator Narration()
    {
        int calls=0;NarrationUI.Instance.Show(new[]{"第一行","第二行"},NarrationStyle.Subtitle,()=>calls++);
        yield return null;NarrationUI.Instance.Advance();yield return null;NarrationUI.Instance.Advance();NarrationUI.Instance.Advance();Require(calls==1,"旁白完成回呼錯誤");
        NarrationUI.Instance.Show(Array.Empty<string>(),NarrationStyle.Subtitle,()=>calls++);Require(calls==2,"空旁白沒有立即完成");yield return null;
    }
    private IEnumerator Records()
    {
        var inv=Inventory.Instance;Require(inv,"沒有背包");int before=inv.GetCount(ItemType.NicotinePatch),calls=0;
        ItemRewards.Grant(ItemType.NicotinePatch,()=>calls++);yield return null;
        Require(inv.GetCount(ItemType.NicotinePatch)==before+1,"道具沒有加入或被重複加入");var ui=FindFirstObjectByType<ItemAcquiredUI>();Require(ui.IsShowing,"道具畫面沒有顯示");
        ui.Close();ui.Close();Require(calls==1,"道具回呼不為一次");
        MedicalRecordUI.Instance.Show(Record,()=>calls++);yield return null;MedicalRecordUI.Instance.Close();MedicalRecordUI.Instance.Close();Require(calls==2,"紀錄回呼不為一次");yield return null;
    }
    private IEnumerator Coloring()
    {
        int calls=0;MiniGameHost.Instance.Play(MiniGameType.Coloring,()=>calls++);yield return null;
        var view=MiniGameHost.Instance.ActiveView as ColoringMiniGame;Require(view,"沒有塗色實例");view.Paint(Vector2.zero);Require(view.Coverage==0,"塗出遮罩範圍卻增加進度");view.Paint(new Vector2(.5f,.5f));float coverage=view.Coverage;view.Paint(new Vector2(.5f,.5f));Require(Mathf.Approximately(coverage,view.Coverage),"重複筆畫重複計分");
        for(float y=0;y<=1;y+=.06f)for(float x=0;x<=1;x+=.045f)view.Paint(new Vector2(x,y));
        float timeout=Time.realtimeSinceStartup+5;while(calls==0&&Time.realtimeSinceStartup<timeout)yield return null;
        Require(calls==1&&!MiniGameHost.Instance.IsPlaying,"塗色完成未回報一次");
        var entries=MiniGameHost.Instance.Entries;MiniGameHost.Instance.Entries=Array.Empty<MiniGameHost.Entry>();
        MiniGameHost.Instance.Play(MiniGameType.Coloring,()=>calls++);MiniGameHost.Instance.Entries=entries;
        Require(calls==2&&!MiniGameHost.Instance.IsPlaying,"缺少 Prefab 未立即完成回呼");
    }
    private IEnumerator Words()
    {
        int calls=0;MiniGameHost.Instance.Play(MiniGameType.WordRebuild,()=>calls++);yield return null;var view=MiniGameHost.Instance.ActiveView as WordRebuildMiniGame;Require(view,"沒有文字重組實例");
        for(int round=0;round<Settings.Rounds.Count;round++)
        {
            view.BreakWords();var data=Settings.Rounds[round];
            if(round==0){view.Place(0,0);view.Place(1,1);yield return new WaitForSecondsRealtime(.5f);Require(view.RoundIndex==0,"錯誤答案卻通過");}
            var used=new HashSet<int>();
            for(int slot=0;slot<data.Answer.Length;slot++){int token=Array.FindIndex(data.Tokens,w=>w==data.Answer[slot]);Require(token>=0&&!used.Contains(token),"正確詞組缺少");used.Add(token);view.Place(token,slot);yield return new WaitForSecondsRealtime(.4f);}
            float limit=Time.realtimeSinceStartup+6;while(calls==0&&view.RoundIndex==round&&Time.realtimeSinceStartup<limit){AdvanceDialogue();yield return null;}
            Require(calls>0||view.RoundIndex==round+1,"正確答案無法前進");
        }
        Require(calls==1,"三回合未正常完成");
    }
    private IEnumerator Album()
    {
        int calls=0;MiniGameHost.Instance.Play(MiniGameType.PhotoAlbum,()=>calls++);yield return null;var view=MiniGameHost.Instance.ActiveView as PhotoAlbumMiniGame;
        Require(view,"沒有相簿實例");view.Place(0,1);Require(view.PlacedCount==0,"錯誤年份被接受");
        for(int i=0;i<Settings.Photos.Count;i++)
        {
            view.Place(i,i);float limit=Time.realtimeSinceStartup+5;while(Time.realtimeSinceStartup<limit){AdvanceDialogue();yield return null;if(!DialogueUI.Instance.IsShowing)break;}yield return null;
        }
        float end=Time.realtimeSinceStartup+5;while(calls==0&&Time.realtimeSinceStartup<end){AdvanceDialogue();yield return null;}Require(calls==1,"相簿未完成");
        MiniGameHost.Instance.Play(MiniGameType.AlbumFlip,()=>calls++);end=Time.realtimeSinceStartup+8;while(calls<2&&Time.realtimeSinceStartup<end){AdvanceDialogue();yield return null;}Require(calls==2,"自動翻頁未完成");
    }
    private void AdvanceDialogue()
    {
        if(!DialogueUI.Instance||!DialogueUI.Instance.IsShowing)return;
        // 透過真實 Input System 滑鼠事件推進既有對話，不改 A/B 或 DialogueUI。
        if(_testMouse!=null)InputSystem.QueueStateEvent(_testMouse,new MouseState{buttons=(ushort)(_testMouse.leftButton.isPressed?0:1),position=Vector2.zero});
    }
    private IEnumerator DataAndIcons()
    {
        var icon=gameObject.AddComponent<NpcStatusIcon>();icon.Font=Font;icon.SetState(NpcIconState.NeedsHelp);Require(icon.State==NpcIconState.NeedsHelp,"求救狀態錯誤");icon.SetState(NpcIconState.HasReward);Require(icon.State==NpcIconState.HasReward,"獎勵狀態錯誤");icon.SetState(NpcIconState.None);Destroy(icon);
        var catalog=AssetDatabase.LoadAssetAtPath<C25DialogueCatalog>("Assets/_Project/ScriptableObjects/C1826/DialogueCatalog.asset");Require(catalog&&catalog.Segments.Count>=4,"缺少台詞索引");foreach(var s in catalog.Segments)Require(s.Dialogue||s.Options.Count>0,"台詞段落無資料："+s.Id);Require(Settings.Rounds.Count==3&&Settings.Photos.Count==3,"設定資料不完整");yield return null;
    }
    private IEnumerator Purification()
    {
        var ui=FindFirstObjectByType<CombatTextUI>();_manager.AddPurification(40,PurificationSource.Monster);yield return null;Require(ui.VisibleCount>0,"真實淨化事件沒有飄字");
    }
    private IEnumerator Hotbar()
    {
        var phase=PhaseManager.Instance;phase.DevJumpToPhase3();yield return null;phase.DevStartBossFight();yield return null;
        var inv=Inventory.Instance;Require(inv&&inv.Effects&&inv.Effects.HasHotkeyListener,"背包未訂閱數字鍵事件");
        var hp=inv.Effects.GetComponent<PlayerHealth>();hp.DevInvincible=false;if(hp.CurrentHp>40)hp.TakeDamage(hp.CurrentHp-40,DamageSource.Dev);hp.DevInvincible=true;inv.SetCount(ItemType.NicotinePatch,1);
        _player.SetControlLock("C1826.Test",false);
        var old=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>();keyboard.MakeCurrent();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Digit1));yield return null;yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;InputSystem.RemoveDevice(keyboard);if(old!=null)old.MakeCurrent();_player.SetControlLock("C1826.Test",true);
        Require(inv.GetCount(ItemType.NicotinePatch)==0&&hp.CurrentHp>40,"數字鍵未經共用背包流程使用貼片："+inv.Effects.LastHotkeyText+"；"+inv.Effects.LastUseText);
        var hints=DynamicHintUI.Instance;hints.Clear();hints.Show(BossHintId.BattleStart);hints.Show(BossHintId.LowHp);Require(hints.PendingCount==2,"提示未排隊");yield return null;Require(hints.PendingCount==1,"一次未只取一則提示");hints.Clear();Require(hints.PendingCount==0,"提示沒有清空");
    }
    private IEnumerator BossDamage()
    {
        var boss=BossHealth.Instance;Require(boss,"C 測試場景沒有 BOSS");float actual=0;Action<float,DamageSource> heard=(amount,source)=>actual=amount;boss.OnBossDamaged+=heard;
        boss.TakeDamage(7.5f,DamageSource.Spray);yield return null;boss.OnBossDamaged-=heard;Require(actual>0,"BOSS 沒有接受噴霧傷害，需確認測試場景接線");Require(FindFirstObjectByType<CombatTextUI>().VisibleCount>0,"傷害事件未顯示飄字");
    }
    private void Save(){RestoreMouse();_busy=false;_status="驗收完成，請查看 PlayModeResults.txt";File.WriteAllText(Report,DateTimeOffset.Now.ToString("O")+"\n"+string.Join("\n",_results)+"\n\n"+string.Join("\n",_errors));Debug.Log("[C18–26] 驗收結果\n"+string.Join("\n",_results));}
    private void RestoreMouse(){if(_testMouse!=null){InputSystem.RemoveDevice(_testMouse);_testMouse=null;}if(_oldMouse!=null)_oldMouse.MakeCurrent();}
    private void OnDestroy(){RestoreMouse();Application.logMessageReceived-=Log;if(_player)_player.SetControlLock("C1826.Test",false);}
}
#endif
