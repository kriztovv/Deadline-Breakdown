using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

[RequireComponent(typeof(Rigidbody))]
public class PillEaterActionEntity : MonoBehaviour
{
    private enum State { Airborne, Seeking, WindingUp, Held, Recovering, Righting, Charging, BackingOff }

    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private float acceleration = 20f;
    [SerializeField] private float turnSpeed = 8f;
    [SerializeField] private bool requireNavMesh;

    [SerializeField] private float lungeRange = 2.5f;
    [SerializeField] private float heightTolerance = 0.4f;
    [SerializeField] private float lungeArcHeight = 0.6f;
    [SerializeField] private float maxLungeHeight = 3f;
    [SerializeField] private float maxLungeSpeed = 8f;
    [SerializeField] private float lungeCooldown = 1.5f;

    [SerializeField] private float chargeTime = 0.6f;
    [SerializeField] private float minLungeDistance = 0.8f;
    [SerializeField] private float backOffDistance = 1.5f;
    [SerializeField] private float backOffMaxTime = 1.5f;
    [SerializeField] private float backOffSpeedMultiplier = 1f;

    [SerializeField] private float stuckCheckTime = 1.2f;
    [SerializeField] private float stuckMinMove = 0.3f;

    [SerializeField] private float eatDistance = 0.4f;

    [SerializeField] private float windUpTime = 1.5f;
    [SerializeField] private float spinStart = 360f;
    [SerializeField] private float spinEnd = 1440f;

    [SerializeField] private float stunTime = 3f;
    [SerializeField] private float rightingSpeed = 240f;
    [SerializeField] private float uprightAngle = 10f;
    [SerializeField] private float settleSpeed = 0.3f;
    [SerializeField] private float recoverTimeout = 8f;

    [SerializeField] private LayerMask trapLayers;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundCheckMargin = 0.1f;
    [SerializeField, Range(0f, 1f)] private float groundCheckSpread = 0.6f;
    [SerializeField] private float restGroundTime = 0.3f;

    [SerializeField] private AudioClip spawnSound;
    [SerializeField, Range(0f, 1f)] private float spawnVolume = 0.6f;
    [SerializeField] private AudioClip moveSound;
    [SerializeField, Range(0f, 1f)] private float moveVolume = 0.3f;
    [SerializeField] private float moveSoundInterval = 0.35f;
    [SerializeField] private AudioClip lungeSound;
    [SerializeField, Range(0f, 1f)] private float lungeVolume = 0.7f;
    [SerializeField] private AudioClip explodeSound;
    [SerializeField, Range(0f, 1f)] private float explodeVolume = 1f;
    [SerializeField] private AudioClip thrownSound;
    [SerializeField, Range(0f, 1f)] private float thrownVolume = 0.7f;
    [SerializeField] private AudioClip eatSound;
    [SerializeField, Range(0f, 1f)] private float eatVolume = 0.8f;

    [Header("Optional particle effects")]
    [Tooltip("Played when the pill eater eats the pill. Leave empty for none.")]
    [SerializeField] private ParticleSystem confettiBurst;
    [Tooltip("Off: confetti plays as soon as the pill is eaten (start of the spin). On: it plays at the end of the spin, right before the pill eater despawns.")]
    [SerializeField] private bool playAtEnd = false;
    [Tooltip("Played when the pill eater is killed. Leave empty for none.")]
    [SerializeField] private ParticleSystem deathBurst;

    [SerializeField] private bool useNavMesh = true;
    [SerializeField] private float repathInterval = 0.5f;
    [SerializeField] private float cornerReachDistance = 0.4f;
    [SerializeField] private float navSnapDistance = 1.5f;
    [SerializeField] private float offMeshHorizontal = 0.6f;
    [SerializeField] private float offMeshVertical = 0.6f;
    [SerializeField] private bool walkStraightWhenOffMesh = true;

