using System.Collections.Generic;
using UnityEngine;

public class minigameSpawner : MonoBehaviour
{
    public float startInterval = 1f;

    [SerializeField] private GameObject[] prefabs;
    [SerializeField] private Vector2 xRange = new Vector2(-4f, 4f);

    private const float minInterval = 0.1f;
    private const float rampDuration = 90f;
    private const int maxObjects = 100;

    private readonly List<GameObject> _spawned = new List<GameObject>();
    private float _startTime;
    private float _nextSpawn;

    private void Start()
    {
        if (startInterval < minInterval) startInterval = minInterval;

        _startTime = Time.time;
        _nextSpawn = Time.time + startInterval;
    }

    //Spawn timing
    private void Update()
    {
        if (Time.time < _nextSpawn) return;

        float t = Mathf.Clamp01((Time.time - _startTime) / rampDuration);
        _nextSpawn = Time.time + Mathf.Lerp(startInterval, minInterval, t);
        Spawn();
    }

    //Spawning
    public bool Spawn()
    {
        _spawned.RemoveAll(o => o == null);
        if (_spawned.Count >= maxObjects) return false;

        GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];

        Vector3 position = transform.position;
        position.x += Random.Range(xRange.x, xRange.y);

        //Child keeps it in this scene
        GameObject newObject = Instantiate(prefab, position, prefab.transform.rotation, transform);
        _spawned.Add(newObject);
        Destroy(newObject, 3);
        return true;
    }
}