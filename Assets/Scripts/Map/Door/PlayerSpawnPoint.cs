using UnityEngine;

// summary
// Where the player appears when entering this scene from another one.
// Put an empty object next to each door (a little in front of it, facing into the room),
// add this script and type the scene the player comes FROM.
//   Hallway: one point at the StoreRoom door (Came From Scene = StoreRoom),
//            one at the FreezerRoom door (FreezerRoom), one at the Kitchen door (Kitchen).
//   StoreRoom: one point at its door (Came From Scene = Hallway).
// If no point matches (first scene of the game, or pressing Play in the editor),
// the player stays where it was placed in the scene.
// The blue arrow in the Scene view shows which way the player will face.
public class PlayerSpawnPoint : MonoBehaviour
{
    [SerializeField] private string cameFromScene;

    private void Start()
    {
        if (string.IsNullOrEmpty(cameFromScene) || SceneTravel.FromScene != cameFromScene) return;

        PlayerController player = FindAnyObjectByType<PlayerController>();
        if (player == null)
        {
            Debug.LogWarning(name + ": no PlayerController in the scene, cannot place the player.", this);
            return;
        }

        player.transform.SetPositionAndRotation(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.3f);
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position, transform.forward);
    }
}
