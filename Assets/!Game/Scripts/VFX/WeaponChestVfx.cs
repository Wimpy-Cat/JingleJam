using UnityEngine;

public class WeaponChestVfx : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WeaponChestController _chestController;
    [SerializeField] private Transform _vfxOriginTransform;
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private PooledShurikenVfx _openVfxPrefab;

    [Header("Offset")]
    [SerializeField] private Vector3 _openVfxOffset = new Vector3(0f, 0.25f, 0f);

    private void OnEnable()
    {
        _chestController.ChestOpened += HandleChestOpened;
    }

    private void OnDisable()
    {
        _chestController.ChestOpened -= HandleChestOpened;
    }

    private void HandleChestOpened()
    {
        Vector3 spawnPos = _vfxOriginTransform.position + _openVfxOffset;
        Quaternion upwardRotation = Quaternion.Euler(-90f, 0f, 0f);
        PooledShurikenVfx vfx = _vfxPool.Get(_openVfxPrefab, spawnPos, upwardRotation);
        vfx.Play();
    }
}
