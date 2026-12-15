using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// D08–D12 故事道具的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
///
/// D12 藏寶圖（選單「Tools/Smokee/A - D12 藏寶圖圖片設定到故事三」）：
///   1. 找 Assets/_Project/Materials/Items/Textures/Tex_Item_TreasureMap.png。
///      還沒有正式圖片時，自動產生一張「暫代圖」（泛黃底色＋外框＋紅色 ✕，沒有文字）。
///   2. 套用圖片匯入設定：Default、不縮放成 2 的次方（保持 3:2 不變形）、Clamp、不產生 Mipmap。
///   3. 把圖片填進故事三資料（Story3_GrandmaAndGrandpa.asset）的「Notice 提示視窗」步驟的 Image 欄位，
///      故事三最後跳出「獲得家傳藏寶圖」時就會顯示這張圖。
///   ※ 不會重跑 B 的 B23Story3Setup（避免蓋掉 B 手動改過的內容），只改這一個欄位。
///   ※ 正式圖片畫好後：用檔案總管把同名檔案蓋過去（.meta 保留，引用不會斷），回 Unity 再執行一次這個選單。
///
/// D10、D11 手機（選單「Tools/Smokee/A - D10-D11 建立手機」）：
///   Item_Phone_Girl（女孩，粉紅手機殼）、Item_Phone_Grandpa（阿公，深藍手機殼），兩支共用同一個 Mesh。
///   尺寸：寬 8 × 高 16 × 厚 1 公分（真實比例，不放大）。
///   方向：螢幕朝 +Z、手機上端朝 +Y；根物件 = 手機正中央（手掌握的位置）。
///   子物件 Model：手機本體（側面與背面 = 手機殼材質，正面 = 黑色邊框，背面左上有鏡頭凸起）。
///   子物件 Screen：螢幕（7 × 14 公分，比例 1:2，貼圖 512 × 1024），URP/Unlit 材質，看起來像在發亮。
///   螢幕貼圖還沒有時，自動產生暫代圖（已經存在就不覆蓋，你換上的正式圖會保留）。
///
/// D11 阿公的 AI 短劇（選單「Tools/Smokee/A - D11 產生短劇畫面並設定阿公手機」）：
///   用路人 Passerby04（阿梅）、Passerby01（麥可）在獨立的預覽場景擺姿勢、加字幕，拍成 3 張 512 × 1024 PNG：
///   Tex_Item_PhoneScreen_Drama_01（兩人對峙「阿梅，妳竟然是……！？」）、_02（阿梅大特寫「三年了麥可，我終於找到你」）、
///   _03（「下集更精彩」）。不會動到目前開著的場景。
///   接著把阿公手機的螢幕材質換成第 1 張，並在 Item_Phone_Grandpa 的 Screen 掛上 PhoneScreenSlideshow（輪播）。
///   內容是本組原創；角色模型來自 Hodaart 素材包（Standard Unity Asset Store EULA，可以用在作品裡）。
/// </summary>
public static class StoryPropTools
{
    private const string TextureFolder = "Assets/_Project/Materials/Items/Textures";
    private const string TreasureMapPath = TextureFolder + "/Tex_Item_TreasureMap.png";
    private const string Story3Path = "Assets/_Project/ScriptableObjects/Story3_GrandmaAndGrandpa.asset";

    // 暫代圖尺寸（3:2，和正式圖建議尺寸相同）
    private const int PlaceholderWidth = 1536;
    private const int PlaceholderHeight = 1024;

    /// <summary>把藏寶圖圖片（沒有就先產生暫代圖）設定到故事三的 Notice 提示視窗。</summary>
    [MenuItem("Tools/Smokee/A - D12 藏寶圖圖片設定到故事三")]
    public static void SetupTreasureMapNotice()
    {
        StoryEventData story3 = AssetDatabase.LoadAssetAtPath<StoryEventData>(Story3Path);
        if (story3 == null)
        {
            EditorUtility.DisplayDialog("D12 藏寶圖", "找不到故事三資料：\n" + Story3Path + "\n\n沒有修改任何東西。", "好");
            return;
        }

        int noticeIndex = story3.Steps.FindIndex(s => s != null && s.Type == StoryStepType.Notice);
        if (noticeIndex < 0)
        {
            EditorUtility.DisplayDialog("D12 藏寶圖", "故事三資料裡找不到 Notice（提示視窗）步驟，沒有修改任何東西。", "好");
            return;
        }

        bool hasImage = File.Exists(TreasureMapPath);
        string message = hasImage
            ? "會把 " + TreasureMapPath + "\n設定到故事三第 " + (noticeIndex + 1) + " 步（「" + story3.Steps[noticeIndex].Prompt + "」）的圖片欄位。"
            : "還沒有正式藏寶圖，會先產生一張暫代圖：\n" + TreasureMapPath +
              "\n（泛黃底色＋紅色 ✕，沒有文字）\n\n再設定到故事三第 " + (noticeIndex + 1) + " 步（「" + story3.Steps[noticeIndex].Prompt + "」）的圖片欄位。";
        if (!EditorUtility.DisplayDialog("D12 藏寶圖", message + "\n\n要繼續嗎？", "繼續", "取消")) return;

        if (!hasImage) CreatePlaceholder(TreasureMapPath);
        ApplyImportSettings(TreasureMapPath);

        Texture2D map = AssetDatabase.LoadAssetAtPath<Texture2D>(TreasureMapPath);
        if (map == null)
        {
            EditorUtility.DisplayDialog("D12 藏寶圖", "圖片載入失敗：" + TreasureMapPath + "\n請確認檔案是 PNG，並把 Console 的錯誤訊息貼給 Claude。", "好");
            return;
        }

        Undo.RecordObject(story3, "D12 藏寶圖圖片");
        story3.Steps[noticeIndex].Image = map;
        EditorUtility.SetDirty(story3);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("D12 藏寶圖",
            "完成！" + (hasImage ? "" : "（目前是暫代圖）") + "\n\n" +
            "故事三第 " + (noticeIndex + 1) + " 步的提示視窗會顯示：" + TreasureMapPath + "\n\n" +
            "正式圖片畫好後，用同樣的檔名蓋過去，再執行一次這個選單。", "好");
        Selection.activeObject = story3;
    }

