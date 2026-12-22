using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 寶箱開完後閃亮縮小消失控制器：
/// - 監聽組員 A 的 TreasureChest.OnChestOpened（不修改 A 的 TreasureChest.cs）。
/// - 開箱後噴出金色閃亮微光，0.55 秒內平滑縮小並隱藏所有寶箱子物件（保持根物件啟用以維持 TreasureChest.Instance）。
/// </summary>
public class TreasureChestDisappearVfx : MonoBehaviour
{
    public static TreasureChestDisappearVfx Instance { get; private set; }

    private TreasureChest _boundChest;
    private bool _disappeared;
    private bool _animating;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("TreasureChestDisappearVfx_Auto");
        DontDestroyOnLoad(go);
        go.AddComponent<TreasureChestDisappearVfx>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindChest();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindChest();
        if (Instance == this) Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UnbindChest();
        _disappeared = false;
        _animating = false;
    }

    private void Update()
    {
        if (_boundChest == null && TreasureChest.Instance != null)
        {
            _boundChest = TreasureChest.Instance;
            _boundChest.OnChestOpened += HandleChestOpened;
        }

        if (_boundChest == null || _animating) return;

        bool isPhase3OrLater = PhaseManager.Instance != null
            && (PhaseManager.Instance.CurrentPhase == GamePhase.Phase3
                || PhaseManager.Instance.CurrentPhase == GamePhase.Ending);

        // 只要寶箱已開過，或直接從第三階段（再玩一次 BOSS）開始，就確保寶箱所有模型與碰撞持續隱藏
        if (_boundChest.IsOpened || isPhase3OrLater)
        {
            _disappeared = true;
            HideChestImmediateIfVisible(_boundChest.transform);
        }
    }

    private void UnbindChest()
    {
        if (_boundChest != null)
        {
            _boundChest.OnChestOpened -= HandleChestOpened;
            _boundChest = null;
        }
    }

    private void HandleChestOpened()
    {
        if (_disappeared || _boundChest == null) return;
        _disappeared = true;
        _animating = true;
        StartCoroutine(DisappearChestRoutine(_boundChest.transform));
    }

    private IEnumerator DisappearChestRoutine(Transform chestRoot)
    {
        if (chestRoot == null) yield break;

        // 噴出金色開箱閃光微粒
        SpawnChestSparkles(chestRoot.position + Vector3.up * 0.6f);

        // 等 0.35 秒讓玩家看到開箱瞬間，接著在 0.55 秒內平滑縮小消失
        yield return new WaitForSecondsRealtime(0.35f);

        Transform[] children = new Transform[chestRoot.childCount];
        Vector3[] origScales = new Vector3[chestRoot.childCount];
        for (int i = 0; i < chestRoot.childCount; i++)
        {
            children[i] = chestRoot.GetChild(i);
            origScales[i] = children[i].localScale;
        }

        float t = 0f;
        const float duration = 0.55f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / duration);
            float scale = 1f - u * u;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] != null) children[i].localScale = origScales[i] * scale;
            }
            yield return null;
        }

        HideChestImmediateIfVisible(chestRoot);
        _animating = false;
    }

    private static void HideChestImmediateIfVisible(Transform chestRoot)
    {
        if (chestRoot == null) return;
        for (int i = 0; i < chestRoot.childCount; i++)
        {
            Transform c = chestRoot.GetChild(i);
            if (c != null && c.gameObject.activeSelf)
            {
                c.gameObject.SetActive(false);
            }
        }
        Collider[] cols = chestRoot.GetComponents<Collider>();
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null && cols[i].enabled) cols[i].enabled = false;
        }
    }

    private static void SpawnChestSparkles(Vector3 pos)
    {
        GameObject go = new GameObject("ChestOpenSparkles");
        go.transform.position = pos;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 【A 修改，2026-12-17】新加的粒子會自動開始播放，先停下才能設定 duration（否則 Console 報錯）
        var main = ps.main;
        main.loop = false;
        main.duration = 1.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.92f, 0.42f, 1f),
            new Color(0.75f, 1f, 0.85f, 1f));
        main.gravityModifier = -0.15f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.55f;

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null) pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();

        ps.Play();
        Destroy(go, 2.5f);
    }
}
