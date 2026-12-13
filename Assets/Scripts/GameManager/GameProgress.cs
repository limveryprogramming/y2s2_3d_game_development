using UnityEngine;

// summary
// Remembers which night the player is on (Night 1, Night 2...) and which save slot is being played.
// Static, so it survives scene changes (MainMenu -> Hallway -> StoreRoom -> ...).
// The progress on disk is kept by SaveSystem (save slots); this class is the copy used while playing.
//
// Flow:
// - New Game (pick a slot)  -> StartNewGame(slot): Night 1, slot saved right away so it shows "Night 1".
// - Continue / Load         -> LoadSlot(slot): plays the night saved in that slot.
// - Night won (clock out in the Hallway, NightObjective reaches Done) -> CompleteNight():
//       CurrentNight + 1 and HasPendingSave = true. The MainMenu then opens the save slot menu.
// - Save in the slot menu   -> SaveToSlot(slot). Skip -> SkipSave() (progress is NOT written to disk).
// - Final night won         -> HallwayShiftScreen shows the ending, then FinishGame() (no save menu).
public static class GameProgress
{
    public const int NoSlot = -1;

    public static int CurrentNight { get; private set; } = 1;
    public static int CurrentSlot { get; private set; } = NoSlot;

    // true after winning a night until the player saves or skips (MainMenu shows the save menu)
    public static bool HasPendingSave { get; private set; }

    // the night that was just won (for "Night 1 Complete")
    public static int LastCompletedNight => CurrentNight - 1;

    // New Game: Night 1 in this slot (an old save in the slot is overwritten)
    public static void StartNewGame(int slot)
    {
        ResetNightState();
        CurrentSlot = slot;
        CurrentNight = 1;
        HasPendingSave = false;
        SaveSystem.Save(slot, CreateSaveData());
    }

    // Continue / Load: play the night saved in this slot. False = empty or broken slot.
    public static bool LoadSlot(int slot)
    {
        if (!SaveSystem.TryLoad(slot, out SaveData data)) return false;

        ResetNightState();
        CurrentSlot = slot;
        CurrentNight = data.night;
        HasPendingSave = false;
        return true;
    }

    // The player won the night
    public static void CompleteNight()
    {
        ResetNightState();
        CurrentNight++;
        HasPendingSave = true;
        Debug.Log("[Progress] night " + LastCompletedNight + " complete, next is night " + CurrentNight);
    }

    public static bool SaveToSlot(int slot)
    {
        if (!SaveSystem.Save(slot, CreateSaveData())) return false;

        CurrentSlot = slot;
        HasPendingSave = false;
        return true;
    }

    // Continue to the next night without saving
    public static void SkipSave()
    {
        HasPendingSave = false;
    }

    // The last night was won and the ending was shown: there is no next night to save,
    // so the main menu opens normally instead of the save slot menu.
    public static void FinishGame()
    {
        HasPendingSave = false;
        Debug.Log("[Progress] final night complete, game finished");
    }

    // save = false: only for testing in the editor (AnimatronicLevelManager Test Night), nothing is written
    public static void SetNight(int night, bool save = true)
    {
        CurrentNight = Mathf.Max(1, night);
        if (save && CurrentSlot != NoSlot) SaveSystem.Save(CurrentSlot, CreateSaveData());
    }

    // Cheat console only: start this night from the beginning (nothing is written to disk)
    public static void CheatJumpToNight(int night)
    {
        ResetNightState();
        CurrentNight = Mathf.Max(1, night);
        HasPendingSave = false;
    }

    private static SaveData CreateSaveData()
    {
        return new SaveData { night = CurrentNight };
    }

    // everything that belongs to ONE night goes back to the start
    private static void ResetNightState()
    {
        CustomNightSettings.Clear();
        NightObjective.ResetNight();
        SceneTravel.Clear();
        NightClock.Reset();     // back to 11 PM, the shift starts again in the Kitchen
    }

    private static void HandleStageChanged(ObjectiveStage stage)
    {
        if (stage == ObjectiveStage.Done) CompleteNight();
    }

    // Pressing Play in the editor (with Domain Reload off) must not keep the last play's values
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        CurrentNight = 1;
        CurrentSlot = NoSlot;
        HasPendingSave = false;
    }

    // Listen for the last mission step. AfterSceneLoad runs after NightObjective clears its listeners.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ListenToObjective()
    {
        NightObjective.StageChanged -= HandleStageChanged;
        NightObjective.StageChanged += HandleStageChanged;
    }
}
