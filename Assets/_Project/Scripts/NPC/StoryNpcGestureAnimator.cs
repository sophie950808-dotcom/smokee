using UnityEngine;

/// <summary>
/// ANI06 故事 NPC 動作表現（掛在 NPC_Boy、NPC_Girl、NPC_Grandma 上）：
/// - 求救待機時：輕微焦急小跳與左右擺動招手感
/// - 對話進行中：溫和點頭律動
/// - 交付道具時：開心雙連小跳＋微微鞠躬致謝
/// 只對子物件（或本身縮放／微傾）做輕量偏移，不干擾 StoryEventDirector 的移動與傳送座標。
/// </summary>
public class StoryNpcGestureAnimator : MonoBehaviour
{
    private Vector3 _baseScale;
    private Vector3 _lastPos;
    private float _celebrateTimer;
    private float _seed;
    private NpcAnimationDriver _driver;

    private void Awake()
    {
        _baseScale = transform.localScale;
        _lastPos = transform.position;
        _seed = Random.Range(0f, 50f);
    }

    private void OnEnable()
    {
        ItemRewards.OnItemGranted += HandleItemGranted;
    }

    private void OnDisable()
    {
        ItemRewards.OnItemGranted -= HandleItemGranted;
        transform.localScale = _baseScale;
    }

    private void HandleItemGranted(ItemType item)
    {
        // 剛交付道具時開心小跳慶祝
        _celebrateTimer = 0.9f;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        Vector3 delta = transform.position - _lastPos;
        delta.y = 0f;
        bool isMoving = (delta.magnitude / dt) > 0.25f;
        _lastPos = transform.position;

        float t = Time.time + _seed;

        // 1. 交付道具慶祝動畫（開心彈跳）
        if (_celebrateTimer > 0f)
        {
            _celebrateTimer = Mathf.Max(0f, _celebrateTimer - dt);
            float bounce = Mathf.Abs(Mathf.Sin(_celebrateTimer * 14f)) * 0.14f;
            transform.localScale = new Vector3(_baseScale.x * (1f - bounce * 0.35f), _baseScale.y * (1f + bounce), _baseScale.z * (1f - bounce * 0.35f));
            return;
        }

        // 【A 修改 B 的檔案，2026-12-17】換成角色模型、有 NpcAnimationDriver（待機／走路／講話動畫）時，不再用縮放假裝動作
        if (_driver == null) _driver = GetComponent<NpcAnimationDriver>();
        if (_driver != null && _driver.IsReady)
        {
            transform.localScale = _baseScale;
            return;
        }

        // 2. 走路時恢復自然微彈
        if (isMoving)
        {
            float step = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.04f;
            transform.localScale = new Vector3(_baseScale.x, _baseScale.y * (1f + step), _baseScale.z);
            return;
        }

        // 3. 對話進行中：溫和說話點頭律動
        bool inDialogue = GameManager.Instance != null && GameManager.Instance.IsInterrupted;
        if (inDialogue)
        {
            float talk = Mathf.Sin(t * 7.5f) * 0.035f;
            transform.localScale = new Vector3(_baseScale.x * (1f - talk * 0.3f), _baseScale.y * (1f + talk), _baseScale.z * (1f - talk * 0.3f));
            return;
        }

        // 4. 求救待機時：微微焦急呼吸與招手彈性律動
        float wave = Mathf.Abs(Mathf.Sin(t * 3.8f)) * 0.055f;
        transform.localScale = new Vector3(_baseScale.x * (1f - wave * 0.25f), _baseScale.y * (1f + wave), _baseScale.z * (1f - wave * 0.25f));
    }
}
