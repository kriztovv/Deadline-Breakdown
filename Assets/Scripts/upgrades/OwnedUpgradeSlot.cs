using UnityEngine;

public class OwnedUpgradeSlot : MonoBehaviour
{
    public SpriteRenderer icon;
    [SerializeField] private float popTime = 0.25f;

    private float _t;
    private Vector3 _baseScale;

    private void Awake()
    {
        _baseScale = transform.localScale;
        transform.localScale = Vector3.zero;
    }

    //Pop in
    private void Update()
    {
        if (_t >= 1f) return;

        _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / popTime);
        float overshoot = 1f + 0.2f * Mathf.Sin(_t * Mathf.PI);
        transform.localScale = _baseScale * Mathf.SmoothStep(0f, 1f, _t) * overshoot;
    }
}