// summary
// Something that must be true before a SceneDoor lets the player through
// (on top of the door's own lock). Put a component that implements it on the same object as the SceneDoor.
// Example: FullBagDoorRequirement on the FreezerRoom exit = the paper bag must be full.
public interface ISceneDoorRequirement
{
    // null or empty = met (the door may open). Otherwise the text shown under "Locked", e.g. "Fill the paper bag (3/8)".
    string BlockReason { get; }
}
