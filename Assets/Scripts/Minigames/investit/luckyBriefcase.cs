using System.Collections.Generic;
using UnityEngine;

public class luckyBriefcase : MonoBehaviour
{
    [SerializeField] private minigameController controller;
    [SerializeField] private Collider2D triggerCollider;
    [SerializeField] private AudioClip closeSound;
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip suckLoopSound;

    private const float caseVolume = 0.9f;
    private const float suckVolume = 0.4f;
    private const float suckFadeTime = 0.25f;
    private const string pickupTag = "pickup";
    private const float pullRadius = 3f;
    private const float pullSpeed = 4f;

    private Animator _animator;
    private AudioSource _suckSource;
    private ContactFilter2D _filter;
    private readonly Collider2D[] _hits = new Collider2D[32];

    private HashSet<Rigidbody2D> _pulledBefore = new HashSet<Rigidbody2D>();
    private HashSet<Rigidbody2D> _pulledNow = new HashSet<Rigidbody2D>();

    private bool _wasRightHeld;

    private bool Pulling => controller.LeftHeld && !controller.RightHeld;

    private void Awake()
    {
        _animator = GetComponent<Animator>();

        _filter = new ContactFilter2D();
        _filter.useTriggers = true;

        _suckSource = gameObject.AddComponent<AudioSource>();
        _suckSource.clip = suckLoopSound;
        _suckSource.loop = true;
        _suckSource.playOnAwake = false;
        _suckSource.spatialBlend = 0f;
        _suckSource.volume = 0f;
    }

    private void Update()
    {
        bool rightHeld = controller.RightHeld;

        //Briefcase
        triggerCollider.enabled = !rightHeld;

        if (rightHeld != _wasRightHeld)
        {
            _wasRightHeld = rightHeld;

            if (rightHeld)
            {
                _animator.SetTrigger("caseClosing");
                SFXManager.instance.PlaySFX(closeSound, transform, caseVolume);
            }
            else
            {
                _animator.SetTrigger("caseOpening");
                SFXManager.instance.PlaySFX(openSound, transform, caseVolume);
            }
        }

        //Suck sound
        bool pulling = Pulling;

        if (pulling && !_suckSource.isPlaying) _suckSource.Play();

        float targetVolume = pulling ? suckVolume : 0f;
        float step = suckVolume / suckFadeTime * Time.unscaledDeltaTime;
        _suckSource.volume = Mathf.MoveTowards(_suckSource.volume, targetVolume, step);

        if (!pulling && _suckSource.volume <= 0f && _suckSource.isPlaying) _suckSource.Stop();
    }

    //Pulling
    private void FixedUpdate()
    {
        _pulledNow.Clear();
        if (Pulling) Pull();

        foreach (Rigidbody2D rb in _pulledBefore)
        {
            if (rb != null && !_pulledNow.Contains(rb)) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        (_pulledBefore, _pulledNow) = (_pulledNow, _pulledBefore);
    }

    private void Pull()
    {
        int count = gameObject.scene.GetPhysicsScene2D().OverlapCircle(transform.position, pullRadius, _filter, _hits);

        for (int i = 0; i < count; i++)
        {
            Collider2D col = _hits[i];
            Rigidbody2D rb = col.attachedRigidbody;

            bool isPickup = col.CompareTag(pickupTag) || (rb != null && rb.CompareTag(pickupTag));
            if (!isPickup) continue;

            if (rb != null)
            {
                if (!_pulledNow.Add(rb)) continue;

                float dx = transform.position.x - rb.position.x;
                float vx = Mathf.Clamp(dx / Time.fixedDeltaTime, -pullSpeed, pullSpeed);
                rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
            }
            else
            {
                Vector3 position = col.transform.position;
                position.x = Mathf.MoveTowards(position.x, transform.position.x, pullSpeed * Time.fixedDeltaTime);
                col.transform.position = position;
            }
        }
    }

    private void OnDisable()
    {
        triggerCollider.enabled = true;
        _suckSource.Stop();
    }
}