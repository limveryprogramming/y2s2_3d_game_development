using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Tools > Animatronic > Add Jumpscare Camera + Light
// Gives every animatronic a "JumpscareCamera" and a "JumpscareLight" child in the Hierarchy, so the jumpscare
// light can be moved and tuned by hand in the Scene view (AnimatronicBase uses them instead of making its own).
// - Every prefab in Assets with an animatronic on it: changed and saved right away.
// - The open scene(s): animatronics that are not part of a prefab (e.g. KeyKey in the Kitchen). Save the scene after.
// Animatronics that already have both are left alone, so it is safe to run more than once.
public static class JumpscareRigTools
{
    [MenuItem("Tools/Animatronic/Add Jumpscare Camera + Light")]
    private static void AddToAll()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Stop Play mode first, then run Tools > Animatronic > Add Jumpscare Camera + Light.");
            return;
        }

        List<string> changed = new List<string>();
        AddToPrefabs(changed);
        AddToOpenScenes(changed);

        if (changed.Count == 0)
        {
            Debug.Log("[JumpscareRigTools] every animatronic already has a JumpscareCamera and JumpscareLight.");
            return;
        }
        Debug.Log("[JumpscareRigTools] added JumpscareCamera + JumpscareLight to:\n- " + string.Join("\n- ", changed)
            + "\nSelect a JumpscareLight in the Hierarchy to move it. Save the scene if a scene object is listed.");
    }

    private static void AddToPrefabs(List<string> changed)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<AnimatronicBase>(true) == null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            bool dirty = false;
            foreach (AnimatronicBase a in root.GetComponentsInChildren<AnimatronicBase>(true))
            {
                // an animatronic from a nested prefab is done in its own prefab
                if (PrefabUtility.IsPartOfPrefabInstance(a)) continue;
                if (a.EditorAddJumpscareCameraAndLight())
                {
                    dirty = true;
                    changed.Add(path + " (" + a.name + ")");
                }
            }

            if (dirty) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void AddToOpenScenes(List<string> changed)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (GameObject top in scene.GetRootGameObjects())
            {
                foreach (AnimatronicBase a in top.GetComponentsInChildren<AnimatronicBase>(true))
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(a)) continue;   // done in its prefab above
                    if (!a.EditorAddJumpscareCameraAndLight()) continue;
                    EditorSceneManager.MarkSceneDirty(scene);
                    changed.Add(scene.name + " scene (" + a.name + ")");
                }
            }
        }
    }
}
