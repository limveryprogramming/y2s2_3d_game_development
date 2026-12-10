using UnityEngine;
using UnityEngine.InputSystem;

// summary
// The tablet panel (on MainMenuCanvas): white tablet screen with a Home page
// (Setting / Tutorial / Recipe buttons + Close) and one page per button with a Return button.
// - Opens on Home every time (MainMenu.OnTablet shows this panel).
// - Return / Esc on a page -> Home.  Close / Esc on Home -> back to walking (MainMenu.Back).
// Built by Tools > Main Menu > Build Tablet; the pages are empty for now, fill them in later.
public class TabletMenu : MonoBehaviour
{
    [SerializeField] private MainMenu menu;

    [Header("Pages")]
    [SerializeField] private GameObject homePage;
    [SerializeField] private GameObject settingPage;
    [SerializeField] private GameObject tutorialPage;
    [SerializeField] private GameObject recipePage;

    private void Awake()
    {
        if (menu == null) menu = FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
    }

    private void OnEnable() => ShowHome();

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (homePage != null && !homePage.activeSelf) ShowHome();
        else Close();
    }

    // ---------- Button events ----------

    public void ShowHome() => Show(homePage);
    public void ShowSetting() => Show(settingPage);
    public void ShowTutorial() => Show(tutorialPage);
    public void ShowRecipe() => Show(recipePage);

    public void Close()
    {
        if (menu != null) menu.Back();          // shows the 3D room again (walking)
        else gameObject.SetActive(false);
    }

    // ---------- Internal ----------

    private void Show(GameObject page)
    {
        if (page == null) return;
        SetActive(homePage, page);
        SetActive(settingPage, page);
        SetActive(tutorialPage, page);
        SetActive(recipePage, page);
    }

    private static void SetActive(GameObject page, GameObject target)
    {
        if (page != null) page.SetActive(page == target);
    }
}
