using TMPro;
using UnityEngine;

// summary
// One clickable word in the 3D menu room ("NEW GAME", "LOAD GAME", "CONTINUE").
// It is a 3D TextMeshPro with a thin BoxCollider so MenuInteractor's ray can hit it.
// MenuStation fades it in/out (Visibility) when the player comes close.
// - Continue is hidden completely when there is no save (like the 2D menu).
// - Load Game is greyed out and cannot be used when there is no save.
public class MenuOption : MonoBehaviour
{
    public enum MenuAction { NewGame, LoadGame, Continue, Setting, Quit }

    [SerializeField] private MenuAction action;
    [SerializeField] private TMP_Text label;
    [SerializeField] private Collider hitCollider;

    [Header("Colors")]
    [SerializeField] private Color normalColor = new Color(0.85f, 0.85f, 0.85f);
    [SerializeField] private Color hoverColor = new Color(1f, 0.82f, 0.35f);
    [SerializeField] private Color disabledColor = new Color(0.35f, 0.35f, 0.35f);

    public MenuAction Action => action;

    // SaveSystem.HasAnySave() checks files on disk, so remember the answer until the slots change
    private static bool? hasSaveCache;
    private static bool HasSave
    {
        get
        {
            if (!hasSaveCache.HasValue) hasSaveCache = SaveSystem.HasAnySave();
            return hasSaveCache.Value;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        hasSaveCache = null;
        SaveSystem.SlotsChanged -= ClearCache;
        SaveSystem.SlotsChanged += ClearCache;
    }

    private static void ClearCache() => hasSaveCache = null;

    private void OnEnable() => hasSaveCache = null;   // e.g. coming back to the menu after a night

    // 0 = hidden, 1 = fully shown. Set by MenuStation.
    public float Visibility { get; set; }

    public bool Highlighted { get; set; }

    // hidden on purpose (Continue without a save)
    public bool IsHiddenForever => action == MenuAction.Continue && !HasSave;

    // can be pointed at (shown enough)
    public bool IsVisible => Visibility > 0.5f && !IsHiddenForever;

    // can be pressed
    public bool IsUsable => IsVisible && (action != MenuAction.LoadGame || HasSave);

    public string DisplayName => action == MenuAction.NewGame ? "New Game"
        : action == MenuAction.Quit ? "Quit"
        : action == MenuAction.Setting ? "Settings"
        : action == MenuAction.LoadGame ? "Load Game" : "Continue";

    private void Reset()
    {
        label = GetComponent<TMP_Text>();
        hitCollider = GetComponent<Collider>();
    }

    private void Awake()
    {
        if (label == null) label = GetComponent<TMP_Text>();
        if (hitCollider == null) hitCollider = GetComponent<Collider>();
    }

    private void LateUpdate()
    {
        float alpha = IsHiddenForever ? 0f : Visibility;

        Color c = !IsUsable && IsVisible ? disabledColor
            : Highlighted ? hoverColor : normalColor;
        c.a = alpha;
        if (label != null) label.color = c;

        if (hitCollider != null) hitCollider.enabled = IsVisible;
    }

    public void Activate(MainMenu menu)
    {
        if (menu == null || !IsUsable) return;

        switch (action)
        {
            case MenuAction.NewGame: menu.OnNewGame(); break;
            case MenuAction.LoadGame: menu.OnLoadGame(); break;
            case MenuAction.Continue: menu.OnContinue(); break;
            case MenuAction.Setting: menu.OnSettings(); break;   // same as the 2D "Settings" button
            case MenuAction.Quit: menu.OnQuit(); break;          // same as the 2D "Quit" button (opens the confirm panel)
        }
    }
}
