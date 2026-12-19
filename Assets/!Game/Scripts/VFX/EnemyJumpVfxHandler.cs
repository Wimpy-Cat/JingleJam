using UnityEngine;

public class EnemyJumpVfxHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private GroundSurfaceDetector _surfaceDetector;

    [Header("Pooled VFX Prefabs")]
    [SerializeField] private PooledShurikenVfx _jumpGroundPrefab;
    [SerializeField] private PooledShurikenVfx _jumpSnowPrefab;
    [SerializeField] private PooledShurikenVfx _landGroundPrefab;
    [SerializeField] private PooledShurikenVfx _landSnowPrefab;

    [Header("Surface Probe")]
    [SerializeField] private LayerMask _groundMask = 1;
    [SerializeField] private float _probeUpOffset = 0.5f;
    [SerializeField] private float _probeDistance = 1.5f;
    [SerializeField] private float _surfaceYOffset = 0.05f;

    private readonly RaycastHit[] _hitBuffer = new RaycastHit[4];

    private void OnEnable()
    {
        EnemyJumpController.AnyJumped += HandleEnemyJumped;
        EnemyJumpController.AnyLanded += HandleEnemyLanded;
    }

    private void OnDisable()
    {
        EnemyJumpController.AnyJumped -= HandleEnemyJumped;
        EnemyJumpController.AnyLanded -= HandleEnemyLanded;
    }

    private void HandleEnemyJumped(Vector3 position, Vector3 forward)
    {
        bool isSnow = ProbeSnowSurface(position, out Vector3 surfacePoint);
        PooledShurikenVfx prefab = isSnow ? _jumpSnowPrefab : _jumpGroundPrefab;
        SpawnVfx(prefab, surfacePoint, forward);
    }

    private void HandleEnemyLanded(Vector3 position, Vector3 forward)
    {
        bool isSnow = ProbeSnowSurface(position, out Vector3 surfacePoint);
        PooledShurikenVfx prefab = isSnow ? _landSnowPrefab : _landGroundPrefab;
        SpawnVfx(prefab, surfacePoint, forward);
    }

    private bool ProbeSnowSurface(Vector3 position, out Vector3 surfacePoint)
    {
        Vector3 origin = position + Vector3.up * _probeUpOffset;
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            Vector3.down,
            _hitBuffer,
            _probeDistance,
            _groundMask,
            QueryTriggerInteraction.Ignore);

        if (hitCount > 0)
        {
            RaycastHit closest = _hitBuffer[0];
            for (int i = 1; i < hitCount; i++)
            {
                if (_hitBuffer[i].distance < closest.distance)
                {
                    closest = _hitBuffer[i];
                }
            }

            surfacePoint = closest.point + Vector3.up * _surfaceYOffset;
            return _surfaceDetector.IsSnowCollider(closest.collider);
        }

        surfacePoint = position + Vector3.up * _surfaceYOffset;
        return false;
    }

    private void SpawnVfx(PooledShurikenVfx prefab, Vector3 position, Vector3 forward)
    {
        Vector3 flatForward = new Vector3(forward.x, 0f, forward.z);
        if (flatForward.sqrMagnitude > 0.001f)
        {
            flatForward.Normalize();
        }
        else
        {
            flatForward = Vector3.forward;
        }

        Quaternion rotation = Quaternion.LookRotation(Vector3.up, flatForward);
        PooledShurikenVfx vfx = _vfxPool.Get(prefab, position, rotation);
        vfx.Play();
    }
}
