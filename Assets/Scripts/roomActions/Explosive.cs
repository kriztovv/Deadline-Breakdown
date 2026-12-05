using System.Collections;
using UnityEngine;

public class Explosive : RoomAction
{
    [SerializeField] private LayerMask defuseLayers;
    [SerializeField] private ShaderPulseHighlight highlight;

    [SerializeField] private AudioClip tickSound;
    [SerializeField, Min(0f)] private float tickInterval = 1f;

    [SerializeField] private AudioClip explodeSound;

    [SerializeField] private AudioClip defusedSound;

    [Header("Explosion")]
    [SerializeField] private ParticleSystem explosionParticles;
    [SerializeField, Min(0f)] private float deathDelay = 1f;

    [Header("Fuse")]
    [SerializeField] private ParticleSystem fuseSparks;
    [Tooltip("Optional. If empty, the MeshRenderer on the same object as Fuse Sparks is used.")]
    [SerializeField] private MeshRenderer fuseMesh;

    private bool _started;
    private bool _defused;
    private bool _exploding;
    private float _nextTickTime;

    public override bool CanTrigger() => false;

    //Action
    protected override void OnBegin() { }

    protected override void OnFailed(string causeOfDeath = "Failed assignment")
    {
        //Guard against being called twice while the delay is running
        if (_exploding) return;
        _exploding = true;

        //Explosion happens immediately
        StopSparks();
        HideFuseMesh();
        if (highlight != null) highlight.SetActive(false);
        SFXManager.instance.PlaySFX(explodeSound, transform, 1f);
        if (explosionParticles != null) explosionParticles.Play();

        //Everything else (death sequence etc.) happens after the delay
        StartCoroutine(DelayedFail());
    }

    private IEnumerator DelayedFail()
    {
        yield return new WaitForSecondsRealtime(deathDelay);
        base.OnFailed("Bomb exploded");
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

        if (!IsActive || _defused || _exploding) return;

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
        if (!IsActive || _defused || _exploding) return;
        if ((defuseLayers.value & (1 << other.gameObject.layer)) == 0) return;

        _defused = true;
        highlight.SetActive(false);
        StopSparks();
        SFXManager.instance.PlaySFX(defusedSound, transform, 0.7f);
        Complete();
    }

    private void HideFuseMesh()
    {
        if (fuseMesh == null && fuseSparks != null)
            fuseMesh = fuseSparks.GetComponent<MeshRenderer>();

        if (fuseMesh != null)
            fuseMesh.enabled = false;
    }

    private void StopSparks()
    {
        if (fuseSparks != null)
            fuseSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
}