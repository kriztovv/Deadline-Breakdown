using UnityEngine;

public class luckyWalk : MonoBehaviour
{
    [SerializeField] private Transform center;
    [SerializeField] private float walkSpeed = 1.2f;
    [SerializeField] private float startWalkDistance = 0.3f;

    private const float steering = 10f;
    private const float stopDistance = 0.1f;

    private Rigidbody2D _rb;
    private Animator animator;
    private bool _walking;
    private float _homeX;

    private float CenterX => center != null ? center.position.x : _homeX;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        _homeX = transform.position.x;
    }

    private void FixedUpdate()
    {
        //Dragged
        if (TryGetComponent<TargetJoint2D>(out _))
        {
            SetWalking(false);
            return;
        }

        //Walking
        float dx = CenterX - _rb.position.x;
        float distance = Mathf.Abs(dx);

        if (_walking && distance <= stopDistance) SetWalking(false);
        else if (!_walking && distance > startWalkDistance) SetWalking(true);

        // ANIMATION: face the direction of travel
        float direction = Mathf.Sign(dx);
        transform.localScale = new Vector3(direction, 1f, 1f);

        float targetSpeed = _walking ? direction * walkSpeed : 0f;
        float error = targetSpeed - _rb.linearVelocity.x;
        _rb.AddForce(new Vector2(error * _rb.mass * steering, 0f));
    }

    private void SetWalking(bool walking)
    {
        if (_walking == walking) return;
        _walking = walking;

        // ANIMATION: idle / walk
        animator.SetBool("walking", walking);
    }
}