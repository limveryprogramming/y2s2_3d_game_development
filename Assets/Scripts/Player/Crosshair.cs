using UnityEngine;
using UnityEngine.UI;

// summary
// The dot in the middle of the screen (PlayerUI > Crosshair).
// It hides while the hold ring is filling (holding food, a door, the electric device)
// and comes back as soon as the ring is empty again.
// Hold Ring empty = finds the Image called "HoldRing" automatically.
[RequireComponent(typeof(Image))]
public class Crosshair : MonoBehaviour
{
    [SerializeField] private Image holdRing;

    private Image dot;

    private void Awake()
    {
        dot = GetComponent<Image>();

        if (holdRing == null)
        {
            foreach (Image img in FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (img.name == "HoldRing") { holdRing = img; break; }
            }
        }
    }

    // LateUpdate: runs after the player / doors set the ring for this frame
    private void LateUpdate()
    {
        bool ringShowing = holdRing != null && holdRing.isActiveAndEnabled && holdRing.fillAmount > 0f;
        dot.enabled = !ringShowing;
    }
}
