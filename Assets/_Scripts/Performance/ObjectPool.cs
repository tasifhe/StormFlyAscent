using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Generic zero-allocation Object Pooling System for mobile optimization.
/// Prevents GC spikes from Instantiate/Destroy and WaitForSeconds coroutine allocations.
/// </summary>
public class ObjectPool : MonoBehaviour
{
    public static ObjectPool Instance { get; private set; }

    private struct TimedReturn
    {
        public GameObject obj;
        public float returnTime;
    }

    [Header("Pool Settings")]
    [SerializeField] private int defaultPoolSize = 20;
    [SerializeField] private bool allowPoolExpansion = true;
    [SerializeField] private Transform poolParent;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = false;

    private readonly Dictionary<string, Queue<GameObject>> pools = new Dictionary<string, Queue<GameObject>>();
    private readonly Dictionary<string, GameObject> prefabLookup = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, Vector3> prefabScaleLookup = new Dictionary<string, Vector3>();
    private readonly Dictionary<GameObject, string> activeLookup = new Dictionary<GameObject, string>();
    private readonly List<TimedReturn> timedReturns = new List<TimedReturn>(32);
    private readonly List<GameObject> staleActiveScratch = new List<GameObject>(32);

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            if (poolParent == null)
            {
                poolParent = new GameObject("PooledObjects").transform;
                poolParent.SetParent(transform);
            }

            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            Instance = null;
        }
    }

    private void Update()
    {
        int count = timedReturns.Count;
        if (count == 0)
            return;

        float now = Time.time;
        for (int i = count - 1; i >= 0; i--)
        {
            TimedReturn entry = timedReturns[i];
            if (entry.obj == null)
            {
                timedReturns.RemoveAt(i);
                continue;
            }

            if (now >= entry.returnTime)
            {
                timedReturns.RemoveAt(i);
                Return(entry.obj);
            }
        }
    }

    private void OnSceneUnloaded(Scene scene)
    {
        staleActiveScratch.Clear();
        foreach (var kvp in activeLookup)
        {
            if (kvp.Key == null)
                staleActiveScratch.Add(kvp.Key);
        }
        for (int i = 0; i < staleActiveScratch.Count; i++)
        {
            activeLookup.Remove(staleActiveScratch[i]);
        }
        staleActiveScratch.Clear();

        for (int i = timedReturns.Count - 1; i >= 0; i--)
        {
            if (timedReturns[i].obj == null)
                timedReturns.RemoveAt(i);
        }

        foreach (var kvp in pools)
        {
            int count = kvp.Value.Count;
            for (int i = 0; i < count; i++)
            {
                GameObject item = kvp.Value.Dequeue();
                if (item != null)
                    kvp.Value.Enqueue(item);
            }
        }
    }

    public void WarmPool(GameObject prefab)
    {
        WarmPool(prefab, defaultPoolSize);
    }

    public void WarmPool(GameObject prefab, int count)
    {
        if (prefab == null)
        {
            Debug.LogError("[ObjectPool] Cannot warm pool with null prefab!");
            return;
        }

        string key = prefab.name;

        if (!pools.ContainsKey(key))
        {
            pools[key] = new Queue<GameObject>();
            prefabLookup[key] = prefab;
            prefabScaleLookup[key] = prefab.transform.localScale;
        }

        for (int i = 0; i < count; i++)
        {
            GameObject obj = CreateNewObject(prefab, key);
            obj.SetActive(false);
            pools[key].Enqueue(obj);
        }

        if (showDebugLogs)
        {
            Debug.Log($"[ObjectPool] Warmed pool '{key}' with {count} objects");
        }
    }

    public GameObject Get(GameObject prefab)
    {
        return Get(prefab, Vector3.zero, Quaternion.identity);
    }

    public GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null)
        {
            Debug.LogError("[ObjectPool] Cannot get null prefab!");
            return null;
        }

        string key = prefab.name;

        if (!pools.ContainsKey(key))
        {
            pools[key] = new Queue<GameObject>();
            prefabLookup[key] = prefab;
            prefabScaleLookup[key] = prefab.transform.localScale;

            if (showDebugLogs)
            {
                Debug.Log($"[ObjectPool] Created new pool for '{key}'");
            }
        }

        GameObject obj = null;

        while (pools[key].Count > 0 && obj == null)
        {
            obj = pools[key].Dequeue();
        }

        if (obj == null)
        {
            if (allowPoolExpansion)
            {
                obj = CreateNewObject(prefab, key);
                if (showDebugLogs)
                {
                    Debug.Log($"[ObjectPool] Pool '{key}' expanded (created new object)");
                }
            }
            else
            {
                Debug.LogWarning($"[ObjectPool] Pool '{key}' is empty and expansion is disabled!");
                return null;
            }
        }

        // Restore original prefab scale so per-use scaling never compounds across reuses
        if (prefabScaleLookup.TryGetValue(key, out Vector3 baseScale))
            obj.transform.localScale = baseScale;

        obj.transform.position = position;
        obj.transform.rotation = rotation;
        obj.SetActive(true);

        activeLookup[obj] = key;

        return obj;
    }

    public void Return(GameObject obj)
    {
        if (obj == null)
            return;

        for (int i = timedReturns.Count - 1; i >= 0; i--)
        {
            if (timedReturns[i].obj == obj)
                timedReturns.RemoveAt(i);
        }

        if (!activeLookup.ContainsKey(obj))
        {
            Debug.LogWarning($"[ObjectPool] Object '{obj.name}' was not taken from pool!");
            Destroy(obj);
            return;
        }

        string key = activeLookup[obj];
        activeLookup.Remove(obj);

        obj.SetActive(false);
        if (poolParent != null)
            obj.transform.SetParent(poolParent);

        if (prefabScaleLookup.TryGetValue(key, out Vector3 baseScale))
            obj.transform.localScale = baseScale;

        pools[key].Enqueue(obj);
    }

    /// <summary>
    /// Schedule zero-allocation return to pool after delay seconds.
    /// </summary>
    public void ReturnAfterDelay(GameObject obj, float delay)
    {
        if (obj == null) return;
        timedReturns.Add(new TimedReturn
        {
            obj = obj,
            returnTime = Time.time + Mathf.Max(0f, delay)
        });
    }

    public void ClearPool(string poolKey)
    {
        if (pools.ContainsKey(poolKey))
        {
            while (pools[poolKey].Count > 0)
            {
                GameObject obj = pools[poolKey].Dequeue();
                if (obj != null)
                    Destroy(obj);
            }

            pools.Remove(poolKey);
            prefabLookup.Remove(poolKey);
            prefabScaleLookup.Remove(poolKey);

            if (showDebugLogs)
                Debug.Log($"[ObjectPool] Cleared pool '{poolKey}'");
        }
    }

    public void ClearAllPools()
    {
        foreach (var poolKey in pools.Keys)
        {
            while (pools[poolKey].Count > 0)
            {
                GameObject obj = pools[poolKey].Dequeue();
                if (obj != null)
                    Destroy(obj);
            }
        }

        pools.Clear();
        prefabLookup.Clear();
        prefabScaleLookup.Clear();
        activeLookup.Clear();
        timedReturns.Clear();

        if (showDebugLogs)
            Debug.Log("[ObjectPool] Cleared all pools");
    }

    public void PrintPoolStats()
    {
        Debug.Log("=== OBJECT POOL STATS ===");
        foreach (var kvp in pools)
        {
            Debug.Log($"Pool '{kvp.Key}': {kvp.Value.Count} available objects");
        }
        Debug.Log($"Total Active Objects: {activeLookup.Count}");
        Debug.Log("========================");
    }

    private GameObject CreateNewObject(GameObject prefab, string key)
    {
        GameObject obj = Instantiate(prefab, poolParent);
        obj.name = key;
        return obj;
    }
}
