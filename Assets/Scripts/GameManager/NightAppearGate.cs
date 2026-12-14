using UnityEngine;

// summary
// Shows a decoration only from a certain night onward (e.g. the Bearly statue in the Hallway from Night 3),
// and only once the night has reached a certain step (default: after the Kitchen, Turn Off Power).
// It does nothing else: no AI, no jumpscare, just on or off.
// The check runs when the scene loads, so the Hallway shows it when the player comes back after the Kitchen.
//
// Put it on the object to hide (e.g. BearlySetup) and set First Night.
// Checked in Start, so AnimatronicLevelManager's Test Night (set in Awake) is already applied.
// Start runs before the first frame is drawn, so the object never flashes on screen.
public class NightAppearGate : MonoBehaviour
{
    [Tooltip("The first night this object shows up. Earlier nights it is hidden.")]
    [Min(1)]
    [SerializeField] private int firstNight = 3;

    [Tooltip("On that night, it only shows once the night reaches this step. Go To Store Room = from the start of the night.")]
    [SerializeField] private ObjectiveStage appearFromStage = ObjectiveStage.TurnOffPower;

    [Tooltip("Optional: hide these objects instead of this one. Empty = hide this GameObject.")]
    [SerializeField] private GameObject[] targets;

    private void Start()
    {
        bool show = GameProgress.CurrentNight >= firstNight
            && !NightObjective.IsBefore(NightObjective.Stage, appearFromStage);

        if (targets == null || targets.Length == 0)
        {
            gameObject.SetActive(show);
            return;
        }

        foreach (GameObject target in targets)
        {
            if (target != null) target.SetActive(show);
        }
    }
}
