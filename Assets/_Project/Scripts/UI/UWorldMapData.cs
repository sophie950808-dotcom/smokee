using UnityEngine;
/// <summary>從正式場景道路繪製的地圖底圖與世界範圍，沒有遊戲狀態副本。</summary>
public sealed class UWorldMapData:ScriptableObject
{
    public Sprite Streets;
    public Vector2 Center;
    public Vector2 Size;
}
