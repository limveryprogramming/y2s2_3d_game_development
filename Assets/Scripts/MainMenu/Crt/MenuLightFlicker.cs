using UnityEngine;

// summary
// Makes a light misbehave like a broken bulb. Used on the spotlight above KeyKey in the main menu.
// - Flash (default): the light keeps strobing in bursts (fast on / off), with short dark gaps between bursts.
// - Flicker: the light hums unevenly and now and then drops out for a moment.
[RequireComponent(typeof(Light))]
public class MenuLightFlicker : MonoBehaviour
{
    public enum Mode { Flash, Flicker }

    [SerializeField] private Mode mode = Mode.Flash;

    [Header("Flash")]
    [Tooltip("Seconds between the starts of two strobe bursts (min, max).")]
    [SerializeField] private Vector2 burstEvery = new Vector2(0.6f, 2.2f);
    [Tooltip("Seconds one strobe burst lasts (min, max).")]
    [SerializeField] private Vector2 burstLength = new Vector2(0.25f, 1.1f);
    [Tooltip("Seconds the light stays on / off inside a burst (min, max).")]
    [SerializeField] private Vector2 strobeStep = new Vector2(0.03f, 0.09f);
    [Tooltip("Intensity of a flash compared to the normal intensity.")]
    [SerializeField, Min(0f)] private float flashBoost = 1.6f;
    [Tooltip("Intensity left between bursts (0 = dark, 1 = normal light).")]
    [SerializeField, Range(0f, 1f)] private float idleLevel = 0.35f;

    [Header("Flicker")]
    [Tooltip("How far the light wobbles around its intensity (0.1 = +-10%).")]
    [SerializeField, Range(0f, 0.5f)] private float hum = 0.08f;
    [SerializeField] private float humSpeed = 6f;
    [Tooltip("Seconds between drop-outs (min, max).")]
    [SerializeField] private Vector2 dropEvery = new Vector2(3f, 9f);
    [Tooltip("Seconds one drop-out lasts (min, max).")]
    [SerializeField] private Vector2 dropLength = new Vector2(0.04f, 0.25f);
    [Tooltip("Intensity left during a drop-out (0 = fully off).")]
    [SerializeField, Range(0f, 1f)] private float dropLevel = 0.15f;

    private Light lamp;
    private float baseIntensity;

    // flicker
    private float nextDrop;
    private float dropEnd;

    // flash
    private float nextBurst;
    private float burstEnd;
    private float nextStep;
    private bool flashOn;

    private void Awake()
    {
        lamp = GetComponent<Light>();
        baseIntensity = lamp.intensity;
        float now = Time.unscaledTime;
        nextDrop = now + Random.Range(dropEvery.x, dropEvery.y);
        nextBurst = now + Random.Range(0.2f, 0.8f);
    }

    private void OnDisable()
    {
        if (lamp != null) lamp.intensity = baseIntensity;
    }

    private void Update()
    {
        lamp.intensity = baseIntensity * (mode == Mode.Flash ? FlashLevel() : FlickerLevel());
    }

    private float FlashLevel()
    {
        float now = Time.unscaledTime;
        if (now >= nextBurst)
        {
            burstEnd = now + Random.Range(burstLength.x, burstLength.y);
            nextBurst = burstEnd + Random.Range(burstEvery.x, burstEvery.y);
            nextStep = now;
            flashOn = false;
        }

        if (now >= burstEnd) return idleLevel;

        // inside a burst: toggle on / off at random short steps
        if (now >= nextStep)
        {
            flashOn = !flashOn;
            nextStep = now + Random.Range(strobeStep.x, strobeStep.y);
        }
        return flashOn ? flashBoost : 0f;
    }

    private float FlickerLevel()
    {
        float now = Time.unscaledTime;
        if (now >= nextDrop)
        {
            dropEnd = now + Random.Range(dropLength.x, dropLength.y);
            nextDrop = dropEnd + Random.Range(dropEvery.x, dropEvery.y);
        }

        float k = 1f + (Mathf.PerlinNoise(now * humSpeed, 0.37f) - 0.5f) * 2f * hum;
        if (now < dropEnd) k *= Random.value < 0.5f ? dropLevel : 1f;   // stutter while dropping out
        return k;
    }
}
