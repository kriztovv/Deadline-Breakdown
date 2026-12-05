using System.Collections.Generic;
using UnityEngine;

public class PillEaters : RoomAction
{
    [SerializeField] private PillEaterActionEntity entityPrefab;
    [SerializeField] private Explosive explosivePrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField, Range(0f, 1f)] private float explosiveChance;
    [SerializeField] private int maxExplosivesArmed = 3;

    [SerializeField] private Vector2 durationRange = new Vector2(20f, 40f);
    [SerializeField] private bool waitForEntitiesToClear = true;

    [SerializeField] private float firstSpawnDelay = 1f;
    [SerializeField] private Vector2 spawnIntervalRange = new Vector2(3f, 8f);
    [SerializeField] private int maxAlive = 3;
    [SerializeField] private int maxTotal = 0;
    [SerializeField] private float launchSpeed = 3f;
    [SerializeField] private float launchUp = 2f;
    [SerializeField] private float speedMultiplier = 1f;

    private readonly List<PillEaterActionEntity> _entities = new List<PillEaterActionEntity>();
    private readonly List<Explosive> _explosives = new List<Explosive>();

    private bool _spawning;
    private float _timeLeft;
    private float _spawnTimer;
    private int _spawnedCount;

    //Action
    public override bool CanTrigger()
    {
        if (!base.CanTrigger()) return false;

        bool entities = entityPrefab != null && PillCount() > 0;
        bool explosives = explosivePrefab != null && explosiveChance > 0f;
        return entities || explosives;
    }

    protected override void OnBegin()
    {
        _spawning = true;
        _timeLeft = Random.Range(durationRange.x, durationRange.y);
        _spawnTimer = firstSpawnDelay;
        _spawnedCount = 0;
        _entities.Clear();
        _explosives.Clear();
    }

    protected override void OnEnd()
    {
        _spawning = false;
    }

    private void Update()
    {
        if (!IsActive) return;

        _entities.RemoveAll(e => e == null);
        _explosives.RemoveAll(b => b == null);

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

    //Spawning
    private void TrySpawn()
    {
        if (maxTotal > 0 && _spawnedCount >= maxTotal)
        {
            _spawning = false;
            return;
        }

        //If the picked kind can't spawn now, the spawn is skipped
        bool explosive = Random.value < explosiveChance;
        if (explosive)
        {
            if (explosivePrefab == null) return;
            if (maxExplosivesArmed > 0 && ArmedExplosives() >= maxExplosivesArmed) return;
        }
        else if (entityPrefab == null || _entities.Count >= maxAlive || PillCount() == 0) return;

        Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];
        Vector3 forward = Vector3.ProjectOnPlane(point.forward, Vector3.up).normalized;
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
        Vector3 launch = forward * launchSpeed + Vector3.up * launchUp;

        if (explosive)
        {
            Explosive bomb = Instantiate(explosivePrefab, point.position, rotation);
            bomb.GetComponent<Rigidbody>().linearVelocity = launch;
            _explosives.Add(bomb);
        }
        else
        {
            PillEaterActionEntity entity = Instantiate(entityPrefab, point.position, rotation);
            entity.Spawn(launch, speedMultiplier);
            _entities.Add(entity);
        }

        _spawnedCount++;
    }

    private int ArmedExplosives()
    {
        int count = 0;
        foreach (Explosive bomb in _explosives)
            if (bomb.IsActive) count++;
        return count;
    }

    private static int PillCount() => FindObjectsByType<Pill>(FindObjectsSortMode.None).Length;
}