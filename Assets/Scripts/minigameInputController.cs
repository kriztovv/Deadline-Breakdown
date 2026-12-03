using System;
using System.Linq;
using UnityEngine;

public class minigameInputController : MonoBehaviour
{
    [SerializeField] public bool atMonitor;
    [SerializeField] private Camera realCamera;
    [SerializeField] private KeyCode[] reservedKeys;

    [Header("Monitor")]
    [Tooltip("Optional. Left empty, the collider of the object tagged \"Monitor\" is used. It must be a MeshCollider so the UV can be read")]
    [SerializeField] private Collider monitorCollider;
    [Tooltip("Screen pixels the cursor sits inside the monitor's edge while the mouse is outside of it")]
    [SerializeField] private float edgeInsetPixels = 1f;

    private const float MaxRayDistance = 100f;

    // The monitor's outline in local space, walked as a loop (assumes the mesh lies in its local XY plane, like the built-in Quad)
    private static readonly float[] CornerX = { -1f,  1f, 1f, -1f };
    private static readonly float[] CornerY = { -1f, -1f, 1f,  1f };

    private static readonly KeyCode[] AllKeys =
        ((KeyCode[])Enum.GetValues(typeof(KeyCode))).Distinct().ToArray();

    private bool _leftDown, _rightDown;                 // presses that were sent to the minigame and haven't been released yet
    private readonly Vector2[] _corners = new Vector2[4];   // the monitor's outline in screen pixels, refreshed when needed

    private void ForwardKeys()
    {
        if (!Input.anyKeyDown) return;   // cheap early exit: the loop only runs on frames where something was pressed

        foreach (KeyCode key in AllKeys)
        {
            if (key == KeyCode.None || key >= KeyCode.Mouse0) continue;   // skip mouse and joystick buttons
            if (Array.IndexOf(reservedKeys, key) >= 0) continue;
            if (Input.GetKeyDown(key)) MonitorInput.FireKey(key);
        }
    }

    public void LeaveOn()
    {
        ReleaseHeldButtons();   // the minigame must not be left thinking a button is still down
        atMonitor = false;
        MonitorInput.Clear();
        Debug.Log("Monitor now listening for input");
    }

    public void StartInput()
    {
        MonitorInput.Clear();
        _leftDown = _rightDown = false;
        atMonitor = true;
        Debug.Log("Monitor input disabled");
    }

    private void OnDisable() => ReleaseHeldButtons();

    private void ReleaseHeldButtons()
    {
        if (_leftDown)  { _leftDown = false;  MonitorInput.FireInput(MonitorInteraction.PrimaryUp); }
        if (_rightDown) { _rightDown = false; MonitorInput.FireInput(MonitorInteraction.SecondaryUp); }
    }

    private void Update()
    {
        if (!atMonitor) return;

        MonitorInput.Movement = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        ForwardKeys();

        Ray ray = realCamera.ScreenPointToRay(Input.mousePosition);

        // Collider.Raycast only tests the monitor itself, so nothing else in the 3D scene can interfere
        if (FindMonitor() && monitorCollider.Raycast(ray, out RaycastHit hit, MaxRayDistance))
        {
            MonitorInput.CursorOnScreen = true;
            MonitorInput.CursorUV = hit.textureCoord;

            // Presses only count while the cursor is over the monitor
            if (Input.GetMouseButtonDown(0)) { _leftDown = true;  MonitorInput.FireInput(MonitorInteraction.PrimaryDown); }
            if (Input.GetMouseButtonDown(1)) { _rightDown = true; MonitorInput.FireInput(MonitorInteraction.SecondaryDown); }
        }
        else
        {
            MonitorInput.CursorOnScreen = false;
            if (TryGetEdgeUV(out Vector2 edgeUV)) MonitorInput.CursorUV = edgeUV;   // otherwise keep the last position
        }

        // Releases count everywhere, for every press that was sent, even outside the monitor.
        // Checking "is no longer held" (instead of the release event) also catches a release that was missed, e.g. when the window loses focus
        if (_leftDown && !Input.GetMouseButton(0))  { _leftDown = false;  MonitorInput.FireInput(MonitorInteraction.PrimaryUp); }
        if (_rightDown && !Input.GetMouseButton(1)) { _rightDown = false; MonitorInput.FireInput(MonitorInteraction.SecondaryUp); }
    }

    // Uses the assigned collider, or looks up the object tagged "Monitor" (also covers the monitor being loaded later)
    private bool FindMonitor()
    {
        if (monitorCollider != null) return true;

        GameObject monitor = GameObject.FindWithTag("Monitor");
        if (monitor != null) monitorCollider = monitor.GetComponentInChildren<Collider>();
        return monitorCollider != null;
    }

    // Cursor for a mouse that is outside the monitor: the point of the monitor's on-screen outline closest to the mouse.
    // Done in screen space, so it can't blow up at steep viewing angles, and the UV comes from a real raycast, so no flipping is needed
    private bool TryGetEdgeUV(out Vector2 uv)
    {
        uv = default;
        if (!FindMonitor() || !UpdateScreenCorners()) return false;

        Vector2 mouse = Input.mousePosition;
        Vector2 closest = default;
        float closestDist = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = ClosestOnSegment(mouse, _corners[i], _corners[(i + 1) % 4]);
            float dist = (p - mouse).sqrMagnitude;
            if (dist < closestDist) { closestDist = dist; closest = p; }
        }

        // Nudge the point inward, a ray exactly on the edge can slip past the collider
        Vector2 center = (_corners[0] + _corners[1] + _corners[2] + _corners[3]) * 0.25f;
        Vector2 toCenter = center - closest;
        float length = toCenter.magnitude;
        if (length > 0.0001f) closest += toCenter / length * Mathf.Min(edgeInsetPixels, length);

        Ray edgeRay = realCamera.ScreenPointToRay(closest);
        if (!monitorCollider.Raycast(edgeRay, out RaycastHit hit, MaxRayDistance)) return false;

        uv = hit.textureCoord;
        return true;
    }

    // Projects the monitor's four corners to screen pixels
    private bool UpdateScreenCorners()
    {
        MeshCollider meshCollider = monitorCollider as MeshCollider;
        if (meshCollider == null || meshCollider.sharedMesh == null) return false;

        Bounds bounds = meshCollider.sharedMesh.bounds;   // local space
        Vector3 extents = bounds.extents;

        // The screen is flat, so its thinnest axis is the normal and the other two axes span the outline
        int thin = extents.x <= extents.y ? (extents.x <= extents.z ? 0 : 2) : (extents.y <= extents.z ? 1 : 2);
        int axisA = (thin + 1) % 3;
        int axisB = (thin + 2) % 3;

        Transform t = monitorCollider.transform;
        for (int i = 0; i < 4; i++)
        {
            Vector3 local = bounds.center;
            local[axisA] += CornerX[i] * extents[axisA];
            local[axisB] += CornerY[i] * extents[axisB];

            Vector3 screen = realCamera.WorldToScreenPoint(t.TransformPoint(local));
            if (screen.z <= 0f) return false;   // a corner is behind the camera, the outline would be wrong
            _corners[i] = screen;
        }
        return true;
    }

    private static Vector2 ClosestOnSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float sqrLength = ab.sqrMagnitude;
        if (sqrLength < 0.0001f) return a;
        float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / sqrLength);
        return a + ab * t;
    }
}