// summary
// The rooms (scenes) the player goes through every night: StoreRoom -> FreezerRoom -> Kitchen.
// The names MUST be the same as the scene names, so AnimatronicLevelManager can find the room by itself.
// Only ADD new values at the end: Unity saves enums as numbers, so reordering breaks the settings asset.
public enum GameRoom
{
    StoreRoom = 0,
    FreezerRoom = 1,
    Kitchen = 2,
}
