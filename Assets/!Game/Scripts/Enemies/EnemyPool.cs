using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct EnemyPrewarmEntry
{
    [SerializeField] private EnemyBase _prefab;
    [SerializeField] private int _count;

    public EnemyBase Prefab => _prefab;
    public int Count => _count;
}

public class EnemyPool : MonoBehaviour
{
    [Header("Pool Setup")]
    [SerializeField] private EnemyPrewarmEntry[] _prewarmEntries;
    [SerializeField] private Transform _poolContainer;

    private readonly Dictionary<EnemyBase, Stack<EnemyBase>> _pools = new Dictionary<EnemyBase, Stack<EnemyBase>>();

    private void Awake()
    {
        for (int i = 0; i < _prewarmEntries.Length; i++)
        {
            EnemyPrewarmEntry entry = _prewarmEntries[i];
            Prewarm(entry.Prefab, entry.Count);
        }
    }

    public EnemyBase Get(
        EnemyBase prefab,
        Vector3 position,
        Quaternion rotation,
        Transform target,
        float healthMultiplier,
        float speedMultiplier,
        float damageMultiplier)
    {
        Stack<EnemyBase> stack = GetOrCreateStack(prefab);
        EnemyBase instance;

        if (stack.Count > 0)
        {
            instance = stack.Pop();
            instance.transform.SetPositionAndRotation(position, rotation);
        }
        else
        {
            instance = CreateInstance(prefab, position, rotation);
        }

        instance.PrepareForSpawn(target, healthMultiplier, speedMultiplier, damageMultiplier);
        instance.gameObject.SetActive(true);
        instance.HandleSpawned(position);
        return instance;
    }

    public void Return(EnemyBase prefab, EnemyBase instance)
    {
        instance.gameObject.SetActive(false);
        Stack<EnemyBase> stack = GetOrCreateStack(prefab);
        stack.Push(instance);
    }

    private void Prewarm(EnemyBase prefab, int count)
    {
        Stack<EnemyBase> stack = GetOrCreateStack(prefab);
        for (int i = 0; i < count; i++)
        {
            EnemyBase instance = CreateInstance(prefab, Vector3.zero, Quaternion.identity);
            instance.gameObject.SetActive(false);
            stack.Push(instance);
        }
    }

    private Stack<EnemyBase> GetOrCreateStack(EnemyBase prefab)
    {
        if (!_pools.TryGetValue(prefab, out Stack<EnemyBase> stack))
        {
            stack = new Stack<EnemyBase>(16);
            _pools.Add(prefab, stack);
        }

        return stack;
    }

    private EnemyBase CreateInstance(EnemyBase prefab, Vector3 position, Quaternion rotation)
    {
        EnemyBase instance = Instantiate(prefab, position, rotation, _poolContainer);
        instance.AssignPool(this, prefab);
        return instance;
    }
}
