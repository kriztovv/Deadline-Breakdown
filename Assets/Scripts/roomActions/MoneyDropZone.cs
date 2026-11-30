using System;
using UnityEngine;

/// <summary>
/// Put this on the "void" object under the door. While it is watching a money object,
/// it fires Delivered once that object is close enough to the void.
/// It only detects and reports; the door action decides what happens next.
/// </summary>
public class MoneyDropZone : MonoBehaviour
{
    [Tooltip("How close the money has to get to the void (in world units). 0 = it must be inside it.")]
    [SerializeField] float range = 0.2f;

    [Tooltip("Optional. If the void has a collider, the distance is measured to the collider's surface, " +
             "so a wide gap works along its whole width. Make it a Trigger so it doesn't block the money.")]
    [SerializeField] Collider zoneCollider;

    public event Action Delivered;

    GameObject money;

    void Awake()
    {
        if (zoneCollider == null) zoneCollider = GetComponent<Collider>();
    }

    /// <summary>Start watching this money object.</summary>
    public void Watch(GameObject item) => money = item;

    /// <summary>Stop watching (action ended).</summary>
    public void StopWatching() => money = null;

    void Update()
    {
        if (money == null) return; // not watching, or the object was destroyed

        if (DistanceTo(money.transform.position) > range) return;

        money = null;          // fire only once
        Delivered?.Invoke();
    }

    float DistanceTo(Vector3 point)
    {
        if (zoneCollider != null)
            return Vector3.Distance(zoneCollider.ClosestPoint(point), point); // 0 when inside

        return Vector3.Distance(transform.position, point);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        var col = zoneCollider != null ? zoneCollider : GetComponent<Collider>();

        if (col != null)
            Gizmos.DrawWireCube(col.bounds.center, col.bounds.size + Vector3.one * (range * 2f));
        else
            Gizmos.DrawWireSphere(transform.position, range);
    }
}
