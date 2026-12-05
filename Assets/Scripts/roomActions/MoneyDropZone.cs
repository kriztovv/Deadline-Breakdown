using System;
using UnityEngine;

public class MoneyDropZone : MonoBehaviour
{
    [SerializeField] private float range = 0.2f;
    [SerializeField] private Collider zoneCollider;

    public event Action Delivered;

    private GameObject _money;

    private void Awake()
    {
        if (zoneCollider == null) zoneCollider = GetComponent<Collider>();
    }

    public void Watch(GameObject item) => _money = item;

    public void StopWatching() => _money = null;

    private void Update()
    {
        if (_money == null) return;

        Vector3 position = _money.transform.position;
        float distance;

        if (zoneCollider != null) distance = Vector3.Distance(zoneCollider.ClosestPoint(position), position);
        else distance = Vector3.Distance(transform.position, position);

        if (distance > range) return;

        _money = null;
        Delivered?.Invoke();
    }
}