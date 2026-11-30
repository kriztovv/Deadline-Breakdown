using UnityEngine;

/// <summary>
/// Someone is at the door and wants money slid under it.
/// Start:    a money item appears on one of the pill spots (via PillSpawner).
/// Complete: the player carries it to the gap under the door (the MoneyDropZone).
/// Fail:     the default RoomAction failure (game over) when time runs out.
/// </summary>
public class DoorKnockAction : RoomAction
{
    [Header("References")]
    [SerializeField] PillSpawner pillSpawner;      // owns the spots the money is placed on
    [SerializeField] GameObject moneyPrefab;       // needs whatever your pickup system requires (collider, rigidbody, layer...)
    [SerializeField] MoneyDropZone dropZone;       // the "void" object under the door
    [SerializeField] ShaderPulseHighlight highlight;

    GameObject money;

    // The manager skips this action unless the money has somewhere to go
    public override bool CanTrigger()
    {
        return base.CanTrigger()
            && pillSpawner != null && moneyPrefab != null && dropZone != null
            && pillSpawner.CanPlaceItem();
    }

    protected override void OnBegin()
    {
        money = pillSpawner.PlaceItem(moneyPrefab);

        if (money == null)
        {
            // Only reachable if StartAction was called directly (e.g. a debug button) with no spot available
            Debug.LogError("DoorKnockAction: no spot for the money, so this action can't be completed.", this);
        }
        else
        {
            dropZone.Delivered += OnDelivered;
            dropZone.Watch(money);
        }

        if (highlight != null) highlight.SetActive(true);
    }

    void OnDelivered() => Complete();

    // Runs on success, failure and cancel
    protected override void OnEnd()
    {
        if (dropZone != null)
        {
            dropZone.Delivered -= OnDelivered;
            dropZone.StopWatching();
        }

        if (money != null) Destroy(money); // delivered, or left behind after a timeout
        money = null;

        if (highlight != null) highlight.SetActive(false);
    }
}