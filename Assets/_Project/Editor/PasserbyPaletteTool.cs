using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// P10 一般路人外觀的 Editor 選單工具（Unity 上方選單 Tools/Smokee/A - 路人外觀）。
/// 模型來源：Hodaart「Low Poly Character Collection 3」。素材包原本的檔案（模型、材質、色票貼圖、Prefab）一律不修改：
///   1. 讀原始色票 PNG 的檔案內容 → 複製一份，把指定的色塊換色（保留原本的明暗漸層）
///      → Assets/_Project/Materials/Characters/Passersby/PasserbyNN_Palette.png（最大尺寸 1024）
///   2. 複製原始材質，換上新貼圖 → PasserbyNN_Mat.mat
///   3. 純外觀 Prefab（和 P02–P10 相同結構：根物件沒有元件 → Model 是素材包 Prefab 的巢狀 Prefab）
///      → Assets/_Project/Prefabs/Characters/Passersby/CharacterVisual_PasserbyNN.prefab
///      身體與眉毛改用新材質；眼球維持原本材質（有些角色的瞳孔和衣服共用色塊，避免眼睛跟著變色）；需要時關掉眼鏡。
/// 色票貼圖是 36 欄 × 6 列的漸層色塊；色塊編號 (欄, 列) 從左上角 (0, 0) 開始數。
/// </summary>
public static class PasserbyPaletteTool
{
    private const string SourceFolder = "Assets/Hodaart/HodaartLowPolyCharacterCollection3";
    private const string SourcePalettePath = SourceFolder + "/Textures/Characters Color Pallet.png";
    private const string SourceMaterialPath = SourceFolder + "/Materials/Characters Material.mat";
    private const string MaterialFolder = "Assets/_Project/Materials/Characters/Passersby";
    private const string PrefabFolder = "Assets/_Project/Prefabs/Characters/Passersby";
    private const string StoryPrefabRoot = "Assets/_Project/Prefabs/Characters";

    private const int GridColumns = 36;
    private const int GridRows = 6;
    private const int MaxTextureSize = 1024;
    private const float MinShade = 0.35f; // 換色時，明暗倍率的下限與上限（避免全黑或全白）
    private const float MaxShade = 1.6f;

    private struct SwatchRecolor
    {
        public int Column;
        public int Row;
        public string Color; // 新顏色（#RRGGBB）
        public string Part;  // 部位說明（給人看）
    }

    private struct PasserbySpec
    {
        public string Code;          // Passerby01
        public string Label;         // 上班族男
        public int SourceNumber;     // 素材包的 Character 編號
        public float Height;         // 目標身高（公尺）
        public bool HideGlasses;
        public SwatchRecolor[] Recolors;

        public string PalettePath => MaterialFolder + "/" + Code + "_Palette.png";
        public string MaterialPath => MaterialFolder + "/" + Code + "_Mat.mat";
        public string PrefabName => "CharacterVisual_" + Code;
        public string PrefabPath => PrefabFolder + "/" + PrefabName + ".prefab";
        public string SourcePrefabPath => SourceFolder + "/Prefabs/Character " + SourceNumber.ToString("00") + ".prefab";
    }

    private static SwatchRecolor S(int column, int row, string color, string part)
    {
        return new SwatchRecolor { Column = column, Row = row, Color = color, Part = part };
    }

