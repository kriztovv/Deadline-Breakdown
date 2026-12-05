using UnityEngine;
public class FaceBottomToMovement : MonoBehaviour
{
    [SerializeField] private float turnSpeed = 720f;

    [SerializeField] private float minSpeed = 0.05f;

    private Vector3 lastPosition;

    private void Start()
    {
        lastPosition = transform.position;
    }

    private void LateUpdate()
    {
        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;

        if (Time.deltaTime <= 0f) return;

        float speed = delta.magnitude / Time.deltaTime;
        if (speed < minSpeed) return; // not really moving, keep current rotation

        Vector3 moveDir = delta.normalized;
        Quaternion target = Quaternion.FromToRotation(-transform.up, moveDir) * transform.rotation;

        if (turnSpeed <= 0f)
            transform.rotation = target;
        else
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
    }
}