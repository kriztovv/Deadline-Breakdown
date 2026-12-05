using UnityEngine;
using UnityEngine.SceneManagement;

public class Log : MonoBehaviour
{
    [SerializeField] private LayerMask breakLayers;

    [SerializeField] private GameObject chunkPrefab;
    [SerializeField] private int chunkCount = 4;
    [SerializeField] private float spawnRadius = 0.15f;
    [SerializeField] private float chunkLifetime = 0f;

    [SerializeField] private Vector2 popSpeed = new Vector2(2f, 3.5f);
    [SerializeField, Range(0f, 2f)] private float upwardBias = 0.6f;
    [SerializeField] private float angleJitter = 25f;
    [SerializeField] private float spin = 3f;

    [SerializeField] private AudioClip breakSound;
    [SerializeField, Range(0f, 1f)] private float breakVolume = 0.8f;

    private bool _broken;

    //Contact
    private void OnCollisionEnter(Collision c) { HandleContact(c.collider); }
    private void OnCollisionStay(Collision c) { HandleContact(c.collider); }
    private void OnTriggerEnter(Collider other) { HandleContact(other); }

    private void HandleContact(Collider other)
    {
        if (_broken || (breakLayers.value & (1 << other.gameObject.layer)) == 0) return;

        _broken = true;
        SFXManager.instance.PlaySFX(breakSound, transform, breakVolume);
        SpawnChunks(GetComponent<Collider>().bounds.center);
        Destroy(gameObject);
    }

    //Chunks
    private void SpawnChunks(Vector3 center)
    {
        float step = 360f / chunkCount;
        float startAngle = Random.Range(0f, 360f);

        for (int i = 0; i < chunkCount; i++)
        {
            float angle = startAngle + step * i + Random.Range(-angleJitter, angleJitter);
            Vector3 flat = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 direction = (flat + Vector3.up * upwardBias).normalized;

            GameObject chunk = Instantiate(chunkPrefab, center + flat * spawnRadius, Random.rotation);
            SceneManager.MoveGameObjectToScene(chunk, gameObject.scene);

            Rigidbody rb = chunk.GetComponent<Rigidbody>();
            rb.AddForce(direction * Random.Range(popSpeed.x, popSpeed.y), ForceMode.VelocityChange);
            rb.AddTorque(Random.onUnitSphere * spin, ForceMode.VelocityChange);

            if (chunkLifetime > 0f) Destroy(chunk, chunkLifetime);
        }
    }
}