using System;
using UnityEngine;

/// <summary>
/// （ANI08）被丟出去的道具（小朋友的棒棒糖）：沿拋物線飛向對象、邊飛邊轉；打到後往回彈、掉到地上平躺，停留幾秒後自己消失。
/// 由 NpcAnimationDriver.ThrowLollipop 在放手時加到複製出來的棒棒糖上，不需要手動掛。
/// 不用剛體與碰撞體：路線由程式計算，一定會打到對象，也不會被場景裡的東西擋住。
/// 用 Time.deltaTime：Esc 暫停時跟著停住。
/// </summary>
public class ThrownProp : MonoBehaviour
{
    private const float Gravity = 9.81f;

    private enum Phase { Flying, Bouncing, Resting }

    private Phase _phase = Phase.Flying;
    private Transform _target;
    private Vector3 _start;
    private Vector3 _fallbackEnd;
    private float _aimHeight;
    private float _duration;
    private float _elapsed;
    private float _arcHeight;
    private float _spinDegrees;
    private float _bounceBack;
    private float _bounceUp;
    private float _linger;
    private Action _onHit;
    private Vector3 _spinAxis;
    private Vector3 _velocity;
    private float _groundY;

    /// <summary>
    /// 丟出去。target：對象（null = 飛到 fallbackEnd）；aimHeight：瞄準對象腳底往上多高；speed：公尺／秒；
    /// arcHeight：拋物線最高點比直線高多少；spinDegrees：每秒轉幾度；bounceBack、bounceUp：打到後往回、往上彈的速度；
    /// lingerSeconds：落地後停留幾秒再消失；onHit：打到對象的那一刻。
    /// </summary>
    public void Launch(Transform target, Vector3 fallbackEnd, float aimHeight, float speed, float arcHeight, float spinDegrees,
        float bounceBack, float bounceUp, float lingerSeconds, Action onHit)
    {
        _target = target;
        _start = transform.position;
        _fallbackEnd = fallbackEnd;
        _aimHeight = aimHeight;
        _arcHeight = Mathf.Max(0f, arcHeight);
        _spinDegrees = spinDegrees;
        _bounceBack = bounceBack;
        _bounceUp = bounceUp;
        _linger = Mathf.Max(0f, lingerSeconds);
        _onHit = onHit;
        _duration = Mathf.Max(0.15f, Vector3.Distance(_start, EndPoint()) / Mathf.Max(0.1f, speed));
        _elapsed = 0f;
        _phase = Phase.Flying;

        Vector3 direction = EndPoint() - _start;
        direction.y = 0f;
        _spinAxis = direction.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, direction.normalized) : Vector3.right;
    }

    private Vector3 EndPoint()
    {
        return _target != null ? _target.position + Vector3.up * _aimHeight : _fallbackEnd;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

        switch (_phase)
        {
            case Phase.Flying:
                UpdateFlying(dt);
                break;
            case Phase.Bouncing:
                UpdateBouncing(dt);
                break;
            case Phase.Resting:
                _linger -= dt;
                if (_linger <= 0f)
                {
                    Destroy(gameObject);
                }
                break;
        }
    }

    private void UpdateFlying(float dt)
    {
        _elapsed += dt;
        float t = Mathf.Clamp01(_elapsed / _duration);
        Vector3 end = EndPoint();
        transform.position = Vector3.Lerp(_start, end, t) + Vector3.up * (_arcHeight * 4f * t * (1f - t));
        transform.Rotate(_spinAxis, _spinDegrees * dt, Space.World);
        if (t < 1f)
        {
            return;
        }

        // 打到了 → 往回彈
        Action hit = _onHit;
        _onHit = null;
        hit?.Invoke();

        Vector3 back = _start - end;
        back.y = 0f;
        back = back.sqrMagnitude > 0.0001f ? back.normalized : -transform.forward;
        _velocity = back * _bounceBack + Vector3.up * _bounceUp;
        _groundY = FindGroundY(transform.position);
        _phase = Phase.Bouncing;
    }

    private void UpdateBouncing(float dt)
    {
        _velocity.y -= Gravity * dt;
        transform.position += _velocity * dt;
        transform.Rotate(_spinAxis, _spinDegrees * 0.5f * dt, Space.World);
        if (transform.position.y > _groundY + 0.03f || _velocity.y > 0f)
        {
            return;
        }

        // 落地：平躺在地上
        Vector3 position = transform.position;
        position.y = _groundY + 0.03f;
        transform.position = position;
        Vector3 flat = Vector3.ProjectOnPlane(transform.up, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f)
        {
            flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        }
        if (flat.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.FromToRotation(transform.up, flat.normalized) * transform.rotation;
        }
        _phase = Phase.Resting;
    }

    /// <summary>往下找地面（略過對象自己、觸發器）；找不到時用對象腳底的高度。</summary>
    private float FindGroundY(Vector3 from)
    {
        float fallback = _target != null ? _target.position.y : _start.y - 1f;
        RaycastHit[] hits = Physics.RaycastAll(from + Vector3.up * 0.1f, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        float groundY = fallback;
        foreach (RaycastHit hit in hits)
        {
            if (_target != null && hit.collider.transform.IsChildOf(_target))
            {
                continue;
            }
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }
            if (hit.distance < best)
            {
                best = hit.distance;
                groundY = hit.point.y;
            }
        }
        return groundY;
    }
}
