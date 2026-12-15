using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// V05、V07、V11、V12、V13、V14 淨化特效產生器（A）。
/// 選單「Tools/Smokee/A - V 淨化特效：建立全部」：產生共用貼圖、材質、顏色設定與 4 個特效 Prefab，
/// 全部放在 Assets/_Project/VFX/Purify/。
/// - 重新執行會重建 4 個 Prefab（Prefab 上手動調過的參數會回到預設值）；共用顏色設定已存在時保留不動。
/// - 材質使用 URP 的 Particles/Unlit（不會是粉紅色）。
/// - 不會修改任何場景或別人的 Prefab。
/// 選單「Tools/Smokee/A - V 淨化特效：建立 V13 V14（口嚼錠、捏熄）」：只產生 V13、V14 的 3 個 Prefab
/// （共用貼圖、材質沿用；不會重設 V05～V12 的 Prefab）。
/// </summary>
public static class PurifyFxBuilder
{
    public const string RootFolder = "Assets/_Project/VFX/Purify";
    private const string TextureFolder = RootFolder + "/Textures";
    private const string MaterialFolder = RootFolder + "/Materials";

    public const string PalettePath = RootFolder + "/PurifyFxPalette.asset";
    private const string DotTexturePath = TextureFolder + "/T_PurifyDot.png";
    private const string RingTexturePath = TextureFolder + "/T_PurifyRing.png";
    private const string AdditiveMatPath = MaterialFolder + "/M_PurifyAdditive.mat";
    private const string AlphaMatPath = MaterialFolder + "/M_PurifyAlpha.mat";
    private const string RingMatPath = MaterialFolder + "/M_PurifyRingAdditive.mat";

    public const string HitPrefabPath = RootFolder + "/FX_PurifyHit.prefab";
    public const string SprayPrefabPath = RootFolder + "/FX_SprayMist.prefab";
    public const string PatchPrefabPath = RootFolder + "/FX_PatchHeal.prefab";
    public const string TutorialPrefabPath = RootFolder + "/FX_TutorialGlow.prefab";
    public const string GumRingPrefabPath = RootFolder + "/FX_GumClearRing.prefab";
    public const string GumPuffPrefabPath = RootFolder + "/FX_GumClearPuff.prefab";
    public const string SnuffPrefabPath = RootFolder + "/FX_SnuffSpark.prefab";

    // 光圈貼圖最亮的地方在半徑 0.78 處（見 RingAlpha）：粒子大小 1 公尺時，看到的光環半徑 = 0.39 公尺
    private const float RingVisibleRadiusPerSize = 0.39f;

    private const string ParticleShaderName = "Universal Render Pipeline/Particles/Unlit";

    private static Material _additive;
    private static Material _alpha;
    private static Material _ring;
    private static PurifyFxPalette _palette;

