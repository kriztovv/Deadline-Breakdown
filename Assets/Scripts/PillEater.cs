using UnityEngine;
using UnityEngine.InputSystem;

public class PillEater : MonoBehaviour
{
    private EnergyBoostEffect _effect;
    private doseController _dose;
    private mainMenuCanLeftClick _mainMenu;
    private bool _musicStarted;

    [SerializeField] private PickupController pickup;
    [SerializeField] private GameObject controller;
    [SerializeField] private AudioSource loopSource;

    [SerializeField] private AudioClip eatSound;
    [SerializeField] private AudioClip gulpSound;
    [SerializeField] private AudioClip startMusic;
    [SerializeField] private AudioClip loopMusic;

    //Setup
    private void Start()
    {
        _effect = controller.GetComponent<EnergyBoostEffect>();
        _dose = controller.GetComponent<doseController>();

        //Preload audio
        foreach (AudioClip clip in new[] { eatSound, gulpSound, startMusic, loopMusic }) clip.LoadAudioData();

        GameObject play = GameObject.Find("play");
        if (play != null) _mainMenu = play.GetComponent<mainMenuCanLeftClick>();
    }

    //Eating
    private void Update()
    {
        if (!Keyboard.current.eKey.wasPressedThisFrame) return;

        Rigidbody held = pickup.Held;
        if (held == null || !held.TryGetComponent(out Pill pill)) return;

        _effect.Trigger();
        _dose.AddDoser(pill.doser);

        pickup.ForgetHeld();
        GameStats.Instance.AddPill();
        Destroy(held.gameObject);

        SFXManager.instance.PlaySFX(eatSound, transform, 0.3f);
        SFXManager.instance.PlaySFX(gulpSound, transform, 1f);

        //First pill: tutorial and music
        if (_mainMenu == null)
        {
            GameObject play = GameObject.Find("play");
            if (play != null) _mainMenu = play.GetComponent<mainMenuCanLeftClick>();
        }

        if (_musicStarted) return;
        _musicStarted = true;

        _mainMenu.TutAdvance();
        loopSource.clip = startMusic;
        loopSource.Play();
        loopSource.volume = 0.2f;
    }
}