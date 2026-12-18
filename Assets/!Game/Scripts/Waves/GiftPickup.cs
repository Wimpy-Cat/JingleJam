using System;
using UnityEngine;

public class GiftPickup : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private Transform _visualTransform;
    [SerializeField] private float _rotateSpeed = 90f;
    [SerializeField] private float _bobAmplitude = 0.2f;
    [SerializeField] private float _bobFrequency = 2.5f;

    public event Action<GiftPickup> Collected;

    private Vector3 _visualBaseLocalPos;

    private void Awake()
    {
        _visualBaseLocalPos = _visualTransform.localPosition;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        _visualTransform.Rotate(Vector3.up, _rotateSpeed * deltaTime, Space.Self);

        Vector3 localPos = _visualBaseLocalPos;
        localPos.y += Mathf.Sin(Time.time * _bobFrequency) * _bobAmplitude;
        _visualTransform.localPosition = localPos;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out PlayerGiftWallet wallet))
        {
            return;
        }

        wallet.AddGift(1);
        gameObject.SetActive(false);
        Collected?.Invoke(this);
    }
}
