using System;
using UnityEngine;

// summary
// Rain over the 3D parking lot (Tutorial scene).
// The Particle Systems are built by Tools > Tutorial > Add Rain:
//   Rain         - stretched drops falling from a big box above the camera.
//                  Color over Lifetime: fades in at the top (no hard edge), pale blue, fades out at the end.
//                  Collision: World, a drop dies when it hits the ground / car / roof.
//                  Sub Emitters (on Collision): "RainSplash" (2-4 tiny droplets bouncing up)
//                                               and "RainRipple" (a flat ring growing on the ground).
// This script decides HOW MUCH it rains, every frame, by setting the emission rate:
// - The rain box follows the Main Camera (only X/Z, height = camera + Height Above Camera),
//   so it always rains around the player and during the car intro, without filling the whole lot.
// - Starts at Start Intensity and eases to Target Intensity over Ramp Seconds (light drizzle -> rain).
// - Gusts: Perlin noise moves the rate up and down a little so it never looks like a constant spray.
// - SetIntensity(value, seconds) lets other scripts change it (0 = stop, 1 = full rain).
// - Optional rain loop AudioSource: its volume follows the intensity.
// Main Particle System: Play On Awake is off, Looping on, the rate is always set from here.
public class RainController : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [Tooltip("The rain Particle System. Empty = the one on this object.")]
    [SerializeField] private ParticleSystem rain;
    [Tooltip("The rain follows this. Empty = Camera.main.")]
    [SerializeField] private Transform followTarget;
    [Tooltip("Optional looping rain sound. Its volume follows the intensity.")]
    [SerializeField] private AudioSource rainLoop;

    [Header("Amount")]
    [Tooltip("Drops per second at intensity 1.")]
    [SerializeField, Min(0f)] private float maxDropsPerSecond = 800f;   // tuned for a 24 m rain box (same density as 1800 on 36 m)
    [SerializeField, Range(0f, 1f)] private float startIntensity = 0.25f;
    [SerializeField, Range(0f, 1f)] private float targetIntensity = 0.85f;
    [Tooltip("Seconds to go from Start Intensity to Target Intensity when the scene opens.")]
    [SerializeField, Min(0f)] private float rampSeconds = 8f;

    [Header("Gusts")]
    [Tooltip("How much the noise can move the intensity up / down (0 = steady rain).")]
    [SerializeField, Range(0f, 0.5f)] private float gustStrength = 0.2f;
    [Tooltip("How fast the gusts change.")]
    [SerializeField, Min(0f)] private float gustSpeed = 0.25f;

    [Header("Follow")]
    [SerializeField] private float heightAboveCamera = 12f;

    [Header("Sound")]
    [SerializeField, Range(0f, 1f)] private float maxLoopVolume = 0.6f;

    public event Action<float> IntensityChanged;   // fired when SetIntensity is called (new target)

    public float Intensity { get; private set; }

    private float fromIntensity;
    private float toIntensity;
    private float fadeSeconds;
    private float fadeTime;
    private float noiseSeed;

    private void Awake()
    {
        if (rain == null) rain = GetComponent<ParticleSystem>();
        if (rain == null) Debug.LogError(name + ": RainController has no Particle System. Run Tools > Tutorial > Add Rain.", this);
        noiseSeed = UnityEngine.Random.Range(0f, 100f);
    }

    private void Start()
    {
        Intensity = startIntensity;
        SetIntensity(targetIntensity, rampSeconds);
        Follow();
        if (rain != null)
        {
            ApplyRate();
            rain.Play(true);
        }
        // no Rain Loop source of its own: a 2D loop with GameAudioLibrary > Rain (it falls everywhere around the player)
        if (rainLoop == null && GameSfx.Lib != null && GameSfx.Lib.rain != null)
        {
            rainLoop = GameSfx.MakeLoop(gameObject, GameSfx.Lib.rain, 0f, false);
            ApplyRate();   // sets the volume from the intensity
        }
        // the rain is background (Background Music slider), not a sound effect
        if (rainLoop != null && AudioManager.Instance != null) rainLoop.outputAudioMixerGroup = AudioManager.Instance.BgmMixerGroup;
        if (rainLoop != null && !rainLoop.isPlaying) rainLoop.Play();
    }

    private void Update()
    {
        if (fadeTime < fadeSeconds)
        {
            fadeTime += Time.deltaTime;
            float t = fadeSeconds <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, fadeTime / fadeSeconds);
            Intensity = Mathf.Lerp(fromIntensity, toIntensity, t);
        }
        else
        {
            Intensity = toIntensity;
        }

        ApplyRate();
    }

    private void LateUpdate()
    {
        Follow();
    }

    // value: 0 = no rain, 1 = full rain. seconds: how long the change takes (0 = right away).
    public void SetIntensity(float value, float seconds)
    {
        fromIntensity = Intensity;
        toIntensity = Mathf.Clamp01(value);
        fadeSeconds = Mathf.Max(0f, seconds);
        fadeTime = 0f;
        if (fadeSeconds <= 0f) Intensity = toIntensity;
        IntensityChanged?.Invoke(toIntensity);
    }

    private void ApplyRate()
    {
        if (rain == null) return;

        float gust = (Mathf.PerlinNoise(noiseSeed, Time.time * gustSpeed) - 0.5f) * 2f * gustStrength;
        float amount = Intensity <= 0f ? 0f : Mathf.Clamp01(Intensity + gust * Intensity);

        ParticleSystem.EmissionModule emission = rain.emission;
        emission.rateOverTime = amount * maxDropsPerSecond;

        // the rain is a background sound: the Background Music slider controls it
        if (rainLoop != null) rainLoop.volume = amount * maxLoopVolume * AudioManager.EffectiveBgmVolume;
    }

    private void Follow()
    {
        if (followTarget == null && Camera.main != null) followTarget = Camera.main.transform;
        if (followTarget == null) return;

        Vector3 p = followTarget.position;
        transform.position = new Vector3(p.x, p.y + heightAboveCamera, p.z);
    }

    // Testing: right-click the component header (Play mode)
    [ContextMenu("Test Heavy Rain")]
    private void TestHeavy() => SetIntensity(1f, 2f);

    [ContextMenu("Test Stop Rain")]
    private void TestStop() => SetIntensity(0f, 3f);
}
