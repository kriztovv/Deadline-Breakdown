using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

// One entity of the PillEaters event: walks to a random pill, eats it, winds up and explodes.
// Needs a non-kinematic Rigidbody and a solid Collider (on a layer the pickup mask includes). The model should face +Z.
[RequireComponent(typeof(Rigidbody))]
public class PillEaterActionEntity : MonoBehaviour
{
    private enum State { Airborne, Seeking, WindingUp, Held, Recovering, Righting }

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private float acceleration = 20f;
    [SerializeField] private float turnSpeed = 8f;
    [SerializeField] private bool requireNavMesh;              // true = never walk in a straight line, it stands still without a path (and lunges when stuck)
    [SerializeField] private bool debugNavMesh;                // logs why a path wasn't found

    private int _agentTypeID;

    [Header("Lunge (jumps at a pill on another level, or when stuck)")]
    [SerializeField] private float lungeRange = 2.5f;        // horizontal distance at which it jumps if the pill is on another level
    [SerializeField] private float heightTolerance = 0.4f;   // height difference that still counts as the same level
    [SerializeField] private float lungeArcHeight = 0.6f;    // how far above the pill the jump peaks
    [SerializeField] private float maxLungeHeight = 3f;
    [SerializeField] private float maxLungeSpeed = 8f;       // horizontal
    [SerializeField] private float lungeCooldown = 1.5f;
    
    [Header("Stuck detection")]
    [SerializeField] private float stuckCheckTime = 1.2f;    // it's stuck if it moved less than the distance below in this time
    [SerializeField] private float stuckMinMove = 0.3f;

    [Header("Eating")]
    [SerializeField] private float eatDistance = 0.4f;       // also eats when this close to its pill (0 = only on contact)

    [Header("Winding up")]
    [SerializeField] private float windUpTime = 1.5f;        // spinning time before the explosion
    [SerializeField] private float spinStart = 360f;         // degrees per second
    [SerializeField] private float spinEnd = 1440f;

    [Header("Player interaction")]
    [SerializeField] private float stunTime = 3f;            // after being thrown
    [SerializeField] private float rightingSpeed = 240f;     // degrees per second while turning upright
    [SerializeField] private float uprightAngle = 10f;       // tilt that still counts as upright
    [SerializeField] private float settleSpeed = 0.3f;       // it has stopped moving below this
    [SerializeField] private float recoverTimeout = 8f;      // gives up waiting to settle after this

    [Header("Traps and ground")]
    [SerializeField] private LayerMask trapLayers;           // touching anything on these layers makes it explode
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundCheckMargin = 0.1f;

    [Header("Sounds")]
    [SerializeField] private AudioClip spawnSound;
    [SerializeField, Range(0f, 1f)] private float spawnVolume = 0.6f;
    [SerializeField] private AudioClip moveSound;            // played again and again while it walks
    [SerializeField, Range(0f, 1f)] private float moveVolume = 0.3f;
    [SerializeField] private float moveSoundInterval = 0.35f;
    [SerializeField] private AudioClip lungeSound;
    [SerializeField, Range(0f, 1f)] private float lungeVolume = 0.7f;
    [SerializeField] private AudioClip windUpSound;          // plays once when the spinning starts, as long as windUpTime
    [SerializeField, Range(0f, 1f)] private float windUpVolume = 0.7f;
    [SerializeField] private AudioClip explodeSound;
    [SerializeField, Range(0f, 1f)] private float explodeVolume = 1f;
    [SerializeField] private AudioClip thrownSound;
    [SerializeField, Range(0f, 1f)] private float thrownVolume = 0.7f;
    [SerializeField] private AudioClip eatSound;
    [SerializeField, Range(0f, 1f)] private float eatVolume = 0.8f;
    
    [Header("Pathfinding (NavMesh)")]
    [SerializeField] private bool useNavMesh = true;
    [SerializeField] private float repathInterval = 0.5f;
    [SerializeField] private float cornerReachDistance = 0.4f;   // a path corner counts as reached this close (flat distance)
    [SerializeField] private float navSnapDistance = 1.5f;       // how far from the NavMesh the entity or the pill may be

