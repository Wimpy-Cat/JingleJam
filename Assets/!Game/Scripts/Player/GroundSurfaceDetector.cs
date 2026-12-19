using System.Collections.Generic;
using UnityEngine;

public class GroundSurfaceDetector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMovement _movement;

    [Header("Snow Surface Detection")]
    [SerializeField] private PhysicsMaterial[] _snowPhysicsMaterials;
    [SerializeField] private Material[] _snowRenderMaterials;

    [Header("Surface Audio Mapping")]
    [SerializeField] private SurfaceAudioConfig _surfaceAudioConfig;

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

    public SurfaceType GetSurfaceType(Collider surfaceCollider, PhysicsMaterial physMat)
    {
        if (_surfaceAudioConfig == null)
        {
            return SurfaceType.Default;
        }

        if (_surfaceAudioConfig.TryGetSurfaceByPhysics(physMat, out SurfaceType byPhysics))
        {
            return byPhysics;
        }

        if (surfaceCollider == null)
        {
            return SurfaceType.Default;
        }

        if (physMat == null && _surfaceAudioConfig.TryGetSurfaceByPhysics(surfaceCollider.sharedMaterial, out SurfaceType byColliderPhysics))
        {
            return byColliderPhysics;
        }

        Renderer surfaceRenderer = surfaceCollider.GetComponent<Renderer>();
        if (surfaceRenderer == null)
        {
            surfaceRenderer = surfaceCollider.GetComponentInChildren<Renderer>();
        }

        if (surfaceRenderer != null)
        {
            _materialBuffer.Clear();
            surfaceRenderer.GetSharedMaterials(_materialBuffer);

            for (int m = 0; m < _materialBuffer.Count; m++)
            {
                if (_surfaceAudioConfig.TryGetSurfaceByMaterial(_materialBuffer[m], out SurfaceType byMaterial))
                {
                    return byMaterial;
                }
            }
        }

        return SurfaceType.Default;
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
