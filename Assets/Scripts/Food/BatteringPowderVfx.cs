using System;
using UnityEngine;

/// <summary>
/// Emits soft powder/flour smoke puffs when seasonings are added to a bowl and when battering finishes.
/// </summary>
public class BatteringPowderVfx : MonoBehaviour
{
    [Header("References (empty = auto-found)")]
    [SerializeField] private FoodInteractablesScript station;
    [SerializeField] private ParticleSystem powderParticles;

    [Header("Emission Counts")]
    [SerializeField] private int seasoningAddBurst = 16;
    [SerializeField] private int batterFinishBurst = 32;

    [Header("Powder Tints")]
    [SerializeField] private Color flourColor = new Color(0.96f, 0.94f, 0.90f, 0.7f);
    [SerializeField] private Color seasoningColor = new Color(0.85f, 0.64f, 0.42f, 0.7f);

    private void Awake()
    {
        if (station == null) station = GetComponentInParent<FoodInteractablesScript>();
        if (powderParticles == null) powderParticles = GetComponent<ParticleSystem>();

        if (station == null) Debug.LogWarning(name + ": BatteringPowderVfx has no FoodInteractablesScript parent.", this);
        if (powderParticles == null) Debug.LogWarning(name + ": BatteringPowderVfx has no ParticleSystem.", this);
    }

    private void OnEnable()
    {
        if (station == null) return;
        station.SeasoningAdded += HandleSeasoningAdded;
        station.Cooked += HandleCooked;
    }

    private void OnDisable()
    {
        if (station == null) return;
        station.SeasoningAdded -= HandleSeasoningAdded;
        station.Cooked -= HandleCooked;
    }

    private void HandleSeasoningAdded(FoodInteractablesScript _, FoodData seasoning)
    {
        EmitPowder(seasoningAddBurst, ColorForSeasoning(seasoning));
    }

    private void HandleCooked(RecipeData recipe)
    {
        if (recipe == null || recipe.requiredSeasonings == null || recipe.requiredSeasonings.Count == 0) return;

        EmitPowder(batterFinishBurst, flourColor);
        if (recipe.requiredSeasonings.Count > 1)
        {
            EmitPowder(Mathf.Max(6, batterFinishBurst / 3), seasoningColor);
        }
    }

    private void EmitPowder(int count, Color tint)
    {
        if (powderParticles == null || count <= 0) return;

        ParticleSystem.MainModule main = powderParticles.main;
        main.startColor = tint;
        powderParticles.Emit(count);
    }

    private Color ColorForSeasoning(FoodData seasoning)
    {
        if (seasoning != null && !string.IsNullOrEmpty(seasoning.foodName) &&
            seasoning.foodName.IndexOf("flour", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return flourColor;
        }
        return seasoningColor;
    }
}
