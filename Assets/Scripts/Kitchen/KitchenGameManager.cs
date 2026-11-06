using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Game Manager for the Kitchen scene (where KeyKey is located)
public class KitchenGameManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] OrderManager orderManager;     // KeyKey controller
    [SerializeField] GameObject gameOverCanvas;

    [Header("Time")]
    [SerializeField] int startTime = 360;           // Set the starting time to 360 seconds
    [SerializeField] int totalNights = 5;

    [Header("Game Over")]
    [SerializeField] float gameOverDelay = 2f;      // Wait for the jumpscare animation to finish before showing the Game Over Canvas

    [Header("Events (For UI Integration)")]
    public UnityEvent<int> onTimeChanged;            // Sends the remaining time in seconds
    public UnityEvent<int> onNightCompleted;         // Sends the new night number
    public UnityEvent onAllNightsCompleted;

    const string NightKey = "KeyKey_Night";

    public int CurrentNight { get; private set; }
    public int TimeLeft { get; private set; }

    // 12 AM to 6 AM: 360 seconds represents 6 hours, with 60 seconds per hour
    public string ClockText
    {
        get
        {
            int h = Mathf.Clamp((startTime - TimeLeft) * 6 / startTime, 0, 6);
            return (h == 0 ? 12 : h) + " AM";
        }
    }

    Coroutine timerRoutine;
    bool isGameOver;

    void Start()
    {
        CurrentNight = PlayerPrefs.GetInt(NightKey, 1);
        gameOverCanvas.SetActive(false);

        // A jumpscare is triggered if KeyKey's anger gets too high or if the required tasks are not completed before time runs out.
        orderManager.onJumpScare.AddListener(HandleJumpScare);

        BeginNight();
    }

    void OnDestroy()
    {
        if (orderManager != null) orderManager.onJumpScare.RemoveListener(HandleJumpScare);
    }

    // ---------- Start the night and set the timer to 360 seconds ----------
    void BeginNight()
    {
        isGameOver = false;
        TimeLeft = startTime;

        orderManager.StartNight(CurrentNight);

        if (timerRoutine != null) StopCoroutine(timerRoutine);
        timerRoutine = StartCoroutine(TimerRoutine());
    }

    // ---------- Check whether the timer has reached zero ----------
    IEnumerator TimerRoutine()
    {
        onTimeChanged?.Invoke(TimeLeft);

        while (TimeLeft > 0)
        {
            yield return new WaitForSeconds(1f);
            TimeLeft--;                          // Decrease the remaining time by 1 second
            onTimeChanged?.Invoke(TimeLeft);
        }

        OnTimeFinished();
    }

    // ---------- Check whether the player has completed the chef tasks ----------
    void OnTimeFinished()
    {
        if (orderManager.HasFinishedChefTasks) CompleteNight();   // Yes -> Complete the night
        else orderManager.ForceJumpScare();                       // No -> Trigger a jumpscare
    }

    // ---------- Increase the night number by 1 ----------
    void CompleteNight()
    {
        orderManager.StopNight();

        CurrentNight++;
        PlayerPrefs.SetInt(NightKey, CurrentNight);
        PlayerPrefs.Save();

        if (CurrentNight > totalNights) onAllNightsCompleted?.Invoke();
        else onNightCompleted?.Invoke(CurrentNight);
    }

    // ---------- Handle jumpscare and show the Game Over Canvas ----------
    void HandleJumpScare()
    {
        if (isGameOver) return;
        isGameOver = true;

        if (timerRoutine != null) StopCoroutine(timerRoutine);
        StartCoroutine(ShowGameOverRoutine());
    }

    IEnumerator ShowGameOverRoutine()
    {
        yield return new WaitForSeconds(gameOverDelay);
        gameOverCanvas.SetActive(true);

        // Unlock and show the cursor so players can click buttons in first-person gameplay.
        // Remove these two lines if the game does not use first-person controls.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // ---------- Button Functions ----------

    // "Next Night" button on the Night Complete screen
    public void StartNextNight() => BeginNight();


    // "Retry" button on the Game Over Canvas
    public void RetryNight()                        
    {
        gameOverCanvas.SetActive(false);
        BeginNight();
    }

    public void ResetProgress()
    {
        PlayerPrefs.DeleteKey(NightKey);
        CurrentNight = 1;
    }
}