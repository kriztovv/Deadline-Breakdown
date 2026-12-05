using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class geography : minigameController
{
    public GameObject[] projectilePrefabs;
    public float spawnDelay = 1.5f;
    public float spawnDelayRandomness = 0.5f;
    public float projectileSpeed = 3f;

    public bool tutorial;
    public float tutorialProjectileSpeed = 1.5f;
    public float tutorialStepDelay = 1f;
    public float tutorialPairDelay = 0.4f;

    [SerializeField] private float spawnDistance = 7f;
    [SerializeField] private Transform shield;
    [SerializeField] private float shieldRadius = 1.5f;
    [SerializeField] private float snapSharpness = 18f;
    [SerializeField] private Collider2D centerCollider;
    [SerializeField] private Transform timerBar;

    [SerializeField] private AudioClip spawnSound;
    [SerializeField] private AudioClip blockSound;
    [SerializeField] private AudioClip hitSound;
    [SerializeField] private AudioClip overclockSound;

    private const float gameTime = 15f;
    private const float endDelay = 15f;
    private const string subjectId = "Geography";
    private const float spawnVolume = 0.5f;
    private const float blockVolume = 0.4f;
    private const float hitVolume = 0.8f;
    private const float overclockVolume = 1f;
    private const int overclockChanges = 20;
    private const float overclockWindow = 2f;
    private const float overclockDuration = 3f;

    private static readonly float[] Angles = { 0f, 45f, 90f, 135f, 180f };

    private readonly List<GameObject> _projectiles = new List<GameObject>();
    private Coroutine _tutorialRoutine;
    private float _spawnTimer;
    private float _elapsed;
    private bool _running;
    private bool _tutorialMode;
    private int _defended, _passed;

    private float _shieldAngle = 90f;
    private float _lastInput = 90f;
    private SpriteRenderer _shieldSprite;
    private Color _shieldColor;
    private readonly Queue<float> _directionChanges = new Queue<float>();
    private bool _overclocked;
    private float _overclockEnd;

    private bool _barReady;
    private Vector3 _barFullScale;
    private float _barLeftEdge;
    private float _barSpriteMinX;

    public int Defended => _defended;
    public int Passed => _passed;

    protected override void MgAwake()
    {
        _shieldSprite = shield.GetComponentInChildren<SpriteRenderer>();
        _shieldColor = _shieldSprite.color;
    }

    //Start
    public void StartGame()
    {
        if (_tutorialRoutine != null) StopCoroutine(_tutorialRoutine);

        if (projectileSpeed > 9) projectileSpeed = 9;
        if (spawnDelay < 0.2f) spawnDelay = 0.2f;

        ClearProjectiles();
        _defended = _passed = 0;
        _elapsed = 0f;
        _spawnTimer = NextDelay();
        _tutorialMode = tutorial;
        _running = true;

        _directionChanges.Clear();
        _overclocked = false;
        _shieldSprite.color = _shieldColor;

        if (!_barReady)
        {
            _barReady = true;
            _barFullScale = timerBar.localScale;
            _barSpriteMinX = timerBar.GetComponent<SpriteRenderer>().sprite.bounds.min.x;
            _barLeftEdge = timerBar.localPosition.x + _barSpriteMinX * _barFullScale.x;
        }

        UpdateBar();
        timerBar.gameObject.SetActive(!_tutorialMode);

        if (_tutorialMode) _tutorialRoutine = StartCoroutine(TutorialRoutine());
    }

    //Update
    protected override void MgUpdate()
    {
        UpdateShield();

        if (!_running || _tutorialMode) return;

        //Timer, real time
        _elapsed += Time.unscaledDeltaTime;
        UpdateBar();
        if (_elapsed >= gameTime)
        {
            EndGame();
            return;
        }

        //Spawning, world time
        _spawnTimer -= Time.deltaTime;
        if (_spawnTimer <= 0f)
        {
            SpawnAt(Angles[Random.Range(0, Angles.Length)], projectileSpeed);
            _spawnTimer = NextDelay();
        }
    }

    //Tutorial
    private IEnumerator TutorialRoutine()
    {
        while (_running)
        {
            _defended = _passed = 0;

            SpawnAt(90f, tutorialProjectileSpeed);
            yield return new WaitForSeconds(tutorialStepDelay);

            SpawnAt(0f, tutorialProjectileSpeed);
            yield return new WaitForSeconds(tutorialPairDelay);
            SpawnAt(180f, tutorialProjectileSpeed);
            yield return new WaitForSeconds(tutorialStepDelay);

            SpawnAt(45f, tutorialProjectileSpeed);
            yield return new WaitForSeconds(tutorialPairDelay);
            SpawnAt(135f, tutorialProjectileSpeed);

            while (_running)
            {
                _projectiles.RemoveAll(go => go == null);
                if (_projectiles.Count == 0) break;
                yield return null;
            }
            if (!_running) yield break;

            if (_passed == 0)
            {
                EndGame();
                yield break;
            }

            // ANIMATION: try again feedback
            yield return new WaitForSeconds(tutorialStepDelay);
        }
    }

    //Shield
    private float TargetAngle()
    {
        Vector2 input = MovementInput;
        bool up = input.y > 0.5f;

        if (input.x > 0.5f) return up ? 45f : 0f;
        if (input.x < -0.5f) return up ? 135f : 180f;
        return 90f;
    }

    private void UpdateShield()
    {
        float input = TargetAngle();

        //Overclock
        if (_overclocked && Time.unscaledTime >= _overclockEnd)
        {
            _overclocked = false;
            _shieldSprite.color = _shieldColor;
        }

        if (input != _lastInput)
        {
            _lastInput = input;

            if (_running && !_overclocked)
            {
                _directionChanges.Enqueue(Time.unscaledTime);
                while (_directionChanges.Peek() < Time.unscaledTime - overclockWindow) _directionChanges.Dequeue();

                if (_directionChanges.Count >= overclockChanges)
                {
                    _directionChanges.Clear();
                    _overclocked = true;
                    _overclockEnd = Time.unscaledTime + overclockDuration;
                    _shieldSprite.color = Color.red;
                    SFXManager.instance.PlaySFX(overclockSound, transform, overclockVolume);
                }
            }
        }

        //Movement
        float target = _overclocked ? 90f : input;
        float t = 1f - Mathf.Exp(-snapSharpness * Time.unscaledDeltaTime);
        _shieldAngle = Mathf.Lerp(_shieldAngle, target, t);

        Vector2 position = (Vector2)transform.position + Direction(_shieldAngle) * shieldRadius;
        shield.position = new Vector3(position.x, position.y, shield.position.z);
        shield.rotation = Quaternion.Euler(0f, 0f, _shieldAngle - 90f);
    }

    //Projectiles
    private void SpawnAt(float angle, float speed)
    {
        GameObject prefab = projectilePrefabs[Random.Range(0, projectilePrefabs.Length)];

        Vector2 direction = Direction(angle);
        Vector2 position = (Vector2)transform.position + direction * spawnDistance;
        GameObject go = Instantiate(prefab, new Vector3(position.x, position.y, transform.position.z), Quaternion.identity, transform);
        go.GetComponent<geographyProjectile>().Launch(this, -direction * speed);

        _projectiles.Add(go);
        SFXManager.instance.PlaySFX(spawnSound, transform, spawnVolume);
        // ANIMATION: warning flash on the spawn side
    }

    public void ProjectileTouched(geographyProjectile projectile, Collider2D other)
    {
        if (!_running || projectile.Resolved) return;

        if (other.transform.IsChildOf(shield))
        {
            projectile.Resolved = true;
            _defended++;
            SFXManager.instance.PlaySFX(blockSound, transform, blockVolume);
            // ANIMATION: block effect
        }
        else if (other == centerCollider)
        {
            projectile.Resolved = true;
            _passed++;
            SFXManager.instance.PlaySFX(hitSound, transform, hitVolume);
            if (!_tutorialMode && _passed % 2 == 0) AssignmentManager.Instance.Worsen(subjectId);
            // ANIMATION: hit effect
        }

        _projectiles.Remove(projectile.gameObject);
        Destroy(projectile.gameObject);
    }

    private void ClearProjectiles()
    {
        foreach (GameObject go in _projectiles) Destroy(go);
        _projectiles.Clear();
    }

    private float NextDelay()
    {
        return Mathf.Max(0.1f, spawnDelay + Random.Range(-spawnDelayRandomness, spawnDelayRandomness));
    }

    private static Vector2 Direction(float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    //Timer bar
    private void UpdateBar()
    {
        Vector3 scale = _barFullScale;
        scale.x *= Mathf.Clamp01(1f - _elapsed / gameTime);
        timerBar.localScale = scale;

        Vector3 position = timerBar.localPosition;
        position.x = _barLeftEdge - _barSpriteMinX * scale.x;
        timerBar.localPosition = position;
    }

    //End
    private void EndGame()
    {
        if (!_running) return;
        _running = false;
        ClearProjectiles();

        if (!_tutorialMode && _passed == 0) AssignmentManager.Instance.Improve(subjectId);

        StartCoroutine(Close());
    }

    private IEnumerator Close()
    {
        // ANIMATION: end feedback
        yield return new WaitForSecondsRealtime(endDelay);
        ClassroomInput.Instance.CloseMinigame(true);
    }
}