    // ─────────────────────────── D10、D11 手機 ───────────────────────────

    private const string ModelFolder = "Assets/_Project/Models/Items";
    private const string MaterialFolder = "Assets/_Project/Materials/Items";
    private const string PrefabFolder = "Assets/_Project/Prefabs/Items";
    private const string MedicalScreenPath = TextureFolder + "/Tex_Item_PhoneScreen_MedicalApp.png";
    private const string DramaScreenPath = TextureFolder + "/Tex_Item_PhoneScreen_Drama_Placeholder.png";

    // 手機尺寸（公分）
    private const float PhoneWidthCm = 8f, PhoneHeightCm = 16f, PhoneDepthCm = 1f, PhoneCornerCm = 1f;
    private const float ScreenWidthCm = 7f, ScreenHeightCm = 14f;
    private const int ScreenTexWidth = 512, ScreenTexHeight = 1024;

    private static Vector3 Cm(float x, float y, float z) => new Vector3(x, y, z) * 0.01f;

    /// <summary>建立（或重新產生）女孩與阿公的手機：共用 Mesh、各自的手機殼與螢幕材質、兩個 Prefab。</summary>
    [MenuItem("Tools/Smokee/A - D10-D11 建立手機")]
    public static void CreatePhones()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (lit == null || unlit == null)
        {
            EditorUtility.DisplayDialog("建立手機", "找不到 URP 的 Lit 或 Unlit Shader，已取消。請確認專案使用 URP。", "好");
            return;
        }

        bool exists = File.Exists(PrefabPath("Item_Phone_Girl")) || File.Exists(PrefabPath("Item_Phone_Grandpa"));
        if (exists && !EditorUtility.DisplayDialog("建立手機",
                "手機的 Prefab 已經存在。要重新產生模型與 Prefab 嗎？\n\n" +
                "・Prefab 的 GUID 不變，已經用到它的地方不會斷掉\n" +
                "・你在 Prefab 裡手動加的子物件會被覆蓋\n" +
                "・材質與螢幕貼圖已經存在就不覆蓋（保留你調過的顏色與換上的圖）",
                "重新產生", "取消"))
        {
            return;
        }

