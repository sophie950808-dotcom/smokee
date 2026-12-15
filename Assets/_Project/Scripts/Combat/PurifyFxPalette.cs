using UnityEngine;

/// <summary>
/// 淨化特效共用顏色（V05、V07、V11、V12、V13、V14 共用）。
/// 整體風格：白色光為主，帶一點淡綠、淡青，代表「淨化」，和灰色的菸怪對比。
/// 資產位置：Assets/_Project/VFX/Purify/PurifyFxPalette.asset（由「Tools/Smokee/A - V 淨化特效」選單建立）。
/// </summary>
[CreateAssetMenu(fileName = "PurifyFxPalette", menuName = "Smokee/淨化特效顏色設定")]
public class PurifyFxPalette : ScriptableObject
{
    [Header("共用顏色（改這裡，所有淨化特效一起變）")]
    [Tooltip("中心白光：閃光、光暈的顏色")]
    [SerializeField] private Color _core = new Color(1f, 1f, 1f, 1f);

    [Tooltip("淡薄荷綠：光點、光圈的主要顏色")]
    [SerializeField] private Color _mint = new Color(0.78f, 1f, 0.90f, 1f);

    [Tooltip("淡青：和淡薄荷綠混在一起，讓光點有一點變化")]
    [SerializeField] private Color _cyan = new Color(0.75f, 0.96f, 1f, 1f);

    [Tooltip("霧氣：噴霧的白色淨化霧（偏白、帶一點青）")]
    [SerializeField] private Color _mist = new Color(0.93f, 0.99f, 1f, 1f);

    [Tooltip("畫面邊緣綠光（V12 回血）。透明度在 HealEdgeGlow 另外調")]
    [SerializeField] private Color _edgeGlow = new Color(0.55f, 1f, 0.72f, 1f);

    [Tooltip("（V14）捏熄菸蒂時迸出的小火星顏色（暖橘）。想和其他淨化特效一樣偏白，就改淡一點")]
    [SerializeField] private Color _ember = new Color(1f, 0.62f, 0.30f, 1f);

    /// <summary>中心白光。</summary>
    public Color Core => _core;
    /// <summary>淡薄荷綠。</summary>
    public Color Mint => _mint;
    /// <summary>淡青。</summary>
    public Color Cyan => _cyan;
    /// <summary>噴霧的淨化霧顏色。</summary>
    public Color Mist => _mist;
    /// <summary>畫面邊緣綠光顏色。</summary>
    public Color EdgeGlow => _edgeGlow;
    /// <summary>（V14）捏熄菸蒂的小火星顏色。</summary>
    public Color Ember => _ember;

    /// <summary>依顏色角色取得顏色（MintCyan 回傳淡薄荷綠，隨機混色由呼叫端處理）。</summary>
    public Color Get(PurifyColorRole role)
    {
        switch (role)
        {
            case PurifyColorRole.Mint: return _mint;
            case PurifyColorRole.Cyan: return _cyan;
            case PurifyColorRole.Mist: return _mist;
            case PurifyColorRole.MintCyan: return _mint;
            case PurifyColorRole.Ember: return _ember;
            default: return _core;
        }
    }
}

/// <summary>粒子層使用共用設定裡的哪一個顏色。MintCyan = 淡薄荷綠和淡青隨機混；Ember = 捏熄菸蒂的火星（V14）。</summary>
public enum PurifyColorRole { Core, Mint, Cyan, Mist, MintCyan, Ember }
