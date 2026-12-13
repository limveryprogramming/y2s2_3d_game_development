using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Decides whether the FreezerRoom is part of tonight's work.
// The freezer only holds freezer food (raw chicken). If tonight's Night Menu has no dish that starts from
// a Freezer Food (e.g. Night 1 = banana only), the player has nothing to fetch there, so:
// - the Get Food step is skipped: Turn On Power goes straight to Cook (NightObjective.Complete),
// - every door to the Freezer Scene is locked for the night with Closed Reason (SceneDoor),
// - the Kitchen keeps its freezer food hidden and removes the paper bag (KitchenManager / KitchenPaperBag),
// - KeyKey does not tell the player to go to the freezer.
// From the first night whose menu needs chicken (Night 2) everything works as before.
//
// Put it on the GameManager prefab and drag in the Night Menu (the same asset as KeyKeySettings > Night Menu).
// The values are kept in static fields, so scenes without a GameManager (Hallway) use the last ones loaded.
// Nothing assigned yet = the freezer counts as needed (old behaviour).
public class FreezerNightGate : MonoBehaviour
{
    [Tooltip("What KeyKey orders every night (Assets/Settings/Game/NightMenu).")]
    [SerializeField] private NightMenu nightMenu;

    [Tooltip("Raw foods that only come from the FreezerRoom. Tonight needs the freezer if a dish starts from one of these.")]
    [SerializeField] private FoodData[] freezerFoods;

    [Tooltip("Exact scene name of the freezer. Doors to this scene are locked on nights that do not need it.")]
    [SerializeField] private string freezerScene = "FreezerRoom";

    [Tooltip("Second line under \"Locked\" on the freezer door on those nights.")]
    [SerializeField] private string closedReason = "Nothing to fetch from the freezer tonight";

    private static NightMenu menu;
    private static FoodData[] foods;
    private static string scene = "FreezerRoom";
    private static string reason = "";

    public static string ClosedReason => reason;

    // true if tonight's menu has at least one dish made from freezer food (unknown = true)
    public static bool IsNeededTonight
    {
        get
        {
            if (menu == null || foods == null || foods.Length == 0) return true;

            foreach (FoodData raw in menu.RawFoodsFor(GameProgress.CurrentNight))
            {
                if (raw != null && Array.IndexOf(foods, raw) >= 0) return true;
            }
            return false;
        }
    }

    // true while the player is in the freezer scene (the only place the paper bag can collect food)
    public static bool InFreezerScene
    {
        get { return SceneManager.GetActiveScene().name == scene; }
    }

    // true for a door that leads to the freezer on a night that does not need it
    public static bool IsClosedTonight(string sceneName)
    {
        return !string.IsNullOrEmpty(sceneName) && sceneName == scene && !IsNeededTonight;
    }

    private void Awake()
    {
        menu = nightMenu;
        foods = freezerFoods;
        scene = freezerScene;
        reason = closedReason;

        if (nightMenu == null) Debug.LogWarning(name + ": Night Menu is not assigned, the FreezerRoom is open every night.", this);

        // e.g. a save loaded while standing on Get Food: skip it now
        if (!IsNeededTonight && NightObjective.Stage == ObjectiveStage.GetFood)
            NightObjective.Complete(ObjectiveStage.GetFood);
    }

    // Pressing Play in the editor (with Domain Reload off) must not keep the last play's values
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        menu = null;
        foods = null;
        scene = "FreezerRoom";
        reason = "";
    }
}
