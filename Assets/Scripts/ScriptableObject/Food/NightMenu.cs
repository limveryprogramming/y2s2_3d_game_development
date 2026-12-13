using System;
using System.Collections.Generic;
using UnityEngine;

// summary
// What KeyKey orders on every night, and so which raw food the FreezerRoom racks hold.
// Element 0 = Night 1, Element 1 = Night 2... Nights after the last one use the last night's menu.
//
// A night can have several dishes (e.g. Night 5: one of every dish, 2 chicken). The same dish twice = 2 of it.
// KeyKey asks for them one after
// another, in this order; each dish must be picked up before KeyKey asks for the next one.
// The raw food of a dish = the Input Food of its FIRST step (e.g. Batter Chicken -> Raw Chicken Drumstick),
// so the FreezerRoom racks (FoodRack > Night Menu) stock exactly what that night needs.
//
// Used by: KeyKeySettings > Night Menu (Kitchen) and FoodRack > Night Menu (FreezerRoom).
[CreateAssetMenu(fileName = "NightMenu", menuName = "Game/Night Menu")]
public class NightMenu : ScriptableObject
{
    [Serializable]
    public class Dish
    {
        [Tooltip("The recipe steps for this dish, in order. The last step's Output Food is the dish KeyKey wants.")]
        public RecipeData[] steps;
    }

    [Serializable]
    public class Night
    {
        [HideInInspector] public string name;   // "Night 1", "Night 2"... (only for the Inspector)

        [Tooltip("The dishes KeyKey orders this night, cooked one after another in this order.")]
        public Dish[] dishes;
    }

    [Tooltip("Element 0 = Night 1, Element 1 = Night 2... Nights after the last one use the last night.")]
    [SerializeField] private Night[] nights;

    // The dishes of one night (night starts at 1). Empty array if the menu has nothing.
    public Dish[] DishesFor(int night)
    {
        if (nights == null || nights.Length == 0) return Array.Empty<Dish>();

        Night data = nights[Mathf.Clamp(night - 1, 0, nights.Length - 1)];
        if (data == null || data.dishes == null) return Array.Empty<Dish>();

        // skip dishes without steps so callers never have to check
        List<Dish> valid = new List<Dish>();
        foreach (Dish d in data.dishes)
        {
            if (d != null && d.steps != null && d.steps.Length > 0) valid.Add(d);
        }
        return valid.ToArray();
    }

    // The raw foods the player must bring from the FreezerRoom that night (each kind once, menu order kept)
    public List<FoodData> RawFoodsFor(int night)
    {
        return RawFoodsOf(DishesFor(night));
    }

    // One raw food per dish (2 chicken dishes = chicken twice), in menu order
    public List<FoodData> RawFoodPerDish(int night)
    {
        List<FoodData> result = new List<FoodData>();
        foreach (Dish d in DishesFor(night))
        {
            FoodData raw = RawFood(d);
            if (raw != null) result.Add(raw);
        }
        return result;
    }

    public static List<FoodData> RawFoodsOf(Dish[] dishes)
    {
        List<FoodData> result = new List<FoodData>();
        if (dishes == null) return result;

        foreach (Dish d in dishes)
        {
            FoodData raw = RawFood(d);
            if (raw != null && !result.Contains(raw)) result.Add(raw);
        }
        return result;
    }

    // The food the dish starts from (input of its first step)
    public static FoodData RawFood(Dish dish)
    {
        if (dish == null || dish.steps == null || dish.steps.Length == 0 || dish.steps[0] == null) return null;
        return dish.steps[0].inputFood;
    }

    // The finished dish (output of its last step)
    public static FoodData FinalFood(Dish dish)
    {
        if (dish == null || dish.steps == null || dish.steps.Length == 0) return null;
        RecipeData last = dish.steps[dish.steps.Length - 1];
        return last != null ? last.outputFood : null;
    }

    // "Fried Chicken Drumstick, Fried Fries and Fried Onion"
    public static string JoinNames(IReadOnlyList<FoodData> foods, string fallback)
    {
        List<string> names = new List<string>();
        if (foods != null)
        {
            foreach (FoodData f in foods)
            {
                if (f == null) continue;
                names.Add(string.IsNullOrEmpty(f.foodName) ? f.name : f.foodName);
            }
        }
        if (names.Count == 0) return fallback;
        if (names.Count == 1) return names[0];
        return string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1];
    }

    // Same as JoinNames, but repeats are counted: "2 Fried Chicken Drumstick and Fried Onion"
    public static string JoinCounted(IReadOnlyList<FoodData> foods, string fallback)
    {
        List<FoodData> kinds = new List<FoodData>();
        List<int> counts = new List<int>();
        if (foods != null)
        {
            foreach (FoodData f in foods)
            {
                if (f == null) continue;
                int i = kinds.IndexOf(f);
                if (i < 0) { kinds.Add(f); counts.Add(1); }
                else counts[i]++;
            }
        }
        if (kinds.Count == 0) return fallback;

        List<string> parts = new List<string>();
        for (int i = 0; i < kinds.Count; i++)
        {
            string n = string.IsNullOrEmpty(kinds[i].foodName) ? kinds[i].name : kinds[i].foodName;
            parts.Add(counts[i] > 1 ? counts[i] + " " + n : n);
        }
        if (parts.Count == 1) return parts[0];
        return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
    }

    // Keep the "Night 1", "Night 2"... labels in the Inspector up to date
    private void OnValidate()
    {
        if (nights == null) return;
        for (int i = 0; i < nights.Length; i++)
        {
            if (nights[i] == null) nights[i] = new Night();
            nights[i].name = "Night " + (i + 1);
        }
    }
}
