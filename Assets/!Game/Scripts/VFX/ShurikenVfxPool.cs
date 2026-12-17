using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct ShurikenVfxPrewarmEntry
{
    [SerializeField] private PooledShurikenVfx _prefab;
    [SerializeField] private int _count;

    public PooledShurikenVfx Prefab => _prefab;
    public int Count => _count;
}

public class ShurikenVfxPool : MonoBehaviour
{
    [Header("Pool Setup")]
    [SerializeField] private ShurikenVfxPrewarmEntry[] _prewarmEntries;

    private readonly Dictionary<PooledShurikenVfx, Stack<PooledShurikenVfx>> _pools =
        new Dictionary<PooledShurikenVfx, Stack<PooledShurikenVfx>>();

    private void Awake()
    {
        for (int i = 0; i < _prewarmEntries.Length; i++)
        {
            ShurikenVfxPrewarmEntry entry = _prewarmEntries[i];
            Prewarm(entry.Prefab, entry.Count);
        }
    }

    public PooledShurikenVfx Get(PooledShurikenVfx prefab, Vector3 position, Quaternion rotation)
    {
        Stack<PooledShurikenVfx> stack = GetOrCreateStack(prefab);
        PooledShurikenVfx instance;

        if (stack.Count > 0)
        {
            instance = stack.Pop();
            instance.transform.SetPositionAndRotation(position, rotation);
        }
        else
        {
            instance = CreateInstance(prefab, position, rotation);
        }

        instance.gameObject.SetActive(true);
        return instance;
    }

    public void Return(PooledShurikenVfx prefab, PooledShurikenVfx instance)
    {
        instance.gameObject.SetActive(false);
        Stack<PooledShurikenVfx> stack = GetOrCreateStack(prefab);
        stack.Push(instance);
    }

    private void Prewarm(PooledShurikenVfx prefab, int count)
    {
        Stack<PooledShurikenVfx> stack = GetOrCreateStack(prefab);
        for (int i = 0; i < count; i++)
        {
            PooledShurikenVfx instance = CreateInstance(prefab, Vector3.zero, Quaternion.identity);
            instance.gameObject.SetActive(false);
            stack.Push(instance);
        }
    }

    private Stack<PooledShurikenVfx> GetOrCreateStack(PooledShurikenVfx prefab)
    {
        if (!_pools.TryGetValue(prefab, out Stack<PooledShurikenVfx> stack))
        {
            stack = new Stack<PooledShurikenVfx>(16);
            _pools.Add(prefab, stack);
        }

        return stack;
    }

    private PooledShurikenVfx CreateInstance(PooledShurikenVfx prefab, Vector3 position, Quaternion rotation)
    {
        PooledShurikenVfx instance = Instantiate(prefab, position, rotation);
        instance.InitializePool(this, prefab);
        return instance;
    }
}