    /// <summary>P10 規劃表（A 2026-12-15 確認）。要微調顏色：改這裡的色碼，再執行一次同一個選單。</summary>
    private static readonly PasserbySpec[] Specs =
    {
        new PasserbySpec { Code = "Passerby01", Label = "上班族男", SourceNumber = 6, Height = 1.72f, HideGlasses = true,
            Recolors = new[] { S(25, 0, "#E8E8E4", "襯衫 → 白"), S(14, 3, "#2F3A52", "外套 → 深藍"), S(11, 5, "#4A4A4A", "褲子 → 炭灰") } },
        new PasserbySpec { Code = "Passerby02", Label = "休閒大叔", SourceNumber = 6, Height = 1.75f, HideGlasses = false,
            Recolors = new[] { S(25, 0, "#C8B48C", "襯衫 → 卡其"), S(14, 3, "#4A5A3C", "外套 → 墨綠"), S(11, 5, "#4A6585", "褲子 → 牛仔藍") } },
        new PasserbySpec { Code = "Passerby03", Label = "婦人", SourceNumber = 7, Height = 1.58f, HideGlasses = false,
            Recolors = new[] { S(14, 3, "#2A2422", "頭髮與眉毛 → 黑"), S(30, 1, "#E6DCC8", "上衣 → 米白"), S(32, 1, "#7A7A7A", "內搭 → 灰") } },
        new PasserbySpec { Code = "Passerby04", Label = "年輕女性", SourceNumber = 7, Height = 1.63f, HideGlasses = false,
            Recolors = new[] { S(14, 3, "#8A6446", "頭髮與眉毛 → 淺棕"), S(30, 1, "#9DB8D6", "上衣 → 淺藍"), S(32, 1, "#2E3B5A", "內搭 → 藏青") } },
        new PasserbySpec { Code = "Passerby05", Label = "阿嬤", SourceNumber = 9, Height = 1.52f, HideGlasses = true,
            Recolors = new[] { S(22, 5, "#6E6A66", "白髮 → 灰黑"), S(8, 4, "#7A2E36", "上衣 → 酒紅"), S(32, 1, "#CDBFA4", "背心 → 米色") } },
        new PasserbySpec { Code = "Passerby06", Label = "小學生", SourceNumber = 2, Height = 1.25f, HideGlasses = false,
            Recolors = new[] { S(14, 3, "#2A2422", "頭髮與眉毛 → 黑"), S(15, 4, "#A8CFA0", "上衣 → 淺綠"), S(19, 2, "#4A6585", "褲子 → 牛仔藍") } },
        new PasserbySpec { Code = "Passerby07", Label = "中年男", SourceNumber = 10, Height = 1.70f, HideGlasses = false,
            Recolors = new[] { S(14, 2, "#8C8A88", "頭髮與眉毛 → 灰"), S(14, 3, "#3E5040", "上衣 → 墨綠"), S(9, 3, "#7C7C7C", "外套 → 灰") } },
        new PasserbySpec { Code = "Passerby08", Label = "上班族女", SourceNumber = 5, Height = 1.60f, HideGlasses = false,
            Recolors = new[] { S(14, 2, "#8A6446", "頭髮與眉毛 → 淺棕"), S(21, 2, "#EDEDEA", "上衣 → 白"), S(20, 3, "#BFA77E", "褲子 → 卡其") } },
        new PasserbySpec { Code = "Passerby09", Label = "女學生", SourceNumber = 4, Height = 1.58f, HideGlasses = true,
            Recolors = new[] { S(6, 5, "#7A5538", "頭髮 → 棕"), S(28, 4, "#9DB8D6", "粉紅 → 淺藍"), S(24, 4, "#2E3B5A", "紫紅 → 深藍") } },
    };

    /// <summary>素材包角色編號 → 用同一個模型的故事角色 Prefab（截圖比較用）。</summary>
    private static readonly Dictionary<int, string> StoryPrefabBySource = new Dictionary<int, string>
    {
        { 1, "P01_Player" }, { 2, "P03_Boy" }, { 3, "P04_Dad" }, { 4, "P05_Girl" }, { 5, "P06_ClubFriendA" },
        { 6, "P02_Friend" }, { 7, "P10_Mom" }, { 8, "P09_Grandpa" }, { 9, "P08_Grandma" }, { 10, "P07_ClubFriendB" },
    };

    // ─────────────────────────── 選單（一次建立一個路人） ───────────────────────────

    /// <summary>建立 Passerby01 上班族男。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby01 上班族男", false, 1)]
    public static void Build01() { BuildWithDialog(0); }

    /// <summary>建立 Passerby02 休閒大叔。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby02 休閒大叔", false, 2)]
    public static void Build02() { BuildWithDialog(1); }

    /// <summary>建立 Passerby03 婦人。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby03 婦人", false, 3)]
    public static void Build03() { BuildWithDialog(2); }

    /// <summary>建立 Passerby04 年輕女性。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby04 年輕女性", false, 4)]
    public static void Build04() { BuildWithDialog(3); }

    /// <summary>建立 Passerby05 阿嬤。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby05 阿嬤", false, 5)]
    public static void Build05() { BuildWithDialog(4); }

    /// <summary>建立 Passerby06 小學生。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby06 小學生", false, 6)]
    public static void Build06() { BuildWithDialog(5); }

