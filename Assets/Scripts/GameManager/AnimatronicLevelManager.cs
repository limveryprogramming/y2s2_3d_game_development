using System;
using UnityEngine;

// Sets the level of every animatronic when the night starts.
// Put this on your GameManager object and fill the list in the Inspector.
// Levels from the custom night menu (CustomNightSettings) win over the default level.
public class AnimatronicLevelManager : MonoBehaviour
{
    [Serializable]
    private class Entry
    {
        public string id;                       // name used by the custom night menu, for example "Sheepy"
        public AnimatronicDice dice;            // the animatronic's dice component
        [Range(0, 21)] public int defaultLevel = 10;    // used when the menu did not set a level
    }

    [SerializeField] private Entry[] animatronics;

    // Level 0 = animatronic is off, so hide it completely
    [SerializeField] private bool hideWhenLevelZero = true;

    private void Start()
    {
        ApplyLevels();
    }

    // Give every animatronic its level
    public void ApplyLevels()
    {
        if (animatronics == null) return;

        foreach (Entry entry in animatronics)
        {
            if (entry == null || entry.dice == null) continue;

            int level;
            if (!CustomNightSettings.TryGetLevel(entry.id, out level)) level = entry.defaultLevel;

            entry.dice.SetLevel(level);

            if (hideWhenLevelZero) entry.dice.gameObject.SetActive(level > 0);
        }
    }

    // Change one animatronic's level while the game is running
    public void SetLevel(string id, int level)
    {
        CustomNightSettings.SetLevel(id, level);
        ApplyLevels();
    }
}
