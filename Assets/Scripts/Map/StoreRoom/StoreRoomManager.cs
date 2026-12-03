using System;
using UnityEngine;

// summary
// Everything that belongs ONLY to the StoreRoom. The shared GameManager prefab (NightManager,
// AnimatronicLevelManager) stays in the scene too: it sets Bearly's level and handles the jumpscare / fail.
// The clock does not run here (it stays at 11:00 PM until the Kitchen), that is NightClock's job, not this one.
//
// What it does:
// 1. Walking into the StoreRoom finishes "Go to the store room"  (GoToStoreRoom -> TurnOnPower).
// 2. The electric device reaches 100%                              (TurnOnPower   -> GetFood).
// 3. From then on the room is SAFE: every animatronic in this scene stops attacking and goes back
//    to its rest point, and the exit door(s) are unlocked (Exit Doors, empty = every SceneDoor here),
//    so the player can hold the door to go back to the Hallway. Before that, holding the door only closes it.
// 4. Coming back to the StoreRoom later this night: the device is shown full and the room is safe right away.
//
// Put it on an empty "StoreRoomManager" object in the StoreRoom. Device left empty = EVERY ElectricDevice in the
// scene counts (the first one to reach 100% turns the power on).
public class StoreRoomManager : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [SerializeField] private ElectricDevice device;

    [Header("Objective")]
    [Tooltip("Entering the StoreRoom finishes Go To Store Room.")]
    [SerializeField] private bool completeGoToStoreRoomOnEnter = true;

    [Header("Safe Room")]
    [Tooltip("From this step on the animatronics in the StoreRoom stop. GetFood = right after the power is 100%.")]
    [SerializeField] private ObjectiveStage safeFromStage = ObjectiveStage.GetFood;

    [Tooltip("Also put every animatronic back at its rest point (cancels an attack in progress).")]
    [SerializeField] private bool sendAnimatronicsHome = true;

    [Tooltip("Doors unlocked when the room becomes safe (power 100%), so the player can hold them to go to the Hallway. " +
             "Empty = every SceneDoor in the StoreRoom.")]
    [SerializeField] private SceneDoor[] exitDoors;

    [SerializeField] private bool showDebugLog = true;

    public bool IsSafe { get; private set; }

    public event Action PowerRestored;      // the device just reached 100% this visit
    public event Action RoomSafe;           // the animatronics just stopped

    private AnimatronicDice[] dice;
    private AnimatronicBase[] bodies;
    private ElectricDevice[] devices;   // every device that turns the power on (any one of them reaching 100% is enough)

    private void Awake()
    {
        // Device assigned -> only that one counts. Empty -> every ElectricDevice in the scene counts.
        devices = device != null
            ? new[] { device }
            : FindObjectsByType<ElectricDevice>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (devices.Length == 0) Debug.LogError(name + ": no ElectricDevice in the scene, the power can never be turned on.", this);

        if (exitDoors == null || exitDoors.Length == 0)
            exitDoors = FindObjectsByType<SceneDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        dice = FindObjectsByType<AnimatronicDice>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bodies = FindObjectsByType<AnimatronicBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        NightObjective.StageChanged += HandleStageChanged;
        foreach (ElectricDevice d in devices) if (d != null) d.FullyCharged += HandleFullyCharged;
    }

    private void OnDisable()
    {
        NightObjective.StageChanged -= HandleStageChanged;
        foreach (ElectricDevice d in devices) if (d != null) d.FullyCharged -= HandleFullyCharged;
    }

    private void Start()
    {
        if (completeGoToStoreRoomOnEnter) NightObjective.Complete(ObjectiveStage.GoToStoreRoom);

        // power was already turned on earlier this night (scene loaded again): show it full, no event
        if (NightObjective.HasCompleted(ObjectiveStage.TurnOnPower))
        {
            foreach (ElectricDevice d in devices) if (d != null) d.SetAlreadyCharged();
        }

        HandleStageChanged(NightObjective.Stage);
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
        NightObjective.Complete(ObjectiveStage.TurnOnPower);   // -> GetFood -> HandleStageChanged makes the room safe
        PowerRestored?.Invoke();
    }

    // ---------- safe room ----------

    private void HandleStageChanged(ObjectiveStage stage)
    {
        if (IsSafe || stage < safeFromStage) return;

        IsSafe = true;
        BlockAttacks();

        if (sendAnimatronicsHome)
        {
            foreach (AnimatronicBase body in bodies)
            {
                if (body != null && body.gameObject.activeInHierarchy && !body.HasJumpscared) body.ResetAnimatronic();
            }
        }

        // unlock the way out. The door is an AnimatronicDoor too (Hold Shut While Locked): once it is unlocked,
        // holding it no longer closes it, it fills the ring and goes to the Hallway.
        foreach (SceneDoor door in exitDoors)
        {
            if (door != null) door.Unlock();
        }

        // nobody pushes the doors any more (also catches an animatronic that was hidden mid-push)
        foreach (AnimatronicDoor pushed in FindObjectsByType<AnimatronicDoor>(FindObjectsSortMode.None))
        {
            if (pushed.IsBeingPushed) pushed.EndPush();
        }

        Log("room is safe (" + stage + "): animatronics stopped, exit unlocked, the player can go back to the Hallway");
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
