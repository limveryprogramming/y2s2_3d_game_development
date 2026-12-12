using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// summary
// The tablet panel (on MainMenuCanvas): white tablet screen with
// - Home page (Setting / Tutorial / Recipe buttons + Close), opened from the tablet pick-up by the car.
// - Clock In page (New Game / Continue + Return), opened from the staff door (MenuDoor -> MainMenu.OnDoor).
//     New Game -> Night 1 in the first empty slot (all full -> save slot panel to pick one to overwrite)
//     Continue -> save slot panel (Load) to pick a saved shift. Greyed out when there is no save.
//   Both start the night in the Hallway.
// - Return / Esc on Setting / Tutorial / Recipe -> Home.  Close / Esc on Home or Clock In -> back to walking.
// Built by Tools > Main Menu > Build Tablet (Clock In page alone: Tools > Main Menu > Setup Door Clock-In).
public class TabletMenu : MonoBehaviour
{
    [SerializeField] private MainMenu menu;

    [Header("Pages")]
    [SerializeField] private GameObject homePage;
    [SerializeField] private GameObject settingPage;
    [SerializeField] private GameObject tutorialPage;
    [SerializeField] private GameObject recipePage;
    [SerializeField] private GameObject clockInPage;

    [Header("Clock In page")]
    [SerializeField] private Button continueButton;      // greyed out when there is no save
    [SerializeField] private TMP_Text continueDetail;    // "Last: Slot 2 - Night 3" / "No saved shift yet"

    private GameObject current;

    private void Awake()
    {
        if (menu == null) menu = FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
    }

    private void OnEnable() => ShowHome();

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (current == homePage || current == clockInPage || current == null) Close();
        else ShowHome();
    }

    public bool HasClockInPage => clockInPage != null;

    // ---------- Button events ----------

    public void ShowHome() => Show(homePage);
    public void ShowSetting() => Show(settingPage);
    public void ShowTutorial() => Show(tutorialPage);
    public void ShowRecipe() => Show(recipePage);

    public void ShowClockIn()
    {
        RefreshClockIn();
        Show(clockInPage);
    }

    public void ClockInNewGame()
    {
        if (menu != null) menu.OnDoorNewGame();
    }

    public void ClockInContinue()
    {
        if (menu != null && SaveSystem.HasAnySave()) menu.OnDoorContinue();
    }

    public void Close()
    {
        if (menu != null) menu.Back();          // shows the 3D room again (walking)
        else gameObject.SetActive(false);
    }

    // ---------- Internal ----------

    private void RefreshClockIn()
    {
        int latest = SaveSystem.GetLatestSlot();
        bool hasSave = latest != GameProgress.NoSlot && SaveSystem.TryLoad(latest, out _);

        if (continueButton != null) continueButton.interactable = hasSave;
        if (continueDetail != null)
        {
            continueDetail.text = hasSave && SaveSystem.TryLoad(latest, out SaveData data)
                ? "Last played: Slot " + (latest + 1) + "  -  Night " + data.night
                : "No saved shift yet";
        }
    }

    private void Show(GameObject page)
    {
        if (page == null) return;
        current = page;
        SetActive(homePage, page);
        SetActive(settingPage, page);
        SetActive(tutorialPage, page);
        SetActive(recipePage, page);
        SetActive(clockInPage, page);
    }

    private static void SetActive(GameObject page, GameObject target)
    {
        if (page != null) page.SetActive(page == target);
    }
}
