using System;
using System.Linq;
using UnityEngine;

public class minigameInputController : MonoBehaviour
{
    [SerializeField] public bool atMonitor;
    [SerializeField] private Camera realCamera;
    [SerializeField] private KeyCode[] reservedKeys;
    [SerializeField] private Collider monitorCollider;
    [SerializeField] private float edgeInsetPixels = 1f;

    private const float MaxRayDistance = 100f;

    private static readonly float[] CornerX = { -1f, 1f, 1f, -1f };
    private static readonly float[] CornerY = { -1f, -1f, 1f, 1f };
    private static readonly KeyCode[] AllKeys = ((KeyCode[])Enum.GetValues(typeof(KeyCode))).Distinct().ToArray();

    private bool _leftDown;
    private bool _rightDown;

    private readonly Vector2[] _corners = new Vector2[4];

    //Start and stop
    public void StartInput()
    {
        MonitorInput.Clear();
        _leftDown = false;
        _rightDown = false;
        atMonitor = true;
    }

    public void LeaveOn()
    {
        ReleaseHeldButtons();
        atMonitor = false;
        MonitorInput.Clear();
    }

    private void OnDisable() => ReleaseHeldButtons();

    private void ReleaseHeldButtons()
    {
        if (_leftDown)
        {
            _leftDown = false;
            MonitorInput.FireInput(MonitorInteraction.PrimaryUp);
        }

        if (_rightDown)
        {
            _rightDown = false;
            MonitorInput.FireInput(MonitorInteraction.SecondaryUp);
        }
    }

    //Input
    private void Update()
    {
        if (!atMonitor) return;

        MonitorInput.Movement = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        ForwardKeys();

        if (monitorCollider == null)
        {
            GameObject monitor = GameObject.FindWithTag("Monitor");
            if (monitor != null) monitorCollider = monitor.GetComponentInChildren<Collider>();
        }

        Ray ray = realCamera.ScreenPointToRay(Input.mousePosition);

        //Presses only count over the monitor
        if (monitorCollider != null && monitorCollider.Raycast(ray, out RaycastHit hit, MaxRayDistance))
        {
            MonitorInput.CursorOnScreen = true;
            MonitorInput.CursorUV = hit.textureCoord;

            if (Input.GetMouseButtonDown(0))
            {
                _leftDown = true;
                MonitorInput.FireInput(MonitorInteraction.PrimaryDown);
            }

            if (Input.GetMouseButtonDown(1))
            {
                _rightDown = true;
                MonitorInput.FireInput(MonitorInteraction.SecondaryDown);
            }
        }
        else
        {
            MonitorInput.CursorOnScreen = false;
            if (monitorCollider != null && TryGetEdgeUV(out Vector2 edgeUV)) MonitorInput.CursorUV = edgeUV;
        }

        //Releases count everywhere
        if (_leftDown && !Input.GetMouseButton(0))
        {
            _leftDown = false;
            MonitorInput.FireInput(MonitorInteraction.PrimaryUp);
        }

        if (_rightDown && !Input.GetMouseButton(1))
        {
            _rightDown = false;
            MonitorInput.FireInput(MonitorInteraction.SecondaryUp);
        }
    }

    private void ForwardKeys()
    {
        if (!Input.anyKeyDown) return;

        foreach (KeyCode key in AllKeys)
        {
            if (key == KeyCode.None || key >= KeyCode.Mouse0) continue;
            if (reservedKeys.Contains(key)) continue;
            if (Input.GetKeyDown(key)) MonitorInput.FireKey(key);
        }
    }

    //Cursor outside the monitor
    private bool TryGetEdgeUV(out Vector2 uv)
    {
        uv = default;
        if (!UpdateScreenCorners()) return false;

        Vector2 mouse = Input.mousePosition;
        Vector2 closest = default;
        float closestDist = float.MaxValue;

        for (int i = 0; i < 4; i++)
        {
            Vector2 point = ClosestOnSegment(mouse, _corners[i], _corners[(i + 1) % 4]);
            float dist = (point - mouse).sqrMagnitude;
            if (dist < closestDist)
            {
                closestDist = dist;
                closest = point;
            }
        }

        //Nudge inward so the ray doesn't slip past the edge
        Vector2 center = (_corners[0] + _corners[1] + _corners[2] + _corners[3]) * 0.25f;
        Vector2 toCenter = center - closest;
        float length = toCenter.magnitude;
        if (length > 0.0001f) closest += toCenter / length * Mathf.Min(edgeInsetPixels, length);

        Ray edgeRay = realCamera.ScreenPointToRay(closest);
        if (!monitorCollider.Raycast(edgeRay, out RaycastHit hit, MaxRayDistance)) return false;

        uv = hit.textureCoord;
        return true;
    }

    private bool UpdateScreenCorners()
    {
        Bounds bounds = ((MeshCollider)monitorCollider).sharedMesh.bounds;
        Vector3 extents = bounds.extents;

        //Thinnest axis is the screen normal
        int thin = 2;
        if (extents.x <= extents.y && extents.x <= extents.z) thin = 0;
        else if (extents.y <= extents.z) thin = 1;

        int axisA = (thin + 1) % 3;
        int axisB = (thin + 2) % 3;

        for (int i = 0; i < 4; i++)
        {
            Vector3 local = bounds.center;
            local[axisA] += CornerX[i] * extents[axisA];
            local[axisB] += CornerY[i] * extents[axisB];

            Vector3 screen = realCamera.WorldToScreenPoint(monitorCollider.transform.TransformPoint(local));
            if (screen.z <= 0f) return false;
            _corners[i] = screen;
        }

        return true;
    }

    private static Vector2 ClosestOnSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
        return a + ab * t;
    }
}