using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// summary
// Main menu: New Game / Continue / Settings / Recipe / Quit, plus switching between panels.
// Used in two scenes:
// - Tutorial (the 3D parking lot, first scene): Explore Panel set -> the player only walks (WASD) and holds
//   left click on the door (MenuDoor) to go to the MainMenu scene. No panels are opened there.
// - MainMenu (built by Tools > Main Menu > Build MainMenu Scene): no Explore Panel -> the 2D MainPanel.
// Hook each button's OnClick to the matching public method below.
//
// - New Game:  Night 1 in the first empty slot (all slots used -> save slot panel in NewGame mode)
// - Continue:  save slot panel in Load mode (OnLoadGame), greyed out without a save -> the saved night
// - Every night starts in Start Scene (the Hallway).
// - After winning a night the game comes back here with GameProgress.HasPendingSave,
//   so the save slot panel opens in Save mode right away -> then the "NIGHT 2" transition.
public class MainMenu : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] GameObject mainPanel;          // Continue / New Game / Load / Settings / Quit buttons
    [SerializeField] SaveSlotMenu saveSlotMenu;     // the save slot list
    [SerializeField] GameObject settingsPanel;      // sound settings
    [SerializeField] GameObject quitConfirmPanel;   // "Quit the game?"
    [SerializeField] GameObject recipePanel;        // recipe page (Back button -> Back())
    [SerializeField] NightTransition nightTransition;

    [Header("3D Menu Room (optional)")]
    [Tooltip("Set by Tools > Main Menu > Build 3D Menu Room. When set, the menu starts in the 3D room: " +
             "the player walks around and holds left click on the door to go to the MainMenu scene. " +
             "Esc does nothing in the menu.")]
    [SerializeField] GameObject explorePanel;       // crosshair + prompt shown while walking
    [Header("Buttons")]
    [SerializeField] Button continueButton;         // hidden when there is nothing to continue
    [SerializeField] Button loadButton;             // greyed out when there are no saves

    [Header("Scenes")]
    [Tooltip("Every night starts here: New Game, Continue, Load Game and the next night after winning one.")]
    [FormerlySerializedAs("continueScene")]
    [SerializeField] string startScene = "Hallway";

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
            saveSlotMenu.Closed += ShowMain;
        }
    }

    void OnDestroy()
    {
        if (saveSlotMenu != null)
        {
            saveSlotMenu.PlayRequested -= HandleSlotPlay;
            saveSlotMenu.Closed -= ShowMain;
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
        for (int slot = 0; slot < SaveSystem.SlotCount; slot++)
        {
            if (SaveSystem.HasSave(slot)) continue;
            GameProgress.StartNewGame(slot);
            StartNight();
            return;
        }
        OpenSlots(SaveSlotMenu.Mode.NewGame);
    }

    public void OnLoadGame() => OpenSlots(SaveSlotMenu.Mode.Load);

    public void OnSettings()
    {
        // without a panel ShowOnly(null) would hide everything and leave a blank screen
        if (settingsPanel == null) return;
        ShowOnly(settingsPanel);
    }

    public void OnQuit() => ShowOnly(quitConfirmPanel);

    public void OnRecipe()
    {
        if (recipePanel == null) return;
        ShowOnly(recipePanel);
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

    void StartNight()
    {
        ShowOnly(null);
        if (GameSfx.Lib != null) GameSfx.Play2D(GameSfx.Lib.menuEnterDoor, GameSfx.Lib.doorVolume);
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
        SetActive(recipePanel, target);
    }

    static void SetActive(GameObject panel, GameObject target)
    {
        if (panel != null) panel.SetActive(panel == target);
    }
}
