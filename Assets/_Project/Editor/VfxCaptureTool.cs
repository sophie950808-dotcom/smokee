using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 淨化特效截圖工具（A，V05／V07／V11／V12／V13／V14）。
/// 選單「Tools/Smokee/A - V 淨化特效：截圖全部」：在一個看不見的暫存場景裡依時間播放每個特效，
/// 每個特效存成一張 PNG（上排深色背景、下排灰色背景，左到右是時間順序），
/// 存在專案根目錄的 VfxCaptures/（已加進 .gitignore，不會被提交）。
/// 選單「Tools/Smokee/A - V 淨化特效：截圖 V13 V14」只截 V13、V14。
/// 不會修改目前開著的場景，也不會修改任何 Prefab。
/// </summary>
public static class VfxCaptureTool
{
    private const int FrameSize = 320;
    private const string OutputFolderName = "VfxCaptures";

    private static readonly Color DarkBackground = new Color(0.12f, 0.13f, 0.15f);
    private static readonly Color GrayBackground = new Color(0.55f, 0.56f, 0.58f);

    private enum Reference { None, Person, Floor, PersonAndFloor }

    private class Shot
    {
        public string FileName;
        public string PrefabPath;
        public float Scale = 1f;
        public float[] Times;
        public Vector3 FxPosition;
        public Vector3 FxForward = Vector3.forward;
        public Vector3 CameraPosition;
        public Vector3 LookAt;
        public Reference Reference;
    }

    [MenuItem("Tools/Smokee/A - V 淨化特效：截圖全部")]
    public static void CaptureAll()
    {
        List<Shot> shots = new List<Shot>
        {
            new Shot
            {
                FileName = "V05_FX_PurifyHit_菸怪", PrefabPath = PurifyFxBuilder.HitPrefabPath, Scale = 1f,
                Times = new[] { 0.02f, 0.05f, 0.1f, 0.18f, 0.28f },
                FxPosition = new Vector3(0f, 1f, 0f), CameraPosition = new Vector3(0f, 1.2f, -2.2f), LookAt = new Vector3(0f, 1f, 0f),
                Reference = Reference.None
            },
            new Shot
            {
                FileName = "V05_FX_PurifyHit_BOSS1.5倍", PrefabPath = PurifyFxBuilder.HitPrefabPath, Scale = 1.5f,
                Times = new[] { 0.02f, 0.05f, 0.1f, 0.18f, 0.28f },
                FxPosition = new Vector3(0f, 1f, 0f), CameraPosition = new Vector3(0f, 1.2f, -2.2f), LookAt = new Vector3(0f, 1f, 0f),
                Reference = Reference.None
            },
            new Shot
            {
                FileName = "V11_FX_SprayMist_側面", PrefabPath = PurifyFxBuilder.SprayPrefabPath, Scale = 1f,
                Times = new[] { 0.03f, 0.1f, 0.2f, 0.35f, 0.55f },
                FxPosition = new Vector3(0f, 1.2f, 0f), FxForward = Vector3.forward,
                CameraPosition = new Vector3(2.4f, 1.4f, 1.0f), LookAt = new Vector3(0f, 1.2f, 1.0f),
                Reference = Reference.None
            },
            new Shot
            {
                FileName = "V11_FX_SprayMist_第一人稱", PrefabPath = PurifyFxBuilder.SprayPrefabPath, Scale = 1f,
                Times = new[] { 0.03f, 0.1f, 0.2f, 0.35f, 0.55f },
                FxPosition = new Vector3(0.15f, 1.45f, 0.45f), FxForward = Vector3.forward,
                CameraPosition = new Vector3(0f, 1.6f, 0f), LookAt = new Vector3(0f, 1.55f, 3f),
                Reference = Reference.Floor
            },
            new Shot
            {
                FileName = "V12_FX_PatchHeal_第三人稱", PrefabPath = PurifyFxBuilder.PatchPrefabPath, Scale = 1f,
                Times = new[] { 0.1f, 0.3f, 0.5f, 0.8f, 1.1f },
                FxPosition = Vector3.zero, CameraPosition = new Vector3(0f, 2.0f, -3.4f), LookAt = new Vector3(0f, 0.9f, 0f),
                Reference = Reference.PersonAndFloor
            },
            new Shot
            {
                FileName = "V07_FX_TutorialGlow_發光位置", PrefabPath = PurifyFxBuilder.TutorialPrefabPath, Scale = 1f,
                Times = new[] { 0.2f, 0.6f, 1.0f, 1.4f, 1.8f },
                FxPosition = Vector3.zero, CameraPosition = new Vector3(0f, 2.6f, -5.0f), LookAt = new Vector3(0f, 0.4f, 0f),
                Reference = Reference.PersonAndFloor
            },
            new Shot
            {
                FileName = "V07_FX_TutorialGlow_菸怪0.5倍", PrefabPath = PurifyFxBuilder.TutorialPrefabPath, Scale = 0.5f,
                Times = new[] { 0.2f, 0.6f, 1.0f, 1.4f, 1.8f },
                FxPosition = Vector3.zero, CameraPosition = new Vector3(0f, 1.6f, -3.0f), LookAt = new Vector3(0f, 0.4f, 0f),
                Reference = Reference.Floor
            }
        };
        shots.AddRange(GumAndSnuffShots());
        CaptureShots(shots);
    }

