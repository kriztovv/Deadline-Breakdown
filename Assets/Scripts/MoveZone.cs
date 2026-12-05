using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class MoveZone : MonoBehaviour
{
    [Header("What it moves")]
    [SerializeField] private bool affectPills = true;
    [SerializeField] private LayerMask affectedLayers;          // e.g. Pickupable
    [SerializeField] private string[] excludedTags;             // never moved, even if the layer or pill check matches
    [SerializeField] private bool skipHeldItems = true;

    [Header("Where to")]
    [SerializeField] private Transform[] destinations;          // one is picked at random; keep them outside every MoveZone
    [SerializeField] private float scatter = 0.15f;             // random spread so objects don't stack on one spot
    [SerializeField] private float liftIfNoDestination = 1f;    // with no destinations, the object is lifted straight up by this much
    [SerializeField] private bool matchDestinationRotation = false;
    
    [Header("Player")]
    [SerializeField] private bool movePlayer = false;   // also teleport the player (Character Controller)

    private const float Cooldown = 0.5f;

    private Collider _zone;
    private PickupController _pickup;
    private readonly Dictionary<Rigidbody, float> _recent = new Dictionary<Rigidbody, float>();

    private void Reset() => GetComponent<Collider>().isTrigger = true;
    private void Awake() => _zone = GetComponent<Collider>();

    private IEnumerator Start()
    {
        // things that were already inside when this room loaded (e.g. pills carried over from the last room)
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Sweep();
    }

    private void OnTriggerEnter(Collider other) => TryMove(other);
    private void OnTriggerStay(Collider other) => TryMove(other);

    public void Sweep()
    {
        foreach (Collider hit in OverlapZone())
            TryMove(hit);
    }

    private void TryMove(Collider other)
    {
        if (movePlayer && other.TryGetComponent(out CharacterController player))
        {
            MovePlayer(player);
            return;
        }

        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;
        if (IsExcluded(rb, other.gameObject)) return;   // exclusion wins over everything below
        if (!Matches(rb, other.gameObject)) return;
        if (_recent.TryGetValue(rb, out float last) && Time.time - last < Cooldown) return;
        if (skipHeldItems && IsHeld(rb)) return;

        Move(rb);
    }

    private void Move(Rigidbody rb)
    {
        if (_recent.Count > 64) _recent.Clear();
        _recent[rb] = Time.time;

        Vector3 position;
        Quaternion rotation = rb.rotation;

        if (destinations != null && destinations.Length > 0)
        {
            Transform d = destinations[Random.Range(0, destinations.Length)];
            position = d.position + new Vector3(Random.Range(-scatter, scatter), 0f, Random.Range(-scatter, scatter));
            if (matchDestinationRotation) rotation = d.rotation;
        }
        else position = rb.position + Vector3.up * liftIfNoDestination;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = position;
        rb.rotation = rotation;
        rb.transform.SetPositionAndRotation(position, rotation);   // so interpolation doesn't drag it across
        rb.WakeUp();
    }

    // checks both the Rigidbody object and the child collider that touched the zone
    private bool IsExcluded(Rigidbody rb, GameObject collider)
    {
        if (excludedTags == null) return false;

        string bodyTag = rb.gameObject.tag;
        string colliderTag = collider.tag;

        foreach (string excluded in excludedTags)
        {
            if (string.IsNullOrEmpty(excluded)) continue;
            if (bodyTag == excluded || colliderTag == excluded) return true;
        }
        return false;
    }

    private bool Matches(Rigidbody rb, GameObject collider)
    {
        if (affectPills && rb.TryGetComponent(out Pill _)) return true;
        return (affectedLayers.value & (1 << rb.gameObject.layer)) != 0
            || (affectedLayers.value & (1 << collider.layer)) != 0;
    }

    private bool IsHeld(Rigidbody rb)
    {
        if (_pickup == null) _pickup = FindFirstObjectByType<PickupController>();
        return _pickup != null && _pickup.Held == rb;
    }

    private Collider[] OverlapZone()
    {
        Transform t = _zone.transform;
        Vector3 s = t.lossyScale;
        s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));

        if (_zone is BoxCollider box)
        {
            return Physics.OverlapBox(t.TransformPoint(box.center), Vector3.Scale(box.size * 0.5f, s),
                t.rotation, ~0, QueryTriggerInteraction.Ignore);
        }
        if (_zone is SphereCollider sphere)
        {
            return Physics.OverlapSphere(t.TransformPoint(sphere.center),
                sphere.radius * Mathf.Max(s.x, s.y, s.z), ~0, QueryTriggerInteraction.Ignore);
        }
        // other collider shapes: use their bounding box
        return Physics.OverlapBox(_zone.bounds.center, _zone.bounds.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
    }
    
    private float _lastPlayerMove;

    private void MovePlayer(CharacterController cc)
    {
        if (Time.time - _lastPlayerMove < Cooldown) return;
        _lastPlayerMove = Time.time;

        Vector3 position;
        if (destinations != null && destinations.Length > 0)
        {
            Transform d = destinations[Random.Range(0, destinations.Length)];
            position = d.position;
        }
        else position = cc.transform.position + Vector3.up * liftIfNoDestination;

        cc.enabled = false;                 // the controller would undo the move otherwise
        cc.transform.position = position;
        cc.enabled = true;
        Physics.SyncTransforms();
    }
}