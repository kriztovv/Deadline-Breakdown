using System.Collections.Generic;
using UnityEngine;

public class PillSpawnPoints : MonoBehaviour
{
    [SerializeField] private string spawnPointName = "pillBottleSpawn";

    private readonly List<Transform> _points = new List<Transform>();

    private void OnEnable()
    {
        _points.Clear();
        foreach (Transform child in transform)
        {
            Transform point = child.Find(spawnPointName);
            if (point != null)
            {
                _points.Add(point);
            }
        }
        Register();
    }

    private void Start()
    {
        Register();   // in case the spawner wasn't ready yet during OnEnable
    } 

    private void OnDisable()
    {
        if (PillSpawner.Instance != null) PillSpawner.Instance.Unregister(_points);
    }

    private void Register()
    {
        if (PillSpawner.Instance != null) PillSpawner.Instance.Register(_points);
    }
}
