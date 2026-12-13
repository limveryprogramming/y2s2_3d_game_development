using UnityEngine;

// summary
// Makes a light hum unevenly and now and then drop out for a moment, like an old bulb.
// Used on the spotlight that lights KeyKey in the main menu.
[RequireComponent(typeof(Light))]
public class MenuLightFlicker : MonoBehaviour
{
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
    private float nextDrop;
    private float dropEnd;

    private void Awake()
    {
        lamp = GetComponent<Light>();
        baseIntensity = lamp.intensity;
        nextDrop = Time.unscaledTime + Random.Range(dropEvery.x, dropEvery.y);
    }

    private void OnDisable()
    {
        if (lamp != null) lamp.intensity = baseIntensity;
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (now >= nextDrop)
        {
            dropEnd = now + Random.Range(dropLength.x, dropLength.y);
            nextDrop = dropEnd + Random.Range(dropEvery.x, dropEvery.y);
        }

        float k = 1f + (Mathf.PerlinNoise(now * humSpeed, 0.37f) - 0.5f) * 2f * hum;
        if (now < dropEnd) k *= Random.value < 0.5f ? dropLevel : 1f;   // stutter while dropping out
        lamp.intensity = baseIntensity * k;
    }
}
