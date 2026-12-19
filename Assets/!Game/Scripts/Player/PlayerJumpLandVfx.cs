using UnityEngine;

public class PlayerJumpLandVfx : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerJumper _jumper;
    [SerializeField] private GroundSurfaceDetector _surfaceDetector;
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private Transform _playerRoot;
    [SerializeField] private Transform _forwardReference;

    [Header("Pooled VFX Prefabs")]
    [SerializeField] private PooledShurikenVfx _jumpGroundPrefab;
    [SerializeField] private PooledShurikenVfx _jumpSnowPrefab;
    [SerializeField] private PooledShurikenVfx _landGroundPrefab;
    [SerializeField] private PooledShurikenVfx _landSnowPrefab;

    [Header("Placement")]
    [SerializeField] private float _groundYOffset = 0.06f;
    [SerializeField] private float _forwardOffset = 0.45f;
    [SerializeField] private float _startupLandIgnoreTime = 0.15f;

    private float _enableTime;

    private void OnEnable()
    {
        _enableTime = Time.time;
        _jumper.Jumped += HandleJumped;
        _jumper.Landed += HandleLanded;
    }

    private void OnDisable()
    {
        _jumper.Jumped -= HandleJumped;
        _jumper.Landed -= HandleLanded;
    }

    private void HandleJumped()
    {
        bool isSnow = _surfaceDetector.RefreshAndCheckSnow();
        PooledShurikenVfx prefab = isSnow ? _jumpSnowPrefab : _jumpGroundPrefab;
        SpawnAtFeet(prefab);
    }

    private void HandleLanded()
    {
        if (Time.time - _enableTime < _startupLandIgnoreTime)
        {
            return;
        }

        bool isSnow = _surfaceDetector.RefreshAndCheckSnow();
        PooledShurikenVfx prefab = isSnow ? _landSnowPrefab : _landGroundPrefab;
        SpawnAtFeet(prefab);
    }

    private void SpawnAtFeet(PooledShurikenVfx prefab)
    {
        Vector3 forward = _forwardReference.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.001f)
        {
            forward.Normalize();
        }
        else
        {
            forward = Vector3.forward;
        }

        Vector3 spawnPos = _playerRoot.position + Vector3.up * _groundYOffset + forward * _forwardOffset;
        Quaternion rotation = Quaternion.LookRotation(Vector3.up, forward);

        PooledShurikenVfx vfx = _vfxPool.Get(prefab, spawnPos, rotation);
        vfx.Play();
    }
}
