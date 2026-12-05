using UnityEngine;

// Holds an animatronic's level and rolls the dice for it.
// Add it to any animatronic that uses the dice system.
// Level 0 = never moves (good for "off" in custom night).
// Higher level = the dice passes more often.
// Guarantee: if the animatronic has not been allowed to move for a while,
// the next roll passes automatically, no matter what the dice says.
// Idle (Start Delay Seconds): when the room starts (also after a retry) every roll fails for this long,
// so the player gets a moment before anything can happen. The guarantee does not count during it.
public class AnimatronicDice : MonoBehaviour
{
    private const int DiceMin = 1;
    private const int DiceMax = 21;

    [Range(0, 21)]
    [SerializeField] private int level = 10;
    [SerializeField] private float rollInterval = 5f;       // seconds between rolls

    [Tooltip("Guaranteed move after this many seconds without one. 0 = no guarantee.")]
    [SerializeField] private float guaranteeSeconds = 20f;

    [Tooltip("Idle time when the room starts: for this many seconds every roll fails and the animatronic cannot act. 0 = none.")]
    [Min(0f)]
    [SerializeField] private float startDelaySeconds = 8f;

    [Tooltip("Print dice rolls and animatronic actions to the Console.")]
    [SerializeField] private bool showDebugLog = true;

    private float timeSinceReset;
    private float idleLeft;

    // Set by NightManager: false = not this animatronic's time yet, or the night is over.
    // Stays true when there is no NightManager in the scene.
    private bool attackAllowed = true;
    private bool forceNextAttack;   // NightManager's guaranteed attack

    public bool AttackAllowed
    {
        get { return attackAllowed; }
    }

    // still in the idle time at the start of the room
    public bool IsIdle
    {
        get { return idleLeft > 0f; }
    }

    // allowed to attack AND the idle time is over (for animatronics that do not use Roll, e.g. KeyKey's anger)
    public bool CanAct
    {
        get { return attackAllowed && !IsIdle; }
    }

    public int Level
    {
        get { return level; }
    }

    public float RollInterval
    {
        get { return rollInterval; }
    }

    private void OnEnable()
    {
        idleLeft = startDelaySeconds;
    }

    private void Update()
    {
        if (idleLeft > 0f)
        {
            idleLeft -= Time.deltaTime;
            timeSinceReset = 0f;
            if (idleLeft <= 0f) Log("idle time over, starts rolling");
            return;
        }

        // the guarantee countdown only runs while attacking is allowed,
        // so it does not fire the moment the start hour arrives
        if (attackAllowed) timeSinceReset += Time.deltaTime;
        else timeSinceReset = 0f;
    }

    // Called by NightManager when the start hour arrives / the night ends
    public void SetAttackAllowed(bool allowed)
    {
        attackAllowed = allowed;
        if (!allowed) forceNextAttack = false;
    }

    // Called by NightManager: the next roll passes for sure
    public void ForceNextAttack()
    {
        forceNextAttack = true;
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

        // idle time at the start of the room
        if (IsIdle)
        {
            Log("idle (" + idleLeft.ToString("F1") + "s left) -> wait");
            return false;
        }

        // not its hour yet, or the night is over
        if (!attackAllowed)
        {
            Log("not allowed to attack right now -> wait");
            return false;
        }

        // NightManager's guaranteed attack hour
        if (forceNextAttack)
        {
            forceNextAttack = false;
            Log("night guaranteed attack -> MOVE");
            return true;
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