using UnityEngine;

/// <summary>
/// B15＋#17 落地煙霧區特效控制器（掛在 SmokeZoneVisual.prefab 上）：
/// 20 秒地面殘留濃毒霧：明顯的暗紫灰地面警示圈＋邊緣發光警戒環＋大量翻湧濃密二手菸霧，讓玩家一眼注意到並使用口嚼錠清除！
/// </summary>
public class SmokeZoneVfxAnimator : MonoBehaviour
{
    private Transform _ringVisual;
    private Transform _outerHazardRing;
    private Vector3 _ringBaseScale = Vector3.one;
    private float _zoneRadius = 3f;

    private void Awake()
    {
        BossSmokeZone parentZone = GetComponentInParent<BossSmokeZone>();
        if (parentZone != null && parentZone.Radius > 0.5f) _zoneRadius = parentZone.Radius;

        if (transform.childCount > 0)
        {
            _ringVisual = transform.GetChild(0);
            _ringBaseScale = _ringVisual.localScale;
        }
        BuildHazardGroundDisc();
        BuildZoneSmokeParticles();
    }

    private void Update()
    {
        float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 4.5f);
        if (_ringVisual != null)
        {
            _ringVisual.Rotate(0f, 22f * Time.deltaTime, 0f, Space.Self);
            _ringVisual.localScale = new Vector3(_ringBaseScale.x * pulse, _ringBaseScale.y, _ringBaseScale.z * pulse);
        }
        if (_outerHazardRing != null)
        {
            _outerHazardRing.Rotate(0f, -30f * Time.deltaTime, 0f, Space.Self);
            float r = _zoneRadius * 2.0f * (0.97f + 0.05f * Mathf.Sin(Time.time * 5.2f));
            _outerHazardRing.localScale = new Vector3(r, 0.06f, r);
        }
    }

    private void BuildHazardGroundDisc()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit == null) unlit = Shader.Find("Sprites/Default");

        // 明顯的地面深紫灰毒霧底盤（高於地面 5cm 絕不被草地蓋住）
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "SmokeZoneHazardDisc_B17";
        Destroy(disc.GetComponent<Collider>());
        disc.transform.SetParent(transform, false);
        disc.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        disc.transform.localScale = new Vector3(_zoneRadius * 2.0f, 0.05f, _zoneRadius * 2.0f);

        Material mat = new Material(unlit) { name = "SmokeZoneHazardMat" };
        Color hazardCol = new Color(0.28f, 0.16f, 0.34f, 0.78f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hazardCol);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", hazardCol);
        disc.GetComponent<Renderer>().sharedMaterial = mat;
        _outerHazardRing = disc.transform;
    }

    private void BuildZoneSmokeParticles()
    {
        GameObject go = new GameObject("SmokeZoneCloud_B15");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.25f, 0f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.35f, 2.45f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.22f, 0.18f, 0.28f, 0.86f),
            new Color(0.46f, 0.42f, 0.50f, 0.72f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.16f;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = 48f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(1.8f, _zoneRadius * 0.78f);
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.18f), new GradientAlphaKey(0f, 1f) });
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
