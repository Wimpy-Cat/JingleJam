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

    protected override void TickMovement(Vector3 toTarget, float deltaTime)
    {
        float bobOffset = Mathf.Sin(Time.time * _config.HoverBobFrequency + _hoverPhaseOffset) * _config.HoverBobAmplitude;
        Vector3 desiredPoint = Target.position + Vector3.up * (_config.HoverHeightOffset + bobOffset);
        Vector3 toDesiredPoint = desiredPoint - transform.position;

        float horizontalDist = new Vector2(toTarget.x, toTarget.z).magnitude;
        if (horizontalDist > _config.StoppingDistance)
        {
            _desiredVelocity = toDesiredPoint.normalized * (_config.MoveSpeed * EffectiveMoveSpeedMultiplier);
        }
        else
        {
            _desiredVelocity = new Vector3(0f, toDesiredPoint.y * 2f, 0f);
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
