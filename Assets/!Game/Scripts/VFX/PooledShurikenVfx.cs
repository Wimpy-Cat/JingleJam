using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class PooledShurikenVfx : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ParticleSystem _particleSystem;

    private ShurikenVfxPool _pool;
    private PooledShurikenVfx _sourcePrefab;

    private void Awake()
    {
        ParticleSystem.MainModule main = _particleSystem.main;
        main.stopAction = ParticleSystemStopAction.Callback;
    }

    private void OnParticleSystemStopped()
    {
        if (_pool != null)
        {
            _pool.Return(_sourcePrefab, this);
        }
    }

    public void InitializePool(ShurikenVfxPool pool, PooledShurikenVfx sourcePrefab)
    {
        _pool = pool;
        _sourcePrefab = sourcePrefab;
    }

    public void Play()
    {
        _particleSystem.Clear(true);
        _particleSystem.Play(true);
    }

    public void PlayBulletMesh(Vector3 velocity, float lifetime)
    {
        _particleSystem.Clear(true);

        ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams();
        emitParams.position = transform.position;
        emitParams.velocity = velocity;
        emitParams.startLifetime = lifetime;
        emitParams.applyShapeToPosition = false;

        if (velocity.sqrMagnitude > 0.0001f)
        {
            Quaternion meshRotation = Quaternion.LookRotation(velocity) * Quaternion.Euler(90f, 0f, 0f);
            emitParams.rotation3D = meshRotation.eulerAngles;
        }

        _particleSystem.Emit(emitParams, 1);
        _particleSystem.Play(true);
    }
}
