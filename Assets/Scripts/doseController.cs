using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class doseController : MonoBehaviour
{
    public int doseMeter;
    public List<Doser> activeDosers;
    [SerializeField] private EnergyEffectController effect;
    private Queue<int> _energyQueue = new Queue<int>(new[] { 0, 0, 0 });
    private Coroutine _updateCoroutine;

    [SerializeField] private EnergyGraph graph;
    [SerializeField] private DeathSequence deathSequence;

    [SerializeField] private GameObject crosshair;
    [SerializeField] private GameObject graphObj;
    [SerializeField] private GameObject heldText;
    [SerializeField] private GameObject tutText;
    [SerializeField] private GameObject workPrompt;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip deathSound;
    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private AudioClip reviveSound;

    private void Start()
    {
        audioSource.clip = menuMusic;
        audioSource.loop = true;
        audioSource.volume = 0.2f;
        audioSource.Play();

        _updateCoroutine = StartCoroutine(UpdateDose());
    }

    //Dosers
    public void AddDoser(Doser doser)
    {
        Doser copy = Instantiate(doser);
        copy.value += Mathf.RoundToInt(UpgradeManager.Get("pillValue", 0f));
        copy.duration += Mathf.RoundToInt(UpgradeManager.Get("pillDuration", 0f));
        copy.SetQueue();
        activeDosers.Add(copy);
    }

    private int CountDose(Doser doser)
    {
        if (doser.delay > 0)
        {
            doser.delay--;
            return 0;
        }

        float dose;

        if (doser.CurveQueue.Peek() >= 1 && doser.duration > 0)
        {
            doser.duration--;
            dose = doser.value * doser.CurveQueue.Peek();
        }
        else dose = doser.value * doser.CurveQueue.Dequeue();

        dose += Random.Range(-doser.uncertainty, doser.uncertainty);

        if (doser.CurveQueue.Count == 0)
        {
            activeDosers.Remove(doser);
            Destroy(doser);
        }

        return Mathf.RoundToInt(dose);
    }

    //Dose loop
    private IEnumerator UpdateDose()
    {
        if(AssignmentManager.Dead) yield break;
        while (true)
        {
            doseMeter = 0;
            for (int i = activeDosers.Count - 1; i >= 0; i--) doseMeter += CountDose(activeDosers[i]);

            int shownDose = Mathf.Min(doseMeter, 100);
            graph.PushSample(shownDose);
            effect.energy = _energyQueue.Dequeue();
            _energyQueue.Enqueue(shownDose);

            Time.timeScale = 1f - 0.5f * Mathf.Clamp01(shownDose / 100f);

            if (doseMeter >= 100)
            {
                if (!UpgradeManager.Instance.TryUseExtraLife()) break;
                StartCoroutine(SaveFromOverdose());
            }

            yield return new WaitForSecondsRealtime(1);
        }

        //Overdose
        for (int i = 0; i < 6; i++)
        {
            graph.PushSample(100);
            effect.energy = 100;
            yield return new WaitForSecondsRealtime(1);
        }

        Fail("Overdose!");
    }

    private IEnumerator SaveFromOverdose()
    {
        yield return new WaitForSecondsRealtime(1.25f);
        
        StopCoroutine(_updateCoroutine);
        foreach (Doser doser in activeDosers) Destroy(doser);
        activeDosers.Clear();
        doseMeter = 0;
        _updateCoroutine = StartCoroutine(UpdateDose());
        SFXManager.instance.PlaySFX(reviveSound, transform, 0.8f);
    }

    //Death
    public void Fail(string causeOfDeath = "You Died")
    {
        deathSequence.TriggerDeath(causeOfDeath);
        SFXManager.instance.PlaySFX(deathSound, transform, 1);
        NotificationManager.Instance.ClearAll();

        crosshair.SetActive(false);
        tutText.SetActive(false);
        heldText.SetActive(false);
        graphObj.SetActive(false);
        workPrompt.SetActive(false);
    }
}