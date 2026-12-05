using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class mobliterator : minigameController
{
    public bool tutorial;
    public int moleculeCount = 50;

    [SerializeField] private GameObject[] moleculePrefabs;
    [SerializeField] private float spawnRadius = 2f;
    [SerializeField] private Transform shootPoint;
    [SerializeField] private Transform gravityCenter;
    [SerializeField] private float shotSpeed = 8f;
    [SerializeField] private float respawnDelay = 0.5f;
    [SerializeField] private float aimSpeed = 60f;
    [SerializeField] private Transform aimIndicator;
    [SerializeField] private TMP_Text counterText;
    [SerializeField] private Transform timerBar;
    [SerializeField] private float comboWindow = 1f;

    [SerializeField] private AudioClip spawnSound;
    [SerializeField] private AudioClip shootSound;
    [SerializeField] private AudioClip hitSound;
    [SerializeField] private AudioClip popSound;
    [SerializeField] private AudioClip timeoutSound;

    private const string assignmentName = "Chemistry";
    private const float maxAimAngle = 60f;
    private const float secondsPerMolecule = 1.2f;
    private const float endDelay = 1.5f;
    private const float popPitchStep = 0.05f;
    private const float maxPopPitch = 2f;
    private const float spawnVolume = 0.3f;
    private const float shootVolume = 0.8f;
    private const float hitVolume = 1f;
    private const float popVolume = 0.1f;
    private const float timeoutVolume = 1f;

    private readonly List<GameObject> _spawned = new List<GameObject>();
    private molecule _shot;
    private Coroutine _respawn;
    private float _aimAngle;

    private int _popped, _required, _maxRequired;
    private bool _running, _ended;

    private int _popCombo;
    private float _lastPopTime = -999f;

    private float _gameTime, _elapsed;
    private bool _barReady;
    private Vector3 _barFullScale;
    private float _barLeftEdge;
    private float _barSpriteMinX;

    protected override void MgOnEnable() { molecule.AnyPopped += OnMoleculePopped; }
    protected override void MgOnDisable() { molecule.AnyPopped -= OnMoleculePopped; }

    //Start
    public void StartGame()
    {
        if (_respawn != null) StopCoroutine(_respawn);
        if (_shot != null)
        {
            _shot.ShotFinished -= OnShotFinished;
            _shot.ShotEventRaised -= OnShotEvent;
            Destroy(_shot.gameObject);
            _shot = null;
        }
        foreach (GameObject old in _spawned) if (old != null) Destroy(old);
        _spawned.Clear();

        for (int i = 0; i < moleculeCount; i++)
        {
            GameObject prefab = moleculePrefabs[Random.Range(0, moleculePrefabs.Length)];
            Vector3 position = transform.position + (Vector3)(Random.insideUnitCircle * spawnRadius);

            //Child keeps it in this scene
            _spawned.Add(Instantiate(prefab, position, prefab.transform.rotation, transform));
        }

        _popped = 0;
        _required = moleculeCount / 3;
        _maxRequired = moleculeCount / 2;
        _gameTime = tutorial ? 0f : _required * secondsPerMolecule;
        _elapsed = 0f;
        _ended = false;
        _running = true;

        if (!_barReady)
        {
            _barReady = true;
            _barFullScale = timerBar.localScale;
            _barSpriteMinX = timerBar.GetComponent<SpriteRenderer>().sprite.bounds.min.x;
            _barLeftEdge = timerBar.localPosition.x + _barSpriteMinX * _barFullScale.x;
        }

        UpdateBar();
        UpdateCounter();

        _aimAngle = 0f;
        SpawnShot();
    }

    //Update
    protected override void MgUpdate()
    {
        //Timer
        if (_running && !tutorial)
        {
            _elapsed += Time.deltaTime;
            UpdateBar();
            if (_elapsed >= _gameTime) StartCoroutine(EndGame());
        }

        //Aim
        bool aiming = _running && _shot != null && _shot.IsWaiting;
        aimIndicator.gameObject.SetActive(aiming);

        if (aiming)
        {
            _aimAngle += MovementInput.y * aimSpeed * MovementDeltaTime;
            _aimAngle = Mathf.Clamp(_aimAngle, -maxAimAngle, maxAimAngle);

            Vector2 direction = AimDirection();
            aimIndicator.position = shootPoint.position;
            aimIndicator.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            // ANIMATION: arrow pulse or stretch
        }

        if (_running && _popped >= _maxRequired) StartCoroutine(EndGame());
    }

    //Shooting
    protected override void OnLeftDown()
    {
        if (!_running || _shot == null) return;

        _shot.Launch(AimDirection(), shotSpeed);
        if (_respawn == null) _respawn = StartCoroutine(RespawnRoutine());
    }

    private Vector2 AimDirection()
    {
        float radians = _aimAngle * Mathf.Deg2Rad;
        return new Vector2(-Mathf.Cos(radians), Mathf.Sin(radians));
    }

    private void SpawnShot()
    {
        _respawn = null;
        if (_ended) return;

        GameObject prefab = moleculePrefabs[Random.Range(0, moleculePrefabs.Length)];
        _shot = Instantiate(prefab, shootPoint.position, prefab.transform.rotation, transform).GetComponent<molecule>();

        _shot.ShotFinished += OnShotFinished;
        _shot.ShotEventRaised += OnShotEvent;
        _shot.PrepareAsShot(gravityCenter);
        SFXManager.instance.PlaySFX(spawnSound, transform, spawnVolume);
        // ANIMATION: new molecule appears
    }

    private IEnumerator RespawnRoutine()
    {
        yield return new WaitForSeconds(respawnDelay);
        SpawnShot();
    }

    private void OnShotEvent(molecule m, molecule.ShotEvent e)
    {
        switch (e)
        {
            case molecule.ShotEvent.Launched:
                SFXManager.instance.PlaySFX(shootSound, transform, shootVolume);
                break;

            case molecule.ShotEvent.Hit:
                SFXManager.instance.PlaySFX(hitSound, transform, hitVolume);
                break;

            case molecule.ShotEvent.TimedOut:
                SFXManager.instance.PlaySFX(timeoutSound, transform, timeoutVolume);
                break;
        }
    }

    private void OnShotFinished(molecule m)
    {
        m.ShotFinished -= OnShotFinished;
        m.ShotEventRaised -= OnShotEvent;
        if (_shot == m) _shot = null;

        _spawned.Add(m.gameObject);
    }

    //Counting
    private void OnMoleculePopped(molecule m)
    {
        //Pitch rises with each pop in a row
        if (Time.time - _lastPopTime > comboWindow) _popCombo = 0;
        _lastPopTime = Time.time;
        float pitch = Mathf.Min(maxPopPitch, 1f + popPitchStep * _popCombo);
        _popCombo++;

        GameObject sound = new GameObject("popSFX");
        sound.transform.SetParent(transform, false);
        AudioSource source = sound.AddComponent<AudioSource>();
        source.clip = popSound;
        source.volume = popVolume;
        source.pitch = pitch;
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        source.Play();
        Destroy(sound, popSound.length / pitch + 0.1f);

        _popped++;
        UpdateCounter();
        StartCoroutine(CheckAllPopped());
    }

    private IEnumerator CheckAllPopped()
    {
        yield return null;
        if (!_running) yield break;

        foreach (molecule m in GetComponentsInChildren<molecule>())
        {
            if (m.InMass) yield break;
        }

        StartCoroutine(EndGame());
    }

    private void UpdateCounter()
    {
        counterText.text = _popped.ToString();

        if (_popped < _required) counterText.color = Color.red;
        else if (_popped < _maxRequired) counterText.color = Color.yellow;
        else counterText.color = Color.green;
    }

    //Timer bar
    private void UpdateBar()
    {
        float fraction = _gameTime > 0f ? Mathf.Clamp01(1f - _elapsed / _gameTime) : 0f;

        Vector3 scale = _barFullScale;
        scale.x *= fraction;
        timerBar.localScale = scale;

        Vector3 position = timerBar.localPosition;
        position.x = _barLeftEdge - _barSpriteMinX * scale.x;
        timerBar.localPosition = position;
    }

    //End
    private IEnumerator EndGame()
    {
        if (!_ended)
        {
            _ended = true;
            _running = false;
            if (_respawn != null) StopCoroutine(_respawn);

            yield return new WaitForSecondsRealtime(endDelay);

            if (_popped < _required) AssignmentManager.Instance.Worsen(assignmentName);
            else if (_popped >= _maxRequired) AssignmentManager.Instance.Improve(assignmentName);

            ClassroomInput.Instance.CloseMinigame(true);
        }
    }
}