using System;
using System.Collections.Generic;
using UnityEngine;

public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }

    [Serializable]
    public class SceneObject
    {
        public string key;
        public GameObject target;
    }

    [SerializeField] private List<Upgrade> pool = new List<Upgrade>();
    [SerializeField] private float interval = 120f;
    [SerializeField] private NotificationItem notificationPrefab;
    [SerializeField] private List<SceneObject> sceneObjects = new List<SceneObject>();

    public event Action Changed;
    public event Action ExtraLifeUsed;

    public bool Running { get; private set; }
    public Upgrade[] Offer { get; private set; } = new Upgrade[0];
    public IReadOnlyList<Upgrade> Owned => _owned;
    public float TimeLeft => _timer;
    public int ExtraLivesLeft => Mathf.Max(0, Mathf.RoundToInt(Stat("extraLives", 0f)) - _livesUsed);

    private readonly List<Upgrade> _owned = new List<Upgrade>();
    private readonly Dictionary<string, float> _adds = new Dictionary<string, float>();
    private readonly Dictionary<string, float> _mults = new Dictionary<string, float>();
    private NotificationItem _offerNotification;
    private float _timer;
    private int _livesUsed;

    //Offers
    private void Awake() => Instance = this;

    public void Begin()
    {
        if (Running) return;

        Running = true;
        _timer = interval;
    }

    private void Update()
    {
        //Timer only runs while no offer is waiting
        if (!Running || AssignmentManager.Dead || Offer.Length > 0) return;

        _timer -= Time.unscaledDeltaTime;
        if (_timer <= 0f) MakeOffer();
    }

    private void MakeOffer()
    {
        List<Upgrade> candidates = new List<Upgrade>();
        foreach (Upgrade u in pool)
            if (!_owned.Contains(u)) candidates.Add(u);

        //Everything is owned
        if (candidates.Count == 0)
        {
            _timer = interval;
            return;
        }

        int count = Mathf.Min(2, candidates.Count);
        Offer = new Upgrade[count];
        for (int i = 0; i < count; i++)
        {
            int pick = UnityEngine.Random.Range(0, candidates.Count);
            Offer[i] = candidates[pick];
            candidates.RemoveAt(pick);
        }

        //Stays up until an upgrade is picked
        DismissOfferNotification();
        if (NotificationManager.Instance != null)
            _offerNotification = NotificationManager.Instance.Push(notificationPrefab, "Upgrade", "new upgrade available");

        Changed?.Invoke();
    }

    public void Pick(int index)
    {
        if (index >= Offer.Length) return;

        Upgrade picked = Offer[index];
        Offer = new Upgrade[0];
        DismissOfferNotification();

        _owned.Add(picked);
        picked.OnAcquire(this);
        _timer = interval;
        Changed?.Invoke();
    }

    private void DismissOfferNotification()
    {
        if (_offerNotification == null) return;

        if (NotificationManager.Instance != null) NotificationManager.Instance.Dismiss(_offerNotification);
        _offerNotification = null;
    }

    //Stats
    public void ModifyStat(string key, float add, float mult)
    {
        _adds.TryGetValue(key, out float a);
        if (!_mults.TryGetValue(key, out float m)) m = 1f;

        _adds[key] = a + add;
        _mults[key] = m * mult;
        Changed?.Invoke();
    }

    public float Stat(string key, float baseValue)
    {
        _adds.TryGetValue(key, out float a);
        if (!_mults.TryGetValue(key, out float m)) m = 1f;

        return (baseValue + a) * m;
    }

    public static float Get(string key, float baseValue) => Instance == null ? baseValue : Instance.Stat(key, baseValue);

    //Scene objects
    public GameObject GetObject(string key)
    {
        foreach (SceneObject s in sceneObjects)
            if (s.key == key) return s.target;

        return null;
    }

    //Extra lives
    public bool TryUseExtraLife()
    {
        if (ExtraLivesLeft <= 0) return false;

        _livesUsed++;
        ExtraLifeUsed?.Invoke();
        Changed?.Invoke();
        return true;
    }
}