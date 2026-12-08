using System;
using UnityEngine;

public class FoodScript : MonoBehaviour
{
    public FoodData foodData;

    [Tooltip("Untick on reusable containers (like Flour) so dropping them doesn't softlock the level.")]
    public bool canRuinOnFloor = true;

    // Fires once when a food item touches anything tagged "Floor". KeyKey listens to it.
    public static event Action<FoodData> DroppedOnFloor;

    public bool IsRuined { get; private set; }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsRuined || !canRuinOnFloor) return;
        if (!collision.gameObject.CompareTag("Floor")) return;

        IsRuined = true;

        gameObject.tag = "Untagged";
        gameObject.layer = LayerMask.NameToLayer("Default");

        Outline outline = GetComponentInChildren<Outline>();
        if (outline != null) outline.enabled = false;

        Debug.Log($"[Food] {(foodData != null ? foodData.foodName : name)} fell on the floor!");
        DroppedOnFloor?.Invoke(foodData);
    }
}
