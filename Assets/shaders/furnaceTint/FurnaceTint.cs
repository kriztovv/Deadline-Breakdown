using UnityEngine;

/// <summary>
/// Tints the screen cold blue or warm red depending on the furnace level.
/// Reads FurnaceAction.FuelTimeLeft / OverheatValue (the same 0..1 value the gauge arrow uses),
/// maps it through an editable curve and drives the Hidden/FurnaceTint material.
/// It fades out when there is no furnace in the current room, or when the furnace is not running.
/// </summary>
public class FurnaceTint : MonoBehaviour
{
    [Header("Material used by the Full Screen Pass Renderer Feature")]
    [SerializeField] Material material;

    [Header("Level -> temperature")]
    [Tooltip("X = furnace level (fuel time / overheat value, 0..1). " +
             "Y = -1 full cold, 0 no tint, +1 full hot. " +
             "With the default 180 s overheat value, the low-fuel threshold of 40 s sits at X = 0.22.")]
    [SerializeField] AnimationCurve temperatureCurve = Make((0f, -1f), (0.22f, -0.25f), (0.35f, 0f), (0.6f, 0f), (1f, 1f));
    [Range(0f, 1f)] [SerializeField] float maxCold = 1f;
    [Range(0f, 1f)] [SerializeField] float maxHot = 1f;

    [Header("Smoothing")]
    [Tooltip("Seconds to smooth level changes. Adding a log makes the level jump.")]
    [SerializeField] float smoothTime = 0.4f;
    [Tooltip("How fast (per second) the effect fades in or out when the furnace starts or stops being active.")]
    [SerializeField] float fadeSpeed = 1.5f;

    [Header("Look")]
    [SerializeField] [ColorUsage(false, true)] Color coldTint = new Color(0.6f, 0.8f, 1.25f);
    [SerializeField] [ColorUsage(false, true)] Color hotTint  = new Color(1.25f, 0.78f, 0.55f);
    [SerializeField] [ColorUsage(false, true)] Color coldEdge = new Color(0.25f, 0.55f, 1f);
    [SerializeField] [ColorUsage(false, true)] Color hotEdge  = new Color(1f, 0.22f, 0.05f);
    [Range(-1f, 1f)] [SerializeField] float coldSaturation = -0.25f;
    [Range(-1f, 1f)] [SerializeField] float hotSaturation = 0.15f;
    [Tooltip("0 = the tint changes brightness, 1 = brightness is kept.")]
    [Range(0f, 1f)] [SerializeField] float preserveBrightness = 0.6f;
    [Range(0f, 1f)] [SerializeField] float edgeStrength = 0.5f;
    [Range(0f, 1f)] [SerializeField] float edgeStartRadius = 0.4f;

    static readonly int ColdId       = Shader.PropertyToID("_Cold");
    static readonly int HotId        = Shader.PropertyToID("_Hot");
    static readonly int ColdTintId   = Shader.PropertyToID("_ColdTint");
    static readonly int HotTintId    = Shader.PropertyToID("_HotTint");
    static readonly int ColdEdgeId   = Shader.PropertyToID("_ColdEdge");
    static readonly int HotEdgeId    = Shader.PropertyToID("_HotEdge");
    static readonly int ColdSatId    = Shader.PropertyToID("_ColdSaturation");
    static readonly int HotSatId     = Shader.PropertyToID("_HotSaturation");
    static readonly int PreserveId   = Shader.PropertyToID("_PreserveLuma");
    static readonly int EdgeStrId    = Shader.PropertyToID("_EdgeStrength");
    static readonly int EdgeInnerId  = Shader.PropertyToID("_EdgeInner");

    FurnaceAction furnace;
    float searchTimer;
    float level;          // smoothed furnace level 0..1
    float levelVelocity;
    bool hasLevel;
    bool wasActive;
    float weight;         // 0..1 overall fade

    void OnEnable()  => ResetMaterial();
    void OnDisable() { weight = 0f; ResetMaterial(); }   // the material is a project asset: always reset it

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;

        FindFurnace(dt);
        bool active = furnace != null && IsRunning();

        // Snap to the real level when the furnace (re)starts, instead of gliding in from 0.
        if (active && !wasActive) hasLevel = false;
        wasActive = active;

        weight = Mathf.MoveTowards(weight, active ? 1f : 0f, fadeSpeed * dt);

        if (active)
        {
            float target = Mathf.Clamp01(furnace.FuelTimeLeft / Mathf.Max(1f, furnace.OverheatValue));
            if (!hasLevel) { level = target; levelVelocity = 0f; hasLevel = true; }
            level = Mathf.SmoothDamp(level, target, ref levelVelocity, smoothTime, Mathf.Infinity, dt);
        }

        float temperature = Mathf.Clamp(temperatureCurve.Evaluate(level), -1f, 1f);
        float cold = Mathf.Max(0f, -temperature) * maxCold * weight;
        float hot  = Mathf.Max(0f,  temperature) * maxHot  * weight;

        Apply(cold, hot);
    }

    // Same condition FurnaceAction uses for "the furnace is counting down".
    static bool IsRunning()
    {
        RoomActionManager manager = RoomActionManager.Instance;
        return manager != null && manager.running && !AssignmentManager.Dead;
    }

    // The furnace lives in the room scene, so it disappears and reappears when the room changes.
    void FindFurnace(float dt)
    {
        if (furnace != null) return;   // (Unity's null check also covers a destroyed furnace)

        searchTimer -= dt;
        if (searchTimer > 0f) return;
        searchTimer = 0.5f;

        furnace = FindFirstObjectByType<FurnaceAction>();
        if (furnace != null) hasLevel = false;
    }

    void Apply(float cold, float hot)
    {
        if (material == null) return;

        material.SetFloat(ColdId, cold);
        material.SetFloat(HotId, hot);
        material.SetColor(ColdTintId, coldTint);
        material.SetColor(HotTintId, hotTint);
        material.SetColor(ColdEdgeId, coldEdge);
        material.SetColor(HotEdgeId, hotEdge);
        material.SetFloat(ColdSatId, coldSaturation);
        material.SetFloat(HotSatId, hotSaturation);
        material.SetFloat(PreserveId, preserveBrightness);
        material.SetFloat(EdgeStrId, edgeStrength);
        material.SetFloat(EdgeInnerId, edgeStartRadius);
    }

    void ResetMaterial()
    {
        if (material == null) return;
        material.SetFloat(ColdId, 0f);
        material.SetFloat(HotId, 0f);
    }

    // Builds a smooth curve from (x, y) points; peaks/valleys/plateaus get flat tangents so it never overshoots.
    static AnimationCurve Make(params (float x, float y)[] pts)
    {
        var c = new AnimationCurve();
        foreach (var p in pts) c.AddKey(p.x, p.y);

        for (int i = 0; i < c.length; i++)
        {
            bool endpoint = i == 0 || i == c.length - 1;
            bool extremum = !endpoint &&
                ((c[i].value >= c[i - 1].value && c[i].value >= c[i + 1].value) ||
                 (c[i].value <= c[i - 1].value && c[i].value <= c[i + 1].value));

            if (endpoint || extremum)
            {
                Keyframe k = c[i];
                k.inTangent = 0f;
                k.outTangent = 0f;
                c.MoveKey(i, k);
            }
            else
            {
                c.SmoothTangents(i, 0f);
            }
        }
        return c;
    }
}
