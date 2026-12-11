// summary
// Every animatronic in the game. Used by the custom night menu and AnimatronicLevelManager
// instead of typing names as strings (a typo would silently do nothing).
// Only ADD new values at the end: Unity saves enums as numbers, so reordering breaks the scenes.
public enum AnimatronicId
{
    Sheepy = 0,
    Bearly = 1,
    KeyKey = 2,
}
