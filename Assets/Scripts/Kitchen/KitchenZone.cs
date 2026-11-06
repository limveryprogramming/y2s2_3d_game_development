using System;
using UnityEngine;

// 挂在厨房的 Trigger Collider 上(Is Trigger 要打勾),玩家 Tag 设为 "Player"
public class KitchenZone : MonoBehaviour
{
    public bool IsPlayerInside { get; private set; }
    public event Action<bool> OnPlayerInKitchenChanged;

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        IsPlayerInside = true;
        OnPlayerInKitchenChanged?.Invoke(true);
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        IsPlayerInside = false;
        OnPlayerInKitchenChanged?.Invoke(false);
    }
}
