using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class AssignmentManager : MonoBehaviour
{
    public static AssignmentManager Instance { get; private set; }
    public static bool Dead { get; private set; }
    public static event System.Action<string> SubjectFailed;
    public event System.Action<string, int> GradeChanged;
    public UnityEvent onFailed;

    private const int StartGrade = 0;
    private const float FailDelay = 2f;
    private const float RespawnSpawnDelay = 40f;
    private const float NotificationSeconds = 3f;
    private const float RotateInterval = 60f;

    private readonly List<string> _subjectIds = new List<string>
        { "Geography", "Marketing", "PE", "IT", "Finance", "Art", "Chemistry" };
    private readonly string[] _gradeLetters = { "A", "B", "C", "D", "F" };

    private readonly Dictionary<string, float> _timers = new Dictionary<string, float>();
    private readonly List<string> _timerKeys = new List<string>();
    private float _spawnTimer;

    private readonly Dictionary<string, int> _grades = new Dictionary<string, int>();
    private readonly Dictionary<string, int> _queuedGrades = new Dictionary<string, int>();
    private int _worstGrade;
    private string _pendingFail;
    private bool _failing;

    private readonly Dictionary<string, NotificationItem> _notifications = new Dictionary<string, NotificationItem>();

    private readonly List<string> _eligible = new List<string>();
    private float _rotateTimer;
    private float _bonusSeconds;

    [SerializeField] private NotificationItem notificationPrefab;
    [SerializeField] private GameObject workPrompt;
    [SerializeField] private GameObject crosshair;
    [SerializeField] private minigameInputController minigameInputController;

    public bool Running { get; private set; }
    public string BonusSubject { get; private set; }
    public string DisabledSubject { get; private set; }
    public IReadOnlyList<string> SubjectIds => _subjectIds;

    //Setup
    private void Awake()
    {
        Instance = this;
        Dead = false;
        Time.timeScale = 1f;
        MonitorInput.Clear();

        _worstGrade = _gradeLetters.Length - 1;
        foreach (string id in _subjectIds) _grades[id] = StartGrade;
    }

    private void OnEnable()
    {
        DeathSequence.Respawned += OnRespawned;
        DeathSequence.Died += OnDied;
    }

    private void OnDisable()
    {
        DeathSequence.Respawned -= OnRespawned;
        DeathSequence.Died -= OnDied;
    }

    public void Begin()
    {
        Running = true;
    }

    private void Update()
    {
        if (!Running) return;
        UpdateRotation();

        //Deadlines
        _timerKeys.Clear();
        _timerKeys.AddRange(_timers.Keys);
        foreach (string id in _timerKeys)
        {
            _timers[id] -= Time.deltaTime;
            if (_timers[id] > 0f) continue;

            _timers.Remove(id);
            if (_notifications.Remove(id, out var item))
            {
                NotificationManager.Instance.Dismiss(item);
            }
            Worsen(id);
        }

        //Spawning
        _spawnTimer -= Time.deltaTime;
        if (_spawnTimer <= 0f)
        {
            ActivateRandom();
            _spawnTimer = Random.Range(8, 20) + UpgradeManager.Get("assignmentGap", 0f);
        }
    }

    //Death and respawn
    private void OnDied()
    {
        Dead = true;
        _pendingFail = null;
        _queuedGrades.Clear();
        ClearNotifications();
    }

    private void OnRespawned()
    {
        Dead = false;
        _failing = false;
        _queuedGrades.Clear();
        foreach (string id in _subjectIds) _grades[id] = StartGrade;

        _timers.Clear();
        ClearNotifications();
        ActivateRandom();
        _spawnTimer = RespawnSpawnDelay;
    }

    //Assignments
    public bool IsActive(string id)
    {
        return _timers.ContainsKey(id);
    }

    public float TimeLeft(string id)
    {
        return _timers.TryGetValue(id, out float time) ? time : 0f;
    }

    public void Complete(string id)
    {
        _timers.Remove(id);
        if (_notifications.Remove(id, out var item))
        {
            NotificationManager.Instance.Dismiss(item);
        }
    }

    private void ActivateRandom()
    {
        int max = Mathf.Max(1, Mathf.RoundToInt(UpgradeManager.Get("maxAssignments", _subjectIds.Count)));
        if (_timers.Count >= max) return;

        var candidates = new List<string>();
        foreach (string id in _subjectIds)
        {
            if (!_timers.ContainsKey(id) && !IsDisabled(id)) candidates.Add(id);
        }
        if (candidates.Count == 0) return;

        string pick = candidates[Random.Range(0, candidates.Count)];
        float duration = Random.Range(30, 120);
        if (IsBonus(pick)) duration += _bonusSeconds;

        _timers[pick] = duration;
        if (_notifications.Remove(pick, out var oldItem))
        {
            NotificationManager.Instance.Dismiss(oldItem);
        }
        if (Dead) return;

        _notifications[pick] = NotificationManager.Instance.Push(notificationPrefab, pick, "New assignment", NotificationSeconds);
    }

    //Notifications
    private void ClearNotifications()
    {
        foreach (var item in _notifications.Values)
        {
            NotificationManager.Instance.Dismiss(item);
        }
        _notifications.Clear();
    }

    //Grades
    public int GradeIndex(string id)
    {
        return _grades.TryGetValue(id, out int grade) ? grade : StartGrade;
    }

    public int PendingIndex(string id)
    {
        return _queuedGrades.TryGetValue(id, out int grade) ? grade : GradeIndex(id);
    }

    public string GradeLetter(string id)
    {
        return _gradeLetters[GradeIndex(id)];
    }

    public string LetterFor(int index)
    {
        return _gradeLetters[Mathf.Clamp(index, 0, _worstGrade)];
    }

    public void Worsen(string id, int steps = 1)
    {
        SetGradeIndex(id, PendingIndex(id) + steps);
    }

    public void Improve(string id, int steps = 1)
    {
        SetGradeIndex(id, PendingIndex(id) - steps);
    }

    public void SetGradeIndex(string id, int index)
    {
        index = Mathf.Clamp(index, 0, _worstGrade);

        //Hold changes until the minigame closes
        if (ClassroomInput.Instance != null && ClassroomInput.Instance.InMinigame) _queuedGrades[id] = index;
        else Commit(id, index, false);
    }

    public void ApplyQueued()
    {
        foreach (var pair in new List<KeyValuePair<string, int>>(_queuedGrades))
        {
            Commit(pair.Key, pair.Value, true);
        }
        _queuedGrades.Clear();
    }

    private void Commit(string id, int index, bool deferFail)
    {
        if (index == GradeIndex(id)) return;

        _grades[id] = index;
        GradeChanged?.Invoke(id, index);

        if (index != _worstGrade || _failing) return;

        if (deferFail) _pendingFail = id;
        else StartCoroutine(FailRoutine(id));
    }

    //Failing
    public void ResolvePendingFail()
    {
        if (_pendingFail == null || _failing) return;

        string id = _pendingFail;
        _pendingFail = null;
        if (GradeIndex(id) == _worstGrade) StartCoroutine(FailRoutine(id));
    }

    private IEnumerator FailRoutine(string id)
    {
        _failing = true;
        SubjectFailed?.Invoke(id);
        yield return new WaitForSecondsRealtime(FailDelay);

        FindFirstObjectByType<doseController>().Fail("Failed assignment");
        minigameInputController.atMonitor = false;
        crosshair.SetActive(false);
        workPrompt.SetActive(false);
        onFailed.Invoke();
        _failing = false;
    }

    //Perks
    public bool IsBonus(string id)
    {
        return BonusSubject != null && id == BonusSubject;
    }

    public bool IsDisabled(string id)
    {
        return DisabledSubject != null && id == DisabledSubject;
    }

    public void PickBonusSubject(float seconds)
    {
        _bonusSeconds = seconds;
        BonusSubject = _subjectIds[Random.Range(0, _subjectIds.Count)];

        if (_timers.ContainsKey(BonusSubject)) _timers[BonusSubject] += seconds;
    }

    private void UpdateRotation()
    {
        if (UpgradeManager.Get("classRotation", 0f) < 1f)
        {
            DisabledSubject = null;
            _rotateTimer = 0f;
            return;
        }

        if (DisabledSubject != null)
        {
            _rotateTimer += Time.unscaledDeltaTime;
            if (_rotateTimer < RotateInterval) return;
        }

        //Pick an idle class
        _eligible.Clear();
        foreach (string id in _subjectIds)
        {
            if (!_timers.ContainsKey(id) && id != DisabledSubject) _eligible.Add(id);
        }

        if (_eligible.Count == 0)
        {
            _rotateTimer = RotateInterval - 1f;   //retry in a second
            return;
        }

        _rotateTimer = 0f;
        DisabledSubject = _eligible[Random.Range(0, _eligible.Count)];
    }
}