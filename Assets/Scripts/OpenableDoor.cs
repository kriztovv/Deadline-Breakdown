using UnityEngine;

public class OpenableDoor : MonoBehaviour
{
    private Vector3 _pivot;
    private Vector3 _startPosition;
    private Quaternion _startRotation;

    private float _minLimit;
    private float _maxLimit;
    private float _closedAngle;
    private float _angle;
    private float _targetAngle;
    private float _velocity;
    private bool _wasClosed = true;

    private bool _grabbed;
    private Vector3 _grabVector;
    private float _grabDistance;
    private float _grabAngle;
    private float _lastDelta;
    private float _unwrapped;

    private Collider[] _colliders;
    private Collider _player;
    private bool _ignoringPlayer;

    [SerializeField] private Transform hinge;
    [SerializeField] private float minAngle = 43.1f;
    [SerializeField] private float maxAngle = 141.146f;

    [SerializeField] private float followSpeed = 18f;
    [SerializeField] private float maxSpeed = 400f;
    [SerializeField] private float friction = 3f;

    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;
    [SerializeField] private float soundVolume = 0.6f;

    //Setup
    private void Awake()
    {
        _minLimit = Mathf.Min(minAngle, maxAngle);
        _maxLimit = Mathf.Max(minAngle, maxAngle);

        _startPosition = transform.position;
        _startRotation = transform.rotation;
        _pivot = transform.position;
        if (hinge != null) _pivot = hinge.position;   //hinge is optional
        _colliders = GetComponentsInChildren<Collider>();

        //Match the starting angle to the limits
        float startY = transform.localEulerAngles.y;
        float bestDistance = float.MaxValue;
        for (int turn = -1; turn <= 1; turn++)
        {
            float candidate = startY + 360f * turn;
            float distance = Mathf.Abs(candidate - Mathf.Clamp(candidate, _minLimit, _maxLimit));
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            _closedAngle = candidate;
        }
        _angle = _targetAngle = _closedAngle;
    }

    //Grabbing
    public void BeginGrab(Ray lookRay, Vector3 hitPoint, Collider player)
    {
        _grabbed = true;
        _grabDistance = Vector3.Distance(lookRay.origin, hitPoint);
        _grabVector = Vector3.ProjectOnPlane(hitPoint - _pivot, Vector3.up);
        _grabAngle = _angle;
        _targetAngle = _angle;
        _velocity = 0f;
        _lastDelta = 0f;
        _unwrapped = 0f;

        _player = player;
        SetIgnorePlayer(true);
    }

    public void UpdateGrab(Ray lookRay)
    {
        Vector3 current = Vector3.ProjectOnPlane(lookRay.GetPoint(_grabDistance) - _pivot, Vector3.up);
        if (current.sqrMagnitude < 0.0025f || _grabVector.sqrMagnitude < 0.0025f) return;   //too close to the hinge

        float delta = Vector3.SignedAngle(_grabVector, current, Vector3.up);
        _unwrapped += Mathf.DeltaAngle(_lastDelta, delta);   //no jump at 180
        _lastDelta = delta;

        _targetAngle = Mathf.Clamp(_grabAngle + _unwrapped, _minLimit, _maxLimit);
    }

    public void EndGrab()
    {
        _grabbed = false;
    }

    private void Update()
    {
        //Restore player collision once clear
        if (_ignoringPlayer && !_grabbed)
        {
            bool overlapping = false;
            foreach (Collider col in _colliders)
            {
                if (col.bounds.Intersects(_player.bounds)) overlapping = true;
            }
            if (!overlapping) SetIgnorePlayer(false);
        }

        //Movement
        float deltaTime = Time.unscaledDeltaTime;
        float previous = _angle;

        if (_grabbed)
        {
            float smoothed = Mathf.Lerp(_angle, _targetAngle, 1f - Mathf.Exp(-followSpeed * deltaTime));
            _angle = Mathf.MoveTowards(_angle, smoothed, maxSpeed * deltaTime);
            _velocity = (_angle - previous) / Mathf.Max(deltaTime, 0.0001f);
        }
        else if (Mathf.Abs(_velocity) > 0.5f)
        {
            _angle += _velocity * deltaTime;
            _velocity *= Mathf.Exp(-friction * deltaTime);

            if (_angle <= _minLimit || _angle >= _maxLimit)
            {
                _angle = Mathf.Clamp(_angle, _minLimit, _maxLimit);
                _velocity = 0f;
            }
        }
        else _velocity = 0f;

        if (Mathf.Approximately(_angle, previous)) return;

        Quaternion swing = Quaternion.AngleAxis(_angle - _closedAngle, Vector3.up);
        transform.SetPositionAndRotation(_pivot + swing * (_startPosition - _pivot), swing * _startRotation);

        //Sound
        bool closed = Mathf.Abs(_angle - _closedAngle) < 0.5f;
        if (closed == _wasClosed) return;
        _wasClosed = closed;

        AudioClip clip = openSound;
        if (closed) clip = closeSound;
        if (clip != null) SFXManager.instance.PlaySFX(clip, transform, soundVolume);   //sounds are optional
    }

    private void SetIgnorePlayer(bool ignore)
    {
        if (ignore == _ignoringPlayer) return;

        foreach (Collider col in _colliders) Physics.IgnoreCollision(col, _player, ignore);
        _ignoringPlayer = ignore;
    }
}