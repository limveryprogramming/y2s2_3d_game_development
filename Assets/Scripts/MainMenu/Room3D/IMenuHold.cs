// Something in the 3D lot that shows "<Prompt>" on PlayerUI's HintText when looked at.
// MenuInteractor reads it from the object hit by the look ray.
public interface IMenuPrompt
{
    string Prompt { get; }
}

// An IMenuClickable in the 3D lot that must be HELD (left click kept down) instead of clicked.
// MenuInteractor fills PlayerUI's HoldRing for HoldSeconds, then calls OnMenuClick.
// 0 or less = a normal click.
public interface IMenuHold
{
    float HoldSeconds { get; }
}
