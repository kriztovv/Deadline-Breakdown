using System.Collections.Generic;
using UnityEngine;

public class GradeRaiser : MonoBehaviour
{
    [SerializeField] private float baseInterval = 90f;
    [SerializeField] private float minInterval = 20f;

    private float _timer;
    private readonly List<string> _candidates = new List<string>();

    private void Update()
    {
        if (UpgradeManager.Get("gradeRaise", 0f) < 1f)
        {
            _timer = 0f;
            return;
        }

        AssignmentManager am = AssignmentManager.Instance;
        if (am == null || !am.Running || AssignmentManager.Dead) return;

        //Timer
        float interval = Mathf.Max(minInterval, UpgradeManager.Get("gradeRaiseInterval", baseInterval));

        _timer += Time.deltaTime;
        if (_timer < interval) return;
        _timer = 0f;

        //Raise a random grade that is below an A
        _candidates.Clear();
        foreach (string id in am.SubjectIds)
            if (am.PendingIndex(id) > 0)
            {
                _candidates.Add(id);
            }

        if (_candidates.Count == 0) return;

        am.Improve(_candidates[Random.Range(0, _candidates.Count)]);
    }
}