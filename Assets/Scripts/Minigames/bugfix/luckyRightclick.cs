using System.Collections;
using UnityEngine;

public class luckyRightclick : MonoBehaviour
{
    [SerializeField] private float radius = 3f;
    [SerializeField] private float eliminateDelay = 0.6f;
    [SerializeField] private AudioClip fireSound;
    [SerializeField] private AudioClip hurtSound;

    private const int menuOption = 1;
    private const float fireCooldown = 5f;
    private const float fireVolume = 1f;
    private const float hurtVolume = 1f;

    private ContactFilter2D _filter;
    private readonly Collider2D[] _hits = new Collider2D[32];
    private bool _fireCharged = true;
    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();

        _filter = new ContactFilter2D();
        _filter.useTriggers = true;
    }

    private void Start()
    {
        GetComponent<minigameCanRightClick>().OptionSelected += OnOption;
    }

    private void OnOption(int index)
    {
        if (index == menuOption) EliminateNearby();
    }

    //Fire
    public void EliminateNearby()
    {
        if (!_fireCharged) return;
        _fireCharged = false;

        animator.SetTrigger("fire");
        SFXManager.instance.PlaySFX(fireSound, transform, fireVolume);
        StartCoroutine(Fire());
    }

    private IEnumerator Fire()
    {
        yield return new WaitForSeconds(eliminateDelay);

        int count = gameObject.scene.GetPhysicsScene2D().OverlapCircle(transform.position, radius, _filter, _hits);

        for (int i = 0; i < count; i++)
        {
            bugRightclick bug = _hits[i].GetComponentInParent<bugRightclick>();
            if (bug != null) bug.Delete();
        }

        yield return new WaitForSeconds(fireCooldown - eliminateDelay);
        _fireCharged = true;
    }

    public void OnFireAnimationEnd()
    {
        GetComponentInChildren<ParticleSystem>().Play();
    }

    //Hurt
    public void Hurt()
    {
        animator.SetTrigger("hurt");
        SFXManager.instance.PlaySFX(hurtSound, transform, hurtVolume);
    }
}