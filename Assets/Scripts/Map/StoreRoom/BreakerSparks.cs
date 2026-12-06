using System;
using UnityEngine;

// summary
// Sparks that fly out of the power switch (ElectricDevice) in the StoreRoom.
// The Particle System itself is built by Tools > Store Room > Add Breaker Sparks
// (Color over Lifetime: white-hot -> orange -> gone, Collision with the world so sparks bounce on the floor,
//  and a Sub-Emitter that throws tiny sparks every time a spark hits something).
// This script only decides WHEN sparks come out, by listening to the device's events:
// - While the player is pulling the lever (charging or turning off): a small burst every now and then
//   (random gap), so the old switch looks like it is struggling.
// - Pulling starts: one small burst right away.
// - Power reaches 100% (FullyCharged) or 0% (FullyOff): one big burst.
// Main Particle System: Play On Awake and Looping are off and Emission rate is 0, every spark comes from Emit().
//
// The device does not know about the sparks. Sound can listen to SparksBurst (int = how many sparks).
public class BreakerSparks : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [Tooltip("The device the sparks belong to. Empty = the ElectricDevice on a parent of this object.")]
    [SerializeField] private ElectricDevice device;
    [Tooltip("The spark Particle System. Empty = the one on this object.")]
    [SerializeField] private ParticleSystem sparks;

    [Header("While Pulling")]
    [Tooltip("Seconds between two bursts while the lever is pulled (random in this range).")]
    [SerializeField] private Vector2 burstGapSeconds = new Vector2(0.6f, 2f);
    [Tooltip("Sparks in one small burst (random in this range).")]
    [SerializeField] private Vector2Int burstCount = new Vector2Int(6, 14);

    [Header("Power On / Off")]
    [Tooltip("Sparks in the big burst when the power reaches 100% or 0%.")]
    [SerializeField] private int bigBurstCount = 45;

    public event Action<int> SparksBurst;   // how many sparks just came out

    private float gapLeft;

    private void Awake()
    {
        if (device == null) device = GetComponentInParent<ElectricDevice>();
        if (sparks == null) sparks = GetComponent<ParticleSystem>();

        if (device == null) Debug.LogError(name + ": BreakerSparks has no ElectricDevice (put it under the power switch).", this);
        if (sparks == null) Debug.LogError(name + ": BreakerSparks has no Particle System. Run Tools > Store Room > Add Breaker Sparks.", this);
    }

    private void OnEnable()
    {
        if (device == null) return;
        device.ChargingStateChanged += HandlePulling;
        device.FullyCharged += HandleFinished;
        device.FullyOff += HandleFinished;
    }

    private void OnDisable()
    {
        if (device == null) return;
        device.ChargingStateChanged -= HandlePulling;
        device.FullyCharged -= HandleFinished;
        device.FullyOff -= HandleFinished;
    }

    private void Update()
    {
        if (device == null || !device.IsCharging) return;

        gapLeft -= Time.deltaTime;
        if (gapLeft > 0f) return;

        gapLeft = RandomGap();
        Burst(UnityEngine.Random.Range(burstCount.x, burstCount.y + 1));
    }

    private void HandlePulling(bool pulling)
    {
        if (!pulling) return;
        Burst(UnityEngine.Random.Range(burstCount.x, burstCount.y + 1));
        gapLeft = RandomGap();
    }

    private void HandleFinished()
    {
        Burst(bigBurstCount);
    }

    public void Burst(int count)
    {
        if (sparks == null || count <= 0) return;
        sparks.Emit(count);
        SparksBurst?.Invoke(count);
    }

    private float RandomGap()
    {
        return UnityEngine.Random.Range(Mathf.Min(burstGapSeconds.x, burstGapSeconds.y), Mathf.Max(burstGapSeconds.x, burstGapSeconds.y));
    }

    // Testing: right-click the component header -> Test Burst (Play mode)
    [ContextMenu("Test Burst")]
    private void TestBurst()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Test Burst only works in Play mode.", this); return; }
        Burst(bigBurstCount);
    }
}
