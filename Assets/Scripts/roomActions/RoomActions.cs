using System;
using UnityEngine;

public abstract class RoomAction : MonoBehaviour
{
    [SerializeField] private string title;
    [SerializeField, TextArea(2, 4)] private string description;
    [SerializeField] private float timeLimit = 30f;
    [SerializeField] private float weight = 1f;

    public string Title => title;
    public string Description => description;
    public float TimeLimit => timeLimit;
    public float Weight => weight;
    public bool IsActive { get; private set; }

    public event Action<RoomAction> Completed;
    public event Action<RoomAction> Failed;

    public virtual bool CanTrigger() => !IsActive;

    //Lifecycle
    public void Begin()
    {
        IsActive = true;
        OnBegin();
    }

    protected void Complete()
    {
        End();
        Completed?.Invoke(this);
    }

    public void Fail(string causeOfDeath = null)
    {
        if (!IsActive) return;

        End();
        OnFailed(causeOfDeath ?? DefaultCauseOfDeath); // no message passed: use this action's own
        Failed?.Invoke(this);
    }

    public void Cancel()
    {
        if (!IsActive) return;
        End();
    }

    private void End()
    {
        IsActive = false;
        OnEnd();
    }

    protected abstract void OnBegin();
    protected virtual void OnEnd() { }

    // Shown on the death screen when the action isn't completed in time.
    // Subclasses override this to give their own message.
    protected virtual string DefaultCauseOfDeath => "Failed a class";

    //Game over by default
    protected virtual void OnFailed(string causeOfDeath = "Failed a class")
    {
        if (RoomActionManager.Instance != null) RoomActionManager.Instance.StopActions();

        if (!AssignmentManager.Dead){
            GameObject.Find("controller").GetComponent<doseController>().Fail(causeOfDeath);
            AssignmentManager.Dead = true;
        }


    }

    //Manager registration
    protected virtual void OnEnable()
    {
        if (RoomActionManager.Instance != null) RoomActionManager.Instance.Register(this);
    }

    protected virtual void OnDisable()
    {
        if (RoomActionManager.Instance != null) RoomActionManager.Instance.Unregister(this);
    }
}