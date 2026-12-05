using UnityEngine;
using UnityEngine.InputSystem;

public class DoorInteractor : MonoBehaviour
{
    private const float Reach = 5f;
    private const float ReleaseDistance = 6f;

    private OpenableDoor _grabbed;

    [SerializeField] private Camera cam;
    [SerializeField] private PickupController pickup;
    [SerializeField] private Collider playerCollider;

    [SerializeField] private LayerMask hitMask = ~0;
    [SerializeField] private LayerMask openableLayers;

    public bool IsHovering { get; private set; }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        var ray = new Ray(cam.transform.position, cam.transform.forward);

        //Dragging
        if (_grabbed != null)
        {
            IsHovering = true;
            bool tooFar = Vector3.Distance(cam.transform.position, _grabbed.transform.position) > ReleaseDistance;

            if (!mouse.leftButton.isPressed || tooFar || pickup.Held != null)
            {
                _grabbed.EndGrab();
                _grabbed = null;
                return;
            }

            _grabbed.UpdateGrab(ray);
            return;
        }

        //Looking for a door
        IsHovering = false;
        if (pickup.Held != null) return;
        if (!Physics.Raycast(ray, out RaycastHit hit, Reach, hitMask, QueryTriggerInteraction.Ignore)) return;
        if ((openableLayers.value & (1 << hit.collider.gameObject.layer)) == 0) return;

        OpenableDoor door = hit.collider.GetComponentInParent<OpenableDoor>();
        if (door == null) return;
        IsHovering = true;

        //Grabbing
        if (!mouse.leftButton.wasPressedThisFrame) return;
        _grabbed = door;
        door.BeginGrab(ray, hit.point, playerCollider);
    }
}