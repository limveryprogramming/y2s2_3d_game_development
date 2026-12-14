using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// summary
// Drives the horror post-processing of a room. Lives on the PostFX prefab (one per gameplay scene).
// The prefab has three global Volumes:
// - Base Volume   (priority 0)  : the shared horror look (PostFX_Base profile).
// - Room Volume   (priority 1)  : the room's own colour grade (set in each PostFX_<Room> prefab variant).
// - Danger Volume (priority 10) : red vignette, chromatic aberration, lens distortion. Its weight is
//                                 blended here from 0 (calm) to 1 (jumpscare) by gameplay state and events.
//
// Tension sources (the highest one wins):
// - any animatronic is active                  -> activeTension
// - KeyKey anger (AngerChanged)                -> up to angerTension at full anger
// - KeyKey chase (ChaseStarted)                -> chaseTension
// - Bearly lights out / reveal                 -> short pulses that fade out by themselves
// - any animatronic has jumpscared the player  -> 1 (snaps instantly)
// The animatronics do not know about this script; it only listens to their events and reads their state,
// so a room reload (NightFailRestart) or ResetAnimatronic() calms the screen again on its own.
//
// Powered room look (optional, e.g. the Hallway): while the StoreRoom power is on
// (TurnOnPower done, TurnOffPower not done yet) the Room Volume uses Powered Room Profile instead.
public class PostFXController : MonoBehaviour
{
    [Header("Volumes")]
    [Tooltip("The high-priority global Volume with the PostFX_Danger profile. Its weight is driven by this script.")]
    [SerializeField] private Volume dangerVolume;

    [Tooltip("The room's colour grade Volume (priority 1).")]
    [SerializeField] private Volume roomVolume;

    [Header("Power")]
    [Tooltip("Optional. Used by the Room Volume while the StoreRoom power is on. Empty = the room never changes.")]
    [SerializeField] private VolumeProfile poweredRoomProfile;

    [Header("Tension (Danger Volume weight, 0..1)")]
    [Tooltip("Weight while at least one animatronic is active (hunting) in this room.")]
    [Range(0f, 1f)] [SerializeField] private float activeTension = 0.2f;

    [Tooltip("Weight when KeyKey's anger is full (scales with anger / max anger).")]
    [Range(0f, 1f)] [SerializeField] private float angerTension = 0.45f;

    [Tooltip("Weight while KeyKey is chasing the player.")]
    [Range(0f, 1f)] [SerializeField] private float chaseTension = 0.75f;

    [Tooltip("Pulse when Bearly turns the lights off.")]
    [Range(0f, 1f)] [SerializeField] private float lightsOutPulse = 0.5f;

    [Tooltip("Pulse when Bearly is revealed at the attack point.")]
    [Range(0f, 1f)] [SerializeField] private float revealPulse = 0.9f;

    [Tooltip("How fast a pulse fades away (weight per second).")]
    [SerializeField] private float pulseDecay = 0.35f;

    [Header("Blending")]
    [Tooltip("Weight per second when the tension goes up.")]
    [SerializeField] private float riseSpeed = 2.5f;

    [Tooltip("Weight per second when the tension goes down (slow, so the fear lingers).")]
    [SerializeField] private float fallSpeed = 0.4f;

    [Header("Camera")]
    [Tooltip("Turn on Post Processing on the main camera at start, in case a camera in the scene has it off.")]
    [SerializeField] private bool forceCameraPostProcessing = true;

    private AnimatronicBase[] animatronics;
    private KeyKeyAnimatronic[] keyKeys;
    private BearlyAnimatronic[] bearlys;

    private float angerLevel;     // 0..1, latest KeyKey anger ratio
    private bool chasing;
    private float pulse;          // decaying one-shot tension
    private VolumeProfile unpoweredRoomProfile;   // the Room Volume's own profile (power off)

    public float CurrentTension
    {
        get { return dangerVolume != null ? dangerVolume.weight : 0f; }
    }

    private void Awake()
    {
        if (dangerVolume == null)
        {
            Debug.LogError(name + ": Danger Volume is empty, the danger effect is switched off.", this);
            enabled = false;
            return;
        }

        dangerVolume.weight = 0f;
        animatronics = FindObjectsByType<AnimatronicBase>(FindObjectsInactive.Include);
        keyKeys = FindObjectsByType<KeyKeyAnimatronic>(FindObjectsInactive.Include);
        bearlys = FindObjectsByType<BearlyAnimatronic>(FindObjectsInactive.Include);

        if (roomVolume != null) unpoweredRoomProfile = roomVolume.sharedProfile;
        else if (poweredRoomProfile != null)
            Debug.LogError(name + ": Powered Room Profile is set but Room Volume is empty.", this);
    }

