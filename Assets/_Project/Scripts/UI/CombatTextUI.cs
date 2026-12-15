using System.Collections.Generic;
using TMPro;
using UnityEngine;
/// <summary>顯示實際淨化增量及 BOSS 傷害；不自行計分、扣血。</summary>
public sealed class CombatTextUI : MonoBehaviour
{
    [Tooltip("沿用專案字型。") ] public TMP_FontAsset Font;
    private sealed class FloatText{public TMP_Text Text;public float Time,Duration;public Vector2 Origin;}
    private readonly List<FloatText> _pool=new List<FloatText>();
    private RectTransform _canvas;
    private GameManager _manager;
    private BossHealth _boss;
    /// <summary>場景唯一戰鬥飄字（避免重複 Interfaces 造成多次飄出「淨化 +4%」）。</summary>
    public static CombatTextUI Instance { get; private set; }
    /// <summary>目前可見飄字數量。</summary>
    public int VisibleCount{get;private set;}
    private FloatText _activePurifyText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance && Instance != this) { enabled = false; return; }
        Instance = this;
        _canvas = CUIBuilder.Canvas(transform, "CombatTextCanvas", 160);
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void Bind()
    {
        if(_manager!=GameManager.Instance){if(_manager)_manager.OnPurificationAdded-=Purified;_manager=GameManager.Instance;if(_manager)_manager.OnPurificationAdded+=Purified;}
        if(_boss!=BossHealth.Instance){if(_boss)_boss.OnBossDamaged-=Damaged;_boss=BossHealth.Instance;if(_boss)_boss.OnBossDamaged+=Damaged;}
    }
    private void Purified(int units,PurificationSource source)
    {
        if(source!=PurificationSource.Monster||units<=0)return;
        string msg="淨化 +"+(units/10f).ToString("0.#")+"%";
        // 畫面上同時只保留一個「淨化 +%」飄字，避免重疊冒出多個
        if(_activePurifyText!=null&&_activePurifyText.Time>0)
        {
            _activePurifyText.Origin=new Vector2(0,90);
            _activePurifyText.Time=_activePurifyText.Duration=1f;
            _activePurifyText.Text.text=msg;
            _activePurifyText.Text.color=new Color(.45f,1,.7f,1f);
            _activePurifyText.Text.gameObject.SetActive(true);
            return;
        }
        _activePurifyText=Spawn(msg,new Vector2(0,90),1,new Color(.45f,1,.7f));
    }
    private void Damaged(float amount,DamageSource source)
    {
        if(amount<=0||!_boss||!Camera.main)return;Vector3 p=Camera.main.WorldToScreenPoint(_boss.DamageNumberPoint);if(p.z<=0)return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas,p,null,out Vector2 local);Spawn("−"+amount.ToString("0.#"),local,.8f,new Color(1,.9f,.45f));
    }
    private FloatText Spawn(string text,Vector2 position,float duration,Color color)
    {
        FloatText f=_pool.Find(x=>x.Time<=0);
        if(f==null){if(_pool.Count>=32)return null;f=new FloatText{Text=CUIBuilder.Text(_canvas,"FloatText",new Vector2(500,80),Vector2.zero,"",36,Font)};_pool.Add(f);}
        f.Origin=position+new Vector2(Random.Range(-25,25),Random.Range(-10,10));f.Time=f.Duration=duration;f.Text.text=text;f.Text.color=color;f.Text.gameObject.SetActive(true);
        return f;
    }
    private void Update()
    {
        Bind();VisibleCount=0;bool paused=Time.timeScale<=0||(_manager&&_manager.State==GameState.Paused);
        foreach(var f in _pool){if(f.Time<=0)continue;VisibleCount++;if(!paused)f.Time=Mathf.Max(0,f.Time-Time.unscaledDeltaTime);f.Text.rectTransform.anchoredPosition=f.Origin+Vector2.up*(1-f.Time/f.Duration)*80;Color c=f.Text.color;c.a=f.Time/f.Duration;f.Text.color=c;if(f.Time<=0)f.Text.gameObject.SetActive(false);}
    }
    private void OnDisable(){if(_manager)_manager.OnPurificationAdded-=Purified;if(_boss)_boss.OnBossDamaged-=Damaged;_manager=null;_boss=null;foreach(var f in _pool){f.Time=0;if(f.Text)f.Text.gameObject.SetActive(false);}}
}
