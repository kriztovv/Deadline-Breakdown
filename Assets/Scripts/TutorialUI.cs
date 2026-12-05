using UnityEngine;
using UnityEngine.InputSystem;

public class TutorialUI : MonoBehaviour
{
    private float _timer;
    private bool _visible = true;

    [SerializeField] private CanvasGroup tutorialGroup;
    [SerializeField] private float showDuration = 15f;
    [SerializeField] private float fadeSpeed = 3f;

    private void Start()
    {
        _timer = showDuration;
        tutorialGroup.alpha = 0f;
    }

    private void Update()
    {
        //Toggle
        if (Keyboard.current.hKey.wasPressedThisFrame)
        {
            _visible = !_visible;
            _timer = showDuration;
        }
        //Auto hide
        if (_visible)
        {
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _visible = false;
            }
        }

        //Fade
        float targetAlpha = 0f;
        if (_visible)
        {
            targetAlpha = 1f;
        }
        tutorialGroup.alpha = Mathf.MoveTowards(tutorialGroup.alpha, targetAlpha, fadeSpeed * Time.deltaTime);
    }
}
