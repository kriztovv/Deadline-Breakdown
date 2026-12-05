using System.Collections.Generic;
using UnityEngine;

public class KillZone : MonoBehaviour
{
    [System.Serializable]
    public class TagRule
    {
        public string tag = "Untagged";
        public bool enabled = true;
    }

    private class Entry
    {
        public int colliders;
        public float timer;
    }

    [SerializeField] private bool affectPills = true;
    [SerializeField] private bool affectEaterEntities = true;
    [SerializeField] private LayerMask affectedLayers;
    [SerializeField] private List<TagRule> affectedTags = new List<TagRule>();

    [SerializeField] private bool isFurnaceKillzone;
    [SerializeField] private FurnaceAction furnace;
    [SerializeField] private GameObject arrowObject;

    [SerializeField, Min(0f)] private float burnDelay = 0f;
    [SerializeField] private bool skipHeldItems = false;

    [SerializeField] private GameObject effectPrefab;
    [SerializeField] private AudioClip burnSound;

    private readonly Dictionary<Rigidbody, Entry> _inside = new Dictionary<Rigidbody, Entry>();
    private readonly List<Rigidbody> _toBurn = new List<Rigidbody>();
    private readonly List<Rigidbody> _stale = new List<Rigidbody>();
    private PickupController _pickup;

    private float _arrowAngle;
    private float _arrowVelocity;
    private bool _arrowReady;

    //Entering and leaving
    private void OnTriggerEnter(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null) return;

        //Another collider of an object that's already inside
        if (_inside.TryGetValue(rb, out Entry known))
        {
            known.colliders++;
            return;
        }

        if (!ShouldAffect(rb, other.gameObject)) return;

        _inside[rb] = new Entry { colliders = 1, timer = 0f };
        if (burnDelay <= 0f) Burn(rb);
    }

    private void OnTriggerExit(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || !_inside.TryGetValue(rb, out Entry entry)) return;

        //Left completely, so the timer starts over next time
        if (--entry.colliders <= 0) _inside.Remove(rb);
    }

    private void OnDisable() => _inside.Clear();

    //Burn timers
    private void Update()
    {
        if (isFurnaceKillzone) UpdateFurnaceGauge();
        if (_inside.Count == 0) return;

        _toBurn.Clear();
        _stale.Clear();

        foreach (KeyValuePair<Rigidbody, Entry> pair in _inside)
        {
            Rigidbody rb = pair.Key;

            //Destroyed while inside
            if (rb == null)
            {
                _stale.Add(rb);
                continue;
            }

            if (skipHeldItems && IsHeld(rb))
            {
                pair.Value.timer = 0f;
                continue;
            }

            pair.Value.timer += Time.deltaTime;
            if (pair.Value.timer >= burnDelay) _toBurn.Add(rb);
        }

        foreach (Rigidbody rb in _stale) _inside.Remove(rb);
        foreach (Rigidbody rb in _toBurn) Burn(rb);
    }

    //Furnace gauge
    private void UpdateFurnaceGauge()
    {
        if (furnace == null) furnace = FindFirstObjectByType<FurnaceAction>();
        if (furnace == null) return;

        float t = Mathf.Clamp01(furnace.FuelTimeLeft / furnace.OverheatValue);
        float target = Mathf.Lerp(-90f, 90f, t);

        //Start in place on the first frame
        if (!_arrowReady)
        {
            _arrowAngle = target;
            _arrowReady = true;
        }

        _arrowAngle = Mathf.SmoothDamp(_arrowAngle, target, ref _arrowVelocity, 0.2f);
        arrowObject.transform.localRotation = Quaternion.Euler(0f, 0f, _arrowAngle);
    }

    //Checks
    private bool ShouldAffect(Rigidbody rb, GameObject colliderObject)
    {
        if (isFurnaceKillzone && rb.TryGetComponent(out FurnaceFuel _)) return true;
        if (affectPills && rb.TryGetComponent(out Pill _)) return true;
        if (affectEaterEntities && rb.TryGetComponent(out PillEaterActionEntity _)) return true;

        //Layer and tag are on the rigidbody object or the collider's own object, prefabs often keep them on a child
        return LayerMatches(rb.gameObject) || LayerMatches(colliderObject) || TagMatches(rb.gameObject) || TagMatches(colliderObject);
    }

    private bool LayerMatches(GameObject go) => (affectedLayers.value & (1 << go.layer)) != 0;

    private bool TagMatches(GameObject go)
    {
        foreach (TagRule rule in affectedTags)
            if (rule.enabled && go.tag == rule.tag) return true;

        return false;
    }

    private bool IsHeld(Rigidbody rb)
    {
        if (_pickup == null) _pickup = FindFirstObjectByType<PickupController>();
        return _pickup.Held == rb;
    }

    //Burning
    private void Burn(Rigidbody rb)
    {
        _inside.Remove(rb);

        //Fuel feeds the furnace
        if (isFurnaceKillzone && rb.TryGetComponent(out FurnaceFuel fuel))
        {
            if (!fuel.TryConsume()) return;
            furnace.Burn(fuel.BurnValue);
        }

        if (IsHeld(rb)) _pickup.ForgetHeld();

        Vector3 position = rb.position;

        if (rb.TryGetComponent(out PillEaterActionEntity eater)) eater.Despawn();
        else Destroy(rb.gameObject);

        if (effectPrefab != null) Instantiate(effectPrefab, position, Quaternion.identity);
        SFXManager.instance.PlaySFX(burnSound, transform, 0.6f);
    }
}