    [MenuItem("Tools/Smokee/A - V 淨化特效：截圖 V13 V14")]
    public static void CaptureGumAndSnuff()
    {
        CaptureShots(GumAndSnuffShots());
    }

    // V13 光環用清除半徑 15 公尺（= 遊戲裡的大小）；人形方塊高 1.8 公尺、地板 16 × 16 公尺，用來比大小
    private static List<Shot> GumAndSnuffShots()
    {
        return new List<Shot>
        {
            new Shot
            {
                FileName = "V13_FX_GumClearRing_半徑15_斜上方", PrefabPath = PurifyFxBuilder.GumRingPrefabPath, Scale = 15f,
                Times = new[] { 0.05f, 0.15f, 0.3f, 0.5f, 0.7f },
                FxPosition = Vector3.zero, CameraPosition = new Vector3(0f, 22f, -26f), LookAt = new Vector3(0f, 0f, 0f),
                Reference = Reference.PersonAndFloor
            },
            new Shot
            {
                FileName = "V13_FX_GumClearRing_半徑15_第一人稱", PrefabPath = PurifyFxBuilder.GumRingPrefabPath, Scale = 15f,
                Times = new[] { 0.05f, 0.15f, 0.3f, 0.5f, 0.7f },
                FxPosition = Vector3.zero, CameraPosition = new Vector3(0f, 1.3f, 0f), LookAt = new Vector3(0f, 0.3f, 6f),
                Reference = Reference.Floor
            },
            new Shot
            {
                FileName = "V13_FX_GumClearPuff_煙霧區光點", PrefabPath = PurifyFxBuilder.GumPuffPrefabPath, Scale = 1f,
                Times = new[] { 0.05f, 0.15f, 0.3f, 0.55f, 0.8f },
                FxPosition = new Vector3(0f, 0.4f, 0f), CameraPosition = new Vector3(0f, 1.6f, -3.2f), LookAt = new Vector3(0f, 0.6f, 0f),
                Reference = Reference.Floor
            },
            new Shot
            {
                FileName = "V14_FX_SnuffSpark_近看", PrefabPath = PurifyFxBuilder.SnuffPrefabPath, Scale = 1f,
                Times = new[] { 0.03f, 0.1f, 0.2f, 0.35f, 0.55f },
                FxPosition = new Vector3(0f, 1.35f, 0f), CameraPosition = new Vector3(0.1f, 1.45f, -0.7f), LookAt = new Vector3(0f, 1.42f, 0f),
                Reference = Reference.None
            },
            new Shot
            {
                FileName = "V14_FX_SnuffSpark_第一人稱1.5公尺", PrefabPath = PurifyFxBuilder.SnuffPrefabPath, Scale = 1f,
                Times = new[] { 0.03f, 0.1f, 0.2f, 0.35f, 0.55f },
                FxPosition = new Vector3(0.25f, 1.35f, -0.3f), // 吸菸者身體前方、右手邊（不要被人形方塊擋住） CameraPosition = new Vector3(0f, 1.3f, -1.5f), LookAt = new Vector3(0f, 1.35f, 0f),
                Reference = Reference.PersonAndFloor
            }
        };
    }

    private static void CaptureShots(List<Shot> shots)
    {
        string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputFolderName);
        Directory.CreateDirectory(folder);

        int saved = 0;
        for (int i = 0; i < shots.Count; i++)
        {
            EditorUtility.DisplayProgressBar("淨化特效截圖", shots[i].FileName, (float)i / shots.Count);
            try
            {
                if (Capture(shots[i], folder))
                {
                    saved++;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError("[VfxCaptureTool] 截圖失敗：" + shots[i].FileName + "\n" + e);
            }
        }
        EditorUtility.ClearProgressBar();

        Debug.Log($"[VfxCaptureTool] 已存 {saved}/{shots.Count} 張截圖到 {folder}（上排深色背景、下排灰色背景，左到右時間順序）");
    }

    private static bool Capture(Shot shot, string folder)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(shot.PrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[VfxCaptureTool] 找不到 " + shot.PrefabPath + "，請先執行「V 淨化特效：建立全部」或「建立 V13 V14」。");
            return false;
        }

