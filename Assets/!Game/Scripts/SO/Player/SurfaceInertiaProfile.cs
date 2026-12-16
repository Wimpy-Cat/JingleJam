using UnityEngine;

[CreateAssetMenu(fileName = "data_surface_inertia_profile", menuName = "Data/Player/Surface Inertia Profile")]
public class SurfaceInertiaProfile : ScriptableObject
{
    [Header("Surface Link")]
    [SerializeField] private PhysicsMaterial _physicsMaterial;

    [Header("Inertia Multipliers / Values")]
    [Tooltip("Ускорение на этой поверхности (ед/с^2). Меньше = более вязкий или скользкий разгон.")]
    [SerializeField] private float _groundAcceleration = 75f;
    [Tooltip("Торможение без ввода (ед/с^2). Меньше = дольше скользит по инерции (например, лёд).")]
    [SerializeField] private float _groundDeceleration = 45f;
    [Tooltip("Потеря скорости во время слайда (ед/с^2).")]
    [SerializeField] private float _slideDeceleration = 8f;
    [Tooltip("Множитель максимальной скорости бега на этой поверхности.")]
    [SerializeField] private float _maxSpeedMultiplier = 1f;

    public PhysicsMaterial PhysicsMaterial => _physicsMaterial;
    public float GroundAcceleration => _groundAcceleration;
    public float GroundDeceleration => _groundDeceleration;
    public float SlideDeceleration => _slideDeceleration;
    public float MaxSpeedMultiplier => _maxSpeedMultiplier;
}
