using System.Collections.Generic;
using UnityEngine;

public class GroundSurfaceDetector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMovement _movement;

    [Header("Snow Surface Detection")]
    [SerializeField] private PhysicsMaterial[] _snowPhysicsMaterials;
    [SerializeField] private Material[] _snowRenderMaterials;

    private readonly List<Material> _materialBuffer = new List<Material>(4);

    private Collider _lastCollider;
    private bool _isOnSnow;

    public bool IsOnSnow => _isOnSnow;

    public bool RefreshAndCheckSnow()
    {
        Collider currentCollider = _movement.CurrentGroundCollider;
        if (currentCollider == null || currentCollider == _lastCollider)
        {
            return _isOnSnow;
        }

        _lastCollider = currentCollider;
        _isOnSnow = DetectSnowSurface(currentCollider, _movement.CurrentGroundMaterial);
        return _isOnSnow;
    }

    public bool IsSnowCollider(Collider groundCollider)
    {
        if (groundCollider == null)
        {
            return false;
        }

        return DetectSnowSurface(groundCollider, groundCollider.sharedMaterial);
    }

    private bool DetectSnowSurface(Collider groundCollider, PhysicsMaterial physMat)
    {
        if (physMat != null)
        {
            for (int i = 0; i < _snowPhysicsMaterials.Length; i++)
            {
                if (_snowPhysicsMaterials[i] == physMat)
                {
                    return true;
                }
            }
        }

        Renderer groundRenderer = groundCollider.GetComponent<Renderer>();
        if (groundRenderer == null)
        {
            groundRenderer = groundCollider.GetComponentInChildren<Renderer>();
        }

        if (groundRenderer != null)
        {
            _materialBuffer.Clear();
            groundRenderer.GetSharedMaterials(_materialBuffer);

            for (int m = 0; m < _materialBuffer.Count; m++)
            {
                Material sharedMat = _materialBuffer[m];
                for (int i = 0; i < _snowRenderMaterials.Length; i++)
                {
                    if (_snowRenderMaterials[i] == sharedMat)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
