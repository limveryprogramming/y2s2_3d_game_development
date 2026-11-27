using System.Text;
using TMPro;
using UnityEngine;

// summary
// Shows KeyKey's order (the recipe to follow), its anger and the 6 AM deadline.
// Put it on a TextMeshPro text. It only listens to KeyKeyAnimatronic's events,
// KeyKey does not know this UI exists.
//
// Example:
//   KEYKEY WANTS: Cooked Chicken
//   [x] 1. Batter Chicken: Raw Chicken + Flour
//   [ ] 2. Cook Chicken: Battered Chicken
//   Anger: 1 / 3      Time: 0:45
[RequireComponent(typeof(TMP_Text))]
public class KeyKeyOrderUI : MonoBehaviour
{
    [Tooltip("Empty = found automatically in this scene.")]
    [SerializeField] private KeyKeyAnimatronic keyKey;

    [SerializeField] private Color doneColor = new Color(0.55f, 1f, 0.55f);
    [SerializeField] private Color angerColor = new Color(1f, 0.35f, 0.3f);
    [SerializeField] private Color tipColor = new Color(1f, 0.85f, 0.4f);

    [Tooltip("Seconds the complaint line stays on screen.")]
    [SerializeField] private float complaintSeconds = 3f;

    private TMP_Text label;
    private readonly StringBuilder builder = new StringBuilder();
    private string complaint;
    private float complaintTimer;
    private int shownMinute = -1;
    private int shownIdle = -1;
    private bool orderDone;
    private bool chasing;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
        if (keyKey == null) keyKey = FindAnyObjectByType<KeyKeyAnimatronic>(FindObjectsInactive.Include);
        if (keyKey == null) Debug.LogWarning(name + ": no KeyKeyAnimatronic in this scene, the order UI stays empty.", this);
        label.text = "";
    }

    private void OnEnable()
    {
        if (keyKey == null) return;
        keyKey.OrderStarted += HandleOrderStarted;
        keyKey.StepCompleted += HandleStepCompleted;
        keyKey.OrderCompleted += HandleOrderCompleted;
        keyKey.AngerChanged += HandleAngerChanged;
        keyKey.Complained += HandleComplained;
        keyKey.TipGiven += HandleTipGiven;
        keyKey.ChaseStarted += HandleChaseStarted;
        keyKey.Jumpscared += HandleJumpscared;
    }

    private void OnDisable()
    {
        if (keyKey == null) return;
        keyKey.OrderStarted -= HandleOrderStarted;
        keyKey.StepCompleted -= HandleStepCompleted;
        keyKey.OrderCompleted -= HandleOrderCompleted;
        keyKey.AngerChanged -= HandleAngerChanged;
        keyKey.Complained -= HandleComplained;
        keyKey.TipGiven -= HandleTipGiven;
        keyKey.ChaseStarted -= HandleChaseStarted;
        keyKey.Jumpscared -= HandleJumpscared;
    }

    private void Update()
    {
        if (keyKey == null) return;

        bool refresh = false;

        if (complaintTimer > 0f)
        {
            complaintTimer -= Time.deltaTime;
            if (complaintTimer <= 0f) refresh = true;
        }

        // only rebuild the text when the shown clock minute or wait second changes
        if (keyKey.HasOrder)
        {
            int minutes = NightClock.GameMinutes;
            int idle = Mathf.CeilToInt(Mathf.Max(0f, keyKey.IdleLeft));
            if (minutes != shownMinute || idle != shownIdle)
            {
                shownMinute = minutes;
                shownIdle = idle;
                refresh = true;
            }
        }

        if (refresh) Redraw();
    }

    private void HandleOrderStarted(RecipeData[] steps)
    {
        orderDone = false;
        chasing = false;
        complaint = null;
        Redraw();
    }

    private void HandleStepCompleted(int step) { Redraw(); }
    private void HandleAngerChanged(int anger, int max) { Redraw(); }

    private void HandleOrderCompleted()
    {
        orderDone = true;
        Redraw();
    }

    private void HandleComplained(string reason)
    {
        complaint = reason;
        complaintTimer = complaintSeconds;
        Redraw();
    }

    private void HandleTipGiven(string tip) { Redraw(); }

    private void HandleChaseStarted()
    {
        chasing = true;
        label.text = "<color=#" + ColorUtility.ToHtmlStringRGB(angerColor) + "><b>KEYKEY IS FURIOUS! RUN!</b></color>";
    }

    private void HandleJumpscared()
    {
        chasing = false;
        label.text = "";
    }

    private void Redraw()
    {
        if (chasing) return;   // keep the warning on screen

        RecipeData[] steps = keyKey.OrderSteps;
        if ((!keyKey.HasOrder && !orderDone) || steps == null || steps.Length == 0)
        {
            label.text = "";
            return;
        }

        builder.Clear();

        if (orderDone)
        {
            builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(doneColor))
                   .Append(">KeyKey is happy!</color>");
            label.text = builder.ToString();
            return;
        }

        RecipeData dish = steps[steps.Length - 1];
        builder.Append("<b>KEYKEY WANTS: ").Append(FoodName(dish != null ? dish.outputFood : null)).Append("</b>\n");

        for (int i = 0; i < steps.Length; i++)
        {
            bool done = i < keyKey.CurrentStep;
            bool current = i == keyKey.CurrentStep;

            if (done) builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(doneColor)).Append(">");
            builder.Append(done ? "[x] " : "[ ] ");
            if (current) builder.Append("<b>");
            builder.Append(i + 1).Append(". ").Append(StepText(steps[i]));
            if (current) builder.Append("</b>");
            if (done) builder.Append("</color>");
            builder.Append('\n');
        }

        if (!string.IsNullOrEmpty(keyKey.CurrentTip))
        {
            builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(tipColor)).Append(">KeyKey: ")
                   .Append(keyKey.CurrentTip).Append("</color>\n");
        }

        string angerHex = ColorUtility.ToHtmlStringRGB(angerColor);
        builder.Append("<color=#").Append(angerHex).Append(">Anger: ")
               .Append(keyKey.Anger).Append(" / ").Append(keyKey.MaxAnger).Append("</color>");

        int idle = Mathf.CeilToInt(Mathf.Max(0f, keyKey.IdleLeft));
        builder.Append("     Next step in: ").Append(idle / 60).Append(':').Append((idle % 60).ToString("00"));
        builder.Append("\nFinish before 6:00 AM (now ").Append(NightClock.ClockText).Append(')');

        if (complaintTimer > 0f && !string.IsNullOrEmpty(complaint))
            builder.Append("\n<color=#").Append(angerHex).Append(">KeyKey (angry): ").Append(complaint).Append("</color>");

        label.text = builder.ToString();
    }

    // "Batter Chicken: Raw Chicken + Flour"
    private static string StepText(RecipeData recipe)
    {
        if (recipe == null) return "?";

        StringBuilder sb = new StringBuilder(recipe.name);
        sb.Append(": ").Append(FoodName(recipe.inputFood));
        if (recipe.requiredSeasonings != null)
        {
            foreach (FoodData seasoning in recipe.requiredSeasonings) sb.Append(" + ").Append(FoodName(seasoning));
        }
        return sb.ToString();
    }

    private static string FoodName(FoodData food)
    {
        return food != null && !string.IsNullOrEmpty(food.foodName) ? food.foodName : "?";
    }
}
