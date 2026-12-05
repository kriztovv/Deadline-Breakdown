using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PickupController : MonoBehaviour
{
    [Header("Pickup Settings")]
    [SerializeField] private Transform holdArea;
    [SerializeField] private Collider playerCollider;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField] private AudioClip throwSound;

    [Header("Targeting")]
    [SerializeField] private float pickupRange = 5f;
    [SerializeField] private float grabRadius = 0.15f;      // thickness of the ray
    [SerializeField] private LayerMask pickupMask = ~0;     // set to your pickup layer if you like
    [SerializeField] private LayerMask interactableStaticMask = ~0; 
    [SerializeField] private LayerMask blockerMask = 0;   // doors (and anything else that hides pills)

    [Header("Crosshair")]
    [SerializeField] private RectTransform crosshair;
    [SerializeField] private Image crosshairImage;
    [SerializeField] private float normalSize = 8f;
    [SerializeField] private float hoverSize = 18f;
    [SerializeField] private float heldSize = 12f;
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.6f);
    [SerializeField] private Color hoverColor = new Color(1f, 1f, 1f, 1f);
    [SerializeField] private Color staticInteractableColor = new Color(1f, 1f, 1f, 1f);
    [SerializeField] private float crosshairLerp = 14f;

    [Header("Physics Parameters")]
    [SerializeField] private float followSpeed = 14f;
    [SerializeField] private float maxSpeed = 10f;
    [SerializeField] private float rotateSpeed = 10f;
    [SerializeField] private float throwForce = 8f;
    [SerializeField] private float dropSpeedLimit = 3f;
    [SerializeField] private float swoopTime = 0.25f;

    [Header("Held Pose")]
    [SerializeField] private Vector3 heldEulerOffset = Vector3.zero;
    [SerializeField] private bool faceCamera = true;
    
    [Header("Rotation While Held")]
    [SerializeField] private float rotateSensitivity = 0.3f;
    [SerializeField] private bool resetRotationOnPickup = true;
    
    [Header("Doors")]
    [SerializeField] private DoorInteractor doors;
    [SerializeField] private Color doorHoverColor = new Color(1f, 0.85f, 0.2f, 1f);   // yellow

    private Quaternion userRotation = Quaternion.identity; // rotation you add on top of the upright pose
    private Quaternion basePose;
    public bool IsRotating { get; private set; }

    public Rigidbody heldRB;
    private Collider[] heldColliders;
    private float heldTimer;
    private Rigidbody hoveredRB;
    private GameObject _hoveredStatic;
    public bool holding;
    
    public Rigidbody Held => heldRB;
    public event System.Action<Rigidbody> Grabbed;            // something was picked up
    public event System.Action<Rigidbody, bool> Released;     // something was let go, bool = thrown

    private void Update()
    {
        if (Mouse.current == null) return;

        hoveredRB = heldRB == null ? FindTargetRb() : null;
        _hoveredStatic = FindTargetStatic();

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (heldRB == null) TryPickup(hoveredRB, _hoveredStatic);
            else Drop(false);
        }

        if (heldRB != null && Mouse.current.rightButton.wasPressedThisFrame)
            Drop(true);
        
        IsRotating = heldRB != null && Keyboard.current != null && Keyboard.current.rKey.isPressed;

        if (IsRotating)
        {
            Vector2 delta = Mouse.current.delta.ReadValue() * rotateSensitivity;
            delta = Vector2.ClampMagnitude(delta, 60f);   // only catches extreme spikes in one frame

            Quaternion next = Quaternion.AngleAxis(-delta.x, Vector3.up)
                              * Quaternion.AngleAxis(delta.y, transform.right)
                              * userRotation;

            // keep the target at most 90 degrees ahead of the item
            Quaternion limited = Quaternion.RotateTowards(heldRB.rotation, next * basePose, 90f);
            userRotation = limited * Quaternion.Inverse(basePose);
        }

        UpdateCrosshair();
    }

    private void FixedUpdate()
    {
        if (heldRB != null) MoveHeld();
    }

    // SphereCast is a "fat" raycast, so small objects are much easier to hit
    private Rigidbody FindTargetRb()
    {
        if (!Physics.SphereCast(transform.position, grabRadius, transform.forward,
                out RaycastHit hit, pickupRange, pickupMask, QueryTriggerInteraction.Ignore))
            return null;

        Rigidbody rb = hit.collider.attachedRigidbody;
        if (rb == null || rb.isKinematic) return null;

        // Something like a door in front of the pill hides it
        if (blockerMask.value != 0 &&
            Physics.Raycast(transform.position, transform.forward, out RaycastHit block,
                hit.distance, blockerMask, QueryTriggerInteraction.Ignore)
            && block.collider.attachedRigidbody != rb)
            return null;

        return rb;
    }

    private GameObject FindTargetStatic()
    {
        if (Physics.SphereCast(transform.position, grabRadius, transform.forward,
                out RaycastHit hit, pickupRange, interactableStaticMask, QueryTriggerInteraction.Ignore))
        {
            return hit.transform.gameObject;
        }
        return null;
    }
    
    public void ForgetHeld()
    {
        heldRB = null;
    }

    private void UpdateCrosshair()
    {
        if (crosshair == null) return;

        bool doorHover = doors != null && heldRB == null && doors.IsHovering;

        float targetSize = normalSize;
        Color targetColor = normalColor;
        
        if (heldRB != null)
        {
            targetSize = heldSize;
            targetColor = hoverColor;
        } else if (_hoveredStatic != null)
        {
            targetColor = staticInteractableColor;
            targetSize = hoverSize;
        }
        else if (hoveredRB != null)
        {
            targetSize = hoverSize;
            targetColor = hoverColor;
        }
        else if (doorHover)
        {
            targetSize = hoverSize;
            targetColor = doorHoverColor;
        }

        float size = Mathf.Lerp(crosshair.sizeDelta.x, targetSize, crosshairLerp * Time.deltaTime);
        crosshair.sizeDelta = new Vector2(size, size);

        if (crosshairImage != null)
            crosshairImage.color = Color.Lerp(crosshairImage.color, targetColor, crosshairLerp * Time.deltaTime);
    }

    private void TryPickup(Rigidbody rb, GameObject staticInteractable)
    {
        if (rb == null && staticInteractable == null) return;

        if (staticInteractable != null)
        {
            if (staticInteractable.TryGetComponent(out IRoomInteractable interactable))
                interactable.Interact();
            return;
        }
        
        if (resetRotationOnPickup) userRotation = Quaternion.identity;
        
        if (faceCamera)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(-transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = -transform.forward;
            basePose = Quaternion.LookRotation(flatForward, Vector3.up) * Quaternion.Euler(heldEulerOffset);
        }
        else
        {
            basePose = Quaternion.Euler(heldEulerOffset);
        }
        
        heldRB = rb;
        heldTimer = 0f;
        heldRB.useGravity = false;
        heldRB.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        heldRB.maxAngularVelocity = 20f;
        heldRB.linearDamping = 4f;
        heldRB.angularDamping = 8f;
        heldRB.interpolation = RigidbodyInterpolation.Interpolate;

        //SFXManager.instance.PlaySFX(pickupSound, transform, 0.5f);
        
        heldColliders = heldRB.GetComponentsInChildren<Collider>();
        if (playerCollider != null)
            foreach (var c in heldColliders)
                Physics.IgnoreCollision(c, playerCollider, true);
        
        Grabbed?.Invoke(rb);
    }

    private void MoveHeld()
    {
        heldTimer += Time.fixedUnscaledDeltaTime;
        float ease = Mathf.SmoothStep(0f, 1f, heldTimer / swoopTime);

        Vector3 toTarget = holdArea.position - heldRB.position;
        Vector3 vel = Vector3.ClampMagnitude(toTarget * followSpeed, maxSpeed) * Mathf.Lerp(0.4f, 1f, ease);
        heldRB.linearVelocity = vel;

        Quaternion target = userRotation * basePose;

        Quaternion delta = target * Quaternion.Inverse(heldRB.rotation);
        delta.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;   // take the shortest way round

        heldRB.angularVelocity = Mathf.Abs(angle) > 0.1f
            ? axis.normalized * (angle * Mathf.Deg2Rad * rotateSpeed)
            : Vector3.zero;
    }

    private void Drop(bool throwIt)
    {
        Rigidbody dropped = heldRB;
        heldRB.useGravity = true;
        heldRB.linearDamping = 0f;
        heldRB.angularDamping = 0.05f;

        if (throwIt)
        {
            heldRB.linearVelocity = transform.forward * throwForce;
            heldRB.angularVelocity = Random.insideUnitSphere * 4f;
            SFXManager.instance.PlaySFX(throwSound, transform, 0.5f);
        }
        else
        {
            heldRB.linearVelocity = Vector3.ClampMagnitude(heldRB.linearVelocity, dropSpeedLimit);
        }

        if (playerCollider != null)
            foreach (var c in heldColliders)
                if (c != null) Physics.IgnoreCollision(c, playerCollider, false);

        heldRB = null;
        Released?.Invoke(dropped, throwIt);   // after the velocities are set, so listeners see the final state
    }
}