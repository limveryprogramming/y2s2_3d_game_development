using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// summary
// Main menu: Start Game / Settings / Exit, plus switching between panels.
// Hook each button's OnClick to the matching public method below.
public class MainMenu : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] GameObject mainPanel;        // The Play / Settings / Quit buttons
    [SerializeField] GameObject levelPanel;       // Scene selection menu
    [SerializeField] GameObject settingsPanel;    // Sound settings
    [SerializeField] GameObject quitConfirmPanel; // Quit confirmation (optional)

    [Header("Start Game")]
    [SerializeField] string startSceneName = "Kitchen"; // Must be in Build Settings

    void Start()
    {
        ShowMain();
    }

    void Update()
    {
        // Esc: go back to the main panel
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Back();
        }
    }

    // ---------- Button events ----------

    // Start Game button: loads the first gameplay scene.
    public void OnStartGame()
    {
        SceneManager.LoadScene(startSceneName);
    }

    // Play button: opens the scene selection menu.
    public void OnPlay() => ShowOnly(levelPanel);

    // Settings button: opens the sound settings.
    public void OnSettings() => ShowOnly(settingsPanel);

    // Quit button: shows the confirmation panel first, or quits directly if there is none.
    public void OnQuit()
    {
        if (quitConfirmPanel != null) ShowOnly(quitConfirmPanel);
        else OnConfirmQuit();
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

    void ShowMain() => ShowOnly(mainPanel);

    // Enable the target panel and disable all the others
    void ShowOnly(GameObject target)
    {
        // Unassigned panels are skipped
        if (mainPanel != null) mainPanel.SetActive(mainPanel == target);
        if (levelPanel != null) levelPanel.SetActive(levelPanel == target);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == target);
        if (quitConfirmPanel != null) quitConfirmPanel.SetActive(quitConfirmPanel == target);
    }
}
