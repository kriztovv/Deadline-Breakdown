using UnityEngine;

public class OverflowAction : RoomAction, IRoomInteractable
{
    [SerializeField] private Transform water;
    [SerializeField] private Transform topPoint;
    [SerializeField] private AnimationCurve riseCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [SerializeField] private float drainDuration = 1.5f;
    [SerializeField] private ShaderPulseHighlight highlight;

    private float _bottomY;
    private bool _draining;

    protected override string DefaultCauseOfDeath => "Drowned!";

    private void Awake()
    {
        _bottomY = water.position.y;
    }

    public override bool CanTrigger() => base.CanTrigger() && !_draining;

    protected override void OnBegin()
    {
        _draining = false;
        highlight.SetActive(true);
    }

    protected override void OnEnd()
    {
        highlight.SetActive(false);
    }

    private void Update()
    {
        //Rise
        if (IsActive)
        {
            float remaining = RoomActionManager.Instance.GetRemainingTime(this);
            float progress = 1f - Mathf.Clamp01(remaining / TimeLimit);
            SetLevel(Mathf.Lerp(_bottomY, topPoint.position.y, riseCurve.Evaluate(progress)));
        }
        //Drain
        else if (_draining)
        {
            float speed = Mathf.Abs(topPoint.position.y - _bottomY) / drainDuration;
            float y = Mathf.MoveTowards(water.position.y, _bottomY, speed * Time.deltaTime);
            SetLevel(y);
            if (Mathf.Approximately(y, _bottomY)) _draining = false;
        }
    }

    private void SetLevel(float y)
    {
        Vector3 position = water.position;
        position.y = y;
        water.position = position;
    }

    public void Interact()
    {
        if (!IsActive || AssignmentManager.Dead) return;

        _draining = true;
        Complete();
    }
}