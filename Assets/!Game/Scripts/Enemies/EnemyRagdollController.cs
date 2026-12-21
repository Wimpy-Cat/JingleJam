using System;
using UnityEngine;

public class EnemyRagdollController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator _animator;
    [SerializeField] private Transform _hipsTransform;
    [SerializeField] private Rigidbody _hipsRigidbody;
    [SerializeField] private Rigidbody[] _boneBodies;
    [SerializeField] private Collider[] _boneColliders;

    [Header("Stability")]
    [SerializeField] private float _maxBoneLinearVelocity = 22f;
    [SerializeField] private float _maxBoneAngularVelocity = 12f;

    [Header("Death Wall Impact")]
    [SerializeField] private LayerMask _wallMask = ~((1 << 2) | (1 << 6) | (1 << 7) | (1 << 8));
    [SerializeField] private float _impactProbeRadius = 0.45f;
    [SerializeField] private float _wallMaxNormalY = 0.55f;

    private Vector3[] _defaultLocalPositions;
    private Quaternion[] _defaultLocalRotations;
    private Vector3 _previousHipsPosition;
    private Action<Vector3> _deathImpactCallback;
    private float _deathFlightTimer;
    private float _deathFlightMaxDuration;
    private bool _isActive;
    private bool _isDeathLaunching;
    private bool _poseCached;

    public bool IsActive => _isActive;
    public Vector3 HipsWorldPosition => _hipsTransform.position;

    private void Awake()
    {
        CacheDefaultPose();
        IgnoreSelfCollisions();
        SetRagdollEnabled(false);
    }

    private void FixedUpdate()
    {
        if (!_isDeathLaunching)
        {
            return;
        }

        _deathFlightTimer += Time.fixedDeltaTime;
        Vector3 currentHips = _hipsTransform.position;
        Vector3 delta = currentHips - _previousHipsPosition;
        float distance = delta.magnitude;

        if (distance > 0.02f)
        {
            if (Physics.SphereCast(
                _previousHipsPosition,
                _impactProbeRadius,
                delta / distance,
                out RaycastHit hit,
                distance,
                _wallMask,
                QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.normal.y) <= _wallMaxNormalY)
                {
                    CompleteDeathLaunch(hit.point);
                    return;
                }
            }
        }

        _previousHipsPosition = currentHips;

        if (_deathFlightTimer >= _deathFlightMaxDuration)
        {
            CompleteDeathLaunch(currentHips);
        }
    }

    public void Activate(Vector3 impulse)
    {
        if (_isActive)
        {
            return;
        }

        _isActive = true;
        _isDeathLaunching = false;
        _animator.enabled = false;
        SetRagdollEnabled(true);

        Vector3 clampedImpulse = Vector3.ClampMagnitude(impulse, _maxBoneLinearVelocity);
        for (int i = 0; i < _boneBodies.Length; i++)
        {
            Rigidbody body = _boneBodies[i];
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.AddForce(clampedImpulse, ForceMode.VelocityChange);
        }
    }

    public void ActivateDeathLaunch(Vector3 impulse, float maxDuration, Action<Vector3> onImpact)
    {
        _deathImpactCallback = onImpact;
        _deathFlightTimer = 0f;
        _deathFlightMaxDuration = Mathf.Max(0.15f, maxDuration);
        _previousHipsPosition = _hipsTransform.position;
        _isDeathLaunching = true;

        if (!_isActive)
        {
            _isActive = true;
            _animator.enabled = false;
            SetRagdollEnabled(true);
        }

        Vector3 clampedImpulse = Vector3.ClampMagnitude(impulse, _maxBoneLinearVelocity);
        for (int i = 0; i < _boneBodies.Length; i++)
        {
            Rigidbody body = _boneBodies[i];
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.AddForce(clampedImpulse, ForceMode.VelocityChange);
        }
    }

    public void Deactivate(out Vector3 recoverPosition)
    {
        recoverPosition = _hipsTransform.position;
        if (!_isActive)
        {
            return;
        }

        _isActive = false;
        _isDeathLaunching = false;
        _deathImpactCallback = null;
        SetRagdollEnabled(false);
        RestoreDefaultPose();
        _animator.enabled = true;
        _animator.Rebind();
        _animator.Update(0f);
    }

    public void ResetImmediate()
    {
        CacheDefaultPose();
        _isActive = false;
        _isDeathLaunching = false;
        _deathImpactCallback = null;
        SetRagdollEnabled(false);
        RestoreDefaultPose();
        _animator.enabled = true;
    }

    private void CompleteDeathLaunch(Vector3 impactPoint)
    {
        _isDeathLaunching = false;
        Action<Vector3> callback = _deathImpactCallback;
        _deathImpactCallback = null;
        callback?.Invoke(impactPoint);
    }

    private void CacheDefaultPose()
    {
        if (_poseCached)
        {
            return;
        }

        _defaultLocalPositions = new Vector3[_boneBodies.Length];
        _defaultLocalRotations = new Quaternion[_boneBodies.Length];

        for (int i = 0; i < _boneBodies.Length; i++)
        {
            Rigidbody body = _boneBodies[i];
            body.maxLinearVelocity = _maxBoneLinearVelocity;
            body.maxAngularVelocity = _maxBoneAngularVelocity;
            Transform boneTransform = body.transform;
            _defaultLocalPositions[i] = boneTransform.localPosition;
            _defaultLocalRotations[i] = boneTransform.localRotation;
        }

        _poseCached = true;
    }

    private void IgnoreSelfCollisions()
    {
        for (int i = 0; i < _boneColliders.Length; i++)
        {
            for (int j = i + 1; j < _boneColliders.Length; j++)
            {
                Physics.IgnoreCollision(_boneColliders[i], _boneColliders[j], true);
            }
        }
    }

    private void RestoreDefaultPose()
    {
        for (int i = 0; i < _boneBodies.Length; i++)
        {
            Rigidbody body = _boneBodies[i];
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.transform.localPosition = _defaultLocalPositions[i];
            body.transform.localRotation = _defaultLocalRotations[i];
        }
    }

    private void SetRagdollEnabled(bool enabledState)
    {
        for (int i = 0; i < _boneBodies.Length; i++)
        {
            Rigidbody body = _boneBodies[i];
            if (!enabledState)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.interpolation = enabledState ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            body.isKinematic = !enabledState;
        }

        for (int i = 0; i < _boneColliders.Length; i++)
        {
            _boneColliders[i].enabled = enabledState;
        }
    }
}
