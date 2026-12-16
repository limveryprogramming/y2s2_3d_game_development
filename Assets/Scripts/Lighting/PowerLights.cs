using UnityEngine;

// summary
// Room lights that react to the power (ElectricDevice) in the StoreRoom.
// - While the player is charging (pulling the lever): the lights stay steady, and once in a while
//   (Flicker Gap Seconds) they flicker for a short moment (random dim / bright stutter).
// - Charging stops (let go / look away): the lights go back to their normal brightness.
// - Power reaches 100%: the lights fade up to Bright Multiplier x their normal brightness and stay there.
// - Turn Off step (after 6 AM): the lights start bright and dim together with the charge while the lever is pulled
//   down (they come back up if the charge recovers), still flickering now and then. At 0% they stay at Off Multiplier.
//   Coming back to the room later shows the right brightness right away.
// - Jumpscare (any animatronic's Jumpscared event): the lights flicker hard and fast (Jumpscare Flicker > Duration)
//   (also during a blackout), then stay at End Multiplier until the scene changes (fail / restart).
//   Each light flickers on its own (own timing, own brightness, stops at a slightly different moment),
//   so several lamps in one room never strobe in sync.
//
// It only reads the devices (IsCharging, IsFullyCharged, IsTurningOff, ChargePercent), the device does not know about it.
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

    [Header("Turn Off (end of the night)")]
    [Tooltip("Brightness when the power is fully off (0 = black, 0.25 = very dim). While the player pulls the lever down, " +
             "the lights go from Bright Multiplier to this, following the charge (and back up if the charge recovers).")]
    [SerializeField] private float offMultiplier = 0.25f;

    [Header("Jumpscare")]
    [Tooltip("The strobe when an animatronic jumpscares the player (each light flickers on its own).")]
    [SerializeField] private JumpscareFlicker jumpscareFlicker = new JumpscareFlicker();

    private float[] baseIntensity;
    private float level = 1f;          // current brightness multiplier
    private float stepTimer;
    private float gapLeft;             // steady seconds left before the next flicker burst
    private float burstLeft;           // seconds left in the current flicker burst
    private bool wasPulling;
    private bool blackout;             // RoomBlackout: every light off until it ends
    private bool jumpscared;           // a jumpscare happened: these lights are no longer driven by the power
    private AnimatronicBase[] animatronics;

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

        animatronics = FindObjectsByType<AnimatronicBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (AnimatronicBase a in animatronics)
        {
            if (a != null) a.Jumpscared += HandleJumpscare;
        }
    }

    private void OnDisable()
    {
        foreach (AnimatronicBase a in animatronics)
        {
            if (a != null) a.Jumpscared -= HandleJumpscare;
        }
        Apply(1f);
    }

    private void HandleJumpscare()
    {
        if (!jumpscareFlicker.IsEnabled || jumpscared) return;
        jumpscared = true;
        jumpscareFlicker.Begin(lights.Length);
    }

    // RoomBlackout: lights fully off, and straight back to the right level when it ends
    public void SetBlackout(bool on)
    {
        blackout = on;
        if (jumpscared) return;     // the jumpscare flicker owns the lights now
        Apply(on ? 0f : TargetLevel(out _));
    }

    // The devices are read every frame (no events), so a reloaded room (device already full / off) is right at once.
    private void Update()
    {
        if (jumpscared)
        {
            jumpscareFlicker.Tick(lights, baseIntensity, Time.deltaTime);
            return;
        }

        if (blackout) return;

        bool pulling = AnyDevicePulling();
        if (pulling && !wasPulling)
        {
            // first flicker comes after a short random wait, not the moment the player starts pulling
            burstLeft = 0f;
            stepTimer = 0f;
            gapLeft = Random.Range(Mathf.Min(1f, flickerGapSeconds.x), flickerGapSeconds.x);
        }
        wasPulling = pulling;

        float target = TargetLevel(out bool followCharge);

        if (pulling && UpdateFlicker(target)) return;

        if (followCharge) Apply(target);    // turning off: follows the charge, already smooth
        else if (!Mathf.Approximately(level, target))
        {
            float speed = brightFadeSeconds > 0f ? Mathf.Max(Mathf.Abs(brightMultiplier - 1f), 0.01f) / brightFadeSeconds : float.MaxValue;
            Apply(Mathf.MoveTowards(level, target, speed * Time.deltaTime));
        }
    }

    // normal (1) before the power is on, bright after 100%, dimming with the charge while turning off, dim when off
    private float TargetLevel(out bool followCharge)
    {
        followCharge = false;
        foreach (ElectricDevice d in devices)
        {
            if (d == null || !d.IsTurningOff) continue;
            if (d.IsFullyOff) return offMultiplier;
            followCharge = true;
            return Mathf.Lerp(offMultiplier, brightMultiplier, d.ChargePercent);
        }
        return AnyDeviceFull() ? brightMultiplier : 1f;
    }

    // steady light, then once in a while a short burst of flickering around the current level.
    // Returns true while a burst is playing.
    private bool UpdateFlicker(float baseLevel)
    {
        if (burstLeft <= 0f)
        {
            gapLeft -= Time.deltaTime;
            if (gapLeft > 0f) return false;

            burstLeft = Random.Range(flickerBurstSeconds.x, flickerBurstSeconds.y);
            stepTimer = 0f;
        }

        burstLeft -= Time.deltaTime;
        if (burstLeft <= 0f)
        {
            // burst over: back to steady until the next one
            gapLeft = Random.Range(flickerGapSeconds.x, flickerGapSeconds.y);
            return false;
        }

        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            stepTimer = Random.Range(flickerStepSeconds.x, flickerStepSeconds.y);
            float next = Random.value < blackoutChance ? 0.02f : Random.Range(flickerRange.x, flickerRange.y);
            Apply(baseLevel * next);
        }
        return true;
    }

    // fast, violent strobe (from black to over-bright), then the lights stay low until the scene changes
    private bool AnyDevicePulling()
    {
        foreach (ElectricDevice d in devices)
        {
            if (d != null && d.IsCharging) return true;
        }
        return false;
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
            if (JumpscareFaceLight.IsFaceLight(l)) continue;     // the jumpscare's own light, never strobed
            result.Add(l);
        }
        return result.ToArray();
    }
}
