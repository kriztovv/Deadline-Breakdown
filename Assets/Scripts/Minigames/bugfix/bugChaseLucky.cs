using System.Collections;
using UnityEngine;

public class bugChaseLucky : MonoBehaviour
{
    private enum State { Approach, Charge, Lunge, Retreat }

    [SerializeField] private float approachSpeed = 1.5f;
    [SerializeField] private float retreatSpeed = 3f;
    [SerializeField] private float recoverTime = 1.5f;
    [SerializeField] private bool horizontalOnly;

    [SerializeField] private float chargeDistance = 2.5f;
    [SerializeField] private float chargeTime = 0.8f;
    [SerializeField] private float lungeSpeed = 12f;
    [SerializeField] private float lungeTime = 0.4f;
    [SerializeField] private float lungeUpward = 0.5f;
    [SerializeField] private float retreatTime = 5f;
    [SerializeField] private GameObject errorBox;
    [SerializeField] private bugfix bugFixScript;

    [SerializeField] private AudioClip walkLoopSound;
    [SerializeField] private AudioClip jumpSound;

    private const float steering = 8f;
    private const float faceDeadzone = 0.05f;
    private const float walkVolume = 0.1f;
    private const float jumpVolume = 1f;

    private Rigidbody2D _rb;
    private Animator animator;
    private SpriteRenderer _sprite;
    private BoxCollider2D _collider;
    private AudioSource _walkSource;
    private Transform _lucky;

    private State _state;
    private float _stateEnd;
    private Vector2 _lungeDirection;
    private float _pausedUntil;
    private bool _wasHeld;
    private bool _silenced;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        _sprite = GetComponentInChildren<SpriteRenderer>();
        _collider = GetComponent<BoxCollider2D>();

        _walkSource = gameObject.AddComponent<AudioSource>();
        _walkSource.clip = walkLoopSound;
        _walkSource.loop = true;
        _walkSource.playOnAwake = false;
        _walkSource.spatialBlend = 0f;
        _walkSource.volume = walkVolume;
    }

    private void Start()
    {
        _lucky = GameObject.Find("Lucky").transform;
        SetState(State.Approach);
    }

    //Behaviour
    private void FixedUpdate()
    {
        bool held = TryGetComponent<TargetJoint2D>(out _);

        if (held != _wasHeld)
        {
            _wasHeld = held;

            if (held) Interrupt();
            else _pausedUntil = Time.time + recoverTime;
        }

        bool idle = held || Time.time < _pausedUntil;
        SetWalkSound(!idle && !_silenced && (_state == State.Approach || _state == State.Retreat));
        if (idle) return;

        Vector2 toLucky = (Vector2)_lucky.position - _rb.position;
        Vector2 direction = toLucky;
        if (horizontalOnly) direction.y = 0f;
        direction.Normalize();

        switch (_state)
        {
            case State.Approach:
                Face(toLucky.x);
                Steer(direction * approachSpeed);
                if (toLucky.magnitude <= chargeDistance) SetState(State.Charge);
                break;

            case State.Charge:
                Face(toLucky.x);
                Steer(Vector2.zero);
                if (Time.time >= _stateEnd)
                {
                    _lungeDirection = (toLucky.normalized + Vector2.up * lungeUpward).normalized;
                    SetState(State.Lunge);
                }
                break;

            case State.Lunge:
                Face(_lungeDirection.x);
                if (Time.time >= _stateEnd) SetState(State.Approach);
                break;

            case State.Retreat:
                Face(-toLucky.x);
                Steer(-direction * retreatSpeed);
                if (Time.time >= _stateEnd) SetState(State.Approach);
                break;
        }
    }

    private void SetState(State next)
    {
        _state = next;

        switch (next)
        {
            case State.Approach:
                // ANIMATION: walking loop
                animator.SetBool("walking", true);
                break;

            case State.Charge:
                _stateEnd = Time.time + chargeTime;
                // ANIMATION: charge-up
                animator.SetBool("walking", false);
                animator.SetTrigger("jump");
                break;

            case State.Lunge:
                _stateEnd = Time.time + lungeTime;
                _rb.linearVelocity = _lungeDirection * lungeSpeed;

                //Collider off to jump up through the error box
                if (transform.localPosition.y <= errorBox.transform.localPosition.y)
                {
                    _collider.enabled = false;
                    StartCoroutine(EnableCollider());
                }

                SFXManager.instance.PlaySFX(jumpSound, transform, jumpVolume);
                // ANIMATION: jump
                break;

            case State.Retreat:
                _stateEnd = Time.time + retreatTime;
                // ANIMATION: hit reaction, scared run
                animator.SetBool("walking", true);
                break;
        }
    }

    private void Steer(Vector2 desiredVelocity)
    {
        Vector2 error = desiredVelocity - _rb.linearVelocity;
        if (horizontalOnly) error.y = 0f;
        _rb.AddForce(error * (_rb.mass * steering));
    }

    private void Face(float directionX)
    {
        if (Mathf.Abs(directionX) < faceDeadzone) return;
        _sprite.flipX = directionX < 0f;
    }

    private IEnumerator EnableCollider()
    {
        yield return new WaitForSeconds(0.2f);
        _collider.enabled = true;
    }

    //Interruptions
    public void Stun()
    {
        Interrupt();
        _pausedUntil = Time.time + recoverTime;
    }

    private void Interrupt()
    {
        if (_state == State.Charge || _state == State.Lunge) SetState(State.Approach);
    }

    //Hitting Lucky
    private void OnCollisionEnter2D(Collision2D c) => TryHit(c.collider.transform);
    private void OnTriggerEnter2D(Collider2D c) => TryHit(c.transform);

    private void TryHit(Transform other)
    {
        if (_state != State.Lunge || !other.IsChildOf(_lucky)) return;

        // ANIMATION: impact
        _lucky.GetComponent<luckyRightclick>().Hurt();
        bugFixScript.perfect = false;
        AssignmentManager.Instance.Worsen("IT");
        SetState(State.Retreat);
    }

    //Sound
    private void SetWalkSound(bool on)
    {
        if (on && !_walkSource.isPlaying) _walkSource.Play();
        else if (!on && _walkSource.isPlaying) _walkSource.Stop();
    }

    public void StopSounds()
    {
        _silenced = true;
        SetWalkSound(false);
    }

    private void OnDisable() => SetWalkSound(false);
}