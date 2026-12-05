using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class SubjectCard : MonoBehaviour
{
    private Vector3 _baseScale;
    private Vector3 _basePosition;
    private bool _shown;

    private SpriteRenderer[] _sprites;
    private Color[] _spriteColors;
    private TMP_Text[] _texts;
    private Color[] _textColors;
    private Color _timerBaseColor;
    private bool _greyed;
    private bool _holdGrade;
    private int _shownGrade = -1;   //-1 = update without popup
    private Vector3 _deltaStartPosition;

    [SerializeField] private string subjectId = "Math";
    [SerializeField] private string sceneName;

    [SerializeField] private Transform visuals;
    [SerializeField] private TMP_Text newAssignmentText;
    [SerializeField] private GameObject assignmentName;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text gradeText;
    [SerializeField] private TMP_Text deltaText;

    [SerializeField] private float hoverScale = 1.06f;
    [SerializeField] private float hoverLift = 0.05f;
    [SerializeField] private float hoverSpeed = 12f;
    [SerializeField] private float blinkInterval = 0.5f;
    [SerializeField] private float gradeAnimTime = 1.6f;
    [SerializeField] private float disabledBrightness = 0.45f;
    [SerializeField] private Color gainColor = new Color(0.2f, 0.75f, 0.3f);
    [SerializeField] private Color lossColor = new Color(0.9f, 0.2f, 0.2f);
    [SerializeField] private Color bonusTimerColor = new Color(0.3f, 0.9f, 0.4f);

    public bool Hovered { get; set; }
    public string SubjectId => subjectId;
    public string SceneName => sceneName;
    public bool CanOpen => AssignmentManager.Instance != null && AssignmentManager.Instance.IsActive(subjectId);

    //Setup
    private void Awake()
    {
        _baseScale = visuals.localScale;
        _basePosition = visuals.localPosition;
        _timerBaseColor = timerText.color;
        _deltaStartPosition = deltaText.transform.localPosition;
        DeathSequence.Respawned += OnRespawned;

        //Original colors
        _sprites = visuals.GetComponentsInChildren<SpriteRenderer>(true);
        _spriteColors = new Color[_sprites.Length];
        for (int i = 0; i < _sprites.Length; i++) _spriteColors[i] = _sprites[i].color;

        var texts = new List<TMP_Text>(visuals.GetComponentsInChildren<TMP_Text>(true));
        if (!texts.Contains(gradeText))
        {
            texts.Add(gradeText);
        }
        texts.Remove(deltaText);
        texts.Remove(timerText);
        _texts = texts.ToArray();
        _textColors = new Color[_texts.Length];
        for (int i = 0; i < _texts.Length; i++) _textColors[i] = _texts[i].color;

        ApplyState(false);
    }

    private void OnEnable()
    {
        Hovered = false;

        //Clear a popup that was cut off
        _holdGrade = false;
        deltaText.gameObject.SetActive(false);
        deltaText.transform.localPosition = _deltaStartPosition;
        gradeText.transform.localScale = Vector3.one;
    }

    private void OnDestroy()
    {
        DeathSequence.Respawned -= OnRespawned;
    }

    private void OnRespawned()
    {
        _shownGrade = -1;
    }

    private void Update()
    {
        AssignmentManager manager = AssignmentManager.Instance;
        bool active = false;
        bool disabled = false;

        //Grade
        if (manager != null)
        {
            active = manager.IsActive(subjectId);
            disabled = !active && manager.IsDisabled(subjectId);

            if (!_holdGrade)
            {
                int grade = manager.GradeIndex(subjectId);

                if (_shownGrade >= 0 && grade != _shownGrade)
                {
                    PlayGradeChange(_shownGrade - grade, manager.LetterFor(_shownGrade), manager.LetterFor(grade));
                }
                else
                {
                    gradeText.text = manager.GradeLetter(subjectId);
                }
                
                _shownGrade = grade;
            }
        }

        //Disabled look
        if (disabled != _greyed)
        {
            _greyed = disabled;

            float brightness = 1f;
            if (_greyed) brightness = disabledBrightness;
            Color tint = new Color(brightness, brightness, brightness, 1f);

            for (int i = 0; i < _sprites.Length; i++) _sprites[i].color = _spriteColors[i] * tint;
            for (int i = 0; i < _texts.Length; i++) _texts[i].color = _textColors[i] * tint;
        }

        //Timer
        if (active != _shown) ApplyState(active);
        if (active)
        {
            int seconds = Mathf.CeilToInt(manager.TimeLeft(subjectId));
            timerText.text = $"{seconds / 60}:{seconds % 60:00}";
            timerText.color = _timerBaseColor;
            if (manager.IsBonus(subjectId))
            {
                timerText.color = bonusTimerColor;
            }
            newAssignmentText.enabled = Mathf.Repeat(Time.unscaledTime, blinkInterval * 2f) < blinkInterval;
        }

        //Hover
        Vector3 targetScale = _baseScale;
        Vector3 targetPosition = _basePosition;
        if (Hovered)
        {
            targetScale *= hoverScale;
            targetPosition += Vector3.up * hoverLift;
        }

        float step = hoverSpeed * Time.unscaledDeltaTime;
        visuals.localScale = Vector3.Lerp(visuals.localScale, targetScale, step);
        visuals.localPosition = Vector3.Lerp(visuals.localPosition, targetPosition, step);
    }

    private void ApplyState(bool active)
    {
        _shown = active;
        newAssignmentText.gameObject.SetActive(active);
        assignmentName.SetActive(active);
        timerText.gameObject.SetActive(active);
    }

    //Grade change popup
    public float PlayGradeChange(int delta, string oldLetter, string newLetter)
    {
        _shownGrade -= delta;   //stops Update playing it twice
        StartCoroutine(GradeRoutine(delta, oldLetter, newLetter));
        return gradeAnimTime;
    }

    private IEnumerator GradeRoutine(int delta, string oldLetter, string newLetter)
    {
        _holdGrade = true;
        gradeText.text = oldLetter;

        Color color = lossColor;
        string label = delta.ToString();
        if (delta > 0)
        {
            color = gainColor;
            label = $"+{delta}";
        }

        deltaText.gameObject.SetActive(true);
        deltaText.text = label;
        bool swapped = false;

        for (float t = 0f; t < gradeAnimTime; t += Time.unscaledDeltaTime)
        {
            float progress = t / gradeAnimTime;
            deltaText.transform.localPosition = _deltaStartPosition + Vector3.up * (0.4f * progress);
            color.a = Mathf.Clamp01(1f - (progress - 0.7f) / 0.3f);   //fade near the end
            deltaText.color = color;

            //Swap letter with a pop
            if (!swapped && progress > 0.35f)
            {
                swapped = true;
                gradeText.text = newLetter;
                gradeText.transform.localScale = Vector3.one * 1.4f;
            }
            gradeText.transform.localScale = Vector3.Lerp(gradeText.transform.localScale, Vector3.one, 10f * Time.unscaledDeltaTime);
            yield return null;
        }

        deltaText.gameObject.SetActive(false);
        deltaText.transform.localPosition = _deltaStartPosition;
        gradeText.transform.localScale = Vector3.one;
        _holdGrade = false;
    }
}