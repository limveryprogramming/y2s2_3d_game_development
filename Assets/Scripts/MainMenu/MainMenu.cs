using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// summary
// Main menu: Continue / New Game / Load Game / Settings / Quit, plus switching between panels.
// Hook each button's OnClick to the matching public method below
// (Tools > Main Menu > Build Menu UI builds the whole menu and connects everything).
//
// - Continue:  plays the slot saved most recently (hidden when there are no saves)
// - New Game:  Night 1 in the first empty slot (all slots used -> save slot panel in NewGame mode)
// - Every night starts in Start Scene (the Hallway, behind the staff door).
// - Load Game: save slot panel in Load mode    -> the saved night
// - The staff door in the 3D room (MenuDoor -> OnDoor) opens the tablet's Clock In page:
//   New Game (OnDoorNewGame) or Continue (OnDoorContinue = save slot panel). Back on the slot panel returns to that page.
// - After winning a night the game comes back here with GameProgress.HasPendingSave,
//   so the save slot panel opens in Save mode right away -> then the "NIGHT 2" transition.
public class MainMenu : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] GameObject mainPanel;          // Continue / New Game / Load / Settings / Quit buttons
    [SerializeField] SaveSlotMenu saveSlotMenu;     // the save slot list
    [SerializeField] GameObject settingsPanel;      // sound settings
    [SerializeField] GameObject quitConfirmPanel;   // "Quit the game?"
    [SerializeField] NightTransition nightTransition;

    [Header("3D Menu Room (optional)")]
    [Tooltip("Set by Tools > Main Menu > Build 3D Menu Room. When set, the menu starts in the 3D room: " +
             "the player walks around and picks New Game / Load Game / Continue on the objects. " +
             "Esc does nothing in the menu.")]
    [SerializeField] GameObject explorePanel;       // crosshair + prompt shown while walking
    [Tooltip("The tablet panel (TabletMenu), opened from the tablet pick-up next to the car. Set by Tools > Main Menu > Build Tablet.")]
    [SerializeField] GameObject tabletPanel;

    [Header("Buttons")]
    [SerializeField] Button continueButton;         // hidden when there is nothing to continue
    [SerializeField] Button loadButton;             // greyed out when there are no saves

    [Header("Scenes")]
    [Tooltip("Every night starts here: New Game, Continue, Load Game and the next night after winning one.")]
    [FormerlySerializedAs("continueScene")]
    [SerializeField] string startScene = "Hallway";

    // the save slot panel was opened from the door's Clock In page: its Back returns there
    bool slotsFromDoor;

    void Awake()
    {
        // Settings Panel not assigned: use the SettingsMenu in this scene (e.g. the SettingsMenuCanvas prefab)
        if (settingsPanel == null)
        {
            SettingsMenu settings = FindAnyObjectByType<SettingsMenu>(FindObjectsInactive.Include);
            if (settings != null && settings.gameObject.scene == gameObject.scene) settingsPanel = settings.gameObject;
            else Debug.LogError(name + ": no Settings Panel. Run Tools > Main Menu > Setup Settings Panel with the MainMenu scene open.", this);
        }

        if (saveSlotMenu != null)
        {
            saveSlotMenu.PlayRequested += HandleSlotPlay;
            saveSlotMenu.Closed += HandleSlotsClosed;
        }
    }

    void OnDestroy()
    {
        if (saveSlotMenu != null)
        {
            saveSlotMenu.PlayRequested -= HandleSlotPlay;
            saveSlotMenu.Closed -= HandleSlotsClosed;
        }
    }

    void Start()
    {
        // coming back from a game scene: the mouse must be free for the menu
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (nightTransition != null) nightTransition.gameObject.SetActive(false);

        if (GameProgress.HasPendingSave && saveSlotMenu != null)
        {
            ShowOnly(saveSlotMenu.gameObject);
            saveSlotMenu.Open(SaveSlotMenu.Mode.Save);
        }
        else
        {
            ShowMain();
        }
    }

    // true while the player walks around the 3D menu room (MenuInteractor reads this)
    public bool IsExploring => explorePanel != null && explorePanel.activeSelf;

    // Esc does nothing in the main menu: every panel has its own Back / Cancel button,
    // and the 3D room has no pause menu.

    // ---------- Button events ----------

    public void OnContinue()
    {
        int slot = SaveSystem.GetLatestSlot();
        if (slot != GameProgress.NoSlot && GameProgress.LoadSlot(slot)) StartNight();
    }

    // New Game: starts right away in the first empty slot.
    // All slots used: the slot panel opens so the player picks which save to overwrite (nothing is lost silently).
    public void OnNewGame()
    {
        slotsFromDoor = false;
        NewGame();
    }

    public void OnLoadGame()
    {
        slotsFromDoor = false;
        OpenSlots(SaveSlotMenu.Mode.Load);
    }

    // ---------- Staff door (MenuDoor) ----------

    // look at the door + left click: the tablet opens on its Clock In page
    public void OnDoor()
    {
        TabletMenu tablet = tabletPanel != null ? tabletPanel.GetComponent<TabletMenu>() : null;
        if (tablet == null || !tablet.HasClockInPage)
        {
            Debug.LogWarning(name + ": the tablet has no Clock In page. Run Tools > Main Menu > Setup Door Clock-In.", this);
            return;
        }
        ShowOnly(tabletPanel);
        tablet.ShowClockIn();
    }

    // Clock In page: New Game
    public void OnDoorNewGame()
    {
        slotsFromDoor = true;
        NewGame();
    }

    // Clock In page: Continue = pick a saved shift
    public void OnDoorContinue()
    {
        slotsFromDoor = true;
        OpenSlots(SaveSlotMenu.Mode.Load);
    }

    void NewGame()
    {
        for (int slot = 0; slot < SaveSystem.SlotCount; slot++)
        {
            if (SaveSystem.HasSave(slot)) continue;
            GameProgress.StartNewGame(slot);
            StartNight();
            return;
        }
        OpenSlots(SaveSlotMenu.Mode.NewGame);
    }

    public void OnSettings()
    {
        // without a panel ShowOnly(null) would hide everything and leave a blank screen
        if (settingsPanel == null) return;
        ShowOnly(settingsPanel);
    }

    public void OnQuit() => ShowOnly(quitConfirmPanel);

    // the tablet pick-up in the 3D room (MenuTabletPickup); TabletMenu's Close comes back with Back()
    public void OnTablet()
    {
        if (tabletPanel == null) return;
        ShowOnly(tabletPanel);
    }

    // "Quit" button inside the confirmation panel.
    public void OnConfirmQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // "Back" / "Cancel" buttons in the sub-panels.
    public void Back() => ShowMain();

    // ---------- Internal ----------

    void OpenSlots(SaveSlotMenu.Mode mode)
    {
        if (saveSlotMenu == null) return;
        ShowOnly(saveSlotMenu.gameObject);
        saveSlotMenu.Open(mode);
    }

    // the slot panel wants to play (new game, loaded save, or the next night after saving)
    void HandleSlotPlay() => StartNight();

    // Back on the slot panel: to the door's Clock In page if it was opened from there, else walking
    void HandleSlotsClosed()
    {
        if (slotsFromDoor)
        {
            slotsFromDoor = false;
            OnDoor();
        }
        else ShowMain();
    }

    void StartNight()
    {
        slotsFromDoor = false;
        ShowOnly(null);
        if (nightTransition != null) nightTransition.Play(GameProgress.CurrentNight, startScene);
        else Debug.LogError(name + ": Night Transition is not assigned, cannot start the night.", this);
    }

    // "Main" = the 3D room when there is one, otherwise the 2D button panel
    void ShowMain()
    {
        if (explorePanel != null) ShowOnly(explorePanel);
        else ShowPause();
    }

    // the 2D button panel (only used when there is no 3D room)
    void ShowPause()
    {
        // 2D button panel deleted (3D room only): there is no pause menu, stay in the room
        if (mainPanel == null && explorePanel != null)
        {
            ShowOnly(explorePanel);
            return;
        }

        bool hasSave = SaveSystem.HasAnySave();
        if (continueButton != null) continueButton.gameObject.SetActive(hasSave);
        if (loadButton != null) loadButton.interactable = hasSave;
        ShowOnly(mainPanel);
    }

    // Enable the target panel and disable all the others (null = hide all of them)
    void ShowOnly(GameObject target)
    {
        SetActive(mainPanel, target);
        SetActive(explorePanel, target);
        SetActive(saveSlotMenu != null ? saveSlotMenu.gameObject : null, target);
        SetActive(settingsPanel, target);
        SetActive(quitConfirmPanel, target);
        SetActive(tabletPanel, target);
    }

    static void SetActive(GameObject panel, GameObject target)
    {
        if (panel != null) panel.SetActive(panel == target);
    }
}
