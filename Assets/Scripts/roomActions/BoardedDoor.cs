using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// A door with planks bolted over it. While the game runs, a plank is blown off the door with a bang every once in a while (the timer follows timeScale):
// the plank is deleted, two halves fly off and a new loose plank appears at one of the spawn points.
// The player puts planks back by touching this object's trigger with them. A bang while no planks are left on the door is a game over (through BoardedDoorAction).
// Put it on an object with a trigger Collider near the door. Touching needs a Rigidbody on at least one of the two colliders, so the loose planks need one.
public class BoardedDoor : MonoBehaviour
{
    [Header("Plank places")]
    [SerializeField] private GameObject[] ghostPlaces;        // the white ghost planks on the door; a plank is bolted where one is
    [SerializeField] private int startPlanks = 3;             // planks on the door at the start of a game, in random places
    [SerializeField] private Transform plankParent;
    
    [Header("Prefabs")]
    [SerializeField] private GameObject mountedPlankPrefab;   // the plank on the door (no Rigidbody, not on the plank layers, or the player could pick it off)
    [SerializeField] private GameObject loosePlankPrefab;     // a plank the player picks up (Rigidbody, on the plank layers)
    [SerializeField] private GameObject halfPlankPrefab;      // spawned twice when a plank is blown off (Rigidbody, not on the plank layers)
    [SerializeField] private GameObject[] plankSpawnPoints;   // after a bang a new loose plank appears at one of these
    
    [Header("Bangs (timer follows timeScale)")]
    [SerializeField] private float firstBangDelay = 20f;      // after the game starts
    [SerializeField] private Vector2 bangIntervalRange = new Vector2(25f, 50f);

    [Header("Halves flying off")]
    [SerializeField] private Transform launchPoint;           // its blue axis (forward) points into the room; empty = this object
    [SerializeField] private Vector2 halfSpeed = new Vector2(2.5f, 4f);
    [SerializeField, Range(0f, 2f)] private float halfUpward = 0.5f;
    [SerializeField, Range(0f, 2f)] private float halfSideways = 0.7f;
    [SerializeField] private float halfSpin = 6f;             // random tumble in radians per second
    [SerializeField] private float halfOffset = 0.2f;         // sideways distance between the two halves when they appear
    [SerializeField] private float debrisLifetime = 15f;      // halves are destroyed after this many seconds, 0 = they stay

    [Header("Game over")]
    [SerializeField] private BoardedDoorAction action;        // empty = found in the scene

