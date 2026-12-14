using System;
using UnityEngine;

// summary
// Everything that belongs ONLY to the Kitchen (the shared GameManager prefab stays in the scene too).
//
// The Kitchen's task: finish KeyKey's order. Finishing it ends the shift right away (the clock jumps to 6:00 AM).
// - Food from the FreezerRoom (Freezer Foods, e.g. Raw Chicken Drumstick) placed in the Kitchen is HIDDEN
//   until GetFood is done, so the player must fetch it from the FreezerRoom first.
// - The door back to the Hallway stays LOCKED until KeyKey's order is done (= the Cook step is finished).
//   Then the clock jumps to 6:00 AM (NightClock.FinishNow), the night is complete and the door opens
//   (the door must use Lock Mode = Manual + Start Locked, so the objective does not open it early).
//   Without KeyKey tonight the door opens at 6:00 AM as before.
// - If the order is still not done at 6 AM, KeyKey walks to the player and jumpscares (KeyKeyAnimatronic),
//   the night does not end until then.
// - Order done: the door unlocks and the mission is TurnOffPower:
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

    [Tooltip("Empty = found automatically. Its order must be done before the door opens (if it is active tonight).")]
    [SerializeField] private KeyKeyAnimatronic keyKey;

    [Header("Freezer food")]
    [Tooltip("Foods the player brings from the FreezerRoom. Any of these placed in the Kitchen stays hidden until GetFood is done.")]
    [SerializeField] private FoodData[] freezerFoods;

    [SerializeField] private bool showDebugLog = true;

    private readonly System.Collections.Generic.List<GameObject> hiddenFoods = new System.Collections.Generic.List<GameObject>();
    private bool reached6AM;

    public bool IsShiftOver { get; private set; }

    public event Action ShiftOver;   // order done (or 6 AM without KeyKey), the player can leave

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

        if (keyKey == null) keyKey = FindAnyObjectByType<KeyKeyAnimatronic>();

        HideFreezerFoods();
    }

    private void OnEnable()
    {
        if (nightManager != null) nightManager.NightCompleted += HandleNightCompleted;
        NightObjective.StageChanged += HandleStageChanged;
    }

    private void OnDisable()
    {
        if (nightManager != null) nightManager.NightCompleted -= HandleNightCompleted;
        NightObjective.StageChanged -= HandleStageChanged;
    }

    private void Start()
    {
        if (NightClock.IsOver) HandleNightCompleted();     // came back after 6 AM
        else if (NightObjective.HasCompleted(ObjectiveStage.Cook)) FinishShiftEarly();
        else if (exitDoor != null) exitDoor.Lock();
    }

    // ---------- freezer food ----------

    // Freezer food placed in the Kitchen only shows up once it was fetched from the FreezerRoom
    private void HideFreezerFoods()
    {
        if (freezerFoods == null || freezerFoods.Length == 0) return;
        // fetched already tonight = show it; a night without freezer food in the menu keeps it hidden all night
        if (NightObjective.HasCompleted(ObjectiveStage.GetFood) && FreezerNightGate.IsNeededTonight) return;

        foreach (FoodScript food in FindObjectsByType<FoodScript>(FindObjectsSortMode.None))
        {
            if (food.foodData == null || System.Array.IndexOf(freezerFoods, food.foodData) < 0) continue;
            food.gameObject.SetActive(false);
            hiddenFoods.Add(food.gameObject);
        }

        if (showDebugLog && hiddenFoods.Count > 0)
            Debug.Log("[Kitchen] " + hiddenFoods.Count + " freezer food(s) hidden until the food is fetched from the FreezerRoom", this);
    }

    private void ShowFreezerFoods()
    {
        foreach (GameObject food in hiddenFoods)
        {
            if (food != null) food.SetActive(true);
        }
        hiddenFoods.Clear();
    }

    private void HandleStageChanged(ObjectiveStage stage)
    {
        if (hiddenFoods.Count > 0 && NightObjective.HasCompleted(ObjectiveStage.GetFood) && FreezerNightGate.IsNeededTonight) ShowFreezerFoods();

        // KeyKey's order finished (Cook done): the shift ends now, no need to wait for 6 AM
        if (NightObjective.HasCompleted(ObjectiveStage.Cook)) FinishShiftEarly();
        else if (reached6AM) TryEndShift();
    }

    // The order is done before 6 AM: jump the clock to 6:00 AM so every room treats the night as over
    // (NightManager completes the night next frame, the StoreRoom uses its after-6-AM overtime), then open the door.
    private void FinishShiftEarly()
    {
        if (IsShiftOver) return;
        if (!NightClock.IsOver)
        {
            if (showDebugLog) Debug.Log("[Kitchen] order done at " + NightClock.ClockText + ", the shift ends now", this);
            NightClock.FinishNow();
        }
        reached6AM = true;
        TryEndShift();
    }

    // ---------- end of the shift ----------

    private void HandleNightCompleted()
    {
        reached6AM = true;
        TryEndShift();
    }

    // The door opens once the shift is over: KeyKey's order is done (clock jumped to 6 AM),
    // or 6 AM was reached with KeyKey not working tonight
    private void TryEndShift()
    {
        if (IsShiftOver) return;

        if (!OrderDone)
        {
            if (showDebugLog) Debug.Log("[Kitchen] 6:00 AM but KeyKey's order is not done, the door stays locked", this);
            return;
        }

        IsShiftOver = true;

        if (exitDoor != null) exitDoor.Unlock();

        // next is "go back to the store room and turn off the power"
        if (NightObjective.IsBefore(NightObjective.Stage, ObjectiveStage.TurnOffPower))
            NightObjective.ForceStage(ObjectiveStage.TurnOffPower);

        if (showDebugLog) Debug.Log("[Kitchen] the order is done, the door to " + exitScene + " is open");
        ShiftOver?.Invoke();
    }

    // Cook is finished by KeyKey's order. KeyKey missing or switched off = nothing to wait for.
    private bool OrderDone
    {
        get
        {
            if (NightObjective.HasCompleted(ObjectiveStage.Cook)) return true;
            return keyKey == null || !keyKey.gameObject.activeInHierarchy;
        }
    }
}
