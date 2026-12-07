using UnityEditor;
using UnityEngine;

// summary
// Fixes animation FBX files exported from Maya with the skeleton inside an extra group
// (e.g. "sheep jumpscare solo.fbx": group25/Character1_Hips/...).
// The character models (e.g. sheepy.fbx) have Character1_Hips at the top, so those keys would point at
// "group25/Character1_Hips/..." which does not exist on the model -> the animation moves nothing.
//
// On import, every curve whose path goes through a group before Character1_Hips is moved to start at
// Character1_Hips, so the clip lines up with the model again. Only FBX files in Assets/Animation are touched.
// If a file still looks wrong: right-click it > Reimport.
public class AnimationRootGroupFix : AssetPostprocessor
{
    private const string Folder = "Assets/Animation/";
    private const string RootBone = "Character1_Hips";

    // bump this to make Unity reimport the animation FBX files with the new rule
    public override uint GetVersion() { return 1; }

    private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
    {
        if (!assetPath.StartsWith(Folder)) return;

        int moved = 0;

        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            string newPath = StripGroups(binding.path);
            if (newPath == binding.path) continue;

            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            AnimationUtility.SetEditorCurve(clip, binding, null);

            EditorCurveBinding fixedBinding = binding;
            fixedBinding.path = newPath;
            AnimationUtility.SetEditorCurve(clip, fixedBinding, curve);
            moved++;
        }

        if (moved > 0)
            Debug.Log("[AnimationRootGroupFix] " + assetPath + ": moved " + moved + " curves to start at " + RootBone);
    }

    // "group25/Character1_Hips/Character1_Spine3" -> "Character1_Hips/Character1_Spine3"
    private static string StripGroups(string path)
    {
        int index = path.IndexOf("/" + RootBone);
        if (index < 0) return path;

        string rest = path.Substring(index + 1);
        // only a real "Character1_Hips" segment, not e.g. "Character1_HipsTwist"
        if (rest.Length > RootBone.Length && rest[RootBone.Length] != '/') return path;
        return rest;
    }
}
