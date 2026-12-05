using UnityEngine;

public class BoardedDoorAction : RoomAction
{
    [SerializeField] private BoardedDoor door;
    [SerializeField] private int startsAtPlanksLeft = 2;

    private bool _wasRunning;
    private bool _finished;

    public override bool CanTrigger() => false;

    protected override void OnBegin() { }

    private void Update()
    {
        RoomActionManager manager = RoomActionManager.Instance;
        bool running = manager != null && manager.running && !AssignmentManager.Dead;

        if (!running)
        {
            _wasRunning = false;
            return;
        }

        if (!_wasRunning)
        {
            _wasRunning = true;
            _finished = false;
        }

        if (_finished) return;

        if (door == null) door = FindFirstObjectByType<BoardedDoor>();
        if (door == null) return;

        bool low = door.PlanksOnDoor <= startsAtPlanksLeft;

        if (low && !IsActive) manager.StartAction(this);
        else if (!low && IsActive) Complete();
    }

    //Called by BoardedDoor
    public void GameOver()
    {
        if (_finished) return;
        _finished = true;

        if (!IsActive) RoomActionManager.Instance.StartAction(this);
        Fail("<i>they</i> got in");
    }
}