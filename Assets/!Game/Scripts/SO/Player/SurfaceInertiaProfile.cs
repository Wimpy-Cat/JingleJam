using UnityEngine;
using UnityEngine.Rendering;

[CreateAssetMenu(fileName = "data_surface_inertia_profile", menuName = "Data/Player/Surface Inertia Profile")]
public class SurfaceInertiaProfile : ScriptableObject
{
    [Header("Surface Link")]
    [SerializeField] private PhysicsMaterial _physicsMaterial;

    [Header("Interia Multipliers / Values")]
    [Tooltip("Усоркнеи на этой поверхности (ед/с^2). Меньше = более вязкий или скользкий разгон.")]
    [SerializeField] private float _groundAcceleration = 75f;
    [Tooltip("Торможение без ввода (ед/с^2). Меньше = дольше скользит по инерции (например, лёд).")]
    [SerializeField] private float _groundDeceleration = 45f;
    [Tooltip("Потеря скорости во время слайда (ед/с^2)")]
    [SerializeField] private float _sideDeceleration = 8f;
    [Tooltip("Множитель иаксимальной скорости бега на этой поверхности")]
    [SerializeField] private float _maxSpeedMultiplier = 1f;

    public PhysicsMaterial PhysicsMaterial => _physicsMaterial;
    public float GroundAcceleration => _groundAcceleration;
    public float GroundDeceleration => _groundDeceleration;
    public float SideDeceleration => _sideDeceleration;
    public float MaxSpeedMultiplier => _maxSpeedMultiplier;
}
