using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 場景路燈與黃昏氛圍設定工具：
/// 1. 收回並清除先前臨時建立的 SceneLighting_Enhancement 燈光。
/// 2. 自動尋找場景中所有實際的路燈模型（SM_LPC_Street_LampStreetColumn_01），直接把暖黃色 Point Light 加在每一盞路燈的燈頭上！
/// 3. 在編輯器立即預覽與 BOSS 戰相同的黃昏光線（遊戲全程由 PhaseLighting 維持黃昏，淨化成功後由 EndingCutsceneDirector 轉為晴朗白天）。
/// </summary>
public static class SceneLightingEnhancer
{
    private const string OldRootName = "SceneLighting_Enhancement";
    private const string LampLightChildName = "StreetLamp_RealLight";

    [MenuItem("Smokee/B - 場景佈置與音效/收回舊補光並將燈光加在場景實際路燈上（全程黃昏）")]
    public static void AttachLightsToRealStreetLamps()
    {
        // 1. 收回剛剛臨時加的 SceneLighting_Enhancement
        GameObject oldRoot = FindSceneObject(OldRootName);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        // 2. 找到場景中所有實際的路燈（SM_LPC_Street_LampStreetColumn_01），把暖黃點光源明確掛在每盞路燈燈頭上
        var activeScene = EditorSceneManager.GetActiveScene();
        int lampCount = 0;
        Color warmLampColor = new Color(1.0f, 0.78f, 0.42f);

        foreach (GameObject rootObj in activeScene.GetRootGameObjects())
        {
            foreach (Transform tr in rootObj.GetComponentsInChildren<Transform>(true))
            {
                if (tr == null || !tr.gameObject.activeInHierarchy) continue;
                if (!IsRealStreetLamp(tr)) continue;

                // 若之前已經掛過 StreetLamp_RealLight 就先更新它，不重複建立
                Transform existing = tr.Find(LampLightChildName);
                GameObject lightGo;
                if (existing != null)
                {
                    lightGo = existing.gameObject;
                    Undo.RecordObject(lightGo.transform, "Update Street Lamp Light");
                }
                else
                {
                    lightGo = new GameObject(LampLightChildName);
                    lightGo.transform.SetParent(tr, false);
                    Undo.RegisterCreatedObjectUndo(lightGo, "Add Street Lamp Light");
                }

                // 精準算這盞路燈的燈頭頂端位置（往下縮 0.25m 剛好在燈罩正下方）
                Renderer[] rends = tr.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                    Vector3 headWorld = new Vector3(b.center.x, b.max.y - 0.25f, b.center.z);
                    lightGo.transform.position = headWorld;
                }
                else
                {
                    lightGo.transform.localPosition = new Vector3(0f, 3.8f, 0f);
                }

                Light light = lightGo.GetComponent<Light>();
                if (light == null) light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = warmLampColor;
                light.intensity = 22.0f;
                light.range = 18.0f;
                light.shadows = LightShadows.None;
                EditorUtility.SetDirty(lightGo);
                lampCount++;
            }
        }

        // 3. 在編輯器套用與 BOSS 戰相同的黃昏主太陽與環境光預覽（淨化成功轉白天的結局設定維持不變）
        Light mainSun = FindMainSunLight();
        if (mainSun != null)
        {
            Undo.RecordObject(mainSun, "Apply Dusk Sun Preview");
            RenderSettings.sun = mainSun;
            mainSun.transform.rotation = Quaternion.Euler(9f, 120f, 0f);
            mainSun.color = new Color(1f, 0.55f, 0.3f);
            mainSun.intensity = 0.9f;
            mainSun.shadows = LightShadows.Soft;
            mainSun.shadowStrength = 0.78f;
            EditorUtility.SetDirty(mainSun);
        }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.45f, 0.42f, 0.55f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.45f, 0.38f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.18f, 0.18f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.8f, 0.58f, 0.45f);
        RenderSettings.fogDensity = 0.013f;

        EditorSceneManager.MarkSceneDirty(activeScene);

        string msg =
            $"✔ 已完成：\n\n" +
            $"1. 已收回先前的 {OldRootName} 補光。\n" +
            $"2. 已在場景中 {lampCount} 盞實際路燈的燈頭上，各別掛上暖黃色路燈光源（{LampLightChildName}）。\n" +
            "3. 全程遊戲光線已改為與 BOSS 戰相同的黃昏氛圍，淨化成功後的白天結局轉換完全保留不變！\n\n" +
            "記得按 Ctrl + S 儲存 GameScene 喔！";
        Debug.Log("[SceneLightingEnhancer]\n" + msg);
        EditorUtility.DisplayDialog("路燈與黃昏氛圍設定完成", msg, "太棒了");
    }

    private static bool IsRealStreetLamp(Transform tr)
    {
        string n = tr.name;
        if (!n.Contains("LampStreetColumn")) return false;
        // 避免抓到同一個路燈 prefab 裡面的子網格，只抓最外層路燈根物件
        if (tr.parent != null && tr.parent.name.Contains("LampStreetColumn")) return false;
        return true;
    }

    private static Light FindMainSunLight()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (l != null && l.type == LightType.Directional) return l;
        }
        return null;
    }

    private static GameObject FindSceneObject(string name)
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        }
        return null;
    }
}
