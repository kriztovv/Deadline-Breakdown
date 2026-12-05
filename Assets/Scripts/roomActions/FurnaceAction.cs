using UnityEngine;
using UnityEngine.Events;

// The furnace needs fuel. The fuel value counts down every second and burned fuel adds to it.
//   0           = out of fuel, game over
//   1 - 40      = low fuel: the room action (notification) is active
//   41 - 179    = nothing
//   180 or more = overheating, game over
// Add it to the RoomActionManager's Actions list, like the other actions.
public class FurnaceAction : RoomAction
{
    [Header("Fuel countdown (follows timeScale)")]
    [SerializeField] private Vector2 fuelTimeRange = new Vector2(60f, 90f);   // the value at the start of a game, random in this range
    [SerializeField] private float lowFuelThreshold = 40f;                    // at or below this the low fuel action starts
    [SerializeField] private float overheatValue = 180f;                      // reaching this is a game over
    [SerializeField] private GameObject logPrefab;
    [SerializeField] private GameObject logSpawnPlace;
    
    [Header("Game over (hook the game over up here)")]
    [SerializeField] private UnityEvent onOutOfFuel;
    [SerializeField] private UnityEvent onOverheat;

    private float _fuelTime;
    private bool _wasRunning;
    private bool _finished;

    public float FuelTimeLeft => _fuelTime;       // for the gauge
    public float OverheatValue => overheatValue;  // the top of the gauge

    // The manager never picks this one randomly, it starts itself when the fuel gets low
    public override bool CanTrigger() => false;

    protected override void OnBegin()
    {
        if (TimeLimit > 0f)
            Debug.LogWarning("FurnaceAction: set the Time Limit to 0. The game over now comes from the fuel value reaching 0, not from the manager's timer", this);
        
        if (!_finished) SpawnLog();
    }

    private void SpawnLog()
    {
        if (logPrefab == null || logSpawnPlace == null)
        {
            Debug.LogWarning("FurnaceAction: assign the log prefab and the log spawn place", this);
            return;
        }

        Transform place = logSpawnPlace.transform;
        Instantiate(logPrefab, place.position, place.rotation, place);   // child of the spawn place, so it lands in the right scene
    }
    
    protected override void OnEnd()
    {
        // ANIMATION: the fire is back to normal
    }

    private void Update()
    {
        RoomActionManager manager = RoomActionManager.Instance;
        bool running = manager != null && manager.running && !AssignmentManager.Dead;

        if (!running) { _wasRunning = false; return; }

        if (!_wasRunning)   // the game just started: a fresh start value
        {
            _wasRunning = true;
            _finished = false;
            _fuelTime = Random.Range(fuelTimeRange.x, fuelTimeRange.y);
        }

        if (_finished) return;

        _fuelTime -= Time.deltaTime;

        if (_fuelTime <= 0f)
        {
            _fuelTime = 0f;
            onOutOfFuel?.Invoke();   // optional extra effect (sound, animation)
            GameOver();
            return;
        }

        if (_fuelTime <= lowFuelThreshold && !IsActive)
            manager.StartAction(this);   // the low fuel notification
    }
    
    private void GameOver()
    {
        _finished = true;

        // Fail() only works on an active action, and at 180 the low fuel notification isn't up
        if (!IsActive) RoomActionManager.Instance.StartAction(this);
        Fail("furnace ran out of fuel");   // stops the other actions and calls doseController.Fail()
    }

    // Called by the KillZone when fuel is burned
    public void Burn(float seconds)
    {
        if (_finished) return;

        _fuelTime += seconds;

        if (_fuelTime >= overheatValue)
        {
            _fuelTime = overheatValue;
            onOverheat?.Invoke();    // optional extra effect
            GameOver();
            return;
        }

        // back above the low fuel range: the notification goes
        if (IsActive && _fuelTime > lowFuelThreshold) Complete();
        // ANIMATION: the flames flare up
    }
}