        EnsureFolder(ModelFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(PrefabFolder);
        EnsureFolder(TextureFolder);

        // 螢幕貼圖（沒有才產生暫代圖）
        if (!File.Exists(MedicalScreenPath)) WriteTexture(MedicalScreenPath, DrawMedicalAppScreen());
        if (!File.Exists(DramaScreenPath)) WriteTexture(DramaScreenPath, DrawDramaPlaceholderScreen());
        ApplyScreenImportSettings(MedicalScreenPath);
        ApplyScreenImportSettings(DramaScreenPath);

        // 共用 Mesh
        Mesh body = SaveMesh(BuildPhoneBodyMesh());
        Mesh screen = SaveMesh(BuildPhoneScreenMesh());

        // 材質
        Material bezel = GetOrCreateLit("M_Item_PhoneBezel", new Color(0.08f, 0.08f, 0.09f), 0.2f, 0.8f);
        Material caseGirl = GetOrCreateLit("M_Item_PhoneCase_Girl", new Color(0.96f, 0.62f, 0.74f), 0f, 0.45f);
        Material caseGrandpa = GetOrCreateLit("M_Item_PhoneCase_Grandpa", new Color(0.16f, 0.24f, 0.42f), 0f, 0.4f);
        Material screenGirl = GetOrCreateUnlit("M_Item_PhoneScreen_Girl", AssetDatabase.LoadAssetAtPath<Texture2D>(MedicalScreenPath));
        Material screenGrandpa = GetOrCreateUnlit("M_Item_PhoneScreen_Grandpa", AssetDatabase.LoadAssetAtPath<Texture2D>(DramaScreenPath));

        SavePhonePrefab("Item_Phone_Girl", body, screen, caseGirl, bezel, screenGirl);
        SavePhonePrefab("Item_Phone_Grandpa", body, screen, caseGrandpa, bezel, screenGrandpa);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("建立手機",
            "完成！已產生 Item_Phone_Girl（粉紅）、Item_Phone_Grandpa（深藍），放在 " + PrefabFolder + "。\n\n" +
            "・螢幕朝 +Z（藍色箭頭）、上端朝 +Y（綠色箭頭），中心點在手機正中央\n" +
            "・螢幕目前是暫代圖：女孩 = 看診 App 示意，阿公 = 短劇暫代（D11 輪播時再換）\n" +
            "・手機殼顏色在 " + MaterialFolder + " 的 M_Item_PhoneCase_○○ 可以直接改",
            "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Item_Phone_Girl"));
    }

    private static void SavePhonePrefab(string name, Mesh body, Mesh screen, Material caseMat, Material bezel, Material screenMat)
    {
        var root = new GameObject(name);

        var model = new GameObject("Model");
        model.transform.SetParent(root.transform, false);
        model.AddComponent<MeshFilter>().sharedMesh = body;
        model.AddComponent<MeshRenderer>().sharedMaterials = new[] { caseMat, bezel };

        var screenGo = new GameObject("Screen");
        screenGo.transform.SetParent(root.transform, false);
        screenGo.AddComponent<MeshFilter>().sharedMesh = screen;
        var screenRenderer = screenGo.AddComponent<MeshRenderer>();
        screenRenderer.sharedMaterial = screenMat;
        screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (name == "Item_Phone_Grandpa") SetSlideshowFrames(screenGo, LoadDramaFrames()); // D11：已經產生過短劇畫面就自動掛上輪播

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(name));
        Object.DestroyImmediate(root);
    }

    /// <summary>
    /// 手機本體：圓角長方形（XY 平面）沿 Z 擠出，z = −0.5～+0.5 公分。
    /// SubMesh 0 = 手機殼（側面、背面），SubMesh 1 = 黑色（正面邊框、鏡頭凸起）。平面著色（低多邊形風格）。
    /// </summary>
    private static Mesh BuildPhoneBodyMesh()
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var tris = new[] { new List<int>(), new List<int>() };

        void Tri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-16f) return;
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) { (b, c) = (c, b); n = -n; }
            n /= n.magnitude;
            int start = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            tris[sub].Add(start); tris[sub].Add(start + 1); tris[sub].Add(start + 2);
        }

        void Box(int sub, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + new Vector3(x * h.x, y * h.y, z * h.z);
            Vector3[] c = { P(-1,-1,-1), P(1,-1,-1), P(1,1,-1), P(-1,1,-1), P(-1,-1,1), P(1,-1,1), P(1,1,1), P(-1,1,1) };
            int[,] faces = { {0,1,2,3}, {4,5,6,7}, {0,4,7,3}, {1,5,6,2}, {0,1,5,4}, {3,2,6,7} };
            for (int f = 0; f < 6; f++)
            {
                Tri(sub, c[faces[f,0]], c[faces[f,1]], c[faces[f,2]], center);
                Tri(sub, c[faces[f,0]], c[faces[f,2]], c[faces[f,3]], center);
            }
        }

        // 圓角長方形外框（每個角 4 段）
        var outline = new List<Vector2>();
        float hx = PhoneWidthCm * 0.5f - PhoneCornerCm, hy = PhoneHeightCm * 0.5f - PhoneCornerCm;
        Vector2[] corners = { new Vector2(hx, hy), new Vector2(-hx, hy), new Vector2(-hx, -hy), new Vector2(hx, -hy) };
        const int cornerSegments = 4;
        for (int c = 0; c < 4; c++)
        {
            for (int k = 0; k <= cornerSegments; k++)
            {
                float a = (90f * c + 90f * k / cornerSegments) * Mathf.Deg2Rad;
                outline.Add(corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * PhoneCornerCm);
            }
        }

        float zFront = PhoneDepthCm * 0.5f, zBack = -PhoneDepthCm * 0.5f;
        Vector3 inside = Vector3.zero;
        Vector3 frontMid = Cm(0f, 0f, zFront), backMid = Cm(0f, 0f, zBack);
        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 p = outline[i], q = outline[(i + 1) % outline.Count];
            Vector3 pf = Cm(p.x, p.y, zFront), qf = Cm(q.x, q.y, zFront);
            Vector3 pb = Cm(p.x, p.y, zBack), qb = Cm(q.x, q.y, zBack);
            Tri(1, frontMid, pf, qf, inside);   // 正面（黑色邊框，螢幕另外蓋在上面）
            Tri(0, backMid, pb, qb, inside);    // 背面（手機殼）
            Tri(0, pf, qf, qb, inside);         // 側面（手機殼）
            Tri(0, pf, qb, pb, inside);
        }

        // 背面左上的鏡頭凸起（從背面看在左上：x 為正、y 為正）
        Box(1, Cm(2.2f, 5.8f, zBack - 0.1f), Cm(2.4f, 2.4f, 0.2f));

        var mesh = new Mesh { name = "Mesh_Item_Phone" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, new List<Vector2>(new Vector2[verts.Count]));
        mesh.subMeshCount = 2;
        mesh.SetTriangles(tris[0], 0);
        mesh.SetTriangles(tris[1], 1);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>螢幕：7 × 14 公分的長方形，貼在正面外 0.06 公分，朝 +Z，UV 0～1（貼圖不變形）。</summary>
    private static Mesh BuildPhoneScreenMesh()
    {
        float hw = ScreenWidthCm * 0.5f, hh = ScreenHeightCm * 0.5f, z = PhoneDepthCm * 0.5f + 0.06f;
        var mesh = new Mesh { name = "Mesh_Item_PhoneScreen" };
        mesh.SetVertices(new List<Vector3> { Cm(-hw, -hh, z), Cm(hw, -hh, z), Cm(hw, hh, z), Cm(-hw, hh, z) });
        mesh.SetNormals(new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
        // 從正面（+Z 那一側）看過來時，+X 在畫面左邊，所以 U 要反過來（x = −hw 對 U = 1），圖才不會左右顛倒
        mesh.SetUVs(0, new List<Vector2> { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) });
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // ─────────────────────────── D11 阿公的 AI 短劇畫面 ───────────────────────────

    private const string DramaFrameFormat = TextureFolder + "/Tex_Item_PhoneScreen_Drama_{0:00}.png";
    private const int DramaFrameCount = 3;
    private const string AmeiPrefabPath = "Assets/_Project/Prefabs/Characters/Passersby/CharacterVisual_Passerby04.prefab";   // 阿梅：年輕女性
    private const string MichaelPrefabPath = "Assets/_Project/Prefabs/Characters/Passersby/CharacterVisual_Passerby01.prefab"; // 麥可：上班族男
    private const string IdleClipPath = "Assets/Hodaart/HodaartLowPolyCharacterCollection3/Animations/Idle.anim";
    private const string GreetingClipPath = "Assets/Hodaart/HodaartLowPolyCharacterCollection3/Animations/Greeting.anim";
    private const string CaptionFontPath = "Assets/_Project/UI/Fonts/NotoSansTC-VariableFont_wght.ttf";
    private const int CaptionFontSize = 96;
    private const float CaptionCharacterSize = 0.01f;

    /// <summary>產生 3 張短劇畫面，設定阿公手機的螢幕材質，並在 Item_Phone_Grandpa 掛上輪播。</summary>
    [MenuItem("Tools/Smokee/A - D11 產生短劇畫面並設定阿公手機")]
    public static void CreateDramaFrames()
    {
        GameObject amei = AssetDatabase.LoadAssetAtPath<GameObject>(AmeiPrefabPath);
        GameObject michael = AssetDatabase.LoadAssetAtPath<GameObject>(MichaelPrefabPath);
        AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        AnimationClip greeting = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreetingClipPath);
        Font font = AssetDatabase.LoadAssetAtPath<Font>(CaptionFontPath);
        if (amei == null || michael == null || font == null)
        {
            EditorUtility.DisplayDialog("D11 短劇畫面",
                "找不到需要的檔案，已取消：\n" +
                (amei == null ? AmeiPrefabPath + "\n" : "") +
                (michael == null ? MichaelPrefabPath + "\n" : "") +
                (font == null ? CaptionFontPath + "\n" : ""), "好");
            return;
        }
        if (!File.Exists(PrefabPath("Item_Phone_Grandpa")))
        {
            EditorUtility.DisplayDialog("D11 短劇畫面", "還沒有阿公的手機。請先執行「Tools/Smokee/A - D10-D11 建立手機」。", "好");
            return;
        }
        if (!EditorUtility.DisplayDialog("D11 短劇畫面",
                "會產生（或覆蓋）3 張短劇畫面：\n" + string.Format(DramaFrameFormat, 1) + " 到 _03\n\n" +
                "並把阿公手機（Item_Phone_Grandpa）的螢幕改成輪播。不會動到目前開著的場景。\n\n要繼續嗎？",
                "繼續", "取消"))
        {
            return;
        }

        EnsureFolder(TextureFolder);
        var frames = new List<Texture2D>();
        AnimationMode.StartAnimationMode();
        try
        {
            RenderDramaShot1(string.Format(DramaFrameFormat, 1), amei, michael, idle, greeting, font);
            RenderDramaShot2(string.Format(DramaFrameFormat, 2), amei, idle, font);
            RenderDramaShot3(string.Format(DramaFrameFormat, 3), font);
        }
        finally
        {
            AnimationMode.StopAnimationMode();
        }

        for (int i = 1; i <= DramaFrameCount; i++)
        {
            string path = string.Format(DramaFrameFormat, i);
            AssetDatabase.ImportAsset(path);
            ApplyScreenImportSettings(path);
        }
        frames.AddRange(LoadDramaFrames());

        // 阿公手機的螢幕材質：編輯時（還沒按 Play）先顯示第 1 張
        Material screenGrandpa = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/M_Item_PhoneScreen_Grandpa.mat");
        if (screenGrandpa != null && frames.Count > 0)
        {
            screenGrandpa.SetTexture("_BaseMap", frames[0]);
            screenGrandpa.mainTexture = frames[0];
            EditorUtility.SetDirty(screenGrandpa);
        }

        // 在 Prefab 的 Screen 掛上輪播
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath("Item_Phone_Grandpa"));
        try
        {
            Transform screen = root.transform.Find("Screen");
            if (screen != null) SetSlideshowFrames(screen.gameObject, frames);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath("Item_Phone_Grandpa"));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("D11 短劇畫面",
            "完成！已產生 " + frames.Count + " 張短劇畫面，放在 " + TextureFolder + "。\n\n" +
            "・請在 Project 視窗點圖片檢查：角色姿勢、字幕有沒有被切到\n" +
            "・Item_Phone_Grandpa 的 Screen 已掛上 PhoneScreenSlideshow（每張 2 秒，可在 Inspector 調）\n" +
            "・角色若是 T 字姿勢（雙手平舉），代表動畫取樣失敗，請把 Console 訊息貼給 Claude",
            "好");
        Selection.activeObject = frames.Count > 0 ? frames[0] : null;
    }

    private static List<Texture2D> LoadDramaFrames()
    {
        var frames = new List<Texture2D>();
        for (int i = 1; i <= DramaFrameCount; i++)
        {
            Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(string.Format(DramaFrameFormat, i));
            if (t != null) frames.Add(t);
        }
        return frames;
    }

    /// <summary>在螢幕物件掛上（或更新）PhoneScreenSlideshow；沒有畫面就不掛。</summary>
    private static void SetSlideshowFrames(GameObject screen, List<Texture2D> frames)
    {
        if (screen == null || frames == null || frames.Count == 0) return;
        var slideshow = screen.GetComponent<PhoneScreenSlideshow>();
        if (slideshow == null) slideshow = screen.AddComponent<PhoneScreenSlideshow>();
        var so = new SerializedObject(slideshow);
        SerializedProperty list = so.FindProperty("_frames");
        list.arraySize = frames.Count;
        for (int i = 0; i < frames.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>第 1 張：阿梅與麥可對峙，麥可舉手震驚。字幕「阿梅，妳竟然是……！？」</summary>
    private static void RenderDramaShot1(string path, GameObject amei, GameObject michael, AnimationClip idle, AnimationClip greeting, Font font)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            // 攝影機在 +Z 往回看：畫面左邊是世界 +X
            SpawnActor(preview, amei, new Vector3(-0.45f, 0f, 0f), 90f, idle, 0.2f);    // 阿梅在畫面右邊，面向麥可
            SpawnActor(preview, michael, new Vector3(0.45f, 0f, 0f), -90f, greeting, 0.35f); // 麥可在畫面左邊，舉手
            Camera cam = SetupDramaCamera(preview, new Vector3(1.4f, 1.3f, 4.0f), new Vector3(0f, 1.0f, 0f), 38f, -6f,
                new Color(0.30f, 0.10f, 0.34f), new Color(1f, 0.82f, 0.9f));
            AddCaption(preview, cam, font, "阿梅，妳竟然是……！？", Color.white, -0.62f, 0.86f, true);
            SaveDramaShot(preview, path, 1);
        }
        finally
        {
            preview.Cleanup();
        }
    }

    /// <summary>第 2 張：阿梅臉部大特寫（麥可的視角）。字幕「三年了麥可，我終於找到你」</summary>
    private static void RenderDramaShot2(string path, GameObject amei, AnimationClip idle, Font font)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            GameObject a = SpawnActor(preview, amei, Vector3.zero, 0f, idle, 0.5f);
            // 臉的高度：用 Humanoid 的頭部骨頭（取樣後的姿勢）往上一點；找不到骨頭才用模型最高點往下估
            // （第一版用最高點量，鏡頭跑到頭頂上方，只拍到下巴；素材包角色是大頭卡通比例）
            float faceY;
            Animator animator = a.GetComponentInChildren<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != null) faceY = head.position.y + 0.13f;
            else faceY = (MeasureTop(a, out float top) ? top : 1.63f) - 0.2f;
            Camera cam = SetupDramaCamera(preview, new Vector3(0.12f, faceY + 0.03f, 1.05f), new Vector3(0f, faceY - 0.06f, 0f), 32f, 4f,
                new Color(0.34f, 0.05f, 0.09f), new Color(1f, 0.93f, 0.85f));
            AddCaption(preview, cam, font, "三年了麥可，\n我終於找到你", Color.white, -0.62f, 0.80f, true);
            SaveDramaShot(preview, path, 2);
        }
        finally
        {
            preview.Cleanup();
        }
    }

    /// <summary>第 3 張：片尾字卡「下集更精彩」。</summary>
    private static void RenderDramaShot3(string path, Font font)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            Camera cam = SetupDramaCamera(preview, new Vector3(0f, 1f, 4f), new Vector3(0f, 1f, 0f), 38f, 0f,
                new Color(0.05f, 0.05f, 0.10f), Color.white);
            AddCaption(preview, cam, font, "下集更精彩", new Color(1f, 0.84f, 0.2f), 0f, 0.84f, false);
            SaveDramaShot(preview, path, 3);
        }
        finally
        {
            preview.Cleanup();
        }
    }

    /// <summary>把角色放進預覽場景，並取樣動畫的某一個時間點當作姿勢（t01 = 0～1）。</summary>
    private static GameObject SpawnActor(PreviewRenderUtility preview, GameObject prefab, Vector3 position, float yaw, AnimationClip clip, float t01)
    {
        GameObject go = Object.Instantiate(prefab);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        preview.AddSingleGO(go);

        Animator animator = go.GetComponentInChildren<Animator>();
        if (animator != null && clip != null)
        {
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(animator.gameObject, clip, clip.length * t01);
            AnimationMode.EndSampling();
        }
        else
        {
            Debug.LogWarning("[D11 短劇畫面] " + prefab.name + " 沒有 Animator 或找不到動畫，會用預設姿勢。");
        }
        return go;
    }

    private static Camera SetupDramaCamera(PreviewRenderUtility preview, Vector3 position, Vector3 lookAt, float fov, float roll,
        Color background, Color keyLight)
    {
        Camera cam = preview.camera;
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 50f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        cam.aspect = (float)ScreenTexWidth / ScreenTexHeight;
        cam.transform.position = position;
        cam.transform.LookAt(lookAt);
        cam.transform.Rotate(0f, 0f, roll, Space.Self); // 鏡頭稍微歪一點，比較有「八點檔」的戲劇感

        preview.lights[0].intensity = 1.2f;
        preview.lights[0].color = keyLight;
        preview.lights[0].transform.rotation = Quaternion.Euler(30f, 200f, 0f);
        preview.lights[1].intensity = 0.5f;
        preview.lights[1].transform.rotation = Quaternion.Euler(15f, 20f, 0f);
        preview.ambientColor = new Color(0.35f, 0.35f, 0.38f);
        return cam;
    }

    /// <summary>
    /// 在攝影機正前方放一段字幕（TextMesh＋思源黑體，正對鏡頭），寬度自動縮放到畫面的 widthFrac。
    /// yFrac：−1 = 畫面最下、0 = 中間、1 = 最上。band = 字幕後面加一條黑底。另外放一層黑色陰影讓字更清楚。
    /// </summary>
    private static void AddCaption(PreviewRenderUtility preview, Camera cam, Font font, string text, Color color,
        float yFrac, float widthFrac, bool band)
    {
        float distance = cam.nearClipPlane + 0.3f;
        float halfH = distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfW = halfH * cam.aspect;
        Transform ct = cam.transform;
        Vector3 center = ct.position + ct.forward * distance + ct.up * (yFrac * halfH);

        // 用字型的字寬估算字幕大小（TextMesh：每個字型像素 = characterSize × 0.1 公尺）
        font.RequestCharactersInTexture(text.Replace("\n", ""), CaptionFontSize, FontStyle.Bold);
        string[] lines = text.Split('\n');
        float maxAdvance = 1f;
        foreach (string line in lines)
        {
            float advance = 0f;
            foreach (char ch in line)
            {
                if (font.GetCharacterInfo(ch, out CharacterInfo info, CaptionFontSize, FontStyle.Bold)) advance += info.advance;
                else advance += CaptionFontSize;
            }
            maxAdvance = Mathf.Max(maxAdvance, advance);
        }
        float unit = CaptionCharacterSize * 0.1f;
        float textWidth = maxAdvance * unit;
        float scale = (halfW * 2f * widthFrac) / textWidth;
        float textHeight = lines.Length * CaptionFontSize * unit * 1.25f * scale;

        if (band)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", new Color(0.04f, 0.04f, 0.05f));
            quad.GetComponent<MeshRenderer>().sharedMaterial = mat;
            quad.transform.SetPositionAndRotation(center + ct.forward * 0.004f, ct.rotation);
            quad.transform.localScale = new Vector3(halfW * 2.2f, textHeight * 1.35f, 1f);
            preview.AddSingleGO(quad);
        }

        float shadowOffset = halfH * 0.012f;
        CreateCaptionText(preview, font, text, new Color(0f, 0f, 0f, 0.85f), scale,
            center + ct.forward * 0.002f + ct.right * shadowOffset - ct.up * shadowOffset, ct.rotation);
        CreateCaptionText(preview, font, text, color, scale, center, ct.rotation);
    }

    private static void CreateCaptionText(PreviewRenderUtility preview, Font font, string text, Color color, float scale,
        Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("Caption");
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.text = text;
        tm.fontSize = CaptionFontSize;
        tm.fontStyle = FontStyle.Bold;
        tm.characterSize = CaptionCharacterSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.lineSpacing = 1.1f;
        tm.color = color;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        go.transform.SetPositionAndRotation(position, rotation); // 文字的 +Z 和攝影機同方向 = 正對鏡頭
        go.transform.localScale = Vector3.one * scale;
        preview.AddSingleGO(go);
    }

    /// <summary>拍照、縮成 512 × 1024、畫上短影片的進度條，存成 PNG。</summary>
    private static void SaveDramaShot(PreviewRenderUtility preview, string path, int frameNumber)
    {
        preview.BeginStaticPreview(new Rect(0, 0, ScreenTexWidth, ScreenTexHeight));
        preview.Render(true, false);
        Texture2D shot = preview.EndStaticPreview();

        // 螢幕縮放（DPI）不是 100% 時拍出來的尺寸會不同，統一縮成 512 × 1024
        var pixels = new Color[ScreenTexWidth * ScreenTexHeight];
        for (int y = 0; y < ScreenTexHeight; y++)
        {
            for (int x = 0; x < ScreenTexWidth; x++)
            {
                Color c = shot.GetPixelBilinear((x + 0.5f) / ScreenTexWidth, (y + 0.5f) / ScreenTexHeight);
                c.a = 1f;
                pixels[y * ScreenTexWidth + x] = c;
            }
        }
        Object.DestroyImmediate(shot);

        // 短影片的進度條（第幾張就填多少）
        FillRect(pixels, 24, 996, 464, 8, new Color(0.45f, 0.45f, 0.50f), 4);
        FillRect(pixels, 24, 996, 464 * frameNumber / DramaFrameCount, 8, new Color(0.95f, 0.25f, 0.30f), 4);

        WriteTexture(path, pixels);
    }

    /// <summary>角色模型最高點的世界 Y（用目前的姿勢烘焙網格來量）。</summary>
    private static bool MeasureTop(GameObject root, out float maxY)
    {
        maxY = float.MinValue;
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (smr.sharedMesh == null) continue;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            Transform t = smr.transform;
            foreach (Vector3 v in baked.vertices) maxY = Mathf.Max(maxY, (t.position + t.rotation * v).y);
            Object.DestroyImmediate(baked);
        }
        return maxY > float.MinValue;
    }

    // ── 螢幕暫代圖（512 × 1024，y 從上往下算） ──

    private static Color[] NewCanvas(Color background)
    {
        var pixels = new Color[ScreenTexWidth * ScreenTexHeight];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = background;
        return pixels;
    }

    /// <summary>畫一個圓角長方形（座標以左上為原點、y 往下）。</summary>
    private static void FillRect(Color[] px, int x0, int yTop, int w, int h, Color color, int radius = 0)
    {
        for (int y = yTop; y < yTop + h; y++)
        {
            for (int x = x0; x < x0 + w; x++)
            {
                if (x < 0 || x >= ScreenTexWidth || y < 0 || y >= ScreenTexHeight) continue;
                if (radius > 0)
                {
                    int dx = Mathf.Max(x0 + radius - x, x - (x0 + w - 1 - radius), 0);
                    int dy = Mathf.Max(yTop + radius - y, y - (yTop + h - 1 - radius), 0);
                    if (dx * dx + dy * dy > radius * radius) continue;
                }
                px[(ScreenTexHeight - 1 - y) * ScreenTexWidth + x] = color;
            }
        }
    }

    /// <summary>女孩：看診 App 示意（白底、藍綠色標題列、三張紀錄卡片、底部按鈕；沒有文字、沒有紅十字等標誌）。</summary>
    private static Color[] DrawMedicalAppScreen()
    {
        Color teal = new Color(0.16f, 0.62f, 0.62f);
        Color card = new Color(0.94f, 0.95f, 0.96f);
        Color line = new Color(0.62f, 0.66f, 0.70f);
        Color dark = new Color(0.30f, 0.34f, 0.38f);
        Color[] px = NewCanvas(Color.white);

        FillRect(px, 0, 0, 512, 40, new Color(0.10f, 0.42f, 0.42f));     // 狀態列
        FillRect(px, 0, 40, 512, 120, teal);                               // 標題列
        FillRect(px, 40, 82, 220, 28, Color.white, 8);                     // 標題（白色長條代替文字）

        for (int i = 0; i < 3; i++)
        {
            int top = 200 + i * 250;
            FillRect(px, 32, top, 448, 220, card, 20);                     // 紀錄卡片
            FillRect(px, 56, top + 28, 64, 64, teal, 14);                  // 卡片圖示
            FillRect(px, 140, top + 34, 200, 20, dark, 6);                 // 日期
            FillRect(px, 140, top + 70, 140, 16, line, 6);
            FillRect(px, 56, top + 120, 400, 16, line, 6);                 // 症狀、建議
            FillRect(px, 56, top + 152, 330, 16, line, 6);
            FillRect(px, 56, top + 184, 260, 16, line, 6);
        }

        FillRect(px, 96, 950, 320, 48, teal, 24);                          // 底部按鈕
        return px;
    }

    /// <summary>阿公：短劇暫代畫面（深色底、兩個人影色塊、播放鍵、進度條），D11 輪播時換掉。</summary>
    private static Color[] DrawDramaPlaceholderScreen()
    {
        Color[] px = NewCanvas(new Color(0.10f, 0.10f, 0.16f));
        FillRect(px, 0, 180, 512, 560, new Color(0.55f, 0.22f, 0.36f));   // 影片畫面
        FillRect(px, 90, 360, 130, 380, new Color(0.95f, 0.70f, 0.30f), 40);  // 人影 1
        FillRect(px, 300, 330, 130, 410, new Color(0.30f, 0.60f, 0.90f), 40); // 人影 2
        FillRect(px, 60, 790, 392, 34, Color.white, 10);                   // 大字幕（白色長條代替文字）
        FillRect(px, 120, 840, 272, 26, new Color(1f, 0.85f, 0.2f), 10);
        FillRect(px, 40, 960, 432, 8, new Color(0.35f, 0.35f, 0.40f));     // 進度條
        FillRect(px, 40, 960, 180, 8, new Color(0.95f, 0.25f, 0.30f));

        // 播放鍵（白色三角形）
        int cx = 256, cy = 460;
        for (int y = cy - 50; y <= cy + 50; y++)
        {
            int half = 50 - Mathf.Abs(y - cy);
            for (int x = cx - 35; x <= cx - 35 + half * 2 * 85 / 100; x++)
            {
                px[(ScreenTexHeight - 1 - y) * ScreenTexWidth + x] = Color.white;
            }
        }
        return px;
    }

    private static void WriteTexture(string path, Color[] pixels)
    {
        var tex = new Texture2D(ScreenTexWidth, ScreenTexHeight, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
    }

    /// <summary>螢幕貼圖匯入設定：Clamp、產生 Mipmap（遠看不閃爍）、sRGB。</summary>
    private static void ApplyScreenImportSettings(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        importer.textureType = TextureImporterType.Default;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.sRGBTexture = true;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
    }

    // ── 共用小工具（和 ItemModelTools 相同做法） ──

    private static string PrefabPath(string name) => PrefabFolder + "/" + name + ".prefab";

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    /// <summary>Mesh 存成 .asset；已經存在就把新資料寫進原本的檔案（GUID 不變）。</summary>
    private static Mesh SaveMesh(Mesh mesh)
    {
        string path = ModelFolder + "/" + mesh.name + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        existing.Clear();
        existing.vertices = mesh.vertices;
        existing.normals = mesh.normals;
        existing.uv = mesh.uv;
        existing.subMeshCount = mesh.subMeshCount;
        for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i);
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    /// <summary>URP Lit 材質。已經存在就直接用（不覆蓋顏色）。</summary>
    private static Material GetOrCreateLit(string materialName, Color color, float metallic, float smoothness)
    {
        string path = MaterialFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = materialName };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>URP Unlit 材質（螢幕用，不受光線影響）。已經存在就直接用（不覆蓋）。</summary>
    private static Material GetOrCreateUnlit(string materialName, Texture2D texture)
    {
        string path = MaterialFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = materialName };
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BaseMap", texture);
        material.mainTexture = texture;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>產生暫代藏寶圖：泛黃底色、深褐外框、紅色 ✕（不含文字）。</summary>
    private static void CreatePlaceholder(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        Color paper = new Color(0.91f, 0.84f, 0.66f);
        Color border = new Color(0.40f, 0.27f, 0.13f);
        Color cross = new Color(0.75f, 0.16f, 0.12f);

        Texture2D tex = new Texture2D(PlaceholderWidth, PlaceholderHeight, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[PlaceholderWidth * PlaceholderHeight];
        int borderSize = 24;
        float cx = PlaceholderWidth * 0.5f, cy = PlaceholderHeight * 0.5f;
        float half = 140f, thick = 22f;

        for (int y = 0; y < PlaceholderHeight; y++)
        {
            for (int x = 0; x < PlaceholderWidth; x++)
            {
                Color c = paper;
                bool onBorder = x < borderSize || y < borderSize ||
                                x >= PlaceholderWidth - borderSize || y >= PlaceholderHeight - borderSize;
                if (onBorder) c = border;

                float dx = x - cx, dy = y - cy;
                bool inCross = Mathf.Abs(dx) < half && Mathf.Abs(dy) < half &&
                               (Mathf.Abs(dx - dy) < thick || Mathf.Abs(dx + dy) < thick);
                if (inCross) c = cross;

                pixels[y * PlaceholderWidth + x] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
    }

    /// <summary>圖片匯入設定：不變形（不縮成 2 的次方）、Clamp、不產生 Mipmap、sRGB。</summary>
    private static void ApplyImportSettings(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        importer.textureType = TextureImporterType.Default;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.sRGBTexture = true;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
    }
}
