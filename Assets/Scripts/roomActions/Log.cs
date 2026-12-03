using UnityEngine;
using UnityEngine.SceneManagement;

// A log that breaks when touched by anything on the break layers (a trap, the killzone...): it destroys itself
// and four chunks pop out of it in different directions.
// Collision events need a non-kinematic Rigidbody on one of the two objects; trigger events need a Rigidbody on at least one of the two colliders.
// The chunk prefab needs a Rigidbody (and a collider), otherwise it can't pop.
public class Log : MonoBehaviour
{
    [Header("Breaking")]
    [SerializeField] private LayerMask breakLayers;              // touching anything on these layers breaks the log

    [Header("Chunks")]
    [SerializeField] private GameObject chunkPrefab;
    [SerializeField] private int chunkCount = 4;
    [SerializeField] private float spawnRadius = 0.15f;          // chunks start this far from the center, towards their direction
    [SerializeField] private float chunkLifetime = 0f;           // chunks are destroyed after this many seconds (0 = they stay)

    [Header("Pop")]
    [SerializeField] private Vector2 popSpeed = new Vector2(2f, 3.5f);   // random speed in m/s, regardless of the chunk's mass
    [SerializeField, Range(0f, 2f)] private float upwardBias = 0.6f;     // 0 = flat outwards, higher = more upwards
    [SerializeField] private float angleJitter = 25f;            // degrees; the chunks are spread evenly around, then shifted randomly by up to this much
    [SerializeField] private float spin = 3f;                    // random tumble in radians per second

    [Header("Sounds")]
    [SerializeField] private AudioClip breakSound;
    [SerializeField, Range(0f, 1f)] private float breakVolume = 0.8f;

    private bool _broken;

    private void OnCollisionEnter(Collision c) { HandleContact(c.collider); }
    private void OnCollisionStay(Collision c)  { HandleContact(c.collider); }
    private void OnTriggerEnter(Collider other) { HandleContact(other); }

    private void HandleContact(Collider other)
    {
        if (_broken) return;
        if ((breakLayers.value & (1 << other.gameObject.layer)) == 0) return;

        Break();
    }

    private void Break()
    {
        _broken = true;

        Vector3 center = TryGetComponent(out Collider col) ? col.bounds.center : transform.position;

        Play(breakSound, breakVolume);
        // ANIMATION: splinters / dust puff at center
        SpawnChunks(center);
        Destroy(gameObject);
    }

    private void SpawnChunks(Vector3 center)
    {
        if (chunkPrefab == null || chunkCount <= 0)
        {
            Debug.LogWarning("Log: no chunk prefab assigned, nothing to spawn", this);
            return;
        }

        bool hasBody = chunkPrefab.GetComponentInChildren<Rigidbody>() != null;
        if (!hasBody) Debug.LogWarning("Log: the chunk prefab has no Rigidbody, so the chunks can't pop out", this);

        float step = 360f / chunkCount;
        float startAngle = Random.Range(0f, 360f);

        for (int i = 0; i < chunkCount; i++)
        {
            // evenly spread around the log, so no two chunks go the same way
            float angle = startAngle + step * i + Random.Range(-angleJitter, angleJitter);
            Vector3 flat = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 direction = (flat + Vector3.up * upwardBias).normalized;

            GameObject chunk = Instantiate(chunkPrefab, center + flat * spawnRadius, Random.rotation);

            // a plain Instantiate puts it in the active scene, which may not be this log's scene
            if (chunk.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(chunk, gameObject.scene);

            if (chunk.TryGetComponent(out Rigidbody rb))
            {
                rb.AddForce(direction * Random.Range(popSpeed.x, popSpeed.y), ForceMode.VelocityChange);
                rb.AddTorque(Random.onUnitSphere * spin, ForceMode.VelocityChange);
            }

            // ANIMATION: chunk fading out or shrinking before it's destroyed
            if (chunkLifetime > 0f) Destroy(chunk, chunkLifetime);
        }
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null) SFXManager.instance.PlaySFX(clip, transform, volume);
    }
}