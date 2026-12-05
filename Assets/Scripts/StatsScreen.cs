using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class StatsScreen : MonoBehaviour
{
    private int _index;

    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text miscText;
    [SerializeField] private TMP_Text subjectNameText;
    [SerializeField] private TMP_Text subjectStatsText;

    [SerializeField] private float countUpTime = 1.5f;
    [SerializeField] private Key leftKey = Key.LeftArrow;
    [SerializeField] private Key rightKey = Key.RightArrow;

    //Setup
    private void OnEnable()
    {
        GameStats stats = GameStats.Instance;
        int seconds = Mathf.FloorToInt(stats.TimeSurvived);
        miscText.text =
            $"Time survived   {seconds / 60}:{seconds % 60:00}\n" +
            $"Pills taken   {stats.PillsTaken}\n" +
            $"Games played   {stats.TotalPlays}\n" +
            $"Games finished   {stats.TotalCompletions}";

        _index = 0;
        ShowSubject();

        StopAllCoroutines();
        StartCoroutine(CountUpScore());
    }

    //Score animation
    private IEnumerator CountUpScore()
    {
        float target = GameStats.Instance.Score;
        for (float t = 0f; t < countUpTime; t += Time.unscaledDeltaTime)
        {
            float eased = 1f - Mathf.Pow(1f - t / countUpTime, 3f);
            scoreText.text = Mathf.RoundToInt(target * eased).ToString("N0");
            yield return null;
        }
        scoreText.text = Mathf.RoundToInt(target).ToString("N0");
    }

    //Subject selector
    private void Update()
    {
        int step = 0;
        if (Keyboard.current[rightKey].wasPressedThisFrame) step++;
        if (Keyboard.current[leftKey].wasPressedThisFrame) step--;
        if (step == 0) return;

        int count = AssignmentManager.Instance.SubjectIds.Count;
        _index = (_index + step + count) % count;
        ShowSubject();
    }

    private void ShowSubject()
    {
        string id = AssignmentManager.Instance.SubjectIds[_index];
        GameStats stats = GameStats.Instance;

        subjectNameText.text = id.ToUpper();
        subjectStatsText.text =
            $"Grade   {AssignmentManager.Instance.GradeLetter(id)}\n" +
            $"Times played   {stats.Plays(id)}\n" +
            $"Times finished   {stats.Completions(id)}";
    }
}