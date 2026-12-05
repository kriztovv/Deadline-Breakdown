using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class bugfix : minigameController
{
    public bool tutorial;
    public bool perfect = true;
    public int maxBugs = 5;
    public float spawnInterval = 3f;

    [SerializeField] private GameObject bugPrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private GameObject gameRoot;
    [SerializeField] private GameObject tutorialRoot;
    [SerializeField] private Transform timerBar;

    private const float minSpawnInterval = 0.1f;
    private const float rampDuration = 40f;
    private const int tutorialBugsRequired = 4;
    private const float maxTime = 20f;
    private const float startTime = 15f;

    private readonly List<GameObject> _bugs = new List<GameObject>();
    private float _startTime;
    private float _nextSpawn;

    private bool _running;
    private bool _finished;
    private bool _inTutorial;
    private int _tutorialEliminated;

    private float timeLeft;
    private bool _barReady;
    private Vector3 _barFullScale;
    private float _barLeftEdge;
    private float _barSpriteMinX;

    //Start
    public void StartGame()
    {
        _finished = false;
        _running = false;

        if (tutorial)
        {
            _inTutorial = true;
            _tutorialEliminated = 0;
            gameRoot.SetActive(false);
            tutorialRoot.SetActive(true);
            // ANIMATION: tutorial intro
        }
        else BeginGame();
    }

    private void BeginGame()
    {
        _inTutorial = false;
        tutorialRoot.SetActive(false);
        gameRoot.SetActive(true);

        _startTime = Time.time;
        _nextSpawn = 0f;
        timeLeft = startTime;

        if (!_barReady)
        {
            _barReady = true;
            _barFullScale = timerBar.localScale;
            _barSpriteMinX = timerBar.GetComponent<SpriteRenderer>().sprite.bounds.min.x;
            _barLeftEdge = timerBar.localPosition.x + _barSpriteMinX * _barFullScale.x;
        }

        UpdateBar();
        _running = true;
    }

    //Tutorial
    protected override void MgOnEnable() => bugRightclick.Eliminated += OnBugEliminated;
    protected override void MgOnDisable() => bugRightclick.Eliminated -= OnBugEliminated;

    private void OnBugEliminated(bugRightclick bug)
    {
        if (!_inTutorial) return;

        _tutorialEliminated++;
        if (_tutorialEliminated == tutorialBugsRequired) StartCoroutine(TutorialEnd());
    }

    private IEnumerator TutorialEnd()
    {
        yield return new WaitForSeconds(1f);
        BeginGame();
    }

    //Timer and spawning
    protected override void MgUpdate()
    {
        if (!_running || _finished) return;

        timeLeft = Mathf.Max(timeLeft - Time.unscaledDeltaTime, 0f);
        UpdateBar();

        if (timeLeft <= 0f)
        {
            _finished = true;

            if (perfect) AssignmentManager.Instance.Improve("IT");
            ClassroomInput.Instance.CloseMinigame(true);
            return;
        }

        if (spawnInterval > 0f && Time.time >= _nextSpawn)
        {
            float t = Mathf.Clamp01((Time.time - _startTime) / rampDuration);
            _nextSpawn = Time.time + Mathf.Lerp(spawnInterval, minSpawnInterval, t);
            SpawnBug();
        }
    }

    public bool SpawnBug()
    {
        _bugs.RemoveAll(b => b == null);
        if (_bugs.Count >= maxBugs) return false;

        Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];

        //Child keeps it in this scene
        _bugs.Add(Instantiate(bugPrefab, point.position, Quaternion.identity, transform));
        return true;
    }

    public void AddTime(float seconds)
    {
        if (_finished) return;
        timeLeft = Mathf.Min(timeLeft + seconds, maxTime);
    }

    //Timer bar
    private void UpdateBar()
    {
        Vector3 scale = _barFullScale;
        scale.x *= Mathf.Clamp01(timeLeft / maxTime);
        timerBar.localScale = scale;

        Vector3 position = timerBar.localPosition;
        position.x = _barLeftEdge - _barSpriteMinX * scale.x;
        timerBar.localPosition = position;
    }
}