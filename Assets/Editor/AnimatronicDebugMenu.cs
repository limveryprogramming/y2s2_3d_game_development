using System.Reflection;
using UnityEditor;
using UnityEngine;

// summary
// Play-mode testing helpers for animatronics (Tools > Animatronic > ...).
// Test Jumpscare: the selected animatronic (or the first active one) jumpscares right now,
//                 in slow motion so the camera shot can be checked. Reset Time Scale puts the speed back.
public static class AnimatronicDebugMenu
{
    private const float SlowMotion = 0.25f;

    [MenuItem("Tools/Animatronic/Test Jumpscare (slow motion) %#j")]
    private static void TestJumpscare()
    {
        AnimatronicBase target = FindTarget();
        if (target == null)
        {
            Debug.LogWarning("Test Jumpscare: no animatronic found in the scene.");
            return;
        }

        Time.timeScale = SlowMotion;
        MethodInfo method = typeof(AnimatronicBase).GetMethod("TestJumpscare", BindingFlags.Instance | BindingFlags.NonPublic);
        method.Invoke(target, null);
        Debug.Log("Test Jumpscare on " + target.name + " at " + SlowMotion + "x speed (Tools > Animatronic > Reset Time Scale to undo).", target);
    }

    [MenuItem("Tools/Animatronic/Test Jumpscare (slow motion) %#j", true)]
    private static bool CanTestJumpscare()
    {
        return Application.isPlaying;
    }

    [MenuItem("Tools/Animatronic/Reset Time Scale %#k")]
    private static void ResetTimeScale()
    {
        Time.timeScale = 1f;
    }

    private static AnimatronicBase FindTarget()
    {
        if (Selection.activeGameObject != null)
        {
            AnimatronicBase selected = Selection.activeGameObject.GetComponentInParent<AnimatronicBase>();
            if (selected != null) return selected;
        }
        return Object.FindAnyObjectByType<AnimatronicBase>();
    }
}
