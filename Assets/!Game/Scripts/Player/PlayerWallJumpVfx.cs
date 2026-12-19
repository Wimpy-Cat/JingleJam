using UnityEngine;

public class PlayerWallJumpVfx : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWallJumper _wallJumper;
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private PooledShurikenVfx _wallJumpVfxPrefab;

    [Header("Placement")]
    [SerializeField] private float _surfaceOffset = 0.25f;
    [SerializeField] private float _bounceForwardOffset = 0.35f;

    private void OnEnable()
    {
        _wallJumper.WallJumped += HandleWallJumped;
    }

    private void OnDisable()
    {
        _wallJumper.WallJumped -= HandleWallJumped;
    }

    private void HandleWallJumped(Vector3 bounceDirection)
    {
        Vector3 normal = _wallJumper.LastWallNormal;
        Vector3 spawnPos = _wallJumper.LastWallHitPoint + normal * _surfaceOffset + bounceDirection * _bounceForwardOffset;
        Quaternion rotation = Quaternion.LookRotation(normal, Vector3.up);

        PooledShurikenVfx vfx = _vfxPool.Get(_wallJumpVfxPrefab, spawnPos, rotation);
        vfx.Play();
    }
}
