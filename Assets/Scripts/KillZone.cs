using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class KillZone : MonoBehaviour
{
    [System.Serializable]
    public class TagRule
    {
        public string tag = "Untagged";
        public bool enabled = true;
    }

    [Header("What it affects")]
    [SerializeField] private bool affectPills = true;
    [SerializeField] private bool affectEaterEntities = true;
    [SerializeField] private LayerMask affectedLayers;           // e.g. Pickupable; leave on Nothing to ignore layers
    [SerializeField] private List<TagRule> affectedTags = new List<TagRule>();
    
    [Header("Furnace settings")]
    [SerializeField] private bool isFurnaceKillzone;
    [SerializeField] private FurnaceAction furnace;
    [SerializeField] private GameObject arrowObject;
    [SerializeField] private float angleAtEmpty = 110f;    // arrow Z rotation at 0
    [SerializeField] private float angleAtMax = -110f;     // arrow Z rotation at the overheat value
    private float _lastGaugeValue = float.NaN;
    
    [Header("Timing")]
    [SerializeField, Min(0f)] private float burnDelay = 0f;      // seconds an object must stay inside; 0 = instant
    [SerializeField] private bool skipHeldItems = false;         // don't burn what the player is holding

    [Header("Feedback (optional)")]
    [SerializeField] private GameObject effectPrefab;            // spawned where the object was, e.g. a puff of smoke
    [SerializeField] private AudioClip burnSound;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 0.6f;
    [SerializeField] private UnityEvent onBurned;

    [SerializeField] private float arrowSmoothTime = 0.3f;   // roughly how long the arrow takes to catch up
    private float _arrowAngle, _arrowVelocity;
    private bool _arrowReady;
    
    private class Entry { public int colliders; public float timer; }

    private readonly Dictionary<Rigidbody, Entry> _inside = new Dictionary<Rigidbody, Entry>();
    private readonly List<Rigidbody> _toBurn = new List<Rigidbody>();
    private readonly List<Rigidbody> _stale = new List<Rigidbody>();
    private PickupController _pickup;

    private void OnTriggerEnter(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null) return;

        // another collider of an object that's already inside
        if (_inside.TryGetValue(rb, out Entry known)) { known.colliders++; return; }

        if (!ShouldAffect(rb, other.gameObject)) return;

        _inside[rb] = new Entry { colliders = 1, timer = 0f };
        if (burnDelay <= 0f) Burn(rb);
    }
    
    private void OnTriggerExit(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || !_inside.TryGetValue(rb, out Entry entry)) return;

        if (--entry.colliders <= 0) _inside.Remove(rb);   // left completely, so the timer starts over next time
    }

    private void OnDisable() => _inside.Clear();

    private void Update()
    {
        if (isFurnaceKillzone) UpdateFurnaceGauge();
        if (_inside.Count == 0) return;

        _toBurn.Clear();
        _stale.Clear();

        foreach (var pair in _inside)
        {
            Rigidbody rb = pair.Key;
            if (rb == null) { _stale.Add(rb); continue; }           // destroyed while inside

            if (skipHeldItems && IsHeld(rb)) { pair.Value.timer = 0f; continue; }

            pair.Value.timer += Time.deltaTime;
            if (pair.Value.timer >= burnDelay) _toBurn.Add(rb);
        }

        foreach (Rigidbody rb in _stale) _inside.Remove(rb);
        foreach (Rigidbody rb in _toBurn) Burn(rb);
    }

    private void UpdateFurnaceGauge()
    {
        if (furnace == null)
        {
            furnace = FindFirstObjectByType<FurnaceAction>();
            if (furnace == null) return;
        }
        if (arrowObject == null) return;

        float t = Mathf.Clamp01(furnace.FuelTimeLeft / furnace.OverheatValue);
        float target = Mathf.Lerp(angleAtEmpty, angleAtMax, t);

        if (!_arrowReady) { _arrowAngle = target; _arrowReady = true; }   // first frame: start in place, no sweep from 0
        _arrowAngle = Mathf.SmoothDamp(_arrowAngle, target, ref _arrowVelocity, arrowSmoothTime);   // not SmoothDampAngle: the range 110 to -110 must not take the short way through 180
        arrowObject.transform.localRotation = Quaternion.Euler(0f, 0f, _arrowAngle);
    }
    
    private bool ShouldAffect(Rigidbody rb, GameObject collider)
    {
        if (isFurnaceKillzone && rb.TryGetComponent(out FurnaceFuel _)) return true;   // fuel is burned here

        if (affectPills && rb.TryGetComponent(out Pill _)) return true;
        if (affectEaterEntities && rb.TryGetComponent(out PillEaterActionEntity _)) return true;

        // layer and tag are checked on both the rigidbody object and the collider's own object,
        // because prefabs often keep them on a child
        if (LayerMatches(rb.gameObject) || LayerMatches(collider)) return true;
        if (TagMatches(rb.gameObject) || TagMatches(collider)) return true;

        return false;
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
        return _pickup != null && _pickup.Held == rb;
    }

    private void Burn(Rigidbody rb)
    {
        _inside.Remove(rb);

        // fuel feeds the furnace
        if (isFurnaceKillzone && rb.TryGetComponent(out FurnaceFuel fuel))
        {
            if (!fuel.TryConsume()) return;   // another collider of this object already burned it
            if (furnace == null) furnace = FindFirstObjectByType<FurnaceAction>();
            if (furnace != null) furnace.Burn(fuel.BurnValue);
        }

        // let go of it first if the player is holding it, so the pickup script doesn't keep a dead reference
        if (_pickup == null) _pickup = FindFirstObjectByType<PickupController>();
        if (_pickup != null && _pickup.Held == rb) _pickup.ForgetHeld();

        Vector3 position = rb.position;

        if (rb.TryGetComponent(out PillEaterActionEntity eater)) eater.Despawn();   // gone, no explosion
        else Destroy(rb.gameObject);

        if (effectPrefab != null) Instantiate(effectPrefab, position, Quaternion.identity);
        if (burnSound != null && SFXManager.instance != null)
            SFXManager.instance.PlaySFX(burnSound, transform, soundVolume);
        onBurned?.Invoke();
    }
}