using System.Collections;
using UnityEngine;

/// <summary>
/// 道具使用視覺特效（B）：
/// 1. 尼古丁戒菸噴霧：水藍色噴霧光束 + 霧氣擴散球 + 命中爆閃（第三階段自動顯示畫面中央準星方便瞄準）。
/// 2. 尼古丁口嚼錠：薄荷綠淨化擴散波環。
/// 3. 尼古丁貼片：翠綠回血光點上升。
/// </summary>
public class ItemVfxFeedback : MonoBehaviour
{
    private PlayerEffects _effects;
    private Material _unlitMat;
    private Texture2D _crosshairTex;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        _effects = GetComponent<PlayerEffects>();
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");
        _unlitMat = new Material(shader);
    }

    private void OnEnable()
    {
        if (_effects != null)
        {
            _effects.OnSprayFired += HandleSprayFired;
            _effects.OnGumUsed += HandleGumUsed;
            _effects.OnItemUsed += HandleItemUsed;
        }
    }

    private void OnDisable()
    {
        if (_effects != null)
        {
            _effects.OnSprayFired -= HandleSprayFired;
            _effects.OnGumUsed -= HandleGumUsed;
            _effects.OnItemUsed -= HandleItemUsed;
        }
    }

    private void OnDestroy()
    {
        if (_unlitMat != null) Destroy(_unlitMat);
        if (_crosshairTex != null) Destroy(_crosshairTex);
    }

    private void HandleSprayFired(Vector3 origin, Vector3 end, bool hitBoss)
    {
        StartCoroutine(SprayBeamRoutine(origin, end, hitBoss));
    }

    private void HandleGumUsed(Vector3 center, float radius, int clearedCount)
    {
        StartCoroutine(GumWaveRoutine(center, radius));
        string msg = clearedCount > 0
            ? $"使用尼古丁口嚼錠！清除了 {clearedCount} 個煙霧區"
            : "使用尼古丁口嚼錠！淨化了周圍空氣";
        TaskHint.ShowToast(msg, 2.5f);
    }

    private void HandleItemUsed(ItemType item)
    {
        if (item == ItemType.NicotinePatch)
        {
            StartCoroutine(PatchHealRoutine());
            TaskHint.ShowToast("使用尼古丁貼片！HP 回復 +30", 2.5f);
        }
    }

    private IEnumerator SprayBeamRoutine(Vector3 origin, Vector3 end, bool hitBoss)
    {
        // 1. 噴霧光束（LineRenderer）
        GameObject beamObj = new GameObject("SprayBeamVFX");
        LineRenderer lr = beamObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, origin);
        lr.SetPosition(1, end);
        lr.useWorldSpace = true;
        lr.startWidth = 0.14f;
        lr.endWidth = hitBoss ? 0.55f : 0.42f;
        Material beamMat = new Material(_unlitMat);
        Color startCol = hitBoss ? new Color(0.25f, 1f, 0.78f, 1f) : new Color(0.45f, 0.9f, 1f, 0.9f);
        SetMatColor(beamMat, startCol);
        lr.sharedMaterial = beamMat;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        // 2. 終點命中／擴散霧球
        GameObject impact = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        impact.name = "SprayImpactVFX";
        Collider col = impact.GetComponent<Collider>();
        if (col != null) Destroy(col);
        impact.transform.position = end;
        Material impactMat = new Material(_unlitMat);
        Color impactCol = hitBoss ? new Color(1f, 0.9f, 0.25f, 1f) : new Color(0.65f, 0.95f, 1f, 0.85f);
        SetMatColor(impactMat, impactCol);
        Renderer impactRend = impact.GetComponent<Renderer>();
        impactRend.sharedMaterial = impactMat;
        impactRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        float duration = 0.38f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float inv = 1f - t;

            lr.startWidth = Mathf.Lerp(0.14f, 0.02f, t);
            lr.endWidth = Mathf.Lerp(hitBoss ? 0.55f : 0.42f, 0.05f, t);
            SetMatColor(beamMat, new Color(startCol.r, startCol.g, startCol.b, inv));

            float sphereScale = Mathf.Lerp(hitBoss ? 0.6f : 0.35f, hitBoss ? 2.0f : 1.1f, t);
            impact.transform.localScale = Vector3.one * sphereScale;
            SetMatColor(impactMat, new Color(impactCol.r, impactCol.g, impactCol.b, inv));

            yield return null;
        }

        Destroy(beamObj);
        Destroy(impact);
        Destroy(beamMat);
        Destroy(impactMat);
    }

    private IEnumerator GumWaveRoutine(Vector3 center, float radius)
    {
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "GumClearWaveVFX";
        Collider col = ring.GetComponent<Collider>();
        if (col != null) Destroy(col);

        ring.transform.position = new Vector3(center.x, center.y + 0.12f, center.z);
        Material mat = new Material(_unlitMat);
        Color baseCol = new Color(0.3f, 1f, 0.7f, 0.7f);
        SetMatColor(mat, baseCol);
        Renderer rend = ring.GetComponent<Renderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        float duration = 0.55f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float diameter = Mathf.Lerp(1.5f, radius * 2f, t);
            ring.transform.localScale = new Vector3(diameter, 0.06f, diameter);
            SetMatColor(mat, new Color(baseCol.r, baseCol.g, baseCol.b, (1f - t) * 0.7f));
            yield return null;
        }

        Destroy(ring);
        Destroy(mat);
    }

    private IEnumerator PatchHealRoutine()
    {
        const int count = 6;
        GameObject[] orbs = new GameObject[count];
        Material mat = new Material(_unlitMat);
        Color baseCol = new Color(0.25f, 1f, 0.45f, 1f);
        SetMatColor(mat, baseCol);

        for (int i = 0; i < count; i++)
        {
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider col = orb.GetComponent<Collider>();
            if (col != null) Destroy(col);
            orb.transform.localScale = Vector3.one * 0.18f;
            Renderer r = orb.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            orbs[i] = orb;
        }

        float duration = 0.75f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 p = transform.position;
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + t * 4f;
                float r = 0.9f;
                orbs[i].transform.position = p + new Vector3(Mathf.Cos(angle) * r, 0.3f + t * 1.8f, Mathf.Sin(angle) * r);
                orbs[i].transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 0.04f, t);
            }
            yield return null;
        }

        for (int i = 0; i < count; i++) Destroy(orbs[i]);
        Destroy(mat);
    }

    private void OnGUI()
    {
        // 第三階段戰鬥時在畫面正中央顯示簡易準星，讓玩家知道噴霧會射向哪裡
        BossController boss = BossController.Instance;
        if (boss == null) return;
        BossState s = boss.State;
        if (s != BossState.Ground && s != BossState.Sky && s != BossState.Final) return;
        if (GameManager.Instance != null && (GameManager.Instance.State != GameState.Playing || GameManager.Instance.IsTimerPaused)) return;

        if (_crosshairTex == null)
        {
            _crosshairTex = new Texture2D(1, 1);
            _crosshairTex.SetPixel(0, 0, Color.white);
            _crosshairTex.Apply();
        }

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        GUI.color = new Color(0.4f, 0.95f, 1f, 0.9f);
        GUI.DrawTexture(new Rect(cx - 2f, cy - 10f, 4f, 7f), _crosshairTex);
        GUI.DrawTexture(new Rect(cx - 2f, cy + 3f, 4f, 7f), _crosshairTex);
        GUI.DrawTexture(new Rect(cx - 10f, cy - 2f, 7f, 4f), _crosshairTex);
        GUI.DrawTexture(new Rect(cx + 3f, cy - 2f, 7f, 4f), _crosshairTex);
        GUI.color = Color.white;
    }

    private static void SetMatColor(Material mat, Color c)
    {
        if (mat == null) return;
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
        if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
    }
}
