using System;
using UnityEngine;

// summary
// The light strobe played when an animatronic jumpscares the player. Not a component: a settings block
// that PowerLights (StoreRoom) and JumpscareLights (every other room) both use, so the effect is the same everywhere.
// - Begin(): every light starts its own strobe (own timing, own brightness), so lamps never flicker in sync.
// - Tick(): call every frame. Each light flickers for Duration (+/- End Spread) and then stays at End Multiplier.
[Serializable]
public class JumpscareFlicker
{
    [Tooltip("Seconds the lights flicker hard after a jumpscare. 0 = no jumpscare flicker.")]
    [SerializeField] private float duration = 2.5f;
    [Tooltip("Brightness range while flickering (1 = normal). Each step picks a random value in this range.")]
    [SerializeField] private Vector2 range = new Vector2(0f, 2f);
    [Tooltip("Seconds each flicker step lasts (random in this range). Smaller = more violent strobe.")]
    [SerializeField] private Vector2 stepSeconds = new Vector2(0.03f, 0.1f);
    [Tooltip("Chance (0-1) that a step is fully black.")]
    [Range(0f, 1f)]
    [SerializeField] private float blackChance = 0.35f;
    [Tooltip("Brightness after the flicker ends (0 = black, 1 = normal).")]
    [SerializeField] private float endMultiplier = 0.05f;
    [Tooltip("Each light stops up to this many seconds earlier / later than Duration, so the lamps do not all go dark together.")]
    [SerializeField] private float endSpread = 0.5f;

    public bool IsEnabled => duration > 0f;
    public bool IsPlaying { get; private set; }

    private float[] timeLeft;   // per light: seconds of flicker left
    private float[] stepLeft;   // per light: seconds left in the current step

    public void Begin(int lightCount)
    {
        IsPlaying = true;
        timeLeft = new float[lightCount];
        stepLeft = new float[lightCount];
        for (int i = 0; i < lightCount; i++)
        {
            timeLeft[i] = Mathf.Max(0.1f, duration + UnityEngine.Random.Range(-endSpread, endSpread));
        }
    }

    // sets each light's intensity (baseIntensity x the light's current flicker level)
    public void Tick(Light[] lights, float[] baseIntensity, float deltaTime)
    {
        if (!IsPlaying) return;

        for (int i = 0; i < lights.Length && i < timeLeft.Length; i++)
        {
            if (timeLeft[i] <= 0f) continue;

            timeLeft[i] -= deltaTime;
            if (timeLeft[i] <= 0f)
            {
                Set(lights[i], baseIntensity[i], endMultiplier);
                continue;
            }

            stepLeft[i] -= deltaTime;
            if (stepLeft[i] > 0f) continue;

            stepLeft[i] = RandomIn(stepSeconds);
            Set(lights[i], baseIntensity[i], UnityEngine.Random.value < blackChance ? 0f : RandomIn(range));
        }
    }

    private static void Set(Light light, float baseIntensity, float multiplier)
    {
        if (light != null) light.intensity = baseIntensity * multiplier;
    }

    private static float RandomIn(Vector2 r)
    {
        return UnityEngine.Random.Range(Mathf.Min(r.x, r.y), Mathf.Max(r.x, r.y));
    }
}