    /// <summary>建立 Passerby07 中年男。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby07 中年男", false, 7)]
    public static void Build07() { BuildWithDialog(6); }

    /// <summary>建立 Passerby08 上班族女。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby08 上班族女", false, 8)]
    public static void Build08() { BuildWithDialog(7); }

    /// <summary>建立 Passerby09 女學生。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立 Passerby09 女學生", false, 9)]
    public static void Build09() { BuildWithDialog(8); }

    /// <summary>把已建立的路人截圖（和同模型的故事角色並排，正面與背面），存到專案的 Temp/PasserbyShots/（不會進 Git）。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/截圖所有路人", false, 50)]
    public static void CaptureAll()
    {
        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Temp", "PasserbyShots");
        Directory.CreateDirectory(folder);

        var lines = new StringBuilder();
        var lineup = new List<GameObject>();
        int count = 0;
        foreach (PasserbySpec spec in Specs)
        {
            var passerby = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
            if (passerby == null) continue;
            lineup.Add(passerby);

            GameObject story = null;
            if (StoryPrefabBySource.TryGetValue(spec.SourceNumber, out string storyName))
            {
                story = AssetDatabase.LoadAssetAtPath<GameObject>(
                    StoryPrefabRoot + "/" + storyName + "/CharacterVisual_" + storyName + ".prefab");
            }
            var pair = story != null ? new List<GameObject> { story, passerby } : new List<GameObject> { passerby };

            SaveShot(pair, false, Path.Combine(folder, spec.Code + "_front.png"));
            SaveShot(pair, true, Path.Combine(folder, spec.Code + "_back.png"));
            lines.AppendLine($"・{spec.Code}_front.png／_back.png（左：{(story != null ? storyName : "無")}，右：{spec.Code}）");
            count++;
        }

        if (count == 0)
        {
            EditorUtility.DisplayDialog("截圖所有路人", "還沒有建立任何路人 Prefab。請先執行「建立 PasserbyNN」。", "好");
            return;
        }
        if (lineup.Count > 1)
        {
            SaveShot(lineup, false, Path.Combine(folder, "All_front.png"));
            lines.AppendLine("・All_front.png（所有路人排成一排）");
        }

        string msg = "已存到：\n" + folder + "\n\n" + lines +
                     "\n正面圖：左邊是同模型的故事角色、右邊是路人（背面圖左右相反）；姿勢是 T-Pose（只用來看顏色）。\n" +
                     "這個資料夾 Git 不會追蹤，Unity 關閉時會被清掉。";
        Debug.Log("[路人截圖]\n" + msg);
        EditorUtility.DisplayDialog("截圖所有路人", msg, "好");
    }

    // ─────────────────────────── 第三段：比較場景、動畫、貼圖大小 ───────────────────────────

    private const string CompareScenePath = "Assets/_Project/Scenes/TestScene_A_Passersby.unity";

    /// <summary>故事角色的順序（P01–P10）與素材包角色編號，比較場景的直排用。</summary>
    private static readonly (string Name, int Source)[] StoryOrder =
    {
        ("P01_Player", 1), ("P02_Friend", 6), ("P03_Boy", 2), ("P04_Dad", 3), ("P05_Girl", 4),
        ("P06_ClubFriendA", 5), ("P07_ClubFriendB", 10), ("P08_Grandma", 9), ("P09_Grandpa", 8), ("P10_Mom", 7),
    };

