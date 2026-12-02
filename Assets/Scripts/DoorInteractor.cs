using UnityEngine;
using UnityEngine.InputSystem;

public class DoorInteractor : MonoBehaviour
{
    [SerializeField] private Camera cam;
    [SerializeField] private PickupController pickup;
    [SerializeField] private float reach = 2.5f;
    [SerializeField] private float releaseDistance = 3.5f;
    [SerializeField] private LayerMask hitMask = ~0;
    [SerializeField] private LayerMask openableLayers;
    
    [SerializeField] private Collider playerCollider;   // the player's CharacterController

    public bool IsHovering { get; private set; }   // looking at a handle, or dragging a door

    private OpenableDoor _grabbed;

    private void Awake()
    {
        if (cam == null) cam = Camera.main;
    }

    private void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        var ray = new Ray(cam.transform.position, cam.transform.forward);

        if (_grabbed != null)
        {
            IsHovering = true;
            bool tooFar = Vector3.Distance(cam.transform.position, _grabbed.transform.position) > releaseDistance;
            if (!mouse.leftButton.isPressed || tooFar || pickup.Held != null)
            {
                _grabbed.EndGrab();
                _grabbed = null;
                return;
            }
            _grabbed.UpdateGrab(ray);
            return;
        }

        IsHovering = false;
        if (pickup.Held != null) return;

        OpenableDoor door = FindDoor(ray, out Vector3 point);
        IsHovering = door != null;

        if (door != null && mouse.leftButton.wasPressedThisFrame)
        {
            _grabbed = door;
            door.BeginGrab(ray, point, playerCollider);
        }
    }

    private OpenableDoor FindDoor(Ray ray, out Vector3 point)
    {
        point = default;
        if (!Physics.Raycast(ray, out RaycastHit hit, reach, hitMask, QueryTriggerInteraction.Ignore)) return null;
        if ((openableLayers.value & (1 << hit.collider.gameObject.layer)) == 0) return null;   // first thing hit isn't openable

        point = hit.point;
        return hit.collider.GetComponentInParent<OpenableDoor>();
    }
}