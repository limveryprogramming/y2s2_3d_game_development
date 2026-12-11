using System;
using UnityEngine;

// summary
// A lamp model that glows (emissive material) together with its real Light.
// Set it up with Tools > Lighting > Make Selected Glow, or by hand:
//   - Glow Renderers: the parts that glow (their material must have Emission on).
//   - Lights: the Light(s) that light up the room.
//
// - TurnOn() / TurnOff() / SetOn(bool): switches the glow and the lights together.
//   Other scripts (power, animatronic events, triggers) call these; the lamp does not know about them.
// - Flicker: the lamp randomly dims for a moment (horror mood). Off by default.
public class LightFixture : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private Renderer[] glowRenderers;
    [SerializeField] private Light[] lights;

    [ColorUsage(false, true)]
    [SerializeField] private Color glowColor = new Color(3f, 3f, 3f);   // HDR: above 1 = brighter glow

    [SerializeField] private bool startOn = true;

    [Header("Flicker")]
    [SerializeField] private bool flicker = false;
    [Tooltip("Seconds between flickers (random in this range).")]
    [SerializeField] private Vector2 flickerGap = new Vector2(2f, 6f);
    [Tooltip("How long one flicker lasts.")]
    [SerializeField] private float flickerLength = 0.25f;
    [Range(0f, 1f)]
    [SerializeField] private float flickerDim = 0.15f;   // brightness during a flicker (0 = black)

    public bool IsOn { get; private set; }

    public event Action<bool> Switched;   // true = turned on. Sound can listen to it (e.g. a buzz / click).

    private float[] baseIntensity;
    private MaterialPropertyBlock block;
    private float flickerTimer;
    private float flickerLeft;
    private float currentLevel = -1f;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (lights == null) lights = new Light[0];
        if (glowRenderers == null) glowRenderers = new Renderer[0];

        baseIntensity = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) baseIntensity[i] = lights[i].intensity;
        }

        flickerTimer = NextGap();
        SetOn(startOn, false);
    }

    private void Update()
    {
        if (!IsOn || !flicker) return;

        if (flickerLeft > 0f)
        {
            flickerLeft -= Time.deltaTime;
            // stutter between dim and a bit brighter while flickering
            Apply(flickerLeft > 0f ? (UnityEngine.Random.value < 0.5f ? flickerDim : 0.6f) : 1f);
            return;
        }

        flickerTimer -= Time.deltaTime;
        if (flickerTimer <= 0f)
        {
            flickerLeft = flickerLength;
            flickerTimer = NextGap();
        }
    }

    public void TurnOn() => SetOn(true);
    public void TurnOff() => SetOn(false);

    public void SetOn(bool on)
    {
        SetOn(on, true);
    }

    private void SetOn(bool on, bool notify)
    {
        bool changed = IsOn != on;
        IsOn = on;
        flickerLeft = 0f;
        Apply(on ? 1f : 0f);
        if (notify && changed) Switched?.Invoke(on);
    }

    // level 0..1: 1 = full glow and full light, 0 = off
    private void Apply(float level)
    {
        if (Mathf.Approximately(level, currentLevel)) return;
        currentLevel = level;

        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] == null) continue;
            lights[i].enabled = level > 0f;
            lights[i].intensity = baseIntensity[i] * level;
        }

        foreach (Renderer r in glowRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(EmissionColorId, glowColor * level);
            r.SetPropertyBlock(block);
        }
    }

    private float NextGap()
    {
        return UnityEngine.Random.Range(Mathf.Min(flickerGap.x, flickerGap.y), Mathf.Max(flickerGap.x, flickerGap.y));
    }
}
