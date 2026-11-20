using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Moves the player from one room (scene) to another and remembers what crosses over.
// Static, so the data survives the scene change.
//
// - FromScene: the scene the player just left. PlayerSpawnPoint uses it to put the player
//   at the right door (coming back from StoreRoom -> stand at the StoreRoom door in the Hallway).
// - CarriedFood: the food the player was holding. The food object itself is destroyed with the old scene,
//   so only its FoodData is kept and HeldFoodCarrier spawns it again in the new scene.
// - Leaving: fires right BEFORE the old scene unloads, so other scripts can save what they need.
// - RetryCurrentScene(): after a fail (jumpscare) the room is loaded again, the player stands at the door
//   they came in through and holds the same food they came in with. NightObjective is NOT touched,
//   so the player retries the step they were on.
public static class SceneTravel
{
    public static string FromScene { get; private set; }
    public static FoodData CarriedFood { get; set; }

    // the food the player had when entering the current room (given back on a retry)
    public static FoodData EntryFood { get; private set; }
    public static bool IsTravelling { get; private set; }

    public static event Action<string> Leaving;     // argument = the scene being loaded

    // Load a scene. Returns false if it is not in Scenes In Build.
    public static bool Go(string targetScene)
    {
        if (IsTravelling) return false;

        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogError("[Travel] scene \"" + targetScene + "\" is not in Scenes In Build (File > Build Profiles).");
            return false;
        }

        FromScene = SceneManager.GetActiveScene().name;
        IsTravelling = true;
        Leaving?.Invoke(targetScene);
        EntryFood = CarriedFood;

        Load(targetScene);
        return true;
    }

    // Load the current room again for a retry. FromScene stays the same, so the player spawns at the same door.
    public static void RetryCurrentScene()
    {
        if (IsTravelling) return;

        IsTravelling = true;
        CarriedFood = EntryFood;
        Load(SceneManager.GetActiveScene().name);
    }

    private static void Load(string scene)
    {
        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        op.completed += _ => IsTravelling = false;
    }

    // Forget everything (new night / back to the main menu)
    public static void Clear()
    {
        FromScene = null;
        CarriedFood = null;
        EntryFood = null;
        IsTravelling = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Clear();
        Leaving = null;
    }
}
