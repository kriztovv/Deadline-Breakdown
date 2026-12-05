using System;
using System.Collections.Generic;
using UnityEngine;

public class GameStats : MonoBehaviour
{
    public static GameStats Instance { get; private set; }
    public event Action Changed;
    public const string HighScoreKey = "highscore_v1";

    private const float PointsPerMinute = 100f;
    private const float PointsPerCompletion = 250f;
    private const float PillWeight = 60f;
    private const float PointsPerGradeStep = 40f;
    private const int WorstGradeIndex = 4;

    private readonly Dictionary<string, int> _plays = new Dictionary<string, int>();
    private readonly Dictionary<string, int> _completions = new Dictionary<string, int>();
    private readonly Dictionary<string, Dictionary<string, float>> _custom = new Dictionary<string, Dictionary<string, float>>();

    public bool Running { get; private set; }
    public float TimeSurvived { get; private set; }
    public int PillsTaken { get; private set; }
    public int HighScore => PlayerPrefs.GetInt(HighScoreKey, 0);

    //Setup
    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        DeathSequence.Respawned += ResetRun;
    }

    private void OnDisable()
    {
        DeathSequence.Respawned -= ResetRun;
    }

    //Run
    public void Begin()
    {
        Running = true;
    }

    private void Update()
    {
        if (Running && !AssignmentManager.Dead) TimeSurvived += Time.unscaledDeltaTime;
    }

    public void ResetRun()
    {
        _plays.Clear();
        _completions.Clear();
        _custom.Clear();
        TimeSurvived = 0f;
        PillsTaken = 0;
        Changed?.Invoke();
    }

    //Writing stats
    public void AddPlay(string subject)
    {
        _plays.TryGetValue(subject, out int count);
        _plays[subject] = count + 1;
        Changed?.Invoke();
    }

    public void AddCompletion(string subject)
    {
        _completions.TryGetValue(subject, out int count);
        _completions[subject] = count + 1;
        Changed?.Invoke();
    }

    public void AddPill()
    {
        PillsTaken++;
        Changed?.Invoke();
    }

    public void AddStat(string subject, string stat, float amount = 1f)
    {
        if (!_custom.TryGetValue(subject, out var stats)) _custom[subject] = stats = new Dictionary<string, float>();

        stats.TryGetValue(stat, out float value);
        stats[stat] = value + amount;
        Changed?.Invoke();
    }

    //Reading stats
    public int Plays(string subject)
    {
        _plays.TryGetValue(subject, out int count);
        return count;
    }

    public int Completions(string subject)
    {
        _completions.TryGetValue(subject, out int count);
        return count;
    }

    public float GetStat(string subject, string stat)
    {
        if (!_custom.TryGetValue(subject, out var stats)) return 0f;

        stats.TryGetValue(stat, out float value);
        return value;
    }

    public int TotalPlays
    {
        get
        {
            int total = 0;
            foreach (var pair in _plays) total += pair.Value;
            return total;
        }
    }

    public int TotalCompletions
    {
        get
        {
            int total = 0;
            foreach (var pair in _completions) total += pair.Value;
            return total;
        }
    }

    //Score
    public float Score
    {
        get
        {
            //Grade steps above F
            int gradePoints = 0;
            AssignmentManager manager = AssignmentManager.Instance;
            if (manager != null)
            {
                foreach (string id in manager.SubjectIds)
                    gradePoints += Mathf.Max(0, WorstGradeIndex - manager.GradeIndex(id));
            }

            float survival = TimeSurvived / 60f * PointsPerMinute;
            float completed = TotalCompletions * PointsPerCompletion;
            float pills = Mathf.Sqrt(PillsTaken) * PillWeight;   //diminishing returns
            float grades = gradePoints * PointsPerGradeStep;

            return survival + completed + pills + grades;
        }
    }

    public bool CommitHighScore()
    {
        int current = Mathf.RoundToInt(Score);
        if (current <= HighScore) return false;

        PlayerPrefs.SetInt(HighScoreKey, current);
        PlayerPrefs.Save();
        return true;
    }
}