using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// summary
// A door that takes the player to another scene (for example Hallway -> StoreRoom).
// Put it on any object with a Collider (a cube is fine). Type the target scene name in Target Scene.
//
// How it works:
// - Look at the door and HOLD Interact (left click) until the hold ring is full -> the target scene loads.
// - If the door is LOCKED, holding does nothing except fire LockedAttempt and show the Locked prompt.
//
// Lock Mode:
// - ByObjective (default): the door follows the night's mission (NightObjective).
//     Open From Stage  = the door unlocks when the player reaches this step.
//     Lock Again       = ticked -> it locks again from Lock From Stage.
//     Example: Kitchen door  Open From = Cook  (unlocks after the food is picked up in the Freezer).
//     Start Locked is NOT used here (it unticks itself): to lock a door at the start, set Open From Stage
//     to a later step. Open From = GoToStoreRoom means "always open".
// - Manual: only Start Locked and Lock() / Unlock() / SetLocked() decide.
//
// Prompt: while the player looks at the door the shared HintText shows "Hold to enter",
// or "Locked" + the reason ("Turn on the power first", taken from Open From Stage, or Locked Reason if filled).
// Holding Interact on a locked door fires LockedAttempt (for a rattle sound) and flashes the prompt.
//
// Complete Stage On Open: ticked -> walking through this door finishes that step
// (for example the StoreRoom exit door finishes Exit).
//
// Sound / UI do not live here: they listen to the events (Opened, LockedAttempt, LockStateChanged).
public class SceneDoor : MonoBehaviour
{
    public enum LockMode { ByObjective, Manual }

    [Header("Target")]
    [Tooltip("Exact scene name to load, e.g. StoreRoom, FreezerRoom, Kitchen, Hallway.")]
    [SerializeField] private string targetScene;

    [Header("Lock")]
    [SerializeField] private LockMode lockMode = LockMode.ByObjective;

    [Tooltip("ByObjective: the door is LOCKED until the player reaches this step. GoToStoreRoom = always open.\n" +
             "Example: Kitchen door = GetFood (opens once the power is on).")]
    [SerializeField] private ObjectiveStage openFromStage = ObjectiveStage.GoToStoreRoom;

    [Tooltip("ByObjective: lock the door again later (for example so the player cannot leave the Kitchen before cooking).")]
    [SerializeField] private bool lockAgain = false;
    [SerializeField] private ObjectiveStage lockFromStage = ObjectiveStage.Done;

    [Tooltip("Manual mode only: locked when the scene starts. In ByObjective mode use Open From Stage instead.")]
    [SerializeField] private bool startLocked = false;

    [Tooltip("Lock this door for the rest of the night once the player has left the Target Scene.\n" +
             "Example: Hallway -> FreezerRoom door, so the freezer can only be visited once a night. Unlocks again next night.")]
    [SerializeField] private bool lockAfterLeft = false;
    [SerializeField] private string leftReason = "Already been here tonight";

    [Header("Objective")]
    [SerializeField] private bool completeStageOnOpen = false;
    [SerializeField] private ObjectiveStage stageToComplete = ObjectiveStage.Exit;

    [Header("Input")]
    [SerializeField] private InputActionAsset inputActions;     // the same asset the Player uses (PlayerInputActions)
    [SerializeField] private float interactDistance = 4.5f;

    [Header("Hold To Open")]
    [Tooltip("The same ring Image the Player uses for holding food. Empty = found automatically.")]
    [SerializeField] private Image holdRing;
    [Tooltip("Seconds to hold Interact before the scene loads. 0 = load on press.")]
    [SerializeField] private float holdToOpenSeconds = 0.6f;

    [Header("Prompt (optional)")]
    [Tooltip("TextMeshPro text on the PlayerUI canvas. Shown only while the player looks at the door.")]
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private string openPrompt = "Hold to enter";
    [SerializeField] private string lockedPrompt = "Locked";
    [Tooltip("Second line under \"Locked\". Empty = automatic from Open From Stage (e.g. \"Turn on the power first\").")]
    [SerializeField] private string lockedReason = "";
    [Tooltip("How long the prompt flashes red after trying to open a locked door.")]
    [SerializeField] private float lockedFlashSeconds = 0.4f;
    [SerializeField] private Color lockedFlashColor = new Color(1f, 0.3f, 0.3f);

    [Tooltip("Print open / locked to the Console.")]
    [SerializeField] private bool showDebugLog = true;

    public bool IsLocked { get; private set; }
    public string TargetScene => targetScene;

    public event Action<bool> LockStateChanged;   // true = locked, false = unlocked
    public event Action LockedAttempt;            // the player tried to open it while locked (play a rattle sound)
    public event Action Opened;                   // the scene is about to load (play an open sound)

