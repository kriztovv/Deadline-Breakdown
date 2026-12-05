using UnityEngine;

public class OutlineBoost : MonoBehaviour
{
    [SerializeField] private float boostedWidth = 4f;
    [SerializeField] private Color boostedColor = Color.red;

    private Outline _outline;
    private Outline.Mode _baseMode;
    private Color _baseColor;
    private float _baseWidth;

    private bool _boosted;

    private void Awake()
    {
        _outline = GetComponentInChildren<Outline>();

        _baseMode = _outline.OutlineMode;
        _baseColor = _outline.OutlineColor;
        _baseWidth = _outline.OutlineWidth;
    }

    private void Update()
    {
        bool want = UpgradeManager.Get("pillGlow", 0f) >= 1f;
        if (want == _boosted) return;
        _boosted = want;

        if (want)
        {
            _outline.OutlineMode = Outline.Mode.OutlineAll;
            _outline.OutlineColor = boostedColor;
            _outline.OutlineWidth = boostedWidth;
        }
        else
        {
            _outline.OutlineMode = _baseMode;
            _outline.OutlineColor = _baseColor;
            _outline.OutlineWidth = _baseWidth;
        }
    }
}