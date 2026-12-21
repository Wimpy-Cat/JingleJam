using UnityEngine;

public class PlayerWeaponViewModel : MonoBehaviour
{
    private static readonly int PoseHash = Animator.StringToHash("Pose");
    private static readonly int PistolAttackHash = Animator.StringToHash("Pistol_Attack");
    private static readonly int RifleAttackHash = Animator.StringToHash("Rifle_Attack");
    private static readonly int MinigunAttackHash = Animator.StringToHash("Minigun_Attack");
    private static readonly int LolipopHoldHash = Animator.StringToHash("Lolipop_Hold");
    private static readonly int LolipopAttackHash = Animator.StringToHash("Lolipop_Attack");

    [Header("References")]
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerMeleeAttacker _meleeAttacker;
    [SerializeField] private Animator _animator;
    [SerializeField] private Transform _rightWeaponSocket;
    [SerializeField] private Transform _leftWeaponSocket;
    [SerializeField] private Transform _fallbackMuzzleTransform;
    [SerializeField] private WeaponConfig _meleeWeapon;

    private GameObject _activeRightWeaponInstance;
    private GameObject _activeLeftWeaponInstance;
    private Transform _activeMuzzleTransform;

    public Transform ActiveMuzzleTransform => _activeMuzzleTransform != null ? _activeMuzzleTransform : _fallbackMuzzleTransform;

    private void OnEnable()
    {
        _weaponController.WeaponEquipped += HandleWeaponEquipped;
        _weaponController.WeaponSkinApplied += HandleWeaponSkinApplied;
        _weaponController.Fired += HandleWeaponFired;
        _weaponController.WeaponDiscarded += HandleWeaponDiscarded;
        _meleeAttacker.MeleeAttacked += HandleMeleeAttacked;

        SpawnLeftMeleeWeapon();
        _animator.Play(LolipopHoldHash, 1, 0f);

        if (_weaponController.CurrentWeapon != null)
        {
            Material activeSkin = _weaponController.ActiveSlotIndex == 1 ? _weaponController.BonusSkinMaterial : null;
            ShowRightWeapon(_weaponController.CurrentWeapon, activeSkin);
        }
    }

    private void LateUpdate()
    {
        if (_activeMuzzleTransform != null && _fallbackMuzzleTransform != null)
        {
            _fallbackMuzzleTransform.SetPositionAndRotation(_activeMuzzleTransform.position, _activeMuzzleTransform.rotation);
        }
    }

    private void OnDisable()
    {
        _weaponController.WeaponEquipped -= HandleWeaponEquipped;
        _weaponController.WeaponSkinApplied -= HandleWeaponSkinApplied;
        _weaponController.Fired -= HandleWeaponFired;
        _weaponController.WeaponDiscarded -= HandleWeaponDiscarded;
        _meleeAttacker.MeleeAttacked -= HandleMeleeAttacked;
    }

    private void SpawnLeftMeleeWeapon()
    {
        if (_activeLeftWeaponInstance != null || _meleeWeapon.WorldModelPrefab == null)
        {
            return;
        }

        _activeLeftWeaponInstance = Instantiate(_meleeWeapon.WorldModelPrefab, _leftWeaponSocket);
        _activeLeftWeaponInstance.transform.localPosition = _meleeWeapon.ViewModelLocalPosition;
        _activeLeftWeaponInstance.transform.localRotation = Quaternion.Euler(_meleeWeapon.ViewModelLocalRotation);
        DisableColliders(_activeLeftWeaponInstance);
    }

    private void HandleWeaponEquipped(WeaponConfig weapon)
    {
        ShowRightWeapon(weapon, null);
    }

    private void HandleWeaponSkinApplied(WeaponConfig weapon, Material skinMaterial)
    {
        if (skinMaterial != null && _activeRightWeaponInstance != null)
        {
            ApplySkin(_activeRightWeaponInstance, skinMaterial);
        }
    }

    private void HandleWeaponFired(WeaponConfig weapon)
    {
        _animator.SetInteger(PoseHash, (int)weapon.HandPose);
        _animator.Play(GetRightAttackStateHash(weapon.HandPose), 0, 0f);
    }

    private void HandleWeaponDiscarded(WeaponConfig weapon)
    {
        if (_activeRightWeaponInstance != null)
        {
            Destroy(_activeRightWeaponInstance);
            _activeRightWeaponInstance = null;
        }

        _activeMuzzleTransform = null;
    }

    private void HandleMeleeAttacked(WeaponConfig meleeWeapon)
    {
        _animator.Play(LolipopAttackHash, 1, 0f);
    }

    private void ShowRightWeapon(WeaponConfig weapon, Material skinMaterial)
    {
        if (_activeRightWeaponInstance != null)
        {
            Destroy(_activeRightWeaponInstance);
            _activeRightWeaponInstance = null;
        }

        _activeMuzzleTransform = null;
        _animator.SetInteger(PoseHash, (int)weapon.HandPose);

        if (weapon.WorldModelPrefab == null)
        {
            return;
        }

        _activeRightWeaponInstance = Instantiate(weapon.WorldModelPrefab, _rightWeaponSocket);
        _activeRightWeaponInstance.transform.localPosition = weapon.ViewModelLocalPosition;
        _activeRightWeaponInstance.transform.localRotation = Quaternion.Euler(weapon.ViewModelLocalRotation);
        _activeMuzzleTransform = _activeRightWeaponInstance.transform.Find("MuzzlePoint");
        DisableColliders(_activeRightWeaponInstance);

        if (skinMaterial != null)
        {
            ApplySkin(_activeRightWeaponInstance, skinMaterial);
        }
    }

    internal static void DisableColliders(GameObject target)
    {
        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = false;
        }
    }

    internal static void ApplySkin(GameObject target, Material skinMaterial)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = new Material[renderers[i].sharedMaterials.Length];
            for (int m = 0; m < mats.Length; m++)
            {
                mats[m] = skinMaterial;
            }
            renderers[i].sharedMaterials = mats;
        }
    }

    private static int GetRightAttackStateHash(WeaponHandPose pose)
    {
        switch (pose)
        {
            case WeaponHandPose.Rifle:
                return RifleAttackHash;
            case WeaponHandPose.Minigun:
                return MinigunAttackHash;
            default:
                return PistolAttackHash;
        }
    }
}
