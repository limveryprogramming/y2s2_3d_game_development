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
    [Tooltip("Log what the look ray hit when a click does not land on a menu word (for finding what blocks it).")]
    [SerializeField] private bool logClicks = true;

    private readonly RaycastHit[] hits = new RaycastHit[32];
    private MenuOption hovered;
    private bool wasExploring;

    private void OnDisable()
    {
        CursorManager.MenuCursorLocked = false;
        SetHovered(null);
        UpdatePrompt(null);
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
            UpdatePrompt(null);
            return;
        }

        bool hasHit = LookRay(out RaycastHit hit, out MenuOption option);
        SetHovered(option);
        UpdatePrompt(option == null && hasHit ? hit.collider.GetComponentInParent<IMenuPrompt>() : null);

        bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        if (justEntered || !pressed) return;

        if (logClicks && hovered == null) LogMiss(hasHit, hit);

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

    // One ray from the camera. The player's own colliders are skipped, and a visible menu word
    // within reach wins even if another collider (model mesh, kerb, bush...) is slightly in front of it,
    // so new scenery around the cabinet / door / car cannot block the words.
    // hit = the nearest other collider (for IMenuClickable like the door's ClickDebugLog).
    private bool LookRay(out RaycastHit hit, out MenuOption option)
    {
        hit = default;
        option = null;
        int n = Physics.RaycastNonAlloc(new Ray(cam.transform.position, cam.transform.forward),
            hits, reach, ~0, QueryTriggerInteraction.Collide);

        float best = float.MaxValue, bestOption = float.MaxValue;
        bool hasHit = false;
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform.IsChildOf(transform)) continue;   // the player itself

            MenuOption o = c.GetComponentInParent<MenuOption>();
            if (o != null)
            {
                if (o.IsVisible && hits[i].distance < bestOption) { bestOption = hits[i].distance; option = o; }
                continue;
            }
            // trigger volumes (zones) never block the look ray, unless they are clickable (the tablet pick-up)
            if (c.isTrigger && c.GetComponentInParent<IMenuClickable>() == null) continue;
            if (hits[i].distance < best) { best = hits[i].distance; hit = hits[i]; hasHit = true; }
        }
        return hasHit;
    }

    // which words are shown right now and how far they are, plus what the ray hit instead
    private void LogMiss(bool hasHit, RaycastHit hit)
    {
        var sb = new System.Text.StringBuilder("MenuInteractor: click missed the menu words. Ray hit ");
        sb.Append(hasHit ? PathOf(hit.collider.transform) + " at " + hit.distance.ToString("0.00") + " m"
                         : "nothing within " + reach + " m");
        sb.Append(". Camera ").Append(cam.transform.position.ToString("F2")).Append('.');
        foreach (MenuOption o in FindObjectsByType<MenuOption>(FindObjectsSortMode.None))
        {
            sb.Append("\n  ").Append(o.DisplayName)
              .Append(": visibility ").Append(o.Visibility.ToString("0.00"))
              .Append(o.IsVisible ? " (shown)" : " (hidden)")
              .Append(", ").Append(Vector3.Distance(cam.transform.position, o.transform.position).ToString("0.0")).Append(" m away");
        }
        Debug.Log(sb.ToString(), this);
    }

    private static string PathOf(Transform t)
    {
        string path = t.name;
        for (t = t.parent; t != null; t = t.parent) path = t.name + "/" + path;
        return path;
    }

    private void Start()
    {
        if (cam == null) Debug.LogError(name + ": MenuInteractor has no Camera assigned.", this);
        else if (Camera.main != cam)
            Debug.LogWarning(name + ": MenuInteractor's camera is not Camera.main (" +
                             (Camera.main != null ? Camera.main.name : "none") +
                             "). MenuStation uses Camera.main, so the menu words may never fade in.", this);
        if (menu == null) Debug.LogError(name + ": MenuInteractor has no MainMenu assigned.", this);
    }

    private void SetHovered(MenuOption option)
    {
        if (hovered == option) return;
        if (hovered != null) hovered.Highlighted = false;
        hovered = option;
        if (hovered != null) hovered.Highlighted = true;
    }

    // text under the crosshair: the hovered word, else an IMenuPrompt (e.g. "[E]  Tablet"), else nothing
    private void UpdatePrompt(IMenuPrompt other)
    {
        if (promptText == null) return;
        string text = hovered != null ? (hovered.IsUsable ? "[E]  " + hovered.DisplayName : hovered.DisplayName + "  (no save yet)")
                    : other != null ? "[E]  " + other.Prompt
                    : "";
        if (promptText.text != text) promptText.text = text;
    }
}
