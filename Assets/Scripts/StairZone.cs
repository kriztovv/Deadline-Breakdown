using UnityEngine;

public class StairZone : MonoBehaviour
{
    private float _normalStepOffset;
    private CharacterController _controller;

    [SerializeField] private float stairStepOffset = 0.75f;

    //Step height boost
    private void OnTriggerEnter(Collider other)
    {
        if (_controller != null || !other.TryGetComponent(out CharacterController controller)) return;

        _controller = controller;
        _normalStepOffset = controller.stepOffset;
        controller.stepOffset = stairStepOffset;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == _controller)
        {
            Restore();
        }
    }

    private void OnDisable()
    {
        Restore();
    }

    private void Restore()
    {
        if (_controller == null) return;

        _controller.stepOffset = _normalStepOffset;
        _controller = null;
    }
}