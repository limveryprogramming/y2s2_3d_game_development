using System;
using UnityEngine;

// summary
// Everything that belongs ONLY to the StoreRoom. The shared GameManager prefab (NightManager,
// AnimatronicLevelManager) stays in the scene too: it sets Bearly's level and handles the jumpscare / fail.
// The clock does not run here (it stays at 11:00 PM until the Kitchen), that is NightClock's job, not this one.
//
// The StoreRoom is visited twice a night:
//
// A. Start of the night - Turn ON the power (Bearly attacks while it charges, if Attack While Turning On)
//    1. Walking in finishes "Go to the store room"   (GoToStoreRoom -> TurnOnPower).
//    2. The exit door stays locked; holding it only closes it. Bearly may attack (clock still 11 PM).
//    3. The device reaches 100%                        (TurnOnPower -> GetFood) -> the room is safe:
//       every animatronic stops and goes home, the exit door unlocks.
//
// B. After 6 AM - Turn OFF the power (Attack Stage, Bearly attacks here)
//    1. The Kitchen moves the mission to TurnOffPower at 6 AM. Entering the StoreRoom then:
//       the device starts full and in Turn Off mode, the animatronics are allowed to attack
//       (NightManager overtime, because the clock is already over), the exit door is locked.
//    2. The device reaches 0%                          (TurnOffPower -> Exit) -> the room is safe again:
//       every animatronic stops and goes back to its rest point, the door is unlocked and pushes end.
//    Bearly's level for the night still comes from AnimatronicLevelManager (level 0 = he is not there).
//
// Coming back later the same night shows the device in the right state (full / off) without firing events again.
//
// Put it on an empty "StoreRoomManager" object in the StoreRoom. Device left empty = EVERY ElectricDevice in the
// scene counts (the first one to reach 100% / 0% finishes the step).
public class StoreRoomManager : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [SerializeField] private ElectricDevice device;
    [SerializeField] private NightManager nightManager;

    [Header("Objective")]
    [Tooltip("Entering the StoreRoom finishes Go To Store Room.")]
    [SerializeField] private bool completeGoToStoreRoomOnEnter = true;

    [Header("Attacks")]
    [Tooltip("The only step in which the animatronics in the StoreRoom may attack. Every other step the room is safe.")]
    [SerializeField] private ObjectiveStage attackStage = ObjectiveStage.TurnOffPower;

    [Tooltip("Also let the animatronics attack while the power is being turned ON (0% -> 100%). " +
             "The room becomes safe when it reaches 100%.")]
    [SerializeField] private bool attackWhileTurningOn = true;

    [Tooltip("When the room becomes safe, also put every animatronic back at its rest point (cancels an attack in progress).")]
    [SerializeField] private bool sendAnimatronicsHome = true;

    [Tooltip("Doors locked while the power has to be turned on / off, unlocked after. " +
             "Empty = every SceneDoor in the StoreRoom.")]
    [SerializeField] private SceneDoor[] exitDoors;

    [Header("Testing")]
    [Tooltip("Editor only: pressing Play straight in the StoreRoom jumps to the Turn Off Power step (device full, attacks on). " +
             "Set AnimatronicLevelManager > Test Night to a night where Bearly has a level (Night 3+).")]
    [SerializeField] private bool editorTestTurnOff = false;

    [SerializeField] private bool showDebugLog = true;

    public bool IsSafe { get; private set; }

    public event Action PowerRestored;      // the device just reached 100% this visit
    public event Action PowerTurnedOff;     // the device just reached 0% this visit
    public event Action RoomSafe;           // the animatronics just stopped after an attack step

    private AnimatronicDice[] dice;
    private AnimatronicBase[] bodies;
    private ElectricDevice[] devices;   // every device that counts (any one of them finishing is enough)
    private bool applied;               // ApplyStage ran at least once

    private void Awake()
    {
        // Device assigned -> only that one counts. Empty -> every ElectricDevice in the scene counts.
        devices = device != null
            ? new[] { device }
            : FindObjectsByType<ElectricDevice>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (devices.Length == 0) Debug.LogError(name + ": no ElectricDevice in the scene, the power can never be turned on.", this);

        if (exitDoors == null || exitDoors.Length == 0)
            exitDoors = FindObjectsByType<SceneDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (nightManager == null) nightManager = FindAnyObjectByType<NightManager>();

        if (editorTestTurnOff && Application.isEditor && NightObjective.IsBefore(NightObjective.Stage, ObjectiveStage.TurnOffPower))
        {
            Debug.Log("[StoreRoom] Editor Test Turn Off: jumping to TurnOffPower");
            NightObjective.ForceStage(ObjectiveStage.TurnOffPower);
        }

        dice = FindObjectsByType<AnimatronicDice>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bodies = FindObjectsByType<AnimatronicBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // after 6 AM the NightManager would stop every animatronic; in the attack step this room keeps them working.
        // Must happen in Awake, before NightManager.Start.
        if (NightObjective.Stage == attackStage && nightManager != null) nightManager.RequestOvertime();
    }

    private void OnEnable()
    {
        NightObjective.StageChanged += ApplyStage;
        foreach (ElectricDevice d in devices)
        {
            if (d == null) continue;
            d.FullyCharged += HandleFullyCharged;
            d.FullyOff += HandleFullyOff;
        }
    }

    private void OnDisable()
    {
        NightObjective.StageChanged -= ApplyStage;
        foreach (ElectricDevice d in devices)
        {
            if (d == null) continue;
            d.FullyCharged -= HandleFullyCharged;
            d.FullyOff -= HandleFullyOff;
        }
    }

    private void Start()
    {
        if (completeGoToStoreRoomOnEnter) NightObjective.Complete(ObjectiveStage.GoToStoreRoom);

        // show the device the way the night left it (no events)
        foreach (ElectricDevice d in devices)
        {
            if (d == null) continue;

            if (NightObjective.HasCompleted(ObjectiveStage.TurnOffPower)) d.SetAlreadyOff();
            else if (NightObjective.Stage == ObjectiveStage.TurnOffPower) d.BeginTurnOff();
            else if (NightObjective.HasCompleted(ObjectiveStage.TurnOnPower)) d.SetAlreadyCharged();
        }

        ApplyStage(NightObjective.Stage);
    }

    // runs after NightManager.Update, so nothing can switch the attacks back on
    private void LateUpdate()
    {
        if (IsSafe) BlockAttacks();
    }

    // ---------- power ----------

    private void HandleFullyCharged()
    {
        Log("power is 100%");
        NightObjective.Complete(ObjectiveStage.TurnOnPower);   // -> GetFood -> ApplyStage unlocks the door
        PowerRestored?.Invoke();
    }

    private void HandleFullyOff()
    {
        Log("power is 0%");
        NightObjective.Complete(ObjectiveStage.TurnOffPower);  // -> Exit -> ApplyStage makes the room safe
        PowerTurnedOff?.Invoke();
    }

    // ---------- room state ----------

    private void ApplyStage(ObjectiveStage stage)
    {
        bool danger = stage == attackStage || (attackWhileTurningOn && stage == ObjectiveStage.TurnOnPower);
        bool powerStep = stage == ObjectiveStage.TurnOnPower || stage == ObjectiveStage.TurnOffPower;
        bool wasDanger = applied && !IsSafe;
        applied = true;

        // exit: locked while the power has to be turned on / off (holding it then only closes it)
        foreach (SceneDoor door in exitDoors)
        {
            if (door == null) continue;
            if (powerStep) door.Lock();
            else door.Unlock();
        }

        if (danger)
        {
            IsSafe = false;
            Log("attack step (" + stage + "): the animatronics can attack, turn the power off to get out");
            return;
        }

        IsSafe = true;
        BlockAttacks();

        // nobody pushes the doors any more (also catches an animatronic that was hidden mid-push)
        foreach (AnimatronicDoor pushed in FindObjectsByType<AnimatronicDoor>(FindObjectsSortMode.None))
        {
            if (pushed.IsBeingPushed) pushed.EndPush();
        }

        if (!wasDanger)
        {
            Log("safe (" + stage + ")" + (powerStep ? ", exit locked until the power is on" : ", exit open"));
            return;
        }

        // the attack step just ended (power turned off)
        if (nightManager != null) nightManager.EndOvertime();

        if (sendAnimatronicsHome)
        {
            foreach (AnimatronicBase body in bodies)
            {
                if (body != null && body.gameObject.activeInHierarchy && !body.HasJumpscared) body.ResetAnimatronic();
            }
        }

        Log("room is safe again (" + stage + "): animatronics stopped, exit unlocked");
        RoomSafe?.Invoke();
    }

    private void BlockAttacks()
    {
        foreach (AnimatronicDice d in dice)
        {
            if (d != null && d.AttackAllowed) d.SetAttackAllowed(false);
        }
    }

    private void Log(string message)
    {
        if (showDebugLog) Debug.Log("[StoreRoom] " + message);
    }
}
