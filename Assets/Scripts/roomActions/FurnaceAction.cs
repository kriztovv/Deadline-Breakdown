using UnityEngine;
using UnityEngine.Events;

public class FurnaceAction : RoomAction
{
    [SerializeField] private Vector2 fuelTimeRange = new Vector2(60f, 90f);
    [SerializeField] private float lowFuelThreshold = 40f;
    [SerializeField] private float overheatValue = 180f;
    [SerializeField] private GameObject logPrefab;
    [SerializeField] private GameObject logSpawnPlace;

    [SerializeField] private UnityEvent onOutOfFuel;
    [SerializeField] private UnityEvent onOverheat;

    private float _fuelTime;
    private bool _wasRunning;
    private bool _finished;

    public float FuelTimeLeft => _fuelTime;
    public float OverheatValue => overheatValue;

    public override bool CanTrigger() => false;

    protected override void OnBegin()
    {
        if (_finished) return;

        Transform place = logSpawnPlace.transform;
        Instantiate(logPrefab, place.position, place.rotation, place);
    }

    private void Update()
    {
        RoomActionManager manager = RoomActionManager.Instance;
        bool running = manager != null && manager.running && !AssignmentManager.Dead;

        if (!running)
        {
            _wasRunning = false;
            return;
        }

        //Fresh start value
        if (!_wasRunning)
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
            onOutOfFuel.Invoke();
            GameOver(true);
            return;
        }

        if (_fuelTime <= lowFuelThreshold && !IsActive) manager.StartAction(this);
    }

    //Called by the KillZone
    public void Burn(float seconds)
    {
        if (_finished) return;

        _fuelTime += seconds;

        if (_fuelTime >= overheatValue)
        {
            _fuelTime = overheatValue;
            onOverheat.Invoke();
            GameOver(false);
            return;
        }

        if (IsActive && _fuelTime > lowFuelThreshold) Complete();
    }

    private void GameOver(bool tooLow)
    {
        _finished = true;

        if (!IsActive) RoomActionManager.Instance.StartAction(this);
        Fail(tooLow ? "Furnace out of fuel" : "Furnace overheated");
    }
}