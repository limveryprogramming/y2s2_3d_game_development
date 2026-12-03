using UnityEngine;

// summary
// Room lights that react to the power (ElectricDevice) in the StoreRoom.
// - While the player is charging (pulling the lever): the lights stay steady, and once in a while
//   (Flicker Gap Seconds) they flicker for a short moment (random dim / bright stutter).
// - Charging stops (let go / look away): the lights go back to their normal brightness.
// - Power reaches 100%: the lights fade up to Bright Multiplier x their normal brightness and stay there.
//   Coming back to the room later (the device is already full) shows them bright right away.
//
// It only listens to the device events (ChargingStateChanged, FullyCharged), the device does not know about it.
// Put it on any object in the StoreRoom (for example StoreRoomManager).
// - Lights empty = every Point / Spot light in the scene (Directional lights are left alone unless ticked).
// - Devices empty = every ElectricDevice in the scene.
public class PowerLights : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [SerializeField] private Light[] lights;
    [SerializeField] private ElectricDevice[] devices;
    [Tooltip("When Lights is empty: also include Directional lights (the sun / moon light).")]
    [SerializeField] private bool includeDirectional = false;

    [Header("Flicker While Charging")]
    [Tooltip("Seconds of steady light between two flickers (random in this range). Bigger = flickers less often.")]
    [SerializeField] private Vector2 flickerGapSeconds = new Vector2(3f, 7f);
    [Tooltip("How long one flicker lasts (random in this range).")]
    [SerializeField] private Vector2 flickerBurstSeconds = new Vector2(0.3f, 0.7f);
    [Tooltip("Brightness range while flickering (1 = normal). Each step picks a random value in this range.")]
    [SerializeField] private Vector2 flickerRange = new Vector2(0.1f, 1.1f);
    [Tooltip("Seconds each flicker step lasts (random in this range). Smaller = faster flicker.")]
    [SerializeField] private Vector2 flickerStepSeconds = new Vector2(0.04f, 0.18f);
    [Tooltip("Chance (0-1) that a step goes almost black, for a sharper 'power cutting out' look.")]
    [Range(0f, 1f)]
    [SerializeField] private float blackoutChance = 0.15f;

    [Header("Powered (100%)")]
    [Tooltip("Brightness after the power is 100% (1 = normal, 1.8 = 80% brighter).")]
    [SerializeField] private float brightMultiplier = 1.8f;
    [Tooltip("Seconds to fade up to the bright level.")]
    [SerializeField] private float brightFadeSeconds = 1.5f;

    private enum Mode { Normal, Flicker, Powered }

    private float[] baseIntensity;
    private Mode mode = Mode.Normal;
    private float level = 1f;          // current brightness multiplier
    private float stepTimer;
    private float gapLeft;             // steady seconds left before the next flicker burst
    private float burstLeft;           // seconds left in the current flicker burst

    private void Awake()
    {
        if (lights == null || lights.Length == 0) lights = FindRoomLights();
        if (devices == null || devices.Length == 0)
            devices = FindObjectsByType<ElectricDevice>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        baseIntensity = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) baseIntensity[i] = lights[i].intensity;
        }

        if (lights.Length == 0) Debug.LogWarning(name + ": PowerLights found no lights to control.", this);
    }

    private void OnEnable()
    {
        foreach (ElectricDevice d in devices)
        {
            if (d == null) continue;
            d.ChargingStateChanged += HandleChargingChanged;
            d.FullyCharged += HandleFullyCharged;
        }
    }

    private void OnDisable()
    {
        foreach (ElectricDevice d in devices)
        {
            if (d == null) continue;
            d.ChargingStateChanged -= HandleChargingChanged;
            d.FullyCharged -= HandleFullyCharged;
        }
        Apply(1f);
    }

    private void HandleChargingChanged(bool charging)
    {
        if (mode == Mode.Powered) return;
        mode = charging ? Mode.Flicker : Mode.Normal;
        stepTimer = 0f;
        burstLeft = 0f;
        // first flicker comes after a short random wait, not the moment the player starts pulling
        gapLeft = Random.Range(Mathf.Min(1f, flickerGapSeconds.x), flickerGapSeconds.x);
        Apply(1f);
    }

    private void HandleFullyCharged()
    {
        mode = Mode.Powered;
    }

    private void Update()
    {
        // power was already on when the room loaded (StoreRoomManager calls SetAlreadyCharged, no event)
        if (mode != Mode.Powered && AnyDeviceFull())
        {
            mode = Mode.Powered;
            Apply(brightMultiplier);
            return;
        }

        switch (mode)
        {
            case Mode.Flicker:
                UpdateFlicker();
                break;

            case Mode.Powered:
                if (!Mathf.Approximately(level, brightMultiplier))
                {
                    float speed = brightFadeSeconds > 0f ? Mathf.Abs(brightMultiplier - 1f) / brightFadeSeconds : float.MaxValue;
                    Apply(Mathf.MoveTowards(level, brightMultiplier, Mathf.Max(speed, 0.01f) * Time.deltaTime));
                }
                break;
        }
    }

    // steady light, then once in a while a short burst of flickering, then steady again
    private void UpdateFlicker()
    {
        if (burstLeft <= 0f)
        {
            gapLeft -= Time.deltaTime;
            if (gapLeft > 0f) return;

            burstLeft = Random.Range(flickerBurstSeconds.x, flickerBurstSeconds.y);
            stepTimer = 0f;
        }

        burstLeft -= Time.deltaTime;
        if (burstLeft <= 0f)
        {
            // burst over: back to normal until the next one
            Apply(1f);
            gapLeft = Random.Range(flickerGapSeconds.x, flickerGapSeconds.y);
            return;
        }

        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            stepTimer = Random.Range(flickerStepSeconds.x, flickerStepSeconds.y);
            float next = Random.value < blackoutChance ? 0.02f : Random.Range(flickerRange.x, flickerRange.y);
            Apply(next);
        }
    }

    private bool AnyDeviceFull()
    {
        foreach (ElectricDevice d in devices)
        {
            if (d != null && d.IsFullyCharged) return true;
        }
        return false;
    }

    private void Apply(float multiplier)
    {
        level = multiplier;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) lights[i].intensity = baseIntensity[i] * multiplier;
        }
    }

    private Light[] FindRoomLights()
    {
        Light[] all = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        System.Collections.Generic.List<Light> result = new System.Collections.Generic.List<Light>();
        foreach (Light l in all)
        {
            if (l.type == LightType.Directional && !includeDirectional) continue;
            result.Add(l);
        }
        return result.ToArray();
    }
}
