using System.Collections;
using UnityEngine;

// summary
// When the player fails (an animatronic jumpscares them, NightManager.NightFailed),
// wait a moment for the jumpscare, then retry the CURRENT mission step:
// - NightObjective stays on the same stage (nothing done so far is lost, e.g. power stays on).
//   Exception: dying in the FreezerRoom puts Get Food back, because the bag and the rack are reset too.
// - The room is loaded again, the player stands at the door they came in through,
//   holding the same food they came in with (SceneTravel.RetryCurrentScene).
// - Nothing is saved; saving only happens after the exit.
//
// Put it on the GameManager prefab next to NightManager.
public class NightFailRestart : MonoBehaviour
{
    [SerializeField] private NightManager nightManager;

    [Tooltip("Seconds to wait after the jumpscare before the room reloads.")]
    [SerializeField] private float restartDelay = 3f;

    [Tooltip("Optional: shown during the wait (for example a \"YOU DIED\" panel on PlayerUI).")]
    [SerializeField] private GameObject failScreen;

    private bool restarting;

    // the mission step when this room was loaded (the FreezerRoom retry goes back to it, see RestartRoutine)
    private ObjectiveStage stageAtRoomStart;

    private void Awake()
    {
        stageAtRoomStart = NightObjective.Stage;

        if (nightManager == null) nightManager = GetComponent<NightManager>();
        if (nightManager == null) Debug.LogError(name + ": no NightManager found, failing will not restart the step.", this);
        if (failScreen != null) failScreen.SetActive(false);
    }

    private void OnEnable()
    {
        if (nightManager != null) nightManager.NightFailed += HandleNightFailed;
    }

    private void OnDisable()
    {
        if (nightManager != null) nightManager.NightFailed -= HandleNightFailed;
    }

    private void HandleNightFailed()
    {
        if (restarting) return;
        StartCoroutine(RestartRoutine());
    }

    private IEnumerator RestartRoutine()
    {
        restarting = true;
        if (failScreen != null) failScreen.SetActive(true);

        yield return new WaitForSecondsRealtime(restartDelay);

        Debug.Log("[Night] failed, retrying step " + NightObjective.Stage);

        // failed at 6 AM (KeyKey's order was not done in time): retrying Cook at 6 AM would leave no time,
        // so the shift starts again at 12 AM when the Kitchen loads.
        // Died in the Kitchen while cooking: the shift starts again at 12 AM too, so the retry
        // gets the full night instead of continuing from the time of death.
        if (NightObjective.Stage == ObjectiveStage.Cook && (NightClock.IsOver || nightManager.IsShiftStartScene))
        {
            Debug.Log("[Night] failed during the shift, the clock restarts at 12 AM");
            NightClock.Reset();
        }

        // FreezerRoom: the bag comes back as it was at the door (usually empty) and the rack is full again,
        // so Get Food must be done again too. Otherwise the bag cannot collect chicken any more
        // (left-click would swap the bag for the chicken instead of putting it in).
        if (FreezerNightGate.InFreezerScene && stageAtRoomStart == ObjectiveStage.GetFood &&
            NightObjective.Stage != ObjectiveStage.GetFood)
        {
            Debug.Log("[Night] died in the FreezerRoom, Get Food starts again");
            NightObjective.ForceStage(ObjectiveStage.GetFood);
        }

        SceneTravel.RetryCurrentScene();
    }
}
