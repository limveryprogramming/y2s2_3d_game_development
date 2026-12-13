using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// summary
// In-game cheat console (like a command prompt). Works in the Editor AND in the built game.
// Created automatically when the game starts, nothing to put in any scene, kept across scene changes.
//
// Press ` (the key under Esc) or F1 to open / close the console, type a command, press Enter.
// The game is paused and the player cannot move while the console is open.
//
// Commands:
//   help              - list the commands
//   cheat on | off    - turn every cheat below on / off
//   food on | off     - food dropped on the floor is not ruined and does not disappear
//   power on | off    - the StoreRoom power device turns on / off instantly with one click
//   skip              - finish the current objective step
//   skipnight         - win this night: Hallway CLOCK OUT card (the ending on the final night), then the main menu
//   night <number>    - start that night from the beginning (e.g. "night 3")
//   status            - show the night, the step and the clock
public class CheatMode : MonoBehaviour
{
    // read by FoodScript / ElectricDevice
    public static bool NoFoodDespawn { get; private set; }
    public static bool InstantPower { get; private set; }

    private const string MainMenuScene = "MainMenu";
    private const string NightStartScene = "Hallway";
    private const int MaxHistory = 10;

    private static CheatMode instance;

    private bool open;
    private string input = "";
    private readonly List<string> history = new List<string>();
    private float savedTimeScale = 1f;
    private readonly List<Behaviour> disabledWhileOpen = new List<Behaviour>();
    private GUIStyle textStyle;
    private GUIStyle inputStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        GameObject go = new GameObject("[CheatConsole]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CheatMode>();
    }