    private NavMeshPath _path;
    private Vector3[] _corners;
    private float _repathTimer;

    public float SpeedMultiplier { get; set; } = 1f;

    private Rigidbody _rb;
    private Collider _col;
    private PickupController _pickup;
    private readonly RaycastHit[] _groundHits = new RaycastHit[8];

    private State _state = State.Airborne;   // until Spawn() is called
    private float _baseLinearDamping, _baseAngularDamping;

    private Pill _targetPill;
    private Rigidbody _targetRb;

    private float _airStart;
    private float _nextLungeTime;
    private bool _stuck;
    private float _stuckTimer;
    private Vector3 _stuckSample;

    private bool _fuseLit;
    private float _fuseTimer;
    private bool _exploded;

    private float _recoverTimer, _recoverElapsed;
    private float _moveSoundTimer;

    // The point to walk toward: the next corner of a NavMesh path, or the pill itself when there's no path
    private NavMeshQueryFilter NavFilter()
{
    return new NavMeshQueryFilter { agentTypeID = _agentTypeID, areaMask = NavMesh.AllAreas };
}

// Nearest NavMesh point, with a second, wider try
private bool Snap(Vector3 pos, out Vector3 result)
{
    NavMeshQueryFilter filter = NavFilter();
    if (NavMesh.SamplePosition(pos, out NavMeshHit hit, navSnapDistance, filter)) { result = hit.position; return true; }
    if (NavMesh.SamplePosition(pos, out hit, navSnapDistance * 4f, filter)) { result = hit.position; return true; }
    result = pos;
    return false;
}

// The point to walk toward: the next corner of a NavMesh path
private Vector3 WalkTarget(Vector3 pillPos)
{
    if (!useNavMesh) return pillPos;

    _repathTimer -= Time.fixedDeltaTime;
    if (_repathTimer <= 0f)
    {
        _repathTimer = repathInterval;

        Vector3 feet = _rb.position;
        if (_col != null) feet.y = _col.bounds.min.y;   // sample from the feet, not the center of the body

        string fail = null;
        if (!Snap(feet, out Vector3 from)) fail = "the entity is not near the NavMesh";
        else if (!Snap(pillPos, out Vector3 to)) fail = "the pill is not near the NavMesh";
        else if (!NavMesh.CalculatePath(from, to, NavFilter(), _path) || _path.status == NavMeshPathStatus.PathInvalid)
            fail = "no path between the two points";
        else _corners = _path.corners;   // partial paths count, they lead to the closest reachable point

        if (fail != null && debugNavMesh) Debug.Log("PillEater NavMesh: " + fail, this);
        // on a failure the last good path is kept
    }

    if (_corners == null) return requireNavMesh ? _rb.position : pillPos;

    // the first corner not reached yet (corner 0 is where the path starts)
    for (int i = 1; i < _corners.Length; i++)
    {
        Vector3 d = _corners[i] - _rb.position;
        d.y = 0f;
        if (d.magnitude > cornerReachDistance) return _corners[i];
    }

    return pillPos;   // past the last corner: the final approach is straight
    }
    
    private bool TryEatNearby()
    {
        if (eatDistance <= 0f || _targetPill == null) return false;
        if ((_targetPill.transform.position - _rb.position).magnitude >= eatDistance) return false;

        Eat(_targetPill, _targetRb);
        return true;
    }
    
    private void Awake()
    {
        _path = new NavMeshPath();
        NavMeshSurface surface = FindFirstObjectByType<NavMeshSurface>();
        _agentTypeID = surface != null ? surface.agentTypeID : 0;   // the same agent type the room was baked for
        _rb = GetComponent<Rigidbody>();
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (!c.isTrigger) { _col = c; break; }
        }
        if (_col == null) Debug.LogWarning("PillEater: no solid collider found", this);

