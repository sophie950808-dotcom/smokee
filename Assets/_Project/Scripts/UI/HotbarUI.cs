using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>只讀背包及 A 的可用狀態，第三階段滑入三格快捷欄。</summary>
public sealed class HotbarUI : MonoBehaviour
{
    [Tooltip("沿用道具圖片與名稱。") ] public HealthItemData[] Items;
    [Tooltip("沿用專案字型。") ] public TMP_FontAsset Font;
    [Tooltip("第一、二階段的既有背包顯示，僅隱藏其 CanvasGroup。") ] public InventoryUI LegacyView;
    [Range(0,1),Tooltip("貼片綠光的 HP 比例門檻。") ] public float LowHpRatio=.6f;
    private RectTransform _bar;
    private readonly Image[] _icons=new Image[3],_frames=new Image[3];
    private readonly TMP_Text[] _counts=new TMP_Text[3],_cross=new TMP_Text[3];
    private readonly float[] _flash=new float[3];
    // A21（A 代改）：目前用滾輪選到的格子畫亮色外框並稍微放大，讓玩家看得出選到哪一個（DECISIONS 3.0-R9 保留滾輪＋右鍵）
    private readonly Outline[] _selectOutlines=new Outline[3];
    [Tooltip("A21：目前選取格子的外框顏色。")] public Color SelectedOutlineColor=new Color(1f,.85f,.3f,1f);
    private Image _cooldown;
    private PhaseManager _phase;
    private GameManager _manager;
    private CanvasGroup _legacy;
    private float _legacyAlpha;
    private bool _legacyBlocks,_legacyInteract,_visible;
    private float _slide;
    /// <summary>場景快捷欄。</summary>
    public static HotbarUI Instance{get;private set;}
    private void Awake()
    {
        if(Instance&&Instance!=this){enabled=false;return;}Instance=this;
        var canvas=CUIBuilder.Canvas(transform,"HotbarCanvas",130);_bar=CUIBuilder.Rect(canvas,"Hotbar",new Vector2(650,150),new Vector2(0,-650));
        string[] labels={"回血 30","清煙霧區","遠程攻擊"};
        for(int i=0;i<3;i++)
        {
            var frame=CUIBuilder.Image(_bar,"Slot"+(i+1),new Vector2(190,140),new Vector2((i-1)*220,0),new Color(.1f,.17f,.18f,.95f));_frames[i]=frame;
            _selectOutlines[i]=frame.gameObject.AddComponent<Outline>();_selectOutlines[i].effectDistance=new Vector2(6,-6);_selectOutlines[i].enabled=false;
            _icons[i]=CUIBuilder.Image(frame.transform,"Icon",new Vector2(68,68),new Vector2(0,15),Color.white);
            CUIBuilder.Text(frame.transform,"Key",new Vector2(45,40),new Vector2(-68,42),(i+1).ToString(),27,Font);
            CUIBuilder.Text(frame.transform,"Label",new Vector2(190,40),new Vector2(0,-46),labels[i],24,Font);
            _counts[i]=CUIBuilder.Text(frame.transform,"Count",new Vector2(70,40),new Vector2(55,35),"",25,Font);
            _cross[i]=CUIBuilder.Text(frame.transform,"Empty",new Vector2(90,80),new Vector2(0,12),"×",65,Font);_cross[i].color=new Color(.7f,.7f,.7f);
        }
        _cooldown=CUIBuilder.Image(_frames[2].transform,"Cooldown",new Vector2(70,70),new Vector2(0,15),new Color(0,0,0,.7f));
        _cooldown.sprite=CUIBuilder.SolidSprite;_cooldown.type=Image.Type.Filled;_cooldown.fillMethod=Image.FillMethod.Radial360;
        if(LegacyView){_legacy=LegacyView.GetComponent<CanvasGroup>();if(!_legacy)_legacy=LegacyView.gameObject.AddComponent<CanvasGroup>();_legacyAlpha=_legacy.alpha;_legacyBlocks=_legacy.blocksRaycasts;_legacyInteract=_legacy.interactable;}
        _bar.gameObject.SetActive(false);
    }
    private void OnEnable(){Bind();}
    private void Bind()
    {
        if(_phase!=PhaseManager.Instance){if(_phase)_phase.OnBossFightStarted-=Show;_phase=PhaseManager.Instance;if(_phase)_phase.OnBossFightStarted+=Show;}
        if(_manager!=GameManager.Instance){if(_manager){_manager.OnPhase3Retry-=Hide;_manager.OnGameEnded-=Ended;}_manager=GameManager.Instance;if(_manager){_manager.OnPhase3Retry+=Hide;_manager.OnGameEnded+=Ended;}}
    }
    private void Show(){_visible=true;_slide=0;_bar.gameObject.SetActive(true);if(_legacy){_legacy.alpha=0;_legacy.blocksRaycasts=false;_legacy.interactable=false;}}
    private void Hide(){_visible=false;if(_bar)_bar.gameObject.SetActive(false);RestoreLegacy();}
    private void Ended(ScoreResult result){Hide();}
    private void RestoreLegacy(){if(_legacy){_legacy.alpha=_legacyAlpha;_legacy.blocksRaycasts=_legacyBlocks;_legacy.interactable=_legacyInteract;}}
    /// <summary>由動態提示要求格子短暫閃光。</summary>
    public void FlashSlot(int oneBased){if(oneBased>=1&&oneBased<=3)_flash[oneBased-1]=2f;}
    private void Update()
    {
        Bind();if(!_visible)return;_slide=Mathf.Min(1,_slide+Time.unscaledDeltaTime*2.5f);_bar.anchoredPosition=new Vector2(0,Mathf.Lerp(-650,-430,1-Mathf.Pow(1-_slide,3)));
        Inventory inv=Inventory.Instance;PlayerEffects effects=inv?inv.Effects:null;PlayerHealth hp=effects?effects.GetComponent<PlayerHealth>():null;
        ItemType[] types={ItemType.NicotinePatch,ItemType.NicotineGum,ItemType.NicotineSpray};
        for(int i=0;i<3;i++)
        {
            var data=System.Array.Find(Items??System.Array.Empty<HealthItemData>(),x=>x&&x.Type==types[i]);int count=inv?inv.GetCount(types[i]):0;
            _icons[i].sprite=data?data.Icon:null;_icons[i].color=count>0&&effects&&effects.IsItemUsable(types[i])?Color.white:new Color(.4f,.4f,.4f,.5f);
            if(!_icons[i].sprite&&count>0){Color[] placeholder={new Color(.45f,.8f,.6f),new Color(.7f,.8f,.95f),new Color(.9f,.8f,.45f)};_icons[i].color=effects&&effects.IsItemUsable(types[i])?placeholder[i]:placeholder[i]*.5f;}
            _cross[i].gameObject.SetActive(count==0);_counts[i].text=i==2&&count>0?"∞":count.ToString();
            _flash[i]=Mathf.Max(0,_flash[i]-Time.unscaledDeltaTime);
            bool glow=count>0&&((i==0&&hp&&hp.MaxHp>0&&hp.CurrentHp/hp.MaxHp<LowHpRatio)||(i==1&&effects&&effects.NearbySmokeZoneCount>0)||_flash[i]>0);
            bool selected=inv&&inv.SelectedItem==types[i];
            _selectOutlines[i].enabled=selected;_selectOutlines[i].effectColor=SelectedOutlineColor;
            _frames[i].rectTransform.localScale=Vector3.one*(selected?1.08f:1f);
            _frames[i].color=glow?Color.Lerp(new Color(.1f,.27f,.19f),new Color(.25f,.8f,.45f),.5f+.5f*Mathf.Sin(Time.unscaledTime*6)):new Color(.1f,.17f,.18f,.95f);
        }
        _cooldown.fillAmount=effects&&effects.SprayCooldown>0?Mathf.Clamp01(effects.SprayCooldownRemaining/effects.SprayCooldown):0;
    }
    private void OnDisable(){if(_phase)_phase.OnBossFightStarted-=Show;if(_manager){_manager.OnPhase3Retry-=Hide;_manager.OnGameEnded-=Ended;}_phase=null;_manager=null;Hide();}
    private void OnDestroy(){if(Instance==this)Instance=null;}
}
