using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class pressBombardment : minigameController
{
    private enum Phase { Reading, Answering, Feedback, Finished }

    [SerializeField] private AudioClip tickLoopSound;
    [SerializeField] private AudioClip correctSound;
    [SerializeField] private AudioClip wrongSound;
    [SerializeField] private AudioClip moveSound;
    private AudioSource _tickSource;

    [SerializeField] private businessQuestion[] questions;
    [SerializeField] private businessQuestion tutorialQuestion;
    [SerializeField] private int questionCount = 10;
    [SerializeField] private bool shuffleAnswers = true;
    public bool tutorial;

    [SerializeField] private TMP_Text questionText;
    [SerializeField] private GameObject[] answerObjects;
    [SerializeField] private Transform timerBar;

    [SerializeField] private Color hoverTint = new Color(1f, 0.92f, 0.5f, 1f);
    [SerializeField] private Color correctColor = new Color(0.3f, 0.85f, 0.3f, 1f);
    [SerializeField] private Color wrongColor = new Color(0.9f, 0.25f, 0.25f, 1f);

    [SerializeField] private GameObject backgroundObject;
    [SerializeField] private Sprite neutralBackground;
    [SerializeField] private Sprite correctBackground;
    [SerializeField] private Sprite wrongBackground;

    [SerializeField] private KeyCode confirmKey = KeyCode.Space;
    [SerializeField] private bool timersIgnoreTimeScale;

    [System.NonSerialized] public float startReadTime = 3f;
    [System.NonSerialized] public float startAnswerTime = 4f;
    private float _readTime;
    private float _answerTime;

    private readonly List<businessQuestion> _pool = new List<businessQuestion>();
    private businessQuestion _current;
    private int[] _order;
    private int _asked;
    private int _hover = -1;

    private Phase _phase = Phase.Finished;
    private float _timer;
    private bool _tutorialActive;
    private bool _lastCorrect;
    private bool _perfect = true;

    private TMP_Text[] _answerTexts;
    private SpriteRenderer[] _answerSprites;
    private Color[] _baseColors;

    private SpriteRenderer _backgroundSprite;
    private Image _backgroundImage;
    private float _backgroundTimer;

    private Vector3 _barFullScale;
    private float _barLeftEdge;
    private float _barSpriteMinX;

    public int QuestionCount { get => questionCount; set => questionCount = value; }

    //Setup
    public void StartGame()
    {
        int n = answerObjects.Length;
        _answerTexts = new TMP_Text[n];
        _answerSprites = new SpriteRenderer[n];
        _baseColors = new Color[n];

        for (int i = 0; i < n; i++)
        {
            _answerTexts[i] = answerObjects[i].GetComponentInChildren<TMP_Text>(true);
            _answerSprites[i] = answerObjects[i].GetComponentInChildren<SpriteRenderer>(true);

            if (_answerSprites[i] != null) _baseColors[i] = _answerSprites[i].color;
            else _baseColors[i] = _answerTexts[i].color;
        }

        _backgroundSprite = backgroundObject.GetComponentInChildren<SpriteRenderer>(true);
        _backgroundImage = backgroundObject.GetComponentInChildren<Image>(true);
        SetBackground(neutralBackground);

        _barFullScale = timerBar.localScale;
        _barSpriteMinX = timerBar.GetComponent<SpriteRenderer>().sprite.bounds.min.x;
        _barLeftEdge = timerBar.localPosition.x + _barSpriteMinX * _barFullScale.x;
        timerBar.gameObject.SetActive(false);

        if (_tickSource == null)
        {
            _tickSource = gameObject.AddComponent<AudioSource>();
            _tickSource.clip = tickLoopSound;
            _tickSource.loop = true;
            _tickSource.playOnAwake = false;
            _tickSource.spatialBlend = 0f;
            _tickSource.volume = 0.8f;
        }

        if (questions.Length == 0) questions = Resources.LoadAll<businessQuestion>("BusinessQuestions");

        _pool.Clear();
        _pool.AddRange(questions);

        _asked = 0;
        _readTime = startReadTime;
        _answerTime = startAnswerTime;
        _tutorialActive = tutorial;

        if (tutorial)
        {
            _pool.Remove(tutorialQuestion);
            LoadTutorialQuestion();
        }
        else NextQuestion();
    }

    //Question flow
    private void LoadTutorialQuestion()
    {
        _current = tutorialQuestion;
        LoadQuestion(startReadTime);
    }

    private void NextQuestion()
    {
        if (_asked >= questionCount)
        {
            Finish();
            return;
        }

        int index = Random.Range(0, _pool.Count);
        _current = _pool[index];
        _pool.RemoveAt(index);
        _asked++;
        LoadQuestion(_readTime);
    }

    private void LoadQuestion(float readTime)
    {
        int n = _current.answers.Length;
        _order = new int[n];
        for (int i = 0; i < n; i++) _order[i] = i;

        //Shuffle top 3, "I don't know" stays
        if (shuffleAnswers)
        {
            for (int i = 2; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (_order[i], _order[j]) = (_order[j], _order[i]);
            }
        }

        SetHover(-1);
        foreach (GameObject answer in answerObjects) answer.SetActive(false);
        timerBar.gameObject.SetActive(false);
        questionText.text = _current.questionText;

        _phase = Phase.Reading;
        _timer = readTime;
    }

    private void ShowAnswers()
    {
        for (int i = 0; i < answerObjects.Length; i++)
        {
            bool has = i < _current.answers.Length;
            answerObjects[i].SetActive(has);
            if (has) _answerTexts[i].text = _current.answers[_order[i]].text;
        }

        _phase = Phase.Answering;
        _timer = _answerTime;
        timerBar.gameObject.SetActive(!_tutorialActive);
        SetTick(!_tutorialActive);
        if (!_tutorialActive) UpdateBar();
        SetHover(CurrentChoice());
    }

    private void Finish()
    {
        _phase = Phase.Finished;
        _backgroundTimer = 0f;
        SetBackground(neutralBackground);
        SetHover(-1);
        foreach (GameObject answer in answerObjects) answer.SetActive(false);
        timerBar.gameObject.SetActive(false);
        SetTick(false);
        questionText.text = "";

        if (_perfect) AssignmentManager.Instance.Improve("Marketing");

        ClassroomInput.Instance.CloseMinigame(true);
    }

    //Update
    protected override void MgUpdate()
    {
        float delta = timersIgnoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;

        if (_backgroundTimer > 0f)
        {
            _backgroundTimer -= delta;
            if (_backgroundTimer <= 0f) SetBackground(neutralBackground);
        }

        if (_phase == Phase.Finished) return;

        _timer -= delta;

        switch (_phase)
        {
            case Phase.Reading:
                if (_timer <= 0f) ShowAnswers();
                break;

            case Phase.Answering:
                SetHover(CurrentChoice());
                if (_tutorialActive) break;
                UpdateBar();
                if (_timer <= 0f) Confirm();
                _tickSource.pitch = Mathf.Lerp(1.4f, 1f, _timer / _answerTime);
                break;

            case Phase.Feedback:
                if (_timer <= 0f) EndFeedback();
                else ApplyFeedback(Mathf.FloorToInt((1f - _timer) / 0.15f) % 2 == 0);
                break;
        }
    }

    //Input
    protected override void OnKeyPressed(KeyCode key)
    {
        if (key == confirmKey && _phase == Phase.Answering) Confirm();
    }

    //W+D top, D middle, S+D bottom, nothing default
    private int CurrentChoice()
    {
        Vector2 m = MovementInput;

        if (m.x <= 0.5f) return 3;
        if (m.y > 0.5f) return 0;
        if (m.y < -0.5f) return 2;
        return 1;
    }

    //Confirming and feedback
    private void Confirm()
    {
        int index = CurrentChoice();
        bool correct = index < _order.Length && _current.answers[_order[index]].isCorrect;
        _lastCorrect = correct;

        if (correct) SFXManager.instance.PlaySFX(correctSound, transform, 0.7f);
        else SFXManager.instance.PlaySFX(wrongSound, transform, 1f);

        if (!correct && !_tutorialActive)
        {
            AssignmentManager.Instance.Worsen("Marketing");
            _perfect = false;
        }

        SetBackground(correct ? correctBackground : wrongBackground);
        _backgroundTimer = 1.5f;

        //Next question gets harder
        if (!_tutorialActive)
        {
            _readTime = Mathf.Max(0.5f, _readTime - 0.25f);
            _answerTime = Mathf.Max(1.5f, _answerTime - 0.25f);
        }

        SetHover(-1);
        timerBar.gameObject.SetActive(false);
        SetTick(false);
        _phase = Phase.Feedback;
        _timer = 1f;
        ApplyFeedback(true);
    }

    private void ApplyFeedback(bool on)
    {
        for (int i = 0; i < answerObjects.Length; i++)
        {
            if (!answerObjects[i].activeSelf) continue;

            bool isCorrect = i < _order.Length && _current.answers[_order[i]].isCorrect;
            Color color = _baseColors[i];
            if (on) color = isCorrect ? correctColor : wrongColor;
            SetAnswerColor(i, color);
        }
    }

    private void EndFeedback()
    {
        for (int i = 0; i < answerObjects.Length; i++) SetAnswerColor(i, _baseColors[i]);

        if (_tutorialActive && !_lastCorrect)
        {
            LoadTutorialQuestion();
            return;
        }

        _tutorialActive = false;
        NextQuestion();
    }

    //Visuals
    private void SetBackground(Sprite sprite)
    {
        if (_backgroundSprite != null) _backgroundSprite.sprite = sprite;
        if (_backgroundImage != null) _backgroundImage.sprite = sprite;
    }

    private void SetHover(int index)
    {
        if (index == _hover) return;

        if (_phase == Phase.Answering && _hover >= 0 && index >= 0)
            SFXManager.instance.PlaySFX(moveSound, transform, 0.5f);

        if (_hover >= 0) SetAnswerColor(_hover, _baseColors[_hover]);
        _hover = index;
        if (_hover >= 0) SetAnswerColor(_hover, _baseColors[_hover] * hoverTint);
    }

    private void SetAnswerColor(int i, Color color)
    {
        if (_answerSprites[i] != null) _answerSprites[i].color = color;
        else _answerTexts[i].color = color;
    }

    //Tick
    private void SetTick(bool on)
    {
        if (on && !_tickSource.isPlaying) _tickSource.Play();
        else if (!on && _tickSource.isPlaying) _tickSource.Stop();
    }

    //Timer bar
    private void UpdateBar()
    {
        float fraction = Mathf.Clamp01(_timer / _answerTime);

        Vector3 scale = _barFullScale;
        scale.x = _barFullScale.x * fraction;
        timerBar.localScale = scale;

        Vector3 pos = timerBar.localPosition;
        pos.x = _barLeftEdge - _barSpriteMinX * scale.x;
        timerBar.localPosition = pos;
    }
}