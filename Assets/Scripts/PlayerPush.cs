using UnityEngine;

public class PlayerPush : MonoBehaviour
{
    [SerializeField] private float pushSpeed = 3f;
    [SerializeField] private float maxPushMass = 15f;
    [SerializeField] private float massInfluence = 1f;   //0 = mass ignored

    //Pushing props
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Rigidbody rb = hit.collider.attachedRigidbody;
        if (rb == null || rb.isKinematic || rb.mass > maxPushMass) return;
        if (hit.moveDirection.y < -0.3f) return;   //standing on it

        Vector3 direction = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        if (direction.sqrMagnitude < 0.001f) return;
        direction.Normalize();

        //Lighter objects move faster
        float massFactor = Mathf.Lerp(1f, 1f / Mathf.Max(rb.mass, 0.1f), massInfluence);
        float speed = Mathf.Min(pushSpeed * massFactor, pushSpeed * 2f);

        rb.linearVelocity = new Vector3(direction.x * speed, rb.linearVelocity.y, direction.z * speed);
    }
}