#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>正式場景的介面回歸測試。模擬遊戲輸入，不保存場景／血量／背包狀態。</summary>
[InitializeOnLoad]
public static class UPlayUiVerification
{
    private const string Output="/Users/shary/Documents/ChatGPT/Unity/UI_Runtime_Verification_R11";
    private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    private static readonly StringBuilder Report=new StringBuilder();
    private static readonly Stack<IEnumerator> Steps=new Stack<IEnumerator>();
    private static Mouse _mouse,_oldMouse;
    private static Keyboard _keyboard,_oldKeyboard;
    private static EditorWindow _view;
    private static object _sizeGroup;
    private static Type _viewType;
    private static int _originalSize,_lastFrame=-1,_checks,_failures,_pages,_dataSets;
    private static bool _originalLow;
    private static readonly List<int> AddedSizes=new List<int>();
    private static string _status;
    private static bool _bossOnly;
    private static float _began;
    private static double _lastProgress;
    private static int Width=>UUiRuntimeProbe.ScreenSize.x;
    private static int Height=>UUiRuntimeProbe.ScreenSize.y;
    static UPlayUiVerification(){EditorApplication.playModeStateChanged+=Changed;}

    [MenuItem("Smokee/U 美術/33 正式場景逐句與縮放驗收")]
    public static void Start()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.GetActiveScene().isDirty){Debug.LogWarning("請先停止 Play 並保留未儲存的場景；本工具不覆蓋場景。");return;}
        SessionState.SetString("UPlayUiVerification.Previous",EditorSceneManager.GetActiveScene().path);
        SessionState.SetBool("UPlayUiVerification.Pending",true);
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/GameScene.unity");
        EditorApplication.isPlaying=true;
    }
    [MenuItem("Smokee/U 美術/34 補驗活動對話縮放與Boss輸入")]
    public static void StartBossOnly(){SessionState.SetBool("UPlayUiVerification.BossOnly",true);Start();}
    private static void Changed(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("UPlayUiVerification.Pending",false))
        {
            SessionState.SetBool("UPlayUiVerification.Pending",false);
            EditorApplication.delayCall+=Begin;
        }
        if(state==PlayModeStateChange.ExitingPlayMode)Cleanup();
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            string previous=SessionState.GetString("UPlayUiVerification.Previous","");SessionState.EraseString("UPlayUiVerification.Previous");
            if(!string.IsNullOrEmpty(previous))EditorApplication.delayCall+=()=>EditorSceneManager.OpenScene(previous);
        }
    }
    private static void Begin()
    {
        _bossOnly=SessionState.GetBool("UPlayUiVerification.BossOnly",false);SessionState.EraseBool("UPlayUiVerification.BossOnly");
        Directory.CreateDirectory(Output+"/Screenshots");Report.Clear();_checks=_failures=_pages=_dataSets=0;
        Report.AppendLine("正式 GameScene Play 測試，透過 Input System 暫時滑鼠／鍵盤送出遊戲輸入。測試時停用劇情導演，結束停止 Play，狀態不寫入正式場景。非手動完整遊玩。");
        try
        {
            _oldMouse=Mouse.current;_oldKeyboard=Keyboard.current;
            _mouse=InputSystem.AddDevice<Mouse>("UIVerificationMouse");_keyboard=InputSystem.AddDevice<Keyboard>("UIVerificationKeyboard");
            var probe=new GameObject("UIRuntimeProbe",typeof(UUiRuntimeProbe));UnityEngine.Object.DontDestroyOnLoad(probe);
            SetupView();_view.Focus();_began=Time.realtimeSinceStartup;_lastFrame=-1;Steps.Clear();Steps.Push(Run());
            UUiRuntimeProbe.GameFrame-=Tick;UUiRuntimeProbe.GameFrame+=Tick;
            Debug.Log("UI_PLAY_VERIFY_STARTED");
        }
        catch(Exception e){Report.AppendLine("測試初始化失敗："+e);Finish();}
    }
    private static void Tick()
    {
        if(!Application.isPlaying)return;
        EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup-_lastProgress>5){_lastProgress=EditorApplication.timeSinceStartup;File.WriteAllText(Output+"/目前進度.txt",$"{_status}\n資料 {_dataSets} 頁數 {_pages} 檢查 {_checks} 失敗 {_failures}\n遊戲尺寸 {Width}×{Height} frame={Time.frameCount}\n"+Report.ToString());}
        if(Time.frameCount==_lastFrame)return;_lastFrame=Time.frameCount;
        try
        {
            if(Time.realtimeSinceStartup-_began>600)throw new TimeoutException("測試逾時，停在 "+_status);
            while(Steps.Count>0)
            {
                var step=Steps.Peek();if(!step.MoveNext()){Steps.Pop();continue;}
                if(step.Current is IEnumerator nested){Steps.Push(nested);continue;}
                return;
            }
            Finish();
        }
        catch(Exception e){_failures++;Report.AppendLine("例外 "+_status+"："+e);Finish();}
    }
    private static IEnumerator Frames(int count){for(int i=0;i<count;i++)yield return null;}
    private static IEnumerator Seconds(float seconds){float end=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<end)yield return null;}
    private static void Check(bool ok,string label){_checks++;if(!ok){_failures++;Report.AppendLine("FAIL "+label);Debug.LogWarning("UI_PLAY_VERIFY_FAIL "+label);}}
    private static object Get(object obj,string name)
    {
        for(Type t=obj.GetType();t!=null;t=t.BaseType){var f=t.GetField(name,Flags|BindingFlags.DeclaredOnly);if(f!=null)return f.GetValue(obj);}
        throw new MissingFieldException(obj.GetType().Name,name);
    }
    private static void DisableDirectors()
    {
        foreach(var behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(new[]{"PrologueDirector","OpeningSequence","StoryEventDirector","StoryLocationController","DialogueInteractionDirector"}.Contains(behaviour.GetType().Name))
            {behaviour.StopAllCoroutines();behaviour.enabled=false;}
    }
    private static IEnumerator Run()
    {
        yield return Frames(8);
        var opening=UnityEngine.Object.FindFirstObjectByType<OpeningSequence>();
        var dynamicLines=new List<DialogueLine[]>();
        if(opening)foreach(var profile in (IEnumerable)Get(opening,"_passerbyProfiles"))
        {string speaker=(string)Get(profile,"roleName");string text=(string)Get(profile,"line");if(!string.IsNullOrWhiteSpace(speaker))dynamicLines.Add(new[]{new DialogueLine{Speaker=speaker,Text=text}});}
        DisableDirectors();
        // 先用真正左鍵輸入把已開始的開場對話播完，不覆蓋其完成回呼。
        for(int initial=0;DialogueUI.Instance&&DialogueUI.Instance.IsShowing&&initial<80;initial++)yield return MouseClick(false);
        Check(!DialogueUI.Instance.IsShowing,"原本的開場對話已正常結束");
        var data=AssetDatabase.FindAssets("t:DialogueData",new[]{"Assets/_Project"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x=>x).Select(AssetDatabase.LoadAssetAtPath<DialogueData>).Where(x=>x&&x.Lines.Count>0).ToArray();
        var speakers=data.SelectMany(d=>d.Lines).Concat(dynamicLines.SelectMany(x=>x)).Where(l=>!string.IsNullOrWhiteSpace(l.Speaker)).GroupBy(l=>l.Speaker).Select(g=>g.Take(2).ToArray()).ToList();
        Report.AppendLine("對話資料 "+data.Length+" 份；資料內角色："+string.Join("、",speakers.Select(x=>x[0].Speaker)));
        if(!_bossOnly)
        {
        foreach(var d in data){_status="逐句 "+d.name;yield return Dialogue(d.Lines,d.name,true);_dataSets++;}
        foreach(var lines in dynamicLines){_status="接受路線 "+lines[0].Speaker;yield return Dialogue(lines,_status,false);_dataSets++;}
        foreach(var size in new[]{new Vector2Int(1366,768),new Vector2Int(1440,900),new Vector2Int(1024,768),new Vector2Int(2560,1080)})
        {
            _status="對話縮放 "+size;SetSize(size.x,size.y);yield return Frames(8);
            Check(Width==size.x&&Height==size.y,"實際渲染尺寸 "+size+"，讀到 "+Width+"×"+Height);
            foreach(var lines in speakers)yield return Dialogue(lines,"縮放 "+size+" / "+lines[0].Speaker,false);
            CheckHearts();ScreenCapture.CaptureScreenshot(Output+"/Screenshots/DialogueAfterResize_"+size.x+"x"+size.y+".png");yield return Frames(2);
        }
        }
        // 對話仍開著時改變尺寸，驗證同一個巢狀畫布不用重開也會繼續顯示。
        foreach(var lines in speakers)
        {
            var ui=DialogueUI.Instance;bool done=false;ui.Show(lines,()=>done=true);yield return Frames(2);
            foreach(var size in new[]{new Vector2Int(1366,768),new Vector2Int(1440,900),new Vector2Int(1024,768),new Vector2Int(2560,1080)})
            {
                _status="活動對話縮放 "+lines[0].Speaker+" "+size;SetSize(size.x,size.y);yield return Frames(7);
                Check(Width==size.x&&Height==size.y,"活動對話實際尺寸 "+size);
                Check(ui.IsShowing&&((TMP_Text)Get(ui,"_dialogueText")).text==lines[0].Text,"不重開對話也保留目前句 "+_status);
                CheckRect(((GameObject)Get(ui,"_dialoguePanel")).GetComponent<RectTransform>(),_status);
                if(lines==speakers[0]&&size.x==1440){ScreenCapture.CaptureScreenshot(Output+"/Screenshots/ActiveDialogueResize.png");yield return Frames(2);}
            }
            for(int i=0;i<lines.Length;i++){yield return MouseClick(false);_pages++;}
            Check(done&&!ui.IsShowing,"縮放後仍可翻頁及完成 "+lines[0].Speaker);yield return Frames(2);
        }
        Report.AppendLine("逐句與角色縮放檢查完成，頁數 "+_pages);
        _status="正式 Boss 登場";PhaseManager.Instance.DevJumpToPhase3();
        yield return Seconds(2);
        float until=Time.realtimeSinceStartup+30;Button start=null;
        while(Time.realtimeSinceStartup<until)
        {
            start=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b=>b.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("開始挑戰")));
            if(start)break;yield return null;
        }
        Check(start,"Boss 開始挑戰按鈕存在");if(!start)yield break;
        // 呼叫正式按鈕已接好的事件，避免另造 Boss 開戰流程。
        start.onClick.Invoke();yield return Seconds(1);
        var health=UnityEngine.Object.FindFirstObjectByType<PlayerHealth>();health.DevInvincible=true;
        var bossController=BossController.Instance;Check(bossController&&bossController.State!=BossState.Inactive,"開始挑戰後 Boss 已啟動");
        if(bossController)bossController.enabled=false; // 測試期間固定 Boss，保留真實狀態、血量事件及 QTE。
        yield return InventoryAndHealth(health);
        var npcs=SmokerNPC.All.Where(n=>n&&n.IsSmoking&&n.IsVisible).ToArray();
        Check(npcs.Length>0,"正式吸菸 NPC 已出現");
        for(int i=0;i<npcs.Length;i++)
        {
            var npc=npcs[i];_status="NPC QTE "+npc.DisplayName;
            var player=UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            player.transform.position=npc.transform.position+Vector3.forward*1.5f;
            player.transform.rotation=Quaternion.LookRotation(npc.transform.position-player.transform.position);
            Physics.SyncTransforms();yield return Frames(3);
            var interactor=player.GetComponent<PlayerInteractor>();Check(ReferenceEquals(interactor.CurrentTarget,npc),"按 E 前找到正確 NPC "+npc.DisplayName);
            yield return KeyPress(Key.E);yield return Frames(3);
            Check(SmokerNPC.ActiveQte==npc,"QTE 啟動 "+npc.DisplayName);if(SmokerNPC.ActiveQte!=npc)continue;
            Check(npc.QtePresses==0,"各 NPC 的 QTE 從零開始 "+npc.DisplayName);
            var ui=UnityEngine.Object.FindFirstObjectByType<QteBarUI>();CheckRect(((GameObject)Get(ui,"_panel")).GetComponent<RectTransform>(),"QTE 面板");
            if(i==0)
            {
                foreach(var size in new[]{new Vector2Int(1440,900),new Vector2Int(1024,768),new Vector2Int(2560,1080),new Vector2Int(1366,768)})
                {SetSize(size.x,size.y);yield return Frames(7);Check(SmokerNPC.ActiveQte==npc,"縮放中 QTE 保持進行 "+size);CheckRect(((GameObject)Get(ui,"_panel")).GetComponent<RectTransform>(),"QTE 縮放 "+size);CheckBoss();CheckHearts();}
                yield return KeyPress(Key.Z);Check(npc.QtePresses==0&&npc.IsSmoking,"錯鍵不會判成功");
                ScreenCapture.CaptureScreenshot(Output+"/Screenshots/BossQTE.png");yield return Frames(2);
            }
            var letters=npc.QteComboLabels.ToArray();
            for(int letter=0;letter<letters.Length;letter++)
            {
                if(letter==letters.Length-1)Check(npc.IsSmoking&&SmokerNPC.ActiveQte==npc,"最後一個字母前不能成功 "+npc.DisplayName);
                yield return KeyPress((Key)Enum.Parse(typeof(Key),letters[letter]));
                if(letter<letters.Length-1)Check(npc.QtePresses==letter+1,"正確字母只推進一格 "+npc.DisplayName+" "+letter);
            }
            Check(npc.IsSnuffed&&!npc.IsSmoking&&SmokerNPC.ActiveQte!=npc,"完整拼完才成功 "+npc.DisplayName+" "+string.Join("",letters));
            Report.AppendLine("QTE "+npc.DisplayName+"："+string.Join("",letters)+"，時間設定 "+npc.QteDuration+" 秒");
        }
        CheckHearts();CheckBoss();ScreenCapture.CaptureScreenshot(Output+"/Screenshots/BossHUDHearts.png");yield return Frames(3);
    }
    private static IEnumerator Dialogue(IReadOnlyList<DialogueLine> lines,string label,bool back)
    {
        var ui=DialogueUI.Instance;bool done=false;int callbacks=0;ui.Show(lines,()=>{done=true;callbacks++;});yield return Frames(2);
        var panel=((GameObject)Get(ui,"_dialoguePanel")).GetComponent<RectTransform>();var body=(TMP_Text)Get(ui,"_dialogueText");
        for(int i=0;i<lines.Count;i++)
        {
            Canvas.ForceUpdateCanvases();body.ForceMeshUpdate();Check(ui.IsShowing&&body.text==(lines[i].Text??""),label+" 正確顯示第 "+i+" 句");
            CheckRect(panel,label+" 對話框");CheckRect(body.rectTransform,label+" 本文");Check(!body.isTextOverflowing,label+" 文字不超框 "+i);
            var portrait=(Image)Get(ui,"_portraitImage");var face=lines[i].Portrait?lines[i].Portrait:UArtPortraitCatalog.Resolve(lines[i].Speaker);
            if(!string.IsNullOrWhiteSpace(lines[i].Speaker)&&face)Check(portrait.gameObject.activeInHierarchy&&portrait.sprite==face,label+" 人物頭像 "+i);
            if(i==1&&back)
            {
                yield return MouseClick(true);Check(body.text==(lines[0].Text??""),label+" 右鍵回看上一句");
                yield return MouseClick(false);Check(body.text==(lines[1].Text??""),label+" 左鍵回到目前句");
            }
            _pages++;yield return MouseClick(false);
        }
        Check(done&&callbacks==1&&!ui.IsShowing,label+" 尾句完成回呼一次並關閉");yield return Frames(2);
    }
    private static IEnumerator MouseClick(bool right)
    {
        var state=new MouseState{position=new Vector2(Width*.5f,Height*.85f)};
        InputSystem.QueueStateEvent(_mouse,state.WithButton(right?MouseButton.Right:MouseButton.Left));yield return Frames(2);
        InputSystem.QueueStateEvent(_mouse,new MouseState{position=state.position});yield return Frames(2);
    }
    private static IEnumerator KeyPress(Key key)
    {
        InputSystem.QueueStateEvent(_keyboard,new KeyboardState(key));yield return Frames(2);
        InputSystem.QueueStateEvent(_keyboard,new KeyboardState());yield return Frames(2);
    }
    private static IEnumerator InventoryAndHealth(PlayerHealth health)
    {
        _status="背包與愛心血量";var inv=Inventory.Instance;
        inv.SetCount(ItemType.NicotinePatch,3);inv.SetCount(ItemType.NicotineGum,2);inv.SetCount(ItemType.NicotineSpray,1);yield return Frames(4);
        var hotbar=HotbarUI.Instance;var bar=(RectTransform)Get(hotbar,"_bar");CheckRect(bar,"Boss 背包顯示");
        foreach(var size in new[]{new Vector2Int(1366,768),new Vector2Int(1440,900),new Vector2Int(1024,768),new Vector2Int(2560,1080)})
        {
            SetSize(size.x,size.y);yield return Frames(8);CheckRect(bar,"背包縮放 "+size);CheckBoss();CheckHearts();
            var counts=(TMP_Text[])Get(hotbar,"_counts");Check(counts[0].text.Contains("3")&&counts[1].text.Contains("2"),"背包數量同步 "+size);
            var old=inv.SelectedItem;inv.SelectNext(1);yield return Frames(3);Check(inv.SelectedItem!=old,"切換道具 "+size);
            var legacy=UnityEngine.Object.FindObjectsByType<InventoryUI>(FindObjectsSortMode.None);Check(legacy.All(v=>v.GetComponent<CanvasGroup>()&&v.GetComponent<CanvasGroup>().alpha==0),"Boss 背包沒有舊欄重疊 "+size);
        }
        health.DevInvincible=false;health.TakeDamage(25);health.DevInvincible=true;yield return Frames(3);
        var hearts=UnityEngine.Object.FindFirstObjectByType<UHealthHearts>();Check(Mathf.Abs(hearts.DisplayedRatio-health.CurrentHp/health.MaxHp)<.001f,"受傷愛心依真實血量更新");
        for(int i=0;i<4&&inv.SelectedItem!=ItemType.NicotinePatch;i++)inv.SelectNext(1);
        int before=inv.GetCount(ItemType.NicotinePatch);inv.TryUseSelected();yield return Frames(3);Check(inv.GetCount(ItemType.NicotinePatch)==before-1,"使用貼片後數量更新");
        Check(Mathf.Abs(hearts.DisplayedRatio-health.CurrentHp/health.MaxHp)<.001f,"回血愛心同步");
        for(int i=0;i<4&&inv.SelectedItem!=ItemType.NicotineSpray;i++)inv.SelectNext(1);
        inv.TryUseSelected();yield return Frames(2);
        var cooldown=(Image)Get(hotbar,"_cooldown");Check(inv.Effects.SprayCooldownRemaining>0&&cooldown.fillAmount>0,"噴霧冷卻覆蓋顯示");
        yield return Seconds(inv.Effects.SprayCooldown+.15f);Check(inv.Effects.SprayCooldownRemaining<=0&&cooldown.fillAmount<.01f,"冷卻完成覆蓋清除");
    }
    private static void CheckBoss()
    {
        var ui=UnityEngine.Object.FindFirstObjectByType<BossHealthBar>();if(!ui){Check(false,"Boss 血條元件存在");return;}
        CheckRect(((GameObject)Get(ui,"_panel")).GetComponent<RectTransform>(),"Boss 血條可見");
        var fill=(Image)Get(ui,"_fill");Check(fill.enabled&&Mathf.Abs(fill.fillAmount-BossHealth.Instance.CurrentHp/BossHealth.Instance.MaxHp)<.01f,"Boss 血量比例同步");
    }
    private static void CheckHearts()
    {
        var hearts=UnityEngine.Object.FindFirstObjectByType<UHealthHearts>();Check(hearts,"愛心存在");if(!hearts)return;
        CheckRect(hearts.rectTransform,"愛心可見");var p=new Vector3[4];hearts.rectTransform.GetWorldCorners(p);
        var bar=HotbarUI.Instance?(RectTransform)Get(HotbarUI.Instance,"_bar"):null;
        if(bar&&bar.gameObject.activeInHierarchy){var b=new Vector3[4];bar.GetWorldCorners(b);Check(p[0].y>b[1].y,"愛心位於道具欄上方且不重疊");}
        Check(hearts.rectTransform.rect.width<=180&&hearts.rectTransform.rect.height<=26,"愛心尺寸精簡");
    }
    private static void CheckRect(RectTransform rect,string label)
    {
        var canvas=rect.GetComponentInParent<Canvas>();var camera=canvas.rootCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.rootCanvas.worldCamera;
        var corners=new Vector3[4];rect.GetWorldCorners(corners);var points=corners.Select(p=>RectTransformUtility.WorldToScreenPoint(camera,p)).ToArray();
        Check(rect.gameObject.activeInHierarchy&&rect.lossyScale.x>.001f&&rect.lossyScale.y>.001f&&rect.rect.width>0&&rect.rect.height>0,label+" 有有效尺寸");
        Check(points.All(p=>p.x>=-2&&p.x<=Width+2&&p.y>=-2&&p.y<=Height+2),label+" 在螢幕內");
    }
    private static void SetupView()
    {
        var assembly=typeof(Editor).Assembly;_viewType=assembly.GetType("UnityEditor.GameView",true);_view=EditorWindow.GetWindow(_viewType);
        _originalSize=(int)_viewType.GetProperty("selectedSizeIndex",Flags).GetValue(_view);_originalLow=(bool)_viewType.GetProperty("lowResolutionForAspectRatios",Flags).GetValue(_view);
        var sizesType=assembly.GetType("UnityEditor.GameViewSizes",true);var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);var sizes=singleton.GetProperty("instance",BindingFlags.Public|BindingFlags.Static).GetValue(null);
        _sizeGroup=sizesType.GetProperty("currentGroup",Flags).GetValue(sizes);AddedSizes.Clear();
        var displayMethod=_sizeGroup.GetType().GetMethod("GetDisplayTexts");
        if(displayMethod!=null){var labels=(string[])displayMethod.Invoke(_sizeGroup,null);for(int i=0;i<labels.Length;i++)if(labels[i].Contains("UI驗收"))AddedSizes.Add(i);}
        _viewType.GetProperty("lowResolutionForAspectRatios",Flags).SetValue(_view,false);
    }
    private static void SetSize(int width,int height)
    {
        _view.Focus();var groupType=_sizeGroup.GetType();int total=(int)groupType.GetMethod("GetTotalCount").Invoke(_sizeGroup,null);int index=-1;
        var get=groupType.GetMethod("GetGameViewSize");
        for(int i=0;i<total;i++){var size=get.Invoke(_sizeGroup,new object[]{i});var t=size.GetType();if((int)t.GetProperty("width").GetValue(size)==width&&(int)t.GetProperty("height").GetValue(size)==height){index=i;break;}}
        if(index<0)
        {
            var t=typeof(Editor).Assembly.GetType("UnityEditor.GameViewSize",true);var ctor=t.GetConstructors(Flags).First(c=>c.GetParameters().Length==4);
            var kind=Enum.Parse(ctor.GetParameters()[0].ParameterType,"FixedResolution");var size=ctor.Invoke(new object[]{kind,width,height,"UI驗收 "+width+"×"+height});
            groupType.GetMethod("AddCustomSize").Invoke(_sizeGroup,new[]{size});index=total;AddedSizes.Add(index);
        }
        _viewType.GetMethod("SizeSelectionCallback",Flags).Invoke(_view,new object[]{index,null});
        float min=(float)_viewType.GetProperty("minScale",Flags).GetValue(_view);_viewType.GetMethod("SnapZoom",Flags).Invoke(_view,new object[]{min});_view.Repaint();
    }
    private static void Finish()
    {
        Report.AppendLine($"完成：資料 {_dataSets} 份，頁數 {_pages}，檢查 {_checks}，失敗 {_failures}；停在 {_status}");
        File.WriteAllText(Output+"/實際驗收.txt",Report.ToString());Debug.Log($"UI_PLAY_VERIFY_DONE datasets={_dataSets} pages={_pages} checks={_checks} failures={_failures} status={_status}");
        Cleanup();EditorApplication.isPlaying=false;
    }
    private static void Cleanup()
    {
        UUiRuntimeProbe.GameFrame-=Tick;Steps.Clear();
        if(_mouse!=null&&_mouse.added)InputSystem.RemoveDevice(_mouse);if(_keyboard!=null&&_keyboard.added)InputSystem.RemoveDevice(_keyboard);
        if(_oldMouse!=null&&_oldMouse.added)_oldMouse.MakeCurrent();if(_oldKeyboard!=null&&_oldKeyboard.added)_oldKeyboard.MakeCurrent();_mouse=null;_keyboard=null;
        try
        {
            if(_view&&_sizeGroup!=null)
            {
                _viewType.GetMethod("SizeSelectionCallback",Flags).Invoke(_view,new object[]{_originalSize,null});
                int builtin=(int)_sizeGroup.GetType().GetMethod("GetBuiltinCount").Invoke(_sizeGroup,null);
                foreach(int i in AddedSizes.OrderByDescending(x=>x))_sizeGroup.GetType().GetMethod("RemoveCustomSize").Invoke(_sizeGroup,new object[]{i});
                _viewType.GetProperty("lowResolutionForAspectRatios",Flags).SetValue(_view,_originalLow);_viewType.GetMethod("SnapZoom",Flags).Invoke(_view,new object[]{1f});_view.Repaint();
            }
        }
        catch(Exception e){Debug.LogWarning("UI 測試還原預覽設定："+e.Message);}
        _sizeGroup=null;AddedSizes.Clear();
    }
}
#endif
