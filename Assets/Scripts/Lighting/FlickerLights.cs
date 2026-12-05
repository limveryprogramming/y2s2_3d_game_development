using UnityEngine;

// summary
// Room lights that flicker on their own, the same way PowerLights flickers in the StoreRoom,
// but without any power lever: the lights stay steady, and once in a while (Flicker Gap Seconds)
// they flicker for a short moment (random dim / bright stutter, sometimes almost black).
//
// Put it on any object in the room (for example the room manager).
// - Lights empty = every Point / Spot light in the scene (Directional lights are left alone unless ticked).
// - Works together with RoomBlackout: lights switched off by a blackout stay off, the flicker only changes brightness.
public class FlickerLights : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [SerializeField] private Light[] lights;
    [Tooltip("When Lights is empty: also include Directional lights (the sun / moon light).")]
    [SerializeField] private bool includeDirectional = false;

    [Header("Flicker")]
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

    [Header("Each Light On Its Own")]
    [Tooltip("Off = all lights flicker together. On = each light flickers at its own random times.")]
    [SerializeField] private bool independent = false;

    // flicker state for one group (all lights together, or one light when Independent is on)
    private class FlickerState
    {
        public float gapLeft;      // steady seconds left before the next burst
        public float burstLeft;    // seconds left in the current burst
        public float stepTimer;    // seconds left in the current flicker step
        public float level = 1f;   // current brightness multiplier
    }

    private float[] baseIntensity;
    private FlickerState[] states;

    private void Awake()
    {
        if (lights == null || lights.Length == 0) lights = FindRoomLights();

        baseIntensity = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) baseIntensity[i] = lights[i].intensity;
        }

        int count = independent ? lights.Length : 1;
        states = new FlickerState[count];
        for (int i = 0; i < count; i++)
        {
            // first flicker comes after a short random wait, not the moment the scene starts
            states[i] = new FlickerState { gapLeft = RandomIn(new Vector2(1f, flickerGapSeconds.y)) };
        }

        if (lights.Length == 0) Debug.LogWarning(name + ": FlickerLights found no lights to control.", this);
    }

    private void OnDisable()
    {
        // put every light back to its normal brightness
        if (baseIntensity == null) return;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) lights[i].intensity = baseIntensity[i];
        }
        if (states != null) foreach (FlickerState s in states) s.level = 1f;
    }

    private void Update()
    {
        for (int s = 0; s < states.Length; s++)
        {
            if (!UpdateState(states[s])) continue;

            if (independent) ApplyOne(s, states[s].level);
            else for (int i = 0; i < lights.Length; i++) ApplyOne(i, states[s].level);
        }
    }

    // steady light, then once in a while a short burst of flickering.
    // Returns true when the brightness changed this frame.
    private bool UpdateState(FlickerState st)
    {
        if (st.burstLeft <= 0f)
        {
            st.gapLeft -= Time.deltaTime;
            if (st.gapLeft > 0f) return false;

            st.burstLeft = RandomIn(flickerBurstSeconds);
            st.stepTimer = 0f;
        }

        st.burstLeft -= Time.deltaTime;
        if (st.burstLeft <= 0f)
        {
            // burst over: back to normal until the next one
            st.gapLeft = RandomIn(flickerGapSeconds);
            st.level = 1f;
            return true;
        }

        st.stepTimer -= Time.deltaTime;
        if (st.stepTimer > 0f) return false;

        st.stepTimer = RandomIn(flickerStepSeconds);
        st.level = Random.value < blackoutChance ? 0.02f : RandomIn(flickerRange);
        return true;
    }

    private void ApplyOne(int i, float multiplier)
    {
        if (lights[i] != null) lights[i].intensity = baseIntensity[i] * multiplier;
    }

    private static float RandomIn(Vector2 range)
    {
        return Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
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
