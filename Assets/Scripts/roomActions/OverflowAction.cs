using UnityEngine;

// The water rises while the event is active and the player drowns at the top (the standard game over).
// Interact() drains it and ends the event.
// The base Time Limit is the time the water needs to reach the top, so it is also the countdown the notification shows.
public class OverflowAction : RoomAction, IRoomInteractable
{
    [Header("Water")]
    [SerializeField] private Transform water;       // rises from where it rests (keep it out of sight) up to the top point
    [SerializeField] private Transform topPoint;    // its height is where the water triggers the game over
    [SerializeField] private AnimationCurve riseCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);   // optional: how the rise is shaped over the Time Limit
    [SerializeField] private float drainDuration = 1.5f;   // seconds to drain from the top to the bottom, quick

    [Header("Look")]
    [SerializeField] private ShaderPulseHighlight highlight;   // optional, like the door in DoorKnockAction

    private float _bottomY;
    private bool _draining;

    private void Awake()
    {
        if (water != null) _bottomY = water.position.y;
    }

    // Not again while the last one is still draining
    public override bool CanTrigger()
    {
        return base.CanTrigger() && !_draining && water != null && topPoint != null;
    }

    protected override void OnBegin()
    {
        _draining = false;
        if (highlight != null) highlight.SetActive(true);
        if (TimeLimit <= 0f) Debug.LogWarning("OverflowAction: the Time Limit is 0, so the water won't rise", this);
        // ANIMATION: the water starts to bubble / the tap leaks
    }

    protected override void OnEnd()
    {
        if (highlight != null) highlight.SetActive(false);
    }

    private void Update()
    {
        if (water == null || topPoint == null) return;

        if (IsActive)
        {
            // follows the manager's countdown, which runs on world time, so it follows timeScale
            float remaining = RoomActionManager.Instance != null ? RoomActionManager.Instance.GetRemainingTime(this) : TimeLimit;
            float progress = TimeLimit > 0f ? 1f - Mathf.Clamp01(remaining / TimeLimit) : 0f;
            SetLevel(Mathf.Lerp(_bottomY, topPoint.position.y, riseCurve.Evaluate(progress)));
        }
        else if (_draining)
        {
            float speed = Mathf.Abs(topPoint.position.y - _bottomY) / Mathf.Max(0.05f, drainDuration);
            float y = Mathf.MoveTowards(water.position.y, _bottomY, speed * Time.deltaTime);   // world time as well
            SetLevel(y);
            if (Mathf.Approximately(y, _bottomY)) _draining = false;
        }
        // after a game over it simply stays where it is
    }

    private void SetLevel(float y)
    {
        Vector3 p = water.position;
        p.y = y;
        water.position = p;
    }

    // The player interacts with it
    public void Interact()
    {
        if (!IsActive || AssignmentManager.Dead) return;   // nothing to drain, or no interacting while dead

        _draining = true;
        Complete();   // ends the event: the countdown stops and the notification goes, so there's no game over
        // ANIMATION: the drain opens (and a gurgling sound)
    }
}