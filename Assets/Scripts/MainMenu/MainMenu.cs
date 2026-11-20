using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// summary
// Main menu: Continue / New Game / Load Game / Settings / Quit, plus switching between panels.
// Hook each button's OnClick to the matching public method below
// (Tools > Main Menu > Build Menu UI builds the whole menu and connects everything).
//
// - Continue:  plays the slot saved most recently (hidden when there are no saves)
// - New Game:  save slot panel in NewGame mode -> Night 1
// - Load Game: save slot panel in Load mode    -> the saved night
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

    [Header("Buttons")]
    [SerializeField] Button continueButton;         // hidden when there is nothing to continue
    [SerializeField] Button loadButton;             // greyed out when there are no saves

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
            saveSlotMenu.PlayRequested += StartNight;
            saveSlotMenu.Closed += ShowMain;
        }
    }

    void OnDestroy()
    {
        if (saveSlotMenu != null)
        {
            saveSlotMenu.PlayRequested -= StartNight;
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

    void Update()
    {
        // Esc: close the confirm dialog first, then go back to the main panel
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (nightTransition != null && nightTransition.IsPlaying) return;

        if (saveSlotMenu != null && saveSlotMenu.gameObject.activeSelf)
        {
            if (saveSlotMenu.IsConfirmOpen) saveSlotMenu.HideConfirm();
            else if (saveSlotMenu.CurrentMode != SaveSlotMenu.Mode.Save) ShowMain();   // must save or skip after a win
            return;
        }

        Back();
    }

    // ---------- Button events ----------

    public void OnContinue()
    {
        int slot = SaveSystem.GetLatestSlot();
        if (slot != GameProgress.NoSlot && GameProgress.LoadSlot(slot)) StartNight();
    }

    public void OnNewGame() => OpenSlots(SaveSlotMenu.Mode.NewGame);

    public void OnLoadGame() => OpenSlots(SaveSlotMenu.Mode.Load);

    public void OnSettings()
    {
        // without a panel ShowOnly(null) would hide everything and leave a blank screen
        if (settingsPanel == null) return;
        ShowOnly(settingsPanel);
    }

    public void OnQuit() => ShowOnly(quitConfirmPanel);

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

    void StartNight()
    {
        ShowOnly(null);
        if (nightTransition != null) nightTransition.Play(GameProgress.CurrentNight);
        else Debug.LogError(name + ": Night Transition is not assigned, cannot start the night.", this);
    }

    void ShowMain()
    {
        bool hasSave = SaveSystem.HasAnySave();
        if (continueButton != null) continueButton.gameObject.SetActive(hasSave);
        if (loadButton != null) loadButton.interactable = hasSave;
        ShowOnly(mainPanel);
    }

    // Enable the target panel and disable all the others (null = hide all of them)
    void ShowOnly(GameObject target)
    {
        SetActive(mainPanel, target);
        SetActive(saveSlotMenu != null ? saveSlotMenu.gameObject : null, target);
        SetActive(settingsPanel, target);
        SetActive(quitConfirmPanel, target);
    }

    static void SetActive(GameObject panel, GameObject target)
    {
        if (panel != null) panel.SetActive(panel == target);
    }
}
