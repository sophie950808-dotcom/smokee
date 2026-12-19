using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>【A，2026-12-20】在 GameScene 建立外圍車流（AmbientTraffic）。重新執行會先刪掉舊的再建；不要車流就刪掉 AmbientTraffic 物件。</summary>
public static class A1220TrafficTool
{
    private const string ObjectName = "AmbientTraffic";
    private const string VehicleFolder = "Assets/LowPolyCityFree/Prefabs/07_Vehicles/";
    private const string MaterialFolder = "Assets/_Project/Materials/Traffic";

    [MenuItem("Tools/Smokee/A - 12-20 外圍馬路：加入車流")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("外圍車流", "請先停止 Play 再執行。", "好");
            return;
        }

        GameObject roads = GameObject.Find("ExpandedRoadNetwork_S10");
        List<GameObject> cars = new List<GameObject>();
        foreach (string name in new[] { "CarSaloonBase", "CarHatchFiveDoor", "VanSmallPanel" })
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VehicleFolder + "SM_LPC_Vehicle_" + name + "_01.prefab");
            if (prefab != null) cars.Add(prefab);
        }
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (roads == null || cars.Count == 0 || unlit == null)
        {
            EditorUtility.DisplayDialog("外圍車流", "找不到外圍馬路、車子素材或材質 Shader，沒有修改任何東西。\n請確認打開的是 GameScene。", "好");
            return;
        }

        // 路面高度：量一段外圍直路
        float roadY = 0.126f;
        foreach (Renderer renderer in roads.GetComponentsInChildren<Renderer>())
        {
            if (renderer.transform.name.StartsWith("Road_") || (renderer.transform.parent != null && renderer.transform.parent.name.StartsWith("Road_")))
            {
                roadY = renderer.bounds.max.y;
                break;
            }
        }

        GameObject old = GameObject.Find(ObjectName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        GameObject go = new GameObject(ObjectName);
        Undo.RegisterCreatedObjectUndo(go, "加入外圍車流");

        SerializedObject so = new SerializedObject(go.AddComponent<AmbientTraffic>());
        SerializedProperty list = so.FindProperty("_carPrefabs");
        list.arraySize = cars.Count;
        for (int i = 0; i < cars.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = cars[i];
        so.FindProperty("_truckPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(VehicleFolder + "SM_LPC_Vehicle_TruckRigidBox_01.prefab");
        so.FindProperty("_headlightMaterial").objectReferenceValue = GetMaterial("M_Traffic_Headlight", new Color(1f, 0.95f, 0.75f), unlit);
        so.FindProperty("_tailDimMaterial").objectReferenceValue = GetMaterial("M_Traffic_TailDim", new Color(0.45f, 0.04f, 0.04f), unlit);
        so.FindProperty("_tailBrightMaterial").objectReferenceValue = GetMaterial("M_Traffic_TailBright", new Color(1f, 0.12f, 0.08f), unlit);
        so.FindProperty("_indicatorMaterial").objectReferenceValue = GetMaterial("M_Traffic_Indicator", new Color(1f, 0.6f, 0.1f), unlit);
        so.FindProperty("_roadY").floatValue = roadY;
        so.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log("[12-20] 外圍車流已建立，路面高度 " + roadY.ToString("F3"), go);
        EditorUtility.DisplayDialog("外圍車流完成", "已建立 " + ObjectName + "（黃線是行車路線），車子按 Play 才會出現。\n請按 Ctrl + S 儲存場景。", "好");
    }

    private static Material GetMaterial(string name, Color color, Shader shader)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(MaterialFolder).Replace('\\', '/'), Path.GetFileName(MaterialFolder));
        material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
