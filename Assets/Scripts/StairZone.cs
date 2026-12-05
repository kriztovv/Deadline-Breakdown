using UnityEngine;

[RequireComponent(typeof(Collider))]
public class StairZone : MonoBehaviour
{
    [SerializeField] private float stairStepOffset = 0.75f;   // just above your tallest step

    private float _normalStepOffset;
    private CharacterController _controller;   // who we boosted, if anyone

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (_controller != null || !other.TryGetComponent(out CharacterController cc)) return;

        _controller = cc;
        _normalStepOffset = cc.stepOffset;   // remember the normal value
        cc.stepOffset = stairStepOffset;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == _controller) Restore();
    }

    private void OnDisable() => Restore();   // also runs on scene unload

    private void Restore()
    {
        if (_controller == null) return;   // nobody boosted, or the player was destroyed

        _controller.stepOffset = _normalStepOffset;
        _controller = null;
    }
}
