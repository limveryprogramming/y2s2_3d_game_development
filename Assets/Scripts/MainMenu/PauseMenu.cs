using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Pause menu: Esc toggles pause. Resume / Return Menu / Save Game buttons.
public class PauseMenu : MonoBehaviour
{
    [SerializeField] GameObject pausePanel;            // PauseMenuCanvas
    [SerializeField] GameObject loadPanel;             // LoadMenuCanvas
    [SerializeField] string mainMenuScene = "MainMenu";

    bool isPaused;

    void Start() => SetPaused(false);

    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

        // Esc on the load menu goes back to the pause menu
        if (loadPanel != null && loadPanel.activeSelf)
        {
            loadPanel.SetActive(false);
            pausePanel.SetActive(true);
        }
        else
        {
            SetPaused(!isPaused);
        }
    }

    // Resume button
    public void Resume() => SetPaused(false);

    // Return Menu button
    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f; // otherwise the main menu stays frozen
        SceneManager.LoadScene(mainMenuScene);
    }

    // Save Game button
    public void OpenLoadMenu()
    {
        pausePanel.SetActive(false);
        if (loadPanel != null) loadPanel.SetActive(true);
    }

    void SetPaused(bool paused)
    {
        isPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        pausePanel.SetActive(paused);
        if (!paused && loadPanel != null) loadPanel.SetActive(false);

        // PlayerController locks the cursor, so free it while paused
        Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = paused;
    }
}