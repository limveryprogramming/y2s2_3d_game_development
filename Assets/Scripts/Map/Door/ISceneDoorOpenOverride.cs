// summary
// Lets a component on the same object as a SceneDoor do something else instead of loading the Target Scene.
// The door's lock, requirements and hold ring still work as usual; only the last step (Open) is replaced.
// Example: ClockOutDoor on a Hallway door = at the Exit step, holding the door clocks out instead of walking through.
public interface ISceneDoorOpenOverride
{
    // Text shown instead of "Hold to enter" while the override is active. null = keep the door's own prompt.
    string OpenPrompt { get; }

    // Called when the hold ring is full. true = handled (the door does NOT load its Target Scene).
    bool TryOpen();
}