    /// <summary>
    /// 建立（或重建）暫時的比較場景 TestScene_A_Passersby：同一個模型排成同一直排，
    /// 最前面是故事角色，後面是用同一個模型做的路人；頭上有名字標籤；攝影機從正面看全部。不加進 Build Settings。
    /// </summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/建立路人比較場景", false, 60)]
    public static void CreateCompareScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(CompareScenePath) &&
            !EditorUtility.DisplayDialog("建立路人比較場景",
                "TestScene_A_Passersby 已經存在。要重新建立嗎？\n（你在這個測試場景裡手動擺的東西會不見）",
                "重新建立", "取消"))
        {
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.position = new Vector3(-6.75f, 0f, -3f);
        ground.transform.localScale = new Vector3(3f, 1f, 2f);

        const float columnSpacing = 1.5f;
        const float rowSpacing = 1.5f;
        int placed = 0;
        for (int c = 0; c < StoryOrder.Length; c++)
        {
            // 攝影機在 +Z 往回看，畫面左右和世界 X 相反 → 往 -X 排，畫面上由左到右 = P01 → P10
            float x = -c * columnSpacing;
            string storyName = StoryOrder[c].Name;
            placed += Place(StoryPrefabRoot + "/" + storyName + "/CharacterVisual_" + storyName + ".prefab",
                storyName, new Vector3(x, 0f, 0f));

            int row = 1;
            foreach (PasserbySpec spec in Specs)
            {
                if (spec.SourceNumber != StoryOrder[c].Source) continue;
                placed += Place(spec.PrefabPath, spec.Code, new Vector3(x, 0f, -row * rowSpacing));
                row++;
            }
        }

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mainCamera.name = "FrontCamera（Main Camera）";
            mainCamera.transform.SetPositionAndRotation(new Vector3(-6.75f, 3.2f, 9f), Quaternion.Euler(14f, 180f, 0f));
        }

        EditorSceneManager.SaveScene(scene, CompareScenePath);
        EditorUtility.DisplayDialog("建立路人比較場景",
            "完成！已建立 " + CompareScenePath + "（放入 " + placed + " 個角色）。\n\n" +
            "・同一直排是同一個模型：最前面是故事角色，後面是路人\n" +
            "・看動畫：按 Play，再執行選單「比較場景：全部播走路」或「全部播待機」\n" +
            "・這是暫時的測試場景，沒有加進 Build Settings",
            "好");
    }

    private static int Place(string prefabPath, string label, Vector3 position)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return 0;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.transform.position = position;

        float top = MeasureY(instance, out _, out float maxY) ? maxY : 1.8f;
        var tag = new GameObject("Label " + label);
        tag.transform.position = new Vector3(position.x, top + 0.2f, position.z);
        tag.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // 文字面向攝影機（+Z）
        var text = tag.AddComponent<TextMesh>();
        text.text = label;
        text.anchor = TextAnchor.LowerCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 48;
        text.characterSize = 0.03f;
        text.color = Color.white;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // Unity 內建字型（不用匯入）
        if (font != null)
        {
            text.font = font;
            tag.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
        return 1;
    }

    /// <summary>（Play 中才能用）讓目前場景裡所有角色播素材包的 Walking 動畫（原地走，Root Motion 已關閉）。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/比較場景：全部播走路", false, 61)]
    public static void PlayWalking() { PlayState("Walking"); }

    /// <summary>（Play 中才能用）讓目前場景裡所有角色播素材包的 Idle 待機動畫。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/比較場景：全部播待機", false, 62)]
    public static void PlayIdle() { PlayState("Idle"); }

    [MenuItem("Tools/Smokee/A - 路人外觀/比較場景：全部播走路", true)]
    [MenuItem("Tools/Smokee/A - 路人外觀/比較場景：全部播待機", true)]
    private static bool ValidatePlayState() { return EditorApplication.isPlaying; }

    /// <summary>
    /// 素材包的動畫控制器用 Bool 參數切換動作（例如 Walking = true 才會留在走路，關掉就回 Idle），
    /// 所以先把所有 Bool 關掉，再打開和狀態同名的那一個（Idle 沒有對應的 Bool，全部關掉就是待機）。
    /// 只改 Play 中場景裡的角色，不會修改動畫控制器檔案。
    /// </summary>
    private static void PlayState(string state)
    {
        int hash = Animator.StringToHash(state);
        int played = 0;
        int missing = 0;
        foreach (Animator animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
        {
            if (animator.runtimeAnimatorController == null || !animator.HasState(0, hash))
            {
                missing++;
                continue;
            }
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Bool) animator.SetBool(p.nameHash, p.name == state);
            }
            animator.Play(hash, 0, Random.value); // 隨機起點，大家不會完全同步
            played++;
        }
        Debug.Log($"[路人比較場景] {played} 個角色開始播 {state}" + (missing > 0 ? $"；{missing} 個 Animator 沒有這個狀態，略過" : ""));
    }

    /// <summary>列出 9 張路人貼圖（和原始色票）的匯入尺寸、壓縮格式、記憶體大小與 PNG 檔案大小，印在 Console 並跳出視窗。</summary>
    [MenuItem("Tools/Smokee/A - 路人外觀/檢查路人貼圖大小", false, 70)]
    public static void ReportTextureSizes()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        var report = new StringBuilder();
        long totalMemory = 0;
        long totalFile = 0;
        int count = 0;

        report.AppendLine(DescribeTexture("原始色票（參考）", SourcePalettePath, projectRoot, out _, out _));
        foreach (PasserbySpec spec in Specs)
        {
            if (!File.Exists(Path.Combine(projectRoot, spec.PalettePath))) continue;
            report.AppendLine(DescribeTexture(spec.Code, spec.PalettePath, projectRoot, out long memory, out long file));
            totalMemory += memory;
            totalFile += file;
            count++;
        }
        report.AppendLine();
        report.AppendLine($"路人貼圖 {count} 張合計：記憶體約 {totalMemory / 1048576f:0.00} MB、PNG 檔案 {totalFile / 1048576f:0.00} MB（Git LFS）");
        report.AppendLine("（記憶體是 Unity 編輯器目前平台的數字，打包後大約相同）");

        Debug.Log("[路人貼圖大小]\n" + report);
        EditorUtility.DisplayDialog("檢查路人貼圖大小", report + "\n（完整內容也印在 Console，可以複製貼給 Claude）", "好");
    }

    private static string DescribeTexture(string label, string assetPath, string projectRoot, out long memory, out long file)
    {
        memory = 0;
        file = 0;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (tex == null || importer == null) return $"・{label}：找不到 {assetPath}";
        memory = Profiler.GetRuntimeMemorySizeLong(tex);
        file = new FileInfo(Path.Combine(projectRoot, assetPath)).Length;
        return $"・{label}：{tex.width}×{tex.height}（最大 {importer.maxTextureSize}）、格式 {tex.format}、" +
               $"透明度來源 {importer.alphaSource}、記憶體約 {memory / 1048576f:0.00} MB、PNG {file / 1048576f:0.00} MB";
    }

    // ─────────────────────────── 建立單一路人 ───────────────────────────

    private static void BuildWithDialog(int index)
    {
        PasserbySpec spec = Specs[index];
        if (File.Exists(spec.PrefabPath) &&
            !EditorUtility.DisplayDialog("建立路人外觀",
                spec.PrefabName + " 已經存在。要重新產生嗎？\n" +
                "・貼圖、材質、Prefab 的 GUID 不變，已經用到它的地方不會斷掉\n" +
                "・你在這三個檔案裡手動改的東西會被覆蓋",
                "重新產生", "取消"))
        {
            return;
        }

        var report = new StringBuilder();
        bool ok = Build(spec, report);
        AssetDatabase.SaveAssets();
        string title = spec.Code + " " + spec.Label + (ok ? "" : "（失敗）");
        Debug.Log("[" + title + "]\n" + report);
        EditorUtility.DisplayDialog(title, report + "\n（完整內容也印在 Console，可以複製貼給 Claude）", "好");
        if (ok) Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
    }

    private static bool Build(PasserbySpec spec, StringBuilder report)
    {
        report.AppendLine($"【{spec.Code} {spec.Label}】來源：Character {spec.SourceNumber:00}，目標身高 {spec.Height:0.00} m");

        var source = AssetDatabase.LoadAssetAtPath<GameObject>(spec.SourcePrefabPath);
        var sourceMaterial = AssetDatabase.LoadAssetAtPath<Material>(SourceMaterialPath);
        if (source == null || sourceMaterial == null || !File.Exists(SourcePalettePath))
        {
            report.AppendLine("✗ 找不到素材包的 Prefab、材質或色票貼圖：\n  " + spec.SourcePrefabPath + "\n  " + SourceMaterialPath + "\n  " + SourcePalettePath);
            return false;
        }

        EnsureFolder(MaterialFolder);
        EnsureFolder(PrefabFolder);

        // 1. 色票貼圖：讀原始 PNG 檔案內容（不改原檔與它的匯入設定）→ 換色 → 存成新 PNG
        Texture2D palette = CreateRecoloredPalette(spec, report);
        if (palette == null) return false;

        // 2. 材質：複製原始材質，換上新貼圖（已存在就更新內容，保留 GUID）
        Material material = AssetDatabase.LoadAssetAtPath<Material>(spec.MaterialPath);
        if (material == null)
        {
            material = new Material(sourceMaterial);
            AssetDatabase.CreateAsset(material, spec.MaterialPath);
        }
        else
        {
            material.shader = sourceMaterial.shader;
            material.CopyPropertiesFromMaterial(sourceMaterial);
        }
        material.name = spec.Code + "_Mat";
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", palette);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", palette);
        EditorUtility.SetDirty(material);
        report.AppendLine("✓ 材質：" + spec.MaterialPath);

        // 3. Prefab：根物件 + Model（巢狀 Prefab）
        var root = new GameObject(spec.PrefabName);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
        model.name = "Model";
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        var animator = model.GetComponent<Animator>();
        if (animator == null || !animator.isHuman)
        {
            report.AppendLine("✗ 素材包的 Prefab 沒有 Animator，或骨架不是 Humanoid。已停止，請告訴 Claude。");
            Object.DestroyImmediate(root);
            return false;
        }
        animator.applyRootMotion = false;
        animator.Rebind();

        // 眼鏡
        if (spec.HideGlasses)
        {
            int hidden = 0;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Glasses") continue;
                t.gameObject.SetActive(false);
                hidden++;
            }
            report.AppendLine(hidden > 0 ? "✓ 已關掉眼鏡（Glasses）" : "⚠ 找不到名為 Glasses 的物件，眼鏡沒有關掉");
        }

        // 換材質：只換「原本是素材包材質」的格子；眼球（名稱含 Eye、不含 Eyebrow）維持原材質
        int replaced = 0;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            if (n.Contains("Eye") && !n.Contains("Eyebrow")) continue;
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != sourceMaterial) continue;
                mats[i] = material;
                changed = true;
            }
            if (!changed) continue;
            r.sharedMaterials = mats;
            replaced++;
        }
        report.AppendLine($"✓ 改用新材質的 Renderer：{replaced} 個（眼球維持原材質）");

        // 量身高 → 等比例縮放 → 腳底對齊 Y = 0
        if (!MeasureY(root, out float minY, out float maxY) || maxY - minY < 0.01f)
        {
            report.AppendLine("✗ 量不到模型的大小。已停止。");
            Object.DestroyImmediate(root);
            return false;
        }
        float scale = spec.Height / (maxY - minY);
        model.transform.localScale = Vector3.one * scale;
        MeasureY(root, out minY, out maxY);
        model.transform.localPosition = new Vector3(0f, -minY, 0f);
        report.AppendLine($"✓ 身高 {maxY - minY:0.00} m（縮放 {scale:0.000}），腳底 Y = 0；Animator：Humanoid、Root Motion 關閉");

        PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath);
        Object.DestroyImmediate(root);
        report.AppendLine("✓ Prefab：" + spec.PrefabPath);
        return true;
    }

    /// <summary>讀原始色票 PNG → 換掉指定色塊 → 存成新 PNG 並設定匯入（最大 1024）→ 回傳匯入後的貼圖。</summary>
    private static Texture2D CreateRecoloredPalette(PasserbySpec spec, StringBuilder report)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        byte[] bytes = File.ReadAllBytes(Path.Combine(projectRoot, SourcePalettePath));
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(bytes))
        {
            report.AppendLine("✗ 讀不到原始色票 PNG。已停止。");
            Object.DestroyImmediate(tex);
            return null;
        }

        int w = tex.width;
        int h = tex.height;
        Color32[] pixels = tex.GetPixels32();

        foreach (SwatchRecolor rc in spec.Recolors)
        {
            if (!ColorUtility.TryParseHtmlString(rc.Color, out Color target))
            {
                report.AppendLine($"✗ 色碼看不懂：{rc.Color}（{rc.Part}）。已停止。");
                Object.DestroyImmediate(tex);
                return null;
            }

            // 色塊範圍（GetPixels32 的原點在左下角；色塊編號的列從上面數）
            int x0 = Mathf.RoundToInt((float)rc.Column / GridColumns * w);
            int x1 = Mathf.RoundToInt((float)(rc.Column + 1) / GridColumns * w);
            int y0 = Mathf.RoundToInt((1f - (float)(rc.Row + 1) / GridRows) * h);
            int y1 = Mathf.RoundToInt((1f - (float)rc.Row / GridRows) * h);

            // 色塊的平均亮度
            double sum = 0;
            int n = 0;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    sum += Luminance(pixels[y * w + x]);
                    n++;
                }
            }
            float average = n > 0 ? Mathf.Max(0.02f, (float)(sum / n)) : 1f;

            // 新顏色 × 每個像素相對於平均的明暗（保留漸層陰影）
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    int i = y * w + x;
                    float shade = Mathf.Clamp(Luminance(pixels[i]) / average, MinShade, MaxShade);
                    pixels[i] = new Color(
                        Mathf.Clamp01(target.r * shade),
                        Mathf.Clamp01(target.g * shade),
                        Mathf.Clamp01(target.b * shade),
                        1f);
                }
            }
            report.AppendLine($"  色塊 ({rc.Column}, {rc.Row}) {rc.Part}（{rc.Color}）");
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(projectRoot, spec.PalettePath), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(spec.PalettePath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(spec.PalettePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = MaxTextureSize;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.PalettePath);
        if (imported == null)
        {
            report.AppendLine("✗ 新貼圖匯入失敗：" + spec.PalettePath);
            return null;
        }
        report.AppendLine($"✓ 貼圖：{spec.PalettePath}（最大 {MaxTextureSize}）");
        return imported;
    }

    private static float Luminance(Color32 c)
    {
        return (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
    }

    // ─────────────────────────── 截圖 ───────────────────────────

    /// <summary>把 prefabs 排成一排（間隔 1 公尺），在獨立的預覽場景拍一張，存成 PNG。不會動到目前開著的場景。</summary>
    private static void SaveShot(List<GameObject> prefabs, bool back, string filePath)
    {
        const int width = 512;
        const int height = 768;
        const float spacing = 1.0f;
        int pixelWidth = prefabs.Count > 2 ? 256 * prefabs.Count : width;

        var preview = new PreviewRenderUtility();
        try
        {
            float startX = -(prefabs.Count - 1) * spacing * 0.5f;
            float top = 0f;
            for (int i = 0; i < prefabs.Count; i++)
            {
                GameObject go = Object.Instantiate(prefabs[i]);
                // 正面圖：攝影機在 +Z 往回看，畫面左右和世界 X 相反 → 往 -X 排，讓畫面上由左到右 = 清單順序
                go.transform.position = new Vector3(-(startX + i * spacing), 0f, 0f);
                go.transform.rotation = Quaternion.identity;
                preview.AddSingleGO(go);
                if (MeasureY(go, out _, out float maxY)) top = Mathf.Max(top, maxY);
            }

            Camera cam = preview.camera;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.58f, 0.62f);

            float spanWidth = (prefabs.Count - 1) * spacing + 0.8f;
            float aspect = (float)pixelWidth / height;
            float halfFovTan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distance = Mathf.Max(top * 0.6f / halfFovTan, spanWidth * 0.6f / (halfFovTan * aspect));
            float z = back ? -distance : distance; // 模型正面朝 +Z
            cam.transform.position = new Vector3(0f, top * 0.5f, z);
            cam.transform.LookAt(new Vector3(0f, top * 0.5f, 0f));

            preview.lights[0].intensity = 1.1f;
            preview.lights[0].transform.rotation = Quaternion.Euler(35f, back ? 20f : 200f, 0f);
            preview.lights[1].intensity = 0.5f;
            preview.lights[1].transform.rotation = Quaternion.Euler(20f, back ? 200f : 20f, 0f);
            preview.ambientColor = new Color(0.4f, 0.4f, 0.4f);

            preview.BeginStaticPreview(new Rect(0, 0, pixelWidth, height));
            preview.Render(true, false);
            Texture2D shot = preview.EndStaticPreview();
            File.WriteAllBytes(filePath, shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
        }
        finally
        {
            preview.Cleanup();
        }
    }

    // ─────────────────────────── 量測（同 CharacterModelTools） ───────────────────────────

    private static bool MeasureY(GameObject root, out float minY, out float maxY)
    {
        minY = float.MaxValue;
        maxY = float.MinValue;
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (smr.sharedMesh == null) continue;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            Transform t = smr.transform;
            foreach (Vector3 v in baked.vertices)
            {
                float y = (t.position + t.rotation * v).y;
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
            Object.DestroyImmediate(baked);
        }
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            foreach (Vector3 v in mf.sharedMesh.vertices)
            {
                float y = mf.transform.TransformPoint(v).y;
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
        }
        return minY <= maxY;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