    public float SpeedMultiplier { get; set; } = 1f;

    private Rigidbody _rb;
    private Collider _col;
    private PickupController _pickup;
    private readonly RaycastHit[] _groundHits = new RaycastHit[8];
    private float _baseLinearDamping;
    private float _baseAngularDamping;

    private State _state = State.Airborne;
    private Pill _targetPill;

    private NavMeshQueryFilter _navFilter;
    private NavMeshPath _path;
    private Vector3[] _corners;
    private float _repathTimer;
    private bool _offMesh;

    private float _airStart;
    private float _nextLungeTime;
    private float _restTimer;

    private bool _stuck;
    private float _stuckTimer;
    private Vector3 _stuckSample;
    private int _stuckLunges;

    private float _chargeTimer;
    private float _backTimer;
    private Vector3 _backStart;
    private Vector3 _backDir;
    private bool _backOffAfterLanding;

    private bool _fuseLit;
    private float _fuseTimer;
    private bool _exploded;
    private bool _confettiPending;

    private float _recoverTimer;
    private float _recoverElapsed;
    private float _moveSoundTimer;

    //Setup
    private void Awake()
    {
        _path = new NavMeshPath();
        _navFilter = new NavMeshQueryFilter
        {
            agentTypeID = FindFirstObjectByType<NavMeshSurface>().agentTypeID,
            areaMask = NavMesh.AllAreas
        };

        _rb = GetComponent<Rigidbody>();
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (!c.isTrigger)
            {
                _col = c;
                break;
            }
        }

        _baseLinearDamping = _rb.linearDamping;
        _baseAngularDamping = _rb.angularDamping;
        LockUpright(true);

