using UnityEngine;

// summary
// Shows a decoration only from a certain night onward (e.g. the Bearly statue in the Hallway from Night 3).
// It does nothing else: no AI, no jumpscare, just on or off for the whole night.
//
// Put it on the object to hide (e.g. BearlySetup) and set First Night.
// Checked in Start, so AnimatronicLevelManager's Test Night (set in Awake) is already applied.
// Start runs before the first frame is drawn, so the object never flashes on screen.
public class NightAppearGate : MonoBehaviour
{
    [Tooltip("The first night this object shows up. Earlier nights it is hidden.")]
    [Min(1)]
    [SerializeField] private int firstNight = 3;

    [Tooltip("Optional: hide these objects instead of this one. Empty = hide this GameObject.")]
    [SerializeField] private GameObject[] targets;

    private void Start()
    {
        bool show = GameProgress.CurrentNight >= firstNight;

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
