using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct SurfaceImpactEntry
{
    [SerializeField] private string _surfaceName;
    [SerializeField] private PooledShurikenVfx _impactPrefab;
    [SerializeField] private Material[] _renderMaterials;
    [SerializeField] private PhysicsMaterial[] _physicsMaterials;

    public PooledShurikenVfx ImpactPrefab => _impactPrefab;
    public Material[] RenderMaterials => _renderMaterials;
    public PhysicsMaterial[] PhysicsMaterials => _physicsMaterials;
}

public class WeaponVfxHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerWeaponViewModel _weaponViewModel;
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private Transform _muzzleTransform;
    [SerializeField] private Transform _ejectionPortTransform;

    [Header("Local Shuriken Systems")]
    [SerializeField] private ParticleSystem _shellCasingSystem;

    [Header("Pooled VFX Prefabs")]
    [SerializeField] private PooledShurikenVfx _muzzleFlashPrefab;
    [SerializeField] private PooledShurikenVfx _bulletMeshPrefab;
    [SerializeField] private PooledShurikenVfx _impactSparkPrefab;

    [Header("Surface Impact VFX")]
    [SerializeField] private SurfaceImpactEntry[] _surfaceImpacts;

    [Header("Flamethrower VFX")]
    [SerializeField] private WeaponConfig _flamethrowerWeapon;
    [SerializeField] private ParticleSystem _flamethrowerJetSystem;
    [SerializeField] private ParticleSystem _flamethrowerEmberSystem;
    [SerializeField] private Light _flamethrowerLight;
    [SerializeField] private int _jetParticlesPerShot = 2;
    [SerializeField] private int _emberParticlesPerShot = 3;
    [SerializeField] private float _jetSpeed = 19f;
    [SerializeField] private float _jetSpread = 0.14f;
    [SerializeField] private Color _fireLightColor = new Color(1f, 0.45f, 0.1f, 1f);

    [Header("Snowthrower VFX")]
    [SerializeField] private WeaponConfig _snowthrowerWeapon;
    [SerializeField] private ParticleSystem _snowthrowerMistSystem;
    [SerializeField] private ParticleSystem _snowthrowerFlakeSystem;
    [SerializeField] private PooledShurikenVfx _snowImpactPrefab;
    [SerializeField] private BloodStainPool _snowStainPool;
    [SerializeField] private int _mistParticlesPerShot = 2;
    [SerializeField] private int _flakeParticlesPerShot = 4;
    [SerializeField] private float _snowStreamSpeed = 21f;
    [SerializeField] private float _snowStreamSpread = 0.13f;
    [SerializeField] private Color _snowLightColor = new Color(0.45f, 0.85f, 1f, 1f);
    [SerializeField] private float _snowStainMinSize = 1.15f;
    [SerializeField] private float _snowStainMaxSize = 1.75f;

    [Header("Stream Light Timing")]
    [SerializeField] private float _fireLightIntensity = 4.5f;
    [SerializeField] private float _fireLightHoldTime = 0.12f;
    [SerializeField] private float _fireLightFadeSpeed = 18f;

    [Header("Shell Ejection Settings")]
    [SerializeField] private float _shellMinSpeed = 2.5f;
    [SerializeField] private float _shellMaxSpeed = 4.2f;
    [SerializeField] private float _shellSpread = 0.25f;

    [Header("Bullet Mesh VFX Settings")]
    [SerializeField] private float _bulletVisualSpeed = 120f;

    private readonly Dictionary<Material, PooledShurikenVfx> _renderImpactMap = new Dictionary<Material, PooledShurikenVfx>();
    private readonly Dictionary<PhysicsMaterial, PooledShurikenVfx> _physicsImpactMap = new Dictionary<PhysicsMaterial, PooledShurikenVfx>();
    private readonly List<Material> _materialBuffer = new List<Material>(4);

    private float _fireLightTimer;

    private void Awake()
    {
        BuildSurfaceLookup();
    }

    private void OnEnable()
    {
        _weaponController.Fired += HandleWeaponFired;
        _weaponController.HitscanPelletFired += HandleHitscanPelletFired;
        Projectile.AnySnowSplashed += HandleSnowSplashed;
    }

    private void Update()
    {
        UpdateFlamethrowerLight(Time.deltaTime);
    }

    private void OnDisable()
    {
        _weaponController.Fired -= HandleWeaponFired;
        _weaponController.HitscanPelletFired -= HandleHitscanPelletFired;
        Projectile.AnySnowSplashed -= HandleSnowSplashed;
        _fireLightTimer = 0f;
        _flamethrowerLight.intensity = 0f;
    }

    private void BuildSurfaceLookup()
    {
        if (_surfaceImpacts == null)
        {
            return;
        }

        for (int i = 0; i < _surfaceImpacts.Length; i++)
        {
            SurfaceImpactEntry entry = _surfaceImpacts[i];
            if (entry.ImpactPrefab == null)
            {
                continue;
            }

            if (entry.RenderMaterials != null)
            {
                for (int m = 0; m < entry.RenderMaterials.Length; m++)
                {
                    Material mat = entry.RenderMaterials[m];
                    if (mat != null && !_renderImpactMap.ContainsKey(mat))
                    {
                        _renderImpactMap.Add(mat, entry.ImpactPrefab);
                    }
                }
            }

            if (entry.PhysicsMaterials != null)
            {
                for (int p = 0; p < entry.PhysicsMaterials.Length; p++)
                {
                    PhysicsMaterial phys = entry.PhysicsMaterials[p];
                    if (phys != null && !_physicsImpactMap.ContainsKey(phys))
                    {
                        _physicsImpactMap.Add(phys, entry.ImpactPrefab);
                    }
                }
            }
        }
    }

    private void HandleWeaponFired(WeaponConfig weapon)
    {
        if (weapon == _flamethrowerWeapon)
        {
            EmitStreamBurst(
                _flamethrowerJetSystem,
                _flamethrowerEmberSystem,
                _jetParticlesPerShot,
                _emberParticlesPerShot,
                _jetSpeed,
                _jetSpread,
                _fireLightColor);
            return;
        }

        if (weapon == _snowthrowerWeapon)
        {
            EmitStreamBurst(
                _snowthrowerMistSystem,
                _snowthrowerFlakeSystem,
                _mistParticlesPerShot,
                _flakeParticlesPerShot,
                _snowStreamSpeed,
                _snowStreamSpread,
                _snowLightColor);
            return;
        }

        if (_muzzleFlashPrefab != null)
        {
            Transform muzzle = GetMuzzleTransform();
            PooledShurikenVfx flash = _vfxPool.Get(_muzzleFlashPrefab, muzzle.position, muzzle.rotation);
            flash.Play();
        }

        EmitShellCasing();
    }

    private void HandleHitscanPelletFired(Vector3 hitPoint, Vector3 hitNormal, Collider hitCollider)
    {
        Vector3 startPos = GetMuzzleTransform().position;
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

        if (hitCollider != null && hitCollider.GetComponentInParent<IDamageable>() == null)
        {
            PooledShurikenVfx impactPrefab = ResolveImpactPrefab(hitCollider);
            Quaternion normalRotation = Quaternion.LookRotation(hitNormal);
            PooledShurikenVfx impact = _vfxPool.Get(impactPrefab, hitPoint + hitNormal * 0.02f, normalRotation);
            impact.Play();
        }
    }

    private PooledShurikenVfx ResolveImpactPrefab(Collider hitCollider)
    {
        PhysicsMaterial physMat = hitCollider.sharedMaterial;
        if (physMat != null && _physicsImpactMap.TryGetValue(physMat, out PooledShurikenVfx physImpact))
        {
            return physImpact;
        }

        Renderer hitRenderer = hitCollider.GetComponent<Renderer>();
        if (hitRenderer == null)
        {
            hitRenderer = hitCollider.GetComponentInChildren<Renderer>();
        }

        if (hitRenderer == null)
        {
            hitRenderer = hitCollider.GetComponentInParent<Renderer>();
        }

        if (hitRenderer != null)
        {
            _materialBuffer.Clear();
            hitRenderer.GetSharedMaterials(_materialBuffer);

            for (int i = 0; i < _materialBuffer.Count; i++)
            {
                Material mat = _materialBuffer[i];
                if (mat != null && _renderImpactMap.TryGetValue(mat, out PooledShurikenVfx matImpact))
                {
                    return matImpact;
                }
            }
        }

        return _impactSparkPrefab;
    }

    private void HandleSnowSplashed(Vector3 hitPoint, Vector3 hitNormal, bool hitStaticSurface)
    {
        Vector3 normal = hitNormal.sqrMagnitude > 0.001f ? hitNormal.normalized : Vector3.up;
        Quaternion rotation = Quaternion.LookRotation(normal);

        PooledShurikenVfx vfx = _vfxPool.Get(_snowImpactPrefab, hitPoint + normal * 0.08f, rotation);
        vfx.Play();

        if (hitStaticSurface)
        {
            Vector3 probeOrigin = hitPoint + normal * 0.35f;
            if (_snowStainPool.TrySpawnProjectedStain(probeOrigin, -normal, _snowStainMinSize, _snowStainMaxSize))
            {
                return;
            }
        }

        _snowStainPool.TrySpawnProjectedStain(hitPoint + Vector3.up * 0.25f, Vector3.down, _snowStainMinSize, _snowStainMaxSize);
    }

    private void EmitStreamBurst(
        ParticleSystem primarySystem,
        ParticleSystem secondarySystem,
        int primaryCount,
        int secondaryCount,
        float speed,
        float spread,
        Color lightColor)
    {
        Vector3 origin = _muzzleTransform.position;
        Vector3 forward = _muzzleTransform.forward;

        for (int i = 0; i < primaryCount; i++)
        {
            Vector3 dir = (forward + UnityEngine.Random.insideUnitSphere * spread).normalized;
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            p.position = origin;
            p.velocity = dir * (speed * UnityEngine.Random.Range(0.85f, 1.15f));
            primarySystem.Emit(p, 1);
        }

        for (int i = 0; i < secondaryCount; i++)
        {
            Vector3 dir = (forward + UnityEngine.Random.insideUnitSphere * (spread * 1.4f)).normalized;
            ParticleSystem.EmitParams s = new ParticleSystem.EmitParams();
            s.position = origin;
            s.velocity = dir * (speed * UnityEngine.Random.Range(0.75f, 1.25f));
            secondarySystem.Emit(s, 1);
        }

        _flamethrowerLight.color = lightColor;
        _fireLightTimer = _fireLightHoldTime;
    }

    private void UpdateFlamethrowerLight(float deltaTime)
    {
        if (_fireLightTimer > 0f)
        {
            _fireLightTimer -= deltaTime;
            float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 38f);
            _flamethrowerLight.intensity = _fireLightIntensity * flicker;
            return;
        }

        if (_flamethrowerLight.intensity > 0.001f)
        {
            _flamethrowerLight.intensity = Mathf.MoveTowards(_flamethrowerLight.intensity, 0f, _fireLightFadeSpeed * deltaTime);
        }
    }

    private void EmitShellCasing()
    {
        if (_shellCasingSystem == null)
        {
            return;
        }

        Vector3 ejectDir = (_ejectionPortTransform.right + _ejectionPortTransform.up * 0.6f).normalized;
        ejectDir += UnityEngine.Random.insideUnitSphere * _shellSpread;
        float speed = UnityEngine.Random.Range(_shellMinSpeed, _shellMaxSpeed);

        ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams();
        emitParams.position = _ejectionPortTransform.position;
        emitParams.velocity = ejectDir.normalized * speed;
        emitParams.angularVelocity3D = new Vector3(
            UnityEngine.Random.Range(-720f, 720f),
            UnityEngine.Random.Range(-720f, 720f),
            UnityEngine.Random.Range(-720f, 720f));

        _shellCasingSystem.Emit(emitParams, 1);
    }

    private Transform GetMuzzleTransform()
    {
        if (_weaponViewModel != null && _weaponViewModel.ActiveMuzzleTransform != null)
        {
            return _weaponViewModel.ActiveMuzzleTransform;
        }

        return _muzzleTransform;
    }
}