        Scene scene = EditorSceneManager.NewPreviewScene();
        List<Object> temp = new List<Object>();
        RenderTexture rt = null;
        Texture2D sheet = null;
        RenderTexture previousActive = RenderTexture.active;
        try
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.SetPositionAndRotation(shot.FxPosition, Quaternion.LookRotation(shot.FxForward));

            PurifyFx fx = instance.GetComponent<PurifyFx>();
            if (fx != null)
            {
                fx.ApplySettings(shot.Scale);
            }
            ParticleSystem ps = instance.GetComponent<ParticleSystem>();
            if (ps == null)
            {
                Debug.LogWarning("[VfxCaptureTool] " + shot.PrefabPath + " 的根物件沒有 ParticleSystem。");
                return false;
            }

            AddReferenceObjects(shot.Reference, scene, temp);

            GameObject camGo = EditorUtility.CreateGameObjectWithHideFlags("VfxCaptureCamera", HideFlags.HideAndDontSave, typeof(Camera));
            SceneManager.MoveGameObjectToScene(camGo, scene);
            temp.Add(camGo);
            Camera cam = camGo.GetComponent<Camera>();
            cam.enabled = false;
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 100f;
            camGo.transform.position = shot.CameraPosition;
            camGo.transform.LookAt(shot.LookAt);

            rt = new RenderTexture(FrameSize, FrameSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;

            int columns = shot.Times.Length;
            sheet = new Texture2D(FrameSize * columns, FrameSize * 2, TextureFormat.RGB24, false);
            Color[] backgrounds = { DarkBackground, GrayBackground };
            for (int row = 0; row < 2; row++)
            {
                cam.backgroundColor = backgrounds[row];
                int destY = row == 0 ? FrameSize : 0; // 圖片原點在左下：深色在上排
                for (int col = 0; col < columns; col++)
                {
                    ps.Simulate(shot.Times[col], true, true, true);
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, FrameSize, FrameSize), col * FrameSize, destY);
                }
            }
            sheet.Apply();

            string timeText = string.Join("_", System.Array.ConvertAll(shot.Times, t => t.ToString("0.00")));
            string path = Path.Combine(folder, shot.FileName + "__秒數_" + timeText + ".png");
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            return true;
        }
        finally
        {
            RenderTexture.active = previousActive;
            if (rt != null)
            {
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            if (sheet != null)
            {
                Object.DestroyImmediate(sheet);
            }
            foreach (Object o in temp)
            {
                if (o != null)
                {
                    Object.DestroyImmediate(o);
                }
            }
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // 參考物件：灰色人形（1.8 公尺高的方塊）和地板，方便看特效大小（網格用程式產生，不讀內建資源）
    private static void AddReferenceObjects(Reference reference, Scene scene, List<Object> temp)
    {
        if (reference == Reference.None)
        {
            return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            return;
        }

        if (reference == Reference.Floor || reference == Reference.PersonAndFloor)
        {
            Material floorMat = new Material(shader);
            floorMat.SetColor("_BaseColor", new Color(0.3f, 0.31f, 0.33f));
            floorMat.SetFloat("_Cull", 0f);
            temp.Add(floorMat);
            Mesh floor = MakeBox(new Vector3(16f, 0.02f, 16f));
            temp.Add(floor);
            temp.Add(AddMeshObject(floor, "Floor", floorMat, new Vector3(0f, -0.01f, 0f), scene));
        }

        if (reference == Reference.Person || reference == Reference.PersonAndFloor)
        {
            Material personMat = new Material(shader);
            personMat.SetColor("_BaseColor", new Color(0.42f, 0.42f, 0.45f));
            personMat.SetFloat("_Cull", 0f);
            temp.Add(personMat);
            Mesh person = MakeBox(new Vector3(0.5f, 1.8f, 0.3f));
            temp.Add(person);
            temp.Add(AddMeshObject(person, "Person", personMat, new Vector3(0f, 0.9f, 0f), scene));
        }
    }

    private static GameObject AddMeshObject(Mesh mesh, string name, Material mat, Vector3 position, Scene scene)
    {
        GameObject go = EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.HideAndDontSave, typeof(MeshFilter), typeof(MeshRenderer));
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = position;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // 以原點為中心的方塊網格
    private static Mesh MakeBox(Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3[] c =
        {
            new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
            new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z)
        };
        int[] tris =
        {
            0, 2, 1, 0, 3, 2,   // 前
            5, 6, 7, 5, 7, 4,   // 後
            4, 7, 3, 4, 3, 0,   // 左
            1, 2, 6, 1, 6, 5,   // 右
            3, 7, 6, 3, 6, 2,   // 上
            4, 0, 1, 4, 1, 5    // 下
        };
        Mesh mesh = new Mesh { name = "VfxCaptureBox", hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = c;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
