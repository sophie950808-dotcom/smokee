using UnityEngine;

/// <summary>
/// B15 菸圈／菸炮飛行特效控制器（掛在 SmokeRingVisual.prefab 上）：
/// 高速旋轉立體低多邊形煙環、發光餘燼微閃，並持續在後方拉出灰煙尾流粒子。
/// </summary>
public class SmokeRingVfxAnimator : MonoBehaviour
{
    [SerializeField] private float _spinSpeed = 240f;
    [SerializeField] private float _pulseSpeed = 7f;
    private ParticleSystem _trailPs;
    private Vector3 _baseScale;

    private void Awake()
    {
        _baseScale = transform.localScale;
        BuildTrailParticles();
    }

    private void Update()
    {
        transform.Rotate(0f, 0f, _spinSpeed * Time.deltaTime, Space.Self);
        float pulse = 1f + 0.08f * Mathf.Sin(Time.time * _pulseSpeed);
        transform.localScale = _baseScale * pulse;
    }

    private void BuildTrailParticles()
    {
        GameObject go = new GameObject("SmokeRingTrail_B15");
        go.transform.SetParent(transform, false);
        _trailPs = go.AddComponent<ParticleSystem>();

        var main = _trailPs.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.45f, 0.44f, 0.48f, 0.72f),
            new Color(0.75f, 0.72f, 0.70f, 0.55f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = true;

        var emission = _trailPs.emission;
        emission.rateOverTime = 24f;

        var shape = _trailPs.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.45f;

        var col = _trailPs.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer pr = _trailPs.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }
    }
}
