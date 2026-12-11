using System;
using UnityEngine;

// summary
// What is stored in one save slot. Saved as JSON by SaveSystem.
// Only ADD new fields: old save files simply get the default value for a field they do not have.
[Serializable]
public class SaveData
{
    public int version = 1;

    [Tooltip("The night the player will play next (1 = Night 1).")]
    public int night = 1;

    [Tooltip("When the slot was saved, as DateTime ticks (local time). Shown in the slot list.")]
    public long savedAtTicks;

    public DateTime SavedAt => new DateTime(savedAtTicks);
}
