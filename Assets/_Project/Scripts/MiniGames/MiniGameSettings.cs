using System;
using System.Collections.Generic;
using UnityEngine;
/// <summary>三個小互動的美術、詞組、年份與回憶；資料和操作分離。</summary>
[CreateAssetMenu(menuName="菸菸一熄/3.0/小互動設定")]
public sealed class MiniGameSettings : ScriptableObject
{
    [Serializable] public sealed class WordRound
    {
        [TextArea, Tooltip("朋友的原句。") ] public string Challenge;
        [Tooltip("可拖曳的詞組；允許重複文字。") ] public string[] Tokens;
        [Tooltip("正確內容及順序，不以詞組索引判定。") ] public string[] Answer;
        [TextArea, Tooltip("回合提示。") ] public string Hint;
        [Tooltip("完成後女孩說的話。") ] public string Spoken;
    }
    [Serializable] public sealed class Photo
    {
        [Tooltip("照片年份。") ] public string Year;
        [Tooltip("可替換的照片。") ] public Sprite Art;
        [Tooltip("沒有照片美術時的內容標籤。") ] public string Caption;
        [TextArea, Tooltip("放好時的回憶台詞。") ] public string Memory;
    }
    [Header("塗色")]
    [Tooltip("原有線稿，可獨立替換。") ] public Texture2D LineArt;
    [Tooltip("完成彩圖，尺寸需與線稿一致。") ] public Texture2D ColorArt;
    [Tooltip("可塗範圍，白色可塗；留空使用畫紙。") ] public Texture2D PaintMask;
    [Range(.1f,1),Tooltip("自動補完門檻。") ] public float FinishCoverage=.8f;
    [Range(2,24),Tooltip("網格筆刷半徑。") ] public int BrushRadius=6;
    [Tooltip("蠟筆調色盤。") ] public Color[] Palette={new Color(.94f,.55f,.35f),new Color(.35f,.68f,.46f),new Color(.35f,.60f,.83f),new Color(.92f,.75f,.32f)};
    [TextArea,Tooltip("完成字跡。") ] public string ColoringMessage="希望爸爸健康快樂";
    [Header("文字重組")]
    [Tooltip("依序三回合。") ] public List<WordRound> Rounds=new List<WordRound>();
    [TextArea,Tooltip("錯誤提示。") ] public string WrongAnswerHint="再想想看，哪些話才是女孩真正想說的？";
    [Header("金婚相簿")]
    [Tooltip("三張照片和回憶。") ] public List<Photo> Photos=new List<Photo>();
    [Tooltip("今年留白的年份。") ] public string EmptyYear="2026";
    [TextArea,Tooltip("完成字跡。") ] public string AlbumMessage="老伴，五十年了，我還想再陪你走很久。";
    [Tooltip("第四幕自動翻頁後的四句對話。") ] public DialogueData AlbumDialogue;
}
