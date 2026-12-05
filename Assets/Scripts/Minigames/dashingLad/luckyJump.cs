using UnityEngine;

public class luckyJump : MonoBehaviour
{
    private enum State { Idle, Walk, Run, Jump, Fall, Land }

    [SerializeField] private AudioClip jumpSound;
    [SerializeField] private KeyCode[] jumpKeys = { KeyCode.Space, KeyCode.W, KeyCode.UpArrow };
    [SerializeField] private float jumpBufferTime = 0.12f;
    [SerializeField] private float coyoteTime = 0.08f;
    [SerializeField] private float jumpSpeed = 12f;
    [SerializeField] private float gravity = 35f;
    [SerializeField] private float jumpCutSpeed = 4f;

    [SerializeField] private dashingLad game;
    [SerializeField] private float runSpeed = 4f;
    [SerializeField] private float landTime = 0.15f;

    private const float jumpVolume = 0.1f;
    private const float maxFallSpeed = 25f;
    private const float groundCheckDistance = 0.8f;

    private Rigidbody2D _rb;
    private Animator _animator;
    private ContactFilter2D _groundFilter;
    private readonly RaycastHit2D[] _hits = new RaycastHit2D[4];

    private State _state = State.Idle;
    private bool _grounded;
    private bool _jumpHeld;
    private float _jumpBuffer;
    private float _coyote;
    private float _landTimer;

    public bool IsGrounded => _grounded;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _animator = GetComponent<Animator>();

        _groundFilter = new ContactFilter2D();
        _groundFilter.useTriggers = false;
    }

    private void OnEnable()
    {
        MonitorInput.OnKeyDown += OnKey;
        MonitorInput.OnInteraction += OnInteraction;
    }

    private void OnDisable()
    {
        MonitorInput.OnKeyDown -= OnKey;
        MonitorInput.OnInteraction -= OnInteraction;
    }

    //Input
    private void OnKey(KeyCode key)
    {
        if (System.Array.IndexOf(jumpKeys, key) >= 0) QueueJump();
    }

    private void OnInteraction(MonitorInteraction interaction)
    {
        if (interaction == MonitorInteraction.PrimaryDown) QueueJump();
    }

    private void QueueJump()
    {
        if (game.IsFinished) return;
        _jumpBuffer = jumpBufferTime;
    }

    //Jumping
    private void FixedUpdate()
    {
        float vy = _rb.linearVelocity.y;

        _grounded = vy <= 1f && CheckGround();
        _animator.SetBool("inAir", !_grounded);
        if (_grounded) _coyote = coyoteTime;

        if (_jumpBuffer > 0f && _coyote > 0f)
        {
            vy = jumpSpeed;
            _jumpBuffer = 0f;
            _coyote = 0f;
            _grounded = false;
            SFXManager.instance.PlaySFX(jumpSound, transform, jumpVolume);
        }
        else
        {
            if (!_jumpHeld && vy > jumpCutSpeed) vy = jumpCutSpeed;

            vy -= gravity * Time.fixedDeltaTime;
            vy = Mathf.Max(vy, -maxFallSpeed);
        }

        _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, vy);
    }

    private bool CheckGround()
    {
        int count = _rb.Cast(Vector2.down, _groundFilter, _hits, groundCheckDistance);
        for (int i = 0; i < count; i++)
        {
            if (_hits[i].normal.y > 0.5f) return true;
        }
        return false;
    }

    //Timers and animation states
    private void Update()
    {
        _jumpHeld = Input.GetMouseButton(0);
        foreach (KeyCode key in jumpKeys)
        {
            if (Input.GetKey(key)) _jumpHeld = true;
        }

        _jumpBuffer -= Time.deltaTime;
        _coyote -= Time.deltaTime;
        _landTimer -= Time.deltaTime;

        UpdateState();
    }

    private void UpdateState()
    {
        State wanted;

        if (!_grounded)
        {
            wanted = _rb.linearVelocity.y > 0f ? State.Jump : State.Fall;
        }
        else if (_state == State.Jump || _state == State.Fall)
        {
            wanted = State.Land;
            _landTimer = landTime;
        }
        else if (_state == State.Land && _landTimer > 0f)
        {
            wanted = State.Land;
        }
        else
        {
            float speed = game.ScrollSpeed;

            if (speed < 0.05f) wanted = State.Idle;
            else if (speed < runSpeed) wanted = State.Walk;
            else wanted = State.Run;
        }

        _state = wanted;
    }
}