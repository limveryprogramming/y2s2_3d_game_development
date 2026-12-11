using System;
using System.IO;
using UnityEngine;

// summary
// Reads and writes the save slots as JSON files in Application.persistentDataPath:
//   save_slot_0.json, save_slot_1.json, save_slot_2.json
// (Windows: C:\Users\<you>\AppData\LocalLow\<Company>\<Product>\)
//
// Slots are numbered from 0 in code and shown as "Slot 1, 2, 3" in the UI.
// Every method is safe to call: a missing or broken file counts as an empty slot, it never throws.
// SlotsChanged fires after a save or a delete, so the slot list UI can refresh itself.
public static class SaveSystem
{
    public const int SlotCount = 3;

    public static event Action SlotsChanged;

    public static string GetSlotPath(int slot)
    {
        return Path.Combine(Application.persistentDataPath, "save_slot_" + slot + ".json");
    }

    public static bool IsValidSlot(int slot) => slot >= 0 && slot < SlotCount;

    public static bool HasSave(int slot)
    {
        return IsValidSlot(slot) && File.Exists(GetSlotPath(slot));
    }

    public static bool HasAnySave()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (HasSave(i)) return true;
        }
        return false;
    }

    public static bool Save(int slot, SaveData data)
    {
        if (!IsValidSlot(slot) || data == null) return false;

        data.savedAtTicks = DateTime.Now.Ticks;
        string path = GetSlotPath(slot);
        string tempPath = path + ".tmp";

        try
        {
            // write to a temp file first, so a crash while saving cannot leave a half-written save
            File.WriteAllText(tempPath, JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tempPath, path);
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] could not save slot " + (slot + 1) + ": " + e.Message);
            return false;
        }

        Debug.Log("[Save] slot " + (slot + 1) + " saved (Night " + data.night + ")");
        SlotsChanged?.Invoke();
        return true;
    }

    public static bool TryLoad(int slot, out SaveData data)
    {
        data = null;
        if (!HasSave(slot)) return false;

        try
        {
            data = JsonUtility.FromJson<SaveData>(File.ReadAllText(GetSlotPath(slot)));
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] slot " + (slot + 1) + " is broken and cannot be loaded: " + e.Message);
            data = null;
        }

        if (data == null) return false;
        data.night = Mathf.Max(1, data.night);
        return true;
    }

    public static void Delete(int slot)
    {
        if (!HasSave(slot)) return;

        try
        {
            File.Delete(GetSlotPath(slot));
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] could not delete slot " + (slot + 1) + ": " + e.Message);
            return;
        }

        Debug.Log("[Save] slot " + (slot + 1) + " deleted");
        SlotsChanged?.Invoke();
    }

    // The slot saved most recently, for the "Continue" button. -1 = no saves.
    public static int GetLatestSlot()
    {
        int latest = -1;
        long latestTicks = long.MinValue;

        for (int i = 0; i < SlotCount; i++)
        {
            if (TryLoad(i, out SaveData data) && data.savedAtTicks > latestTicks)
            {
                latest = i;
                latestTicks = data.savedAtTicks;
            }
        }
        return latest;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        SlotsChanged = null;
    }
}
