using UnityEngine;

// The door's planks are running out. The action (notification) is active while the door has this many planks or fewer,
// and it goes away once the player has put enough back.
// The bangs and the planks are handled by BoardedDoor, which also starts the game over (a bang with no planks left) through GameOver().
// Add it to the RoomActionManager's Actions list, like the other actions.
public class BoardedDoorAction : RoomAction
{
    [SerializeField] private BoardedDoor door;               // empty = found in the scene
    [SerializeField] private int startsAtPlanksLeft = 2;     // active while the door has this many planks or fewer

    private bool _wasRunning;
    private bool _finished;

    // The manager never picks this one randomly, it starts itself when the door is low on planks
    public override bool CanTrigger() => false;

    protected override void OnBegin()
    {
        if (TimeLimit > 0f)
            Debug.LogWarning("BoardedDoorAction: set the Time Limit to 0. The game over comes from a bang with no planks left, not from the manager's timer", this);

        // ANIMATION: the door creaks, a warning that it's getting weak
    }

    protected override void OnEnd()
    {
        // ANIMATION: the door is held again
    }

    private void Update()
    {
        RoomActionManager manager = RoomActionManager.Instance;
        bool running = manager != null && manager.running && !AssignmentManager.Dead;

        if (!running) { _wasRunning = false; return; }

        if (!_wasRunning)   // the game just started
        {
            _wasRunning = true;
            _finished = false;
        }

        if (_finished) return;

        if (door == null)
        {
            door = FindFirstObjectByType<BoardedDoor>();
            if (door == null) return;
        }

        bool low = door.PlanksOnDoor <= startsAtPlanksLeft;

        if (low && !IsActive) manager.StartAction(this);   // the notification
        else if (!low && IsActive) Complete();             // enough planks again, the notification goes
    }

    // Called by BoardedDoor when a bang happens and there are no planks left
    public void GameOver()
    {
        if (_finished) return;
        _finished = true;

        // Fail() only works on an active action
        RoomActionManager manager = RoomActionManager.Instance;
        if (!IsActive && manager != null) manager.StartAction(this);
        Fail("<i>they</i> got in");   // stops the other actions and calls doseController.Fail()
    }
}