using UnityEngine;

public class HeldItemHints : MonoBehaviour
{
    private const float FadeSpeed = 8f;

    [SerializeField] private PickupController pickup;
    [SerializeField] private CanvasGroup heldGroup;
    [SerializeField] private GameObject eatLine;

    private void Start()
    {
        heldGroup.alpha = 0f;
        eatLine.SetActive(false);
    }

    //Hint fading
    private void Update()
    {
        Rigidbody held = pickup.Held;
        float targetAlpha = 0f;

        if (held != null)
        {
            targetAlpha = 1f;
            eatLine.SetActive(held.TryGetComponent(out Pill _));
        }

        heldGroup.alpha = Mathf.MoveTowards(heldGroup.alpha, targetAlpha, FadeSpeed * Time.deltaTime);
    }
}