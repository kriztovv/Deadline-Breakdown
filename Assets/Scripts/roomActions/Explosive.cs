using UnityEngine;

// An explosive that goes off if it isn't defused in time.
// Attach it to the explosive object (it can be a prefab spawned at runtime). Once the game is running it starts itself,
// which shows the notification. The Time Limit is the time until the game over (the manager counts it, like for the other actions).
// Touching anything on the defuse layers stops the timer and the explosive goes idle.
// Touch events need a Rigidbody on at least one of the two colliders (collisions: a non-kinematic one).
public class Explosive : RoomAction
{
    [Header("Defuse")]
    [SerializeField] private LayerMask defuseLayers;             // touching anything on these layers stops the timer

    [Header("Sounds")]
    [SerializeField] private AudioClip spawnSound;               // when the explosive appears (the notification shows)
    [SerializeField, Range(0f, 1f)] private float spawnSoundVolume = 1f;

    [SerializeField] private AudioClip tickSound;                // constant, repeats while the timer is running down
    [SerializeField, Range(0f, 1f)] private float tickSoundVolume = 1f;
    [SerializeField, Min(0f)] private float tickInterval = 1f;   // seconds between ticks; 0 = the length of the clip (a continuous sound)

    [SerializeField] private AudioClip explodeSound;             // when the timer runs out
    [SerializeField, Range(0f, 1f)] private float explodeSoundVolume = 1f;

    [SerializeField] private AudioClip defusedSound;             // when it touches the defuse layers
    [SerializeField, Range(0f, 1f)] private float defusedSoundVolume = 1f;

    private bool _started;
    private bool _defused;
    private float _nextTickTime;

    [SerializeField] private ShaderPulseHighlight highlight;

    // The manager never picks this one randomly, it starts itself when it spawns
    public override bool CanTrigger() => false;

    protected override void OnBegin()
    {
        if (TimeLimit <= 0f)
            Debug.LogWarning("Explosive: set the Time Limit above 0. It is the time until the game over, with 0 the explosive never goes off", this);

        if (spawnSound != null && SFXManager.instance != null)
            SFXManager.instance.PlaySFX(spawnSound, transform, spawnSoundVolume);

        // ANIMATION: the explosive is armed (blinking light, fuse burning...)
        _nextTickTime = Time.deltaTime;   // the first tick plays right away
    }

    // The timer ran out. The manager calls Fail(), which ends up here
    protected override void OnFailed(string causeOfDeath = "Failed assignment")
    {
        if (explodeSound != null && SFXManager.instance != null)
            SFXManager.instance.PlaySFX(explodeSound, transform, explodeSoundVolume);

        // ANIMATION: the explosion at transform.position

        //GameObject.Find("controller").GetComponent<doseController>().Fail("bomb exploded");   // game over
        base.OnFailed("bomb exploded");
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (IsActive) Cancel();   // destroyed while armed: no late game over from an explosive that's gone
    }

    private void Update()
    {
        if (!_started) { TryStart(); return; }
        if (!IsActive || _defused) return;

        // The ticking is real time, so it doesn't stretch when the timeScale drops
        if (tickSound != null && SFXManager.instance != null && Time.unscaledTime >= _nextTickTime)
        {
            SFXManager.instance.PlaySFX(tickSound, transform, tickSoundVolume);
            _nextTickTime = Time.unscaledTime + (tickInterval > 0f ? tickInterval : tickSound.length);
        }
    }

    // Waits until the game is running, then shows the notification
    private void TryStart()
    {
        RoomActionManager manager = RoomActionManager.Instance;
        if (manager == null || !manager.running || AssignmentManager.Dead) return;

        _started = true;
        manager.StartAction(this);
    }

    private void OnCollisionEnter(Collision c) { TryDefuse(c.collider); }
    private void OnTriggerEnter(Collider other) { TryDefuse(other); }

    private void TryDefuse(Collider other)
    {
        if (!IsActive || _defused) return;
        if ((defuseLayers.value & (1 << other.gameObject.layer)) == 0) return;

        _defused = true;
        highlight.SetActive(false);

        if (defusedSound != null && SFXManager.instance != null)
            SFXManager.instance.PlaySFX(defusedSound, transform, defusedSoundVolume);

        // ANIMATION: the light goes off, the explosive is idle
        Complete();   // stops the timer, the notification goes
    }
}