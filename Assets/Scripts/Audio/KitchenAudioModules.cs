using System;
using UnityEngine;

/// <summary>
/// Modular fryer sound cues and ambient/sizzle loop tuning stored inside GameAudioLibrary.
/// </summary>
[Serializable]
public class FryerAudioModule
{
    [Header("One-Shots")]
    [Tooltip("Played when pouring oil from the oil bottle into the fryer.")]
    public SoundCue pourOil = SoundCue.Create3D(1f);

    [Tooltip("Played at the oil surface when food drops into the fryer (volume scales with drop speed).")]
    public SoundCue oilSplash = SoundCue.Create3D(1f);

    [Tooltip("Played when freshly fried food is lifted/taken out of the oil.")]
    public SoundCue takeFoodOutOfOil = SoundCue.Create3D(0.9f);

    [Tooltip("Played when toggling the fryer fire switch on or off.")]
    public SoundCue powerToggle = SoundCue.Create3D(0.85f);

    [Tooltip("Played when a food item finishes frying.")]
    public SoundCue fryFinished = SoundCue.Create3D(0.85f);

    [Tooltip("Played when food burns / overcooks.")]
    public SoundCue foodBurnt = SoundCue.Create3D(0.9f);

    [Tooltip("Played when turning the fryer fire on without oil.")]
    public SoundCue dryFire = SoundCue.Create3D(1f);

    [Tooltip("Played when invalid / unbattered food is dropped into the fryer.")]
    public SoundCue reject = SoundCue.Create3D(0.9f);

    [Header("Ambient Oil & Frying Loops")]
    [Tooltip("Continuously loops while the fryer has oil and fire is ON.")]
    public SoundCue ambientHotOilLoop = SoundCue.Create3D(0.75f);

    [Tooltip("Volume multiplier for ambientHotOilLoop when oil is hot but empty.")]
    [Range(0f, 1.5f)]
    public float idleOilVolumeScale = 0.45f;

    [Tooltip("Volume multiplier for ambientHotOilLoop while food is actively frying inside.")]
    [Range(0f, 1.5f)]
    public float activeFryingVolumeScale = 1f;

    [Min(0.1f)]
    public float ambientFadeSpeed = 3.5f;

    [Tooltip("Optional extra sizzle loop layered only while food is actively frying inside the oil.")]
    public SoundCue activeFryingLoop = SoundCue.Create3D(0.85f);
}

/// <summary>
/// Modular bowl/prep sound cues and seasoning lookup rules stored inside GameAudioLibrary.
/// </summary>
[Serializable]
public class BowlAudioModule
{
    [Header("One-Shots")]
    [Tooltip("Played when adding Flour to the bowl.")]
    public SoundCue addFlour = SoundCue.Create3D(0.9f);

    [Tooltip("Played when adding Seasoning (or fallback when no per-seasoning override matches).")]
    public SoundCue addSeasoning = SoundCue.Create3D(0.9f);

    [Tooltip("Played when battering completes (fires for instant cookTime = 0 recipes too).")]
    public SoundCue batterComplete = SoundCue.Create3D(0.95f);

    [Tooltip("Played when food lands or is placed into a bowl.")]
    public SoundCue placeInBowl = SoundCue.Create3D(0.8f);

    [Tooltip("Played when dumping / clearing seasonings from the bowl.")]
    public SoundCue clearBowl = SoundCue.Create3D(0.85f);

    [Tooltip("Played when prep in the station burns / overcooks.")]
    public SoundCue foodBurnt = SoundCue.Create3D(0.9f);

    [Header("Battering Loop")]
    [Tooltip("Loops while a timed batter recipe (cookTime > 0) is running in the bowl.")]
    public SoundCue batteringLoop = SoundCue.Create3D(0.85f);

    [Min(0.1f)]
    public float loopFadeSpeed = 6f;

    [Header("Per-Seasoning Overrides")]
    [Tooltip("Optional per-seasoning overrides (assign specific FoodData for unique clips).")]
    public FoodSoundEntry[] customSeasoningSounds;

    public SoundCue GetSeasoningCue(FoodData seasoning)
    {
        if (seasoning != null && customSeasoningSounds != null)
        {
            for (int i = 0; i < customSeasoningSounds.Length; i++)
            {
                if (customSeasoningSounds[i].food == seasoning &&
                    customSeasoningSounds[i].cue != null &&
                    customSeasoningSounds[i].cue.HasClips)
                {
                    return customSeasoningSounds[i].cue;
                }
            }
        }

        if (seasoning != null && !string.IsNullOrEmpty(seasoning.foodName) &&
            seasoning.foodName.IndexOf("flour", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            if (addFlour != null && addFlour.HasClips) return addFlour;
        }

        return addSeasoning;
    }
}

/// <summary>
/// Modular player kitchen interaction cues and per-food pickup overrides stored inside GameAudioLibrary.
/// </summary>
[Serializable]
public class PlayerKitchenAudioModule
{
    [Header("One-Shots")]
    public SoundCue pickupFood = SoundCue.Create2D(0.85f);
    public SoundCue pickupTool = SoundCue.Create2D(0.85f);
    public SoundCue dropItem = SoundCue.Create2D(0.8f);
    public SoundCue knifeCut = SoundCue.Create2D(0.95f);
    public SoundCue bagStore = SoundCue.Create2D(0.85f);
    public SoundCue bagTakeOut = SoundCue.Create2D(0.85f);
    public SoundCue foodDroppedOnFloor = SoundCue.Create2D(0.9f);

    [Header("Per-Food Pickup Overrides")]
    [Tooltip("Optional per-item overrides when picking up specific FoodData assets.")]
    public FoodSoundEntry[] customPickupSounds;

    public SoundCue GetPickupCue(GameObject item)
    {
        FoodScript foodScript = item != null ? item.GetComponentInParent<FoodScript>() : null;
        if (foodScript != null && foodScript.foodData != null)
        {
            if (customPickupSounds != null)
            {
                for (int i = 0; i < customPickupSounds.Length; i++)
                {
                    if (customPickupSounds[i].food == foodScript.foodData &&
                        customPickupSounds[i].cue != null &&
                        customPickupSounds[i].cue.HasClips)
                    {
                        return customPickupSounds[i].cue;
                    }
                }
            }

            if (pickupFood != null && pickupFood.HasClips) return pickupFood;
            return pickupTool;
        }

        if (pickupTool != null && pickupTool.HasClips) return pickupTool;
        return pickupFood;
    }
}
