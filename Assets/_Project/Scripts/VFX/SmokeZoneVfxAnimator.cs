using UnityEngine;

/// <summary>
/// B15 落地煙霧區特效控制器（掛在 SmokeZoneVisual.prefab 上）：
/// 地面暗紅灰警示光圈緩慢脈動，並持續往上翻湧濃密深灰二手菸霧粒子。
/// </summary>
public class SmokeZoneVfxAnimator : MonoBehaviour
{
    private Transform _ringVisual;
    private Vector3 _ringBaseScale = Vector3.one;

    private void Awake()
    {
        if (transform.childCount > 0)
        {
            _ringVisual = transform.GetChild(0);
            _ringBaseScale = _ringVisual.localScale;
        }
        BuildZoneSmokeParticles();
    }

    private void Update()
    {
        if (_ringVisual != null)
        {
            _ringVisual.Rotate(0f, 22f * Time.deltaTime, 0f, Space.Self);
            float pulse = 1f + 0.05f * Mathf.Sin(Time.time * 4.5f);
            _ringVisual.localScale = new Vector3(_ringBaseScale.x * pulse, _ringBaseScale.y, _ringBaseScale.z * pulse);
        }
    }

    private void BuildZoneSmokeParticles()
    {
        GameObject go = new GameObject("SmokeZoneCloud_B15");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.15f, 0f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.65f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.32f, 0.30f, 0.35f, 0.68f),
            new Color(0.58f, 0.56f, 0.60f, 0.52f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.14f;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = 26f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.6f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }
    }
}
