using UnityEngine;

/// <summary>
/// Emits golden oil droplets from a freshly fried food item for a few seconds after it leaves the fryer,
/// fading the drip rate down before cleaning up the temporary particle child and component.
/// </summary>
public class FriedOilDripVfx : MonoBehaviour
{
    [SerializeField] private float dripDuration = 8f;
    [SerializeField] private float fadeOutSeconds = 2f;
    [SerializeField] private float dripRate = 5f;

    private ParticleSystem dripParticles;
    private ParticleSystem.EmissionModule emission;
    private float baseRate;
    private float timeLeft;
    private bool stopping;

    /// <summary>
    /// Attaches (or restarts) an oil drip particle emitter on a freshly fried food object.
    /// </summary>
    public static void AttachAndStart(GameObject foodObj, ParticleSystem dripPrefab, float duration = 8f)
    {
        if (foodObj == null) return;

        FriedOilDripVfx vfx = foodObj.GetComponent<FriedOilDripVfx>();
        if (vfx == null) vfx = foodObj.AddComponent<FriedOilDripVfx>();
        vfx.Begin(dripPrefab, duration);
    }

    private void Begin(ParticleSystem dripPrefab, float duration)
    {
        dripDuration = Mathf.Max(0.5f, duration);
        timeLeft = dripDuration;
        stopping = false;

        if (dripParticles == null)
        {
            if (dripPrefab != null)
            {
                dripParticles = Instantiate(dripPrefab, transform);
                dripParticles.name = "OilDripVfx";
            }
            else
            {
                dripParticles = CreateFallbackSystem();
            }

            ConfigureChildTransform(dripParticles.transform);
            SetLayerRecursively(dripParticles.gameObject, LayerMask.NameToLayer("Ignore Raycast"));
            foreach (Collider col in dripParticles.GetComponentsInChildren<Collider>(true))
            {
                Destroy(col);
            }
        }

        ParticleSystem.MainModule main = dripParticles.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.loop = true;

        emission = dripParticles.emission;
        emission.enabled = true;
        baseRate = dripRate > 0f ? dripRate : Mathf.Max(1f, emission.rateOverTime.constant);
        emission.rateOverTimeMultiplier = baseRate;

        dripParticles.Play(true);
    }

    /// <summary>
    /// Immediately stops emitting new droplets (e.g. if the food is dropped back into oil).
    /// </summary>
    public void StopDripping()
    {
        stopping = true;
        timeLeft = 0f;
        if (dripParticles != null)
        {
            dripParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void Update()
    {
        if (dripParticles == null)
        {
            Destroy(this);
            return;
        }

        if (!stopping)
        {
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
            {
                StopDripping();
            }
            else if (fadeOutSeconds > 0f && timeLeft < fadeOutSeconds)
            {
                float t = Mathf.Clamp01(timeLeft / fadeOutSeconds);
                emission.rateOverTimeMultiplier = baseRate * t;
            }
        }
        else if (!dripParticles.IsAlive(true))
        {
            Destroy(dripParticles.gameObject);
            Destroy(this);
        }
    }

    private void ConfigureChildTransform(Transform vfxTransform)
    {
        Vector3 localPos = Vector3.zero;
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        Bounds worldBounds = default;
        bool hasBounds = false;

        foreach (Renderer r in renderers)
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            if (!hasBounds)
            {
                worldBounds = r.bounds;
                hasBounds = true;
            }
            else
            {
                worldBounds.Encapsulate(r.bounds);
            }
        }

        if (hasBounds)
        {
            Vector3 bottomWorld = new Vector3(worldBounds.center.x, worldBounds.min.y, worldBounds.center.z);
            localPos = transform.InverseTransformPoint(bottomWorld);
        }

        vfxTransform.localPosition = localPos;
        vfxTransform.localRotation = Quaternion.identity;

        // Counter parent scale so particle shapes keep consistent world radius
        Vector3 lossy = transform.lossyScale;
        vfxTransform.localScale = new Vector3(
            Mathf.Abs(lossy.x) > 0.0001f ? 1f / lossy.x : 1f,
            Mathf.Abs(lossy.y) > 0.0001f ? 1f / lossy.y : 1f,
            Mathf.Abs(lossy.z) > 0.0001f ? 1f / lossy.z : 1f);
    }

    private ParticleSystem CreateFallbackSystem()
    {
        GameObject go = new GameObject("OilDripVfx");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.032f);
        main.startColor = new Color(0.95f, 0.68f, 0.15f, 0.9f);
        main.gravityModifier = 0.85f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.04f;

        return ps;
    }

    private static void SetLayerRecursively(GameObject obj, int layer)
    {
        if (layer < 0) return;
        obj.layer = layer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }
}
