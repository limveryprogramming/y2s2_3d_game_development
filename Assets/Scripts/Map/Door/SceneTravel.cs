using System;
using System.Collections.Generic;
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

    // what is inside the paper bag the player was holding (null = not holding a bag)
    public static List<FoodData> CarriedBag { get; set; }

    // the food the player had when entering the current room (given back on a retry)
    public static FoodData EntryFood { get; private set; }
    public static List<FoodData> EntryBag { get; private set; }
    public static bool IsTravelling { get; private set; }

    // rooms the player has walked out of tonight (cleared when a new night starts, see GameProgress).
    // SceneDoor uses it to lock a room after the player leaves it, e.g. the FreezerRoom can only be visited once a night.
    private static readonly HashSet<string> leftRooms = new HashSet<string>();

    public static bool HasLeft(string scene)
    {
        return !string.IsNullOrEmpty(scene) && leftRooms.Contains(scene);
    }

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
        leftRooms.Add(FromScene);
        IsTravelling = true;
        Leaving?.Invoke(targetScene);
        EntryFood = CarriedFood;
        EntryBag = CopyBag(CarriedBag);

        Load(targetScene);
        return true;
    }

    // Load the current room again for a retry. FromScene stays the same, so the player spawns at the same door.
    public static void RetryCurrentScene()
    {
        if (IsTravelling) return;

        IsTravelling = true;
        CarriedFood = EntryFood;
        CarriedBag = CopyBag(EntryBag);
        Load(SceneManager.GetActiveScene().name);
    }

    private static List<FoodData> CopyBag(List<FoodData> bag)
    {
        return bag == null ? null : new List<FoodData>(bag);
    }

    // fade to black -> load -> fade back in (ScreenFader). IsTravelling stays true until the screen is clear again,
    // so a door cannot be used twice during the transition.
    private static void Load(string scene)
    {
        ScreenFader.LoadScene(scene, () => IsTravelling = false);
    }

    // Forget everything (new night / back to the main menu). Also unlocks rooms locked by SceneDoor's Lock After Left.
    public static void Clear()
    {
        FromScene = null;
        CarriedFood = null;
        EntryFood = null;
        CarriedBag = null;
        EntryBag = null;
        leftRooms.Clear();
        IsTravelling = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Clear();
        Leaving = null;
    }
}
