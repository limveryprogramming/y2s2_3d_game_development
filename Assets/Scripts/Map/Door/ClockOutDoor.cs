using UnityEngine;

// summary
// Task 5: the player clocks out by holding Interact on this Hallway door.
// Put it on a door in the Hallway, next to its SceneDoor.
//
// - At the Exit step (power turned off, back in the Hallway): holding the door shows the CLOCK OUT card
//   (HallwayShiftScreen) -> NightObjective Done -> GameProgress.CompleteNight -> main menu save screen -> next night.
// - Any other step: the door works like a normal SceneDoor (goes to its Target Scene, or stays locked).
//   For a door that is ONLY for clocking out: Lock Mode = ByObjective, Open From Stage = Exit,
//   Target Scene = MainMenu. Before the Exit step it then says "Locked - Turn off the power first".
//
// While a ClockOutDoor is in the Hallway, entering the Hallway at the Exit step no longer clocks out by itself.
[RequireComponent(typeof(SceneDoor))]
public class ClockOutDoor : MonoBehaviour, ISceneDoorOpenOverride
{
    [Tooltip("Empty = found automatically.")]
    [SerializeField] private HallwayShiftScreen shiftScreen;

    [SerializeField] private string clockOutPrompt = "Hold to clock out";

    public string OpenPrompt
    {
        get { return NightObjective.Stage == ObjectiveStage.Exit ? clockOutPrompt : null; }
    }

    private void Awake()
    {
        if (shiftScreen == null) shiftScreen = FindAnyObjectByType<HallwayShiftScreen>(FindObjectsInactive.Include);
        if (shiftScreen == null) Debug.LogError(name + ": no HallwayShiftScreen in the scene, the player cannot clock out here.", this);
    }

    public bool TryOpen()
    {
        if (NightObjective.Stage != ObjectiveStage.Exit || shiftScreen == null) return false;
        return shiftScreen.ClockOut();
    }
}
