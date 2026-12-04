using System.Collections;
using UnityEngine;

public class molecule : MonoBehaviour
{
    public enum ShotEvent { Launched, Hit, TimedOut }

    public event System.Action<molecule> ShotFinished;
    public static event System.Action<molecule> AnyPopped;
    public event System.Action<molecule, ShotEvent> ShotEventRaised;

    [SerializeField] private Color moleculeColor = Color.white;
    [SerializeField] private float delay = 0.25f;
    [SerializeField] private CapsuleCollider2D neighbourTrigger;
    [SerializeField] private LayerMask neighbourLayers = ~0;
    [SerializeField] private bool gravityOn = false;
    [SerializeField] private Transform gravityTarget;
    [SerializeField] private float gravityStrength = 20f;
    [SerializeField] private float settleTime = 2f;
    [SerializeField] private float maxFlightTime = 8f;

    private enum ShotState { None, Waiting, Flying, Settling }

    private Rigidbody2D _rb;
    private ContactFilter2D _filter;
    private readonly Collider2D[] _hits = new Collider2D[32];
    private bool _popping;

    private ShotState _shotState = ShotState.None;
    private Vector2 _shotVelocity;

    public bool InMass => _shotState == ShotState.None || _shotState == ShotState.Settling;
    public bool IsWaiting => _shotState == ShotState.Waiting;

    private void Awake()
    {
        gravityTarget = GameObject.Find("minigameController").transform;
        _rb = GetComponent<Rigidbody2D>();
        _rb.gravityScale = 0f;

        _filter = new ContactFilter2D();
        _filter.SetLayerMask(neighbourLayers);
        _filter.useTriggers = true;
    }

    //Gravity
    private void FixedUpdate()
    {
        if (_shotState == ShotState.Flying)
        {
            _rb.linearVelocity = _shotVelocity;
            return;
        }

        if (!gravityOn) return;

        Vector2 direction = (Vector2)gravityTarget.position - _rb.position;
        _rb.AddForce(direction.normalized * gravityStrength * _rb.mass);
    }

    public void SetGravity(bool on) { gravityOn = on; }
    public void SetGravity(bool on, Transform target) { gravityOn = on; gravityTarget = target; }

    //Popping
    public void Pop(bool wait = true)
    {
        if (_popping) return;
        _popping = true;
        StartCoroutine(PopRoutine(wait));
    }

    private IEnumerator PopRoutine(bool wait)
    {
        // ANIMATION: shake or glow while waiting
        if (wait) yield return new WaitForSeconds(delay);

        int count = neighbourTrigger.Overlap(_filter, _hits);
        for (int i = 0; i < count; i++)
        {
            molecule other = _hits[i].GetComponentInParent<molecule>();
            if (other == null || other == this) continue;

            if (SameColor(other)) other.Pop();
        }

        AnyPopped?.Invoke(this);
        FinishShot();
        // ANIMATION: pop effect
        Destroy(gameObject);
    }

    private bool SameColor(molecule other)
    {
        Color a = moleculeColor, b = other.moleculeColor;
        return Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
    }

    //Shot
    public void PrepareAsShot(Transform gravityCenter)
    {
        _shotState = ShotState.Waiting;
        gravityOn = false;
        gravityTarget = gravityCenter;
        _rb.bodyType = RigidbodyType2D.Kinematic;
    }

    public void Launch(Vector2 direction, float speed)
    {
        if (_shotState != ShotState.Waiting) return;

        _shotState = ShotState.Flying;
        _rb.bodyType = RigidbodyType2D.Dynamic;
        _shotVelocity = direction.normalized * speed;
        StartCoroutine(FlightRoutine());
        ShotEventRaised?.Invoke(this, ShotEvent.Launched);
    }

    private IEnumerator FlightRoutine()
    {
        yield return new WaitForSeconds(maxFlightTime);
        if (_shotState != ShotState.Flying) yield break;

        ShotEventRaised?.Invoke(this, ShotEvent.TimedOut);
        FinishShot();
        // ANIMATION: fade out
        Destroy(gameObject);
    }

    private void OnCollisionEnter2D(Collision2D c) { if (_shotState != ShotState.None) ShotContact(c); }
    private void OnCollisionStay2D(Collision2D c) { if (_shotState == ShotState.Settling) ShotContact(c); }

    private void ShotContact(Collision2D c)
    {
        molecule other = c.collider.GetComponentInParent<molecule>();
        if (other == null || other == this) return;

        if (_shotState == ShotState.Flying) BeginSettle();
        if (_shotState == ShotState.Settling && SameColor(other)) Pop(false);
    }

    private void BeginSettle()
    {
        ShotEventRaised?.Invoke(this, ShotEvent.Hit);
        _shotState = ShotState.Settling;
        gravityOn = true;
        StartCoroutine(SettleRoutine());
    }

    private IEnumerator SettleRoutine()
    {
        yield return new WaitForSeconds(settleTime);
        if (_shotState == ShotState.Settling) FinishShot();
    }

    private void FinishShot()
    {
        if (_shotState == ShotState.None) return;

        _shotState = ShotState.None;
        ShotFinished?.Invoke(this);
    }
}