        _baseLinearDamping = _rb.linearDamping;
        _baseAngularDamping = _rb.angularDamping;
        LockUpright(true);

        _pickup = FindFirstObjectByType<PickupController>();
        if (_pickup != null)
        {
            _pickup.Grabbed += OnGrabbed;
            _pickup.Released += OnReleased;
        }
    }

    private void OnDestroy()
    {
        if (_pickup == null) return;
        _pickup.Grabbed -= OnGrabbed;
        _pickup.Released -= OnReleased;
        if (_pickup.Held == _rb) _pickup.ForgetHeld();   // never leave the pickup script holding a dead object
    }

    // Called by PillEaters right after it was instantiated
    public void Spawn(Vector3 launchVelocity, float speedMultiplier)
    {
        SpeedMultiplier = speedMultiplier;
        _rb.linearVelocity = launchVelocity;
        _state = State.Airborne;
        _airStart = Time.time;
        Play(spawnSound, spawnVolume);
        // ANIMATION: it appears (pop in, dust)
    }

    // Called by the KillZone: thrown out of the window
    public void Despawn()
    {
        if (_exploded) return;
        _exploded = true;
        Destroy(gameObject);
    }

    private void Update()
    {
        if (_exploded) return;

        // the fuse keeps burning wherever it is, even in the player's hands
        if (_fuseLit)
        {
            _fuseTimer -= Time.deltaTime;
            if (_fuseTimer <= 0f) { Explode(); return; }
        }

        if (_state == State.Seeking) UpdateMoveSound();
    }

    private void FixedUpdate()
    {
        if (_exploded) return;

        switch (_state)
        {
            case State.Airborne:   UpdateAirborne(); break;
            case State.Seeking:    UpdateSeeking(); break;
            case State.WindingUp:  UpdateWindUp(); break;
            case State.Recovering: UpdateRecovering(); break;
            case State.Righting:   UpdateRighting(); break;
            // Held: the pickup script moves it
        }
    }

    // Seeking
    private void UpdateSeeking()
    {
        if (_targetPill == null)
        {
            PickTarget();
            if (_targetPill == null) { LightFuse(); return; }   // no pills left
        }

        Vector3 to = _targetPill.transform.position - _rb.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);

        if (TryEatNearby()) return;
        if (!Grounded()) return;   // falling off an edge: no steering in the air

        TrackStuck();

        // jump at it: close but on another level, or stuck
        bool otherLevel = Mathf.Abs(to.y) > heightTolerance;
        bool closeEnough = flat.magnitude <= lungeRange;
        if (((otherLevel && closeEnough) || _stuck) && Time.time >= _nextLungeTime)
        {
            Lunge(to, flat);
            return;
        }

        Vector3 toWaypoint = WalkTarget(_targetPill.transform.position) - _rb.position;
        toWaypoint.y = 0f;
        Vector3 dir = toWaypoint.sqrMagnitude > 0.0001f ? toWaypoint.normalized : Vector3.zero;
        Vector3 v = _rb.linearVelocity;
        Vector3 horizontal = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), dir * moveSpeed * SpeedMultiplier, acceleration * Time.fixedDeltaTime);
        _rb.linearVelocity = new Vector3(horizontal.x, v.y, horizontal.z);

        if (dir != Vector3.zero)
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, Quaternion.LookRotation(dir, Vector3.up), turnSpeed * Time.fixedDeltaTime));
    }

    private void PickTarget()
    {
        Pill[] pills = FindObjectsByType<Pill>(FindObjectsSortMode.None);
        if (pills.Length == 0) { _targetPill = null; _targetRb = null; return; }

        _targetPill = pills[Random.Range(0, pills.Length)];
        _targetRb = _targetPill.GetComponent<Rigidbody>();
        ResetStuck();
        
        _repathTimer = 0f;
        _corners = null;
    }

    private void TrackStuck()
    {
        _stuckTimer += Time.fixedDeltaTime;
        if (_stuckTimer < stuckCheckTime) return;

        Vector3 p = FlatPos();
        _stuck = Vector3.Distance(p, _stuckSample) < stuckMinMove;   // stays set until a lunge uses it
        _stuckSample = p;
        _stuckTimer = 0f;
    }

    private void ResetStuck()
    {
        _stuck = false;
        _stuckTimer = 0f;
        _stuckSample = FlatPos();
    }

    private Vector3 FlatPos()
    {
        Vector3 p = _rb.position;
        p.y = 0f;
        return p;
    }

    // Lunge: a jump that lands on the pill. The peak and the speed follow from the height difference
    private void Lunge(Vector3 to, Vector3 flat)
    {
        float g = Mathf.Max(0.01f, Mathf.Abs(Physics.gravity.y));
        float apex = Mathf.Min(Mathf.Max(to.y, 0f) + lungeArcHeight, maxLungeHeight);   // higher pill = higher jump
        float vy = Mathf.Sqrt(2f * g * apex);
        float timeUp = vy / g;
        float timeDown = Mathf.Sqrt(2f * Mathf.Max(0f, apex - to.y) / g);
        float vh = Mathf.Min(flat.magnitude / Mathf.Max(0.1f, timeUp + timeDown), maxLungeSpeed);

        Vector3 dir = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;
        _rb.MoveRotation(Quaternion.LookRotation(dir, Vector3.up));
        _rb.linearVelocity = dir * vh + Vector3.up * vy;

        _state = State.Airborne;
        _airStart = Time.time;
        _nextLungeTime = Time.time + lungeCooldown;
        _stuck = false;
        Play(lungeSound, lungeVolume);
        // ANIMATION: lunge (crouch, stretch)
    }

    private void UpdateAirborne()
    {
        if (TryEatNearby()) return;
        if (Time.time - _airStart < 0.2f) return;

        if (Grounded() && _rb.linearVelocity.y <= 0.5f)
        {
            ResetStuck();
            _state = State.Seeking;
        }
    }

    // Eating and the fuse
    private void Eat(Pill pill, Rigidbody pillRb)
    {
        if (_exploded || _fuseLit) return;   // one pill each

        if (_pickup != null && pillRb != null && _pickup.Held == pillRb) _pickup.ForgetHeld();

        Play(eatSound, eatVolume);
        // ANIMATION: eating (chomp, the pill disappears into its mouth)
        Destroy(pill.gameObject);

        _targetPill = null;
        _targetRb = null;
        LightFuse();
    }

    // After eating (or with no pills left) it spins in place and explodes
    private void LightFuse()
    {
        if (_fuseLit) return;
        _fuseLit = true;
        _fuseTimer = windUpTime;
        
        Play(windUpSound, windUpVolume);
        // ANIMATION: wind-up (glow, shake, steam)

        if (_state == State.Seeking || _state == State.Airborne) _state = State.WindingUp;
    }

    private void UpdateWindUp()
    {
        float t = 1f - Mathf.Clamp01(_fuseTimer / Mathf.Max(0.01f, windUpTime));
        float spin = Mathf.Lerp(spinStart, spinEnd, t) * Mathf.Deg2Rad;

        Vector3 v = _rb.linearVelocity;
        _rb.linearVelocity = new Vector3(0f, v.y, 0f);   // stays in place
        _rb.angularVelocity = Vector3.up * spin;
    }

    private void OnDrawGizmosSelected()
    {
        if (_corners == null) return;
        Gizmos.color = Color.cyan;
        for (int i = 0; i < _corners.Length - 1; i++)
            Gizmos.DrawLine(_corners[i], _corners[i + 1]);
    }
    
    private void Explode()
    {
        if (_exploded) return;
        _exploded = true;

        Play(explodeSound, explodeVolume);
        // ANIMATION: explosion (particles, flash, shake) at transform.position
        Destroy(gameObject);   // OnDestroy lets go of it if the player is holding it
    }

    // Picked up, dropped, thrown
    private void OnGrabbed(Rigidbody rb)
    {
        if (rb != _rb || _exploded) return;
        _state = State.Held;                  // it stops trying to move
        LockUpright(false);
        // ANIMATION: struggling in the player's hand
    }

    private void OnReleased(Rigidbody rb, bool thrown)
    {
        if (rb != _rb || _exploded) return;

        // the pickup script changed these while holding it
        _rb.linearDamping = _baseLinearDamping;
        _rb.angularDamping = _baseAngularDamping;

        _state = State.Recovering;
        _recoverTimer = thrown ? stunTime : 0f;   // dropped: no stun
        _recoverElapsed = 0f;

        if (thrown)
        {
            Play(thrownSound, thrownVolume);
            // ANIMATION: dizzy / stunned
        }
    }

    private void UpdateRecovering()
    {
        _recoverTimer -= Time.fixedDeltaTime;
        _recoverElapsed += Time.fixedDeltaTime;
        if (_recoverTimer > 0f) return;

        // wait until it has landed and stopped
        if (!Settled() && _recoverElapsed < recoverTimeout) return;

        if (Vector3.Angle(transform.up, Vector3.up) <= uprightAngle) Resume();   // landed on its feet: continues right away
        else _state = State.Righting;
    }

    private void UpdateRighting()
    {
        Quaternion target = Quaternion.FromToRotation(transform.up, Vector3.up) * _rb.rotation;
        _rb.angularVelocity = Vector3.zero;
        _rb.MoveRotation(Quaternion.RotateTowards(_rb.rotation, target, rightingSpeed * Time.fixedDeltaTime));

        if (Vector3.Angle(transform.up, Vector3.up) <= 2f) Resume();
    }

    private void Resume()
    {
        _rb.rotation = Quaternion.FromToRotation(transform.up, Vector3.up) * _rb.rotation;   // snaps the last few degrees
        _rb.angularVelocity = Vector3.zero;
        LockUpright(true);
        ResetStuck();

        _state = _fuseLit ? State.WindingUp : State.Seeking;   // a lit fuse keeps burning
    }

    private bool Settled()
    {
        return Grounded() && _rb.linearVelocity.magnitude < settleSpeed && _rb.angularVelocity.magnitude < 1f;
    }

    // Contact: pills get eaten, traps blow it up
    private void OnCollisionEnter(Collision c) { HandleContact(c.collider); }
    private void OnCollisionStay(Collision c)  { HandleContact(c.collider); }
    private void OnTriggerEnter(Collider other) { HandleContact(other); }

    private void HandleContact(Collider other)
    {
        if (_exploded) return;

        if ((trapLayers.value & (1 << other.gameObject.layer)) != 0)
        {
            Explode();   // immediately, no wind-up
            return;
        }

        if (_state != State.Seeking && _state != State.Airborne) return;   // held, stunned or winding up: no eating

        Rigidbody prb = other.attachedRigidbody;
        if (prb != null && prb.TryGetComponent(out Pill pill)) Eat(pill, prb);
    }

    // Helpers
    private void LockUpright(bool locked)
    {
        // upright and free to turn while active, free to tumble while held, thrown or stunned
        _rb.constraints = locked
            ? RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ
            : RigidbodyConstraints.None;
    }

    private bool Grounded()
    {
        Bounds b = _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one * 0.5f);
        int n = Physics.RaycastNonAlloc(b.center, Vector3.down, _groundHits, b.extents.y + groundCheckMargin, groundMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (_groundHits[i].rigidbody != _rb) return true;   // anything but itself
        }
        return false;
    }

    private void UpdateMoveSound()
    {
        _moveSoundTimer -= Time.deltaTime;
        if (_moveSoundTimer > 0f) return;

        Vector3 v = _rb.linearVelocity;
        v.y = 0f;
        if (v.magnitude < 0.3f || !Grounded()) return;

        Play(moveSound, moveVolume);
        _moveSoundTimer = moveSoundInterval;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null) SFXManager.instance.PlaySFX(clip, transform, volume);
    }
}