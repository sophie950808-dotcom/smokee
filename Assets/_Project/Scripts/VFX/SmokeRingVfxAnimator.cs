using UnityEngine;

/// <summary>
/// B15 菸圈飛行特效控制器（掛在 SmokeRingVisual.prefab 上）：
/// 隱藏原本實心像輪胎的 3D 圓環 Mesh，改由三層柔邊煙霧粒子組成真正旋轉飄散的菸圈：
/// 1. 主煙霧環（灰黑濃煙蓬鬆環狀旋轉）
/// 2. 內圈餘燼微光（暗紫／橘紅星火點綴，在暴風暗天色裡仍清楚好閃避）
/// 3. 飛行煙霧尾流（世界空間殘留飄散）
/// </summary>
public class SmokeRingVfxAnimator : MonoBehaviour
{
    [SerializeField] private float _spinSpeed = 210f;
    [SerializeField] private float _pulseSpeed = 6.5f;

    private Vector3 _baseScale;

    private void Awake()
    {
        _baseScale = transform.localScale;
        HideSolidTireMeshes();
        BuildSmokeRingBodyParticles();
        BuildInnerEmberGlowParticles();
        BuildTrailMistParticles();
    }

    private void Update()
    {
        transform.Rotate(0f, 0f, _spinSpeed * Time.deltaTime, Space.Self);
        float pulse = 1f + 0.07f * Mathf.Sin(Time.time * _pulseSpeed);
        transform.localScale = _baseScale * pulse;
    }

    private void HideSolidTireMeshes()
    {
        foreach (MeshRenderer mr in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr != null) mr.enabled = false;
        }
    }

    private void BuildSmokeRingBodyParticles()
    {
        GameObject go = new GameObject("SmokeRing_SoftBody_B15");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.46f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.46f, 0.78f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.20f, 0.18f, 0.24f, 0.74f),
            new Color(0.48f, 0.45f, 0.52f, 0.62f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 140;

        var emission = ps.emission;
        emission.rateOverTime = 95f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.54f;
        shape.radiusThickness = 0.24f;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.72f),
            new Keyframe(0.4f, 1.05f),
            new Keyframe(1f, 1.38f));
        size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.88f, 0.85f, 0.94f), 0f),
                new GradientColorKey(new Color(0.65f, 0.62f, 0.70f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.88f, 0.18f),
                new GradientAlphaKey(0.75f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = g;

        ConfigureSoftParticleRenderer(ps, sortingFudge: 0f);
        ps.Play();
    }

    private void BuildInnerEmberGlowParticles()
    {
        GameObject go = new GameObject("SmokeRing_EmberInner_B15");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.24f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.62f, 0.22f, 0.72f, 0.62f),
            new Color(1.00f, 0.38f, 0.12f, 0.72f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 80;

        var emission = ps.emission;
        emission.rateOverTime = 48f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.44f;
        shape.radiusThickness = 0.18f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.85f, 0.78f), 0f),
                new GradientColorKey(new Color(0.75f, 0.32f, 0.85f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.85f, 0.25f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = g;

        ConfigureSoftParticleRenderer(ps, sortingFudge: -0.4f);
        ps.Play();
    }

    private void BuildTrailMistParticles()
    {
        GameObject go = new GameObject("SmokeRingTrail_B15");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.82f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.32f, 0.30f, 0.38f, 0.56f),
            new Color(0.62f, 0.58f, 0.66f, 0.44f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.05f;
        main.maxParticles = 100;

        var emission = ps.emission;
        emission.rateOverTime = 46f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.52f;
        shape.radiusThickness = 0.3f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 1.7f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.72f, 0.80f), 1f) },
            new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ConfigureSoftParticleRenderer(ps, sortingFudge: 0.2f);
        ps.Play();
    }

    private static void ConfigureSoftParticleRenderer(ParticleSystem ps, float sortingFudge)
    {
        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr == null) return;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.sortingFudge = sortingFudge;
    }
}
