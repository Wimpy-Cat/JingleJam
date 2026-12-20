using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class FlyingEnemy : EnemyBase
{
    [Header("Flying Physics")]
    [SerializeField] private Rigidbody _rigidbody;

    private float _hoverPhaseOffset;
    private Vector3 _desiredVelocity;

    protected override void OnEnable()
    {
        base.OnEnable();

        _rigidbody.useGravity = false;
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _hoverPhaseOffset = Random.Range(0f, Mathf.PI * 2f);
    }

    private void FixedUpdate()
    {
        if (_health.IsDead || Target == null)
        {
            _rigidbody.linearVelocity = Vector3.zero;
            return;
        }

        _rigidbody.linearVelocity = _desiredVelocity + KnockbackVelocity;
    }

    public override void Relocate(Vector3 position)
    {
        transform.position = position;
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
    }

    protected override void TickMovement(Vector3 toTarget, float deltaTime)
    {
        float bobOffset = Mathf.Sin(Time.time * _config.HoverBobFrequency + _hoverPhaseOffset) * _config.HoverBobAmplitude;
        float speed = _config.MoveSpeed * EffectiveMoveSpeedMultiplier;

        // Hover at chest/head height so 3D distance stays inside AttackRange even on elevated platforms
        Vector3 desiredPoint = Target.position + Vector3.up * (_config.HoverHeightOffset + bobOffset);
        Vector3 toDesiredPoint = desiredPoint - transform.position;
        float horizontalDist = new Vector2(toTarget.x, toTarget.z).magnitude;

        if (horizontalDist > _config.StoppingDistance)
        {
            Vector3 direction = toDesiredPoint.sqrMagnitude > 0.0001f ? toDesiredPoint.normalized : Vector3.up;
            _desiredVelocity = direction * speed;

            // Boost vertical climb when player is on higher ground so enemy clears ledges instead of hitting their side
            if (toDesiredPoint.y > 0.25f)
            {
                float climbSpeed = speed * _config.ClimbSpeedMultiplier;
                _desiredVelocity.y = Mathf.Max(_desiredVelocity.y, Mathf.Min(climbSpeed, toDesiredPoint.y * 4f));
            }
        }
        else
        {
            Vector3 horizontalPull = new Vector3(toTarget.x, 0f, toTarget.z);
            float pullFactor = horizontalDist > _config.StoppingDistance * 0.5f ? 1.5f : 0f;
            _desiredVelocity = new Vector3(
                horizontalPull.x * pullFactor,
                Mathf.Clamp(toDesiredPoint.y * 4f, -speed, speed * _config.ClimbSpeedMultiplier),
                horizontalPull.z * pullFactor);
        }

        Vector3 lookDir = new Vector3(toTarget.x, 0f, toTarget.z);
        if (lookDir.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, _config.RotationSpeed * deltaTime);
        }
    }

    protected override void TickStaggered(float deltaTime)
    {
        _desiredVelocity = Vector3.zero;
    }

    protected override void OnEnemyDied()
    {
        _desiredVelocity = Vector3.zero;
        _rigidbody.linearVelocity = Vector3.zero;
        base.OnEnemyDied();
    }
}
