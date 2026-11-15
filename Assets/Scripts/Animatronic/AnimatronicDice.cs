using UnityEngine;

// Holds an animatronic's level and rolls the dice for it.
// Add it to any animatronic that uses the dice system.
// Level 0 = never moves (good for "off" in custom night).
// Higher level = the dice passes more often.
// Guarantee: if the animatronic has not been allowed to move for a while,
// the next roll passes automatically, no matter what the dice says.
public class AnimatronicDice : MonoBehaviour
{
    private const int DiceMin = 1;
    private const int DiceMax = 21;

    [Range(0, 21)]
    [SerializeField] private int level = 10;
    [SerializeField] private float rollInterval = 5f;       // seconds between rolls

    [Tooltip("Guaranteed move after this many seconds without one. 0 = no guarantee.")]
    [SerializeField] private float guaranteeSeconds = 20f;

    [Tooltip("Print dice rolls and animatronic actions to the Console.")]
    [SerializeField] private bool showDebugLog = true;

    private float timeSinceReset;

    public int Level
    {
        get { return level; }
    }

    public float RollInterval
    {
        get { return rollInterval; }
    }

    private void Update()
    {
        timeSinceReset += Time.deltaTime;
    }

    // Change the level from outside (custom night menu, night manager...)
    public void SetLevel(int newLevel)
    {
        level = Mathf.Clamp(newLevel, 0, DiceMax);
    }

    // Restart the guarantee countdown (for example after a successful defense)
    public void ResetGuarantee()
    {
        timeSinceReset = 0f;
    }

    // Roll the dice (1-21). True means the animatronic is allowed to act.
    public bool Roll()
    {
        // level 0 = animatronic is off, even the guarantee does not apply
        if (level <= 0)
        {
            Log("level 0, animatronic is off");
            return false;
        }

        // waited too long, force it to move
        if (guaranteeSeconds > 0f && timeSinceReset >= guaranteeSeconds)
        {
            Log("guarantee reached after " + timeSinceReset.ToString("F1") + "s -> MOVE");
            return true;
        }

        int dice = Random.Range(DiceMin, DiceMax + 1);
        bool passed = level >= dice;
        Log("rolled " + dice + " (level " + level + ") -> " + (passed ? "MOVE" : "wait"));
        return passed;
    }

    // Print a message with the animatronic's name (turn off with Show Debug Log)
    public void Log(string message)
    {
        if (showDebugLog) Debug.Log("[" + name + "] " + message);
    }
}