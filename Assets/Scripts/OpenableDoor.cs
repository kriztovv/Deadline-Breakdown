using UnityEngine;

public class OpenableDoor : MonoBehaviour
{
    [Header("Hinge")]
    [SerializeField] private Transform hinge;   // empty marker on the hinge edge; empty = rotate around this object's pivot

    [Header("Limits (door's local Y rotation in degrees, negatives allowed)")]
    [SerializeField] private float minAngle = 43.1f;
    [SerializeField] private float maxAngle = 141.146f;

    [Header("Feel")]
    [SerializeField] private float followSpeed = 18f;
    [SerializeField] private float maxSpeed = 400f;      // degrees per second while dragging
    [SerializeField] private float friction = 3f;

    [Header("Sound (optional)")]
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 0.6f;

    private Vector3 _pivot, _startPos, _startVec;
    private Quaternion _startRot;
    private Collider[] _myColliders;
    private Collider _player;
    private float _lo, _hi, _closedAngle, _angle, _target, _startAngle, _velocity;
    private float _grabDistance, _lastDelta, _unwrapped;
    private bool _grabbed, _ignoring, _wasClosed = true;

    private void Awake()
    {
        _lo = Mathf.Min(minAngle, maxAngle);
        _hi = Mathf.Max(minAngle, maxAngle);

        _startPos = transform.position;
        _startRot = transform.rotation;
        _pivot = hinge != null ? hinge.position : transform.position;
        _myColliders = GetComponentsInChildren<Collider>();

        _closedAngle = MatchToLimits(transform.localEulerAngles.y);
        _angle = _target = _closedAngle;
    }

    private float MatchToLimits(float y)
    {
        float best = y, bestDistance = float.MaxValue;
        for (int i = -1; i <= 1; i++)
        {
            float c = y + 360f * i;
            float d = c < _lo ? _lo - c : (c > _hi ? c - _hi : 0f);
            if (d < bestDistance) { bestDistance = d; best = c; }
        }
        return best;
    }

    public void BeginGrab(Ray lookRay, Vector3 hitPoint, Collider player)
    {
        _grabbed = true;
        _grabDistance = Vector3.Distance(lookRay.origin, hitPoint);
        _startVec = Flat(hitPoint - _pivot);
        _startAngle = _angle;
        _target = _angle;
        _velocity = 0f;
        _lastDelta = 0f;
        _unwrapped = 0f;

        _player = player;
        SetIgnorePlayer(true);   // the door can't shove the player around while it's being dragged
    }

    public void UpdateGrab(Ray lookRay)
    {
        // the point you're "holding": same distance as when you grabbed it, along where you're looking now
        Vector3 vec = Flat(lookRay.GetPoint(_grabDistance) - _pivot);
        if (vec.sqrMagnitude < 0.0025f || _startVec.sqrMagnitude < 0.0025f) return;   // too close to the hinge axis

        float delta = Vector3.SignedAngle(_startVec, vec, Vector3.up);
        _unwrapped += Mathf.DeltaAngle(_lastDelta, delta);   // continuous, no jump at +-180
        _lastDelta = delta;

        _target = Mathf.Clamp(_startAngle + _unwrapped, _lo, _hi);
    }

    public void EndGrab() => _grabbed = false;

    private void Update()
    {
        // turn collisions with the player back on once they no longer overlap
        if (_ignoring && !_grabbed && !OverlapsPlayer()) SetIgnorePlayer(false);

        float dt = Time.unscaledDeltaTime;
        float previous = _angle;

        if (_grabbed)
        {
            float smoothed = Mathf.Lerp(_angle, _target, 1f - Mathf.Exp(-followSpeed * dt));
            _angle = Mathf.MoveTowards(_angle, smoothed, maxSpeed * dt);   // a flick can't teleport the door
            _velocity = (_angle - previous) / Mathf.Max(dt, 0.0001f);
        }
        else if (Mathf.Abs(_velocity) > 0.5f)
        {
            _angle += _velocity * dt;
            _velocity *= Mathf.Exp(-friction * dt);

            if (_angle <= _lo || _angle >= _hi)
            {
                _angle = Mathf.Clamp(_angle, _lo, _hi);
                _velocity = 0f;
            }
        }
        else _velocity = 0f;

        if (Mathf.Approximately(_angle, previous)) return;

        Quaternion q = Quaternion.AngleAxis(_angle - _closedAngle, Vector3.up);
        transform.SetPositionAndRotation(_pivot + q * (_startPos - _pivot), q * _startRot);

        bool closed = Mathf.Abs(_angle - _closedAngle) < 0.5f;
        if (closed != _wasClosed)
        {
            _wasClosed = closed;
            AudioClip clip = closed ? closeSound : openSound;
            if (clip != null && SFXManager.instance != null)
                SFXManager.instance.PlaySFX(clip, transform, soundVolume);
        }
    }

    private void SetIgnorePlayer(bool ignore)
    {
        if (_player == null || ignore == _ignoring) return;
        foreach (Collider c in _myColliders)
            if (c != null) Physics.IgnoreCollision(c, _player, ignore);
        _ignoring = ignore;
    }

    private bool OverlapsPlayer()
    {
        if (_player == null) return false;
        foreach (Collider c in _myColliders)
            if (c != null && c.bounds.Intersects(_player.bounds)) return true;
        return false;
    }

    private Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);
}