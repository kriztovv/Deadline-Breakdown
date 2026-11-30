using UnityEngine;

[RequireComponent(typeof(Collider))]
public class StairZone : MonoBehaviour
{
    [SerializeField] private float stairStepOffset = 0.75f;   // just above your tallest step

    private float _normalStepOffset;
    private bool _inside;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (_inside || !other.TryGetComponent(out CharacterController cc)) return;

        _inside = true;
        _normalStepOffset = cc.stepOffset;   // remember the normal value
        cc.stepOffset = stairStepOffset;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!_inside || !other.TryGetComponent(out CharacterController cc)) return;

        _inside = false;
        cc.stepOffset = _normalStepOffset;
    }
}
