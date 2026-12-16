using UnityEngine;

/// <summary>
/// B14 大煙怪 BOSS 完整動作與表情控制器（掛在 BossVisual.prefab 上）：
/// 1. 起飛（地面 → 升空）：身體拉長蓄力衝刺、雙臂張開、披風翻飛、底部噴出起飛煙霧。
/// 2. 天上飛行（Sky）：依實際水平飛行方向自動側傾（Banking）、前傾俯視、頭頂煙球加速飄升。
/// 3. 降落（高空 → 落地）：下降後仰減速；觸地瞬間播放重擊壓縮回彈＋地面衝擊煙塵環。
/// 4. 地面待機（Ground）：沉重呼吸浮動、肌肉雙臂威嚇擺動、底部漩渦尾慢速旋轉。
/// 5. 戰鬥與死亡連動：吐菸圈張嘴前衝、最終局面舉拳蓄力與重砸、受擊後仰、死亡旋轉爆開淨化消散。
/// </summary>
public class BossVisualAnimator : MonoBehaviour
{
    [Header("動作振幅")]
    [SerializeField] private float _groundBobHeight = 0.20f;
    [SerializeField] private float _groundBobSpeed = 2.0f;
    [SerializeField] private float _skyBobHeight = 0.42f;
    [SerializeField] private float _skyBobSpeed = 3.6f;
    [SerializeField] private float _skyForwardTilt = 14f;
    [SerializeField] private float _maxFlightBankAngle = 16f;

    [Header("隨血量變化")]
    [SerializeField] private bool _scaleWithHp = true;
    [Range(0.5f, 1f)]
    [SerializeField] private float _minHpScaleRatio = 0.78f;

    [Header("內建簡易雙眼（使用正式 LowPoly BOSS 模型時請保持取消勾選）")]
    [SerializeField] private bool _useBuiltInEyes = false;
    [SerializeField] private Vector3 _eyesLocalOffset = new Vector3(0f, 0.55f, 0.52f);
    [SerializeField] private float _eyeSpacing = 0.28f;

    private BossController _controller;
    private BossHealth _health;
    private BossAttack _attack;

    private Vector3 _baseLocalPos;
    private Vector3 _baseLocalScale;
    private Vector3 _lastParentWorldPos;
    private bool _wasGrounded = true;
    private float _smoothedBank;

    // 動作計時器
    private float _landSquashTimer;
    private float _spitTimer;
    private bool _meleeWindup;
    private float _meleeSwingTimer;
    private float _hitRecoilTimer;
    private bool _deathPlaying;
    private float _deathElapsed;

    // LowPoly BOSS 關節自動連結
    private Transform _armPivotL;
    private Transform _armPivotR;
    private Transform _capePivot;
    private Transform _vortexTailRoot;
    private Transform _smokePuffsRoot;
    private Transform _browL;
    private Transform _browR;
    private Transform _mouthRoot;
    private Quaternion _armLBaseRot;
    private Quaternion _armRBaseRot;
    private Quaternion _capeBaseRot;
    private Quaternion _browLBaseRot;
    private Quaternion _browRBaseRot;
    private Vector3 _mouthBaseScale = Vector3.one;
    private Transform[] _vortexRings;
    private Transform[] _crownPuffs;

    private Material _eyeMatInstance;
    private Material _emberMatInstance;
    private Transform _builtInLeftEye;
    private Transform _builtInRightEye;

    // V10：BOSS 回血吸煙粒子與登場濃煙狀態
    private ParticleSystem _healSmokePs;
    private BossState _lastV10State = BossState.Inactive;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        _baseLocalPos = transform.localPosition;
        _baseLocalScale = transform.localScale;
        _lastParentWorldPos = transform.parent != null ? transform.parent.position : transform.position;

        BindModelJoints();
        BindBossEvents();