    // Pressing Play in the editor (with Domain Reload off) must start with cheats off
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        NoFoodDespawn = false;
        InstantPower = false;
        instance = null;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.backquoteKey.wasPressedThisFrame || keyboard.f1Key.wasPressedThisFrame) SetOpen(!open);
        else if (open && keyboard.escapeKey.wasPressedThisFrame) SetOpen(false);
    }

    private void SetOpen(bool value)
    {
        if (open == value) return;
        open = value;
        input = "";

        if (open)
        {
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            // stop the player from walking / looking around while typing
            disabledWhileOpen.Clear();
            foreach (PlayerController player in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            {
                if (!player.enabled) continue;
                player.enabled = false;
                disabledWhileOpen.Add(player);
            }

            if (history.Count == 0) Print("Type 'help' for the command list.");
        }
        else
        {
            Time.timeScale = savedTimeScale;
            foreach (Behaviour b in disabledWhileOpen)
            {
                if (b != null) b.enabled = true;
            }
            disabledWhileOpen.Clear();
        }
    }

    private void OnSceneChanged()
    {
        // the paused time scale must never carry into the next scene
        if (open) SetOpen(false);
    }

    private void OnEnable() { SceneManager.sceneLoaded += HandleSceneLoaded; }
    private void OnDisable() { SceneManager.sceneLoaded -= HandleSceneLoaded; }
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode) { OnSceneChanged(); }

    // ---------- commands ----------

    private void Run(string line)
    {
        line = line.Trim();
        if (line.Length == 0) return;
        Print("> " + line);

        string[] parts = line.ToLowerInvariant().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        string cmd = parts[0];
        string arg = parts.Length > 1 ? parts[1] : "";

        switch (cmd)
        {
            case "help":
                Print("cheat on|off, food on|off, power on|off, skip, skipnight, night <n>, status");
                break;

            case "cheat":
                NoFoodDespawn = InstantPower = ParseOnOff(arg, !(NoFoodDespawn && InstantPower));
                Print("all cheats " + OnOff(NoFoodDespawn));
                break;

            case "food":
                NoFoodDespawn = ParseOnOff(arg, !NoFoodDespawn);
                Print("food never disappears: " + OnOff(NoFoodDespawn));
                break;

            case "power":
                InstantPower = ParseOnOff(arg, !InstantPower);
                Print("instant power: " + OnOff(InstantPower));
                break;

            case "skip":
                SkipStep();
                break;

            case "skipnight":
                SkipNight();
                break;

            case "night":
                if (int.TryParse(arg, out int night) && night > 0) JumpToNight(night);
                else Print("usage: night <number>, e.g. night 3");
                break;

            case "status":
                Print("night " + GameProgress.CurrentNight + ", step " + NightObjective.Stage + ", clock " + NightClock.ClockText
                      + ", food " + OnOff(NoFoodDespawn) + ", power " + OnOff(InstantPower));
                break;

            default:
                Print("unknown command '" + cmd + "', type 'help'");
                break;
        }
    }

    // Finish the current objective step, the same way the game would
    private void SkipStep()
    {
        ObjectiveStage stage = NightObjective.Stage;

        switch (stage)
        {
            case ObjectiveStage.Done:
                Print("the night is already done");
                return;

            case ObjectiveStage.TurnOnPower:
            case ObjectiveStage.TurnOffPower:
                // in the StoreRoom: finish the device so its lever / UI / events match
                if (!FinishPowerDevice()) NightObjective.Complete(stage);
                break;

            case ObjectiveStage.Cook:
                // jump the clock to 6 AM too, otherwise the Kitchen keeps the door closed until then
                if (NightClock.IsStarted) NightClock.Advance(NightClock.NightLengthSeconds);
                NightObjective.Complete(stage);
                break;

            default:
                NightObjective.Complete(stage);
                break;
        }

        Print("skipped " + stage + " -> now " + NightObjective.Stage);
    }

    private static bool FinishPowerDevice()
    {
        foreach (ElectricDevice device in FindObjectsByType<ElectricDevice>(FindObjectsSortMode.None))
        {
            if (device.CheatFinish()) return true;   // one device finishing is enough
        }
        return false;
    }

    // Win the night right now: the Hallway clocks out the normal way (CLOCK OUT card -> Done ->
    // GameProgress.CompleteNight), so the final night still shows the cheque ending and victory music.
    private void SkipNight()
    {
        Print("night " + GameProgress.CurrentNight + " won");
        SetOpen(false);
        NightObjective.ForceStage(ObjectiveStage.Exit);
        HallwayShiftScreen.ClockOutOnNextLoad = true;
        SceneManager.LoadScene(NightStartScene);
    }

    private void JumpToNight(int night)
    {
        Print("starting night " + night);
        SetOpen(false);
        GameProgress.CheatJumpToNight(night);
        SceneManager.LoadScene(NightStartScene);
    }

    private static bool ParseOnOff(string arg, bool whenEmpty)
    {
        if (arg == "on" || arg == "1" || arg == "true") return true;
        if (arg == "off" || arg == "0" || arg == "false") return false;
        return whenEmpty;   // no argument = toggle
    }

    private static string OnOff(bool value) { return value ? "ON" : "OFF"; }

    private void Print(string message)
    {
        history.Add(message);
        if (history.Count > MaxHistory) history.RemoveAt(0);
        Debug.Log("[Cheat] " + message);
    }

    // ---------- drawing ----------

    private void OnGUI()
    {
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = false };
            textStyle.normal.textColor = Color.white;
            inputStyle = new GUIStyle(GUI.skin.textField) { fontSize = 16 };
        }

        // small reminder while a cheat is on and the console is closed
        if (!open)
        {
            if (NoFoodDespawn || InstantPower)
            {
                Color old = GUI.color;
                GUI.color = Color.yellow;
                GUI.Label(new Rect(10, 10, 400, 24), "CHEATS ON", textStyle);
                GUI.color = old;
            }
            return;
        }

        // Enter / closing keys arrive here as events, before the text field sees them
        Event e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                string line = input;
                input = "";
                Run(line);
                e.Use();
            }
            else if (e.keyCode == KeyCode.BackQuote || e.character == '`')
            {
                e.Use();   // the open / close key must not be typed into the box
            }
        }

        float width = Mathf.Min(Screen.width - 20, 900);
        float lineHeight = 22f;
        float height = (MaxHistory + 1) * lineHeight + 20;

        GUI.Box(new Rect(10, 10, width, height), GUIContent.none);
        GUI.Box(new Rect(10, 10, width, height), GUIContent.none);   // twice = darker background

        for (int i = 0; i < history.Count; i++)
            GUI.Label(new Rect(20, 15 + i * lineHeight, width - 20, lineHeight), history[i], textStyle);

        GUI.SetNextControlName("CheatInput");
        input = GUI.TextField(new Rect(20, 15 + MaxHistory * lineHeight, width - 20, lineHeight), input, inputStyle);
        GUI.FocusControl("CheatInput");
    }
}
