using UnityEngine;

/// <summary>
/// B27 打擊與消散特效總管（自動隨場景啟動，不需手動擺放物件）：
/// 1. 監聽 PlayerAttack.OnHitResolved：命中菸怪或 BOSS（近戰／噴霧）時，在命中點噴出灰白煙霧粒子爆發。
/// 2. 提供 SpawnDefeatBurst：擊敗菸怪時噴出「灰白煙霧散開＋淡綠／白色淨化微光」雙層消散特效。
/// 使用 URP 相容的軟圓粒子材質，保證不出現粉紅材質錯誤。
/// </summary>
public class HitVfxSpawner : MonoBehaviour
{
    private static HitVfxSpawner _instance;
    private static Material _sharedParticleMat;
    private static Texture2D _sharedSoftCircleTex;

    private PlayerAttack _subscribedAttack;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _sharedParticleMat = null;
        _sharedSoftCircleTex = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureExists()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("HitVfxSpawner");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<HitVfxSpawner>();
    }

    private void Update()
    {
        if (_subscribedAttack == null)
        {
            PlayerAttack attack = FindFirstObjectByType<PlayerAttack>();
            if (attack != null)
            {
                _subscribedAttack = attack;
                _subscribedAttack.OnHitResolved += HandleHitResolved;
            }
        }
    }

    private void OnDestroy()
    {
        if (_subscribedAttack != null)
        {
            _subscribedAttack.OnHitResolved -= HandleHitResolved;
            _subscribedAttack = null;
        }
        if (_instance == this) _instance = null;
    }

    private void HandleHitResolved(HitInfo info)
    {
        if (info.Blocked) return;

        Vector3 point = info.Point;
        if (point == Vector3.zero && info.TargetComponent != null)
        {
            point = info.TargetComponent.transform.position + Vector3.up * 0.8f;
        }

        Vector3 dir = info.Direction.sqrMagnitude > 0.001f ? info.Direction.normalized : Vector3.up;

        if (info.IsBoss)
        {
            bool isSpray = info.Source == DamageSource.Spray;
            SpawnHitSmokeBurst(point, dir, isBoss: true, withPurifyMist: isSpray);
        }
        else
        {
            SpawnHitSmokeBurst(point, dir, isBoss: false, withPurifyMist: false);
        }
    }

    /// <summary>命中菸怪或 BOSS 時在命中點噴出煙霧粒子爆發。</summary>
    public static void SpawnHitSmokeBurst(Vector3 point, Vector3 direction, bool isBoss, bool withPurifyMist)
    {
        GameObject root = new GameObject(isBoss ? "BossHitSmokeBurst" : "MonsterHitSmokeBurst");
        root.transform.position = point;
        if (direction.sqrMagnitude > 0.001f)
        {
            root.transform.rotation = Quaternion.LookRotation(direction);
        }

        // 灰白煙霧噴散
        ParticleSystem smokePs = root.AddComponent<ParticleSystem>();
        smokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 【A 修改，2026-12-17】新加的粒子會自動開始播放，先停下才能設定 duration（否則 Console 報錯）
        var main = smokePs.main;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
        main.startSpeed = isBoss
            ? new ParticleSystem.MinMaxCurve(2.2f, 5.0f)
            : new ParticleSystem.MinMaxCurve(1.6f, 3.8f);
        main.startSize = isBoss
            ? new ParticleSystem.MinMaxCurve(0.45f, 0.95f)
            : new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.58f, 0.60f, 0.63f, 0.85f),
            new Color(0.88f, 0.90f, 0.92f, 0.78f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.15f;
        main.playOnAwake = false;

        var emission = smokePs.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, isBoss ? (short)16 : (short)12) });

        var shape = smokePs.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = isBoss ? 0.35f : 0.18f;

        if (isBoss)
        {
            ApplyFadeOutAndShrink(smokePs, growFactor: 1.45f);
        }
        else
        {
            // 【A 修改，2026-12-20】打中菸怪的煙改成和 NPC 吐煙一樣柔（BOSS 維持原樣）
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startColor = new Color(0.76f, 0.78f, 0.82f, 0.62f);
            ApplySmokeFade(smokePs, 2.0f);
        }
        ConfigureRenderer(smokePs);
        smokePs.Play();

        // 若是噴霧命中 BOSS，額外加一點淡白綠淨化霧氣
        if (withPurifyMist)
        {
            CreateChildSparkleLayer(root.transform, count: 10, minSpeed: 1.2f, maxSpeed: 3.0f, minSize: 0.18f, maxSize: 0.38f, lifetime: 0.55f);
        }

        Destroy(root, 1.2f);
    }

    /// <summary>擊敗菸怪時噴出「灰白煙霧散開＋淡綠／白色淨化微光」消散特效。</summary>
    public static void SpawnDefeatBurst(Vector3 position, bool softSmoke = false)
    {
        GameObject root = new GameObject("MonsterDefeatPurifyVFX");
        root.transform.position = position + Vector3.up * 0.45f;

        // 第一層：較大的灰白煙霧向四周散開
        ParticleSystem smokePs = root.AddComponent<ParticleSystem>();
        smokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 【A 修改，2026-12-17】新加的粒子會自動開始播放，先停下才能設定 duration（否則 Console 報錯）
        var main = smokePs.main;
        main.loop = false;
        main.duration = 0.8f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.55f, 0.58f, 0.62f, 0.82f),
            new Color(0.90f, 0.93f, 0.95f, 0.72f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.2f;
        main.playOnAwake = false;

        var emission = smokePs.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });

        var shape = smokePs.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.4f;

        if (softSmoke)
        {
            // 【A 修改，2026-12-20】菸怪消散改成和 NPC 吐煙一樣的柔煙，散得慢一點（BOSS 倒下維持原樣）
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.70f, 0.72f, 0.76f, 0.60f),
                new Color(0.86f, 0.88f, 0.92f, 0.55f));
            ApplySmokeFade(smokePs, 2.1f);
        }
        else
        {
            ApplyFadeOutAndShrink(smokePs, growFactor: 1.7f);
        }
        ConfigureRenderer(smokePs);
        smokePs.Play();

        // 第二層：淡綠與白色淨化微光往上飄散
        CreateChildSparkleLayer(root.transform, count: 18, minSpeed: 1.2f, maxSpeed: 3.4f, minSize: 0.14f, maxSize: 0.34f, lifetime: 0.9f);

        Destroy(root, 1.6f);
    }

    private static void CreateChildSparkleLayer(Transform parent, short count, float minSpeed, float maxSpeed, float minSize, float maxSize, float lifetime)
    {
        GameObject child = new GameObject("PurifySparkles");
        child.transform.SetParent(parent, false);

        ParticleSystem ps = child.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 【A 修改，2026-12-17】新加的粒子會自動開始播放，先停下才能設定 duration（否則 Console 報錯）
        var main = ps.main;
        main.loop = false;
        main.duration = lifetime;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.55f, 0.96f, 0.72f, 0.95f),
            new Color(0.95f, 1f, 0.97f, 0.95f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.35f;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;

        ApplyFadeOutAndShrink(ps, growFactor: 0.3f);
        ConfigureRenderer(ps);
        ps.Play();
    }

    private static void ApplyFadeOutAndShrink(ParticleSystem ps, float growFactor)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.8f, 0.45f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = g;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 0.6f),
            new Keyframe(0.3f, 1f),
            new Keyframe(1f, growFactor)
        );
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }

    private static void ConfigureRenderer(ParticleSystem ps)
    {
        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr == null) return;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = GetOrCreateParticleMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }

    /// <summary>
    /// 【A 新增，2026-12-20】把持續冒煙的粒子（菸怪、開場朋友）改成和 NPC 吐煙一樣的柔邊煙霧：
    /// 柔邊圓形、灰白半透明、淡入淡出、邊飄邊變大。sizeScale 依物件大小調整。
    /// </summary>
    public static void ApplySoftSmokeStyle(ParticleSystem ps, float sizeScale, float ratePerSecond)
    {
        if (ps == null) return;

        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.75f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f * sizeScale, 0.55f * sizeScale);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.60f, 0.62f, 0.66f, 0.50f),
            new Color(0.80f, 0.82f, 0.86f, 0.62f));
        main.simulationSpace = ParticleSystemSimulationSpace.World; // 走動時煙會留在後面
        main.gravityModifier = -0.06f;

        var emission = ps.emission;
        emission.rateOverTime = ratePerSecond;

        ApplySmokeFade(ps, 2.0f);
        ConfigureRenderer(ps);
    }

    /// <summary>和 NPC 吐煙相同的淡入淡出與變大。</summary>
    private static void ApplySmokeFade(ParticleSystem ps, float growEnd)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, growEnd)));
    }

    public static Material GetSharedParticleMaterial()
    {
        return GetOrCreateParticleMaterial();
    }

    private static Material GetOrCreateParticleMaterial()
    {
        if (_sharedParticleMat != null) return _sharedParticleMat;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        _sharedParticleMat = new Material(shader) { name = "HitVfxSoftParticleMat" };
        Texture2D tex = GetOrCreateSoftCircleTexture();
        if (_sharedParticleMat.HasProperty("_BaseMap")) _sharedParticleMat.SetTexture("_BaseMap", tex);
        if (_sharedParticleMat.HasProperty("_MainTex")) _sharedParticleMat.SetTexture("_MainTex", tex);
        if (_sharedParticleMat.HasProperty("_Surface")) _sharedParticleMat.SetFloat("_Surface", 1f); // Transparent
        if (_sharedParticleMat.HasProperty("_Blend")) _sharedParticleMat.SetFloat("_Blend", 0f);     // Alpha
        if (_sharedParticleMat.HasProperty("_SrcBlend")) _sharedParticleMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (_sharedParticleMat.HasProperty("_DstBlend")) _sharedParticleMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (_sharedParticleMat.HasProperty("_ZWrite")) _sharedParticleMat.SetFloat("_ZWrite", 0f);
        _sharedParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _sharedParticleMat.renderQueue = 3000;
        return _sharedParticleMat;
    }

    private static Texture2D GetOrCreateSoftCircleTexture()
    {
        if (_sharedSoftCircleTex != null) return _sharedSoftCircleTex;

        const int size = 64;
        _sharedSoftCircleTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "HitVfxSoftCircle",
            wrapMode = TextureWrapMode.Clamp
        };

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a); // smoothstep soft falloff
                _sharedSoftCircleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        _sharedSoftCircleTex.Apply();
        return _sharedSoftCircleTex;
    }
}
