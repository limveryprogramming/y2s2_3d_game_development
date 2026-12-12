using UnityEngine;

// summary
// Casino-style neon sign (the PLAY sign in the menu lot):
// - Letters: glowing tube colour (HDR emission, the Global Volume's Bloom makes the halo).
//   Every few seconds they buzz: a short random flicker, like an old neon tube.
// - Marquee bulbs around the board: chase pattern (every Nth bulb dark, the gap runs around the frame).
// - Optional coloured point light in front of the sign so the glow lights up the ground and walls.
// Materials and bulbs are made by Tools > Main Menu > Setup Lot Interactions; change colours in the Inspector.
public class NeonSign : MonoBehaviour
{
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    [Header("Letters")]
    [SerializeField] private Renderer[] letters;
    [ColorUsage(false, true)]
    [SerializeField] private Color letterGlow = new Color(1f, 0.12f, 0.45f) * 6f;
    [SerializeField, Min(0f)] private float flickerEvery = 4f;          // seconds between flicker bursts (random around this)
    [SerializeField, Min(0f)] private float flickerLength = 0.35f;

    [Header("Marquee bulbs")]
    [SerializeField] private Renderer[] bulbs;
    [SerializeField] private Material bulbOn;
    [SerializeField] private Material bulbOff;
    [SerializeField, Min(2)] private int chaseGap = 3;                  // every Nth bulb is dark
    [SerializeField, Min(0.02f)] private float chaseStep = 0.12f;       // seconds per step

    [Header("Glow light")]
    [SerializeField] private Light glowLight;

    private MaterialPropertyBlock block;
    private float nextFlicker, flickerEnd;
    private float chaseTimer;
    private int chaseIndex;
    private float lightBase;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (glowLight != null) lightBase = glowLight.intensity;
        nextFlicker = Time.time + Random.Range(flickerEvery * 0.5f, flickerEvery * 1.5f);
        SetLetters(1f);
    }

    private void Update()
    {
        UpdateFlicker();
        UpdateChase();
    }

    private void UpdateFlicker()
    {
        float level = 1f;
        if (Time.time >= nextFlicker)
        {
            flickerEnd = Time.time + flickerLength;
            nextFlicker = Time.time + Random.Range(flickerEvery * 0.5f, flickerEvery * 1.5f);
        }
        if (Time.time < flickerEnd) level = Random.value < 0.5f ? 0.15f : 1f;

        SetLetters(level);
        if (glowLight != null) glowLight.intensity = lightBase * Mathf.Lerp(0.3f, 1f, level);
    }

    private void SetLetters(float level)
    {
        if (letters == null) return;
        block.SetColor(EmissionId, letterGlow * level);
        foreach (Renderer r in letters)
            if (r != null) r.SetPropertyBlock(block);
    }

    private void UpdateChase()
    {
        if (bulbs == null || bulbs.Length == 0 || bulbOn == null || bulbOff == null) return;

        chaseTimer += Time.deltaTime;
        if (chaseTimer < chaseStep) return;
        chaseTimer = 0f;
        chaseIndex = (chaseIndex + 1) % chaseGap;

        for (int i = 0; i < bulbs.Length; i++)
        {
            if (bulbs[i] == null) continue;
            Material m = (i + chaseIndex) % chaseGap == 0 ? bulbOff : bulbOn;
            if (bulbs[i].sharedMaterial != m) bulbs[i].sharedMaterial = m;
        }
    }
}