    [Header("Sounds")]
    [SerializeField] private AudioClip bangSound;
    [SerializeField, Range(0f, 1f)] private float bangSoundVolume = 1f;
    [SerializeField] private AudioClip placeSound;            // a plank is bolted back on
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
            if (_filled == null) return 0;
            int count = 0;
            foreach (bool filled in _filled) if (filled) count++;
            return count;
        }
    }

    private void Awake()
    {
        int count = ghostPlaces != null ? ghostPlaces.Length : 0;
        _filled = new bool[count];
        _mounted = new GameObject[count];

        if (count == 0) Debug.LogWarning("BoardedDoor: assign the ghost places, without them the first bang is a game over", this);
        if (mountedPlankPrefab == null) Debug.LogWarning("BoardedDoor: assign the mounted plank prefab, planks can't be shown on the door without it", this);
    }

    private void Start()
    {
        if (action == null) action = FindFirstObjectByType<BoardedDoorAction>();

        for (int i = 0; i < _filled.Length; i++)
            if (ghostPlaces[i] != null) ghostPlaces[i].SetActive(true);

        FillRandom(startPlanks);
    }

    private void Update()
    {
        RoomActionManager manager = RoomActionManager.Instance;
        bool running = manager != null && manager.running && !AssignmentManager.Dead;

        if (!running) { _wasRunning = false; return; }

        if (!_wasRunning)   // the game just started
        {
            _wasRunning = true;
            if (_ranBefore) ResetPlanks();   // a new game in the same scene; the very first one already got its planks in Start()
            _ranBefore = true;
            _bangTimer = firstBangDelay;
        }

        _bangTimer -= Time.deltaTime;   // scaled time
        if (_bangTimer > 0f) return;

        Bang();
        _bangTimer = Random.Range(bangIntervalRange.x, bangIntervalRange.y);
    }

    private void Bang()
    {
        if (bangSound != null && SFXManager.instance != null)
            SFXManager.instance.PlaySFX(bangSound, transform, bangSoundVolume);
        // ANIMATION: the door shakes

        int slot = RandomSlot(true);
        if (slot < 0)   // no planks left to hold the door
        {
            // ANIMATION: the door bursts open
            if (action != null) action.GameOver();
            else Debug.LogWarning("BoardedDoor: no BoardedDoorAction found, so the game over can't start", this);
            return;
        }

        Transform place = ghostPlaces[slot].transform;
        Vector3 position = place.position;
        Quaternion rotation = place.rotation;

        Unmount(slot);
        SpawnHalves(position, rotation);
        SpawnLoosePlank();
    }

    // A loose plank touches the trigger: it goes onto a random empty place
    private void OnTriggerEnter(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || !rb.gameObject.activeInHierarchy) return;   // not inactive: another collider of the same plank may have been here first
        if (!TagMatches(rb.gameObject) && !TagMatches(other.gameObject)) return;

        int slot = RandomSlot(false);
        if (slot < 0) return;   // the door is full, the plank stays loose

        // let go of it first if the player is holding it, so the pickup script doesn't keep a dead reference
        if (_pickup == null) _pickup = FindFirstObjectByType<PickupController>();
        if (_pickup != null && _pickup.Held == rb) _pickup.ForgetHeld();

        rb.gameObject.SetActive(false);   // right away, so a second collider of the same plank can't add it twice
        Destroy(rb.gameObject);

        Mount(slot);

        if (placeSound != null && SFXManager.instance != null)
            SFXManager.instance.PlaySFX(placeSound, transform, placeSoundVolume);
        // ANIMATION: the plank is bolted on
    }

    private void Mount(int slot)
    {
        Transform place = ghostPlaces[slot].transform;
        _filled[slot] = true;
        ghostPlaces[slot].SetActive(false);   // the plank takes the ghost's place
        
        if (mountedPlankPrefab == null) return;
        // Not a child of the ghost (it's switched off while the plank is on) or of the door (its scale would distort the plank)
        _mounted[slot] = plankParent != null
            ? Instantiate(mountedPlankPrefab, place.position, place.rotation, plankParent)
            : Spawn(mountedPlankPrefab, place.position, place.rotation);
    }

    private void Unmount(int slot)
    {
        _filled[slot] = false;
        if (_mounted[slot] != null) Destroy(_mounted[slot]);
        _mounted[slot] = null;
        ghostPlaces[slot].SetActive(true);   // the ghost shows again
    }

    private void SpawnHalves(Vector3 position, Quaternion rotation)
    {
        if (halfPlankPrefab == null) return;

        Transform source = launchPoint != null ? launchPoint : transform;

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;   // the halves go opposite ways
            Vector3 direction = (source.forward + source.right * side * halfSideways + Vector3.up * halfUpward + Random.insideUnitSphere * 0.15f).normalized;

            GameObject half = Spawn(halfPlankPrefab, position + source.right * side * halfOffset, rotation);
            if (half.TryGetComponent(out Rigidbody rb))
            {
                rb.linearVelocity = direction * Random.Range(halfSpeed.x, halfSpeed.y);
                rb.angularVelocity = Random.onUnitSphere * halfSpin;
            }

            if (debrisLifetime > 0f) Destroy(half, debrisLifetime);
        }
        // ANIMATION: splinters flying
    }

    private void SpawnLoosePlank()
    {
        if (loosePlankPrefab == null || plankSpawnPoints == null || plankSpawnPoints.Length == 0)
        {
            Debug.LogWarning("BoardedDoor: assign the loose plank prefab and the plank spawn points, or the player gets no new plank", this);
            return;
        }

        for (int i = 0; i < 10; i++)
        {
            GameObject point = plankSpawnPoints[Random.Range(0, plankSpawnPoints.Length)];
            if (point == null) continue;

            Spawn(loosePlankPrefab, point.transform.position, point.transform.rotation);
            return;
        }
    }

    private GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        GameObject go = Instantiate(prefab, position, rotation);

        // a plain Instantiate puts it in the active scene, which may not be this door's scene
        if (go.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        return go;
    }

    // A random place that has a plank on it (filled = true) or is empty (filled = false), or -1 if there's none
    private int RandomSlot(bool filled)
    {
        _candidates.Clear();
        for (int i = 0; i < _filled.Length; i++)
            if (ghostPlaces[i] != null && _filled[i] == filled) _candidates.Add(i);

        return _candidates.Count == 0 ? -1 : _candidates[Random.Range(0, _candidates.Count)];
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

    private void ResetPlanks()
    {
        for (int i = 0; i < _filled.Length; i++)
            if (_filled[i]) Unmount(i);

        FillRandom(startPlanks);
    }

    private bool TagMatches(GameObject go) => go.CompareTag("Plank");
}