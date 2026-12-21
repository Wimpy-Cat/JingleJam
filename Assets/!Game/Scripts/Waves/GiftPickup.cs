using System;
using System.Collections.Generic;
using UnityEngine;

public class GiftPickup : MonoBehaviour
{
    private static readonly List<GiftPickup> ActiveGifts = new List<GiftPickup>(8);

    [Header("Visual")]
    [SerializeField] private Transform _visualTransform;
    [SerializeField] private float _rotateSpeed = 90f;
    [SerializeField] private float _bobAmplitude = 0.2f;
    [SerializeField] private float _bobFrequency = 2.5f;

    public event Action<GiftPickup> Collected;

    public static IReadOnlyList<GiftPickup> Active => ActiveGifts;

    private Vector3 _visualBaseLocalPos;

    private void Awake()
    {
        _visualBaseLocalPos = _visualTransform.localPosition;
    }

    private void OnEnable()
    {
        if (!ActiveGifts.Contains(this))
        {
            ActiveGifts.Add(this);
        }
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

    private void OnDisable()
    {
        ActiveGifts.Remove(this);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticRegistry()
    {
        ActiveGifts.Clear();
    }
}
