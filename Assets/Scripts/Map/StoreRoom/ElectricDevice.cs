using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// summary
// The electric device (power switch) in the Store Room. The player has to charge it for 60 seconds.
//
// How it works:
// 1. Look at the device and HOLD Interact (left click). The hold ring fills up (Hold To Start Seconds).
// 2. Ring full -> charging starts. Keep holding and looking at the device to keep charging.
//    The full ring stays on screen the whole time the player keeps pulling (also after fully charged),
//    and only disappears when the player lets go, looks away or walks out of range.
// 3. Let go or look away (for example to go and close the door when Bearly comes)
//    -> charging stops and the charge slowly goes back down (Decay Percent Per Second, 0.4% by default).
//    Coming back means filling the hold ring again before charging continues.
// 4. Charge reaches Charge Seconds (60) -> fully charged. It stays charged and cannot be used anymore.
// The lever (Lever Animator) follows the charge: it is pulled down as the charge goes up,
// and plays back up as the charge decays.
//
// Turn Off mode (end of the night, NightObjective TurnOffPower, started by StoreRoomManager with BeginTurnOff()):
// 5. The device starts full. Hold Interact the same way (ring first), and the charge goes DOWN (Turn Off Seconds).
//    The lever goes back up with it.
// 6. Let go / look away -> the charge slowly climbs back up (Recover Percent Per Second),
//    so the player must choose between pulling the lever and holding the door against Bearly.
// 7. Charge reaches 0% -> FullyOff fires once. It stays off and cannot be used anymore.
// The charge is shown as a number (for example "42%") ONLY while the player is looking at the device.
// Look away -> the number hides. Look back -> it shows again.
//
// Other scripts (UI, sound, lights, game manager) listen to the events, the device does not know about them.
public class ElectricDevice : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionAsset inputActions;     // the same asset the Player uses
    [SerializeField] private float interactDistance = 4.5f;       // how close the player must be to use the device

    [Header("Hold To Start")]
    [Tooltip("The same ring Image the Player uses for holding food (PlayerUI > HoldRing). Empty = found automatically.")]
    [SerializeField] private Image holdRing;
    [Tooltip("How many seconds the player must hold Interact before charging starts.")]
    [SerializeField] private float holdToStartSeconds = 1f;

    [Header("Charge")]
    [Tooltip("How many seconds of charging are needed to fully charge the device.")]
    [SerializeField] private float chargeSeconds = 40f;
    [Tooltip("How many PERCENT of the full charge are lost every second while nobody is charging (0.4 = 0.4% per second).")]
    [SerializeField] private float decayPercentPerSecond = 0.4f;

    [Header("Turn Off (end of the night)")]
    [Tooltip("How many seconds of pulling are needed to bring the power from 100% down to 0%.")]
    [SerializeField] private float turnOffSeconds = 40f;
    [Tooltip("How many PERCENT the charge climbs back up every second while nobody is pulling (1 = 1% per second).")]
    [SerializeField] private float recoverPercentPerSecond = 1f;

    [Header("Charge Display")]
    [Tooltip("TextMeshPro text on the PlayerUI canvas. Shows the charge (\"42%\") only while the player looks at the device.")]
    [SerializeField] private TMP_Text percentText;
    [SerializeField] private string percentFormat = "{0}%";

    [Header("Lever Animation")]
    [Tooltip("Animator on the lever (Tools > Store Room > Setup Lever Animator). The handle follows the charge: " +
             "0% = up, 100% = pulled down, and it swings back up while the charge decays. Empty = no animation.")]
    [SerializeField] private Animator leverAnimator;

    [Tooltip("Print start / stop / charged to the Console.")]
    [SerializeField] private bool showDebugLog = true;

    // the one state in LeverAnimController (the setup tool uses this name too)
    public const string LeverStateName = "LeverPull";
    private static readonly int LeverStateHash = Animator.StringToHash(LeverStateName);

    public float Charge { get; private set; }                   // seconds charged so far
    public float ChargePercent { get { return chargeSeconds > 0f ? Charge / chargeSeconds : 1f; } }  // 0..1
    public bool IsCharging { get; private set; }               // the player is pulling the lever (also in Turn Off mode)
    public bool IsFullyCharged { get; private set; }
    public bool IsTurningOff { get; private set; }             // Turn Off mode: pulling lowers the charge
    public bool IsFullyOff { get; private set; }               // Turn Off mode finished (0%)

    public event Action<float> ChargeChanged;       // 0..1, every frame the charge changes
    public event Action<bool> ChargingStateChanged; // true = started charging, false = stopped
    public event Action FullyCharged;
    public event Action FullyOff;                   // Turn Off mode reached 0%

    private InputAction interactAction;
    private Camera playerCamera;
    private float holdTimer;
    private bool ringInUse;     // true while this device is the one drawing the ring
    private bool percentShown;  // true while this device is the one showing the percent text

    private void Awake()
    {
        if (inputActions != null) interactAction = inputActions.FindAction("Player/Interact", true);
        else Debug.LogError(name + ": Input Actions is not assigned, the player cannot use the electric device. "
            + "Assign Assets/Scripts/Player/PlayerInputActions (the same one the door uses).", this);

        WarnIfNotLeftClick();
    }

    // The project has two input assets. Only PlayerInputActions has Interact on the left mouse button
    // (InputSystem_Actions uses the E key), so warn if the wrong one was assigned.
    private void WarnIfNotLeftClick()
    {
        if (interactAction == null) return;

        foreach (InputBinding binding in interactAction.bindings)
        {
            if (binding.effectivePath == "<Mouse>/leftButton") return;
        }

        Debug.LogWarning(name + ": Interact in '" + inputActions.name + "' is not on the left mouse button ("
            + interactAction.GetBindingDisplayString() + "). Assign Assets/Scripts/Player/PlayerInputActions instead.", this);
    }

    private void Start()
    {
        playerCamera = Camera.main;

        // if no ring is assigned in the Inspector, borrow the Player's food hold ring
        if (holdRing == null)
        {
            PlayerCameraPointerScript pointer = FindAnyObjectByType<PlayerCameraPointerScript>();
            if (pointer != null) holdRing = pointer.holdRing;
            if (holdRing == null) Debug.LogWarning(name + ": no Hold Ring found, the device still works but no ring is shown.", this);
        }

        if (percentText == null)
            Debug.LogWarning(name + ": Percent Text is not assigned, the charge number will not be shown.", this);

        // hidden until a device is looked at (it may be left switched on in the scene)
        if (percentText != null) percentText.gameObject.SetActive(false);

        UpdateLever();
    }

    private void OnEnable()
    {
        interactAction?.Enable();
    }

    private void Update()
    {
        bool looking = IsPlayerLookingAtDevice();
        SetPercentVisible(looking);

        bool holding = looking && interactAction != null && interactAction.IsPressed();

        // cheat: one click turns the power fully on / off
        if (holding && CheatMode.InstantPower) CheatFinish();

        if (IsTurningOff)
        {
            UpdateTurnOff(holding);
            return;
        }

        if (IsFullyCharged)
        {
            // the full ring stays until the player lets go / looks away / walks out of range
            if (!holding) ClearRing();
            return;
        }

        if (!holding)
        {
            StopUsing();
            Decay();
            return;
        }

        if (!IsCharging) UpdateHoldToStart();
        else UpdateCharging();
    }

    // step 1: fill the hold ring, charging starts when it is full
    private void UpdateHoldToStart()
    {
        holdTimer += Time.deltaTime;
        float progress = holdToStartSeconds > 0f ? Mathf.Clamp01(holdTimer / holdToStartSeconds) : 1f;
        SetRing(progress);

        if (progress >= 1f) SetCharging(true);
    }

    // step 2: add charge while the player keeps holding
    private void UpdateCharging()
    {
        SetRing(1f);    // keep the full ring while pulling, it only goes away when the player leaves (StopUsing)
        SetCharge(Charge + Time.deltaTime);

        if (Charge >= chargeSeconds) Complete();
    }

    // ---------- Turn Off mode ----------

    private void UpdateTurnOff(bool holding)
    {
        if (IsFullyOff)
        {
            if (!holding) ClearRing();
            return;
        }

        if (!holding)
        {
            StopUsing();
            // nobody is pulling: the power slowly comes back
            if (recoverPercentPerSecond > 0f && Charge < chargeSeconds)
                SetCharge(Charge + chargeSeconds * (recoverPercentPerSecond / 100f) * Time.deltaTime);
            return;
        }

        if (!IsCharging)
        {
            UpdateHoldToStart();
            return;
        }

        SetRing(1f);
        float speed = turnOffSeconds > 0f ? chargeSeconds / turnOffSeconds : float.MaxValue;
        SetCharge(Charge - speed * Time.deltaTime);

        if (Charge <= 0f) CompleteTurnOff();
    }

    private void CompleteTurnOff()
    {
        SetCharge(0f);
        SetCharging(false);
        IsFullyOff = true;
        IsFullyCharged = false;

        if (showDebugLog) Debug.Log("[" + name + "] power is OFF");
        FullyOff?.Invoke();
    }

    // Start Turn Off mode: the device is full and pulling the lever brings it down to 0%.
    public void BeginTurnOff()
    {
        StopUsing();
        SetCharge(chargeSeconds);
        IsFullyCharged = true;
        IsFullyOff = false;
        IsTurningOff = true;
        if (showDebugLog) Debug.Log("[" + name + "] turn off mode: pull the lever down to 0%");
    }

    // Already turned off earlier this night (the scene was reloaded): show it empty WITHOUT firing FullyOff again
    public void SetAlreadyOff()
    {
        StopUsing();
        SetCharge(0f);
        IsFullyCharged = false;
        IsTurningOff = true;
        IsFullyOff = true;
    }

    // nobody is charging: the charge slowly goes back down
    private void Decay()
    {
        if (Charge <= 0f || decayPercentPerSecond <= 0f) return;
        SetCharge(Charge - chargeSeconds * (decayPercentPerSecond / 100f) * Time.deltaTime);
    }

    // the player let go or looked away: reset the hold ring and stop charging
    private void StopUsing()
    {
        holdTimer = 0f;
        SetCharging(false);
        ClearRing();
    }

    private void Complete()
    {
        SetCharge(chargeSeconds);
        SetCharging(false);
        IsFullyCharged = true;
        // the ring is NOT cleared here: Update clears it once the player lets go or leaves

        if (showDebugLog) Debug.Log("[" + name + "] fully charged!");
        FullyCharged?.Invoke();
    }

    // Already charged earlier this night (the scene was reloaded): show it full WITHOUT firing FullyCharged again
    public void SetAlreadyCharged()
    {
        if (IsTurningOff) return;   // the Turn Off step owns the charge now
        StopUsing();
        SetCharge(chargeSeconds);
        IsFullyCharged = true;
    }

    // Cheat mode: finish the current job right now (charge to 100%, or in Turn Off mode drain to 0%),
    // firing the same events as doing it by hand. Returns false if there was nothing left to do.
    public bool CheatFinish()
    {
        if (IsTurningOff)
        {
            if (IsFullyOff) return false;
            CompleteTurnOff();
            return true;
        }

        if (IsFullyCharged) return false;
        Complete();
        return true;
    }

    // Put the device back to empty (for example when the night restarts)
    public void ResetDevice()
    {
        IsFullyCharged = false;
        IsTurningOff = false;
        IsFullyOff = false;
        StopUsing();
        SetCharge(0f);
    }

    private void SetCharging(bool charging)
    {
        if (IsCharging == charging) return;
        IsCharging = charging;

        if (showDebugLog)
        {
            Debug.Log("[" + name + "] " + (charging ? "charging started" : "charging stopped")
                + " at " + Mathf.RoundToInt(ChargePercent * 100f) + "%");
        }
        ChargingStateChanged?.Invoke(charging);
    }

    private void SetCharge(float value)
    {
        float clamped = Mathf.Clamp(value, 0f, chargeSeconds);
        if (Mathf.Approximately(clamped, Charge)) return;

        Charge = clamped;
        UpdatePercentText();
        UpdateLever();
        ChargeChanged?.Invoke(ChargePercent);
    }

    // ---------- lever animation ----------
    // The LeverPull clip goes from lever up (start) to pulled down (end). Show the moment that matches the charge,
    // so the lever moves down while charging and back up (the clip in reverse) while the charge decays.
    private void UpdateLever()
    {
        if (leverAnimator == null || !leverAnimator.isActiveAndEnabled) return;
        leverAnimator.Play(LeverStateHash, 0, ChargePercent);
    }

    // ---------- charge number ----------

    // Several devices can share one percent text, so a device only hides (or writes) the text
    // while it is the one showing it. Otherwise the device the player is NOT looking at would hide it every frame.
    private void SetPercentVisible(bool visible)
    {
        if (percentText == null || percentShown == visible) return;
        percentShown = visible;
        percentText.gameObject.SetActive(visible);
        if (visible) UpdatePercentText();
    }

    private void UpdatePercentText()
    {
        if (percentText == null || !percentShown) return;
        percentText.text = string.Format(percentFormat, Mathf.FloorToInt(ChargePercent * 100f));
    }

    // ---------- shared hold ring ----------
    // Only clear the ring if this device was the one filling it,
    // so it does not wipe the ring while the player is holding food or closing the door.

    private void SetRing(float amount)
    {
        ringInUse = true;
        if (holdRing != null) holdRing.fillAmount = amount;
    }

    private void ClearRing()
    {
        if (!ringInUse) return;
        ringInUse = false;
        if (holdRing != null) holdRing.fillAmount = 0f;
    }

    // true if the center of the screen is pointing at this device (or one of its children) and it is close enough
    private bool IsPlayerLookingAtDevice()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return false;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore)) return false;
        return hit.transform.IsChildOf(transform);
    }
}
