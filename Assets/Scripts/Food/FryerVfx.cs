using UnityEngine;

/// <summary>
/// Drives all fryer particle effects by listening to FryerScript:
/// 1. Oil splash + hot sizzle steam when food drops into the oil.
/// 2. Continuous boiling bubbles across both vats while oil is present and the fire is on.
/// 3. Attaching dripping oil VFX onto freshly fried food when removed from the oil.
/// </summary>
public class FryerVfx : MonoBehaviour
{
    [Header("References (empty = auto-found under Fryer root)")]
    [SerializeField] private FryerScript fryer;
    [SerializeField] private ParticleSystem oilSplashParticles;
    [SerializeField] private ParticleSystem oilSplashSteamParticles;
    [SerializeField] private ParticleSystem[] boilingBubbleSystems;
    [SerializeField] private ParticleSystem oilDripPrefab;

    [Header("Oil Splash")]
    [SerializeField] private int minSplashCount = 14;
    [SerializeField] private int maxSplashCount = 28;
    [SerializeField] private float speedForMaxSplash = 4f;
    [SerializeField] private int hotSplashSteamCount = 6;

    [Header("Boiling Oil Bubbles")]
    [SerializeField] private float idleBubbleRate = 28f;
    [SerializeField] private float fryingBubbleRate = 65f;

    [Header("Freshly Fried Drip")]
    [SerializeField] private float dripDuration = 8f;

    private bool boilingActive;

    private void Awake()
    {
        if (fryer == null && transform.parent != null)
        {
            fryer = transform.parent.GetComponentInChildren<FryerScript>(true);
        }
        if (fryer == null)
        {
            Debug.LogWarning(name + ": FryerVfx has no FryerScript reference.", this);
        }
    }

    private void OnEnable()
    {
        if (fryer == null) return;
        fryer.OilSplashed += HandleOilSplashed;
        fryer.OilPoured += RefreshBoiling;
        fryer.PowerChanged += HandlePowerChanged;
        fryer.FriedFoodRemoved += HandleFriedFoodRemoved;
    }

    private void OnDisable()
    {
        if (fryer == null) return;
        fryer.OilSplashed -= HandleOilSplashed;
        fryer.OilPoured -= RefreshBoiling;
        fryer.PowerChanged -= HandlePowerChanged;
        fryer.FriedFoodRemoved -= HandleFriedFoodRemoved;
    }

    private void Start()
    {
        RefreshBoiling();
    }

    private void Update()
    {
        if (fryer == null) return;

        bool shouldBoil = fryer.HasOil && fryer.IsOn;
        if (shouldBoil != boilingActive)
        {
            RefreshBoiling();
        }
        else if (boilingActive)
        {
            ApplyBubbleRate(fryer.HasCookingFood ? fryingBubbleRate : idleBubbleRate);
        }
    }

    private void HandlePowerChanged(bool _)
    {
        RefreshBoiling();
    }

    private void RefreshBoiling()
    {
        if (fryer == null || boilingBubbleSystems == null) return;

        boilingActive = fryer.HasOil && fryer.IsOn;
        float rate = fryer.HasCookingFood ? fryingBubbleRate : idleBubbleRate;

        foreach (ParticleSystem ps in boilingBubbleSystems)
        {
            if (ps == null) continue;
            if (boilingActive)
            {
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = rate;
                if (!ps.isPlaying) ps.Play(true);
            }
            else
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    private void ApplyBubbleRate(float rate)
    {
        if (boilingBubbleSystems == null) return;
        foreach (ParticleSystem ps in boilingBubbleSystems)
        {
            if (ps == null) continue;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = rate;
        }
    }

    private void HandleOilSplashed(Vector3 worldSurfacePos, float impactSpeed)
    {
        float t = speedForMaxSplash > 0.01f ? Mathf.Clamp01(impactSpeed / speedForMaxSplash) : 0.5f;
        int count = Mathf.RoundToInt(Mathf.Lerp(minSplashCount, maxSplashCount, t));

        if (oilSplashParticles != null)
        {
            oilSplashParticles.transform.position = worldSurfacePos;
            oilSplashParticles.Emit(count);
        }

        if (fryer != null && fryer.IsOn && oilSplashSteamParticles != null && hotSplashSteamCount > 0)
        {
            oilSplashSteamParticles.transform.position = worldSurfacePos;
            oilSplashSteamParticles.Emit(hotSplashSteamCount);
        }
    }

    private void HandleFriedFoodRemoved(GameObject foodObj)
    {
        FriedOilDripVfx.AttachAndStart(foodObj, oilDripPrefab, dripDuration);
    }
}
