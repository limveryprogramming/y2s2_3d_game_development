using System.Collections.Generic;
using UnityEngine;

// summary
// Makes the room lights strobe when an animatronic jumpscares the player, in rooms WITHOUT PowerLights
// (for example the Kitchen). The StoreRoom does not need it: PowerLights already does the same flicker there.
// It listens to every AnimatronicBase.Jumpscared event in the scene; the animatronics do not know about it.
//
// Put it on any object in the room (for example KitchenManager), or run Tools > Lighting > Setup Room Lights.
// - Lights empty = every Point / Spot light in the scene (Directional lights are left alone).
public class JumpscareLights : MonoBehaviour
{
    [Tooltip("Empty = every Point / Spot light in the scene.")]
    [SerializeField] private Light[] lights;
    [SerializeField] private JumpscareFlicker flicker = new JumpscareFlicker();

    private float[] baseIntensity;
    private AnimatronicBase[] animatronics;

    private void Awake()
    {
        if (lights == null || lights.Length == 0) lights = FindRoomLights();

        baseIntensity = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) baseIntensity[i] = lights[i].intensity;
        }

        animatronics = FindObjectsByType<AnimatronicBase>(FindObjectsInactive.Include);
        if (lights.Length == 0) Debug.LogWarning(name + ": JumpscareLights found no lights to control.", this);
    }

    private void OnEnable()
    {
        foreach (AnimatronicBase a in animatronics)
        {
            if (a != null) a.Jumpscared += HandleJumpscare;
        }
    }

    private void OnDisable()
    {
        foreach (AnimatronicBase a in animatronics)
        {
            if (a != null) a.Jumpscared -= HandleJumpscare;
        }
    }

    private void HandleJumpscare()
    {
        if (!flicker.IsEnabled || flicker.IsPlaying) return;
        flicker.Begin(lights.Length);
    }

    // LateUpdate: wins over any other script that changed the lights this frame
    private void LateUpdate()
    {
        flicker.Tick(lights, baseIntensity, Time.deltaTime);
    }

    private static Light[] FindRoomLights()
    {
        List<Light> result = new List<Light>();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            if (l.type != LightType.Directional && !JumpscareFaceLight.IsFaceLight(l)) result.Add(l);
        }
        return result.ToArray();
    }
}