    private InputAction interactAction;
    private Camera playerCamera;
    private float holdTimer;
    private bool ringInUse;
    private bool lockedAttemptSent;               // only send LockedAttempt once per press
    private bool isOpening;
    private bool promptShown;                     // true while THIS door is showing the shared prompt text
    private float flashTimer;
    private Color promptBaseColor = Color.white;
    private ISceneDoorRequirement[] requirements; // extra conditions on this object (e.g. FullBagDoorRequirement)
    private ISceneDoorOpenOverride openOverride;  // replaces loading the scene (e.g. ClockOutDoor)
    private string blockReason;                   // reason from the first unmet requirement, null = all met
    private AnimatronicDoor animatronicDoor;      // same door can also be an AnimatronicDoor (Bearly pushes it)
    private bool waitForRelease;                  // after an animatronic push, the player must let go before entering

    private void OnValidate()
    {
        // Start Locked does nothing in ByObjective mode, untick it so the Inspector does not lie
        if (lockMode == LockMode.ByObjective && startLocked) startLocked = false;

        if (lockAgain && !NightObjective.IsBefore(openFromStage, lockFromStage) && openFromStage != ObjectiveStage.Done)
            lockFromStage = NightObjective.Next(openFromStage);
    }

    private void Awake()
    {
        IsLocked = lockMode == LockMode.ByObjective ? !ShouldBeOpen(NightObjective.Stage) : startLocked;
        if (LockedBecauseLeft || ClosedTonight) IsLocked = true;
        requirements = GetComponents<ISceneDoorRequirement>();
        openOverride = GetComponent<ISceneDoorOpenOverride>();
        animatronicDoor = GetComponentInParent<AnimatronicDoor>();
        if (animatronicDoor == null) animatronicDoor = GetComponentInChildren<AnimatronicDoor>();

        if (inputActions != null) interactAction = inputActions.FindAction("Player/Interact", true);
        else Debug.LogError(name + ": Input Actions is not assigned. Assign Assets/Scripts/Player/PlayerInputActions.", this);

        if (string.IsNullOrEmpty(targetScene))
            Debug.LogError(name + ": Target Scene is empty, this door goes nowhere.", this);
    }

