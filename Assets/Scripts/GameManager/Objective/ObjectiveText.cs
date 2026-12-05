using System;
using TMPro;
using UnityEngine;

// summary
// Shows the current mission on the PlayerUI ("Go to the store room", "Turn on the power"...).
// Put it on a TextMeshPro text in PlayerUI. It listens to NightObjective.StageChanged,
// so the text updates by itself in every scene. Edit the lines in the Inspector.
[RequireComponent(typeof(TMP_Text))]
public class ObjectiveText : MonoBehaviour
{
    [Serializable]
    private class Line
    {
        public ObjectiveStage stage;
        [TextArea] public string text;
    }

    [SerializeField] private Line[] lines =
    {
        new Line { stage = ObjectiveStage.GoToStoreRoom, text = "Go to the store room" },
        new Line { stage = ObjectiveStage.TurnOnPower,   text = "Turn on the power" },
        new Line { stage = ObjectiveStage.GetFood,       text = "Get food from the freezer" },
        new Line { stage = ObjectiveStage.Cook,          text = "Cook the food in the kitchen" },
        new Line { stage = ObjectiveStage.TurnOffPower,  text = "Go back to the store room and turn off the power" },
        new Line { stage = ObjectiveStage.Exit,          text = "Go back to the hallway and clock out" },
        new Line { stage = ObjectiveStage.Done,          text = "" },
    };

    private TMP_Text label;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        NightObjective.StageChanged += Show;
        Show(NightObjective.Stage);
    }

    private void OnDisable()
    {
        NightObjective.StageChanged -= Show;
    }

    private void Show(ObjectiveStage stage)
    {
        foreach (Line line in lines)
        {
            if (line.stage == stage)
            {
                label.text = line.text;
                return;
            }
        }
        // a step added later that is not in the Inspector list yet
        label.text = stage == ObjectiveStage.TurnOffPower ? "Go back to the store room and turn off the power" : "";
    }
}
