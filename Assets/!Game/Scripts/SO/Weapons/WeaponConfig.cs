using UnityEngine;

public enum WeaponFireMode
{
    SemiAuto,
    FullAuto
}

public enum WeaponDeliveryType
{
    Hitscan,
    Projectile
}

public enum WeaponHandPose
{
    Pistol = 0,
    Rifle = 1,
    Minigun = 2,
    Lolipop = 3
}

[CreateAssetMenu(fileName = "data_weapon_config", menuName = "Data/Weapons/Weapon Config")]
public class WeaponConfig : ScriptableObject
{
    [Header("Identity & Ammo")]
    [SerializeField] private string _weaponName = "Weapon";
    [SerializeField] private Sprite _icon;
    [SerializeField] private int _maxAmmo = 30;
    [SerializeField] private bool _infiniteAmmo;
    [SerializeField] private float _killHealMultiplier = 1f;

    [Header("Weight & Movement")]
    [Range(0f, 1f)]
    [SerializeField] private float _weight;

    [Header("Fire Behaviour")]
    [SerializeField] private WeaponFireMode _fireMode = WeaponFireMode.SemiAuto;
    [SerializeField] private WeaponDeliveryType _deliveryType = WeaponDeliveryType.Hitscan;
    [SerializeField] private float _roundsPerMinute = 400f;
    [Tooltip("Задержка раскрутки перед стрельбой (например, 0.6 для минигана, 0 для остальных).")]
    [SerializeField] private float _spinUpTime;

    [Header("Damage & Spread")]
    [SerializeField] private float _damage = 20f;
    [SerializeField] private float _knockbackImpulse = 5f;
    [SerializeField] private int _pelletsPerShot = 1;
    [SerializeField] private float _spreadAngle;

    [Header("Hitscan / Melee")]
    [SerializeField] private float _range = 100f;
    [Tooltip("0 = точный Raycast (пули). > 0 = SphereCast (широкий хитбокс для ближнего боя).")]
    [SerializeField] private float _hitRadius;
    [SerializeField] private LayerMask _hitMask = ~0;

    [Header("Projectile (Rockets / Grenades / Flame / Snow)")]
    [SerializeField] private Projectile _projectilePrefab;
    [SerializeField] private float _projectileSpeed = 35f;
    [SerializeField] private float _projectileGravityScale;
    [SerializeField] private float _projectileLifetime = 4f;
    [SerializeField] private float _explosionRadius;
    [SerializeField] private int _maxBounces;
    [SerializeField] private bool _explodeOnDirectHit = true;

    [Header("Crosshair")]
    [SerializeField] private float _crosshairBaseSize = 6f;
    [SerializeField] private float _crosshairBloomPerShot = 8f;
    [SerializeField] private float _crosshairMaxSize = 32f;
    [SerializeField] private float _crosshairReturnSpeed = 12f;

    [Header("Camera Shake")]
    [SerializeField] private float _cameraShakeIntensity = 0.8f;
    [SerializeField] private float _cameraShakeDuration = 0.1f;
    [SerializeField] private float _cameraRecoilKick = 0.6f;

    [Header("Enemy Hit Reaction")]
    [SerializeField] private EnemyHitReaction _hitReaction = EnemyHitReaction.Slow;
    [SerializeField] private float _hitReactionDuration = 0.3f;
    [Range(0.05f, 1f)]
    [SerializeField] private float _slowSpeedMultiplier = 0.5f;

    [Header("World Model & Skins")]
    [SerializeField] private GameObject _worldModelPrefab;
    [SerializeField] private Material[] _skinMaterials;
    [SerializeField] private Sprite[] _skinIcons;

    [Header("ViewModel & Hands")]
    [SerializeField] private WeaponHandPose _handPose = WeaponHandPose.Pistol;
    [SerializeField] private Vector3 _viewModelLocalPosition;
    [SerializeField] private Vector3 _viewModelLocalRotation;

    [Header("Audio")]
    [SerializeField] private AudioClip[] _fireClips;
    [SerializeField] private AudioClip _dryFireClip;
    [SerializeField] private AudioClip[] _discardClips;
    [SerializeField] private AudioClip _equipClip;
    [Range(0f, 1f)]
    [SerializeField] private float _fireVolume = 1f;
    [SerializeField] private float _firePitchVariance = 0.05f;

    public string WeaponName => _weaponName;
    public Sprite Icon => _icon;
    public int MaxAmmo => _maxAmmo;
    public bool InfiniteAmmo => _infiniteAmmo;
    public float KillHealMultiplier => _killHealMultiplier;
    public float Weight => _weight;
    public WeaponFireMode FireMode => _fireMode;
    public WeaponDeliveryType DeliveryType => _deliveryType;
    public float FireInterval => 60f / Mathf.Max(1f, _roundsPerMinute);
    public float SpinUpTime => _spinUpTime;
    public float Damage => _damage;
    public float KnockbackImpulse => _knockbackImpulse;
    public int PelletsPerShot => _pelletsPerShot;
    public float SpreadAngle => _spreadAngle;
    public float Range => _range;
    public float HitRadius => _hitRadius;
    public LayerMask HitMask => _hitMask;
    public Projectile ProjectilePrefab => _projectilePrefab;
    public float ProjectileSpeed => _projectileSpeed;
    public float ProjectileGravityScale => _projectileGravityScale;
    public float ProjectileLifetime => _projectileLifetime;
    public float ExplosionRadius => _explosionRadius;
    public int MaxBounces => _maxBounces;
    public bool ExplodeOnDirectHit => _explodeOnDirectHit;
    public float CrosshairBaseSize => _crosshairBaseSize;
    public float CrosshairBloomPerShot => _crosshairBloomPerShot;
    public float CrosshairMaxSize => _crosshairMaxSize;
    public float CrosshairReturnSpeed => _crosshairReturnSpeed;
    public float CameraShakeIntensity => _cameraShakeIntensity;
    public float CameraShakeDuration => _cameraShakeDuration;
    public float CameraRecoilKick => _cameraRecoilKick;
    public EnemyHitReaction HitReaction => _hitReaction;
    public float HitReactionDuration => _hitReactionDuration;
    public float SlowSpeedMultiplier => _slowSpeedMultiplier;
    public GameObject WorldModelPrefab => _worldModelPrefab;
    public Material[] SkinMaterials => _skinMaterials;
    public Sprite[] SkinIcons => _skinIcons;
    public WeaponHandPose HandPose => _handPose;
    public Vector3 ViewModelLocalPosition => _viewModelLocalPosition;
    public Vector3 ViewModelLocalRotation => _viewModelLocalRotation;
    public AudioClip[] FireClips => _fireClips;
    public AudioClip DryFireClip => _dryFireClip;
    public AudioClip[] DiscardClips => _discardClips;
    public AudioClip EquipClip => _equipClip;
    public float FireVolume => _fireVolume;
    public float FirePitchVariance => _firePitchVariance;

    public Sprite GetIconForSkin(Material skinMaterial)
    {
        if (skinMaterial != null && _skinMaterials != null && _skinIcons != null)
        {
            int count = Mathf.Min(_skinMaterials.Length, _skinIcons.Length);
            for (int i = 0; i < count; i++)
            {
                if (_skinMaterials[i] == skinMaterial && _skinIcons[i] != null)
                {
                    return _skinIcons[i];
                }
            }
        }

        return _icon;
    }
}