    private void Start()
    {
        playerCamera = Camera.main;

        if (holdRing == null)
        {
            PlayerCameraPointerScript pointer = FindAnyObjectByType<PlayerCameraPointerScript>();
            if (pointer != null) holdRing = pointer.holdRing;
        }

        // no prompt assigned: use the shared HintText on PlayerUI
        if (promptText == null)
        {
            foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name == "HintText") { promptText = t; break; }
            }
        }

        // the HintText may be left switched on in the scene: hide it until a door (or device) shows it
        if (promptText != null)
        {
            promptBaseColor = promptText.color;
            promptText.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        interactAction?.Enable();
        if (lockMode == LockMode.ByObjective)
        {
            NightObjective.StageChanged += HandleStageChanged;
            HandleStageChanged(NightObjective.Stage);
        }
    }

    private void OnDisable()
    {
        NightObjective.StageChanged -= HandleStageChanged;
        ResetHold();
    }

    private void Update()
    {
        if (isOpening) return;

        // this door is also an AnimatronicDoor: then holding Interact may mean "hold the door shut" instead of
        // "go through it". Step aside while the AnimatronicDoor owns the hold:
        // - an animatronic is pushing it right now
        // - Hold Shut While Locked is ticked and this door is still locked (e.g. StoreRoom before the power is 100%)
        // If the player is still pressing when it hands the hold back, they must let go once before entering.
        bool pressed = interactAction != null && interactAction.IsPressed();
        if (animatronicDoor != null && animatronicDoor.enabled && animatronicDoor.OwnsHold)
        {
            SetPromptVisible(false);
            ResetHold();
            if (pressed) waitForRelease = true;
            return;
        }
        if (waitForRelease)
        {
            if (pressed) return;
            waitForRelease = false;
        }

        bool looking = IsPlayerLookingAtDoor();
        SetPromptVisible(looking);

        // only check the requirements while the player looks at the door
        string reason = looking && !IsLocked ? FindBlockReason() : null;
        if (reason != blockReason)
        {
            blockReason = reason;
            UpdatePromptText();
        }

        UpdateFlash();

        bool pressing = looking && interactAction != null && interactAction.IsPressed();
        if (!pressing)
        {
            ResetHold();
            lockedAttemptSent = false;
            return;
        }

        if (IsLocked || blockReason != null)
        {
            if (!lockedAttemptSent)
            {
                lockedAttemptSent = true;
                if (showDebugLog) Debug.Log("[" + name + "] is locked");
                flashTimer = lockedFlashSeconds;
                LockedAttempt?.Invoke();
            }
            return;
        }

        holdTimer += Time.deltaTime;
        float progress = holdToOpenSeconds > 0f ? Mathf.Clamp01(holdTimer / holdToOpenSeconds) : 1f;
        SetRing(progress);

        if (progress >= 1f) Open();
    }

    // ---------- lock ----------

    // true when Lock After Left is ticked and the player already walked out of the target room tonight
    private bool LockedBecauseLeft
    {
        get { return lockAfterLeft && SceneTravel.HasLeft(targetScene); }
    }

    // true when this door leads to the FreezerRoom on a night whose menu needs nothing from it (e.g. Night 1)
    private bool ClosedTonight
    {
        get { return FreezerNightGate.IsClosedTonight(targetScene); }
    }

    private bool ShouldBeOpen(ObjectiveStage stage)
    {
        if (NightObjective.IsBefore(stage, openFromStage)) return false;
        if (lockAgain && !NightObjective.IsBefore(stage, lockFromStage)) return false;
        return true;
    }

    private void HandleStageChanged(ObjectiveStage stage)
    {
        SetLocked(!ShouldBeOpen(stage) || LockedBecauseLeft || ClosedTonight);
    }

    public void Lock() => SetLocked(true);
    public void Unlock() => SetLocked(LockedBecauseLeft || ClosedTonight);   // a room already left / closed tonight stays locked

    public void SetLocked(bool locked)
    {
        if (IsLocked == locked) return;
        IsLocked = locked;
        ResetHold();
        UpdatePromptText();

        if (showDebugLog) Debug.Log("[" + name + "] " + (locked ? "locked" : "unlocked"));
        LockStateChanged?.Invoke(locked);
    }

    // ---------- open ----------

    // Loads the target scene. Public so a cutscene / trigger can also use it.
    public void Open()
    {
        if (isOpening || IsLocked || FindBlockReason() != null) return;

        ResetHold();

        // e.g. ClockOutDoor at the Exit step: clock out instead of walking through
        if (openOverride != null && openOverride.TryOpen())
        {
            isOpening = true;
            SetPromptVisible(false);
            if (showDebugLog) Debug.Log("[" + name + "] open handled by " + openOverride.GetType().Name);
            Opened?.Invoke();
            return;
        }

        if (!SceneTravel.Go(targetScene)) return;

        isOpening = true;
        SetPromptVisible(false);

        if (showDebugLog) Debug.Log("[" + name + "] going to " + targetScene);
        Opened?.Invoke();
        if (completeStageOnOpen) NightObjective.Complete(stageToComplete);
    }

    // ---------- prompt ----------

    // Several doors can share one prompt text, so a door only hides the text if it was the one showing it.
    private void SetPromptVisible(bool visible)
    {
        if (promptText == null || promptShown == visible) return;
        promptShown = visible;
        promptText.gameObject.SetActive(visible);
        if (visible) UpdatePromptText();
        else
        {
            flashTimer = 0f;
            promptText.color = promptBaseColor;
        }
    }

    private void UpdatePromptText()
    {
        if (promptText == null || !promptShown) return;
        if (!IsLocked && blockReason == null)
        {
            string overridePrompt = openOverride != null ? openOverride.OpenPrompt : null;
            promptText.text = string.IsNullOrEmpty(overridePrompt) ? openPrompt : overridePrompt;
            return;
        }

        string reason = IsLocked ? GetLockedReason() : blockReason;
        promptText.text = string.IsNullOrEmpty(reason) ? lockedPrompt : lockedPrompt + "\n<size=70%>" + reason + "</size>";
    }

    // the reason of the first requirement that is not met, or null if the door may open
    private string FindBlockReason()
    {
        if (requirements == null) return null;
        foreach (ISceneDoorRequirement r in requirements)
        {
            string reason = r.BlockReason;
            if (!string.IsNullOrEmpty(reason)) return reason;
        }
        return null;
    }

    private string GetLockedReason()
    {
        if (ClosedTonight) return FreezerNightGate.ClosedReason;
        if (LockedBecauseLeft) return leftReason;
        if (!string.IsNullOrEmpty(lockedReason)) return lockedReason;
        if (lockMode != LockMode.ByObjective) return "";

        // locked again later (lockAgain) has no "do this first" reason
        if (NightObjective.HasReached(openFromStage)) return "";
        return NightObjective.RequirementFor(openFromStage);
    }

    // the prompt turns red for a moment after trying a locked door, then fades back
    private void UpdateFlash()
    {
        if (promptText == null || !promptShown || flashTimer <= 0f) return;

        flashTimer -= Time.deltaTime;
        float t = lockedFlashSeconds > 0f ? Mathf.Clamp01(flashTimer / lockedFlashSeconds) : 0f;
        promptText.color = Color.Lerp(promptBaseColor, lockedFlashColor, t);
    }

    // ---------- shared hold ring ----------
    // Only clear the ring if this door filled it, so it does not wipe the ring used by food / other doors.

    private void SetRing(float amount)
    {
        ringInUse = true;
        if (holdRing != null) holdRing.fillAmount = amount;
    }

    private void ResetHold()
    {
        holdTimer = 0f;
        if (!ringInUse) return;
        ringInUse = false;
        if (holdRing != null) holdRing.fillAmount = 0f;
    }

    private bool IsPlayerLookingAtDoor()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return false;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore)) return false;
        return hit.transform.IsChildOf(transform);
    }
}
