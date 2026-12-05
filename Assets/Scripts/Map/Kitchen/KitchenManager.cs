using System;
using UnityEngine;

// summary
// Everything that belongs ONLY to the Kitchen (the shared GameManager prefab stays in the scene too).
//
// The Kitchen's task is to survive until 6:00 AM:
// - The door back to the Hallway stays LOCKED until the night clock reaches 6:00 AM
//   (the door must use Lock Mode = Manual + Start Locked, so the objective does not open it early,
//    e.g. when KeyKey's order finishes the Cook step before 6 AM).
// - At 6:00 AM (NightManager.NightCompleted) the door unlocks and the mission moves to TurnOffPower:
//   the player goes back to the StoreRoom, turns the power off (Bearly attacks there), then clocks out in the Hallway.
// - Coming back into the Kitchen after 6 AM: the door is open right away.
//
// Put it on an empty "KitchenManager" object in the Kitchen. Night Manager / Exit Door are found automatically if left empty.
public class KitchenManager : MonoBehaviour
{
    [Header("References (empty = found automatically)")]
    [SerializeField] private NightManager nightManager;

    [Tooltip("The door to the Hallway. Empty = the SceneDoor whose Target Scene is Exit Scene.")]
    [SerializeField] private SceneDoor exitDoor;
    [SerializeField] private string exitScene = "Hallway";

    [SerializeField] private bool showDebugLog = true;

    public bool IsShiftOver { get; private set; }

    public event Action ShiftOver;   // 6 AM reached, the player can leave

    private void Awake()
    {
        if (nightManager == null) nightManager = FindAnyObjectByType<NightManager>();
        if (nightManager == null) Debug.LogError(name + ": no NightManager in the scene, the exit door never opens.", this);

        if (exitDoor == null)
        {
            foreach (SceneDoor door in FindObjectsByType<SceneDoor>(FindObjectsSortMode.None))
            {
                if (door.TargetScene == exitScene) { exitDoor = door; break; }
            }
        }
        if (exitDoor == null) Debug.LogError(name + ": no door to " + exitScene + " found.", this);
    }

    private void OnEnable()
    {
        if (nightManager != null) nightManager.NightCompleted += HandleNightCompleted;
    }

    private void OnDisable()
    {
        if (nightManager != null) nightManager.NightCompleted -= HandleNightCompleted;
    }

    private void Start()
    {
        if (NightClock.IsOver) HandleNightCompleted();     // came back after 6 AM
        else if (exitDoor != null) exitDoor.Lock();
    }

    private void HandleNightCompleted()
    {
        if (IsShiftOver) return;
        IsShiftOver = true;

        if (exitDoor != null) exitDoor.Unlock();

        // surviving until 6 AM is the Kitchen's task: next is "go back to the store room and turn off the power"
        if (NightObjective.IsBefore(NightObjective.Stage, ObjectiveStage.TurnOffPower))
            NightObjective.ForceStage(ObjectiveStage.TurnOffPower);

        if (showDebugLog) Debug.Log("[Kitchen] 6:00 AM, the door to " + exitScene + " is open");
        ShiftOver?.Invoke();
    }
}
