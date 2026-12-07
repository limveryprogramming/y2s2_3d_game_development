using UnityEngine;

// summary
// Put on an object in the 3D menu room (the tall cabinet, the door).
// When the player is within Show Distance, its MenuOption words fade in; further away they fade out.
public class MenuStation : MonoBehaviour
{
    [SerializeField] private MenuOption[] options;
    [SerializeField] private Transform player;          // empty = Camera.main
    [SerializeField, Min(0f)] private float showDistance = 4.5f;
    [SerializeField, Min(0.01f)] private float fadeTime = 0.35f;

    private float visibility;

    private void Update()
    {
        Transform target = player != null ? player : (Camera.main != null ? Camera.main.transform : null);
        if (target == null) return;

        // horizontal distance only, so the height of the camera does not matter
        Vector3 d = target.position - transform.position;
        d.y = 0f;
        bool near = d.sqrMagnitude <= showDistance * showDistance;

        visibility = Mathf.MoveTowards(visibility, near ? 1f : 0f, Time.deltaTime / fadeTime);
        foreach (MenuOption option in options)
        {
            if (option != null) option.Visibility = visibility;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, showDistance);
    }
}
