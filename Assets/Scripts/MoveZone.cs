using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MoveZone : MonoBehaviour
{
    private const float Cooldown = 0.5f;

    private readonly Dictionary<Rigidbody, float> _recent = new Dictionary<Rigidbody, float>();
    private float _lastPlayerMove;

    private Collider _zone;
    private PickupController _pickup;

    [SerializeField] private bool affectPills = true;
    [SerializeField] private LayerMask affectedLayers;
    [SerializeField] private string[] excludedTags;
    [SerializeField] private bool skipHeldItems = true;
    [SerializeField] private bool movePlayer = false;

    [SerializeField] private Transform[] destinations;
    [SerializeField] private float scatter = 0.15f;
    [SerializeField] private float liftIfNoDestination = 1f;
    [SerializeField] private bool matchDestinationRotation = false;

    //Setup
    private void Awake()
    {
        _zone = GetComponent<Collider>();
    }

    private IEnumerator Start()
    {
        //Catch objects already inside when the room loads
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Sweep();
    }

    //Detection
    private void OnTriggerEnter(Collider other)
    {
        TryMove(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryMove(other);
    }

    public void Sweep()
    {
        Transform zone = _zone.transform;
        Vector3 scale = zone.lossyScale;
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));

        Collider[] hits;
        switch (_zone)
        {
            case BoxCollider box:
                hits = Physics.OverlapBox(zone.TransformPoint(box.center), Vector3.Scale(box.size * 0.5f, scale),
                    zone.rotation, ~0, QueryTriggerInteraction.Ignore);
                break;

            case SphereCollider sphere:
                hits = Physics.OverlapSphere(zone.TransformPoint(sphere.center),
                    sphere.radius * Mathf.Max(scale.x, scale.y, scale.z), ~0, QueryTriggerInteraction.Ignore);
                break;

            default:
                hits = Physics.OverlapBox(_zone.bounds.center, _zone.bounds.extents,
                    Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                break;
        }

        foreach (Collider hit in hits) TryMove(hit);
    }

    //Filtering
    private void TryMove(Collider other)
    {
        if (movePlayer && other.TryGetComponent(out CharacterController player))
        {
            MovePlayer(player);
            return;
        }

        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;

        foreach (string excluded in excludedTags)
        {
            if (rb.gameObject.tag == excluded || other.gameObject.tag == excluded) return;
        }

        bool isPill = affectPills && rb.TryGetComponent(out Pill _);
        int layers = (1 << rb.gameObject.layer) | (1 << other.gameObject.layer);
        if (!isPill && (affectedLayers.value & layers) == 0) return;

        if (_recent.TryGetValue(rb, out float last) && Time.time - last < Cooldown) return;

        if (skipHeldItems)
        {
            if (_pickup == null) _pickup = FindFirstObjectByType<PickupController>();
            if (_pickup != null && _pickup.Held == rb) return;
        }

        Move(rb);
    }

    //Teleporting
    private void Move(Rigidbody rb)
    {
        if (_recent.Count > 64) _recent.Clear();
        _recent[rb] = Time.time;

        Vector3 position = rb.position + Vector3.up * liftIfNoDestination;
        Quaternion rotation = rb.rotation;

        if (destinations.Length > 0)
        {
            Transform destination = destinations[Random.Range(0, destinations.Length)];
            position = destination.position + new Vector3(Random.Range(-scatter, scatter), 0f, Random.Range(-scatter, scatter));
            if (matchDestinationRotation) rotation = destination.rotation;
        }

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = position;
        rb.rotation = rotation;
        rb.transform.SetPositionAndRotation(position, rotation);   //stops interpolation dragging it
        rb.WakeUp();
    }

    private void MovePlayer(CharacterController controller)
    {
        if (Time.time - _lastPlayerMove < Cooldown) return;
        _lastPlayerMove = Time.time;

        Vector3 position = controller.transform.position + Vector3.up * liftIfNoDestination;
        if (destinations.Length > 0) position = destinations[Random.Range(0, destinations.Length)].position;

        controller.enabled = false;   //otherwise it undoes the move
        controller.transform.position = position;
        controller.enabled = true;
        Physics.SyncTransforms();
    }
}