    [MenuItem("Tools/Smokee/A - V 淨化特效：建立全部（V05 V07 V11 V12）")]
    public static void BuildAll()
    {
        if (!PrepareShared())
        {
            return;
        }

        BuildHit();
        BuildSprayMist();
        BuildPatchHeal();
        BuildTutorialGlow();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PurifyFxBuilder] 已建立 4 個淨化特效：" + RootFolder
            + "（FX_PurifyHit、FX_SprayMist、FX_PatchHeal、FX_TutorialGlow）");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(HitPrefabPath);
    }

    [MenuItem("Tools/Smokee/A - V 淨化特效：建立 V13 V14（口嚼錠、捏熄）")]
    public static void BuildGumAndSnuff()
    {
        if (!PrepareShared())
        {
            return;
        }

        BuildGumRing();
        BuildGumPuff();
        BuildSnuffSpark();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PurifyFxBuilder] 已建立 V13、V14 特效：" + RootFolder
            + "（FX_GumClearRing、FX_GumClearPuff、FX_SnuffSpark）");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(GumRingPrefabPath);
    }

    // ───────────────────────── 共用資產 ─────────────────────────

    private static bool PrepareShared()
    {
        Shader shader = Shader.Find(ParticleShaderName);
        if (shader == null)
        {
            EditorUtility.DisplayDialog("淨化特效",
                "找不到 URP 粒子 Shader「" + ParticleShaderName + "」。\n請確認專案使用 URP，並把 Console 訊息貼給 Claude。", "知道了");
            return false;
        }

        EnsureFolder("Assets/_Project", "VFX");
        EnsureFolder("Assets/_Project/VFX", "Purify");
        EnsureFolder(RootFolder, "Textures");
        EnsureFolder(RootFolder, "Materials");

        Texture2D dot = WriteTexture(DotTexturePath, 64, DotAlpha);
        Texture2D ring = WriteTexture(RingTexturePath, 128, RingAlpha);

        _additive = CreateOrUpdateMaterial(AdditiveMatPath, shader, dot, true);
        _alpha = CreateOrUpdateMaterial(AlphaMatPath, shader, dot, false);
        _ring = CreateOrUpdateMaterial(RingMatPath, shader, ring, true);

        _palette = AssetDatabase.LoadAssetAtPath<PurifyFxPalette>(PalettePath);
        if (_palette == null)
        {
            _palette = ScriptableObject.CreateInstance<PurifyFxPalette>();
            AssetDatabase.CreateAsset(_palette, PalettePath);
        }
        return _additive != null && _alpha != null && _ring != null;
    }

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name))
        {
            AssetDatabase.CreateFolder(parent, name);
        }
    }

    // 柔邊圓點：中心最亮、往外平滑變淡
    private static float DotAlpha(float d)
    {
        float a = Mathf.Clamp01(1f - d);
        a = a * a * (3f - 2f * a);
        return Mathf.Pow(a, 1.4f);
    }

    // 柔邊光圈：半徑 0.78 處最亮
    private static float RingAlpha(float d)
    {
        float x = (d - 0.78f) / 0.1f;
        float a = Mathf.Exp(-x * x);
        return d > 1f ? 0f : a;
    }

    private static Texture2D WriteTexture(string assetPath, int size, System.Func<float, float> alphaOf)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alphaOf(d)));
            }
        }
        tex.Apply();

        string fullPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);
        File.WriteAllBytes(fullPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static Material CreateOrUpdateMaterial(string path, Shader shader, Texture2D tex, bool additive)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
        {
            mat = new Material(shader);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        SetFloatIfExists(mat, "_Surface", 1f);                    // Transparent
        SetFloatIfExists(mat, "_Blend", additive ? 2f : 0f);      // 2 = Additive, 0 = Alpha
        SetFloatIfExists(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
        SetFloatIfExists(mat, "_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        SetFloatIfExists(mat, "_SrcBlendAlpha", (float)BlendMode.One);
        SetFloatIfExists(mat, "_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        SetFloatIfExists(mat, "_ZWrite", 0f);
        SetFloatIfExists(mat, "_Cull", 0f);                       // 雙面
        SetFloatIfExists(mat, "_SoftParticlesEnabled", 0f);
        SetFloatIfExists(mat, "_CameraFadingEnabled", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHAMODULATE_ON");
        mat.DisableKeyword("_SOFTPARTICLES_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;

        if (isNew)
        {
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    private static void SetFloatIfExists(Material mat, string name, float value)
    {
        if (mat.HasProperty(name))
        {
            mat.SetFloat(name, value);
        }
    }

    // ───────────────────────── 粒子工具 ─────────────────────────

    private static ParticleSystem NewSystem(GameObject go, Material mat)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 300;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 2f;
        return ps;
    }

    private static ParticleSystem NewChild(Transform parent, string name, Material mat, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return NewSystem(go, mat);
    }

    // 透明度隨時間：times/alphas 成對
    private static void SetAlphaOverLife(ParticleSystem ps, float[] times, float[] alphas)
    {
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        GradientAlphaKey[] keys = new GradientAlphaKey[times.Length];
        for (int i = 0; i < times.Length; i++)
        {
            keys[i] = new GradientAlphaKey(alphas[i], times[i]);
        }
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, keys);
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    // 大小隨時間（倍率）
    private static void SetSizeOverLife(ParticleSystem ps, params Vector2[] keys)
    {
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve curve = new AnimationCurve();
        float max = 0f;
        foreach (Vector2 k in keys)
        {
            max = Mathf.Max(max, k.y);
        }
        foreach (Vector2 k in keys)
        {
            curve.AddKey(new Keyframe(k.x, k.y / max));
        }
        size.size = new ParticleSystem.MinMaxCurve(max, curve);
    }

    private static void SetDamping(ParticleSystem ps, float limit, float dampen)
    {
        ParticleSystem.LimitVelocityOverLifetimeModule lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.limit = new ParticleSystem.MinMaxCurve(limit);
        lim.dampen = dampen;
    }

    private static void SetCone(ParticleSystem ps, float angle, float radius)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = radius;
        shape.radiusThickness = 1f;
    }

    private static void SetSphere(ParticleSystem ps, float radius)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
    }

    // 平放在地上的圓圈（往上飄的光點用）
    private static void SetFlatCircle(ParticleSystem ps, float radius, float thickness)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = thickness;
        shape.rotation = new Vector3(90f, 0f, 0f);
    }

    // 平放的光圈、地面光：產生點往上抬一點，避免和地板重疊閃爍（根物件放在地面高度時也一樣）
    private static void SetGroundLift(ParticleSystem ps, float lift)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.0001f;
        shape.radiusThickness = 0f;
        shape.position = new Vector3(0f, lift, 0f);
    }

    private static void SetStretch(ParticleSystem ps, float velocityScale, float lengthScale)
    {
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = velocityScale;
        r.lengthScale = lengthScale;
    }

    private static void SetHorizontal(ParticleSystem ps)
    {
        ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
    }

    private static void SetNoise(ParticleSystem ps, float strength, float frequency)
    {
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = new ParticleSystem.MinMaxCurve(strength);
        noise.frequency = frequency;
        noise.scrollSpeed = 0.3f;
    }

    private static void SetRandomRotation(ParticleSystem ps)
    {
        ParticleSystem.MainModule main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
    }

    // 同一個特效裡各層的前後順序：order 越大越晚畫（在上面）。
    // 用 sortingFudge（只在距離相近時微調），不用 sortingOrder，避免特效永遠畫在 B 的煙霧前面。
    private static void SetSortOrder(ParticleSystem ps, int order)
    {
        ps.GetComponent<ParticleSystemRenderer>().sortingFudge = -order * 10f;
    }

    private static void SetLoop(ParticleSystem ps, bool prewarm)
    {
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.prewarm = prewarm;
    }

    private static PurifyFxLayer Layer(string name, ParticleSystem ps, PurifyColorRole color, float alpha,
        Vector2 size, Vector2 lifetime, Vector2 speed, int burst, float rate, float duration,
        float shapeRadius = 0f, Vector2 rise = default)
    {
        return new PurifyFxLayer
        {
            Name = name,
            System = ps,
            Color = color,
            Alpha = alpha,
            Size = size,
            Lifetime = lifetime,
            Speed = speed,
            Burst = burst,
            Rate = rate,
            Duration = duration,
            ShapeRadius = shapeRadius,
            RiseSpeed = rise
        };
    }

    private static void SavePrefab(GameObject root, PurifyFx fx, PurifyFxLayer[] layers, string path)
    {
        fx.EditorSetup(_palette, layers);
        fx.ApplySettings(1f);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    // ───────────────────────── V05 命中 ─────────────────────────
    // 中心白色閃光 + 淡綠光暈 + 往外散的白綠細光點，約 0.3 秒結束。
    // 播放位置 = 命中點；打中 BOSS 時 Play(1.5)。

    private static void BuildHit()
    {
        GameObject root = new GameObject("FX_PurifyHit");
        ParticleSystem flash = NewSystem(root, _additive);
        SetSizeOverLife(flash, new Vector2(0f, 0.5f), new Vector2(1f, 1.25f));
        SetAlphaOverLife(flash, new[] { 0f, 1f }, new[] { 1f, 0f });
        SetSortOrder(flash, 2);

        ParticleSystem halo = NewChild(root.transform, "Halo", _additive, Vector3.zero);
        SetSizeOverLife(halo, new Vector2(0f, 0.6f), new Vector2(1f, 1.4f));
        SetAlphaOverLife(halo, new[] { 0f, 0.25f, 1f }, new[] { 1f, 0.6f, 0f });
        SetSortOrder(halo, 0);

        ParticleSystem sparks = NewChild(root.transform, "Sparks", _additive, Vector3.zero);
        SetSphere(sparks, 0.05f);
        SetStretch(sparks, 0.035f, 1.5f);
        SetDamping(sparks, 0.5f, 0.35f);
        SetSizeOverLife(sparks, new Vector2(0f, 1f), new Vector2(1f, 0f));
        SetAlphaOverLife(sparks, new[] { 0f, 0.6f, 1f }, new[] { 1f, 1f, 0f });
        SetSortOrder(sparks, 1);

        PurifyFx fx = root.AddComponent<PurifyFx>();
        PurifyFxLayer[] layers =
        {
            Layer("中心閃光", flash, PurifyColorRole.Core, 0.9f, new Vector2(0.5f, 0.5f), new Vector2(0.12f, 0.12f), Vector2.zero, 1, 0f, 0.3f),
            Layer("淡綠光暈", halo, PurifyColorRole.Mint, 0.35f, new Vector2(1.0f, 1.0f), new Vector2(0.16f, 0.16f), Vector2.zero, 1, 0f, 0.3f),
            Layer("細光點", sparks, PurifyColorRole.MintCyan, 1f, new Vector2(0.04f, 0.08f), new Vector2(0.16f, 0.28f), new Vector2(3f, 5.5f), 10, 0f, 0.3f, 0.05f)
        };
        SavePrefab(root, fx, layers, HitPrefabPath);
    }

    // ───────────────────────── V11 噴霧 ─────────────────────────
    // 沿著物件的前方（藍色 Z 軸）噴出：瓶口小閃光 + 白色淨化霧 + 細小水珠，約 0.7 秒。

    private static void BuildSprayMist()
    {
        GameObject root = new GameObject("FX_SprayMist");
        ParticleSystem mist = NewSystem(root, _alpha);
        SetCone(mist, 13f, 0.02f);
        SetDamping(mist, 0.3f, 0.2f);
        SetRandomRotation(mist);
        SetSizeOverLife(mist, new Vector2(0f, 1f), new Vector2(1f, 6f));
        SetAlphaOverLife(mist, new[] { 0f, 0.1f, 0.5f, 1f }, new[] { 0f, 1f, 0.6f, 0f });
        ParticleSystem.MainModule mistMain = mist.main;
        mistMain.gravityModifier = -0.02f;
        SetSortOrder(mist, 0);

        ParticleSystem drops = NewChild(root.transform, "Droplets", _additive, Vector3.zero);
        SetCone(drops, 6f, 0.01f);
        SetStretch(drops, 0.02f, 1.2f);
        SetDamping(drops, 1f, 0.15f);
        SetAlphaOverLife(drops, new[] { 0f, 0.7f, 1f }, new[] { 1f, 0.8f, 0f });
        SetSortOrder(drops, 1);

        ParticleSystem muzzle = NewChild(root.transform, "MuzzleFlash", _additive, Vector3.zero);
        SetAlphaOverLife(muzzle, new[] { 0f, 1f }, new[] { 1f, 0f });
        SetSortOrder(muzzle, 2);

        PurifyFx fx = root.AddComponent<PurifyFx>();
        PurifyFxLayer[] layers =
        {
            Layer("淨化霧", mist, PurifyColorRole.Mist, 0.32f, new Vector2(0.05f, 0.1f), new Vector2(0.45f, 0.7f), new Vector2(3.5f, 6f), 24, 0f, 0.3f, 0.02f),
            Layer("細小水珠", drops, PurifyColorRole.Core, 0.9f, new Vector2(0.015f, 0.035f), new Vector2(0.2f, 0.35f), new Vector2(5f, 8f), 10, 0f, 0.3f, 0.01f),
            Layer("瓶口閃光", muzzle, PurifyColorRole.Core, 0.7f, new Vector2(0.18f, 0.18f), new Vector2(0.08f, 0.08f), Vector2.zero, 1, 0f, 0.3f)
        };
        SavePrefab(root, fx, layers, SprayPrefabPath);
    }

    // ───────────────────────── V12 貼片回血 ─────────────────────────
    // 物件原點 = 玩家腳底。腳下淡綠光圈擴散 + 身體周圍往上飄的光點 + 幾顆明亮白色光點，約 1.2 秒。
    // 畫面邊緣綠光是另一個元件 HealEdgeGlow（不在這個 Prefab 裡）。

    private static void BuildPatchHeal()
    {
        GameObject root = new GameObject("FX_PatchHeal");
        ParticleSystem ring = NewSystem(root, _ring);
        SetHorizontal(ring);
        SetGroundLift(ring, 0.04f);
        SetSizeOverLife(ring, new Vector2(0f, 0.6f), new Vector2(1f, 1.3f));
        SetAlphaOverLife(ring, new[] { 0f, 0.15f, 1f }, new[] { 0f, 1f, 0f });

        ParticleSystem motes = NewChild(root.transform, "RisingMotes", _additive, new Vector3(0f, 0.1f, 0f));
        SetFlatCircle(motes, 0.45f, 0.3f);
        SetNoise(motes, 0.3f, 1.5f);
        SetSizeOverLife(motes, new Vector2(0f, 0.6f), new Vector2(0.3f, 1f), new Vector2(1f, 0.2f));
        SetAlphaOverLife(motes, new[] { 0f, 0.15f, 0.7f, 1f }, new[] { 0f, 1f, 0.8f, 0f });
        SetSortOrder(motes, 1);

        ParticleSystem sparkle = NewChild(root.transform, "BrightSparkles", _additive, new Vector3(0f, 0.3f, 0f));
        SetFlatCircle(sparkle, 0.4f, 0.5f);
        SetSizeOverLife(sparkle, new Vector2(0f, 0.3f), new Vector2(0.2f, 1f), new Vector2(1f, 0f));
        SetAlphaOverLife(sparkle, new[] { 0f, 0.1f, 0.75f, 1f }, new[] { 0f, 1f, 1f, 0f });
        SetSortOrder(sparkle, 2);

        PurifyFx fx = root.AddComponent<PurifyFx>();
        PurifyFxLayer[] layers =
        {
            Layer("腳下光圈", ring, PurifyColorRole.Mint, 0.75f, new Vector2(1.3f, 1.3f), new Vector2(0.6f, 0.6f), Vector2.zero, 1, 0f, 0.6f),
            Layer("往上飄的光點", motes, PurifyColorRole.MintCyan, 1f, new Vector2(0.06f, 0.13f), new Vector2(0.8f, 1.2f), Vector2.zero, 0, 45f, 0.6f, 0.45f, new Vector2(0.9f, 1.7f)),
            Layer("明亮光點", sparkle, PurifyColorRole.Core, 1f, new Vector2(0.12f, 0.2f), new Vector2(0.7f, 1.0f), Vector2.zero, 8, 0f, 0.6f, 0.4f, new Vector2(1.4f, 2.2f))
        };
        SavePrefab(root, fx, layers, PatchPrefabPath);
    }

    // ───────────────────────── V07 教學發光 ─────────────────────────
    // 循環：地上慢慢明暗閃爍的光圈 + 淡淡地面光 + 往上飄的光點（不做半空柔光：在灰色背景上看起來像煙）。
    // 預設光圈直徑 3 公尺（= 教學「走到發光位置」的判定半徑 1.5 公尺）。用 StopLoop() 關閉。

    private static void BuildTutorialGlow()
    {
        GameObject root = new GameObject("FX_TutorialGlow");
        ParticleSystem ring = NewSystem(root, _ring);
        root.transform.position = Vector3.zero;
        SetLoop(ring, true);
        SetHorizontal(ring);
        SetGroundLift(ring, 0.04f);
        SetSizeOverLife(ring, new Vector2(0f, 0.85f), new Vector2(1f, 1.05f));
        SetAlphaOverLife(ring, new[] { 0f, 0.35f, 1f }, new[] { 0f, 1f, 0f });
        SetSortOrder(ring, 1);

        ParticleSystem floor = NewChild(root.transform, "FloorGlow", _additive, Vector3.zero);
        SetLoop(floor, true);
        SetHorizontal(floor);
        SetGroundLift(floor, 0.03f);
        SetAlphaOverLife(floor, new[] { 0f, 0.4f, 1f }, new[] { 0f, 1f, 0f });
        SetSortOrder(floor, 0);

        ParticleSystem motes = NewChild(root.transform, "RisingMotes", _additive, new Vector3(0f, 0.05f, 0f));
        SetLoop(motes, true);
        SetFlatCircle(motes, 1.3f, 0.4f);
        SetNoise(motes, 0.2f, 1f);
        SetSizeOverLife(motes, new Vector2(0f, 0.5f), new Vector2(0.3f, 1f), new Vector2(1f, 0.3f));
        SetAlphaOverLife(motes, new[] { 0f, 0.2f, 0.7f, 1f }, new[] { 0f, 1f, 0.7f, 0f });
        SetSortOrder(motes, 2);


        PurifyFx fx = root.AddComponent<PurifyFx>();
        PurifyFxLayer[] layers =
        {
            Layer("地面光圈", ring, PurifyColorRole.Mint, 0.6f, new Vector2(3f, 3f), new Vector2(1.6f, 1.6f), Vector2.zero, 0, 1.25f, 1.6f),
            Layer("地面柔光", floor, PurifyColorRole.Mint, 0.1f, new Vector2(2.6f, 2.6f), new Vector2(1.6f, 1.6f), Vector2.zero, 0, 1.25f, 1.6f),
            Layer("往上飄的光點", motes, PurifyColorRole.MintCyan, 0.9f, new Vector2(0.05f, 0.1f), new Vector2(1.2f, 1.8f), Vector2.zero, 0, 10f, 1.6f, 1.3f, new Vector2(0.4f, 0.9f))
        };
        SavePrefab(root, fx, layers, TutorialPrefabPath);
    }

    // ───────────────────────── V13 口嚼錠：地面擴散光環 ─────────────────────────
    // 物件原點 = 玩家腳下的地面。淡青主光環＋淡綠內圈餘波，0.5 秒擴散到「半徑 1 公尺」後淡出（約 0.8 秒結束）。
    // 播放時 Play(清除半徑, 時間倍率)：大小倍率 = 清除半徑（15 → 半徑 15 公尺），時間倍率 = 擴散秒數 ÷ 0.5。

    private static void BuildGumRing()
    {
        const float life = 0.8f;
        const float expandAt = 0.5f / life; // 存活時間的這個比例時剛好擴散到最大
        float endSize = 1f / RingVisibleRadiusPerSize; // 半徑 1 公尺需要的粒子大小

        GameObject root = new GameObject("FX_GumClearRing");
        ParticleSystem ring = NewSystem(root, _ring);
        SetHorizontal(ring);
        SetGroundLift(ring, 0.06f);
        SetSizeOverLife(ring, new Vector2(0f, 0.04f), new Vector2(expandAt * 0.5f, 0.75f), new Vector2(expandAt, 1f), new Vector2(1f, 1.03f));
        SetAlphaOverLife(ring, new[] { 0f, 0.05f, expandAt, 1f }, new[] { 0f, 1f, 0.8f, 0f });
        SetHugeParticles(ring);
        SetSortOrder(ring, 1);

        ParticleSystem echo = NewChild(root.transform, "InnerEcho", _ring, Vector3.zero);
        SetHorizontal(echo);
        SetGroundLift(echo, 0.05f);
        SetSizeOverLife(echo, new Vector2(0f, 0.02f), new Vector2(expandAt, 0.8f), new Vector2(1f, 0.86f));
        SetAlphaOverLife(echo, new[] { 0f, 0.12f, expandAt, 1f }, new[] { 0f, 1f, 0.6f, 0f });
        SetHugeParticles(echo);
        SetSortOrder(echo, 0);

        PurifyFx fx = root.AddComponent<PurifyFx>();
        PurifyFxLayer[] layers =
        {
            Layer("淡青擴散光環", ring, PurifyColorRole.Cyan, 0.85f, new Vector2(endSize, endSize), new Vector2(life, life), Vector2.zero, 1, 0f, 0.3f),
            Layer("淡綠內圈餘波", echo, PurifyColorRole.Mint, 0.35f, new Vector2(endSize, endSize), new Vector2(life, life), Vector2.zero, 1, 0f, 0.3f)
        };
        SavePrefab(root, fx, layers, GumRingPrefabPath);
    }

    // 很大的粒子（光環半徑 15 公尺）不要被「最大螢幕大小」縮小，否則近看時光環會變小
    private static void SetHugeParticles(ParticleSystem ps)
    {
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.maxParticleSize = 100f;
        r.minParticleSize = 0f;
    }

    // ───────────────────────── V13 口嚼錠：被清掉的煙霧區冒出白色光點 ─────────────────────────
    // 物件原點 = 煙霧區中心往上一點。白色小閃光＋往外散開後往上飄的白色光點，約 0.9 秒。

    private static void BuildGumPuff()
    {
        GameObject root = new GameObject("FX_GumClearPuff");
        ParticleSystem flash = NewSystem(root, _additive);
        SetSizeOverLife(flash, new Vector2(0f, 0.6f), new Vector2(1f, 1.3f));
        SetAlphaOverLife(flash, new[] { 0f, 1f }, new[] { 1f, 0f });
        SetSortOrder(flash, 2);

        ParticleSystem motes = NewChild(root.transform, "WhiteMotes", _additive, Vector3.zero);
        SetSphere(motes, 0.5f);
        SetDamping(motes, 0.3f, 0.25f);
        SetNoise(motes, 0.25f, 1.5f);
        SetSizeOverLife(motes, new Vector2(0f, 0.5f), new Vector2(0.2f, 1f), new Vector2(1f, 0.2f));
        SetAlphaOverLife(motes, new[] { 0f, 0.1f, 0.65f, 1f }, new[] { 0f, 1f, 0.8f, 0f });
        SetSortOrder(motes, 1);

        ParticleSystem tint = NewChild(root.transform, "CyanSparkles", _additive, Vector3.zero);
        SetSphere(tint, 0.4f);
        SetDamping(tint, 0.3f, 0.25f);
        SetSizeOverLife(tint, new Vector2(0f, 0.4f), new Vector2(0.2f, 1f), new Vector2(1f, 0f));
        SetAlphaOverLife(tint, new[] { 0f, 0.1f, 0.7f, 1f }, new[] { 0f, 1f, 0.9f, 0f });
        SetSortOrder(tint, 0);

        PurifyFx fx = root.AddComponent<PurifyFx>();
        PurifyFxLayer[] layers =
        {
            Layer("中心白光", flash, PurifyColorRole.Core, 0.5f, new Vector2(1.0f, 1.0f), new Vector2(0.22f, 0.22f), Vector2.zero, 1, 0f, 0.3f),
            Layer("白色光點", motes, PurifyColorRole.Core, 1f, new Vector2(0.07f, 0.13f), new Vector2(0.55f, 0.9f), new Vector2(0.8f, 1.6f), 14, 0f, 0.3f, 0.5f, new Vector2(0.5f, 1.0f)),
            Layer("淡青點綴", tint, PurifyColorRole.MintCyan, 0.9f, new Vector2(0.05f, 0.09f), new Vector2(0.5f, 0.8f), new Vector2(0.6f, 1.2f), 6, 0f, 0.3f, 0.4f, new Vector2(0.4f, 0.8f))
        };
        SavePrefab(root, fx, layers, GumPuffPrefabPath);
    }

    // ───────────────────────── V14 捏熄菸蒂 ─────────────────────────
    // 物件原點 = 菸頭。暖橘小閃光＋幾顆往外迸、往下掉的小火星，接著一縷細白煙往上飄並淡掉，約 0.6 秒。

    private static void BuildSnuffSpark()
    {
        GameObject root = new GameObject("FX_SnuffSpark");
        ParticleSystem flash = NewSystem(root, _additive);
        SetAlphaOverLife(flash, new[] { 0f, 1f }, new[] { 1f, 0f });
        SetSortOrder(flash, 2);

        ParticleSystem sparks = NewChild(root.transform, "Sparks", _additive, Vector3.zero);
        SetSphere(sparks, 0.01f);
        SetStretch(sparks, 0.04f, 1.2f);
        SetDamping(sparks, 0.4f, 0.3f);
        SetSizeOverLife(sparks, new Vector2(0f, 1f), new Vector2(1f, 0.2f));
        SetAlphaOverLife(sparks, new[] { 0f, 0.6f, 1f }, new[] { 1f, 1f, 0f });
        ParticleSystem.MainModule sparkMain = sparks.main;
        sparkMain.gravityModifier = 0.5f; // 火星往下掉
        SetSortOrder(sparks, 1);

        ParticleSystem wisp = NewChild(root.transform, "SmokeWisp", _alpha, Vector3.zero);
        SetSphere(wisp, 0.005f);
        SetNoise(wisp, 0.06f, 2f);
        SetRandomRotation(wisp);
        SetSizeOverLife(wisp, new Vector2(0f, 1f), new Vector2(1f, 3.2f));
        SetAlphaOverLife(wisp, new[] { 0f, 0.15f, 0.5f, 1f }, new[] { 0f, 1f, 0.6f, 0f });
        SetSortOrder(wisp, 0);

        PurifyFx fx = root.AddComponent<PurifyFx>();
        PurifyFxLayer[] layers =
        {
            Layer("菸頭閃光", flash, PurifyColorRole.Ember, 0.8f, new Vector2(0.09f, 0.09f), new Vector2(0.09f, 0.09f), Vector2.zero, 1, 0f, 0.2f),
            Layer("小火星", sparks, PurifyColorRole.Ember, 1f, new Vector2(0.012f, 0.024f), new Vector2(0.18f, 0.32f), new Vector2(0.7f, 1.5f), 7, 0f, 0.2f, 0.01f),
            Layer("細煙", wisp, PurifyColorRole.Mist, 0.45f, new Vector2(0.03f, 0.05f), new Vector2(0.4f, 0.55f), Vector2.zero, 0, 60f, 0.12f, 0f, new Vector2(0.35f, 0.6f))
        };
        SavePrefab(root, fx, layers, SnuffPrefabPath);
    }
}
