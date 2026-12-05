using UnityEngine;
using UnityEngine.Events;

public class ClassroomClickable : MonoBehaviour
{
    public UnityEvent onClick;
    public bool Interactable { get; set; } = true;
    public bool Hovered { get; set; }

    private const float HoverScale = 1.06f;
    private const float HoverSpeed = 12f;

    private Vector3 _baseScale;

    [SerializeField] private Transform visuals;

    private void Awake()
    {
        _baseScale = visuals.localScale;
    }

    private void OnEnable()
    {
        Hovered = false;
    }

    //Hover animation
    private void Update()
    {
        Vector3 target = _baseScale;
        if (Hovered) target *= HoverScale;

        visuals.localScale = Vector3.Lerp(visuals.localScale, target, HoverSpeed * Time.unscaledDeltaTime);
    }
}