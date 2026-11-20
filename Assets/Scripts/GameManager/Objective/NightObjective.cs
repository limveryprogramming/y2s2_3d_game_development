using System;
using UnityEngine;

// summary
// The steps the player must do every night, in order. Only ADD new values at the end,
// Unity saves enums as numbers, so reordering breaks every door / hook already set in the Inspector.
public enum ObjectiveStage
{
    GoToStoreRoom = 0,  // Hallway -> StoreRoom
    TurnOnPower = 1,    // charge the electric device in the StoreRoom
    GetFood = 2,        // go to the FreezerRoom and pick up food
    Cook = 3,           // go to the Kitchen and cook it
    Exit = 4,           // go back to the Hallway and clock out
    Done = 5,           // every step finished
}

// summary
// The night's mission state machine. Static, so it survives scene changes
// (Hallway -> StoreRoom -> Hallway -> FreezerRoom -> ...), like GameProgress.
//
// - Stage = the step the player is on NOW.
// - Complete(stage) finishes a step. It only works if that step is the current one,
//   so steps cannot be skipped or done twice (e.g. charging the device again does nothing).
// - StageChanged fires every time the stage moves. Doors, objective UI, sounds listen to it,
//   this class does not know about any of them.
// - ResetNight() puts it back to the first step (new game, next night, retry after a jumpscare).
public static class NightObjective
{
    public static ObjectiveStage Stage { get; private set; } = ObjectiveStage.GoToStoreRoom;

    public static event Action<ObjectiveStage> StageChanged;

    public static bool IsDone => Stage == ObjectiveStage.Done;

    // true if the player has already finished this step (or is past it)
    public static bool HasCompleted(ObjectiveStage stage) => Stage > stage;

    // true if the player is on this step or later
    public static bool HasReached(ObjectiveStage stage) => Stage >= stage;

    // Finish one step. Returns false if it is not the current step (too early, or already done).
    public static bool Complete(ObjectiveStage stage)
    {
        if (Stage != stage) return false;

        SetStage(stage + 1);
        return true;
    }

    public static void ResetNight()
    {
        SetStage(ObjectiveStage.GoToStoreRoom);
    }

    // What the player still has to do before reaching this step, for locked-door prompts.
    // e.g. RequirementFor(GetFood) = "Turn on the power first"
    public static string RequirementFor(ObjectiveStage stage)
    {
        switch (stage)
        {
            case ObjectiveStage.TurnOnPower: return "Go to the store room first";
            case ObjectiveStage.GetFood:     return "Turn on the power first";
            case ObjectiveStage.Cook:        return "Get food from the freezer first";
            case ObjectiveStage.Exit:        return "Cook the food first";
            case ObjectiveStage.Done:        return "Clock out first";
            default:                         return "";
        }
    }

    // Debug / testing only: jump straight to a step
    public static void ForceStage(ObjectiveStage stage)
    {
        SetStage(stage);
    }

    private static void SetStage(ObjectiveStage stage)
    {
        if (Stage == stage) return;

        Stage = stage;
        Debug.Log("[Objective] stage -> " + stage);
        StageChanged?.Invoke(stage);
    }

    // Pressing Play in the editor (with Domain Reload off) must not keep the last play's stage or listeners
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Stage = ObjectiveStage.GoToStoreRoom;
        StageChanged = null;
    }
}
