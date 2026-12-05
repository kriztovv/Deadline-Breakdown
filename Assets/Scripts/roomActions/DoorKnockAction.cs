using UnityEngine;

public class DoorKnockAction : RoomAction
{
    [SerializeField] private Transform[] moneySpawnPoints;
    [SerializeField] private GameObject moneyPrefab;
    [SerializeField] private MoneyDropZone dropZone;
    [SerializeField] private ShaderPulseHighlight highlight;

    private GameObject _money;

    protected override string DefaultCauseOfDeath => "You didn't deliver the money!";

    protected override void OnBegin()
    {
        Transform point = moneySpawnPoints[Random.Range(0, moneySpawnPoints.Length)];
        _money = Instantiate(moneyPrefab, point.position, point.rotation);

        dropZone.Delivered += OnDelivered;
        dropZone.Watch(_money);
        highlight.SetActive(true);
    }

    protected override void OnEnd()
    {
        dropZone.Delivered -= OnDelivered;
        dropZone.StopWatching();
        highlight.SetActive(false);

        Destroy(_money);
    }

    private void OnDelivered() => Complete();
}