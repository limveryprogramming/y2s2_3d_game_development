using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// summary
// On the player in the 3D menu room.
// - While MainMenu is "exploring" (no panel open): the player can walk/look and the cursor is locked.
// - While a panel is open (save slots, settings, pause): the player stops and the cursor is free.
// - Looking at a MenuOption word shows "[E] New Game"; E or left click activates it.
public class MenuInteractor : MonoBehaviour
{
    [SerializeField] private MainMenu menu;
    [SerializeField] private PlayerController player;
    [SerializeField] private Camera cam;
    [SerializeField] private TMP_Text promptText;       // UI text under the crosshair
    [SerializeField, Min(0f)] private float reach = 4f;

    private MenuOption hovered;
    private bool wasExploring;

    private void OnDisable()
    {
        CursorManager.MenuCursorLocked = false;
        SetHovered(null);
    }

    private void Update()
    {
        bool exploring = menu != null && menu.IsExploring;

        CursorManager.MenuCursorLocked = exploring;
        if (player != null && player.enabled != exploring) player.enabled = exploring;

        // skip the first frame after a panel closes, so the click on "Back" does not also press a word
        bool justEntered = exploring && !wasExploring;
        wasExploring = exploring;

        if (!exploring || cam == null)
        {
            SetHovered(null);
            return;
        }

        bool hasHit = Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward),
            out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Collide);

        MenuOption option = hasHit ? hit.collider.GetComponentInParent<MenuOption>() : null;
        SetHovered(option != null && option.IsVisible ? option : null);

        bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        if (justEntered || !pressed) return;

        // a word (NEW GAME / LOAD GAME / CONTINUE) wins
        if (hovered != null)
        {
            if (!hovered.IsUsable) return;
            MenuOption chosen = hovered;
            SetHovered(null);
            chosen.Activate(menu);
            return;
        }

        // otherwise any object with an IMenuClickable (e.g. the door's ClickDebugLog)
        if (hasHit)
        {
            IMenuClickable clickable = hit.collider.GetComponentInParent<IMenuClickable>();
            if (clickable != null) clickable.OnMenuClick();
        }
    }

    private void SetHovered(MenuOption option)
    {
        if (hovered == option) return;
        if (hovered != null) hovered.Highlighted = false;
        hovered = option;
        if (hovered != null) hovered.Highlighted = true;

        if (promptText != null)
        {
            if (hovered == null) promptText.text = "";
            else if (!hovered.IsUsable) promptText.text = hovered.DisplayName + "  (no save yet)";
            else promptText.text = "[E]  " + hovered.DisplayName;
        }
    }
}
