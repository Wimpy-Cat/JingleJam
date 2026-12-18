using UnityEngine;

public class WeaponDropPreviewSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform _weaponSlotTransform;
    [SerializeField] private GameObject _fallbackWeaponPrefab;

    private GameObject _activePreviewObject;

    public void SpawnPreview(WeaponConfig weapon, Material skinMaterial)
    {
        ClearPreview();

        GameObject prefab = weapon.WorldModelPrefab != null
            ? weapon.WorldModelPrefab
            : _fallbackWeaponPrefab;

        _activePreviewObject = Instantiate(prefab, _weaponSlotTransform);
        _activePreviewObject.transform.localPosition = Vector3.zero;
        _activePreviewObject.transform.localRotation = Quaternion.identity;

        Collider[] colliders = _activePreviewObject.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = false;
        }

        if (skinMaterial != null)
        {
            Renderer[] renderers = _activePreviewObject.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterial = skinMaterial;
            }
        }
    }

    public void ClearPreview()
    {
        if (_activePreviewObject != null)
        {
            Destroy(_activePreviewObject);
            _activePreviewObject = null;
        }
    }
}
