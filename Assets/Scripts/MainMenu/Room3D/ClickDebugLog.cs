using UnityEngine;

// Anything in the 3D menu room the player can click (look at it + E / left click).
// MenuInteractor calls OnMenuClick on the object hit by the look ray.
public interface IMenuClickable
{
    void OnMenuClick();
}

// summary
// Put on an object with a Collider in the 3D menu room (e.g. the Door).
// When the player looks at it and clicks (or presses E), it writes Message to the Console.
// Replace / extend later with the real door behaviour.
public class ClickDebugLog : MonoBehaviour, IMenuClickable
{
    [SerializeField] private string message = "click";

    public void OnMenuClick()
    {
        Debug.Log(message, this);
    }
}
