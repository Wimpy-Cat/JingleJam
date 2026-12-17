using UnityEngine;

public class WeaponVfxHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private Transform _muzzleTransform;
    [SerializeField] private Transform _ejectionPortTransform;

    [Header("Local Shuriken Systems")]
    [SerializeField] private ParticleSystem _shellCasingSystem;

    [Header("Pooled VFX Prefabs")]
    [SerializeField] private PooledShurikenVfx _muzzleFlashPrefab;
    [SerializeField] private PooledShurikenVfx _bulletMeshPrefab;
    [SerializeField] private PooledShurikenVfx _impactSparkPrefab;

    [Header("Shell Ejection Settings")]
    [SerializeField] private float _shellMinSpeed = 2.5f;
    [SerializeField] private float _shellMaxSpeed = 4.2f;
    [SerializeField] private float _shellSpread = 0.25f;

    [Header("Bullet Mesh VFX Settings")]
    [SerializeField] private float _bulletVisualSpeed = 120f;

    private void OnEnable()
    {
        _weaponController.Fired += HandleWeaponFired;
        _weaponController.HitscanPelletFired += HandleHitscanPelletFired;
    }

    private void OnDisable()
    {
        _weaponController.Fired -= HandleWeaponFired;
        _weaponController.HitscanPelletFired -= HandleHitscanPelletFired;
    }

    private void HandleWeaponFired(WeaponConfig weapon)
    {
        if (_muzzleFlashPrefab != null)
        {
            PooledShurikenVfx flash = _vfxPool.Get(_muzzleFlashPrefab, _muzzleTransform.position, _muzzleTransform.rotation);
            flash.Play();
        }

        EmitShellCasing();
    }

    private void HandleHitscanPelletFired(Vector3 hitPoint, Vector3 hitNormal, bool hasHit)
    {
        Vector3 startPos = _muzzleTransform.position;
        Vector3 toTarget = hitPoint - startPos;
        float distance = toTarget.magnitude;

        if (distance > 0.05f && _bulletMeshPrefab != null)
        {
            Vector3 direction = toTarget / distance;
            Quaternion rotation = Quaternion.LookRotation(direction);
            float lifetime = Mathf.Clamp(distance / _bulletVisualSpeed, 0.01f, 1.5f);

            PooledShurikenVfx bullet = _vfxPool.Get(_bulletMeshPrefab, startPos, rotation);
            bullet.PlayBulletMesh(direction * _bulletVisualSpeed, lifetime);
        }

        if (hasHit && _impactSparkPrefab != null)
        {
            Quaternion normalRotation = Quaternion.LookRotation(hitNormal);
            PooledShurikenVfx impact = _vfxPool.Get(_impactSparkPrefab, hitPoint, normalRotation);
            impact.Play();
        }
    }

    private void EmitShellCasing()
    {
        if (_shellCasingSystem == null)
        {
            return;
        }

        Vector3 ejectDir = (_ejectionPortTransform.right + _ejectionPortTransform.up * 0.6f).normalized;
        ejectDir += Random.insideUnitSphere * _shellSpread;
        float speed = Random.Range(_shellMinSpeed, _shellMaxSpeed);

        ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams();
        emitParams.position = _ejectionPortTransform.position;
        emitParams.velocity = ejectDir.normalized * speed;
        emitParams.angularVelocity3D = new Vector3(
            Random.Range(-720f, 720f),
            Random.Range(-720f, 720f),
            Random.Range(-720f, 720f));

        _shellCasingSystem.Emit(emitParams, 1);
    }
}
