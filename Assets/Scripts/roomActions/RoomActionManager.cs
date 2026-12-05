using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public class RoomActionManager : MonoBehaviour
{
    public static RoomActionManager Instance { get; private set; }

    [SerializeField] private float minDelay = 10f;
    [SerializeField] private float maxDelay = 30f;
    [SerializeField] private float perActionCooldown = 20f;
    [SerializeField] private int maxConcurrent = 2;
    [SerializeField] private List<RoomAction> actions = new List<RoomAction>();
    [SerializeField] private NotificationItem notificationPrefab;

    public event Action<RoomAction> ActionStarted;
    public event Action<RoomAction, bool> ActionEnded;

    public bool running;
    public IReadOnlyCollection<RoomAction> ActiveActions => _activeTimers.Keys;

    private readonly Dictionary<RoomAction, float> _activeTimers = new Dictionary<RoomAction, float>();
    private readonly Dictionary<RoomAction, float> _lastEndTime = new Dictionary<RoomAction, float>();
    private readonly Dictionary<RoomAction, NotificationItem> _notifications = new Dictionary<RoomAction, NotificationItem>();
    private readonly List<RoomAction> _candidates = new List<RoomAction>();
    private readonly List<RoomAction> _timeoutBuffer = new List<RoomAction>();

    private float _nextTriggerTime;

    //Setup
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        foreach (RoomAction a in actions) Subscribe(a);

        //Actions from scenes that loaded before this one
        foreach (RoomAction a in FindObjectsByType<RoomAction>(FindObjectsSortMode.None)) Register(a);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (RoomAction a in actions) Unsubscribe(a);
    }

    //Start and stop
    public void StartActions()
    {
        running = true;
        ScheduleNext();
    }

    public void StopActions()
    {
        running = false;

        //Own copy, this can run while TickTimeouts is looping
        List<RoomAction> snapshot = new List<RoomAction>(_activeTimers.Keys);

        foreach (RoomAction a in snapshot)
        {
            //The action that just failed is cleaned up by FinishAction
            if (!a.IsActive) continue;

            a.Cancel();
            _activeTimers.Remove(a);
            DismissNotification(a);
        }
    }

    private void Update()
    {
        if (!running) return;

        TickTimeouts();

        if (Time.time >= _nextTriggerTime)
        {
            TryTriggerRandom();
            ScheduleNext();
        }
    }

    private void ScheduleNext()
    {
        _nextTriggerTime = Time.time + Random.Range(minDelay, maxDelay);
    }

    //Registration
    public void Register(RoomAction action)
    {
        if (actions.Contains(action)) return;

        actions.Add(action);
        Subscribe(action);
    }

    public void Unregister(RoomAction action)
    {
        _activeTimers.Remove(action);
        Unsubscribe(action);
        actions.Remove(action);
        DismissNotification(action);
    }

    private void Subscribe(RoomAction a)
    {
        a.Completed += OnActionCompleted;
        a.Failed += OnActionFailed;
    }

    private void Unsubscribe(RoomAction a)
    {
        a.Completed -= OnActionCompleted;
        a.Failed -= OnActionFailed;
    }

    //Picking
    private void TryTriggerRandom()
    {
        if (_activeTimers.Count >= maxConcurrent) return;

        _candidates.Clear();
        float totalWeight = 0f;

        foreach (RoomAction a in actions)
        {
            bool onCooldown = _lastEndTime.TryGetValue(a, out float endTime) && Time.time - endTime < perActionCooldown;
            if (!a.isActiveAndEnabled || onCooldown || !a.CanTrigger()) continue;

            _candidates.Add(a);
            totalWeight += a.Weight;
        }

        if (_candidates.Count == 0) return;

        //Weighted pick
        float roll = Random.value * totalWeight;
        foreach (RoomAction a in _candidates)
        {
            roll -= a.Weight;
            if (roll <= 0f)
            {
                StartAction(a);
                return;
            }
        }

        StartAction(_candidates[_candidates.Count - 1]);
    }

    public void StartAction(RoomAction action)
    {
        if (_activeTimers.ContainsKey(action)) return;

        _activeTimers[action] = action.TimeLimit;
        action.Begin();

        if (NotificationManager.Instance != null)
            _notifications[action] = NotificationManager.Instance.Push(notificationPrefab, action.Title, action.Description);

        ActionStarted?.Invoke(action);
    }

    //Timeouts
    private void TickTimeouts()
    {
        if (_activeTimers.Count == 0) return;

        //Copy, Fail() changes _activeTimers
        _timeoutBuffer.Clear();
        _timeoutBuffer.AddRange(_activeTimers.Keys);

        foreach (RoomAction a in _timeoutBuffer)
        {
            if (a.TimeLimit <= 0f) continue;

            //An earlier Fail() in this loop may have cancelled it
            if (!_activeTimers.TryGetValue(a, out float current)) continue;

            float remaining = current - Time.deltaTime;
            _activeTimers[a] = remaining;

            if (remaining <= 0f) a.Fail();
        }
    }

    public float GetRemainingTime(RoomAction action)
    {
        return _activeTimers.TryGetValue(action, out float t) ? Mathf.Max(0f, t) : 0f;
    }

    //Results
    private void OnActionCompleted(RoomAction a) => FinishAction(a, true);
    private void OnActionFailed(RoomAction a) => FinishAction(a, false);

    private void FinishAction(RoomAction a, bool success)
    {
        if (!_activeTimers.Remove(a)) return;

        _lastEndTime[a] = Time.time;
        DismissNotification(a);
        ActionEnded?.Invoke(a, success);
    }

    private void DismissNotification(RoomAction action)
    {
        if (!_notifications.Remove(action, out NotificationItem item)) return;

        if (NotificationManager.Instance != null) NotificationManager.Instance.Dismiss(item);
    }
}