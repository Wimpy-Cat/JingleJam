using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerSlideKnockdown : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MovementConfig _config;
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private PlayerSlider _slider;

    public event Action<Vector3, Vector3> EnemyKnockedDown;

    private readonly Collider[] _colliderBuffer = new Collider[16];
    private readonly HashSet<EnemyBase> _hitEnemies = new HashSet<EnemyBase>();

    private void OnEnable()
    {
        _slider.SlideStateChanged += HandleSlideStateChanged;
    }

    private void Update()
    {
        if (!_slider.IsSliding)
        {
            return;
        }

        float horizontalSpeed = _playerMovement.HorizontalSpeed;
        if (horizontalSpeed < _config.SlideKnockdownMinSpeed)
        {
            return;
        }

        Vector3 slideVelocity = _playerMovement.HorizontalVelocity;
        Vector3 slideDirection = slideVelocity.sqrMagnitude > 0.01f ? slideVelocity.normalized : transform.forward;
        Vector3 sphereCenter = transform.position + slideDirection * _config.SlideKnockdownForwardOffset;

        int hitCount = Physics.OverlapSphereNonAlloc(
            sphereCenter,
            _config.SlideKnockdownRadius,
            _colliderBuffer,
            _config.SlideKnockdownEnemyMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = _colliderBuffer[i];
            EnemyBase enemy = hitCollider.GetComponentInParent<EnemyBase>();
            if (enemy == null || !_hitEnemies.Add(enemy))
            {
                continue;
            }

            Vector3 knockDirection = enemy.transform.position - transform.position;
            knockDirection.y = 0f;
            if (knockDirection.sqrMagnitude < 0.01f)
            {
                knockDirection = slideDirection;
            }
            else
            {
                knockDirection = (knockDirection.normalized + slideDirection).normalized;
            }

            Vector3 impulse = knockDirection * _config.SlideKnockdownImpulse + Vector3.up * _config.SlideKnockdownUpImpulse;
            if (enemy.ApplyKnockdown(impulse, _config.SlideKnockdownDuration))
            {
                Vector3 impactPoint = Vector3.Lerp(transform.position, enemy.transform.position, 0.6f) + Vector3.up * 0.75f;
                EnemyKnockedDown?.Invoke(impactPoint, knockDirection);
            }
        }
    }

    private void OnDisable()
    {
        _slider.SlideStateChanged -= HandleSlideStateChanged;
        _hitEnemies.Clear();
    }

    private void HandleSlideStateChanged(bool isSliding)
    {
        _hitEnemies.Clear();
    }
}
