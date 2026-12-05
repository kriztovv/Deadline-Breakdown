using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PickupController : MonoBehaviour
{
    public Rigidbody heldRB;
    public event System.Action<Rigidbody> Grabbed;
    public event System.Action<Rigidbody, bool> Released;   //bool = thrown

    private Rigidbody _hoveredRb;
    private GameObject _hoveredStatic;

    private Collider[] _heldColliders;
    private Quaternion _heldRotation;
    private float _heldTimer;

    [SerializeField] private Transform holdArea;
    [SerializeField] private Collider playerCollider;
    [SerializeField] private DoorInteractor doors;
    [SerializeField] private RectTransform crosshair;
    [SerializeField] private Image crosshairImage;
    [SerializeField] private AudioClip throwSound;

    [SerializeField] private float pickupRange = 5f;
    [SerializeField] private float grabRadius = 0.15f;
    [SerializeField] private LayerMask pickupMask = ~0;
    [SerializeField] private LayerMask interactableStaticMask = ~0;
    [SerializeField] private LayerMask blockerMask = 0;

    [SerializeField] private float normalSize = 8f;
    [SerializeField] private float hoverSize = 18f;
    [SerializeField] private float heldSize = 12f;
    [SerializeField] private float crosshairLerp = 14f;
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.6f);
    [SerializeField] private Color hoverColor = new Color(1f, 1f, 1f, 1f);
    [SerializeField] private Color staticInteractableColor = new Color(1f, 1f, 1f, 1f);
    [SerializeField] private Color doorHoverColor = new Color(1f, 0.85f, 0.2f, 1f);

    [SerializeField] private float followSpeed = 14f;
    [SerializeField] private float maxSpeed = 10f;
    [SerializeField] private float rotateSpeed = 10f;
    [SerializeField] private float rotateSensitivity = 0.3f;
    [SerializeField] private float throwForce = 8f;
    [SerializeField] private float dropSpeedLimit = 3f;
    [SerializeField] private float swoopTime = 0.25f;
    [SerializeField] private bool faceCamera = true;
    [SerializeField] private Vector3 heldEulerOffset = Vector3.zero;

    public bool IsRotating { get; private set; }
    public Rigidbody Held => heldRB;
    private Quaternion CameraYaw => Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

    private void Update()
    {
        Mouse mouse = Mouse.current;

        //Targeting
        _hoveredRb = null;
        if (heldRB == null) _hoveredRb = FindTargetRb();

        _hoveredStatic = null;
        if (Physics.SphereCast(transform.position, grabRadius, transform.forward,
                out RaycastHit hit, pickupRange, interactableStaticMask, QueryTriggerInteraction.Ignore))
            _hoveredStatic = hit.transform.gameObject;

        //Input
        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (heldRB == null) TryPickup();
            else Drop(false);
        }

        if (heldRB != null && mouse.rightButton.wasPressedThisFrame) Drop(true);

        //Rotating held item
        IsRotating = heldRB != null && Keyboard.current.rKey.isPressed;
        if (IsRotating)
        {
            Vector2 delta = Vector2.ClampMagnitude(mouse.delta.ReadValue() * rotateSensitivity, 60f);

            Quaternion next = Quaternion.AngleAxis(-delta.x, Vector3.up)
                              * Quaternion.AngleAxis(delta.y, transform.right)
                              * (CameraYaw * _heldRotation);

            //Stay within 90 degrees of the item
            Quaternion limited = Quaternion.RotateTowards(heldRB.rotation, next, 90f);
            _heldRotation = Quaternion.Inverse(CameraYaw) * limited;
        }

        UpdateCrosshair();
    }

    //Held item movement
    private void FixedUpdate()
    {
        if (heldRB == null) return;

        _heldTimer += Time.fixedUnscaledDeltaTime;
        float ease = Mathf.SmoothStep(0f, 1f, _heldTimer / swoopTime);

        Vector3 toTarget = holdArea.position - heldRB.position;
        heldRB.linearVelocity = Vector3.ClampMagnitude(toTarget * followSpeed, maxSpeed) * Mathf.Lerp(0.4f, 1f, ease);

        Quaternion delta = CameraYaw * _heldRotation * Quaternion.Inverse(heldRB.rotation);
        delta.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;   //shortest way round

        heldRB.angularVelocity = Vector3.zero;
        if (Mathf.Abs(angle) > 0.1f) heldRB.angularVelocity = axis.normalized * (angle * Mathf.Deg2Rad * rotateSpeed);
    }

    //Targeting (SphereCast makes small objects easier to hit)
    private Rigidbody FindTargetRb()
    {
        if (!Physics.SphereCast(transform.position, grabRadius, transform.forward,
                out RaycastHit hit, pickupRange, pickupMask, QueryTriggerInteraction.Ignore))
        {
            return null;
        }
        
        Rigidbody rb = hit.collider.attachedRigidbody;
        if (rb == null || rb.isKinematic)
        {
            return null;
        }

        //Hidden behind a blocker
        if (Physics.Raycast(transform.position, transform.forward, out RaycastHit block,
                hit.distance, blockerMask, QueryTriggerInteraction.Ignore)
            && block.collider.attachedRigidbody != rb)
        {
            return null;
        }

        return rb;
    }

    //Picking up and dropping
    private void TryPickup()
    {
        if (_hoveredStatic != null)
        {
            if (_hoveredStatic.TryGetComponent(out IRoomInteractable interactable)) interactable.Interact();
            return;
        }
        if (_hoveredRb == null) return;

        _heldRotation = Quaternion.Inverse(CameraYaw) * Quaternion.Euler(heldEulerOffset);
        if (faceCamera) _heldRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(heldEulerOffset);

        heldRB = _hoveredRb;
        _heldTimer = 0f;
        heldRB.useGravity = false;
        heldRB.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        heldRB.maxAngularVelocity = 20f;
        heldRB.linearDamping = 4f;
        heldRB.angularDamping = 8f;
        heldRB.interpolation = RigidbodyInterpolation.Interpolate;

        _heldColliders = heldRB.GetComponentsInChildren<Collider>();
        foreach (Collider col in _heldColliders) Physics.IgnoreCollision(col, playerCollider, true);

        if (Grabbed != null)
        {
            Grabbed(heldRB);
        }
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
        else heldRB.linearVelocity = Vector3.ClampMagnitude(heldRB.linearVelocity, dropSpeedLimit);

        foreach (Collider col in _heldColliders)
        {
            if (col != null) Physics.IgnoreCollision(col, playerCollider, false);
        }

        heldRB = null;
        if (Released != null)
        {
            Released(dropped, throwIt);
        }
    }

    public void ForgetHeld()
    {
        heldRB = null;
    }

    //Crosshair
    private void UpdateCrosshair()
    {
        float targetSize = normalSize;
        Color targetColor = normalColor;

        if (heldRB != null)
        {
            targetSize = heldSize;
            targetColor = hoverColor;
        }
        else if (_hoveredStatic != null)
        {
            targetSize = hoverSize;
            targetColor = staticInteractableColor;
        }
        else if (_hoveredRb != null)
        {
            targetSize = hoverSize;
            targetColor = hoverColor;
        }
        else if (doors.IsHovering)
        {
            targetSize = hoverSize;
            targetColor = doorHoverColor;
        }

        float size = Mathf.Lerp(crosshair.sizeDelta.x, targetSize, crosshairLerp * Time.deltaTime);
        crosshair.sizeDelta = new Vector2(size, size);
        crosshairImage.color = Color.Lerp(crosshairImage.color, targetColor, crosshairLerp * Time.deltaTime);
    }
}