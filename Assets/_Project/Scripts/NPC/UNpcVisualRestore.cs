using UnityEngine;
/// <summary>恢復 NPC 模型時保留原本隱藏的佔位幾何，不把膠囊遮在角色上。</summary>
public static class UNpcVisualRestore
{
    /// <summary>只恢復現有可用的角色顯示，沒有外觀時仍保留原有備援。</summary>
    public static void Restore(GameObject npc)
    {
        if(!npc)return;bool hasSkin=false;foreach(var skin in npc.GetComponentsInChildren<SkinnedMeshRenderer>(true))if(skin.sharedMesh&&skin.enabled)hasSkin=true;
        foreach(var renderer in npc.GetComponentsInChildren<MeshRenderer>(true))
        {
            var filter=renderer.GetComponent<MeshFilter>();bool rootPrimitive=renderer.transform==npc.transform&&filter&&filter.sharedMesh&&(filter.sharedMesh.name=="Capsule"||filter.sharedMesh.name=="Cube"||filter.sharedMesh.name=="Sphere");
            if(hasSkin&&rootPrimitive)renderer.enabled=false;
        }
    }
}
