using UnityEngine;
using UnityEngine.Audio;

public class WeaponAudioController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerMeleeAttacker _meleeAttacker;
    [SerializeField] private SfxPool _sfxPool;
    [SerializeField] private AudioMixerGroup _weaponGroup;
    [SerializeField] private AudioMixerGroup _explosionGroup;

    [Header("Global SFX")]
    [SerializeField] private AudioClip[] _explosionClips;
    [SerializeField] private AudioClip _slotSwitchClip;
    [SerializeField] private float _explosionVolume = 1f;
    [SerializeField] private float _startupIgnoreTime = 0.2f;

    private float _enableTime;

    private void OnEnable()
    {
        _enableTime = Time.time;
        _weaponController.Fired += HandleFired;
        _weaponController.DryFired += HandleDryFired;
        _weaponController.WeaponDiscarded += HandleWeaponDiscarded;
        _weaponController.SlotChanged += HandleSlotChanged;
        _meleeAttacker.MeleeAttacked += HandleFired;
        Projectile.AnyExploded += HandleExploded;
    }

    private void OnDisable()
    {
        _weaponController.Fired -= HandleFired;
        _weaponController.DryFired -= HandleDryFired;
        _weaponController.WeaponDiscarded -= HandleWeaponDiscarded;
        _weaponController.SlotChanged -= HandleSlotChanged;
        _meleeAttacker.MeleeAttacked -= HandleFired;
        Projectile.AnyExploded -= HandleExploded;
    }

    private void HandleFired(WeaponConfig weapon)
    {
        AudioClip clip = SfxPool.PickRandom(weapon.FireClips);
        float pitch = 1f + Random.Range(-weapon.FirePitchVariance, weapon.FirePitchVariance);
        _sfxPool.Play2DSound(clip, weapon.FireVolume, pitch, _weaponGroup);
    }

    private void HandleDryFired(WeaponConfig weapon)
    {
        _sfxPool.Play2DSound(weapon.DryFireClip, 1f, 1f, _weaponGroup);
    }

    private void HandleWeaponDiscarded(WeaponConfig weapon)
    {
        AudioClip clip = SfxPool.PickRandom(weapon.DiscardClips);
        _sfxPool.Play2DSound(clip, 1f, 1f, _weaponGroup);
    }

    private void HandleSlotChanged(int slotIndex)
    {
        if (Time.time - _enableTime < _startupIgnoreTime)
        {
            return;
        }

        AudioClip equipClip = _weaponController.CurrentWeapon.EquipClip;
        AudioClip clipToPlay = equipClip != null ? equipClip : _slotSwitchClip;
        _sfxPool.Play2DSound(clipToPlay, 0.85f, 1f, _weaponGroup);
    }

    private void HandleExploded(Vector3 hitPoint, Vector3 hitNormal, float explosionRadius, bool hitStaticSurface)
    {
        AudioClip clip = SfxPool.PickRandom(_explosionClips);
        float pitch = Random.Range(0.92f, 1.08f);
        _sfxPool.Play3DSound(clip, hitPoint, _explosionVolume, pitch, _explosionGroup);
    }
}
