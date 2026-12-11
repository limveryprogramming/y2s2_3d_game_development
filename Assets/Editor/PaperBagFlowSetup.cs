using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Editor tool: Tools > Game Loop > Setup Paper Bag Flow
// The paper bag now starts in the Kitchen instead of the FreezerRoom:
//   Kitchen: take the paper bag -> hold the FreezerRoom door (only opens while holding a bag)
//   FreezerRoom: hold left-click on each chicken to pack it -> 8/8 -> GetFood done, exit opens
// It sets up both scenes (opens them additively if needed, then saves them):
// Kitchen
//   - places one Paper Bag Prefab (+ KitchenPaperBag) near the FreezerRoom door, if the scene has none
//   - adds HeldBagDoorRequirement to the SceneDoor whose Target Scene is FreezerRoom
// FreezerRoom
//   - removes any paper bag lying in the room (the player brings it from the Kitchen)
//   - adds FullBagDoorRequirement to the exit SceneDoor and lets it open from GetFood (the bag decides)
//   - adds "FreezerObjective" with ObjectiveOnBagFilled (GetFood finishes when the bag is full)
// Safe to run again. A re-run keeps the Kitchen bag where you moved it.
public static class PaperBagFlowSetup
{
    const string KitchenScene = "Assets/Scenes/Kitchen.unity";
    const string FreezerScene = "Assets/Scenes/FreezerRoom.unity";
    const string BagPrefabPath = "Assets/Prefeb/Food Prefab/Paper Bag Prefab.prefab";
    const string FlagFile = "RunPaperBagFlow.flag";
    const string ObjectiveName = "FreezerObjective";

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (!File.Exists(FlagFile)) return;
        File.Delete(FlagFile);
        Debug.Log("[PaperBagFlow] flag found, running after the editor finishes loading");
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Tools/Game Loop/Setup Paper Bag Flow")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[PaperBagFlow] stop Play mode first"); return; }

        PaperBag bagPrefab = AssetDatabase.LoadAssetAtPath<PaperBag>(BagPrefabPath);
        if (bagPrefab == null) { Debug.LogError("[PaperBagFlow] no PaperBag at " + BagPrefabPath); return; }

        List<string> report = new List<string>();
        WithScene(KitchenScene, s => SetupKitchen(s, bagPrefab, report));
        WithScene(FreezerScene, s => SetupFreezer(s, report));
        AssetDatabase.SaveAssets();
        Debug.Log("[PaperBagFlow] done\n- " + string.Join("\n- ", report));
    }

    static void WithScene(string path, System.Action<Scene> work)
    {
        Scene scene = SceneManager.GetSceneByPath(path);
        bool opened = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened = true; }

        work(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
    }

    // ---------- Kitchen ----------

    static void SetupKitchen(Scene scene, PaperBag bagPrefab, List<string> report)
    {
        SceneDoor door = FindDoor(scene, "FreezerRoom");
        if (door == null) { report.Add("Kitchen: no SceneDoor with Target Scene = FreezerRoom, nothing done."); return; }

        if (door.GetComponent<HeldBagDoorRequirement>() == null)
        {
            Undo.AddComponent<HeldBagDoorRequirement>(door.gameObject);
            report.Add("Kitchen: \"" + door.name + "\" (to FreezerRoom) now only opens while holding a paper bag.");
        }

        List<PaperBag> bags = Find<PaperBag>(scene);
        if (bags.Count > 0)
        {
            foreach (PaperBag b in bags)
                if (b.GetComponent<KitchenPaperBag>() == null) Undo.AddComponent<KitchenPaperBag>(b.gameObject);
            report.Add("Kitchen: paper bag already in the scene, kept its position.");
            return;
        }

        GameObject bag = (GameObject)PrefabUtility.InstantiatePrefab(bagPrefab.gameObject, scene);
        Undo.RegisterCreatedObjectUndo(bag, "Create Kitchen Paper Bag");
        bag.name = "Paper Bag";
        bag.AddComponent<KitchenPaperBag>();

        // 1.5 m in front of the freezer door (towards the player / room), a bit to the side, on whatever is below
        Vector3 into = RoomDirection(scene, door.transform);
        Vector3 side = Vector3.Cross(Vector3.up, into);
        Vector3 pos = door.transform.position + into * 1.5f + side * 0.8f;
        bag.transform.position = SurfaceBelow(pos) + Vector3.up * 0.17f;
        report.Add("Kitchen: placed \"Paper Bag\" at " + bag.transform.position + " near the FreezerRoom door. Move it onto a table if you like.");
    }

    // which way is "into the room" from a door: towards the spawn point used when coming back from the FreezerRoom,
    // otherwise towards the Player
    static Vector3 RoomDirection(Scene scene, Transform door)
    {
        Vector3 target = door.position - door.forward;
        bool fromSpawn = false;
        foreach (PlayerSpawnPoint sp in Find<PlayerSpawnPoint>(scene))
        {
            if (new SerializedObject(sp).FindProperty("cameFromScene").stringValue != "FreezerRoom") continue;
            target = sp.transform.position;
            fromSpawn = true;
            break;
        }
        if (!fromSpawn)
        {
            foreach (PlayerController pc in Find<PlayerController>(scene)) { target = pc.transform.position; break; }
        }
        Vector3 d = target - door.position;
        d.y = 0f;
        return d.sqrMagnitude < 0.0001f ? Vector3.forward : d.normalized;
    }

    // ---------- FreezerRoom ----------

    static void SetupFreezer(Scene scene, List<string> report)
    {
        foreach (PaperBag b in Find<PaperBag>(scene))
        {
            report.Add("FreezerRoom: removed paper bag \"" + b.name + "\" (the player brings one from the Kitchen).");
            Undo.DestroyObjectImmediate(b.gameObject);
        }

        SceneDoor exit = FindDoor(scene, "Kitchen") ?? FindDoor(scene, "Hallway");
        if (exit == null) report.Add("FreezerRoom: no exit SceneDoor (Target Scene = Kitchen) found.");
        else
        {
            if (exit.GetComponent<FullBagDoorRequirement>() == null) Undo.AddComponent<FullBagDoorRequirement>(exit.gameObject);
            SerializedObject so = new SerializedObject(exit);
            so.FindProperty("lockMode").enumValueIndex = (int)SceneDoor.LockMode.ByObjective;
            so.FindProperty("openFromStage").enumValueIndex = (int)ObjectiveStage.GetFood;   // the full bag decides
            so.ApplyModifiedProperties();
            report.Add("FreezerRoom: exit \"" + exit.name + "\" only opens while holding a full bag.");
        }

        foreach (ObjectiveOnFoodPickup old in Find<ObjectiveOnFoodPickup>(scene))
        {
            Undo.RecordObject(old, "Disable ObjectiveOnFoodPickup");
            old.enabled = false;
            report.Add("FreezerRoom: disabled ObjectiveOnFoodPickup on \"" + old.name + "\".");
        }

        if (Find<ObjectiveOnBagFilled>(scene).Count == 0)
        {
            GameObject obj = new GameObject(ObjectiveName);
            SceneManager.MoveGameObjectToScene(obj, scene);
            Undo.RegisterCreatedObjectUndo(obj, "Create Freezer Objective");
            obj.AddComponent<ObjectiveOnBagFilled>();
            report.Add("FreezerRoom: added \"" + ObjectiveName + "\" (GetFood finishes when the bag is full).");
        }
    }

    // ---------- helpers ----------

    static SceneDoor FindDoor(Scene scene, string target)
    {
        foreach (SceneDoor d in Find<SceneDoor>(scene))
            if (d.TargetScene == target) return d;
        return null;
    }

    static List<T> Find<T>(Scene scene) where T : Component
    {
        List<T> list = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
            list.AddRange(root.GetComponentsInChildren<T>(true));
        return list;
    }

    static Vector3 SurfaceBelow(Vector3 point)
    {
        Physics.SyncTransforms();
        Vector3 from = point + Vector3.up * 1.2f;   // below the ceiling, above a table
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        return point;
    }
}