        _pickup = FindFirstObjectByType<PickupController>();
        _pickup.Grabbed += OnGrabbed;
        _pickup.Released += OnReleased;
    }

    private void OnDestroy()
    {
        _pickup.Grabbed -= OnGrabbed;
        _pickup.Released -= OnReleased;
        if (_pickup.Held == _rb) _pickup.ForgetHeld();
    }

    //Called by PillEaters
    public void Spawn(Vector3 launchVelocity, float speedMultiplier)
    {
        SpeedMultiplier = speedMultiplier;
        _rb.linearVelocity = launchVelocity;
        _state = State.Airborne;
        _airStart = Time.time;
        _backOffAfterLanding = false;
        SFXManager.instance.PlaySFX(spawnSound, transform, spawnVolume);
    }

    //Called by the KillZone
    public void Despawn()
    {
        if (_exploded) return;
        _exploded = true;
        Destroy(gameObject, PlayDeathBurst());
    }

    //Update
    private void Update()
    {
        if (_exploded) return;

        if (_fuseLit)
        {
            _fuseTimer -= Time.deltaTime;
            if (_fuseTimer <= 0f)
            {
                Explode();
                return;
            }
        }

        //Move sound
        if (_state != State.Seeking && _state != State.BackingOff) return;

        _moveSoundTimer -= Time.deltaTime;
        if (_moveSoundTimer > 0f) return;

        Vector3 v = _rb.linearVelocity;
        v.y = 0f;
        if (v.magnitude < 0.3f || !OnGround()) return;

        SFXManager.instance.PlaySFX(moveSound, transform, moveVolume);
        _moveSoundTimer = moveSoundInterval;
    }

    private void FixedUpdate()
    {
        if (_exploded) return;

        TrackRest();

        switch (_state)
        {
            case State.Airborne: UpdateAirborne(); break;
            case State.Seeking: UpdateSeeking(); break;
            case State.Charging: UpdateCharging(); break;
            case State.BackingOff: UpdateBackingOff(); break;
            case State.WindingUp: UpdateWindUp(); break;
            case State.Recovering: UpdateRecovering(); break;
            case State.Righting: UpdateRighting(); break;
        }
    }

    //Seeking
    private void UpdateSeeking()
    {
        if (_targetPill == null)
        {
            Pill[] pills = FindObjectsByType<Pill>(FindObjectsSortMode.None);
            if (pills.Length == 0)
            {
                LightFuse();
                return;
            }

            _targetPill = pills[Random.Range(0, pills.Length)];
            ResetStuck();
            _repathTimer = 0f;
            _corners = null;
        }

        Vector3 to = _targetPill.transform.position - _rb.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);

        if (TryEatNearby()) return;
        if (!OnGround()) return;

        TrackStuck();

        //A leap didn't free it, step aside instead
        if (_stuck && _stuckLunges >= 1)
        {
            _stuckLunges = 0;
            StartBackOff(flat, true);
            return;
        }

        //Jump at it: close but on another level, or stuck
        bool otherLevel = Mathf.Abs(to.y) > heightTolerance;
        bool closeEnough = flat.magnitude <= lungeRange;
        if (Time.time >= _nextLungeTime && ((otherLevel && closeEnough) || _stuck))
        {
            if (flat.magnitude < minLungeDistance)
            {
                StartBackOff(flat, false);
            }
            else
            {
                _chargeTimer = chargeTime;
                _state = State.Charging;
            }
            return;
        }

        //Walk
        Vector3 toWaypoint = WalkTarget(_targetPill.transform.position) - _rb.position;
        toWaypoint.y = 0f;
        Vector3 dir = toWaypoint.sqrMagnitude > 0.0001f ? toWaypoint.normalized : Vector3.zero;

        Vector3 v = _rb.linearVelocity;
        Vector3 horizontal = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), dir * moveSpeed * SpeedMultiplier, acceleration * Time.fixedDeltaTime);
        _rb.linearVelocity = new Vector3(horizontal.x, v.y, horizontal.z);

        if (dir != Vector3.zero)
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, Quaternion.LookRotation(dir, Vector3.up), turnSpeed * Time.fixedDeltaTime));
    }

    private bool TryEatNearby()
    {
        if (eatDistance <= 0f || _targetPill == null) return false;
        if ((_targetPill.transform.position - _rb.position).magnitude >= eatDistance) return false;

        Eat(_targetPill);
        return true;
    }

    //Stuck detection
    private void TrackStuck()
    {
        _stuckTimer += Time.fixedDeltaTime;
        if (_stuckTimer < stuckCheckTime) return;

        Vector3 p = FlatPos();
        _stuck = Vector3.Distance(p, _stuckSample) < stuckMinMove;
        if (!_stuck) _stuckLunges = 0;
        _stuckSample = p;
        _stuckTimer = 0f;
    }

    private void ResetStuck()
    {
        _stuck = false;
        _stuckTimer = 0f;
        _stuckSample = FlatPos();
    }

    //Charging and backing off
    private void UpdateCharging()
    {
        if (_targetPill == null)
        {
            _state = State.Seeking;
            return;
        }

        if (TryEatNearby()) return;

        if (!OnGround())
        {
            _state = State.Seeking;
            return;
        }

        Vector3 to = _targetPill.transform.position - _rb.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);

        //The pill got moved far away
        if (flat.magnitude > lungeRange * 1.5f)
        {
            _state = State.Seeking;
            return;
        }

        //Stand still, face the pill
        Vector3 v = _rb.linearVelocity;
        Vector3 h = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), Vector3.zero, acceleration * 2f * Time.fixedDeltaTime);
        _rb.linearVelocity = new Vector3(h.x, v.y, h.z);
        if (flat.sqrMagnitude > 0.0001f)
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, Quaternion.LookRotation(flat.normalized, Vector3.up), turnSpeed * Time.fixedDeltaTime));

        _chargeTimer -= Time.fixedDeltaTime;
        if (_chargeTimer <= 0f) Lunge(to, flat);
    }

    //Sidestep: away from what it pushes against, turned to a random side
    private void StartBackOff(Vector3 flat, bool sidestep)
    {
        Vector3 away;
        if (sidestep)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            away = Quaternion.Euler(0f, Random.Range(45f, 90f) * side, 0f) * -transform.forward;
        }
        else
        {
            away = flat.sqrMagnitude > 0.09f ? -flat : -transform.forward;
        }

        away.y = 0f;
        _backDir = away.normalized;
        _backStart = FlatPos();
        _backTimer = backOffMaxTime;
        _state = State.BackingOff;
    }

    private void UpdateBackingOff()
    {
        if (_targetPill == null)
        {
            _state = State.Seeking;
            return;
        }

        if (TryEatNearby()) return;

        if (!OnGround())
        {
            _state = State.Seeking;
            return;
        }

        _backTimer -= Time.fixedDeltaTime;
        if (Vector3.Distance(FlatPos(), _backStart) >= backOffDistance || _backTimer <= 0f)
        {
            ResetStuck();
            _state = State.Seeking;
            return;
        }

        Vector3 v = _rb.linearVelocity;
        Vector3 h = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), _backDir * moveSpeed * SpeedMultiplier * backOffSpeedMultiplier, acceleration * Time.fixedDeltaTime);
        _rb.linearVelocity = new Vector3(h.x, v.y, h.z);

        //Faces the pill while backing up
        Vector3 toPill = _targetPill.transform.position - _rb.position;
        toPill.y = 0f;
        if (toPill.sqrMagnitude > 0.0001f)
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, Quaternion.LookRotation(toPill.normalized, Vector3.up), turnSpeed * Time.fixedDeltaTime));
    }

    //Lunge
    private void Lunge(Vector3 to, Vector3 flat)
    {
        float g = Mathf.Abs(Physics.gravity.y);
        float apex = Mathf.Min(Mathf.Max(to.y, 0f) + lungeArcHeight, maxLungeHeight);
        float vy = Mathf.Sqrt(2f * g * apex);
        float timeUp = vy / g;
        float timeDown = Mathf.Sqrt(2f * Mathf.Max(0f, apex - to.y) / g);
        float vh = Mathf.Min(flat.magnitude / (timeUp + timeDown), maxLungeSpeed);

        Vector3 dir = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;
        _rb.MoveRotation(Quaternion.LookRotation(dir, Vector3.up));
        _rb.linearVelocity = dir * vh + Vector3.up * vy;

        if (_stuck) _stuckLunges++;

        _state = State.Airborne;
        _airStart = Time.time;
        _nextLungeTime = Time.time + lungeCooldown;
        _stuck = false;
        _backOffAfterLanding = true;
        SFXManager.instance.PlaySFX(lungeSound, transform, lungeVolume);
    }

    private void UpdateAirborne()
    {
        if (TryEatNearby()) return;
        if (Time.time - _airStart < 0.2f) return;
        if (!OnGround() || _rb.linearVelocity.y > 0.5f) return;

        ResetStuck();

        //Missed: retreat before the next try
        if (_backOffAfterLanding && _targetPill != null)
        {
            _backOffAfterLanding = false;
            Vector3 to = _targetPill.transform.position - _rb.position;
            StartBackOff(new Vector3(to.x, 0f, to.z), false);
            return;
        }

        _backOffAfterLanding = false;
        _state = State.Seeking;
    }

    //Eating and fuse
    private void Eat(Pill pill)
    {
        if (_exploded || _fuseLit) return;

        Rigidbody pillRb = pill.GetComponent<Rigidbody>();
        if (_pickup.Held == pillRb) _pickup.ForgetHeld();

        SFXManager.instance.PlaySFX(eatSound, transform, eatVolume);
        if (playAtEnd) _confettiPending = true;
        else if (confettiBurst != null) confettiBurst.Play();
        Destroy(pill.gameObject);

        _targetPill = null;
        LightFuse();
    }

    private void LightFuse()
    {
        if (_fuseLit) return;

        _fuseLit = true;
        _fuseTimer = windUpTime;

        if (IsHunting()) _state = State.WindingUp;
    }

    private void UpdateWindUp()
    {
        float t = 1f - Mathf.Clamp01(_fuseTimer / windUpTime);
        float spin = Mathf.Lerp(spinStart, spinEnd, t) * Mathf.Deg2Rad;

        Vector3 v = _rb.linearVelocity;
        _rb.linearVelocity = new Vector3(0f, v.y, 0f);
        _rb.angularVelocity = Vector3.up * spin;
    }

    private void Explode()
    {
        if (_exploded) return;
        _exploded = true;

        SFXManager.instance.PlaySFX(explodeSound, transform, explodeVolume);

        float deathDelay = PlayBurst(deathBurst);
        float confettiDelay = 0f;
        if (_confettiPending)
        {
            _confettiPending = false;
            confettiDelay = PlayBurst(confettiBurst);
        }

        Destroy(gameObject, Mathf.Max(deathDelay, confettiDelay));
    }

    private float PlayBurst(ParticleSystem burst)
    {
        if (burst == null) return 0f;

        //Play() does nothing on a disabled GameObject
        if (!burst.gameObject.activeSelf) burst.gameObject.SetActive(true);

        ParticleSystem.MainModule main = burst.main;
        float life = main.duration + main.startLifetime.constantMax + 1f;

        if (burst.gameObject == gameObject)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
                if (!(r is ParticleSystemRenderer)) r.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>())
                c.enabled = false;

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.isKinematic = true;

            burst.Play(true);
            return life;
        }

        //It sits on a child: detach it so it survives the Destroy, and let it clean itself up
        if (burst.transform.IsChildOf(transform))
        {
            burst.transform.SetParent(null, true);
            Destroy(burst.gameObject, life);
        }

        burst.Play(true);
        return 0f;
    }

    private float PlayDeathBurst() => PlayBurst(deathBurst);

    //Picked up, dropped, thrown
    private void OnGrabbed(Rigidbody rb)
    {
        if (rb != _rb || _exploded) return;

        _state = State.Held;
        _backOffAfterLanding = false;
        LockUpright(false);
    }

    private void OnReleased(Rigidbody rb, bool thrown)
    {
        if (rb != _rb || _exploded) return;

        _rb.linearDamping = _baseLinearDamping;
        _rb.angularDamping = _baseAngularDamping;

        _state = State.Recovering;
        _recoverTimer = thrown ? stunTime : 0f;
        _recoverElapsed = 0f;

        if (thrown) SFXManager.instance.PlaySFX(thrownSound, transform, thrownVolume);
    }

    private void UpdateRecovering()
    {
        _recoverTimer -= Time.fixedDeltaTime;
        _recoverElapsed += Time.fixedDeltaTime;
        if (_recoverTimer > 0f) return;

        //Wait until it has landed and stopped
        bool settled = OnGround() && _rb.linearVelocity.magnitude < settleSpeed && _rb.angularVelocity.magnitude < 1f;
        if (!settled && _recoverElapsed < recoverTimeout) return;

        if (Vector3.Angle(transform.up, Vector3.up) <= uprightAngle) Resume();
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
        _rb.rotation = Quaternion.FromToRotation(transform.up, Vector3.up) * _rb.rotation;
        _rb.angularVelocity = Vector3.zero;
        LockUpright(true);
        ResetStuck();

        _state = _fuseLit ? State.WindingUp : State.Seeking;
    }

    //Contact
    private void OnCollisionEnter(Collision c) { HandleContact(c.collider); }
    private void OnCollisionStay(Collision c) { HandleContact(c.collider); }
    private void OnTriggerEnter(Collider other) { HandleContact(other); }

    private void HandleContact(Collider other)
    {
        if (_exploded) return;

        if ((trapLayers.value & (1 << other.gameObject.layer)) != 0)
        {
            Explode();
            return;
        }

        if (!IsHunting()) return;

        Rigidbody prb = other.attachedRigidbody;
        if (prb != null && prb.TryGetComponent(out Pill pill)) Eat(pill);
    }

    //NavMesh
    private Vector3 WalkTarget(Vector3 pillPos)
    {
        if (!useNavMesh) return pillPos;

        _repathTimer -= Time.fixedDeltaTime;
        if (_repathTimer <= 0f)
        {
            _repathTimer = repathInterval;
            _offMesh = !IsOnNavMesh();

            //Partial paths count, the last good path is kept on a failure
            if (_offMesh) _corners = null;
            else if (Snap(FeetPos(), out Vector3 from) && Snap(pillPos, out Vector3 to)
                && NavMesh.CalculatePath(from, to, _navFilter, _path) && _path.status != NavMeshPathStatus.PathInvalid)
                _corners = _path.corners;
        }

        if (_offMesh) return (walkStraightWhenOffMesh || !requireNavMesh) ? pillPos : _rb.position;
        if (_corners == null) return requireNavMesh ? _rb.position : pillPos;

        //First corner not reached yet (corner 0 is the start)
        for (int i = 1; i < _corners.Length; i++)
        {
            Vector3 d = _corners[i] - _rb.position;
            d.y = 0f;
            if (d.magnitude > cornerReachDistance) return _corners[i];
        }

        return pillPos;
    }

    private bool Snap(Vector3 pos, out Vector3 result)
    {
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, navSnapDistance, _navFilter)
            || NavMesh.SamplePosition(pos, out hit, navSnapDistance * 4f, _navFilter))
        {
            result = hit.position;
            return true;
        }

        result = pos;
        return false;
    }

    private bool IsOnNavMesh()
    {
        Vector3 feet = FeetPos();
        if (!NavMesh.SamplePosition(feet, out NavMeshHit hit, navSnapDistance, _navFilter)) return false;

        float flat = new Vector2(hit.position.x - feet.x, hit.position.z - feet.z).magnitude;
        return flat <= offMeshHorizontal && Mathf.Abs(hit.position.y - feet.y) <= offMeshVertical;
    }

    private Vector3 FeetPos()
    {
        Vector3 feet = _rb.position;
        feet.y = _col.bounds.min.y;
        return feet;
    }

    //Helpers
    private bool IsHunting()
    {
        return _state == State.Seeking || _state == State.Airborne || _state == State.Charging || _state == State.BackingOff;
    }

    private Vector3 FlatPos()
    {
        Vector3 p = _rb.position;
        p.y = 0f;
        return p;
    }

    private void LockUpright(bool locked)
    {
        if (locked) _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        else _rb.constraints = RigidbodyConstraints.None;
    }

    //Five rays down: center and four towards the corners of its body
    private bool Grounded()
    {
        Bounds b = _col.bounds;
        float dist = b.extents.y + groundCheckMargin;
        float sx = b.extents.x * groundCheckSpread;
        float sz = b.extents.z * groundCheckSpread;

        for (int k = 0; k < 5; k++)
        {
            Vector3 origin = b.center;
            if (k > 0)
            {
                origin.x += (k == 1 || k == 2) ? sx : -sx;
                origin.z += (k == 1 || k == 3) ? sz : -sz;
            }

            int n = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, dist, groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (_groundHits[i].rigidbody != _rb) return true;
        }

        return false;
    }

    //Not moving vertically for a while counts as standing on something
    private void TrackRest()
    {
        if (_state == State.Held)
        {
            _restTimer = 0f;
            return;
        }

        _restTimer = Mathf.Abs(_rb.linearVelocity.y) < 0.05f ? _restTimer + Time.fixedDeltaTime : 0f;
    }

    private bool OnGround() => Grounded() || _restTimer >= restGroundTime;
}