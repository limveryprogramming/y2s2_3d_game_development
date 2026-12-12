using UnityEngine;

// summary
// The staff door in the 3D menu room. Look at it + left click (MenuInteractor, Player/Interact)
// -> MainMenu.OnDoor opens the tablet on its "Clock In" page: New Game or Continue (save slots).
// Whatever the player picks, the night starts in the Hallway (behind this door).
// Needs a Collider on this object or a child. Set up by Tools > Main Menu > Setup Door Clock-In.
public class MenuDoor : MonoBehaviour, IMenuClickable, IMenuPrompt
{
    [SerializeField] private MainMenu menu;
    [SerializeField] private string promptText = "Clock In";

    public string Prompt => promptText;

    private void Awake()
    {
        if (menu == null) menu = FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
    }

    public void OnMenuClick()
    {
        if (menu != null) menu.OnDoor();
        else Debug.LogWarning(name + ": no MainMenu to open the clock-in tablet.", this);
    }
}
