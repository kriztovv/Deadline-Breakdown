using System.Collections.Generic;
using UnityEngine;

public class luckyPickup : MonoBehaviour
{
    [SerializeField] private Collider2D collectCollider;
    [SerializeField] private AudioClip badSound;
    [SerializeField] private AudioClip moneySound;
    [SerializeField] private AudioClip goldSound;

    private const float badVolume = 0.3f;
    private const float moneyVolume = 0.25f;
    private const float goldVolume = 0.8f;

    private investit _controllerScript;
    private readonly HashSet<GameObject> _collected = new HashSet<GameObject>();

    private void Start()
    {
        _controllerScript = GameObject.Find("minigameController").GetComponent<investit>();
    }

    //Collecting
    private void OnTriggerEnter2D(Collider2D collision) => TryCollect(collision);
    private void OnTriggerStay2D(Collider2D collision) => TryCollect(collision);

    private void TryCollect(Collider2D pickup)
    {
        if (!pickup.CompareTag("pickup") || !collectCollider.enabled || !collectCollider.Distance(pickup).isOverlapped) return;
        if (!_collected.Add(pickup.gameObject)) return;

        switch (pickup.name)
        {
            case "bad(Clone)":
                _controllerScript.collectedMoney -= 10;
                SFXManager.instance.PlaySFX(badSound, transform, badVolume);
                break;

            case "money(Clone)":
                _controllerScript.collectedMoney++;
                GameStats.Instance.AddStat("Finance", "coins", 1);
                SFXManager.instance.PlaySFX(moneySound, transform, moneyVolume);
                break;

            case "gold(Clone)":
                _controllerScript.collectedMoney += 3;
                GameStats.Instance.AddStat("Finance", "gold", 1);
                SFXManager.instance.PlaySFX(goldSound, transform, goldVolume);
                break;
        }

        _controllerScript.UpdateCounter();
        Destroy(pickup.gameObject);
    }
}