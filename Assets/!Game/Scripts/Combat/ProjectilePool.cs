using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct ProjectilePrewarmEntry
{
    [SerializeField] private Projectile _prefab;
    [SerializeField] private int _count;

    public Projectile Prefab => _prefab;
    public int Count => _count;
}

public class ProjectilePool : MonoBehaviour
{
    [Header("Pool Setup")]
    [SerializeField] private ProjectilePrewarmEntry[] _prewarmEntries;

    private readonly Dictionary<Projectile, Stack<Projectile>> _pools = new Dictionary<Projectile, Stack<Projectile>>();

    private void Awake()
    {
        for (int i = 0; i < _prewarmEntries.Length; i++)
        {
            ProjectilePrewarmEntry entry = _prewarmEntries[i];
            Prewarm(entry.Prefab, entry.Count);
        }
    }

    public Projectile Get(Projectile prefab, Vector3 position, Quaternion rotation)
    {
        Stack<Projectile> stack = GetOrCreateStack(prefab);
        Projectile instance;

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

    public void Return(Projectile prefab, Projectile instance)
    {
        instance.gameObject.SetActive(false);
        Stack<Projectile> stack = GetOrCreateStack(prefab);
        stack.Push(instance);
    }

    private void Prewarm(Projectile prefab, int count)
    {
        Stack<Projectile> stack = GetOrCreateStack(prefab);
        for (int i = 0; i < count; i++)
        {
            Projectile instance = CreateInstance(prefab, Vector3.zero, Quaternion.identity);
            instance.gameObject.SetActive(false);
            stack.Push(instance);
        }
    }

    private Stack<Projectile> GetOrCreateStack(Projectile prefab)
    {
        if (!_pools.TryGetValue(prefab, out Stack<Projectile> stack))
        {
            stack = new Stack<Projectile>(16);
            _pools.Add(prefab, stack);
        }

        return stack;
    }

    private Projectile CreateInstance(Projectile prefab, Vector3 position, Quaternion rotation)
    {
        Projectile instance = Instantiate(prefab, position, rotation);
        instance.InitializePool(this, prefab);
        return instance;
    }
}
