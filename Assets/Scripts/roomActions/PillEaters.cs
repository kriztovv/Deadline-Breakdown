using System.Collections.Generic;
using UnityEngine;

// The event: entities spawn for a random amount of time. Add it to the RoomActionManager's Actions list like DoorKnockAction.
// Leave the base Time Limit at 0: the manager would call Fail() (game over) when it runs out, and this event manages its own duration.
public class PillEaters : RoomAction
{
    [Header("Entities")]
    [SerializeField] private PillEaterActionEntity entityPrefab;
    [SerializeField] private Transform[] spawnPoints;   // they appear here, launched along each point's forward direction

    [Header("Duration")]
    [SerializeField] private Vector2 durationRange = new Vector2(20f, 40f);   // how long entities keep spawning
    [SerializeField] private bool waitForEntitiesToClear = true;              // after that, the event ends only once all of them are gone

    [Header("Spawning")]
    [SerializeField] private float firstSpawnDelay = 1f;
    [SerializeField] private Vector2 spawnIntervalRange = new Vector2(3f, 8f);   // seconds between spawns
    [SerializeField] private int maxAlive = 3;           // at the same time
    [SerializeField] private int maxTotal = 0;           // in one event, 0 = no limit
    [SerializeField] private float launchSpeed = 3f;     // along the spawn point's forward direction
    [SerializeField] private float launchUp = 2f;
    [SerializeField] private float speedMultiplier = 1f; // scales the entities' walking speed

    private readonly List<PillEaterActionEntity> _entities = new List<PillEaterActionEntity>();
    private bool _spawning;
    private float _timeLeft;
    private float _spawnTimer;
    private int _spawnedCount;

    // The manager skips the event when there's nothing for the entities to eat
    public override bool CanTrigger()
    {
        return base.CanTrigger() && entityPrefab != null && RandomSpawnPoint() != null && PillCount() > 0;
    }

    protected override void OnBegin()
    {
        _spawning = true;
        _timeLeft = Random.Range(durationRange.x, durationRange.y);
        _spawnTimer = firstSpawnDelay;
        _spawnedCount = 0;
        _entities.Clear();
    }

    protected override void OnEnd()
    {
        _spawning = false;
    }

    private void Update()
    {
        if (!IsActive) return;

        _entities.RemoveAll(e => e == null);

        if (_spawning)
        {
            _timeLeft -= Time.deltaTime;
            if (_timeLeft <= 0f) _spawning = false;
        }

        if (_spawning)
        {
            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                TrySpawn();
                _spawnTimer = Random.Range(spawnIntervalRange.x, spawnIntervalRange.y);
            }
        }
        else if (!waitForEntitiesToClear || _entities.Count == 0)
        {
            Complete();
        }
    }

    private void TrySpawn()
    {
        if (!_spawning) return;
        if (maxTotal > 0 && _spawnedCount >= maxTotal) { _spawning = false; return; }   // that was the last one
        if (_entities.Count >= maxAlive) return;
        if (PillCount() == 0) return;   // nothing to eat, nothing spawns

        Transform point = RandomSpawnPoint();
        if (point == null) return;

        // upright, facing the way the spawn point faces
        Vector3 forward = Vector3.ProjectOnPlane(point.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();

        PillEaterActionEntity e = Instantiate(entityPrefab, point.position, Quaternion.LookRotation(forward, Vector3.up));
        e.Spawn(forward * launchSpeed + Vector3.up * launchUp, speedMultiplier);

        _entities.Add(e);
        _spawnedCount++;
    }

    private Transform RandomSpawnPoint()
    {
        if (spawnPoints == null || spawnPoints.Length == 0) return null;

        for (int i = 0; i < 10; i++)
        {
            Transform p = spawnPoints[Random.Range(0, spawnPoints.Length)];
            if (p != null) return p;
        }
        return null;
    }

    private static int PillCount()
    {
        return FindObjectsByType<Pill>(FindObjectsSortMode.None).Length;
    }
}