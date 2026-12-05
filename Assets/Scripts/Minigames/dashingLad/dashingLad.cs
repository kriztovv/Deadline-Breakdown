using System.Collections.Generic;
using UnityEngine;

public class dashingLad : minigameController
{
    private enum Phase { Idle, Running, Stopping, Finished }

    private class Segment
    {
        public GameObject go;
        public Rigidbody2D rb;
        public float startX;
    }

    public int segmentCount = 15;
    public float startSpeed = 1f;

    [SerializeField] private GameObject[] segmentPrefabs;
    [SerializeField] private GameObject[] startingSegments;
    [SerializeField] private float scrollDistance = 40f;
    [SerializeField] private Vector2 heightRange = new Vector2(-1f, 1f);
    [SerializeField] private Vector2 extraGapRange = new Vector2(0f, 3f);
    [SerializeField] private Collider2D triggerCollider;
    [SerializeField] private float maxSpeed = 10f;
    [SerializeField] private float acceleration = 0.15f;
    [SerializeField] private float stopDuration = 3f;
    [SerializeField] private AudioClip fallSound;

    private const float fallVolume = 0.4f;

    private readonly List<Segment> _segments = new List<Segment>();
    private readonly HashSet<Collider2D> _inside = new HashSet<Collider2D>();
    private Segment _last;
    private int _spawned;

    private Phase _phase = Phase.Idle;
    private float _speed;
    private float _stopRate;
    private bool _end;
    private bool _failed;

    public float ScrollSpeed => _speed;
    public bool IsFinished => _phase == Phase.Finished;

    //Start
    public void StartGame()
    {
        foreach (GameObject go in startingSegments) Register(go);

        _speed = startSpeed;
        _phase = Phase.Running;
        SpawnSegment();
    }

    //Spawning
    private void SpawnSegment()
    {
        GameObject prefab = segmentPrefabs[Random.Range(0, segmentPrefabs.Length)];

        float gap = Random.Range(extraGapRange.x, extraGapRange.y);
        float y = transform.position.y + Random.Range(heightRange.x, heightRange.y);
        float leftEdge = triggerCollider.bounds.max.x + gap;

        //Child keeps it in this scene
        GameObject go = Instantiate(prefab, new Vector3(leftEdge, y, transform.position.z), prefab.transform.rotation, transform);

        //Shift so the left edge sits at the spawn spot, whatever the pivot
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        go.transform.position += Vector3.right * (leftEdge - bounds.min.x);

        _inside.Clear();
        _last = Register(go);
        _spawned++;
    }

    private Segment Register(GameObject go)
    {
        if (!go.TryGetComponent(out Rigidbody2D rb)) rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        Segment segment = new Segment { go = go, rb = rb, startX = go.transform.position.x };
        _segments.Add(segment);
        return segment;
    }

    //Next segment spawns once the last one has left the trigger
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_last != null && other.transform.IsChildOf(_last.go.transform)) _inside.Add(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!_inside.Remove(other) || _inside.Count > 0 || _phase != Phase.Running) return;

        if (_spawned >= segmentCount) EndGame();
        else SpawnSegment();
    }

    //Scrolling
    protected override void MgFixedUpdate()
    {
        if (_phase == Phase.Idle || _phase == Phase.Finished) return;

        float dt = Time.fixedDeltaTime;

        if (_phase == Phase.Running) _speed = Mathf.Min(maxSpeed, _speed + acceleration * dt);
        else _speed = Mathf.MoveTowards(_speed, 0f, _stopRate * dt);

        for (int i = _segments.Count - 1; i >= 0; i--)
        {
            Segment segment = _segments[i];

            //Newest segment is kept, or the chain would stall
            if (segment != _last && segment.startX - segment.go.transform.position.x >= scrollDistance)
            {
                Destroy(segment.go);
                _segments.RemoveAt(i);
                continue;
            }

            segment.rb.linearVelocity = new Vector2(-_speed, 0f);
        }

        if (_phase == Phase.Stopping && _speed <= 0f)
        {
            _phase = Phase.Finished;
            // ANIMATION: results / finish screen
            ClassroomInput.Instance.CloseMinigame(!_failed);
        }
    }

    //End
    public void End(bool fail = false)
    {
        if (_end) return;
        _end = true;
        _failed = fail;

        if (fail)
        {
            SFXManager.instance.PlaySFX(fallSound, transform, fallVolume);
            AssignmentManager.Instance.Worsen("PE");
        }
        else AssignmentManager.Instance.Improve("PE");

        EndGame();
    }

    public void EndGame()
    {
        if (_phase != Phase.Running) return;

        _phase = Phase.Stopping;
        _stopRate = _speed / stopDuration;
        // ANIMATION: slow to a halt
        End();
    }
}