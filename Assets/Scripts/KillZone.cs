using UnityEngine;

public class KillZone : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null) return;

        bool isPill = rb.TryGetComponent(out Pill _);
        bool isEater = rb.TryGetComponent(out PillEaterActionEntity eater);
        if (!isPill && !isEater) return;

        // let go of it first if the player is holding it, so the pickup script doesn't keep a dead reference
        PickupController pickup = FindFirstObjectByType<PickupController>();
        if (pickup != null && pickup.Held == rb) pickup.ForgetHeld();

        if (isEater) eater.Despawn();   // thrown out of the window: gone, no explosion
        else Destroy(rb.gameObject);
    }
}