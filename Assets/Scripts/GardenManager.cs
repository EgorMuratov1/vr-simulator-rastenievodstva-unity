using UnityEngine;

/// <summary>Счётчик урожая и общий менеджер симулятора.</summary>
public class GardenManager : MonoBehaviour
{
    public static GardenManager Instance { get; private set; }

    public int Harvested { get; private set; }

    [Tooltip("Текст на информационном щите (TextMesh)")]
    public TextMesh Display;

    void Awake()
    {
        Instance = this;
        UpdateDisplay();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AddHarvest()
    {
        Harvested++;
        UpdateDisplay();
    }

    public void ResetHarvest()
    {
        Harvested = 0;
        UpdateDisplay();
    }

    void UpdateDisplay()
    {
        if (Display != null)
            Display.text = "Урожай: " + Harvested;
    }
}
