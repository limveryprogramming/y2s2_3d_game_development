using UnityEngine;
using UnityEngine.InputSystem;

//Summary
//Main menu: Play / Settings / Quit, plus switching between panels.
//Hook each button's OnClick to the matching public method below.
public class MainMenu : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] GameObject mainPanel;        // The Play / Settings / Quit buttons
    [SerializeField] GameObject levelPanel;       // Scene selection menu
    [SerializeField] GameObject settingsPanel;    // Sound settings
    [SerializeField] GameObject quitConfirmPanel; // Quit confirmation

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

    // Play button: opens the scene selection menu.</summary>
    public void OnPlay() => ShowOnly(levelPanel);

    // Settings button: opens the sound settings.</summary>
    public void OnSettings() => ShowOnly(settingsPanel);

    // Quit button: shows the confirmation panel first.</summary>
    public void OnQuit() => ShowOnly(quitConfirmPanel);

    // "Quit" button inside the confirmation panel.</summary>
    public void OnConfirmQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // "Back" / "Cancel" buttons in the sub-panels.</summary>
    public void Back() => ShowMain();

    // ---------- Internal ----------

    void ShowMain() => ShowOnly(mainPanel);

    // Enable the target panel and disable all the others
    void ShowOnly(GameObject target)
    {
        mainPanel.SetActive(mainPanel == target);
        levelPanel.SetActive(levelPanel == target);
        settingsPanel.SetActive(settingsPanel == target);
        quitConfirmPanel.SetActive(quitConfirmPanel == target);
    }
}