    private void Start()
    {
        if (forceCameraPostProcessing) EnableCameraPostProcessing();
    }

    private void OnEnable()
    {
        if (animatronics == null) return;   // Awake switched us off

        NightObjective.StageChanged += HandleStageChanged;
        ApplyPowerLook();

        foreach (AnimatronicBase a in animatronics)
        {
            if (a != null) a.Jumpscared += HandleJumpscared;
        }
        foreach (KeyKeyAnimatronic k in keyKeys)
        {
            if (k == null) continue;
            k.AngerChanged += HandleAngerChanged;
            k.ChaseStarted += HandleChaseStarted;
        }
        foreach (BearlyAnimatronic b in bearlys)
        {
            if (b == null) continue;
            b.LightsOut += HandleLightsOut;
            b.Revealed += HandleRevealed;
        }
    }

    private void OnDisable()
    {
        if (animatronics == null) return;

        NightObjective.StageChanged -= HandleStageChanged;

        foreach (AnimatronicBase a in animatronics)
        {
            if (a != null) a.Jumpscared -= HandleJumpscared;
        }
        foreach (KeyKeyAnimatronic k in keyKeys)
        {
            if (k == null) continue;
            k.AngerChanged -= HandleAngerChanged;
            k.ChaseStarted -= HandleChaseStarted;
        }
        foreach (BearlyAnimatronic b in bearlys)
        {
            if (b == null) continue;
            b.LightsOut -= HandleLightsOut;
            b.Revealed -= HandleRevealed;
        }
    }

    private void HandleStageChanged(ObjectiveStage stage)
    {
        ApplyPowerLook();
    }

    // power is on between charging the device and pulling it back down
    private static bool IsPowerOn()
    {
        return NightObjective.HasCompleted(ObjectiveStage.TurnOnPower)
            && !NightObjective.HasCompleted(ObjectiveStage.TurnOffPower);
    }

    private void ApplyPowerLook()
    {
        if (roomVolume == null || poweredRoomProfile == null) return;
        roomVolume.sharedProfile = IsPowerOn() ? poweredRoomProfile : unpoweredRoomProfile;
    }

    private void HandleJumpscared()
    {
        // snap straight to full danger, no blending: the scare must hit on the same frame
        dangerVolume.weight = 1f;
    }

    private void HandleAngerChanged(int anger, int maxAnger)
    {
        angerLevel = maxAnger > 0 ? Mathf.Clamp01((float)anger / maxAnger) : 0f;
    }

    private void HandleChaseStarted()
    {
        chasing = true;
    }

    private void HandleLightsOut()
    {
        pulse = Mathf.Max(pulse, lightsOutPulse);
    }

    private void HandleRevealed()
    {
        pulse = Mathf.Max(pulse, revealPulse);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        pulse = Mathf.Max(0f, pulse - pulseDecay * dt);

        float target = TargetTension();
        float speed = target > dangerVolume.weight ? riseSpeed : fallSpeed;
        dangerVolume.weight = Mathf.MoveTowards(dangerVolume.weight, target, speed * dt);
    }

    private float TargetTension()
    {
        bool anyActive = false;
        foreach (AnimatronicBase a in animatronics)
        {
            if (a == null) continue;
            if (a.HasJumpscared) return 1f;
            if (a.IsActive) anyActive = true;
        }

        // KeyKey's chase / anger only count while it is still active (cleared again after a reset)
        bool keyKeyActive = false;
        foreach (KeyKeyAnimatronic k in keyKeys)
        {
            if (k != null && k.IsActive) keyKeyActive = true;
        }
        if (!keyKeyActive)
        {
            chasing = false;
            angerLevel = 0f;
        }

        float target = pulse;
        if (anyActive) target = Mathf.Max(target, activeTension);
        target = Mathf.Max(target, angerLevel * angerTension);
        if (chasing) target = Mathf.Max(target, chaseTension);
        return target;
    }

    private static void EnableCameraPostProcessing()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        if (data != null) data.renderPostProcessing = true;
    }
}
