using System;
using UnityEngine;

public enum SurfaceType
{
    Default,
    Snow,
    Ice,
    Wood,
    Stone,
    Metal
}

[Serializable]
public struct SurfacePhysicsMapping
{
    [SerializeField] private PhysicsMaterial _physicsMaterial;
    [SerializeField] private SurfaceType _surfaceType;

    public PhysicsMaterial PhysicsMaterial => _physicsMaterial;
    public SurfaceType SurfaceType => _surfaceType;
}

[Serializable]
public struct SurfaceRenderMapping
{
    [SerializeField] private Material _renderMaterial;
    [SerializeField] private SurfaceType _surfaceType;

    public Material RenderMaterial => _renderMaterial;
    public SurfaceType SurfaceType => _surfaceType;
}

[Serializable]
public struct SurfaceSoundSet
{
    [SerializeField] private SurfaceType _surfaceType;
    [SerializeField] private AudioClip[] _footstepClips;
    [SerializeField] private AudioClip[] _jumpClips;
    [SerializeField] private AudioClip[] _landClips;
    [SerializeField] private AudioClip _slideLoopClip;
    [SerializeField] private AudioClip[] _wallBounceClips;

    public SurfaceType SurfaceType => _surfaceType;
    public AudioClip[] FootstepClips => _footstepClips;
    public AudioClip[] JumpClips => _jumpClips;
    public AudioClip[] LandClips => _landClips;
    public AudioClip SlideLoopClip => _slideLoopClip;
    public AudioClip[] WallBounceClips => _wallBounceClips;
}

[CreateAssetMenu(fileName = "data_audio_surfaces", menuName = "Data/Audio/Surface Audio Config")]
public class SurfaceAudioConfig : ScriptableObject
{
    [Header("Mappings")]
    [SerializeField] private SurfacePhysicsMapping[] _physicsMappings;
    [SerializeField] private SurfaceRenderMapping[] _renderMappings;

    [Header("Sound Sets")]
    [SerializeField] private SurfaceSoundSet[] _soundSets;

    public bool TryGetSurfaceByPhysics(PhysicsMaterial physMat, out SurfaceType surfaceType)
    {
        if (physMat != null && _physicsMappings != null)
        {
            for (int i = 0; i < _physicsMappings.Length; i++)
            {
                if (_physicsMappings[i].PhysicsMaterial == physMat)
                {
                    surfaceType = _physicsMappings[i].SurfaceType;
                    return true;
                }
            }
        }

        surfaceType = SurfaceType.Default;
        return false;
    }

    public bool TryGetSurfaceByMaterial(Material renderMat, out SurfaceType surfaceType)
    {
        if (renderMat != null && _renderMappings != null)
        {
            for (int i = 0; i < _renderMappings.Length; i++)
            {
                if (_renderMappings[i].RenderMaterial == renderMat)
                {
                    surfaceType = _renderMappings[i].SurfaceType;
                    return true;
                }
            }
        }

        surfaceType = SurfaceType.Default;
        return false;
    }

    public bool TryGetSoundSet(SurfaceType surfaceType, out SurfaceSoundSet soundSet)
    {
        if (_soundSets != null)
        {
            for (int i = 0; i < _soundSets.Length; i++)
            {
                if (_soundSets[i].SurfaceType == surfaceType)
                {
                    soundSet = _soundSets[i];
                    return true;
                }
            }

            for (int i = 0; i < _soundSets.Length; i++)
            {
                if (_soundSets[i].SurfaceType == SurfaceType.Default)
                {
                    soundSet = _soundSets[i];
                    return true;
                }
            }
        }

        soundSet = default;
        return false;
    }
}
