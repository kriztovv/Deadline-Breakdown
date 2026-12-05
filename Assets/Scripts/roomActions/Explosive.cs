using UnityEngine;

public class Explosive : RoomAction
{
    [SerializeField] private LayerMask defuseLayers;
    [SerializeField] private ShaderPulseHighlight highlight;

    [SerializeField] private AudioClip tickSound;
    [SerializeField, Min(0f)] private float tickInterval = 1f;

    [SerializeField] private AudioClip explodeSound;

    [SerializeField] private AudioClip defusedSound;

    private bool _started;
    private bool _defused;
    private float _nextTickTime;

    public override bool CanTrigger() => false;

    //Action
    protected override void OnBegin() { }

    protected override void OnFailed(string causeOfDeath = "Failed assignment")
    {
        SFXManager.instance.PlaySFX(explodeSound, transform, 1f);
        base.OnFailed("bomb exploded");
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (IsActive) Cancel();
    }

    private void Update()
    {
        //Start once the game is running
        if (!_started)
        {
            RoomActionManager manager = RoomActionManager.Instance;
            if (manager != null && manager.running && !AssignmentManager.Dead)
            {
                _started = true;
                manager.StartAction(this);
            }
            return;
        }

        if (!IsActive || _defused) return;

        //Ticking (real time)
        if (Time.unscaledTime >= _nextTickTime)
        {
            SFXManager.instance.PlaySFX(tickSound, transform, 1f);
            _nextTickTime = Time.unscaledTime + (tickInterval > 0f ? tickInterval : tickSound.length);
        }
    }

    //Defusing
    private void OnCollisionEnter(Collision c) { TryDefuse(c.collider); }
    private void OnTriggerEnter(Collider other) { TryDefuse(other); }

    private void TryDefuse(Collider other)
    {
        if (!IsActive || _defused) return;
        if ((defuseLayers.value & (1 << other.gameObject.layer)) == 0) return;

        _defused = true;
        highlight.SetActive(false);
        SFXManager.instance.PlaySFX(defusedSound, transform, 0.7f);
        Complete();
    }
}