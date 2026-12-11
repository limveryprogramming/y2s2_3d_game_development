using UnityEditor;
using UnityEngine;

// summary
// Play-mode testing only: Tools > Game Loop > Debug Stage > ...
// Jumps the night objective straight to a step, so a room can be tested without playing the whole night
// (e.g. press Play in the Kitchen, then "GetFood" to unlock the FreezerRoom door).
// Doors with Lock Mode = ByObjective update right away.
public static class ObjectiveDebugMenu
{
    const string Root = "Tools/Game Loop/Debug Stage/";

    [MenuItem(Root + "GetFood (open FreezerRoom door)")] static void GetFood() { Force(ObjectiveStage.GetFood); }
    [MenuItem(Root + "Cook")]                            static void Cook() { Force(ObjectiveStage.Cook); }
    [MenuItem(Root + "TurnOffPower")]                    static void TurnOffPower() { Force(ObjectiveStage.TurnOffPower); }
    [MenuItem(Root + "Exit")]                            static void Exit() { Force(ObjectiveStage.Exit); }

    [MenuItem(Root + "GetFood (open FreezerRoom door)", true)]
    [MenuItem(Root + "Cook", true)]
    [MenuItem(Root + "TurnOffPower", true)]
    [MenuItem(Root + "Exit", true)]
    static bool InPlayMode() { return EditorApplication.isPlaying; }

    // gives the player a new Paper Bag Prefab straight into the bag slot (to check how it looks in the hand)
    [MenuItem("Tools/Game Loop/Debug Stage/Give Paper Bag To Player")]
    static void GiveBag()
    {
        PlayerCameraPointerScript pointer = Object.FindAnyObjectByType<PlayerCameraPointerScript>();
        PaperBag prefab = AssetDatabase.LoadAssetAtPath<PaperBag>("Assets/Prefeb/Food Prefab/Paper Bag Prefab.prefab");
        if (pointer == null || prefab == null) { Debug.LogWarning("[Debug] no player or no Paper Bag Prefab"); return; }
        if (pointer.HeldBag != null) { Debug.Log("[Debug] the player already has a bag"); return; }
        pointer.GiveFood(Object.Instantiate(prefab).gameObject);
    }

    [MenuItem("Tools/Game Loop/Debug Stage/Give Paper Bag To Player", true)]
    static bool InPlayMode2() { return EditorApplication.isPlaying; }

    static void Force(ObjectiveStage stage)
    {
        NightObjective.ForceStage(stage);
        Debug.Log("[Debug] objective stage forced to " + stage);
    }
}