        if (_useBuiltInEyes && _eyeMatInstance == null)
        {
            BuildBuiltInEyes();
        }
    }

    private void OnDestroy()
    {
        UnbindBossEvents();
        if (_eyeMatInstance != null) Destroy(_eyeMatInstance);
        if (_emberMatInstance != null) Destroy(_emberMatInstance);
    }

    private void Update()
    {
        BindBossEvents();

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        BossState state = _controller != null ? _controller.State : BossState.Ground;
        float curH = _controller != null ? _controller.CurrentHeight : 0f;
        float tgtH = _controller != null ? _controller.TargetHeight : 0f;
        bool ascending = _controller != null && (tgtH - curH) > 0.15f;
        bool descending = _controller != null && (curH - tgtH) > 0.15f;
        bool isGroundedNow = curH <= 0.12f;

        // 偵測「起飛瞬間」：剛離開地面往上升空 → 底部噴出起飛煙霧
        if (_wasGrounded && !isGroundedNow && ascending)
        {
            SpawnTakeoffOrLandingDust(transform.position, isLanding: false);
        }
        // 偵測「真正觸地瞬間」：從空中降落踩到地面 → 重擊壓縮回彈＋落地衝擊煙塵
        else if (!_wasGrounded && isGroundedNow)
        {
            _landSquashTimer = 0.42f;
            SpawnTakeoffOrLandingDust(transform.position, isLanding: true);
        }
        _wasGrounded = isGroundedNow;

        // 死亡動畫優先播放
        if (state == BossState.Defeated || _deathPlaying)
        {
            UpdateDeathAnimation(dt);
            return;
        }

        // 重試或新開局時若復活，確保恢復狀態
        if (_deathElapsed > 0f)
        {
            _deathElapsed = 0f;
            _deathPlaying = false;
        }

        float t = Time.time;
        float hpRatio = (_health != null && _health.MaxHp > 0f)
            ? Mathf.Clamp01(_health.CurrentHp / _health.MaxHp)
            : 1f;
        float hpScale = _scaleWithHp ? Mathf.Lerp(_minHpScaleRatio, 1f, hpRatio) : 1f;

        // 計算水平飛行速度（供空中側傾 Banking 使用）
        Transform refTf = transform.parent != null ? transform.parent : transform;
        Vector3 worldVel = (refTf.position - _lastParentWorldPos) / dt;
        _lastParentWorldPos = refTf.position;
        Vector3 localVel = refTf.InverseTransformDirection(worldVel);
        float targetBank = (state == BossState.Sky && !isGroundedNow)
            ? Mathf.Clamp(-localVel.x * 3.8f, -_maxFlightBankAngle, _maxFlightBankAngle)
            : 0f;
        _smoothedBank = Mathf.Lerp(_smoothedBank, targetBank, dt * 6f);

        // 1. 基礎浮動、姿態傾斜與呼吸縮放
        Vector3 posOffset = Vector3.zero;
        Vector3 eulerOffset = Vector3.zero;
        Vector3 animScale = Vector3.one;

        if (ascending)
        {
            // 起飛衝刺：身體微微拉長、略微仰頭衝上天空
            animScale = new Vector3(0.92f, 1.12f, 0.92f);
            eulerOffset.x = -10f;
        }
        else if (descending)
        {
            // 下降減速：微微後仰煞車
            animScale = new Vector3(1.04f, 0.96f, 1.04f);
            eulerOffset.x = -12f;
        }
        else
        {
            switch (state)
            {
                case BossState.Sky:
                    posOffset.y = Mathf.Sin(t * _skyBobSpeed) * _skyBobHeight;
                    posOffset.x = Mathf.Cos(t * (_skyBobSpeed * 0.5f)) * 0.22f;
                    eulerOffset.x = _skyForwardTilt + Mathf.Sin(t * 2.5f) * 3f;
                    eulerOffset.z = _smoothedBank + Mathf.Sin(t * 2.2f) * 3.5f;
                    break;

                case BossState.Final:
                    posOffset.y = Mathf.Sin(t * 6.5f) * 0.14f;
                    posOffset.x = Mathf.Sin(t * 26f) * 0.045f;
                    float pant = 1f + Mathf.Sin(t * 6.5f) * 0.055f;
                    animScale = new Vector3(pant, 2f - pant, pant);
                    break;

                default: // Ground / Intro / Inactive
                    posOffset.y = Mathf.Sin(t * _groundBobSpeed) * _groundBobHeight;
                    float breath = 1f + Mathf.Sin(t * _groundBobSpeed) * 0.038f;
                    animScale = new Vector3(breath, 2f - breath, breath);
                    eulerOffset.z = Mathf.Sin(t * 1.4f) * 2.5f;
                    break;
            }
        }

        // 2. 落地重擊壓縮回彈（Squash & Stretch）
        if (_landSquashTimer > 0f)
        {
            _landSquashTimer = Mathf.Max(0f, _landSquashTimer - dt);
            float k = _landSquashTimer / 0.42f;
            float squash = Mathf.Sin(k * Mathf.PI) * 0.28f;
            animScale.x *= 1f + squash;
            animScale.z *= 1f + squash;
            animScale.y *= 1f - squash * 0.85f;
            posOffset.y -= squash * 0.35f;
        }

        // 3. 吐菸圈前衝＋張嘴動作
        float mouthScaleExtra = 1f;
        if (_spitTimer > 0f)
        {
            _spitTimer = Mathf.Max(0f, _spitTimer - dt);
            float s = Mathf.Sin((_spitTimer / 0.30f) * Mathf.PI);
            eulerOffset.x += s * 16f;
            posOffset.z += s * 0.25f;
            mouthScaleExtra = 1f + s * 0.45f;
        }

        // 4. 最終局面近戰蓄力／重砸動作
        if (_meleeWindup)
        {
            eulerOffset.x -= 18f;
            animScale.y *= 1.06f;
        }
        else if (_meleeSwingTimer > 0f)
        {
            _meleeSwingTimer = Mathf.Max(0f, _meleeSwingTimer - dt);
            float sw = Mathf.Sin((_meleeSwingTimer / 0.32f) * Mathf.PI);
            eulerOffset.x += sw * 28f;
            posOffset.z += sw * 0.38f;
        }

        // 5. 受擊後仰
        if (_hitRecoilTimer > 0f)
        {
            _hitRecoilTimer = Mathf.Max(0f, _hitRecoilTimer - dt);
            float hr = Mathf.Sin((_hitRecoilTimer / 0.20f) * Mathf.PI);
            eulerOffset.x -= hr * 15f;
            posOffset.z -= hr * 0.14f;
        }

        transform.localPosition = _baseLocalPos + posOffset;
        transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(eulerOffset), dt * 10f);
        transform.localScale = Vector3.Scale(_baseLocalScale * hpScale, animScale);

        if (_mouthRoot != null)
        {
            _mouthRoot.localScale = new Vector3(_mouthBaseScale.x, _mouthBaseScale.y * mouthScaleExtra, _mouthBaseScale.z);
        }

        // 6. 四肢、披風、漩渦尾、頭頂煙球與表情
        AnimateLimbsAndCape(state, ascending, descending, t, dt);
        AnimateVortexTail(state, ascending, descending, dt);
        AnimateCrownSmokePuffs(state, ascending, t);
        UpdateExpressionAndGlow(state, t);
        UpdateV10HealAndIntroSmoke(state);
    }

    /// <summary>V10：BOSS 登場濃煙爆發＋場上有吸菸者時持續顯示暗紅灰回血吸煙粒子。</summary>
    private void UpdateV10HealAndIntroSmoke(BossState state)
    {
        if (_lastV10State != state)
        {
            if (state == BossState.Intro || (_lastV10State == BossState.Inactive && state == BossState.Ground))
            {
                SpawnTakeoffOrLandingDust(transform.position, isLanding: true);
                SpawnTakeoffOrLandingDust(transform.position + Vector3.up * 1.4f, isLanding: false);
            }
            _lastV10State = state;
        }

        bool isHealing = (state == BossState.Ground || state == BossState.Sky) && SmokerNPC.SmokingCount > 0;
        if (isHealing && _healSmokePs == null)
        {
            BuildHealSmokeParticles();
        }

        if (_healSmokePs != null)
        {
            if (isHealing && !_healSmokePs.isPlaying) _healSmokePs.Play();
            else if (!isHealing && _healSmokePs.isPlaying) _healSmokePs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void BuildHealSmokeParticles()
    {
        GameObject go = new GameObject("BossHealSmoke_V10");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 1.8f, 0f);

        _healSmokePs = go.AddComponent<ParticleSystem>();
        var main = _healSmokePs.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(-1.4f, -0.7f); // 往中心吸聚感
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.85f, 0.25f, 0.28f, 0.65f),
            new Color(0.42f, 0.38f, 0.48f, 0.62f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.gravityModifier = -0.18f;
        main.playOnAwake = false;

        var emission = _healSmokePs.emission;
        emission.rateOverTime = 18f;

        var shape = _healSmokePs.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 2.6f;

        var col = _healSmokePs.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.35f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer pr = _healSmokePs.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }
    }

    private void UpdateDeathAnimation(float dt)
    {
        _deathElapsed += dt;
        float progress = Mathf.Clamp01(_deathElapsed / 1.4f);

        // 劇烈旋轉抖動＋往內縮小消散
        transform.Rotate(0f, (260f + progress * 480f) * dt, 0f, Space.Self);
        float shake = (1f - progress) * 0.16f;
        transform.localPosition = _baseLocalPos + new Vector3(
            Mathf.Sin(_deathElapsed * 42f) * shake,
            progress * 0.6f,
            Mathf.Cos(_deathElapsed * 38f) * shake);

        float shrink = Mathf.Max(0.01f, 1f - progress * progress);
        transform.localScale = _baseLocalScale * shrink;

        AnimateVortexTail(BossState.Sky, true, false, dt);
    }

    private void AnimateLimbsAndCape(BossState state, bool ascending, bool descending, float t, float dt)
    {
        float armSpeed = (state == BossState.Sky || ascending) ? 4.8f : (state == BossState.Final ? 6.2f : 2.5f);
        float armAmp = (state == BossState.Sky || ascending) ? 13f : 8f;
        float wave = Mathf.Sin(t * armSpeed) * armAmp;

        float targetPitch = 0f;
        float targetSpread = 0f;
        // 【A 修改 B 的檔案，2026-12-17】近戰改成「右手揮拳」：右手蓄力、揮出，左手收在身前護著
        bool punching = _meleeWindup || _meleeSwingTimer > 0f;
        float leftPitch = 0f, leftSpread = 0f;
        if (_meleeWindup)
        {
            // 蓄力：右手往後上拉
            targetPitch = -70f;
            targetSpread = 30f;
            leftPitch = 20f;
            leftSpread = -12f;
        }
        else if (_meleeSwingTimer > 0f)
        {
            // 揮拳：右手猛力往前打出
            float sw = Mathf.Sin((_meleeSwingTimer / 0.32f) * Mathf.PI);
            targetPitch = sw * 80f;
            targetSpread = -18f * sw;
            leftPitch = 20f;
            leftSpread = -12f;
        }
        else if (ascending)
        {
            targetSpread = 26f;
            targetPitch = -15f;
        }
        else if (descending)
        {
            targetSpread = -8f;
            targetPitch = 14f;
        }
        else if (state == BossState.Sky)
        {
            targetSpread = 18f;
        }

        if (_armPivotL != null)
        {
            Quaternion targetL = punching
                ? _armLBaseRot * Quaternion.Euler(leftPitch, 0f, -leftSpread)
                : _armLBaseRot * Quaternion.Euler(targetPitch + wave * 0.5f, 0f, -targetSpread - wave);
            _armPivotL.localRotation = Quaternion.Slerp(_armPivotL.localRotation, targetL, dt * 10f);
        }
        if (_armPivotR != null)
        {
            Quaternion targetR = punching
                ? _armRBaseRot * Quaternion.Euler(targetPitch, 0f, targetSpread)
                : _armRBaseRot * Quaternion.Euler(targetPitch - wave * 0.5f, 0f, targetSpread + wave);
            _armPivotR.localRotation = Quaternion.Slerp(_armPivotR.localRotation, targetR, dt * (punching ? 18f : 10f));
        }

        if (_capePivot != null)
        {
            float baseBillow = ascending ? 28f : (state == BossState.Sky ? 18f : (descending ? 24f : 7f));
            float billow = baseBillow + Mathf.Sin(t * (ascending ? 8f : 4.2f)) * 7f;
            Quaternion targetCape = _capeBaseRot * Quaternion.Euler(billow, 0f, Mathf.Sin(t * 2.4f) * 4f + _smoothedBank * 0.4f);
            _capePivot.localRotation = Quaternion.Slerp(_capePivot.localRotation, targetCape, dt * 8f);
        }
    }

    private void AnimateVortexTail(BossState state, bool ascending, bool descending, float dt)
    {
        if (_vortexRings == null || _vortexRings.Length == 0) return;
        float spinMul = ascending ? 3.2f : (state == BossState.Sky ? 2.1f : (descending ? 1.8f : 1.0f));
        for (int i = 0; i < _vortexRings.Length; i++)
        {
            Transform ring = _vortexRings[i];
            if (ring == null) continue;
            float speed = (95f + i * 48f) * spinMul;
            ring.Rotate(0f, speed * dt, 0f, Space.Self);
        }
    }

    private void AnimateCrownSmokePuffs(BossState state, bool ascending, float t)
    {
        if (_crownPuffs == null || _crownPuffs.Length == 0) return;
        float riseSpeed = (state == BossState.Sky || ascending) ? 0.48f : 0.28f;
        const float maxHeight = 1.50f;

        for (int i = 0; i < _crownPuffs.Length; i++)
        {
            Transform p = _crownPuffs[i];
            if (p == null) continue;

            float frac = Mathf.Repeat(t * riseSpeed + (float)i / _crownPuffs.Length, 1f);
            float angle = frac * Mathf.PI * 2.2f + i * 1.1f;
            float radius = Mathf.Lerp(0.18f, 0.60f, frac);
            float y = frac * maxHeight;

            float scale = frac < 0.72f
                ? Mathf.Lerp(0.16f, 0.44f, frac / 0.72f)
                : Mathf.Lerp(0.44f, 0.02f, (frac - 0.72f) / 0.28f);

            p.localPosition = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
            p.localScale = Vector3.one * scale;
            p.localRotation = Quaternion.Euler(t * 30f + i * 35f, t * 48f, i * 22f);
        }
    }

    private void UpdateExpressionAndGlow(BossState state, float t)
    {
        Color eyeColor;
        float browDelta = 0f;
        switch (state)
        {
            case BossState.Sky:
                eyeColor = new Color(1f, 0.55f, 0.08f, 1f) * 1.7f;
                browDelta = 8f;
                break;
            case BossState.Final:
                float flicker = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 14f));
                eyeColor = new Color(1f, 0.14f, 0.10f, 1f) * (1.25f * flicker);
                browDelta = -22f;
                break;
            default:
                eyeColor = new Color(1f, 0.38f, 0.08f, 1f) * 1.35f;
                browDelta = Mathf.Sin(t * 2.3f) * 4f;
                break;
        }

        if (_hitRecoilTimer > 0f || _meleeWindup) browDelta += 10f;

        if (_eyeMatInstance != null)
        {
            if (_eyeMatInstance.HasProperty(BaseColorId)) _eyeMatInstance.SetColor(BaseColorId, eyeColor);
            if (_eyeMatInstance.HasProperty(ColorId)) _eyeMatInstance.SetColor(ColorId, eyeColor);
            if (_eyeMatInstance.HasProperty(EmissionColorId)) _eyeMatInstance.SetColor(EmissionColorId, eyeColor);
        }

        if (_emberMatInstance != null && _emberMatInstance.HasProperty(EmissionColorId))
        {
            float glow = 1.25f + 0.45f * Mathf.Sin(t * 5.2f);
            _emberMatInstance.SetColor(EmissionColorId, new Color(1f, 0.42f, 0.06f) * glow);
        }

        if (_browL != null) _browL.localRotation = _browLBaseRot * Quaternion.Euler(0f, 0f, -browDelta);
        if (_browR != null) _browR.localRotation = _browRBaseRot * Quaternion.Euler(0f, 0f, browDelta);

        if (_builtInLeftEye != null && _builtInRightEye != null)
        {
            float tilt = state == BossState.Final ? -12f : 18f;
            _builtInLeftEye.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            _builtInRightEye.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }
    }

    /// <summary>起飛或觸地瞬間在腳底爆開一圈水平擴散的煙霧粒子環。</summary>
    private static void SpawnTakeoffOrLandingDust(Vector3 worldPos, bool isLanding)
    {
        GameObject go = new GameObject(isLanding ? "BossLandingDustRing" : "BossTakeoffSmokeBurst");
        go.transform.position = worldPos + Vector3.up * 0.2f;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 【A 修改，2026-12-17】新加的粒子會自動開始播放，先停下才能設定 duration（否則 Console 報錯）
        var main = ps.main;
        main.loop = false;
        main.duration = 0.7f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = isLanding
            ? new ParticleSystem.MinMaxCurve(3.5f, 7.0f)
            : new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
        main.startSize = isLanding
            ? new ParticleSystem.MinMaxCurve(0.75f, 1.45f)
            : new ParticleSystem.MinMaxCurve(0.60f, 1.15f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.45f, 0.47f, 0.50f, 0.78f),
            new Color(0.80f, 0.82f, 0.85f, 0.65f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = isLanding ? -0.05f : -0.22f;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, isLanding ? (short)26 : (short)18) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = isLanding ? 1.1f : 0.7f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        ps.Play();
        Destroy(go, 1.4f);
    }

    // ==================== 事件綁定 ====================

    private void BindBossEvents()
    {
        if (_controller == null) _controller = GetComponentInParent<BossController>();

        if (_health == null)
        {
            _health = GetComponentInParent<BossHealth>();
            if (_health != null)
            {
                _health.OnBossDamaged += HandleBossDamaged;
                _health.OnBossDefeated += HandleBossDefeated;
            }
        }

        if (_attack == null)
        {
            _attack = GetComponentInParent<BossAttack>();
            if (_attack != null)
            {
                _attack.OnSmokeRingFired += HandleSmokeRingFired;
                _attack.OnMeleeWindup += HandleMeleeWindup;
                _attack.OnMeleeSwing += HandleMeleeSwing;
            }
        }
    }

    private void UnbindBossEvents()
    {
        if (_health != null)
        {
            _health.OnBossDamaged -= HandleBossDamaged;
            _health.OnBossDefeated -= HandleBossDefeated;
            _health = null;
        }
        if (_attack != null)
        {
            _attack.OnSmokeRingFired -= HandleSmokeRingFired;
            _attack.OnMeleeWindup -= HandleMeleeWindup;
            _attack.OnMeleeSwing -= HandleMeleeSwing;
            _attack = null;
        }
    }

    private void HandleSmokeRingFired(Vector3 origin, Vector3 direction)
    {
        _spitTimer = 0.30f;
    }

    private void HandleMeleeWindup()
    {
        _meleeWindup = true;
    }

    private void HandleMeleeSwing(bool hit)
    {
        _meleeWindup = false;
        _meleeSwingTimer = 0.32f;
    }

    private void HandleBossDamaged(float amount, DamageSource source)
    {
        if (amount > 0f) _hitRecoilTimer = 0.20f;
    }

    private void HandleBossDefeated()
    {
        _deathPlaying = true;
        _deathElapsed = 0f;
        _meleeWindup = false;
        HitVfxSpawner.SpawnDefeatBurst(transform.position + Vector3.up * 1.5f);
        HitVfxSpawner.SpawnDefeatBurst(transform.position + Vector3.up * 2.8f);
    }

    private void BindModelJoints()
    {
        _armPivotL = FindChild("ArmPivot_L");
        _armPivotR = FindChild("ArmPivot_R");
        _capePivot = FindChild("CapePivot");
        _vortexTailRoot = FindChild("VortexTailRoot");
        _smokePuffsRoot = FindChild("SmokePuffsRoot");
        _browL = FindChild("Brow_L");
        _browR = FindChild("Brow_R");
        _mouthRoot = FindChild("BossMouth");

        if (_armPivotL != null) _armLBaseRot = _armPivotL.localRotation;
        if (_armPivotR != null) _armRBaseRot = _armPivotR.localRotation;
        if (_capePivot != null) _capeBaseRot = _capePivot.localRotation;
        if (_browL != null) _browLBaseRot = _browL.localRotation;
        if (_browR != null) _browRBaseRot = _browR.localRotation;
        if (_mouthRoot != null) _mouthBaseScale = _mouthRoot.localScale;

        if (_vortexTailRoot != null)
        {
            int c = _vortexTailRoot.childCount;
            _vortexRings = new Transform[c];
            for (int i = 0; i < c; i++) _vortexRings[i] = _vortexTailRoot.GetChild(i);
        }

        if (_smokePuffsRoot != null)
        {
            int c = _smokePuffsRoot.childCount;
            _crownPuffs = new Transform[c];
            for (int i = 0; i < c; i++) _crownPuffs[i] = _smokePuffsRoot.GetChild(i);
        }

        Transform eyeL = FindChild("BossEyeGlow_L");
        Transform eyeR = FindChild("BossEyeGlow_R");
        if (eyeL != null && eyeL.TryGetComponent<Renderer>(out Renderer rL))
        {
            _eyeMatInstance = rL.material;
            if (eyeR != null && eyeR.TryGetComponent<Renderer>(out Renderer rR))
            {
                rR.sharedMaterial = _eyeMatInstance;
            }
        }

        Transform ember = FindChild("BossEmberRing");
        if (ember != null && ember.TryGetComponent<Renderer>(out Renderer rEmber))
        {
            _emberMatInstance = rEmber.material;
        }
    }

    private void BuildBuiltInEyes()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        _eyeMatInstance = new Material(unlit) { name = "BossEyeGlowMat" };
        _builtInLeftEye = CreateFallbackEye("BossEye_L", new Vector3(-_eyeSpacing * 0.5f, 0f, 0f));
        _builtInRightEye = CreateFallbackEye("BossEye_R", new Vector3(_eyeSpacing * 0.5f, 0f, 0f));
    }

    private Transform CreateFallbackEye(string eyeName, Vector3 sideOffset)
    {
        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eye.name = eyeName;
        Destroy(eye.GetComponent<Collider>());
        eye.transform.SetParent(transform, false);
        eye.transform.localPosition = _eyesLocalOffset + sideOffset;
        eye.transform.localScale = new Vector3(0.18f, 0.10f, 0.10f);
        eye.GetComponent<Renderer>().sharedMaterial = _eyeMatInstance;
        return eye.transform;
    }

    private Transform FindChild(string targetName)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName) return t;
        }
        return null;
    }
}
