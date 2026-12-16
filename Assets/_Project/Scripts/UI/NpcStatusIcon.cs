using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>B 掛到故事 NPC，依流程切換求救與獎勵圖示。</summary>
public sealed class NpcStatusIcon : MonoBehaviour
{
    [Tooltip("沿用專案字型。") ] public TMP_FontAsset Font;
    [Tooltip("頭頂位置偏移。") ] public Vector3 Offset=new Vector3(0,2.5f,0);
    [Tooltip("求救圖示文字，可替換為美術圖。") ] public string HelpGlyph="!";
    [Tooltip("獎勵圖示文字，可替換為美術圖。") ] public string RewardGlyph="禮";
    private TMP_Text _icon;
    private Image _art;
    private RectTransform _canvas;
    /// <summary>目前顯示狀態。</summary>
    public NpcIconState State{get;private set;}
    private void Awake(){_canvas=CUIBuilder.Canvas(transform,"NpcIconCanvas",140);_icon=CUIBuilder.Text(_canvas,"State",new Vector2(90,90),Vector2.zero,"",48,Font);_icon.gameObject.SetActive(false);_art=CUIBuilder.Image(_icon.transform,"UArtStatus",new Vector2(90,90),Vector2.zero,Color.white);_art.preserveAspect=true;_art.raycastTarget=false;}
    /// <summary>由故事流程設定求救、獎勵或隱藏。</summary>
    public void SetState(NpcIconState state){State=state;if(_art){_art.sprite=UArtTheme.Art(state==NpcIconState.NeedsHelp?"help":"reward");_art.enabled=_art.sprite;}if(_icon){_icon.text=_art&&_art.sprite?"":state==NpcIconState.NeedsHelp?HelpGlyph:RewardGlyph;_icon.color=state==NpcIconState.NeedsHelp?new Color(1,.8f,.25f):new Color(.4f,1,.65f);}}
    private void LateUpdate()
    {
        Camera cam=Camera.main;Vector3 screen=cam?cam.WorldToScreenPoint(transform.position+Offset):Vector3.back;
        _icon.gameObject.SetActive(State!=NpcIconState.None&&screen.z>0);
        if(screen.z>0){RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas,screen,null,out Vector2 local);_icon.rectTransform.anchoredPosition=local;}
    }
}
