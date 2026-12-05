using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class DeathSequence : MonoBehaviour
{
    public EnergyEffectController energyEffect;
    public PixelSortController pixelSort;
    public float delayBeforePixelSort = 0.5f;

    [Tooltip("How long the energy takes to drop to 0, in seconds.")]
    public float energyDropDuration = 1.5f;

    [Tooltip("X = normalized time (0-1), Y = progress (0 = start energy, 1 = zero energy).")]
    public AnimationCurve energyCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [SerializeField] private GameObject deathHud;
    [SerializeField] private AudioSource music;
    
    [SerializeField] private GameObject transitionObject;
    private RectTransform _transitionCanvas;
    private CanvasGroup _transitionGroup;

    [Header("Cause of death text")]
    [Tooltip("The CauseOfDeath canvas. It stays hidden until the player dies.")]
    [SerializeField] private GameObject causeOfDeathCanvas;
    [Tooltip("The DeathText TextMeshPro object inside the canvas. This is the object that slides, " +
             "so place it where it should rest.")]
    [SerializeField] private TMP_Text deathText;
    [Tooltip("Used when TriggerDeath() is called without text. Leave empty to show nothing.")]
    [SerializeField] private string defaultCauseOfDeath = "";
    [Tooltip("Seconds after the pixel sort starts before the text begins to appear.")]
    [SerializeField] private float causeDelay = 2f;
    [Tooltip("How far below its resting position the text starts, in canvas units.")]
    [SerializeField] private float causeSlideDistance = 60f;
    [SerializeField] private float causeInDuration = 1.2f;
    [Tooltip("Slide-in. X = normalized time, Y = progress (0 = start, 1 = resting position, full opacity).")]
    [SerializeField] private AnimationCurve causeInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Where the text slides to when it leaves, relative to its resting position (+Y = up).")]
    [SerializeField] private Vector2 causeExitOffset = new Vector2(0f, 120f);
    [SerializeField] private float causeOutDuration = 0.8f;
    [Tooltip("Slide-out. X = normalized time, Y = progress (0 = resting position, 1 = gone).")]
    [SerializeField] private AnimationCurve causeOutCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    public bool deathFinished;

    public static event System.Action Died;
    public static event System.Action Respawned;

    private CanvasGroup causeGroup;
    private Vector2 causeRestPos;
    private bool hudShown;
    private Coroutine causeRoutine;

    private void Awake()
    {
        if (deathText != null)
            causeRestPos = deathText.rectTransform.anchoredPosition;

        if (causeOfDeathCanvas != null)
        {
            // A CanvasGroup fades everything in the canvas at once.
            causeGroup = causeOfDeathCanvas.GetComponent<CanvasGroup>();
            if (causeGroup == null)
                causeGroup = causeOfDeathCanvas.AddComponent<CanvasGroup>();

            HideCauseImmediate();
        }
        
        _transitionCanvas = transitionObject.GetComponent<RectTransform>();
        _transitionGroup = transitionObject.GetComponent<CanvasGroup>();
    }

    // Call without text to use "Default Cause Of Death" (or show nothing if that is empty).
    public void TriggerDeath() => TriggerDeath(defaultCauseOfDeath);

    // Example: deathSequence.TriggerDeath("Took one pill too many");
    public void TriggerDeath(string causeOfDeath)
    {
        if (energyEffect == null || pixelSort == null)
            return;
        Died?.Invoke();

        hudShown = false;
        StartCoroutine(DeathRoutine());
        StartCoroutine(DeathHudCouroutine());

        if (!string.IsNullOrWhiteSpace(causeOfDeath) && causeOfDeathCanvas != null && deathText != null)
            causeRoutine = StartCoroutine(CauseOfDeathRoutine(causeOfDeath));
    }

    private void Update()
    {
        if (!deathFinished || Keyboard.current == null) return;
        if (Keyboard.current.rKey.wasPressedThisFrame) StartCoroutine(FadeDeathScreen());
    }

    private IEnumerator FadeDeathScreen()
    {
        _transitionCanvas.localRotation = Quaternion.Euler(0f, 0f, 0f);
        transitionObject.SetActive(true);
        _transitionGroup.alpha = 0f;

        while (_transitionGroup.alpha < 1f)
        {
            _transitionGroup.alpha = Mathf.MoveTowards(_transitionGroup.alpha, 1f, Time.unscaledDeltaTime / 0.5f);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.5f);
        SceneManager.LoadScene(gameObject.scene.name, LoadSceneMode.Single);
    }
    
    private IEnumerator FadeOutMusic()
    {
        while (music.volume > 0)
        {
            music.volume -= 0.001f;
            yield return null;
        }
        music.volume = 0;
        music.Stop();
    }

    IEnumerator DeathRoutine()
    {
        pixelSort.TriggerAfterDelay(delayBeforePixelSort);
        StartCoroutine(FadeOutMusic());

        float startEnergy = energyEffect.energy;
        float elapsed = 0f;

        while (elapsed < energyDropDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / energyDropDuration);

            // Curve output: 0 = full start energy, 1 = fully drained
            float progress = energyCurve.Evaluate(t);
            energyEffect.SetEnergy(Mathf.LerpUnclamped(startEnergy, 0f, progress));

            yield return null;
        }

        //energyEffect.SetEnergy(0f);
    }

    IEnumerator DeathHudCouroutine()
    {
        deathFinished = false;
        yield return new WaitForSecondsRealtime(8);
        deathHud.SetActive(true);
        hudShown = true;   // tells the cause-of-death text to slide away
        deathFinished = true;
    }

    // The cause-of-death text: waits, slides up while fading in, holds, then slides away
    // at the moment the death HUD appears.
    IEnumerator CauseOfDeathRoutine(string text)
    {
        deathText.text = text;

        // "A while after the sorting starts": the sort starts delayBeforePixelSort after death.
        yield return new WaitForSecondsRealtime(delayBeforePixelSort + causeDelay);

        // Slide up from below while fading in.
        SetCauseIn(0f);
        causeOfDeathCanvas.SetActive(true);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, causeInDuration);
            SetCauseIn(causeInCurve.Evaluate(Mathf.Clamp01(t)));
            yield return null;
        }
        SetCauseIn(1f);

        // Hold until the death HUD appears.
        while (!hudShown)
            yield return null;

        // Slide away (and fade out) as the HUD appears.
        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, causeOutDuration);
            SetCauseOut(causeOutCurve.Evaluate(Mathf.Clamp01(t)));
            yield return null;
        }

        HideCauseImmediate();
        causeRoutine = null;
    }

    // progress 0 = transparent and shifted down, 1 = resting position at full opacity
    private void SetCauseIn(float progress)
    {
        causeGroup.alpha = Mathf.Clamp01(progress);
        Vector2 startPos = causeRestPos + Vector2.down * causeSlideDistance;
        deathText.rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, causeRestPos, progress);
    }

    // progress 0 = resting position at full opacity, 1 = gone
    private void SetCauseOut(float progress)
    {
        causeGroup.alpha = 1f - Mathf.Clamp01(progress);
        deathText.rectTransform.anchoredPosition =
            Vector2.LerpUnclamped(causeRestPos, causeRestPos + causeExitOffset, progress);
    }

    private void HideCauseImmediate()
    {
        if (causeGroup != null)
            causeGroup.alpha = 0f;
        if (deathText != null)
            deathText.rectTransform.anchoredPosition = causeRestPos;
        if (causeOfDeathCanvas != null)
            causeOfDeathCanvas.SetActive(false);
    }

    public void resetEnergy()
    {
        deathFinished = false;

        if (causeRoutine != null)
        {
            StopCoroutine(causeRoutine);
            causeRoutine = null;
        }
        HideCauseImmediate();
        hudShown = false;

        if (energyEffect == null)
            return;

        energyEffect.SetEnergy(100f);
    }
}