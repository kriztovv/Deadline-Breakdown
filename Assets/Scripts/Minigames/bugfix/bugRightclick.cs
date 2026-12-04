using UnityEngine;

public class bugRightclick : MonoBehaviour
{
    public static event System.Action<bugRightclick> Eliminated;

    [SerializeField] private float launchForce = 10f;
    [SerializeField] private float sideSpread = 0.4f;
    [SerializeField] private float spinSpeed = 360f;
    [SerializeField] private AudioClip deathSound;

    private const float deathVolume = 0.2f;

    private Rigidbody2D _rb;
    private Animator animator;
    private bool _dead;

    private void Start()
    {
        _rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        GetComponent<minigameCanRightClick>().OptionSelected += OnOption;
    }

    private void OnOption(int index)
    {
        switch (index)
        {
            case 0:
                Delete();
                break;

            case 2:
                Launch();
                break;
        }
    }

    //Delete
    public void Delete()
    {
        if (_dead) return;
        _dead = true;

        GetComponent<bugChaseLucky>().StopSounds();
        SFXManager.instance.PlaySFX(deathSound, transform, deathVolume);

        Eliminated?.Invoke(this);
        // ANIMATION: evaporate
        animator.SetTrigger("evaporate");
    }

    public void OnEvaporateAnimationEnd()
    {
        Destroy(gameObject);
    }

    //Launch
    public void Launch()
    {
        GetComponent<bugChaseLucky>().Stun();

        Vector2 direction = new Vector2(Random.Range(-sideSpread, sideSpread), 1f).normalized;

        _rb.freezeRotation = false;
        _rb.linearVelocity = Vector2.zero;
        _rb.angularVelocity = Random.Range(-spinSpeed, spinSpeed);
        _rb.AddForce(direction * launchForce * _rb.mass, ForceMode2D.Impulse);
    }
}