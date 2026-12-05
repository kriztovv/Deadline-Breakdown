using TMPro;
using UnityEngine;

public class PillRiskIndicator : MonoBehaviour
{
    [SerializeField] private PickupController pickup;
    [SerializeField] private doseController dose;
    [SerializeField] private TMP_Text riskText;
    [SerializeField] private float limit = 100f;

    [SerializeField] private string deathLabel = "CERTAIN DEATH";
    [SerializeField] private Color deathColor = new Color(0.9f, 0.2f, 0.2f);
    [SerializeField] private string warnLabel = "MIGHT DIE";
    [SerializeField] private Color warnColor = new Color(1f, 0.85f, 0.2f);

    private void Update()
    {
        if (UpgradeManager.Get("riskSense", 0f) < 1f)
        {
            Hide();
            return;
        }

        Rigidbody held = pickup.Held;
        if (held == null || !held.TryGetComponent(out Pill heldPill))
        {
            Hide();
            return;
        }

        //Held pill plus everything already active
        Doser pill = heldPill.doser;
        float value = pill.value + Mathf.RoundToInt(UpgradeManager.Get("pillValue", 0f));
        float uncertainty = pill.uncertainty;

        foreach (Doser d in dose.activeDosers)
        {
            value += d.value;
            uncertainty += d.uncertainty;
        }

        if (value >= limit) Show(deathLabel, deathColor);
        else if (value + uncertainty >= limit) Show(warnLabel, warnColor);
        else Hide();
    }

    private void Show(string label, Color color)
    {
        riskText.text = label;
        riskText.color = color;
    }

    private void Hide() => riskText.text = "";
}