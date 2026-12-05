using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BoardedDoor : MonoBehaviour
{
    [SerializeField] private GameObject[] ghostPlaces;
    [SerializeField] private int startPlanks = 3;
    [SerializeField] private Transform plankParent;

    [SerializeField] private GameObject mountedPlankPrefab;
    [SerializeField] private GameObject loosePlankPrefab;
    [SerializeField] private GameObject halfPlankPrefab;
    [SerializeField] private GameObject[] plankSpawnPoints;

    [SerializeField] private float firstBangDelay = 20f;
    [SerializeField] private Vector2 bangIntervalRange = new Vector2(25f, 50f);

    [SerializeField] private Transform launchPoint;
    [SerializeField] private Vector2 halfSpeed = new Vector2(2.5f, 4f);
    [SerializeField, Range(0f, 2f)] private float halfUpward = 0.5f;
    [SerializeField, Range(0f, 2f)] private float halfSideways = 0.7f;
    [SerializeField] private float halfSpin = 6f;
    [SerializeField] private float halfOffset = 0.2f;
    [SerializeField] private float debrisLifetime = 15f;

    [SerializeField] private BoardedDoorAction action;

    [SerializeField] private AudioClip bangSound;
    [SerializeField, Range(0f, 1f)] private float bangSoundVolume = 1f;
    [SerializeField] private AudioClip placeSound;
    [SerializeField, Range(0f, 1f)] private float placeSoundVolume = 1f;

    private bool[] _filled;
    private GameObject[] _mounted;
    private readonly List<int> _candidates = new List<int>();
    private PickupController _pickup;

    private bool _wasRunning;
    private bool _ranBefore;
    private float _bangTimer;

    public int PlanksOnDoor
    {
        get
        {
            int count = 0;
            foreach (bool filled in _filled)
                if (filled) count++;
            return count;
        }
    }

    //Setup
    private void Awake()
    {
        _filled = new bool[ghostPlaces.Length];
        _mounted = new GameObject[ghostPlaces.Length];
    }

    private void Start()
    {
        if (action == null) action = FindFirstObjectByType<BoardedDoorAction>();

        foreach (GameObject ghost in ghostPlaces) ghost.SetActive(true);
        FillRandom(startPlanks);
    }

    //Bangs
    private void Update()
    {
        RoomActionManager manager = RoomActionManager.Instance;
        bool running = manager != null && manager.running && !AssignmentManager.Dead;

        if (!running)
        {
            _wasRunning = false;
            return;
        }

        if (!_wasRunning)
        {
            _wasRunning = true;

            //New game in the same scene
            if (_ranBefore)
            {
                for (int i = 0; i < _filled.Length; i++)
                    if (_filled[i]) Unmount(i);

                FillRandom(startPlanks);
            }

            _ranBefore = true;
            _bangTimer = firstBangDelay;
        }

        _bangTimer -= Time.deltaTime;
        if (_bangTimer > 0f) return;

        Bang();
        _bangTimer = Random.Range(bangIntervalRange.x, bangIntervalRange.y);
    }

    private void Bang()
    {
        SFXManager.instance.PlaySFX(bangSound, transform, bangSoundVolume);

        int slot = RandomSlot(true);
        if (slot < 0)
        {
            action.GameOver();
            return;
        }

        Transform place = ghostPlaces[slot].transform;
        Unmount(slot);
        SpawnHalves(place.position, place.rotation);

        GameObject point = plankSpawnPoints[Random.Range(0, plankSpawnPoints.Length)];
        Spawn(loosePlankPrefab, point.transform.position, point.transform.rotation);
    }

    private void SpawnHalves(Vector3 position, Quaternion rotation)
    {
        Transform source = launchPoint != null ? launchPoint : transform;

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Vector3 direction = (source.forward + source.right * side * halfSideways + Vector3.up * halfUpward + Random.insideUnitSphere * 0.15f).normalized;

            GameObject half = Spawn(halfPlankPrefab, position + source.right * side * halfOffset, rotation);
            Rigidbody rb = half.GetComponent<Rigidbody>();
            rb.linearVelocity = direction * Random.Range(halfSpeed.x, halfSpeed.y);
            rb.angularVelocity = Random.onUnitSphere * halfSpin;

            if (debrisLifetime > 0f) Destroy(half, debrisLifetime);
        }
    }

    //Planks
    private void OnTriggerEnter(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || !rb.gameObject.activeInHierarchy) return;
        if (!rb.CompareTag("Plank") && !other.CompareTag("Plank")) return;

        int slot = RandomSlot(false);
        if (slot < 0) return;

        if (_pickup == null) _pickup = FindFirstObjectByType<PickupController>();
        if (_pickup.Held == rb) _pickup.ForgetHeld();

        //Deactivated first so a second collider of the same plank can't add it twice
        rb.gameObject.SetActive(false);
        Destroy(rb.gameObject);

        Mount(slot);
        SFXManager.instance.PlaySFX(placeSound, transform, placeSoundVolume);
    }

    private void Mount(int slot)
    {
        Transform place = ghostPlaces[slot].transform;
        _filled[slot] = true;
        ghostPlaces[slot].SetActive(false);

        if (plankParent != null) _mounted[slot] = Instantiate(mountedPlankPrefab, place.position, place.rotation, plankParent);
        else _mounted[slot] = Spawn(mountedPlankPrefab, place.position, place.rotation);
    }

    private void Unmount(int slot)
    {
        _filled[slot] = false;
        Destroy(_mounted[slot]);
        ghostPlaces[slot].SetActive(true);
    }

    private void FillRandom(int count)
    {
        for (int i = 0; i < count; i++)
        {
            int slot = RandomSlot(false);
            if (slot < 0) break;
            Mount(slot);
        }
    }

    //Random slot with a plank (filled) or without, -1 if none
    private int RandomSlot(bool filled)
    {
        _candidates.Clear();
        for (int i = 0; i < _filled.Length; i++)
            if (_filled[i] == filled) _candidates.Add(i);

        if (_candidates.Count == 0) return -1;
        return _candidates[Random.Range(0, _candidates.Count)];
    }

    //Spawns in the door's scene
    private GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        GameObject go = Instantiate(prefab, position, rotation);
        SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        return go;
    }
}